using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// مين ماسك الكرة. الكرة الحرة القريبة من الأرض يلتقطها أقرب لاعب حر ضمن المدى.
    /// التعادل في المسافة يروح للرقم الأصغر (ترتيب ثابت = حتمية وعدالة قابلة للفحص).
    /// TakeBall هو الطريق الوحيد لمسك الكرة الحرة (الالتقاط هنا، ومسكة الحارس في GoalkeeperSystem):
    /// يحسب النقاط، ويقطع كومبو الخصم، وينقل اليد للماسك.
    /// </summary>
    public static class PossessionSystem
    {
        public static void Step(MatchState state, MatchConfig config)
        {
            if (state.Phase == MatchPhase.GoalScored || state.Phase == MatchPhase.FullTime) return;
            ref BallState ball = ref state.Ball;
            if (ball.IsCarried || ball.Height > config.Ball.PickupMaxHeight) return;

            Fixed pickupSq = config.Ball.PickupRadius * config.Ball.PickupRadius;
            // مسار الكرة في هذي الخطوة (مو نقطتها بس): الكرة السريعة تقطع ~0.7 م بالخطوة وممكن تعدي لاعب واقف في طريقها
            FixedVector2 from = ball.Position - ball.Velocity * config.DeltaTime;
            int best = BallState.NoCarrier;
            Fixed bestSq = Fixed.Zero;

            for (int i = 0; i < state.Players.Length; i++)
            {
                if (state.Tick < state.Players[i].PickupLockUntilTick) continue; // اللي ركلها للتو
                if (!CanPickUp(state.Players[i].Action)) continue;
                if (GoalkeeperSystem.HandlesIncomingBall(state, config, i)) continue;
                if (KillerKickSystem.IsReceiver(state, i)) continue; // ينتظر اللمسة في الهوا
                Fixed distSq = FixedGeometry.DistanceSqToSegment(state.Players[i].Position, from, ball.Position);
                if (distSq > pickupSq) continue;
                if (best == BallState.NoCarrier || distSq < bestSq)
                {
                    best = i;
                    bestSq = distSq;
                }
            }

            if (best == BallState.NoCarrier) return;
            TakeBall(state, config, best);
        }

        /// <summary>اللاعب يمسك الكرة الحرة.</summary>
        public static void TakeBall(MatchState state, MatchConfig config, int player)
        {
            ref BallState ball = ref state.Ball;
            ball.CarrierIndex = player;
            ball.CarrierSinceTick = state.Tick;
            ball.IntendedReceiver = BallState.NoCarrier;
            ScorePickup(state, config, player);
            ball.LastKicker = BallState.NoCarrier;
            ball.LastKickKind = BallState.KickNone;
            ball.SpecialShot = BallState.SpecialNone;
            // اللمسات المحجوزة عند غيره تنلغي (الكرة ما وصلتهم)
            for (int i = 0; i < state.Players.Length; i++)
                if (i != player) state.Players[i].QueuedKick = Game.Simulation.Input.InputButtons.None;
            BallPhysicsSystem.FollowCarrier(state, config);
            GiveControlToCarrier(state, config, player);
        }

        /// <summary>
        /// نقاط الالتقاط: زميل استلم تمريرة = تمريرة مكتملة. الحارس الخصم مسك تسديدة = تسديدة على المرمى.
        /// الخصم أخذ الكرة = كومبو الفريق الثاني ينقطع.
        /// </summary>
        private static void ScorePickup(MatchState state, MatchConfig config, int receiver)
        {
            var ball = state.Ball;
            int team = state.Players[receiver].Team;
            if (ball.LastKicker >= 0)
            {
                int kickerTeam = state.Players[ball.LastKicker].Team;
                if (ball.LastKickKind == BallState.KickPass && kickerTeam == team && ball.LastKicker != receiver)
                    ScoringSystem.Award(state, config, team, ScoreKind.Pass);
                else if (ball.LastKickKind == BallState.KickShot && kickerTeam != team && state.Players[receiver].IsGoalkeeper)
                    ScoringSystem.Award(state, config, kickerTeam, ScoreKind.ShotOnTarget);
            }
            for (int t = 0; t < config.Teams.TeamCount; t++)
                if (t != team) ScoringSystem.BreakCombo(state, t);
        }

        /// <summary>
        /// يلتقط الكرة الحرة بس اللاعب الحر أو اللي يتزحلق. اللي يضرب أو يرجع أو يتفادى أو طايح ما يلتقط،
        /// عشان الضربة تطيّر الكرة للتنافس عليها، مو تصير سرقة تلقائية للضارب.
        /// </summary>
        public static bool CanPickUp(PlayerAction action) => action == PlayerAction.None || action == PlayerAction.Slide;

        /// <summary>
        /// اليد تنتقل للي مسك الكرة، والحارس بعد (D-046): اللاعب يوجه تمريرته أو يشتتها.
        /// لو ما تصرف خلال ManualHoldLimit، الحارس يمرر آلياً (GoalkeeperSystem).
        /// </summary>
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
