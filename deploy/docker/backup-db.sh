#!/usr/bin/env bash
# Sao lưu hằng đêm DB của container SQL Server (service "db", profile "db" trong docker-compose.production.yml) – chạy cùng giờ backup-volumes.sh.
#   bash deploy/docker/backup-db.sh <tên project compose: delicare-prod> [thư mục đích] [số ngày giữ] [tên DB]
#   cron (02:00 hằng đêm, giữ 14 ngày):  0 2 * * *  cd /opt/delicare && bash deploy/docker/backup-db.sh delicare-prod /backup/delicare 14 >> /var/log/delicare-backup.log 2>&1
# Kết quả: <thư mục đích>/<DB>-<ngày-giờ>.bak.gz (bản full, có CHECKSUM). Nên chép thêm ra ngoài server (máy khác / lưu trữ đám mây).
# Khôi phục: gunzip → docker cp vào container:/var/opt/mssql/backup/ → RESTORE DATABASE ... FROM DISK (dừng api / job / toolgateway trước).
# Không chứa bí mật: mật khẩu sa lấy từ biến MSSQL_SA_PASSWORD có sẵn trong container (đã đổi mật khẩu sa trong SQL Server → cập nhật production.env rồi tạo lại container db).
# D-61: tệp .bak này chỉ để khôi phục trên SQL Server 2022; không dùng để chuyển dữ liệu sang máy khác phiên bản.
set -euo pipefail
PROJECT="${1:?Thiếu tên project compose (vd delicare-prod)}"
DEST="${2:-/backup/delicare}"
KEEP="${3:-14}"
DB="${4:-AppDelicare}"
case "$DB" in *[!A-Za-z0-9_]*) echo "[backup-db] tên DB không hợp lệ: $DB" >&2; exit 2 ;; esac
STAMP="$(date +%Y%m%d-%H%M)"
FILE="${DB}-${STAMP}.bak"
CID="$(docker ps -q --filter "label=com.docker.compose.project=${PROJECT}" --filter "label=com.docker.compose.service=db" | head -n 1)"
[ -n "$CID" ] || { echo "[backup-db] LỖI: không thấy container db đang chạy của project ${PROJECT}" >&2; exit 1; }
mkdir -p "$DEST"
docker exec "$CID" mkdir -p /var/opt/mssql/backup
# Mật khẩu qua SQLCMDPASSWORD trong container – không lộ trên dòng lệnh của server.
docker exec "$CID" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -Q "$1"' _ \
  "BACKUP DATABASE [${DB}] TO DISK = N'/var/opt/mssql/backup/${FILE}' WITH INIT, CHECKSUM;" \
  || { echo "[backup-db] LỖI: BACKUP DATABASE ${DB} thất bại" >&2; exit 1; }
docker cp "${CID}:/var/opt/mssql/backup/${FILE}" "${DEST}/${FILE}"
docker exec "$CID" rm -f "/var/opt/mssql/backup/${FILE}"
gzip -f "${DEST}/${FILE}"
echo "[backup-db] ${DB} → ${DEST}/${FILE}.gz ($(du -h "${DEST}/${FILE}.gz" | cut -f1))"
find "$DEST" -maxdepth 1 -name "${DB}-*.bak.gz" -mtime "+${KEEP}" -print -delete | sed 's/^/[backup-db] xóa bản cũ: /'
