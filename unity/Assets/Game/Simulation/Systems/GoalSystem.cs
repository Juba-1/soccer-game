using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// يكشف الأهداف: الكرة عبرت خط المرمى بالكامل (مركزها ورا الخط بنصف قطرها) داخل فتحة المرمى.
    /// الفريق اللي يهاجم هذيك الجهة يسجل. يشتغل بعد فيزياء الكرة.
    /// </summary>
    public static class GoalSystem
    {
        public static void Step(MatchState state, MatchConfig config)
        {
            if (state.Phase != MatchPhase.Playing) return;
            var ball = state.Ball;
            Fixed line = config.Pitch.HalfLength + config.Ball.Radius;
            if (Fixed.Abs(ball.Position.X) < line) return;

            int side = ball.Position.X > Fixed.Zero ? 1 : -1;
            for (int team = 0; team < config.Teams.TeamCount; team++)
            {
                if (PitchRules.AttackSign(state, team) != side) continue;
                var ballNow = state.Ball;
                if (ballNow.LastKickKind == BallState.KickShot && ballNow.LastKicker >= 0 && state.Players[ballNow.LastKicker].Team == team)
                    ScoringSystem.Award(state, config, team, ScoreKind.ShotOnTarget);
                MatchFlowSystem.RegisterGoal(state, config, team);
                return;
            }
        }
    }
}
