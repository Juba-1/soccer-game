using Game.Simulation.Core;

namespace Game.Simulation.State
{
    /// <summary>
    /// الحركات الخاصة الشغالة الحين (GDD §7): الضوء، والضربة القاتلة. قيمة واحدة لكل وحدة،
    /// لأن ما فيه أكثر من ضوء ولا أكثر من ضربة قاتلة في نفس الوقت.
    /// </summary>
    public struct SpecialsState
    {
        public const int NoTeam = -1;

        /// <summary>الفريق اللي له الضوء الحين، أو NoTeam.</summary>
        public int SpotlightTeam;
        public FixedVector2 SpotlightPosition;
        /// <summary>الضوء يمشي على الملعب، واللاعب يلحقه.</summary>
        public FixedVector2 SpotlightVelocity;
        /// <summary>الضوء يختفي في هذي الخطوة.</summary>
        public int SpotlightEndTick;

        /// <summary>الفريق اللي رفع ضربة قاتلة، أو NoTeam.</summary>
        public int KillerTeam;
        public int KillerReceiver;
        /// <summary>مكان الدائرة اللي تنزل فيها الكرة.</summary>
        public FixedVector2 KillerSpot;
        /// <summary>الخطوة اللي توصل فيها الكرة للدائرة (نهاية نافذة التوقيت).</summary>
        public int KillerLandTick;

        public static SpecialsState None => new SpecialsState
        {
            SpotlightTeam = NoTeam,
            SpotlightEndTick = MatchState.Never,
            KillerTeam = NoTeam,
            KillerReceiver = BallState.NoCarrier,
            KillerLandTick = MatchState.Never,
        };

        public bool SpotlightActive => SpotlightTeam != NoTeam;
        public bool KillerActive => KillerTeam != NoTeam;

        public void AddToHash(ref StateHasher h)
        {
            h.Add(SpotlightTeam);
            h.Add(SpotlightPosition);
            h.Add(SpotlightVelocity);
            h.Add(SpotlightEndTick);
            h.Add(KillerTeam);
            h.Add(KillerReceiver);
            h.Add(KillerSpot);
            h.Add(KillerLandTick);
        }
    }
}
