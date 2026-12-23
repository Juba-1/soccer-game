using Game.Simulation.Core;

namespace Game.Simulation.Config
{
    /// <summary>
    /// كل أرقام المباراة في مكان واحد. ممنوع أي رقم لعب داخل الأنظمة نفسها.
    /// القيم الافتراضية هنا مبدئية (من docs/mechanics-book.md)، وتنضبط بالتجربة.
    /// المحاكاة ما تعرف Unity، فالإعدادات كلاسات C# عادية. غلاف ScriptableObject
    /// يجي في Presentation لما نحتاج نعدلها من المحرر (قرار D-020).
    /// تغيير أي رقم هنا يغير نتيجة المحاكاة، فالطرفين في الأونلاين لازم نفس الإعدادات.
    /// </summary>
    public sealed class MatchConfig
    {
        public int TicksPerSecond;
        public PitchConfig Pitch;
        public TeamConfig Teams;
        public PlayerMovementConfig Movement;
        public BallConfig Ball;
        public ControlsConfig Controls;
        public KickConfig Kick;
        public MatchRulesConfig Rules;
        public SwitchConfig Switching;
        public ContactConfig Contact;
        public ScoringConfig Scoring;
        public GoalkeeperConfig Goalkeeper;
        public SpecialsConfig Specials;
        public AiConfig Ai;

        public Fixed DeltaTime => Fixed.FromRatio(1, TicksPerSecond);

        public int TotalPlayers => Teams.TeamCount * Teams.PlayersPerTeam;

        /// <summary>
        /// يحول مدة بالثواني لعدد خطوات صحيح (أقرب رقم، وأقلها 1).
        /// 0.2 ث على 60 خطوة = 12 خطوة بالضبط، حتى لو 0.2 ما تنكتب بدقة في الفاصلة الثابتة.
        /// </summary>
        public int TicksFor(Fixed seconds)
        {
            long ticks = (seconds.Raw * TicksPerSecond + Fixed.OneRaw / 2) >> Fixed.FractionBits;
            return ticks < 1 ? 1 : (int)ticks;
        }

        /// <summary>
        /// مقدار التغيير كل خطوة عشان نوصل total خلال seconds بالضبط.
        /// القسمة تقريبها لفوق، فآخر خطوة توصل الهدف ولا تتأخر خطوة بسبب الكسور.
        /// </summary>
        public Fixed PerTick(Fixed total, Fixed seconds)
        {
            long ticks = TicksFor(seconds);
            return Fixed.FromRaw((total.Raw + ticks - 1) / ticks);
        }

        /// <summary>معدل بالثانية (مثل درجات اللف) محول لمقدار كل خطوة، مقرب لفوق لنفس السبب.</summary>
        public Fixed PerTickRate(Fixed perSecond)
        {
            long raw = perSecond.Raw;
            return Fixed.FromRaw(raw >= 0 ? (raw + TicksPerSecond - 1) / TicksPerSecond : raw / TicksPerSecond);
        }

        public static MatchConfig CreateDefault() => new MatchConfig
        {
            TicksPerSecond = 60,
            Pitch = PitchConfig.CreateDefault(),
            Teams = TeamConfig.CreateDefault(),
            Movement = PlayerMovementConfig.CreateDefault(),
            Ball = BallConfig.CreateDefault(),
            Controls = ControlsConfig.CreateDefault(),
            Kick = KickConfig.CreateDefault(),
            Rules = MatchRulesConfig.CreateDefault(),
            Switching = SwitchConfig.CreateDefault(),
            Contact = ContactConfig.CreateDefault(),
            Scoring = ScoringConfig.CreateDefault(),
            Goalkeeper = GoalkeeperConfig.CreateDefault(),
            Specials = SpecialsConfig.CreateDefault(),
            Ai = AiConfig.CreateDefault(),
        };
    }

    /// <summary>
    /// الملعب. الإحداثيات: المركز (0,0)، X على طول الملعب (المرمى عند ±HalfLength)،
    /// Y على عرضه (الجدار الجانبي عند ±HalfWidth). الوحدة: متر.
    /// </summary>
    public sealed class PitchConfig
    {
        public Fixed HalfLength;
        public Fixed HalfWidth;
        public Fixed GoalHalfWidth;
        public Fixed GoalHeight;
        /// <summary>نسبة السرعة اللي تبقى للكرة بعد ارتدادها من الجدار.</summary>
        public Fixed WallRestitution;
        /// <summary>عمق المرمى خلف خط المرمى (الشبكة).</summary>
        public Fixed GoalDepth;
        /// <summary>نسبة السرعة اللي تبقى للكرة بعد ما تضرب الشبكة (صغيرة: الشبكة تمسك الكرة).</summary>
        public Fixed NetRestitution;

        public static PitchConfig CreateDefault() => new PitchConfig
        {
            HalfLength = Fixed.FromInt(30),          // ملعب 60×36
            HalfWidth = Fixed.FromInt(18),
            GoalHalfWidth = Fixed.FromRatio(7, 2),    // مرمى 7 م
            GoalHeight = Fixed.FromRatio(16, 5),      // 3.2 م = 0.089 من العرض، مقاس (mechanics-book §1، D-053)
            WallRestitution = Fixed.FromRatio(7, 10),
            GoalDepth = Fixed.FromRatio(3, 2),
            NetRestitution = Fixed.FromRatio(1, 5),
        };
    }

    /// <summary>الفرق وتشكيلة بداية المباراة.</summary>
    public sealed class TeamConfig
    {
        public int TeamCount;
        public int PlayersPerTeam;
        /// <summary>عدد أيادي التحكم. اليد رقم i تلعب للفريق (i % TeamCount).</summary>
        public int ControllerCount;

        /// <summary>
        /// مواقع البداية لفريق المضيف (يهاجم باتجاه +X) كنسب من نصف الطول ونصف العرض.
        /// الخانة 0 دائماً الحارس. فريق الضيف نفس المواقع معكوسة على X.
        /// </summary>
        public FixedVector2[] KickoffFormation;

        public static TeamConfig CreateDefault() => new TeamConfig
        {
            TeamCount = 2,
            PlayersPerTeam = 4,   // 3 ضد 3 + حارس
            ControllerCount = 2,
            KickoffFormation = new[]
            {
                new FixedVector2(Fixed.FromRatio(-92, 100), Fixed.Zero),               // حارس
                new FixedVector2(Fixed.FromRatio(-50, 100), Fixed.Zero),               // مدافع
                new FixedVector2(Fixed.FromRatio(-20, 100), Fixed.FromRatio(40, 100)), // جناح يسار
                new FixedVector2(Fixed.FromRatio(-20, 100), Fixed.FromRatio(-40, 100)),// جناح يمين
            },
        };
    }

    /// <summary>حركة اللاعب. السرعات م/ث، والأزمنة بالثواني.</summary>
    public sealed class PlayerMovementConfig
    {
        public Fixed Radius;
        public Fixed RunSpeed;
        public Fixed TurboSpeed;
        /// <summary>مضاعف السرعة وهو ماسك الكرة (أقل من 1).</summary>
        public Fixed CarrySpeedFactor;
        /// <summary>الزمن من الوقوف لسرعة الجري الكاملة.</summary>
        public Fixed AccelTime;
        /// <summary>الزمن من سرعة الجري الكاملة للوقوف لما تترك العصا.</summary>
        public Fixed StopTime;
        /// <summary>سرعة لف اللاعب بالدرجات في الثانية بدون كرة.</summary>
        public Fixed TurnRateDegrees;
        /// <summary>سرعة اللف وهو ماسك الكرة (أبطأ، عشان المدافع يقدر يقرأه).</summary>
        public Fixed CarryTurnRateDegrees;
        /// <summary>مضاعف سرعة اللف مع التيربو (أقل من 1: السرعة تكلفك تحكم).</summary>
        public Fixed TurboTurnFactor;
        /// <summary>
        /// تماسك القدم (D-074): الزمن اللي يبني فيه اللاعب سرعة الجري كاملة بالعرض لما يقطع لاتجاه ثاني.
        /// التسارع العادي للسرعة باتجاه الجري، والفرملة لما العصا عكسه بقوة StopTime، والعرضي بهذا.
        /// </summary>
        public Fixed TurnGripTime;

        public static PlayerMovementConfig CreateDefault() => new PlayerMovementConfig
        {
            Radius = Fixed.FromRatio(2, 5),
            RunSpeed = Fixed.FromInt(7),
            TurboSpeed = Fixed.FromInt(12),
            CarrySpeedFactor = Fixed.FromRatio(9, 10),
            AccelTime = Fixed.FromRatio(1, 5),
            StopTime = Fixed.FromRatio(3, 20),
            TurnRateDegrees = Fixed.FromInt(720),
            CarryTurnRateDegrees = Fixed.FromInt(540),
            TurboTurnFactor = Fixed.FromRatio(7, 10),
            TurnGripTime = Fixed.FromRatio(15, 100),
        };
    }

    /// <summary>الكرة.</summary>
    public sealed class BallConfig
    {
        public Fixed Radius;
        /// <summary>نسبة السرعة اللي تخسرها الكرة كل ثانية وهي على الأرض.</summary>
        public Fixed GroundFriction;
        /// <summary>تحت هذي السرعة على الأرض تعتبر الكرة واقفة.</summary>
        public Fixed StopSpeed;
        public Fixed Gravity;
        /// <summary>نسبة السرعة العمودية اللي تبقى بعد ارتداد الكرة من الأرض.</summary>
        public Fixed GroundRestitution;
        /// <summary>تحت هذي السرعة العمودية ما ترتد الكرة، تستقر على الأرض.</summary>
        public Fixed BounceStopSpeed;
        /// <summary>المسافة من مركز اللاعب لمركز الكرة اللي يقدر يلتقطها منها.</summary>
        public Fixed PickupRadius;
        /// <summary>أعلى ارتفاع للكرة يقدر اللاعب يلتقطها فيه بقدمه.</summary>
        public Fixed PickupMaxHeight;
        /// <summary>بعد الكرة قدام اللاعب وهو ماسكها.</summary>
        public Fixed CarryOffset;

        public static BallConfig CreateDefault() => new BallConfig
        {
            Radius = Fixed.FromRatio(11, 100),
            GroundFriction = Fixed.FromRatio(35, 100),
            StopSpeed = Fixed.FromRatio(1, 20),
            Gravity = Fixed.FromInt(20),
            GroundRestitution = Fixed.FromRatio(1, 2),
            BounceStopSpeed = Fixed.FromRatio(1, 2),
            PickupRadius = Fixed.FromRatio(9, 10),
            PickupMaxHeight = Fixed.FromRatio(1, 2),
            CarryOffset = Fixed.FromRatio(1, 2),
        };
    }

    /// <summary>إحساس التحكم.</summary>
    public sealed class ControlsConfig
    {
        /// <summary>مدة حفظ الضغطة لو انضغطت قبل ما يقدر اللاعب ينفذها (GDD §3: 6 إطارات).</summary>
        public Fixed InputBufferTime;

        public static ControlsConfig CreateDefault() => new ControlsConfig
        {
            InputBufferTime = Fixed.FromRatio(1, 10),
        };
    }

    /// <summary>
    /// التمرير والتسديد (GDD §5). الأزمنة بالثواني وتتحول لخطوات (عند 60/ث: 5/60 = 5 إطارات).
    /// كل فعل: تجهيز (Startup) ← إطار فعّال تطلع فيه الكرة ← رجوع (Recovery) ما يقدر يتحرك فيه.
    /// </summary>
    public sealed class KickConfig
    {
        // تمريرة أرضية: ضغطة
        public Fixed GroundPassStartup;
        public Fixed GroundPassRecovery;
        /// <summary>سرعة التمريرة الأرضية لما ما فيه زميل (للفراغ).</summary>
        public Fixed GroundPassSpeed;
        /// <summary>
        /// وزن التمريرة (D-073): التمريرة لزميل تنطلق بسرعة توصله بـArriveSpeed على الأقل
        /// (الاحتكاك ينقص السرعة بقدر ثابت لكل متر)، بين حدين: القصيرة والمتوسطة بالسرعة الدنيا (حادة)،
        /// والطويلة أقوى عشان ما توصل ميتة.
        /// </summary>
        public Fixed GroundPassArriveSpeed, GroundPassMinSpeed, GroundPassMaxSpeed;
        // تمريرة عالية: مسك الزر لين نهاية تجهيزها
        public Fixed LobPassStartup;
        public Fixed LobPassRecovery;
        /// <summary>مدة طيران التمريرة العالية. القمة تطلع منها ومن الجاذبية (D-021).</summary>
        public Fixed LobFlightTime;
        /// <summary>مسافة التمريرة العالية لو ما فيه زميل في الاتجاه.</summary>
        public Fixed LobDefaultDistance;
        /// <summary>نصف زاوية مخروط التوجيه التلقائي للتمريرة حول اتجاه العصا (بالدرجات).</summary>
        public Fixed PassConeHalfAngleDegrees;
        /// <summary>
        /// نفس الشي لما العصا في النص (ما حدد اتجاه): مخروط أوسع حول وجه اللاعب،
        /// عشان "مرر" بدون اتجاه تروح لزميل بدل ما تروح للفراغ أو الخصم (D-026).
        /// </summary>
        public Fixed NeutralPassConeHalfAngleDegrees;
        /// <summary>أبعد زميل يدخل في التوجيه التلقائي.</summary>
        public Fixed PassMaxRange;
        // تسديدة: ضغطة = عادية، مسك = شحن
        public Fixed ShotStartup;
        public Fixed ShotRecovery;
        public Fixed ChargedShotRecovery;
        /// <summary>زمن المسك اللي يمتلئ فيه الشحن.</summary>
        public Fixed FullChargeTime;
        /// <summary>نافذة الإفلات المثالي بعد الامتلاء. المسك بعدها يطلق التسديدة تلقائياً بدون بونص.</summary>
        public Fixed PerfectReleaseWindow;
        public Fixed ShotSpeed;
        public Fixed MaxChargedShotSpeed;
        /// <summary>مضاعف السرعة للإفلات المثالي.</summary>
        public Fixed PerfectReleaseBonus;
        /// <summary>سرعة الكرة لفوق مع التسديدة (ترفعها شوي عن الأرض).</summary>
        public Fixed ShotLift;
        /// <summary>كم من نص عرض المرمى تقدر توجه له بالعصا (أقل من 1 عشان ما تضرب القائم دائماً).</summary>
        public Fixed ShotAimSpread;
        /// <summary>اللاعب اللي ركل الكرة ما يقدر يلتقطها مرة ثانية خلال هذي المدة.</summary>
        public Fixed KickerPickupLock;
        /// <summary>
        /// الكرة الحرة لو قربت من لاعبك أقل من هذي المسافة، ضغطة التمرير/التسديد تنحجز
        /// لمسة أولى (One-touch) بدل التبديل.
        /// </summary>
        public Fixed OneTouchRange;

        public static KickConfig CreateDefault() => new KickConfig
        {
            GroundPassStartup = Fixed.FromRatio(5, 60),
            GroundPassRecovery = Fixed.FromRatio(10, 60),
            GroundPassSpeed = Fixed.FromInt(20),
            GroundPassArriveSpeed = Fixed.FromInt(13),
            GroundPassMinSpeed = Fixed.FromInt(20),
            GroundPassMaxSpeed = Fixed.FromInt(25),
            LobPassStartup = Fixed.FromRatio(10, 60),
            LobPassRecovery = Fixed.FromRatio(14, 60),
            LobFlightTime = Fixed.One,
            LobDefaultDistance = Fixed.FromInt(15),
            PassConeHalfAngleDegrees = Fixed.FromInt(35),
            NeutralPassConeHalfAngleDegrees = Fixed.FromInt(90),
            PassMaxRange = Fixed.FromInt(35),
            ShotStartup = Fixed.FromRatio(8, 60),
            ShotRecovery = Fixed.FromRatio(16, 60),
            ChargedShotRecovery = Fixed.FromRatio(20, 60),
            FullChargeTime = Fixed.FromRatio(36, 60),
            PerfectReleaseWindow = Fixed.FromRatio(6, 60),
            ShotSpeed = Fixed.FromInt(26),
            MaxChargedShotSpeed = Fixed.FromInt(36),
            PerfectReleaseBonus = Fixed.FromRatio(11, 10),
            ShotLift = Fixed.FromInt(2),
            ShotAimSpread = Fixed.FromRatio(8, 10),
            KickerPickupLock = Fixed.FromRatio(1, 4),
            OneTouchRange = Fixed.FromInt(3),
        };
    }

    /// <summary>قواعد المباراة (GDD §2). المدة حرة للاعب، والمصنف والبطولات تفرض قيمة موحدة (D-014).</summary>
    public sealed class MatchRulesConfig
    {
        /// <summary>مدة الشوط بالثواني (1 إلى 10 دقائق).</summary>
        public Fixed HalfDuration;
        /// <summary>مدة كل شوط إضافي (هدف ذهبي).</summary>
        public Fixed ExtraPeriodDuration;
        /// <summary>مدة الاحتفال بعد الهدف قبل البداية الجديدة (≤ 3 ث).</summary>
        public Fixed GoalCelebrationTime;
        /// <summary>لو اللاعب ما مرر من البداية خلال هذي المدة، تمرر تلقائياً.</summary>
        public Fixed KickoffAutoPassTime;

        public static MatchRulesConfig CreateDefault() => new MatchRulesConfig
        {
            HalfDuration = Fixed.FromInt(180),
            ExtraPeriodDuration = Fixed.FromInt(60),
            GoalCelebrationTime = Fixed.FromRatio(5, 2),
            KickoffAutoPassTime = Fixed.FromInt(3),
        };
    }

    /// <summary>تبديل اللاعب (D-011): ذكي بزر التمرير بدون كرة، ويدوي بالعصا اليمنى.</summary>
    public sealed class SwitchConfig
    {
        /// <summary>
        /// ميزة اللاعب اللي بين الكرة ومرماه في التبديل الذكي (بالأمتار): كأنه أقرب للكرة بهذا المقدار.
        /// </summary>
        public Fixed GoalSideBonus;
        /// <summary>كم لازم تنحرف العصا اليمنى (0..1) عشان تنحسب "دفة" تبديل.</summary>
        public Fixed ManualSwitchThreshold;
        /// <summary>نصف زاوية المخروط حول اتجاه العصا اليمنى اللي يدور فيه على زميل.</summary>
        public Fixed ManualSwitchConeHalfAngleDegrees;

        public static SwitchConfig CreateDefault() => new SwitchConfig
        {
            GoalSideBonus = Fixed.FromInt(3),
            ManualSwitchThreshold = Fixed.FromRatio(1, 2),
            ManualSwitchConeHalfAngleDegrees = Fixed.FromInt(60),
        };
    }

    /// <summary>
    /// الاحتكاك (GDD §5): الضربة، الزحلقة، المراوغة، الحماية، التفادي. والمثلث:
    /// المراوغة تغلب الزحلقة، الحماية تغلب الضربة، الضربة تغلب المراوغة، الزحلقة تغلب الحماية.
    /// كل فعل: تجهيز ← فعّال ← رجوع (بالثواني، 1/60 = إطار).
    /// </summary>
    public sealed class ContactConfig
    {
        // ضربة جسدية (تسديد بدون كرة)
        public Fixed HitStartup, HitActive, HitRecovery;
        /// <summary>رجوع الضربة اللي طاشت (ما أصابت أحد): أطول من رجوع الإصابة، عشان الضربة التزام والحامل يهرب (D-072).</summary>
        public Fixed HitWhiffRecovery;
        /// <summary>مدى الضربة من مركز اللاعب.</summary>
        public Fixed HitRange;
        /// <summary>نصف زاوية الضربة قدام اللاعب.</summary>
        public Fixed HitConeHalfAngleDegrees;
        /// <summary>مدة الطيحة للي انضرب.</summary>
        public Fixed KnockdownTime;
        /// <summary>اللي قام من الطيحة ما ينضرب ولا يطيح من جديد خلال هالمدة (ما فيه قفل ضربات، D-072).</summary>
        public Fixed GetUpGuardTime;
        /// <summary>سرعة الكرة لما تطير من اللي انضرب (باتجاه الضربة).</summary>
        public Fixed BallPopSpeed;
        public Fixed BallPopLift;

        // زحلقة (مراوغة بدون كرة)
        public Fixed SlideStartup, SlideActive, SlideMissRecovery, SlideHitRecovery;
        /// <summary>المسافة اللي تقطعها الزحلقة خلال إطاراتها الفعالة.</summary>
        public Fixed SlideDistance;
        /// <summary>لو الكرة (مع الخصم) ضمن هذي المسافة من المتزحلق وقت الفعال = سرقة.</summary>
        public Fixed SlideContactRadius;

        // مراوغة (قفزة مع الكرة): محمي من الزحلقة وقت الفعال
        public Fixed DekeStartup, DekeActive, DekeRecovery;
        // حماية (لفّة مع الكرة): محمي من الضربة وقت الفعال
        public Fixed ProtectStartup, ProtectActive, ProtectRecovery;
        // تفادي (حماية بدون كرة): لو انضربت وقت الفعال = الضربة تطيش
        public Fixed DodgeStartup, DodgeActive, DodgeRecovery;
        /// <summary>رجوع إضافي للضارب لما خصمه يتفادى أو يحمي بتوقيت (عقاب القراءة الغلط، الحماية من D-072).</summary>
        public Fixed DodgedHitExtraRecovery;

        // توقف عند الاصطدام (Hit-stop): المباراة كلها توقف لحظة عشان الضربة تنحس
        public Fixed HitStopOnHit;
        public Fixed HitStopOnSteal;
        public Fixed HitStopOnChargedShot;

        // صد التسديدة بالجسم (D-071): تسديدة أسرع من كذا تضرب لاعب ميدان ترتد منه، ما تلتصق في رجله
        public Fixed ShotBlockMinSpeed;
        /// <summary>نسبة السرعة اللي تبقى للكرة بعد ما ترتد من جسم اللاعب.</summary>
        public Fixed ShotBlockRestitution;
        /// <summary>سرعة الكرة لفوق بعد الارتداد من الجسم.</summary>
        public Fixed ShotBlockLift;
        /// <summary>اللي صد ما يلتقط الكرة المرتدة خلال هالمدة (الكرة تصير حرة للتنافس).</summary>
        public Fixed ShotBlockPickupLock;
        public Fixed HitStopOnShotBlock;

        public static ContactConfig CreateDefault() => new ContactConfig
        {
            HitStartup = Fixed.FromRatio(8, 60), HitActive = Fixed.FromRatio(4, 60), HitRecovery = Fixed.FromRatio(18, 60),
            HitWhiffRecovery = Fixed.FromRatio(28, 60),
            HitRange = Fixed.FromRatio(8, 5),
            HitConeHalfAngleDegrees = Fixed.FromInt(60),
            KnockdownTime = Fixed.FromRatio(45, 60),
            GetUpGuardTime = Fixed.FromRatio(30, 60),
            BallPopSpeed = Fixed.FromInt(6),
            BallPopLift = Fixed.FromInt(3),
            SlideStartup = Fixed.FromRatio(6, 60), SlideActive = Fixed.FromRatio(10, 60),
            SlideMissRecovery = Fixed.FromRatio(28, 60), SlideHitRecovery = Fixed.FromRatio(10, 60),
            SlideDistance = Fixed.FromInt(3),
            SlideContactRadius = Fixed.One,
            DekeStartup = Fixed.FromRatio(2, 60), DekeActive = Fixed.FromRatio(14, 60), DekeRecovery = Fixed.FromRatio(8, 60),
            ProtectStartup = Fixed.FromRatio(3, 60), ProtectActive = Fixed.FromRatio(12, 60), ProtectRecovery = Fixed.FromRatio(10, 60),
            DodgeStartup = Fixed.FromRatio(2, 60), DodgeActive = Fixed.FromRatio(8, 60), DodgeRecovery = Fixed.FromRatio(16, 60),
            DodgedHitExtraRecovery = Fixed.FromRatio(20, 60),
            HitStopOnHit = Fixed.FromRatio(4, 60),
            HitStopOnSteal = Fixed.FromRatio(4, 60),
            HitStopOnChargedShot = Fixed.FromRatio(6, 60),
            ShotBlockMinSpeed = Fixed.FromInt(15),
            ShotBlockRestitution = Fixed.FromRatio(7, 20),
            ShotBlockLift = Fixed.FromInt(4),
            ShotBlockPickupLock = Fixed.FromRatio(12, 60),
            HitStopOnShotBlock = Fixed.FromRatio(3, 60),
        };
    }

    /// <summary>
    /// النقاط والكومبو وعداد القوة (GDD §6). النقاط = عداد القوة المشترك للفريق.
    /// كل فعل ناجح: نقاطه × (المضاعف × عدد الأفعال المختلفة في الكومبو الحالي).
    /// </summary>
    public sealed class ScoringConfig
    {
        public int PassPoints, ShotOnTargetPoints, BlockPoints, DekePoints, KnockdownPoints, StealPoints;
        /// <summary>أقصى وقت بين فعلين عشان يكملون نفس الكومبو.</summary>
        public Fixed ComboWindow;
        /// <summary>أقصى عدد أفعال في الكومبو الواحد؛ اللي بعده يبدأ كومبو جديد.</summary>
        public int ComboMaxActions;
        /// <summary>المضاعف لكل فعل مختلف (2: فعل = ×2، فعلين مختلفين = ×4…).</summary>
        public int MultiplierPerDistinctAction;
        /// <summary>سقف عداد الفريق.</summary>
        public Fixed MeterMax;
        /// <summary>التقوية: كم نقطة تنصرف كل ثانية طول ما زر القوة ممسوك.</summary>
        public Fixed PowerDrainPerSecond;
        /// <summary>مضاعف السرعة وقت التقوية.</summary>
        public Fixed PowerSpeedFactor;
        /// <summary>مضاعف قوة التسديد وقت التقوية.</summary>
        public Fixed PowerShotFactor;

        public static ScoringConfig CreateDefault() => new ScoringConfig
        {
            PassPoints = 10, ShotOnTargetPoints = 10, BlockPoints = 15, DekePoints = 20, KnockdownPoints = 20, StealPoints = 20,
            ComboWindow = Fixed.FromInt(3),
            ComboMaxActions = 4,
            MultiplierPerDistinctAction = 2,
            MeterMax = Fixed.FromInt(1000),
            PowerDrainPerSecond = Fixed.FromInt(150),
            PowerSpeedFactor = Fixed.FromRatio(6, 5),
            PowerShotFactor = Fixed.FromRatio(13, 10),
        };

        public int PointsFor(ScoreKind kind)
        {
            switch (kind)
            {
                case ScoreKind.Pass: return PassPoints;
                case ScoreKind.ShotOnTarget: return ShotOnTargetPoints;
                case ScoreKind.Block: return BlockPoints;
                case ScoreKind.Deke: return DekePoints;
                case ScoreKind.Knockdown: return KnockdownPoints;
                case ScoreKind.Steal: return StealPoints;
                default: return 0;
            }
        }
    }

    /// <summary>أنواع الأفعال اللي تعطي نقاط. الترتيب ثابت (يدخل في بصمة الحالة).</summary>
    public enum ScoreKind
    {
        None = -1,
        Pass = 0,
        ShotOnTarget = 1,
        /// <summary>حماية أو تفادي صد ضربة.</summary>
        Block = 2,
        /// <summary>قفزة عدت من فوق زحلقة.</summary>
        Deke = 3,
        Knockdown = 4,
        Steal = 5,
    }

    /// <summary>
    /// الحارس الآلي (GDD §8). يتمركز بين الكرة ومرماه، ويحس بالتسديدة بعد زمن رد فعل،
    /// ويطير لمكان وصولها. الدرع يقل مع كل صدة قوية، وكل ما قل صار أبطأ ومداه أقصر.
    /// ما يغش: يتحرك بنفس سرعات اللاعبين، والقواعد نفسها للفريقين.
    /// </summary>
    public sealed class GoalkeeperConfig
    {
        /// <summary>كم يطلع قدام خط المرمى على الخط بين الكرة ومركز المرمى.</summary>
        public Fixed PositionDepth;
        /// <summary>أبعد مسافة يطلعها الحارس من خط المرمى (منطقته).</summary>
        public Fixed BoxDepth;
        /// <summary>يوقف لما يكون أقرب من كذا لمكانه، ويبدأ يهدي من هالمسافة (عشان ما يتعداه).</summary>
        public Fixed ArriveStopRadius, ArriveSlowRadius;
        /// <summary>أقصى بعد جانبي للحارس عن مركز المرمى.</summary>
        public Fixed MaxLateral;
        /// <summary>أقل سرعة للكرة باتجاه المرمى عشان تنحسب تسديدة.</summary>
        public Fixed ShotDetectSpeed;
        /// <summary>يحس بالكرة لو بتوصل الخط خلال هذي المدة.</summary>
        public Fixed ShotDetectHorizon;
        /// <summary>زمن رد الفعل بدرع كامل، وبدرع صفر.</summary>
        public Fixed ReactionAtFullArmor, ReactionAtZeroArmor;
        public Fixed DiveSpeed, DiveTime, DiveRecovery;
        /// <summary>لو الكرة بتوصل أقرب من كذا جانبياً، ما يحتاج يطير.</summary>
        public Fixed NoDiveDistance;
        /// <summary>مدى إمساك الحارس واقف، والزيادة وهو طاير.</summary>
        public Fixed Reach, DiveReachBonus;
        /// <summary>أعلى ارتفاع للكرة يوصله الحارس.</summary>
        public Fixed ReachHeight;
        /// <summary>أسرع كرة يمسكها بدرع كامل. أسرع منها يصدها بعيد (ارتداد).</summary>
        public Fixed CatchMaxSpeed;
        public Fixed ParryRestitution, ParryLift, ParryPickupLock;
        public Fixed ArmorMax, ArmorCostChargedShot, ArmorRegenPerSecond;
        /// <summary>أقل نسبة من المدى والإمساك لما الدرع صفر.</summary>
        public Fixed MinArmorFactor;
        /// <summary>بعد كم يمرر الحارس الآلي الكرة اللي مسكها (لو فريقه ما عليه يد).</summary>
        public Fixed DistributeDelay;
        /// <summary>
        /// الحارس الماسك الكرة تحت يد اللاعب (D-046): لو ما مرر ولا شتت خلال هالمدة، يمرر آلياً.
        /// أقل من حماية المسك، فما فيه تضييع وقت ولا ضربة على حارس ماسك.
        /// </summary>
        public Fixed ManualHoldLimit;
        /// <summary>سرعة الكرة لفوق مع تشتيت الحارس (زر التسديد): كرة طويلة عالية تبعد الخطر.</summary>
        public Fixed ClearanceLift;
        /// <summary>الحارس الماسك الكرة ما ينضرب خلال هذي المدة (GDD §2).</summary>
        public Fixed HoldProtection;
        /// <summary>زميل خصمه أبعد من كذا عنه = مكشوف (الحارس يفضله في التمرير).</summary>
        public Fixed OpenMateDistance;

        public static GoalkeeperConfig CreateDefault() => new GoalkeeperConfig
        {
            PositionDepth = Fixed.FromRatio(6, 5),
            BoxDepth = Fixed.FromInt(10),
            ArriveStopRadius = Fixed.FromRatio(1, 10),
            ArriveSlowRadius = Fixed.One,
            MaxLateral = Fixed.FromInt(4),
            ShotDetectSpeed = Fixed.FromInt(8),
            ShotDetectHorizon = Fixed.FromRatio(3, 2),
            ReactionAtFullArmor = Fixed.FromRatio(10, 60),
            ReactionAtZeroArmor = Fixed.FromRatio(14, 60),
            DiveSpeed = Fixed.FromInt(7),
            DiveTime = Fixed.FromRatio(24, 60),
            DiveRecovery = Fixed.FromRatio(24, 60),
            NoDiveDistance = Fixed.FromRatio(1, 2),
            Reach = Fixed.FromRatio(7, 10),
            DiveReachBonus = Fixed.FromRatio(3, 10),
            ReachHeight = Fixed.FromRatio(23, 10),
            CatchMaxSpeed = Fixed.FromInt(28),
            ParryRestitution = Fixed.FromRatio(7, 20),
            ParryLift = Fixed.FromInt(3),
            ParryPickupLock = Fixed.FromRatio(3, 10),
            ArmorMax = Fixed.FromInt(100),
            ArmorCostChargedShot = Fixed.FromInt(15),
            ArmorRegenPerSecond = Fixed.FromInt(5),
            MinArmorFactor = Fixed.FromRatio(3, 5),
            DistributeDelay = Fixed.One,
            ManualHoldLimit = Fixed.FromInt(4),
            ClearanceLift = Fixed.FromInt(7),
            HoldProtection = Fixed.FromInt(5),
            OpenMateDistance = Fixed.FromInt(3),
        };
    }

    /// <summary>
    /// الحركات الخاصة (GDD §7، D-048): الضوء والضربة القاتلة. المسافات بالمتر والأزمنة بالثواني.
    /// </summary>
    public sealed class SpecialsConfig
    {
        // ── الضوء: شعار الفريق يمشي على أرض نص الخصم، تدخله بالكرة وتسدد ──
        /// <summary>الضوء يطلع بعد كذا ثانية (عشوائي حتمي بين الحدين) من هجوم الفريق في نص الخصم.</summary>
        public Fixed SpotlightMinAttackTime, SpotlightMaxAttackTime;
        /// <summary>كم يعيش الضوء.</summary>
        public Fixed SpotlightLifetime;
        /// <summary>نص قطر الضوء: حامل الكرة داخله لو مركزه أقرب من كذا.</summary>
        public Fixed SpotlightRadius;
        /// <summary>سرعة مشي الضوء. أبطأ من الجري بالكرة، فتلحقه، بس لازم تلاحقه.</summary>
        public Fixed SpotlightSpeed;
        /// <summary>
        /// منطقة الضوء (على بعد من خط مرمى الخصم): مو أقرب من GoalLineGap (التسديدة ما تكون من جنب القائم)،
        /// ومو أبعد من MaxDistance (من أبعد ما تدخل حتى تسديدة الضوء، مختبر التسديد)، وعرضياً لين MaxLateral من النص.
        /// </summary>
        public Fixed SpotlightGoalLineGap, SpotlightMaxDistance, SpotlightMaxLateral;
        /// <summary>تجهيز تسديدة الضوء (القفزة والضربة البطيئة). المدافع يقدر يقطعها فيها.</summary>
        public Fixed SpotlightShotWindup;
        public Fixed SpotlightShotSpeed;
        /// <summary>الكرة تطلع عالية شوي فوق الأرض.</summary>
        public Fixed SpotlightShotLift;

        // ── الضربة القاتلة: العداد ممتلئ + تيربو وتمرير ──
        /// <summary>زمن طيران الرفعة لين تنزل في الدائرة.</summary>
        public Fixed KillerFlightTime;
        /// <summary>الدائرة تنزل قدام المستلم (باتجاه مرمى الخصم) بهالمسافة.</summary>
        public Fixed KillerLandingAhead;
        public Fixed KillerCircleRadius;
        /// <summary>
        /// نافذة التوقيت (عمود الضوء الأخضر): الكرة نازلة وتحت هالارتفاع. مع طيران 1.5 ث
        /// الكرة تنزل بـ15 م/ث، فمن 2.2 م للأرض = ~8 إطارات (GDD §7).
        /// </summary>
        public Fixed KillerVolleyHeight;
        public Fixed KillerShotSpeed;
        public Fixed KillerShotLift;

        // ── مشترك ──
        /// <summary>توقف المباراة لحظة ضربة خاصة (الأقوى في اللعبة، GDD §4: 10 إطارات).</summary>
        public Fixed SpecialHitStop;
        /// <summary>تأخير إضافي في رد فعل الحارس قدام تسديدة الضوء والضربة القاتلة (الضربة البطيئة تربك قراءته).</summary>
        public Fixed SpotlightKeeperDelay, KillerKeeperDelay;
        /// <summary>كم ينقص درع الحارس لو صد تسديدة الضوء أو الضربة القاتلة.</summary>
        public Fixed SpotlightArmorCost, KillerArmorCost;

        public static SpecialsConfig CreateDefault() => new SpecialsConfig
        {
            SpotlightMinAttackTime = Fixed.FromInt(6),
            SpotlightMaxAttackTime = Fixed.FromInt(12),
            SpotlightLifetime = Fixed.FromInt(6),
            SpotlightRadius = Fixed.FromRatio(3, 2),
            SpotlightSpeed = Fixed.FromRatio(7, 2),
            SpotlightGoalLineGap = Fixed.FromInt(9),
            SpotlightMaxDistance = Fixed.FromInt(19),
            SpotlightMaxLateral = Fixed.FromInt(10),
            SpotlightShotWindup = Fixed.FromRatio(14, 60),
            SpotlightShotSpeed = Fixed.FromInt(40),
            SpotlightShotLift = Fixed.FromInt(3),
            KillerFlightTime = Fixed.FromRatio(3, 2),
            KillerLandingAhead = Fixed.FromInt(3),
            KillerCircleRadius = Fixed.FromRatio(3, 2),
            KillerVolleyHeight = Fixed.FromRatio(11, 5),
            KillerShotSpeed = Fixed.FromInt(44),
            KillerShotLift = Fixed.FromInt(2),
            SpecialHitStop = Fixed.FromRatio(10, 60),
            SpotlightKeeperDelay = Fixed.FromRatio(6, 60),
            KillerKeeperDelay = Fixed.FromRatio(10, 60),
            SpotlightArmorCost = Fixed.FromInt(30),
            KillerArmorCost = Fixed.FromInt(40),
        };
    }

    /// <summary>
    /// الذكاء الاصطناعي (GDD §10). كله يطلع مدخلات مثل الإنسان بالضبط (D-010)، والأرقام هنا عشان
    /// المصمم يعدل السلوك بدون كود (research/notes/03 §ج).
    /// </summary>
    public sealed class AiConfig
    {
        /// <summary>
        /// لاعبين الميدان اللي ما عليهم يد يتحركون؟ لا = يوقفون مثل الدمى (للتدريب على حركة وحدة،
        /// وللاختبارات اللي تعزل نظام واحد).
        /// </summary>
        public bool OffBallMovement;
        public OffBallConfig OffBall;
        public CpuConfig Cpu;

        public static AiConfig CreateDefault() => new AiConfig
        {
            OffBallMovement = true,
            OffBall = OffBallConfig.CreateDefault(),
            Cpu = CpuConfig.CreateDefault(),
        };
    }

    /// <summary>حركة لاعبين الميدان اللي ما عليهم يد. المسافات بالمتر.</summary>
    public sealed class OffBallConfig
    {
        /// <summary>الجناح يتقدم قدام الكرة بهالمسافة وفريقه معه الكرة.</summary>
        public Fixed SupportAhead;
        /// <summary>الخلفي يغطي ورا الكرة بهالمسافة.</summary>
        public Fixed CoverBehind;
        /// <summary>ممر الجناح كنسبة من نص عرض الملعب.</summary>
        public Fixed WingLaneFraction;
        /// <summary>الجناح ما يتقدم أقرب من كذا لخط مرمى الخصم.</summary>
        public Fixed GoalLineGap;
        /// <summary>أقل مسافة بين المساند والحامل.</summary>
        public Fixed SpaceFromCarrier;
        /// <summary>خصم أقرب من كذا لخط التمرير = الخط مسكّر.</summary>
        public Fixed LaneClearance;
        /// <summary>يدور مكان يفتح الخط عرضياً بخطوات بهالحجم، لين أقصى عدد خطوات لكل جهة.</summary>
        public Fixed LaneShift;
        public int MaxLaneShifts;
        /// <summary>المراقب يقف بين الخصم ومرماه على هالمسافة من الخصم.</summary>
        public Fixed MarkDistance;
        /// <summary>لو ما فيه أحد يراقبه: يقف بين الكرة والمرمى على هالمسافة من الكرة.</summary>
        public Fixed ZoneCoverDistance;
        /// <summary>أبعد وقت (ث) يتوقع فيه مكان الكرة الحرة وهو يجري لها.</summary>
        public Fixed ChaseLookahead;
        /// <summary>كم تميل التشكيلة مع الكرة على طول الملعب (0 = ثابتة، 1 = تمشي معها كاملة).</summary>
        public Fixed ShapeBallFollow;
        /// <summary>يوقف أقرب من كذا لمكانه، ويهدي من هالمسافة.</summary>
        public Fixed ArriveStopRadius, ArriveSlowRadius;
        /// <summary>يستخدم التيربو لو مكانه أبعد من كذا.</summary>
        public Fixed TurboDistance;
        /// <summary>ما يقرب من الجدران أكثر من كذا.</summary>
        public Fixed EdgeMargin;

        public static OffBallConfig CreateDefault() => new OffBallConfig
        {
            SupportAhead = Fixed.FromInt(8),
            CoverBehind = Fixed.FromInt(7),
            WingLaneFraction = Fixed.FromRatio(55, 100),
            GoalLineGap = Fixed.FromInt(5),
            SpaceFromCarrier = Fixed.FromInt(6),
            LaneClearance = Fixed.FromRatio(5, 2),
            LaneShift = Fixed.FromInt(2),
            MaxLaneShifts = 4,
            MarkDistance = Fixed.FromInt(2),
            ZoneCoverDistance = Fixed.FromInt(6),
            ChaseLookahead = Fixed.One,
            ShapeBallFollow = Fixed.FromRatio(1, 2),
            ArriveStopRadius = Fixed.FromRatio(1, 2),
            ArriveSlowRadius = Fixed.FromInt(2),
            TurboDistance = Fixed.FromInt(8),
            EdgeMargin = Fixed.One,
        };
    }

    /// <summary>
    /// خصم الكمبيوتر (CpuController). المسافات بالمتر والأزمنة بالثواني، والاحتمالات 0..1.
    /// الأرقام المشتركة هنا، واللي تفرق بين مستويات الصعوبة في <see cref="CpuLevelConfig"/>.
    /// </summary>
    public sealed class CpuConfig
    {
        /// <summary>ينتقل لزميل (تبديل ذكي) لو الزميل أقرب للكرة بأكثر من كذا.</summary>
        public Fixed SwitchMargin;
        /// <summary>يرد بحركة مضادة (لفّة/قفزة) لو الخصم اللي بدأ فعل أقرب من كذا.</summary>
        public Fixed CounterRange;
        /// <summary>ما يسدد من جنب القائم: لازم يكون بعيد عن خط المرمى على الطول بكذا على الأقل.</summary>
        public Fixed MinShotDepth;
        /// <summary>خصم أقرب من كذا = تحت ضغط (يمرر حتى لو التمريرة ما تقدمه كثير).</summary>
        public Fixed PressureRadius;
        /// <summary>تحت الضغط يقبل تمريرة ترجعه عن المرمى لين كذا.</summary>
        public Fixed PressuredPassLoss;
        /// <summary>مدى الزحلقة على حامل يلف (الزحلقة تغلب الحماية).</summary>
        public Fixed SlideRange;
        /// <summary>يضرب لما يكون الحامل داخل هالنسبة من مدى الضربة (هامش أمان).</summary>
        public Fixed HitRangeFactor;
        /// <summary>يصوب التمريرة قدام الزميل بقدر حركته خلال هالوقت.</summary>
        public Fixed PassLead;
        /// <summary>نسبة التسديدات السريعة بدون شحن (لما ما تكون مثالية)، وأبعد مسافة تنفع فيها (أبعد منها لازم شحن، مختبر التسديد).</summary>
        public Fixed QuickShotShare, QuickShotRange;
        /// <summary>كم يميل بالعصا للزاوية البعيدة عن الحارس (0..1).</summary>
        public Fixed CornerAim;
        /// <summary>يفلت الشحن بدري لو خصم أقرب من كذا.</summary>
        public Fixed ShotPanicRange;
        /// <summary>خصم قدامه أقرب من كذا = يلف من جنبه بهالمسافة.</summary>
        public Fixed DribbleAvoidRange, DribbleSidestep;
        /// <summary>يقرب من الحامل من جهة مرماه بهالمسافة.</summary>
        public Fixed PressGoalSide;
        /// <summary>تيربو لو الهدف أبعد من كذا.</summary>
        public Fixed PressTurboDistance;
        /// <summary>العصا تبقى على اتجاه التمريرة/التسديدة بعد الإفلات لين تطلع الكرة.</summary>
        public Fixed StickHoldAfterRelease;
        /// <summary>زميل خصمه أقرب من كذا = مراقب، ويخصم من تقييمه.</summary>
        public Fixed MarkedDistance, MarkedPenalty;
        /// <summary>لاعب خصم أقرب من كذا لطريق التسديدة = مسكّرة.</summary>
        public Fixed ShotLaneClearance;
        /// <summary>الضربة القاتلة: الدائرة لازم تكون أقرب من كذا للمرمى (مدى القاتلة، مختبر التسديد)، وما فيه خصم أقرب من SafeRadius لها.</summary>
        public Fixed KillerMaxDistance, KillerSafeRadius;
        /// <summary>المستلم يوقف لما يصير أقرب من كذا لمركز الدائرة.</summary>
        public Fixed CircleStopRadius;
        /// <summary>يمرر لزميل أقرب للضوء منه بكذا على الأقل (بدل ما يلحقه بنفسه).</summary>
        public Fixed SpotlightPassMargin;
        /// <summary>يستخدم القوة لما العداد فوق هالنسبة وهو قريب من المرمى بهالمسافة.</summary>
        public Fixed PowerMeterFraction, PowerRange;
        /// <summary>مستويات الصعوبة بترتيب CpuLevel.</summary>
        public CpuLevelConfig[] Levels;

        public static CpuConfig CreateDefault() => new CpuConfig
        {
            SwitchMargin = Fixed.FromInt(5),
            CounterRange = Fixed.FromInt(3),
            MinShotDepth = Fixed.FromInt(2),
            PressureRadius = Fixed.FromInt(3),
            PressuredPassLoss = Fixed.FromInt(4),
            SlideRange = Fixed.FromRatio(5, 2),
            HitRangeFactor = Fixed.FromRatio(9, 10),
            PassLead = Fixed.FromRatio(3, 10),
            QuickShotShare = Fixed.FromRatio(1, 4),
            QuickShotRange = Fixed.FromInt(8),
            CornerAim = Fixed.FromRatio(7, 10),
            ShotPanicRange = Fixed.FromRatio(3, 2),
            DribbleAvoidRange = Fixed.FromInt(5),
            DribbleSidestep = Fixed.FromInt(4),
            PressGoalSide = Fixed.One,
            PressTurboDistance = Fixed.FromInt(4),
            StickHoldAfterRelease = Fixed.FromRatio(10, 60),
            MarkedDistance = Fixed.FromInt(2),
            MarkedPenalty = Fixed.FromInt(6),
            ShotLaneClearance = Fixed.One,
            SpotlightPassMargin = Fixed.FromInt(5),
            KillerMaxDistance = Fixed.FromInt(20),
            KillerSafeRadius = Fixed.FromInt(4),
            CircleStopRadius = Fixed.FromRatio(3, 10),
            PowerMeterFraction = Fixed.FromRatio(6, 10),
            PowerRange = Fixed.FromInt(20),
            // رد الفعل من 300 لين 120 ملّي ثانية (GDD §10). حتى الخبير ما يتعدى إنسان محترف.
            Levels = new[]
            {
                new CpuLevelConfig { ReactionTime = Fixed.FromRatio(18, 60), ReactionJitter = Fixed.FromRatio(6, 60), AimError = Fixed.FromRatio(1, 2),    PerfectReleaseChance = Fixed.FromRatio(1, 10),   CounterChance = Fixed.FromRatio(2, 10),   ShootRange = Fixed.FromInt(17), PassAdvantage = Fixed.FromInt(5), KillerTimingError = Fixed.FromRatio(14, 60), SavesForKiller = false, SlideChance = Fixed.FromRatio(10, 100), ReadChance = Fixed.FromRatio(2, 100) },
                new CpuLevelConfig { ReactionTime = Fixed.FromRatio(14, 60), ReactionJitter = Fixed.FromRatio(4, 60), AimError = Fixed.FromRatio(35, 100), PerfectReleaseChance = Fixed.FromRatio(3, 10),   CounterChance = Fixed.FromRatio(65, 100),   ShootRange = Fixed.FromInt(15), PassAdvantage = Fixed.FromInt(3), KillerTimingError = Fixed.FromRatio(10, 60), SavesForKiller = true, SlideChance = Fixed.FromRatio(30, 100), ReadChance = Fixed.FromRatio(6, 100) },
                new CpuLevelConfig { ReactionTime = Fixed.FromRatio(10, 60), ReactionJitter = Fixed.FromRatio(3, 60), AimError = Fixed.FromRatio(2, 10),   PerfectReleaseChance = Fixed.FromRatio(55, 100), CounterChance = Fixed.FromRatio(8, 10),   ShootRange = Fixed.FromInt(13), PassAdvantage = Fixed.FromInt(2), KillerTimingError = Fixed.FromRatio(6, 60), SavesForKiller = true, SlideChance = Fixed.FromRatio(35, 100), ReadChance = Fixed.FromRatio(8, 100) },
                new CpuLevelConfig { ReactionTime = Fixed.FromRatio(7, 60),  ReactionJitter = Fixed.FromRatio(2, 60), AimError = Fixed.FromRatio(1, 10),   PerfectReleaseChance = Fixed.FromRatio(75, 100), CounterChance = Fixed.FromRatio(95, 100), ShootRange = Fixed.FromInt(12), PassAdvantage = Fixed.FromInt(2), KillerTimingError = Fixed.FromRatio(3, 60), SavesForKiller = true, SlideChance = Fixed.FromRatio(45, 100), ReadChance = Fixed.FromRatio(10, 100) },
            },
        };
    }

    /// <summary>اللي يفرق بين مستوى صعوبة والثاني: جودة القرار والتنفيذ بس، ما فيه أي إحصائيات زيادة.</summary>
    public sealed class CpuLevelConfig
    {
        /// <summary>كل كم يعيد قراءة الموقف (رد الفعل)، وزيادة عشوائية فوقه.</summary>
        public Fixed ReactionTime, ReactionJitter;
        /// <summary>خطأ التصويب كنسبة من العصا (±).</summary>
        public Fixed AimError;
        /// <summary>احتمال يفلت الشحن في النافذة المثالية.</summary>
        public Fixed PerfectReleaseChance;
        /// <summary>احتمال يرد على ضربة/زحلقة بالحركة الصح.</summary>
        public Fixed CounterChance;
        /// <summary>
        /// يسدد من هالمسافة أو أقرب. المستوى الأعلى يصبر لين يقرب (مختبر التسديد: التسديدة المشحونة تدخل من ~14 م بس)،
        /// والأسهل يستعجل من بعيد. (حركة الضوء والضربة القاتلة لها قراراتها.)
        /// </summary>
        public Fixed ShootRange;
        /// <summary>يمرر لو الزميل أقرب للمرمى منه بكذا على الأقل.</summary>
        public Fixed PassAdvantage;
        /// <summary>أقصى تأخير في ضغطة اللمسة القاتلة بعد ظهور العمود (النافذة ~9 إطارات: أكبر منها = يفوّت أحياناً).</summary>
        public Fixed KillerTimingError;
        /// <summary>يجمع العداد للضربة القاتلة وما يصرفه على التقوية (قرار أذكى من الصرف أول بأول).</summary>
        public bool SavesForKiller;
        /// <summary>
        /// احتمال (كل قراءة) يزحلق على حامل قدامه برا مدى الضربة وداخل مدى الزحلقة (D-072).
        /// الزحلقة الناجحة تسرق الكرة مباشرة، والفاشلة رجوعها طويل: المستوى الأعلى يخاطر أكثر.
        /// </summary>
        public Fixed SlideChance;
        /// <summary>
        /// احتمال (كل قراءة) يحمي بلفّة قبل الضربة لو مدافع لاصق فيه ووجهه له (قراءة مسبقة، D-072).
        /// الضربة تجهيزها 8 إطارات، فالرد بعد ما تبدأ صعب حتى على الخبير؛ القراءة هي اللي تفرق المستويات.
        /// </summary>
        public Fixed ReadChance;
    }
}
