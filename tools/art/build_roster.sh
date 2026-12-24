#!/usr/bin/env bash
# يبني ملف الأطقم (Footballer + رؤوس وقطع شخصيات علي الست، D-081) داخل مجلد Unity وقت البناء.
# الناتج (Resources/Characters/Roster/FootballerKit.fbx) في .gitignore: ~13MB يتولد من سكربت ثابت، فما نكبر تاريخ المستودع.
# لو صار أي خطأ نكمل بدونه: اللعبة ترجع لـFootballer.fbx والشخصيات تطلع بالرأس البديل (PlayerAvatar).
# اختياري: مجلد لصور المعاينة (Blender Cycles على المعالج، ~1 دقيقة) للمقارنة مع الرسومات.
set -uo pipefail
SHEETS="${1:-}"
CHAR=unity/Assets/Game/Presentation/Resources/Characters
OUT="$CHAR/Roster/FootballerKit.fbx"
start=$(date +%s)
if head -c 200 "$CHAR/Footballer.fbx" | grep -q "git-lfs"; then echo "::warning::Footballer.fbx is an LFS pointer; no kit."; exit 0; fi
pip install -q -r tools/thirdparty/requirements-bake.txt || { echo "::warning::bpy install failed; no kit."; exit 0; }
mkdir -p "$CHAR/Roster" /tmp/roster
python tools/art/build_roster.py -- "$CHAR/Footballer.fbx" "$OUT" /tmp/roster/report.json /tmp/roster/FootballerKit.blend > /tmp/roster/build.log 2>&1
grep -E '^\[roster\]|Error|Traceback' -A3 /tmp/roster/build.log
size=$(stat -c %s "$OUT" 2>/dev/null || echo 0)
echo "kit fbx: $size bytes"
if [ ! -s "$OUT" ] || [ "$size" -gt 40000000 ]; then
  echo "::warning::roster kit build failed; the game uses the stock player."
  rm -rf "$CHAR/Roster"
  exit 0
fi
if [ -n "$SHEETS" ]; then
  pip install -q pillow || true
  python tools/art/roster_preview.py -- /tmp/roster/FootballerKit.blend /tmp/roster/tiles > /tmp/roster/preview.log 2>&1 || grep -A5 Traceback /tmp/roster/preview.log
  python tools/art/roster_sheet.py /tmp/roster/tiles "$SHEETS" || true
  cp /tmp/roster/report.json "$SHEETS/" 2>/dev/null || true
fi
echo "roster kit took $(( $(date +%s) - start ))s"
