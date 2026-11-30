using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// أسئلة عامة عن الملعب والفرق تحتاجها أكثر من نظام. مكان واحد عشان ما تتكرر.
    /// </summary>
    public static class PitchRules
    {
        /// <summary>
        /// اتجاه هجوم الفريق على X: +1 أو -1. الفريق 0 يهاجم +X في الفترات الزوجية،
        /// والفرق تبدل الجهات كل فترة (D-022).
        /// </summary>
        public static int AttackSign(MatchState state, int team)
        {
            int sign = team == 0 ? 1 : -1;
            return state.Period % 2 == 0 ? sign : -sign;
        }

        /// <summary>اللعب الحر (حركة، ركل، التقاط) مسموح بس في مرحلة اللعب.</summary>
        public static bool IsLive(MatchState state) => state.Phase == MatchPhase.Playing;

        /// <summary>مركز مرمى الخصم اللي يهاجمه الفريق.</summary>
        public static FixedVector2 OpponentGoalCenter(MatchState state, MatchConfig config, int team) =>
            new FixedVector2(config.Pitch.HalfLength * AttackSign(state, team), Fixed.Zero);

        /// <summary>رقم اليد اللي تتحكم في اللاعب، أو -1 لو ما عليه يد (أقل رقم يفوز).</summary>
        public static int ControllerOf(MatchState state, int playerIndex)
        {
            for (int c = 0; c < state.ControlledPlayer.Length; c++)
                if (state.ControlledPlayer[c] == playerIndex) return c;
            return -1;
        }
    }
}
