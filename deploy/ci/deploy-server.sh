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

log "Dọn image cũ không còn dùng"
docker image prune -f >/dev/null || true

echo
echo "Xong: $(git rev-parse --short HEAD) đang chạy trên server."
