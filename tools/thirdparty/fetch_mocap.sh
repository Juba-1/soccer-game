#!/usr/bin/env bash
# يجيب حزمة حركات الكورة (Anderson Rohr, Free mocap pack 05: Soccer) من رابط مشتريات علي في Gumroad.
# الرخصة تسمح باستخدامها داخل اللعبة (تجاري)، وتمنع نشرها كحزمة لحالها:
# فما تنحفظ في git (المستودع عام)، وتنزل وقت البناء فقط من سر MOCAP_PACK5_URL.
set -euo pipefail
DEST="${1:-unity/Assets/ThirdParty/RohrMocap}"
if [ -z "${MOCAP_PACK5_URL:-}" ]; then
  echo "::notice::MOCAP_PACK5_URL not set; building without the soccer mocap pack."
  exit 0
fi
tmp=$(mktemp -d)
info=$(curl -sSL --retry 3 -A "Mozilla/5.0" -o "$tmp/pack.zip" -w '%{http_code} %{content_type} %{size_download} %{url_effective}' "$MOCAP_PACK5_URL")
# الملف لازم يكون zip فعلاً (مو صفحة HTML لو الرابط تغير). السجل عام: نطبع النوع والحجم واسم الموقع بس، بدون الرابط
if ! unzip -tq "$tmp/pack.zip" >/dev/null 2>&1; then
  set -- $info
  host=$(printf '%s' "${4:-}" | sed -E 's#^https?://([^/?]+).*#\1#')
  hints=$(grep -oiE 'confirm|log in|sign in|expired|not found|verify' "$tmp/pack.zip" 2>/dev/null | tr 'A-Z' 'a-z' | sort -u | tr '\n' ' ')
  # تشخيص مؤقت: أسماء حقول النموذج ومساراته فقط (بدون قيم)
  echo "forms: $(grep -oE '<form[^>]*>' "$tmp/pack.zip" | sed -E 's/value="[^"]*"//g' | head -5 | tr '\n' ' ')"
  echo "inputs: $(grep -oE 'name=\\?"[a-zA-Z_\[\]]+' "$tmp/pack.zip" | sort -u | head -20 | tr '\n' ' ')"
  echo "paths: $(grep -oE '"/[a-z_]+(/[a-z_]+)*"' "$tmp/pack.zip" | sort -u | head -30 | tr '\n' ' ')"
  echo "keys: $(grep -oE '&quot;[a-z_]+&quot;:' "$tmp/pack.zip" | sort -u | head -60 | tr '\n' ' ')"
  echo "::error::mocap pack download is not a valid zip (http $1, type $2, $3 bytes, from $host, page words: $hints)"
  exit 1
fi
mkdir -p "$DEST"
unzip -q -o "$tmp/pack.zip" -d "$DEST"
rm -rf "$tmp"
echo "mocap pack: $(find "$DEST" -iname '*.fbx' | wc -l) FBX files in $DEST"
