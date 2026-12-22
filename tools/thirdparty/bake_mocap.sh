#!/usr/bin/env bash
# ينقل حركات حزمة الكورة (اللي نزلها fetch_mocap.sh) لهيكل لاعبنا، داخل مجلد Unity وقت البناء فقط.
# الناتج (FootballerMocap.fbx + FootballerMocapTimings.json) في .gitignore: ما ينرفع ولا ينشر لحاله أبداً.
# لو الحزمة مو موجودة أو صار خطأ، نكمل بدونها: اللعبة ترجع لحركاتها القديمة (MocapLibrary).
set -uo pipefail
PACK="${1:-/tmp/mocap}"
CHAR=unity/Assets/Game/Presentation/Resources/Characters
if [ ! -d "$PACK" ]; then echo "::notice::No mocap pack; the build keeps the stock clips."; exit 0; fi
start=$(date +%s)
pip install -q -r tools/thirdparty/requirements-bake.txt || { echo "::warning::bpy install failed; stock clips."; exit 0; }
if python tools/thirdparty/bake_mocap.py --pack "$PACK" --target "$CHAR/Footballer.fbx" \
     --out "$CHAR/FootballerMocap.fbx" --timings "$CHAR/FootballerMocapTimings.json" 2>&1 | grep -E '^\[mocap\]|Error|Traceback'; then :; fi
size=$(stat -c %s "$CHAR/FootballerMocap.fbx" 2>/dev/null || echo 0)
echo "mocap fbx: $size bytes"
if [ ! -s "$CHAR/FootballerMocap.fbx" ] || [ ! -s "$CHAR/FootballerMocapTimings.json" ] || [ "$size" -gt 20000000 ]; then
  echo "::warning::mocap bake failed; the build keeps the stock clips."
  rm -f "$CHAR"/FootballerMocap*
fi
rm -rf "$PACK"
echo "mocap bake took $(( $(date +%s) - start ))s"
