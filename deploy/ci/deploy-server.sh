#!/usr/bin/env bash
# CICD-1: cập nhật server dev / test – GitHub Actions (.github/workflows/deploy-server.yml) gửi script này qua SSH:
#   ssh user@server 'bash -s -- <thư mục repo> <nhánh> <cho phép migrate 0|1>' < deploy/ci/deploy-server.sh
# Làm đúng việc anh vẫn làm tay: git pull nhánh + docker compose up -d --build (docker-compose.yml gốc, .env gốc trên server).
#
# An toàn:
#   - Repo trên server có sửa tay (tệp đã theo dõi) → DỪNG, không ghi đè.
#   - Chỉ tiến nhanh (fast-forward). Lịch sử lệch → DỪNG.
#   - Có migration MỚI trong DB/migrations mà chưa cho phép → DỪNG TRƯỚC khi đổi code (server giữ nguyên bản đang chạy).
#     Cho phép = chạy tay workflow, đánh dấu "Cho phép chạy migration" → DB_AUTO_MIGRATE=1 (db-sync tự backup trước, DB_BACKUP_BEFORE_MIGRATE=1).
#   - Build image xong mới thay container: build lỗi thì bản cũ vẫn chạy.
set -euo pipefail

REPO_DIR="${1:?Thiếu thư mục repo trên server}"
BRANCH="${2:-product}"
ALLOW_MIGRATE="${3:-0}"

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
  if [ "$ALLOW_MIGRATE" != "1" ]; then
    echo
    echo "CHƯA cho phép chạy migration → dừng, server giữ nguyên bản cũ."
    echo "Vào GitHub → Actions → deploy-server → Run workflow, đánh dấu 'Cho phép chạy migration' (db-sync backup DB trước khi chạy)."
    exit 1
  fi
  echo "Đã cho phép → DB_AUTO_MIGRATE=1 cho lần chạy này (db-sync backup trước)."
  export DB_AUTO_MIGRATE=1   # biến môi trường shell được ưu tiên hơn .env khi compose đọc cấu hình
else
  echo "Không có migration mới."
fi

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
