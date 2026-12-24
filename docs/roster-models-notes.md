# ملاحظات شغل شخصيات القائمة 3D (فرع feature/roster-models، D-081)

## المحلي
- Footballer.fbx الحقيقي (LFS): `curl -L -o /tmp/Footballer.fbx https://media.githubusercontent.com/media/Juba-1/soccer-game/main/unity/Assets/Game/Presentation/Resources/Characters/Footballer.fbx`
- بناء: `python tools/art/build_roster.py -- /tmp/Footballer.fbx out/FootballerKit.fbx out/report.json out/FootballerKit.blend`
- صور: `python tools/art/roster_preview.py -- out/FootballerKit.blend out/tiles` ثم `python3 tools/art/roster_sheet.py out/tiles out/sheets [مجلد رسومات علي للمقارنة المحلية فقط]`

## الحالة
- الست مبنيين، المثلثات 6.3-9.5 ألف.
- Unity: Look.Kit، PlayerAvatar يختار القطع، KitPalette، سطح متوهج، import للملف، اختبارات RosterKitTests، ?showcase=.
- CI: build_roster.sh في وظيفتي unity (والصور في build-webgl ← shots/roster).

## الخطوة الجاية
- أشوف نتيجة أول CI بـ[unity] (الاختبارات، البناء، roster_*.png و shots/roster).
