namespace Game.Presentation.View
{
    public enum CameraMode : byte
    {
        /// <summary>واسع وهادئ، يبين عرض الملعب كامل. الافتراضي (D-007).</summary>
        Competitive = 0,
        /// <summary>جانبي أقرب، يتبع الكرة، تقريب خفيف قرب المرمى.</summary>
        Classic = 1,
        /// <summary>زاوية قطرية باتجاه مرمى الهجوم، يتبع حامل الكرة، تقريب قوي.</summary>
        Cinematic = 2,
        /// <summary>
        /// الأركيد (الافتراضي من D-059): قريبة مثل الأصلية الجانبية، الشخصيات كبيرة مثل ألعاب القتال،
        /// تتبع الكرة بالطول والعرض، وتميل شوي للاعبك عشان ما يطلع من الشاشة.
        /// </summary>
        Arena = 3,
    }

    /// <summary>
    /// أرقام وضع كاميرا واحد (GDD §9). أرقام عرض، مو لعب، فمكانها Presentation (CLAUDE.md).
    /// المسافة ما تنكتب: تنحسب من "كم يبان من الملعب" ونسبة الشاشة، فتضبط على أي شاشة.
    /// </summary>
    public readonly struct CameraProfile
    {
        public readonly string Name;
        /// <summary>ميل الكاميرا للأسفل بالدرجات.</summary>
        public readonly float PitchDegrees;
        /// <summary>زاوية الرؤية العمودية بالدرجات.</summary>
        public readonly float VerticalFov;
        /// <summary>كم يبان من طول الملعب عرضياً عند نقطة التركيز (0..1).</summary>
        public readonly float VisibleLengthFraction;
        /// <summary>لازم عرض الملعب كامل (36 م + الجدران) يبان دائماً؟ لو نعم، الكاميرا تبعد لين يبان.</summary>
        public readonly bool FitFullWidth;
        /// <summary>سبق باتجاه هجوم الفريق اللي معه الكرة، كنسبة من عرض الشاشة.</summary>
        public readonly float LeadFraction;
        /// <summary>زمن النعومة بالثواني (أصغر = تلحق أسرع).</summary>
        public readonly float SmoothTime;
        /// <summary>منطقة ميتة كنسبة من عرض الشاشة: الكرة تتحرك فيها والكاميرا ثابتة.</summary>
        public readonly float DeadZoneFraction;
        /// <summary>كم تقرب الكاميرا قرب المرمى (0 = بدون، 0.3 = تقرب 30%).</summary>
        public readonly float GoalZoomStrength;
        /// <summary>دوران أفقي باتجاه مرمى الهجوم (الوضع القطري)، بالدرجات.</summary>
        public readonly float DiagonalYawDegrees;
        /// <summary>تتبع حامل الكرة (لو فيه) بدل الكرة نفسها.</summary>
        public readonly bool FollowCarrier;
        /// <summary>كم تميل نقطة التركيز من الكرة باتجاه لاعب اليد الأولى (0 = الكرة بس).</summary>
        public readonly float ControlledPull;
        /// <summary>إزاحة التركيز لبعيد (متر)، عشان الواجهة فوق ما تغطي اللعب في الأوضاع القريبة.</summary>
        public readonly float FarBias;

        public CameraProfile(string name, float pitchDegrees, float verticalFov, float visibleLengthFraction, bool fitFullWidth,
            float leadFraction, float smoothTime, float deadZoneFraction, float goalZoomStrength, float diagonalYawDegrees, bool followCarrier,
            float controlledPull = 0f, float farBias = 0f)
        {
            ControlledPull = controlledPull;
            FarBias = farBias;
            Name = name;
            PitchDegrees = pitchDegrees;
            VerticalFov = verticalFov;
            VisibleLengthFraction = visibleLengthFraction;
            FitFullWidth = fitFullWidth;
            LeadFraction = leadFraction;
            SmoothTime = smoothTime;
            DeadZoneFraction = deadZoneFraction;
            GoalZoomStrength = goalZoomStrength;
            DiagonalYawDegrees = diagonalYawDegrees;
            FollowCarrier = followCarrier;
        }

        // الأرقام من GDD §9 (مقاسة من الأصلية وماريو، research/notes/01).
        // التنافسي: الشرط "عرض الملعب كامل" يغلب "65% من الطول"، فيبان ~80% على 16:9 (D-043).
        public static readonly CameraProfile Competitive = new CameraProfile(
            "Competitive", pitchDegrees: 50f, verticalFov: 40f, visibleLengthFraction: 0.65f, fitFullWidth: true,
            leadFraction: 0.15f, smoothTime: 0.30f, deadZoneFraction: 0.12f, goalZoomStrength: 0f, diagonalYawDegrees: 0f, followCarrier: false);

        public static readonly CameraProfile Classic = new CameraProfile(
            "Classic", pitchDegrees: 38f, verticalFov: 35f, visibleLengthFraction: 0.40f, fitFullWidth: false,
            leadFraction: 0f, smoothTime: 0.20f, deadZoneFraction: 0.06f, goalZoomStrength: 0.12f, diagonalYawDegrees: 0f, followCarrier: false);

        public static readonly CameraProfile Cinematic = new CameraProfile(
            "Cinematic", pitchDegrees: 32f, verticalFov: 35f, visibleLengthFraction: 0.30f, fitFullWidth: false,
            leadFraction: 0f, smoothTime: 0.12f, deadZoneFraction: 0f, goalZoomStrength: 0.30f, diagonalYawDegrees: 35f, followCarrier: true);

        // الأركيد (D-059): مثل الأصلية الجانبية (35-45% من الطول، ميل 35-40°، research/notes/01) بس أقرب شوي:
        // اللاعب القريب ياخذ ~22% من ارتفاع الشاشة بدل ~9% في التنافسي. العرض ما يبان كامل، فتتبع الكرة بالعرض كمان.
        public static readonly CameraProfile Arena = new CameraProfile(
            "Arena", pitchDegrees: 42f, verticalFov: 36f, visibleLengthFraction: 0.342f, fitFullWidth: false,
            leadFraction: 0.089f, smoothTime: 0.185f, deadZoneFraction: 0.034f, goalZoomStrength: 0.075f, diagonalYawDegrees: 0f, followCarrier: false,
            controlledPull: 0.13f, farBias: 1.72f);

        /// <summary>ترتيب التبديل بزر الكاميرا: الأركيد أول (الافتراضي).</summary>
        private static readonly CameraMode[] Order = { CameraMode.Arena, CameraMode.Competitive, CameraMode.Classic, CameraMode.Cinematic };

        /// <summary>الوضع اللي بعده بالترتيب (زر التبديل).</summary>
        public static CameraMode Next(CameraMode mode)
        {
            int i = System.Array.IndexOf(Order, mode);
            return Order[(i + 1) % Order.Length];
        }

        public static CameraMode Sanitize(int stored) => System.Array.IndexOf(Order, (CameraMode)stored) >= 0 && stored >= 0 ? (CameraMode)stored : CameraMode.Arena;

        public static CameraProfile For(CameraMode mode) => mode switch
        {
            CameraMode.Arena => Arena,
            CameraMode.Classic => Classic,
            CameraMode.Cinematic => Cinematic,
            _ => Competitive,
        };
    }
}
