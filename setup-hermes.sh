#!/usr/bin/env bash
# DELICARE – bật Trợ lý AI (3 container Hermes) trên server đã chạy xong setup-server.sh. Chạy lại bao nhiêu lần cũng được.
#   bash setup-hermes.sh
# Việc script làm:
#   1. .env: sinh 13 khóa agent (AGENT_KEY_<MÃ>) + HERMES_API_KEY còn trống; hỏi khóa Anthropic và token bot Trợ lý (nếu chưa có); thêm "hermes" vào COMPOSE_PROFILES.
#   2. Mỗi container Hermes: chép app-delicare-agents/hermes/<nhóm>.config.example.yaml → /opt/data/config.yaml (bản cũ giữ ở config.yaml.bak),
#      SOUL.md của từng agent → skills/delicare-<mã>/SKILL.md (VIVI thêm /opt/data/SOUL.md). Không có token bot Trợ lý → tắt Telegram trong config của hermes-vivi.
#   3. docker compose up -d (api / toolgateway nhận khóa mới, 3 container Hermes chạy nền).
# CHƯA làm: lịch việc "mode: ai" (app-delicare-agents/README.md bước 3 – cần node để sinh lệnh cron).
# Khóa chỉ nằm trong .env trên server (không commit, không in ra màn hình).
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
umask 077

die() { echo "LỖI: $*" >&2; exit 1; }
[ -f .env ] || die "chưa có .env – chạy 'bash setup-server.sh' trước."
docker compose version >/dev/null 2>&1 || die "chưa cài Docker (cần lệnh 'docker compose')."

get_env() { { grep -E "^$1=" .env || true; } | head -n 1 | cut -d= -f2- | tr -d '\r'; }
# Đặt KEY=VALUE: thay dòng có sẵn (kể cả "# KEY=") hoặc thêm cuối file. Giá trị đi qua biến môi trường của awk nên ký tự đặc biệt không bị hiểu sai.
set_env() {
  K="$1" V="$2" awk 'BEGIN { k = ENVIRON["K"]; v = ENVIRON["V"] }
    !done && $0 ~ ("^#? ?" k "=") { print k "=" v; done = 1; next }
    { print }
    END { if (!done) print k "=" v }' .env > .env.tmp
  cat .env.tmp > .env
  rm -f .env.tmp
}

# ---- 1. Khóa ----
NEW=0
for A in VIVI KNOW KITCHEN QA LOG PKG WH SALES PLAN PROC HR ACC CSKH; do
  if [ -z "$(get_env "AGENT_KEY_$A")" ]; then set_env "AGENT_KEY_$A" "$(openssl rand -hex 32)"; NEW=$((NEW + 1)); fi
done
if [ -z "$(get_env HERMES_API_KEY)" ]; then set_env HERMES_API_KEY "$(openssl rand -hex 32)"; NEW=$((NEW + 1)); fi
echo "== Khóa agent / Hermes: sinh mới $NEW khóa (khóa đã có giữ nguyên)."

# Khóa / token truyền qua biến môi trường của chính lệnh chạy (không phải gõ từng cái):
#   ANTHROPIC_API_KEY='...' TELEGRAM_BOT_TOKEN_TRO_LY='...' TELEGRAM_VH_TOKEN='...' TELEGRAM_VH_USERNAME='...' TELEGRAM_DH_TOKEN='...' TELEGRAM_DH_USERNAME='...' bash setup-hermes.sh
for K in ANTHROPIC_API_KEY TELEGRAM_BOT_TOKEN_TRO_LY TELEGRAM_VH_TOKEN TELEGRAM_VH_USERNAME TELEGRAM_DH_TOKEN TELEGRAM_DH_USERNAME; do
  V="${!K:-}"
  if [ -n "$V" ]; then set_env "$K" "$V"; echo "== .env: đã ghi $K"; fi
done
# Bot Vận hành / Điều hành (container messaging): có token thì cần khóa client + mã băm + khóa ký mã liên kết – tự sinh nếu còn trống.
if [ -n "$(get_env TELEGRAM_VH_TOKEN)$(get_env TELEGRAM_DH_TOKEN)" ]; then
  if [ -z "$(get_env MESSAGING_CLIENT_KEY)" ]; then
    MK="$(openssl rand -hex 32)"
    set_env MESSAGING_CLIENT_KEY "$MK"
    set_env MESSAGING_CLIENT_KEY_HASH "$(printf %s "$MK" | sha256sum | cut -d' ' -f1)"
  fi
  [ -n "$(get_env MESSAGING_LINK_SIGNING_KEY)" ] || set_env MESSAGING_LINK_SIGNING_KEY "$(openssl rand -hex 32)"
fi

if [ -z "$(get_env ANTHROPIC_API_KEY)" ]; then
  read -rsp "Dán khóa API Anthropic (sk-ant-..., không hiện khi gõ) rồi Enter: " AK; echo
  [ -n "$AK" ] || die "cần khóa API Anthropic – Hermes không chạy được nếu thiếu."
  set_env ANTHROPIC_API_KEY "$AK"
fi
if [ -z "$(get_env TELEGRAM_BOT_TOKEN_TRO_LY)" ]; then
  read -rsp "Dán token bot Telegram Trợ lý (lấy từ @BotFather) – Enter để bỏ qua, chỉ dùng chat trên web: " TK; echo
  [ -z "$TK" ] || set_env TELEGRAM_BOT_TOKEN_TRO_LY "$TK"
fi
TG_OFF=0
[ -n "$(get_env TELEGRAM_BOT_TOKEN_TRO_LY)" ] || TG_OFF=1

PROFILES="$(get_env COMPOSE_PROFILES)"
case ",$PROFILES," in
  *,hermes,*) ;;
  *) set_env COMPOSE_PROFILES "${PROFILES:+$PROFILES,}hermes" ;;
esac

# ---- 2. Cấu hình từng container (chạy sh trong chính image Hermes, ghi vào volume riêng của container đó) ----
# Danh sách agent của nhóm đọc từ chính tệp mẫu (các dòng X-Agent-Code) – không ghi cứng ở đây.
INNER='set -e
D="${HD:-/opt/data}"; S="${HS:-/opt/app-delicare-agents}"
T="$S/hermes/$HERMES_GROUP.config.example.yaml"
[ -f "$T" ] || { echo "Không thấy $T" >&2; exit 1; }
mkdir -p "$D/skills"
[ ! -f "$D/config.yaml" ] || cp "$D/config.yaml" "$D/config.yaml.bak"
cp "$T" "$D/config.yaml"
if [ "$TG_OFF" = "1" ]; then sed -i "/^platforms:/,/^api_server:/ s/enabled: true/enabled: false/" "$D/config.yaml"; fi
N=0
for A in $(grep -o "X-Agent-Code: [A-Z]*" "$T" | cut -d" " -f2); do
  L=$(echo "$A" | tr "[:upper:]" "[:lower:]")
  mkdir -p "$D/skills/delicare-$L"
  { printf -- "---\nname: delicare-%s\ndescription: \"%s\"\n---\n\n" "$L" "$(head -n 1 "$S/$A/SOUL.md" | sed "s/^# *//" | tr -d "\r\"")"; cat "$S/$A/SOUL.md"; } > "$D/skills/delicare-$L/SKILL.md"
  N=$((N + 1))
done
[ "$HERMES_GROUP" != "vivi" ] || cp "$S/VIVI/SOUL.md" "$D/SOUL.md"
chmod -R a+rX "$D/config.yaml" "$D/skills"
chown -R "$(stat -c %u:%g "$D")" "$D/config.yaml" "$D/skills" 2>/dev/null || true
echo "   $HERMES_GROUP: config.yaml + $N kỹ năng"'

echo "== Cấu hình 3 container Hermes (lần đầu phải tải image, chờ vài phút)..."
for G in vivi van-hanh van-phong; do
  docker compose run --rm --no-deps -T --entrypoint sh -e TG_OFF="$TG_OFF" "hermes-$G" -c "$INNER" \
    || die "không cấu hình được hermes-$G (xem lỗi phía trên)."
done

# ---- 3. Chạy ----
docker compose up -d
docker compose ps
echo
echo "== Xong phần máy chủ. Kiểm tra:  docker compose logs --tail 30 hermes-vivi"
echo "   Trên web: Trung tâm Agent > Bot Trợ lý: đặt tên bot + Bật;  Phân quyền: cấp mục 'Dùng bot Trợ lý' cho người được hỏi."
[ "$TG_OFF" = "0" ] || echo "   Chưa có token bot Trợ lý → Telegram đang tắt, chỉ chat trên web. Có token thì chạy lại: bash setup-hermes.sh"
