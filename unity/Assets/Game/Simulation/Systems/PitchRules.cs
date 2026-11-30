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
        /// <summary>اتجاه هجوم الفريق على X: +1 أو -1.</summary>
        public static int AttackSign(MatchState state, int team) => team == 0 ? 1 : -1;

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
