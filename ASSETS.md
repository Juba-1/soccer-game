# سجل الأصول

| الأصل | الملف | المصدر | الرخصة | يحتاج ذكر اسم؟ |
|---|---|---|---|---|
| شخصية لاعب كرة القدم (هيكل + قمصان + شورت + حذاء + 6 رؤوس + 18 حركة) | `unity/Assets/Game/Presentation/Resources/Characters/Footballer.fbx` | مركّبة بـ`tools/art/build_footballer.py` من Quaternius "Ultimate Modular Men" (Feb 2022)، نسخ glTF من صفحة الحزمة الرسمية quaternius.com/packs/ultimatemodularcharacters.html | CC0 1.0 (`licenses/Quaternius-UltimateModularMen-CC0.txt`) | لا (اختياري: Quaternius) |
| خط الواجهة Russo One | `unity/Assets/Game/Presentation/Resources/Fonts/RussoOne.ttf` | Google Fonts (github.com/google/fonts، ofl/russoone) | SIL Open Font License 1.1 (`licenses/RussoOne-OFL.txt`) | لا (الرخصة مرفقة) |
| الملعب والمدرجات والجمهور واللوحات والمرمى والكرة والسماء | مولدة بالكود: `Presentation/View/Art/StadiumBuilder.cs` + `Resources/Shaders/*.shader` | من صنعنا | ملكنا | لا |
| شخصية اللاعب الأول (HeroP1): مجسم + خامة | `unity/Assets/Game/Presentation/Resources/Characters/HeroP1.fbx`, `HeroP1_Color.jpg` | ولّدها علي بـTripo3D (tripo3d.ai) بهيكلها وحركاتها (ملف `football_character_animation_library.blend` من علي، خارج الريبو). جهزناها بـ`tools/art/build_hero.py`، و5 حركات منقولة من لاعبنا (Quaternius، CC0) | **يحتاج تأكيد:** حقوق الاستخدام التجاري في Tripo تعتمد على خطة الحساب وقت التوليد. لازم نتأكد قبل أي نشر. ولازم نصرّح في Steam بأن فيه محتوى مولد بالذكاء الاصطناعي | حسب الخطة |
| مجسمات ملعب النار: الجروف، البركان، العمود الصخري | `unity/Assets/Game/Presentation/Resources/Arenas/Fire/*.fbx` | مولدة بالكود في Blender: `tools/art/build_fire_arena.py` (ضجيج رياضي، بدون أصول خارجية) | ملكنا | لا |
| الحمم والنار والجمر والمؤثرات ووهج الشاشة | `Resources/Shaders/{Lava,Flame,Rock,Particle,PostFx}.shader` + `View/Fx/` | من صنعنا (رسم رياضي، بدون خامات) | ملكنا | لا |
