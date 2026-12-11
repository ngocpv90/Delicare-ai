#!/usr/bin/env bash
# DELICARE – cài nhanh trên server Linux đã có Docker: web + API + job + SQL Server 2022, tất cả trong Docker (docker-compose.yml ở gốc repo).
#   Lần đầu:        bash setup-server.sh     (tự tạo .env với mật khẩu ngẫu nhiên, rồi dựng toàn bộ)
#   Cập nhật bản mới: git pull && bash setup-server.sh     (.env đã có thì giữ nguyên, chỉ build + chạy lại)
# Mật khẩu / khóa chỉ nằm trong .env trên server (không commit, không in ra màn hình).
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"

docker compose version >/dev/null 2>&1 || { echo "LỖI: chưa cài Docker (cần lệnh 'docker compose')." >&2; exit 1; }

# Đặt KEY=VALUE trong .env: thay dòng có sẵn (kể cả đang bị chú thích "# KEY=") hoặc thêm cuối file. VALUE chỉ gồm chữ / số / , nên an toàn với sed.
set_env() {
  if grep -qE "^#? ?$1=" .env; then
    sed -i -E "0,/^#? ?$1=.*/s//$1=$2/" .env
  else
    printf '%s=%s\n' "$1" "$2" >> .env
  fi
}

if [ ! -f .env ]; then
  cp .env.example .env
  chmod 600 .env
  set_env COMPOSE_PROFILES "db,job"
  set_env DB_SERVER "db"
  set_env DB_NAME "AppDelicare"
  set_env DB_USER "sa"
  set_env DB_PASSWORD "Dl1$(openssl rand -hex 12)"        # đủ chữ hoa + chữ thường + số theo yêu cầu của SQL Server
  set_env JWT_SIGNING_KEY "$(openssl rand -hex 32)"
  set_env ADMIN_PASSWORD "Dl1$(openssl rand -hex 6)"
  echo "== Đã tạo .env (mật khẩu ngẫu nhiên)."
else
  echo "== .env đã có – giữ nguyên."
fi

docker compose up -d --build
docker compose ps
WEB_PORT="$(grep -E '^WEB_PORT=' .env | cut -d= -f2)"
echo
echo "== Xong. Mở:  http://<IP server>:${WEB_PORT:-4444}"
echo "   Đăng nhập: admin – mật khẩu xem bằng lệnh:  grep ADMIN_PASSWORD .env   (đổi sau khi đăng nhập)"
echo "   Xem log tạo database:  docker compose logs db-sync | tail -20"
