using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// الضربة القاتلة (GDD §7، D-050)، نفس خطوات الأصلية:
    /// 1. العداد ممتلئ + حامل الكرة يمسك تيربو ويضغط تمرير: الكرة ترتفع لزميل، وتنزل في دائرة قدامه،
    ///    واليد تنتقل للمستلم. (نص العداد ينصرف)
    /// 2. المستلم يدخل الدائرة ويضغط تسديد في نافذة التوقيت (الكرة نازلة وصارت بمستوى اللمسة، يدلها عمود ضوء):
    ///    لمسة في الهوا بأقوى تسديدة في اللعبة. (النص الثاني ينصرف)
    /// - لو مدافع دخل الدائرة قبل المستلم: الضربة تنقطع والكرة تصير رفعة عادية.
    /// - لو فات التوقيت: الكرة تنزل عادي، والنص الثاني يبقى في العداد (مثل الأصلية).
    /// يشتغل قبل KickSystem وSwitchSystem، فضغطات التمرير والتسديد اللي تخصه ما تصير تمريرة أو لمسة أولى.
    /// </summary>
    public static class KillerKickSystem
    {
        public static void Step(MatchState state, MatchConfig config, in FrameInput input)
        {
            if (!PitchRules.IsLive(state))
            {
                state.Specials.KillerTeam = SpecialsState.NoTeam;
                return;
            }
            if (state.Specials.KillerActive) Advance(state, config, input);
            else for (int c = 0; c < state.ControlledPlayer.Length; c++) TryStart(state, config, c, input[c]);
        }

        /// <summary>
        /// المستلم في ضربة قاتلة شغالة: أزراره للضربة بس (ما تصير ضربة جسدية ولا لمسة أولى ولا تبديل).
        /// </summary>
        public static bool IsReceiver(MatchState state, int player) =>
            state.Specials.KillerActive && state.Specials.KillerReceiver == player;

        /// <summary>العداد ممتلئ: الضربة القاتلة جاهزة.</summary>
        public static bool IsReady(MatchState state, MatchConfig config, int team) => state.Meter[team] >= config.Scoring.MeterMax;

        private static void TryStart(MatchState state, MatchConfig config, int c, PlayerInput pin)
        {
            int kicker = state.ControlledPlayer[c];
            var p = state.Players[kicker];
            if (state.Ball.CarrierIndex != kicker || p.Action != PlayerAction.None || p.IsGoalkeeper) return;
            if (!IsReady(state, config, p.Team) || !pin.IsHeld(InputButtons.Turbo)) return;
            if (!InputTrackingSystem.HasBufferedPress(state, config, c, InputButtons.Pass)) return;

            FixedVector2 aim = pin.HasMove ? pin.MoveVector.Normalized : p.Facing;
            Fixed cone = pin.HasMove ? config.Kick.PassConeHalfAngleDegrees : config.Kick.NeutralPassConeHalfAngleDegrees;
            int receiver = KickSystem.FindPassTarget(state, config, kicker, aim, cone);
            if (receiver < 0 || state.Players[receiver].IsGoalkeeper) receiver = KickSystem.NearestTeammate(state, kicker);
            if (receiver < 0) return;
            InputTrackingSystem.ConsumePress(state, c, InputButtons.Pass);

            var sp = config.Specials;
            state.Meter[p.Team] = state.Meter[p.Team] - config.Scoring.MeterMax / 2;

            // الدائرة قدام المستلم باتجاه مرمى الخصم، داخل الملعب
            FixedVector2 toGoal = (PitchRules.OpponentGoalCenter(state, config, p.Team) - state.Players[receiver].Position).Normalized;
            FixedVector2 spot = KeepInside(config, state.Players[receiver].Position + toGoal * sp.KillerLandingAhead);

            // رفعة تطير KillerFlightTime بالضبط وتنزل في الدائرة (نفس فيزياء التمريرة العالية)
            Fixed flight = sp.KillerFlightTime;
            FixedVector2 horizontal = (spot - state.Ball.Position) / flight;
            Fixed up = config.Ball.Gravity * flight / 2;
            KickSystem.Release(state, config, kicker, horizontal, up, config.TicksFor(config.Kick.LobPassRecovery));
            state.Ball.IntendedReceiver = receiver;
            state.ControlledPlayer[c] = receiver;

            ref SpecialsState s = ref state.Specials;
            s.KillerTeam = p.Team;
            s.KillerReceiver = receiver;
            s.KillerSpot = spot;
        }

        private static void Advance(MatchState state, MatchConfig config, in FrameInput input)
        {
            ref SpecialsState s = ref state.Specials;
            var sp = config.Specials;
            Fixed r = sp.KillerCircleRadius;

            // الكرة انمسكت أو نزلت الأرض: انتهت (النص الثاني يبقى في العداد)
            if (state.Ball.IsCarried || state.Ball.Height == Fixed.Zero) { End(state); return; }

            // مدافع سبق المستلم للدائرة: قطعها
            bool receiverIn = (state.Players[s.KillerReceiver].Position - s.KillerSpot).SqrMagnitude <= r * r;
            if (!receiverIn && DefenderInCircle(state, s.KillerTeam, s.KillerSpot, r)) { End(state); return; }

            int c = PitchRules.ControllerOf(state, s.KillerReceiver);
            if (c < 0 || !InputTrackingSystem.HasBufferedPress(state, config, c, InputButtons.Shoot)) return;
            if (!InTimingWindow(state, config)) return; // الضغطة تنحفظ (6 إطارات) لين يظهر العمود، وإلا تضيع
            InputTrackingSystem.ConsumePress(state, c, InputButtons.Shoot);
            if (!receiverIn || state.Players[s.KillerReceiver].Action != PlayerAction.None) return;

            int team = s.KillerTeam;
            state.Meter[team] = Fixed.Max(Fixed.Zero, state.Meter[team] - config.Scoring.MeterMax / 2);
            KickSystem.FireSpecialShot(state, config, s.KillerReceiver, input[c], sp.KillerShotSpeed, sp.KillerShotLift, BallState.SpecialKiller);
            End(state);
        }

        /// <summary>
        /// عمود الضوء الأخضر: الكرة نازلة وصارت بارتفاع اللمسة (KillerVolleyHeight). من هالارتفاع للأرض ~8 إطارات.
        /// </summary>
        public static bool InTimingWindow(MatchState state, MatchConfig config)
        {
            var ball = state.Ball;
            return state.Specials.KillerActive && !ball.IsCarried && ball.VerticalVelocity < Fixed.Zero
                && ball.Height > Fixed.Zero && ball.Height <= config.Specials.KillerVolleyHeight;
        }

        private static void End(MatchState state)
        {
            state.Specials.KillerTeam = SpecialsState.NoTeam;
            state.Specials.KillerReceiver = BallState.NoCarrier;
        }

        private static bool DefenderInCircle(MatchState state, int attackingTeam, FixedVector2 spot, Fixed radius)
        {
            for (int i = 0; i < state.Players.Length; i++)
            {
                var p = state.Players[i];
                if (p.Team == attackingTeam || p.IsGoalkeeper) continue;
                if ((p.Position - spot).SqrMagnitude <= radius * radius) return true;
            }
            return false;
        }

        private static FixedVector2 KeepInside(MatchConfig config, FixedVector2 p)
        {
            Fixed m = config.Specials.KillerCircleRadius;
            Fixed x = config.Pitch.HalfLength - m, y = config.Pitch.HalfWidth - m;
            return new FixedVector2(Fixed.Clamp(p.X, -x, x), Fixed.Clamp(p.Y, -y, y));
        }
    }
}
