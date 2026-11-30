using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// التقوية (GDD §6): مسك زر القوة يصرف من عداد الفريق كل خطوة، واللاعب المتحكم فيه يصير مقوّى:
    /// أسرع، وتسديده أقوى، وما يطيح من الضربة. أول ما العداد يخلص أو يفلت الزر، ترجع طبيعي.
    /// الضربة القاتلة (تحتاج عداد ممتلئ) نظامها لاحقاً.
    /// </summary>
    public static class PowerSystem
    {
        public static void Step(MatchState state, MatchConfig config, in FrameInput input)
        {
            for (int i = 0; i < state.Players.Length; i++) state.Players[i].Powered = false;
            if (!PitchRules.IsLive(state)) return;

            Fixed drain = config.PerTickRate(config.Scoring.PowerDrainPerSecond);
            for (int c = 0; c < state.ControlledPlayer.Length; c++)
            {
                if (!input[c].IsHeld(InputButtons.Power)) continue;
                int team = MatchState.ControllerTeam(config, c);
                if (state.Meter[team] <= Fixed.Zero) continue;
                state.Meter[team] = Fixed.Max(Fixed.Zero, state.Meter[team] - drain);
                state.Players[state.ControlledPlayer[c]].Powered = true;
            }
        }
    }
}
