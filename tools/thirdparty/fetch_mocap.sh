#!/usr/bin/env bash
# يجيب حزمة حركات الكورة (Anderson Rohr, Free mocap pack 05: Soccer, مجانية) من رابط مشتريات علي في Gumroad.
# الرخصة تسمح باستخدامها داخل اللعبة (تجاري)، وتمنع نشرها كحزمة لحالها:
# فما تنحفظ في git (المستودع عام)، وتنزل وقت البناء فقط من الأسرار MOCAP_PACK5_URL و MOCAP_PACK5_EMAIL.
# Gumroad يطلب تأكيد إيميل الشراء من جهاز جديد: نرسله لنفس نموذج صفحته (POST /confirm-redirect). علي وافق على هذا.
set -euo pipefail
DEST="${1:-unity/Assets/ThirdParty/RohrMocap}"
if [ -z "${MOCAP_PACK5_URL:-}" ]; then
  echo "::notice::MOCAP_PACK5_URL not set; building without the soccer mocap pack."
  exit 0
fi
UA="Mozilla/5.0 (X11; Linux x86_64) soccer-game-ci"
token=$(printf '%s' "$MOCAP_PACK5_URL" | sed -E 's#.*/r/([^/?]+).*#\1#')
echo "::add-mask::$token"
[ -n "${MOCAP_PACK5_EMAIL:-}" ] && echo "::add-mask::$MOCAP_PACK5_EMAIL"
tmp=$(mktemp -d); jar="$tmp/cookies"
get() { curl -sSL --retry 3 -A "$UA" -c "$jar" -b "$jar" -o "$tmp/pack.zip" -w '%{http_code} %{content_type} %{size_download}' "$MOCAP_PACK5_URL"; }
is_zip() { unzip -tq "$tmp/pack.zip" >/dev/null 2>&1; }
info=$(get)
if ! is_zip && grep -qi confirm "$tmp/pack.zip" && [ -n "${MOCAP_PACK5_EMAIL:-}" ]; then
  csrf=$(grep -oE 'name="csrf-token" content="[^"]+"' "$tmp/pack.zip" | head -1 | sed -E 's/.*content="([^"]+)"/\1/')
  [ -n "$csrf" ] && echo "::add-mask::$csrf"
  code=$(curl -sS -A "$UA" -c "$jar" -b "$jar" -o /dev/null -w '%{http_code}' \
    -H "Referer: https://gumroad.com/confirm" \
    --data-urlencode "authenticity_token=$csrf" --data-urlencode "id=$token" \
    --data-urlencode "email=$MOCAP_PACK5_EMAIL" --data-urlencode "destination=" --data-urlencode "display=" \
    https://gumroad.com/confirm-redirect)
  echo "email confirm answered http $code (csrf token found: $([ -n "$csrf" ] && echo yes || echo no))"
  info=$(get)
fi
if ! is_zip; then
  hints=$(grep -oiE 'confirm|wrong email|log in|expired|not found' "$tmp/pack.zip" 2>/dev/null | tr 'A-Z' 'a-z' | sort -u | tr '\n' ' ')
  echo "::error::mocap pack download is not a valid zip ($info; page words: $hints)"
  exit 1
fi
mkdir -p "$DEST"
unzip -q -o "$tmp/pack.zip" -d "$DEST"
rm -rf "$tmp"
echo "mocap pack: $(find "$DEST" -iname '*.fbx' | wc -l) FBX files in $DEST"
