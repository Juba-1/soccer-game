using Game.Simulation.Core;

namespace Game.Simulation.State
{
    /// <summary>
    /// حالة الكرة. الحركة على الأرض (X,Y) منفصلة عن الارتفاع، لأن أغلب اللعب على الأرض
    /// والارتفاع يحتاجه فقط للتسديد العالي والارتداد.
    /// </summary>
    public struct BallState
    {
        /// <summary>قيمة CarrierIndex لما ما أحد ماسك الكرة.</summary>
        public const int NoCarrier = -1;

        public FixedVector2 Position;
        public FixedVector2 Velocity;
        /// <summary>ارتفاع مركز الكرة فوق الأرض ناقص نصف قطرها (0 = على الأرض).</summary>
        public Fixed Height;
        public Fixed VerticalVelocity;
        /// <summary>رقم اللاعب الماسك الكرة، أو NoCarrier.</summary>
        public int CarrierIndex;
        /// <summary>الزميل اللي انرسلت له التمريرة (لين أحد يلتقطها)، أو NoCarrier.</summary>
        public int IntendedReceiver;
        /// <summary>الخطوة اللي مسك فيها الماسك الحالي الكرة.</summary>
        public int CarrierSinceTick;
        /// <summary>آخر لاعب ركل الكرة (للنقاط)، أو NoCarrier.</summary>
        public int LastKicker;
        /// <summary>نوع آخر ركلة: 0 ما فيه، 1 تمريرة، 2 تسديدة.</summary>
        public int LastKickKind;

        public const int KickNone = 0, KickPass = 1, KickShot = 2;

        /// <summary>آخر تسديدة كانت حركة خاصة؟ (الحارس يتعب منها أكثر، والعرض يبرزها.)</summary>
        public int SpecialShot;
        public const int SpecialNone = 0, SpecialSpotlight = 1, SpecialKiller = 2;

        public bool IsCarried => CarrierIndex != NoCarrier;

        public void AddToHash(ref StateHasher hasher)
        {
            hasher.Add(Position);
            hasher.Add(Velocity);
            hasher.Add(Height);
            hasher.Add(VerticalVelocity);
            hasher.Add(CarrierIndex);
            hasher.Add(IntendedReceiver);
            hasher.Add(CarrierSinceTick);
            hasher.Add(LastKicker);
            hasher.Add(LastKickKind);
            hasher.Add(SpecialShot);
        }
    }
}
