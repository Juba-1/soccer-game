# خريطة الكود (Architecture)

الهدف: أي تعديل مستقبلي تعرف مكانه بالضبط، وتعرف وش تلمس ووش ما تلمس.

## الفكرة كلها في سطرين

```
مدخلات (كيبورد / يد / ذكاء اصطناعي / شبكة / إعادة)
        │  FrameInput فقط
        ▼
   Simulation  ──►  MatchState  ──►  Presentation (رسم، كاميرا، صوت، مؤثرات)
 (منطق حتمي)       (الحقيقة)          (يقرأ فقط، ما يغير شي)
```

- **المحاكاة** تاخذ مدخلات وتطلع حالة. ما تعرف Unity ولا الوقت الحقيقي ولا الشبكة.
- **العرض** يقرأ الحالة ويرسمها. ممنوع يغير الحالة. أي شي يغير المباراة لازم يمر كمدخلات.

## المجلدات

| المكان | وش فيه | القاعدة |
|---|---|---|
| `Simulation/Core/` | الأرقام الثابتة الفاصلة `Fixed`، المتجهات، المولد العشوائي، البصمة، الساعة | أساس الحتمية. نادراً ما تنلمس. أي تغيير هنا يكسر الإعادات القديمة. |
| `Simulation/Config/` | `MatchConfig`: **كل** أرقام اللعب | تبغى تعدل سرعة أو قوة أو زمن؟ هنا فقط. |
| `Simulation/Input/` | `PlayerInput`, `FrameInput`, `InputButtons` | الطريق الوحيد لدخول المحاكاة. زر جديد = بت جديد في آخر القائمة. |
| `Simulation/State/` | `MatchState`, `PlayerState`, `BallState` | بيانات بدون منطق. حقل جديد = لازم يدخل في `CopyFrom` و`ComputeHash`. |
| `Simulation/AI/` | الذكاء الاصطناعي: `Steering` (هدف ← عصا)، `OffBallPositioning` (الزملاء اللي بدون يد)، `CpuController` (خصم الكمبيوتر: يد تحكم كاملة) | يطلع `PlayerInput` بس، ما يغير الحالة (D-010). أرقامه في `MatchConfig.Ai`. |
| `Simulation/Systems/` | نظام لكل مسؤولية (حركة، تصادم، كرة، استحواذ…) | نظام جديد = ملف جديد هنا + سطر في `MatchSimulation.Step`. |
| `Simulation/MatchSimulation.cs` | ترتيب تشغيل الأنظمة كل خطوة | المكان الوحيد اللي يحدد الترتيب. |
| `Simulation/Replay/` | تسجيل المدخلات وإعادة المباراة | |
| `Simulation/Netcode/` | `RollbackSession`: الأونلاين (توقع، رجوع، إعادة حساب) | ما يعرف شي عن الشبكة نفسها؛ الناقل (Steam) يعطيه الحزم وياخذ منه. |
| `Presentation/Match/` | `MatchRunner`: التوقيت (خطوات ثابتة + رسم ناعم بينها). `LaunchOptions`: خيارات الرابط (`?arena=fire|classic&demo=1&cam=arena`) | الجسر الوحيد بين Unity والمحاكاة. |
| `Presentation/Input/` | `LocalInputReader`: أيادي سوني وإكسبوكس والكيبورد ← `FrameInput` | تخصيص الأزرار وتوزيع الأيادي هنا. |
| `Presentation/View/` | الرسم (`MatchView`)، اللاعب المتحرك (`PlayerAvatar`: يختار الحركة ووقتها من حالة المحاكاة، D-055)، الكاميرا (`CameraRig` + أرقام أوضاعها في `CameraProfile`)، تحويل الإحداثيات (`WorldSpace`) | الستايل الفني يبدل هذا المجلد بس. |
| `Presentation/View/Fx/` | المؤثرات: `VfxDirector` (أحداث الحالة ← جزيئات، D-061)، `ParticleKit` (صنع الجزيئات بشيدر `Game/Particle`)، `ArenaPostFx` (توهج وتدريج ألوان ووميض على الكاميرا) | عرض فقط. ممنوع تغير الحالة. |
| `Presentation/View/Art/` | جو الملعب (`ArenaTheme`: إضاءة الشيدرات + السماء + تدريج الألوان، D-060)، زينة ملعب النار (`FireArenaDressing`)، الملعب المبني بالكود (`StadiumBuilder`)، هويات الفرق وألوانها (`TeamKit`)، حركات كل شخصية وتوقيتاتها (`MoveSet`، D-057)، حركات الموشن كابتشر المبنية وقت البناء مع الرجوع للقديمة لو غابت (`MocapLibrary`، D-077)، المواد (`ArtMaterials`)، دمج المجسمات (`MeshBuilder`) | |
| `Presentation/Resources/` | الشيدرات (`Shaders/`)، الشخصية (`Characters/Footballer.fbx`)، الخط (`Fonts/`). كل شي يتحمل بالاسم وقت التشغيل | شيدرات Unity الافتراضية تنحذف من الويب: نستخدم شيدراتنا بس. |
| `Presentation/Hud/` | واجهة المباراة: لوحة النتيجة بأسماء الفرق، عدادات القوة، الشعارات، الشحن، علامة اللاعب | |
| `Presentation/Diagnostics/` | شاشة معلومات المطور (F1) | |
| `Editor/CharacterModelImport.cs` | إعداد استيراد الشخصيات (حركات Legacy) | |
| `tools/preview/` | تصوير نسخة الويب في CI (صور + مقطع، فرع `preview/<الفرع>`) | |
| `tools/art/` | سكربتات Blender: مجسمات ملعب النار (`build_fire_arena.py`)، تركيب الشخصية من القطع، تجهيز شخصية جاهزة بهيكلها (`build_hero.py`، D-057)، معاينة الحركات (`clip_sheet.py`)، قياسات الحركات (`footballer.json`، `hero.json`) | تشتغل بـ`bpy` (pip). |
| `Editor/` | سكربت البناء وأدوات المحرر | |
| `Tests/EditMode/` | كل اختبارات المحاكاة | تشتغل في Unity وبدون Unity (`tools/simtest`). |
| `Tests/Presentation/` | اختبارات العرض اللي تحتاج Unity (مثل ربط حركات الموشن كابتشر بالعظام، D-077) | Unity بس. |
| `tools/thirdparty/` | أصول برخصة تمنع نشرها لحالها: تنزيلها في CI (`fetch_mocap.sh`)، نقلها لهيكل لاعبنا (`bake_mocap.sh`/`.py`)، وصور فحص (`render_mocap_sheet.py`) | الناتج ما ينرفع أبداً (D-077). |

## مسار خطوة وحدة (1/60 ثانية)

`MatchRunner.Update` ← يقرأ `LocalInputReader` (أيادي سوني وإكسبوكس + كيبورد، واليد 1 للكمبيوتر `CpuController` لو ما فيه يد ثانية) ← `MatchSimulation.Step`:
1. `InputTrackingSystem` — ضغطة/مسكة/إفلات لكل زر + حفظ الضغطة 6 إطارات
   ← لو المباراة في توقف اصطدام (`HitStopSystem`)، الخطوة تنتهي هنا وكل المؤقتات تتأخر خطوة
2. `MatchFlowSystem` — المراحل (بداية، لعب، هدف، نهاية)، الوقت، الأشواط، الهدف الذهبي
2.5. `PowerSystem` — زر القوة: يصرف من عداد الفريق ويقوّي اللاعب
2.6. `SpotlightSystem` — الضوء: يطلع بعد وقت هجوم في نص الخصم، ويمشي، وينتهي (تسديدته في `KickSystem`)
2.7. `KillerKickSystem` — الضربة القاتلة: الرفعة والدائرة والقطع واللمسة في الهوا (قبل `KickSystem` و`SwitchSystem` عشان أزرارها ما تصير تمريرة أو تبديل)
3. `KickSystem` — التمرير والتسديد لحامل الكرة (تجهيز ← إطار فعّال ← رجوع)
4. `SwitchSystem` — التبديل الذكي واليدوي، وحجز اللمسة الأولى
4.5. `ContactSystem` — الضربة، الزحلقة، القفزة، اللفّة، التفادي، الطيحة (المثلث)
5. `PlayerMovementSystem` — لف محدود + تسارع + توقف + تماسك القدم في القطع (D-074) (واقف وقت الأفعال وخارج اللعب). مدخلات اللاعب اللي ما عليه يد: الحارس يتمركز (`GoalkeeperSystem.PositioningInput`)، والباقي يتحرك بـ`OffBallPositioning` (يساند، يراقب، يجري للكرة الحرة)
6. `PlayerCollisionSystem` — فصل المتداخلين + حدود الملعب
7. `BallPhysicsSystem` — الكرة الحرة (جاذبية، احتكاك، جدران، شبكة المرمى) أو تتبع الماسك
7.5. `GoalkeeperSystem` — الحارس الآلي: يحس بالتسديدة، رد فعل، طيران، صد أو إمساك، درع، تمرير
8. `GoalSystem` — الكرة عبرت الخط داخل المرمى = هدف
9. `PossessionSystem` — مين يلتقط الكرة الحرة، والتسديدة السريعة ترتد من جسم لاعب الميدان (D-071)
10. `Tick++`

ثم `MatchView.Render` يرسم بين الخطوة السابقة والحالية، و`CameraRig.Update` يحط الكاميرا، و`MatchHud` يرسم النتيجة والوقت.

أسئلة مشتركة (اتجاه الهجوم، مرمى الخصم، مين يتحكم في لاعب) في `Systems/PitchRules.cs` بس.

النقاط: أي نظام فيه فعل ناجح يبلغ `ScoringSystem.Award(...)` (تمريرة مكتملة، تسديدة على المرمى، صدة، قفزة، طيحة، سرقة). `ScoringSystem` بس اللي يحسب الكومبو والمضاعف ويعبي العداد.

## وصفات التعديلات الشائعة

- **تعديل رقم لعب** (سرعة، زمن، قوة): `Simulation/Config/MatchConfig.cs` فقط. شغّل الاختبارات.
- **حركة/مهارة جديدة** (تسديد، تمرير، ضرب…): زر في `InputButtons` (لو يحتاج)، أرقامه في `MatchConfig`، حالته في `State/`، منطقه في ملف جديد في `Systems/`، سطر في `MatchSimulation.Step`، واختبارات له.
- **شكل جديد للاعبين/الملعب**: `Presentation/View/` فقط. المحاكاة ما تنلمس.
- **وضع كاميرا جديد أو تعديل أرقامه**: `Presentation/View/CameraProfile.cs`. منطق اللحاق والاهتزاز في `CameraRig.cs`.
- **ذكاء اصطناعي**: يطلع `PlayerInput` مثل اللاعب بالضبط (D-010). ما يلمس الحالة.
- **أونلاين**: يرسل `FrameInput` ويستخدم `MatchState.Clone/CopyFrom` للرجوع، و`ComputeHash` لكشف عدم التزامن.

## خطوط حمراء

1. ممنوع `UnityEngine` داخل `Simulation/` (المترجم يمنعه أصلاً).
2. ممنوع `float`/`double`/`Time`/`Random` داخل `Simulation/`. استخدم `Fixed` و`MatchState.Rng`.
3. ممنوع أرقام لعب داخل الأنظمة. كلها في `MatchConfig`. (أرقام الشكل والألوان مكانها `Presentation/`.)
4. ممنوع العرض يغير الحالة.
5. الأنظمة تمشي على اللاعبين بترتيب الرقم دائماً. أي تعادل يروح للرقم الأصغر.
6. أي حقل جديد في الحالة بدون `CopyFrom` و`ComputeHash` = خطأ يكشفه اختبار rollback.
