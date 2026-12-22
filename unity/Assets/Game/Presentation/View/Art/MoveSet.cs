namespace Game.Presentation.View.Art
{
    /// <summary>
    /// حركات شخصية وتوقيتاتها: أي حركة في ملف الشخصية تمثل كل فعل من أفعال المحاكاة، ومتى تصير اللمسة فيها.
    /// عرض فقط (D-020: أرقام الشكل في Presentation). كل الأوقات بالثواني من أول الحركة، مقاسة في Blender.
    /// </summary>
    public sealed class MoveSet
    {
        public string Idle, Run, Kick, Punch, Death, Wave, Disappointed, Dodge, Hold;
        // اختيارات إضافية إذا كانت موجودة في ملف الشخصية، مع بقاء حركة الجري كبديل.
        public string Walk, StrafeLeft, StrafeRight, Backpedal;
        /// <summary>حركة خاصة للزحلقة (فاضي = الركلة مايلة بالكود).</summary>
        public string Slide;
        /// <summary>حركة خاصة للمراوغة فوق المدافع (فاضي = الجري مع قفزة بالكود).</summary>
        public string Deke;

        public float IdleCycle, RunCycle, CelebrateCycle;
        /// <summary>سرعة القدم المزروعة في الجري (م/ث بحجم الملف): الجري يتسرع معها عشان القدم ما تتزحلق.</summary>
        public float RunFootSpeed;
        public float KickContact, KickLength;
        public float PunchImpact, PunchLength;
        /// <summary>الجسم على الأرض من هنا في حركة السقوط.</summary>
        public float DeathFallEnd;
        /// <summary>جزء حركة الزحلقة اللي ينعرض (من، لين) وسرعته.</summary>
        public float SlideFrom, SlideTo, SlideRate;
        /// <summary>جزء حركة المراوغة اللي ينعرض على طول المراوغة.</summary>
        public float DekeFrom, DekeTo;

        // حركات الموشن كابتشر (MocapLibrary، تنضاف وقت البناء). فاضية = نفس الحركات القديمة.
        /// <summary>أعلى نقطة لتحضير الركلة (القدم أبعد ما تكون ورا). صفر = التحضير القديم (نسبة من اللمسة).</summary>
        public float KickTop;
        /// <summary>الضربة (التدخل) حركة حقيقية: بدون اندفاعة الجذع بالكود.</summary>
        public bool RealHit;
        /// <summary>تمريرة بباطن القدم بحركة خاصة (فاضي = نفس الركلة).</summary>
        public string Pass;
        public float PassTop, PassContact, PassLength;
        /// <summary>احتفالات كاملة (تنعرض مرة وحدة، بدون تحريك الذراعين بالكود).</summary>
        public string[] Celebrations;
        public float[] CelebrationLengths;
        /// <summary>غطسة الحارس لليسار ولليمين (يمين/يسار اللاعب نفسه): الانطلاق، والوصول للأرض، والطول.</summary>
        public string SaveLeft, SaveRight;
        public float SaveTakeoff, SaveLand, SaveLength;
        /// <summary>جري بالكورة (دورة لمسات): طولها وسرعة الجسم فيها (م/ث بحجم الملف).</summary>
        public string Carry;
        public float CarryCycle, CarrySpeed;

        public MoveSet Clone() => (MoveSet)MemberwiseClone();

        /// <summary>لاعبنا (Quaternius): tools/art/footballer.json.</summary>
        public static readonly MoveSet Footballer = new MoveSet
        {
            Idle = "Idle", Run = "Run", Kick = "Kick_Right", Punch = "Punch_Right", Death = "Death",
            Wave = "Wave", Disappointed = "Idle_Neutral", Dodge = "Run_Right", Hold = "Idle_Gun",
            Walk = "Walk", StrafeLeft = "Run_Left", StrafeRight = "Run_Right", Backpedal = "Run_Back",
            IdleCycle = 1.66f, RunCycle = 0.8f, CelebrateCycle = 1.66f, RunFootSpeed = 3.03f,
            KickContact = 0.583f, KickLength = 0.917f, PunchImpact = 0.583f, PunchLength = 0.833f, DeathFallEnd = 0.75f,
        };

        /// <summary>
        /// HeroP1 بهيكله وحركاته (Tripo3D، tools/art/build_hero.py): الوقوف والجري والركلة والغطسة والشقلبة حقته،
        /// والباقي منقول من لاعبنا. الركلة عالية: أبعد نقطة للقدم قدام عند 0.667، وبعدها تطلع للرأس (متابعة).
        /// </summary>
        public static readonly MoveSet Hero = new MoveSet
        {
            Idle = "Idle", Run = "Run", Kick = "Kick_Right", Punch = "Punch_Right", Death = "Death",
            Wave = "Wave", Disappointed = "Idle_Neutral", Dodge = "Run_Right", Hold = "Idle",
            Slide = "Dive", Deke = "Flip",
            IdleCycle = 1.5f, RunCycle = 1.25f, CelebrateCycle = 1.66f, RunFootSpeed = 1.669f,
            KickContact = 0.667f, KickLength = 2.5f, PunchImpact = 0.583f, PunchLength = 0.833f, DeathFallEnd = 0.75f,
            // الغطسة: من الانطلاق (إطار 20) لين يلمس الأرض (50)، أسرع 1.7× عشان تلحق الزحلقة (0.73 ث)
            SlideFrom = 20f / 24f, SlideTo = 50f / 24f, SlideRate = 1.7f,
            // الشقلبة: من نزول اليدين (36) لين يرجع واقف (66)، على طول المراوغة
            DekeFrom = 36f / 24f, DekeTo = 66f / 24f,
        };
    }
}
