# ملاحظات شغل شخصيات القائمة 3D (فرع feature/roster-models، D-081)

## المحلي
- Footballer.fbx الحقيقي (LFS): `curl -L -o /tmp/Footballer.fbx https://media.githubusercontent.com/media/Juba-1/soccer-game/main/unity/Assets/Game/Presentation/Resources/Characters/Footballer.fbx`
- بناء: `python tools/art/build_roster.py -- /tmp/Footballer.fbx out/FootballerKit.fbx out/report.json out/FootballerKit.blend`
- صور: `python tools/art/roster_preview.py -- out/FootballerKit.blend out/tiles` ثم `python3 tools/art/roster_sheet.py out/tiles out/sheets [مجلد رسومات علي للمقارنة المحلية فقط]`

## الحالة
- الست مبنيين، المثلثات 6.3-9.5 ألف.
- Unity: Look.Kit، PlayerAvatar يختار القطع، KitPalette، سطح متوهج، import للملف، اختبارات RosterKitTests، ?showcase=.
- CI: build_roster.sh في وظيفتي unity (والصور في build-webgl ← shots/roster).

## سجل
- CI 1 (cb2f232): ملف الأطقم انبنى في CI (13MB، 16 ث) وصور Blender انرفعت؛ Unity فشل بخطأ تجميع في الاختبار (HeadFor كان داخل RosterCharacter). انصلح.
- بعدها: أوزان ثابتة للقطع على الذراع والساق (الأوزان المنقولة لوت بوت سليت وحطت كفوف ماجمو على الكوع)، مركز الساق من العظام،
  واقي الساق نص وزنه مع القدم تحت (حركات Quaternius تلف عظمة الساق)، واقي الركبة بنفس أوزان جلد الركبة، شيل حلقات الواقي.

- CI 3 (ushanka): اختبارات Unity 184/184 (RosterKitTests شغالة مع الملف)؛ البناء رفض لأن صور roster-sheets انكتبت داخل المستودع (فرع "dirty") ← صارت في /tmp. Unity رمى وجوه self-intersecting في قميص ماجمو/توندرا (وجوه القص الكبيرة بعد النفخ) ← تتقسم مثلثات.

- CI 4 (51509486673): كله أخضر: اختبارات Unity 184/184، البناء، المعاينة. داخل اللعبة الست يطلعون بقطعهم وطبعة الطقم والأرقام (shots/roster_*.png)، وماجمو بالكاب في المباراة (style_close_0). صور Blender في shots/roster/.
- بعده: كاميرا صف الشخصيات أقرب، ووضعية الركلة من مقطع Quaternius.

## الخطوة الجاية
- أشوف CI 2 بـ[unity]: الاختبارات، البناء، roster_*.png (داخل اللعبة) و shots/roster (Blender).
