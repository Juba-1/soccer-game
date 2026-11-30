using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// تبديل اللاعب المتحكم فيه (D-011)، بس لما يدك مو على حامل الكرة:
    /// - ذكي: زر التمرير ينقلك لأهم زميل = الأقرب للكرة، مع أفضلية للي بين الكرة ومرماه.
    /// - يدوي: دفة بالعصا اليمنى تنقلك للزميل اللي باتجاهها.
    /// الحارس ما يدخل التبديل (تحكمه يجي مع نظام الحارس).
    /// يشتغل بعد KickSystem، فضغطة التمرير عند حامل الكرة تكون تمريرة مو تبديل.
    /// </summary>
    public static class SwitchSystem
    {
        public static void Step(MatchState state, MatchConfig config, in FrameInput input)
        {
            for (int c = 0; c < state.ControlledPlayer.Length; c++)
            {
                PlayerInput pin = input[c];
                bool engagedNow = StickEngaged(pin, config);
                bool flick = engagedNow && !state.SwitchStickEngaged[c];
                state.SwitchStickEngaged[c] = engagedNow;

                if (!PitchRules.IsLive(state)) continue;
                int current = state.ControlledPlayer[c];
                if (state.Ball.CarrierIndex == current || KillerKickSystem.IsReceiver(state, current)) continue;

                // الكرة جاية لك: الضغطة تنحجز لمسة أولى بدل التبديل
                if (BallComingTo(state, config, current))
                {
                    if (QueueOneTouch(state, config, c, current, InputButtons.Shoot)) continue;
                    if (QueueOneTouch(state, config, c, current, InputButtons.Pass)) continue;
                }

                if (flick)
                {
                    var dir = new FixedVector2(Fixed.FromRatio(pin.SwitchX, PlayerInput.AxisMax), Fixed.FromRatio(pin.SwitchY, PlayerInput.AxisMax)).Normalized;
                    int target = ManualTarget(state, config, current, dir);
                    if (target >= 0) state.ControlledPlayer[c] = target;
                }
                else if (InputTrackingSystem.HasBufferedPress(state, config, c, InputButtons.Pass))
                {
                    InputTrackingSystem.ConsumePress(state, c, InputButtons.Pass);
                    int target = SmartTarget(state, config, current);
                    if (target >= 0) state.ControlledPlayer[c] = target;
                }
            }
        }

        /// <summary>الكرة حرة ومرسلة له، أو حرة وقريبة منه ضمن مدى اللمسة الأولى.</summary>
        public static bool BallComingTo(MatchState state, MatchConfig config, int player)
        {
            var ball = state.Ball;
            if (ball.IsCarried) return false;
            if (ball.IntendedReceiver == player) return true;
            Fixed range = config.Kick.OneTouchRange;
            return (state.Players[player].Position - ball.Position).SqrMagnitude <= range * range;
        }

        private static bool QueueOneTouch(MatchState state, MatchConfig config, int c, int player, InputButtons button)
        {
            if (!InputTrackingSystem.HasBufferedPress(state, config, c, button)) return false;
            InputTrackingSystem.ConsumePress(state, c, button);
            state.Players[player].QueuedKick = button;
            return true;
        }

        /// <summary>أهم زميل للموقف (غير الحالي والحارس). -1 لو ما فيه.</summary>
        public static int SmartTarget(MatchState state, MatchConfig config, int current)
        {
            int team = state.Players[current].Team;
            FixedVector2 ball = state.Ball.Position;
            int ownGoalSign = -PitchRules.AttackSign(state, team);
            int best = -1;
            Fixed bestScore = Fixed.Zero;
            for (int j = 0; j < state.Players.Length; j++)
            {
                var p = state.Players[j];
                if (j == current || p.Team != team || p.IsGoalkeeper) continue;
                Fixed score = (p.Position - ball).Magnitude;
                // بين الكرة ومرماه = أقرب لمرماه من الكرة على X
                bool goalSide = ownGoalSign > 0 ? p.Position.X > ball.X : p.Position.X < ball.X;
                if (goalSide) score = score - config.Switching.GoalSideBonus;
                if (best < 0 || score < bestScore) { best = j; bestScore = score; }
            }
            return best;
        }

        /// <summary>الزميل (غير الحالي والحارس) الأقرب لاتجاه العصا داخل المخروط، ثم الأقرب مسافة.</summary>
        public static int ManualTarget(MatchState state, MatchConfig config, int current, FixedVector2 dir)
        {
            var from = state.Players[current];
            Fixed cosCone = FixedMath.Cos(FixedMath.DegreesToRadians(config.Switching.ManualSwitchConeHalfAngleDegrees));
            int best = -1;
            Fixed bestCos = Fixed.Zero, bestDistSq = Fixed.Zero;
            for (int j = 0; j < state.Players.Length; j++)
            {
                var p = state.Players[j];
                if (j == current || p.Team != from.Team || p.IsGoalkeeper) continue;
                FixedVector2 delta = p.Position - from.Position;
                Fixed distSq = delta.SqrMagnitude;
                if (distSq == Fixed.Zero) continue;
                Fixed cos = FixedVector2.Dot(delta.Normalized, dir);
                if (cos < cosCone) continue;
                if (best < 0 || cos > bestCos || (cos == bestCos && distSq < bestDistSq))
                {
                    best = j; bestCos = cos; bestDistSq = distSq;
                }
            }
            return best;
        }

        private static bool StickEngaged(PlayerInput pin, MatchConfig config)
        {
            Fixed x = Fixed.FromRatio(pin.SwitchX, PlayerInput.AxisMax);
            Fixed y = Fixed.FromRatio(pin.SwitchY, PlayerInput.AxisMax);
            Fixed t = config.Switching.ManualSwitchThreshold;
            return x * x + y * y >= t * t;
        }
    }
}
