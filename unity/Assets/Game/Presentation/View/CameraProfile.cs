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

        public CameraProfile(string name, float pitchDegrees, float verticalFov, float visibleLengthFraction, bool fitFullWidth,
            float leadFraction, float smoothTime, float deadZoneFraction, float goalZoomStrength, float diagonalYawDegrees, bool followCarrier)
        {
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

        private const int ModeCount = 3;

        /// <summary>الوضع اللي بعده بالترتيب (زر التبديل).</summary>
        public static CameraMode Next(CameraMode mode) => (CameraMode)(((int)mode + 1) % ModeCount);

        public static CameraMode Sanitize(int stored) => stored >= 0 && stored < ModeCount ? (CameraMode)stored : CameraMode.Competitive;

        public static CameraProfile For(CameraMode mode) => mode switch
        {
            CameraMode.Classic => Classic,
            CameraMode.Cinematic => Cinematic,
            _ => Competitive,
        };
    }
}
