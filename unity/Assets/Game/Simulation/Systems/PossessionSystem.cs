using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// مين ماسك الكرة. الكرة الحرة القريبة من الأرض يلتقطها أقرب لاعب ضمن المدى.
    /// التعادل في المسافة يروح للرقم الأصغر (ترتيب ثابت = حتمية وعدالة قابلة للفحص).
    /// لما فريق ياخذ الكرة، اليد اللي تلعب له تنتقل للاعب الماسكها.
    /// الخطف والضرب والتمرير أنظمة لاحقة.
    /// </summary>
    public static class PossessionSystem
    {
        public static void Step(MatchState state, MatchConfig config)
        {
            if (state.Phase == MatchPhase.GoalScored || state.Phase == MatchPhase.FullTime) return;
            ref BallState ball = ref state.Ball;
            if (ball.IsCarried || ball.Height > config.Ball.PickupMaxHeight) return;

            Fixed pickupSq = config.Ball.PickupRadius * config.Ball.PickupRadius;
            int best = BallState.NoCarrier;
            Fixed bestSq = Fixed.Zero;

            for (int i = 0; i < state.Players.Length; i++)
            {
                if (state.Tick < state.Players[i].PickupLockUntilTick) continue; // اللي ركلها للتو
                if (!CanPickUp(state.Players[i].Action)) continue;
                Fixed distSq = (state.Players[i].Position - ball.Position).SqrMagnitude;
                if (distSq > pickupSq) continue;
                if (best == BallState.NoCarrier || distSq < bestSq)
                {
                    best = i;
                    bestSq = distSq;
                }
            }

            if (best == BallState.NoCarrier) return;

            ball.CarrierIndex = best;
            ball.IntendedReceiver = BallState.NoCarrier;
            // اللمسات المحجوزة عند غيره تنلغي (الكرة ما وصلتهم)
            for (int i = 0; i < state.Players.Length; i++)
                if (i != best) state.Players[i].QueuedKick = Game.Simulation.Input.InputButtons.None;
            BallPhysicsSystem.FollowCarrier(state, config);
            GiveControlToCarrier(state, config, best);
        }

        /// <summary>
        /// يلتقط الكرة الحرة بس اللاعب الحر أو اللي يتزحلق. اللي يضرب أو يرجع أو يتفادى أو طايح ما يلتقط،
        /// عشان الضربة تطيّر الكرة للتنافس عليها، مو تصير سرقة تلقائية للضارب.
        /// </summary>
        public static bool CanPickUp(PlayerAction action) => action == PlayerAction.None || action == PlayerAction.Slide;

        private static void GiveControlToCarrier(MatchState state, MatchConfig config, int carrier)
        {
            int team = state.Players[carrier].Team;
            for (int c = 0; c < state.ControlledPlayer.Length; c++)
            {
                if (MatchState.ControllerTeam(config, c) != team) continue;
                state.ControlledPlayer[c] = carrier;
                return; // يد وحدة بس تنتقل (لو فيه يدين لنفس الفريق، الثانية تبقى على لاعبها)
            }
        }
    }
}
