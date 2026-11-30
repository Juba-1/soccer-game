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
| `Simulation/Systems/` | نظام لكل مسؤولية (حركة، تصادم، كرة، استحواذ…) | نظام جديد = ملف جديد هنا + سطر في `MatchSimulation.Step`. |
| `Simulation/MatchSimulation.cs` | ترتيب تشغيل الأنظمة كل خطوة | المكان الوحيد اللي يحدد الترتيب. |
| `Simulation/Replay/` | تسجيل المدخلات وإعادة المباراة | |
| `Presentation/Match/` | `MatchRunner`: التوقيت (خطوات ثابتة + رسم ناعم بينها) | الجسر الوحيد بين Unity والمحاكاة. |
| `Presentation/Input/` | تحويل الكيبورد/اليد لـ`FrameInput` | تخصيص الأزرار ويد التحكم هنا. |
| `Presentation/View/` | الرسم (`MatchView`)، الكاميرا (`CameraRig`)، تحويل الإحداثيات (`WorldSpace`) | الستايل الفني يبدل هذا المجلد بس. |
| `Presentation/Diagnostics/` | شاشة معلومات المطور | |
| `Editor/` | سكربت البناء وأدوات المحرر | |
| `Tests/EditMode/` | كل الاختبارات | تشتغل في Unity وبدون Unity (`tools/simtest`). |

## مسار خطوة وحدة (1/60 ثانية)

`MatchRunner.Update` ← يقرأ `LocalInputReader` (أيادي سوني وإكسبوكس + كيبورد) ← `MatchSimulation.Step`:
1. `PlayerMovementSystem` — السرعة والوجه والموقع من المدخلات
2. `PlayerCollisionSystem` — فصل المتداخلين + حدود الملعب
3. `BallPhysicsSystem` — الكرة الحرة (جاذبية، احتكاك، جدران) أو تتبع الماسك
4. `PossessionSystem` — مين يلتقط الكرة الحرة + نقل اليد له
5. `Tick++`

ثم `MatchView.Render` يرسم بين الخطوة السابقة والحالية.

## وصفات التعديلات الشائعة

- **تعديل رقم لعب** (سرعة، زمن، قوة): `Simulation/Config/MatchConfig.cs` فقط. شغّل الاختبارات.
- **حركة/مهارة جديدة** (تسديد، تمرير، ضرب…): زر في `InputButtons` (لو يحتاج)، أرقامه في `MatchConfig`، حالته في `State/`، منطقه في ملف جديد في `Systems/`، سطر في `MatchSimulation.Step`، واختبارات له.
- **شكل جديد للاعبين/الملعب**: `Presentation/View/` فقط. المحاكاة ما تنلمس.
- **كاميرا جديدة**: `Presentation/View/CameraRig.cs` (وأوضاع الكاميرا جنبه).
- **ذكاء اصطناعي**: يطلع `PlayerInput` مثل اللاعب بالضبط (D-010). ما يلمس الحالة.
- **أونلاين**: يرسل `FrameInput` ويستخدم `MatchState.Clone/CopyFrom` للرجوع، و`ComputeHash` لكشف عدم التزامن.

## خطوط حمراء

1. ممنوع `UnityEngine` داخل `Simulation/` (المترجم يمنعه أصلاً).
2. ممنوع `float`/`double`/`Time`/`Random` داخل `Simulation/`. استخدم `Fixed` و`MatchState.Rng`.
3. ممنوع أرقام لعب داخل الأنظمة. كلها في `MatchConfig`. (أرقام الشكل والألوان مكانها `Presentation/`.)
4. ممنوع العرض يغير الحالة.
5. الأنظمة تمشي على اللاعبين بترتيب الرقم دائماً. أي تعادل يروح للرقم الأصغر.
6. أي حقل جديد في الحالة بدون `CopyFrom` و`ComputeHash` = خطأ يكشفه اختبار rollback.
