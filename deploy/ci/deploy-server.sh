#!/usr/bin/env bash
# CICD-1: cập nhật server dev / test – GitHub Actions (.github/workflows/deploy-server.yml) gửi script này qua SSH:
#   ssh user@server 'bash -s -- <thư mục repo> <nhánh>' < deploy/ci/deploy-server.sh
# Làm đúng việc anh vẫn làm tay: git pull nhánh + docker compose up -d --build (docker-compose.yml gốc, .env gốc trên server).
#
# An toàn:
#   - Repo trên server có sửa tay (tệp đã theo dõi) → DỪNG, không ghi đè.
#   - Chỉ tiến nhanh (fast-forward). Lịch sử lệch → DỪNG.
#   - Migration: luôn DB_AUTO_MIGRATE=1 – db-sync chỉ chạy file chưa chạy (mỗi file 1 lần, ghi nhận DelicareMigration:<file>),
#     backup DB trước khi chạy (DB_BACKUP_BEFORE_MIGRATE=1). Không có migration mới thì không đụng bảng.
#   - Build image xong mới thay container: build lỗi thì bản cũ vẫn chạy.
set -euo pipefail

REPO_DIR="${1:?Thiếu thư mục repo trên server}"
BRANCH="${2:-product}"

log() { printf '\n== %s\n' "$*"; }

cd "$REPO_DIR"
[ -f docker-compose.yml ] || { echo "Không thấy docker-compose.yml trong $REPO_DIR"; exit 1; }
[ -f .env ] || { echo "Thiếu .env trong $REPO_DIR (cp .env.example .env rồi điền)"; exit 1; }

log "Kiểm tra repo trên server"
if ! git diff --quiet || ! git diff --cached --quiet; then
  echo "Repo trên server có thay đổi chưa commit – dừng để không ghi đè:"
  git status --short
  exit 1
fi

current="$(git rev-parse --abbrev-ref HEAD)"
if [ "$current" != "$BRANCH" ]; then
  echo "Server đang ở nhánh '$current', không phải '$BRANCH' – dừng."
  exit 1
fi

git fetch --prune origin "$BRANCH"
OLD="$(git rev-parse HEAD)"
NEW="$(git rev-parse "origin/$BRANCH")"
echo "Bản đang chạy: $OLD"
echo "Bản mới      : $NEW"

if ! git merge-base --is-ancestor "$OLD" "$NEW"; then
  echo "Nhánh trên server không tiến nhanh được lên origin/$BRANCH (lịch sử lệch) – dừng, cần xử lý tay."
  exit 1
fi

log "Kiểm tra migration mới (DB/migrations)"
NEW_MIGRATIONS="$(git diff --name-only --diff-filter=A "$OLD" "$NEW" -- 'DB/migrations/*.sql' || true)"
if [ -n "$NEW_MIGRATIONS" ]; then
  echo "Có migration mới:"
  echo "$NEW_MIGRATIONS" | sed 's/^/  - /'
  echo "→ db-sync backup DB rồi chạy (mỗi file 1 lần)."
else
  echo "Không có migration mới."
fi
export DB_AUTO_MIGRATE=1   # biến môi trường shell được ưu tiên hơn .env khi compose đọc cấu hình; file đã chạy thì db-sync bỏ qua

log "Cập nhật code"
git merge --ff-only "origin/$BRANCH"
git log --oneline "$OLD..$NEW" | head -30 || true

log "Build image"
docker compose build

log "Chạy lại dịch vụ (db-sync chạy trước api)"
docker compose up -d

log "Trạng thái"
docker compose ps

log "Đồng bộ database (migration, CHECK menu / quyền)"
docker compose logs --no-log-prefix --tail 400 db-sync 2>/dev/null | grep -iE 'migration|backup|CHECK|lệch|LỖI' | tail -40 || true

log "Kiểm tra API (/health/live)"
API_PORT="$(grep -E '^API_PORT=' .env | tail -1 | cut -d= -f2- | tr -d '"\r ' || true)"
API_PORT="${API_PORT:-5125}"
ok=0
for _ in $(seq 1 30); do
  if curl -fsS "http://localhost:${API_PORT}/health/live" >/dev/null 2>&1; then ok=1; break; fi
  sleep 5
done
if [ "$ok" != "1" ]; then
  echo "API chưa trả lời sau 150 giây – log gần nhất:"
  docker compose logs --tail 80 db-sync api || true
  exit 1
fi
echo "API đã chạy (cổng ${API_PORT})."

# CICD-2: kiểm cả đường người dùng đi (nginx trong web → api). /health/live ở trên gọi thẳng api nên không phát hiện
# được lỗi web giữ địa chỉ api cũ (19/12/2026: mọi /api/* trả 404 dù api vẫn khỏe).
log "Kiểm tra qua web (nginx → api)"
WEB_PORT="$(grep -E '^WEB_PORT=' .env | tail -1 | cut -d= -f2- | tr -d '"\r ' || true)"
WEB_PORT="${WEB_PORT:-4444}"
web_check() {
  local code=""
  for _ in $(seq 1 12); do
    code="$(curl -s -o /dev/null -w '%{http_code}' "http://localhost:${WEB_PORT}/api/Authentication/GetLoginOptions" || true)"
    [ "$code" = "200" ] && return 0
    sleep 5
  done
  echo "web trả mã ${code:-không trả lời} cho /api/Authentication/GetLoginOptions"
  return 1
}
if ! web_check; then
  echo "→ nạp lại nginx trong web rồi thử lại"
  docker compose exec -T web nginx -s reload || docker compose restart web
  if ! web_check; then
    docker compose logs --tail 80 web || true
    exit 1
  fi
fi
echo "Web chuyển /api tới api đúng (cổng ${WEB_PORT})."

# KHT-FINAL: job (khóa đơn 20:00, hết hạn yêu cầu đặc biệt, nhắc duyệt, MRP…) phải chạy, khỏe, ĐÚNG 1 bản. Không đạt → lượt deploy báo lỗi.
log "Kiểm tra job (đúng 1 bản, đang chạy, khỏe)"
job_fail() { echo "::error::Job $1"; docker compose logs --tail 80 job || true; exit 1; }
job_ids="$(docker compose ps -q --status running job || true)"
job_count="$(printf '%s' "$job_ids" | grep -c . || true)"
[ "$job_count" = "1" ] || job_fail "phải chạy đúng 1 bản, đang có ${job_count:-0}"
job_state=""
for _ in $(seq 1 36); do   # HEALTHCHECK mỗi 60 giây (file nhịp) – chờ tối đa 3 phút
  job_state="$(docker inspect -f '{{if .State.Health}}{{.State.Health.Status}}{{else}}{{.State.Status}}{{end}}' "$job_ids" 2>/dev/null || true)"
  [ "$job_state" = "healthy" ] && break
  sleep 5
done
[ "$job_state" = "healthy" ] || job_fail "chưa khỏe sau 3 phút (trạng thái: ${job_state:-không rõ})"
echo "Job đang chạy, khỏe, đúng 1 bản. Số lần tự khởi động lại: $(docker inspect -f '{{.RestartCount}}' "$job_ids")."

# KHT-FINAL: tin Zalo tới khách chỉ đi khi container messaging bật Zalo – chỉ in bật / tắt, không in khóa.
if [ "$(docker compose exec -T messaging printenv Zalo__Enabled 2>/dev/null | tr -d '\r' || true)" = "true" ]; then
  echo "::warning::Zalo khách đang BẬT trên server này – dữ liệu thử có thể gửi tin tới khách thật. Chưa dùng thật thì đặt ZALO_ENABLED=false."
else
  echo "Zalo khách đang tắt – không có tin nào tới khách."
fi

# CICD-3: Hermes (profile "hermes") – "docker compose up -d" ở trên không đụng tới nên đổi cấu hình Hermes trong compose không bao giờ được áp
# (19/12/2026: API server Hermes không bật → "Trợ lý AI tạm thời không kết nối được"). Server có chạy Hermes thì cập nhật luôn;
# compose chỉ tạo lại container nào đổi cấu hình / image (dữ liệu Hermes nằm trong volume, không mất).
if [ -n "$(docker compose --profile hermes ps -q hermes-van-phong 2>/dev/null || true)" ]; then
  log "Cập nhật Hermes (chỉ tạo lại container đổi cấu hình)"
  docker compose --profile hermes up -d hermes-van-phong   # AI-28.11 go-hermes: chỉ còn Hermes cho CSKH Zalo

  log "Kiểm tra Hermes CSKH (Zalo khách): api → API server Hermes"
  hermes_fail=0
  for hp in hermes-van-phong:8644; do
    code=""
    for _ in $(seq 1 24); do   # Hermes khởi động chậm – chờ tối đa 2 phút mỗi container
      code="$(docker compose exec -T api curl -s -m 3 -o /dev/null -w '%{http_code}' "http://${hp}/v1/models" || true)"
      case "$code" in ""|000) sleep 5 ;; *) break ;; esac
    done
    case "$code" in
      ""|000) echo "  ${hp}: KHÔNG kết nối được"; hermes_fail=1 ;;
      *)      echo "  ${hp}: có trả lời (HTTP ${code})" ;;
    esac
  done
  if [ "$hermes_fail" = "1" ]; then
    docker compose --profile hermes logs --tail 40 hermes-van-phong || true
    # Không làm hỏng lượt deploy (lõi DELI-CARE vẫn chạy, Hỏi nhanh vẫn dùng được) – chỉ cảnh báo vàng trên GitHub Actions.
    echo "::warning::Hermes CSKH chưa kết nối được từ api – Zalo khách chưa trả lời AI được, xem log Hermes ở trên"
  fi
fi

# AI-28.11: lõi trợ lý (toolgateway) – trợ lý nội bộ. 503 = chưa đặt ANTHROPIC_API_KEY cho toolgateway (Hỏi nhanh vẫn chạy).
code="$(docker compose exec -T api curl -s -m 5 -o /dev/null -w '%{http_code}' http://toolgateway:8080/v1/models || true)"
case "$code" in
  200) echo "Lõi trợ lý sẵn sàng (toolgateway /v1/models 200)." ;;
  *)   echo "::warning::Lõi trợ lý chưa sẵn sàng (toolgateway /v1/models HTTP ${code:-000}) – kiểm ANTHROPIC_API_KEY / mạng ra api.anthropic.com" ;;
esac

log "Dọn image cũ không còn dùng"
docker image prune -f >/dev/null || true

echo
echo "Xong: $(git rev-parse --short HEAD) đang chạy trên server."
