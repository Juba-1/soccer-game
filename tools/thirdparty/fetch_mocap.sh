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
curl -fsSL --retry 3 -o "$tmp/pack.zip" "$MOCAP_PACK5_URL"
# الملف لازم يكون zip فعلاً (مو صفحة HTML لو الرابط تغير)
if ! unzip -tq "$tmp/pack.zip" >/dev/null; then echo "::error::mocap pack download is not a valid zip"; exit 1; fi
mkdir -p "$DEST"
unzip -q -o "$tmp/pack.zip" -d "$DEST"
rm -rf "$tmp"
echo "mocap pack: $(find "$DEST" -iname '*.fbx' | wc -l) FBX files in $DEST"
