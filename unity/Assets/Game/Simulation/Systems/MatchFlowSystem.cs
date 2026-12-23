using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// سير المباراة (GDD §2): بداية ← لعب ← هدف ← بداية ... ← نهاية الشوط ← تبديل الجهات ← ...
    /// تعادل بعد الشوطين = أشواط إضافية بهدف ذهبي (دقيقة لكل شوط) لين أحد يسجل.
    /// المسؤولية: المراحل والوقت والنتيجة وترتيب اللاعبين للبداية. مين يسجل في GoalSystem.
    /// </summary>
    public static class MatchFlowSystem
    {
        /// <summary>يشتغل أول كل خطوة (بعد قراءة الأزرار).</summary>
        public static void Step(MatchState state, MatchConfig config)
        {
            int elapsed = state.Tick - state.PhaseStartTick;
            var rules = config.Rules;

            switch (state.Phase)
            {
                case MatchPhase.Kickoff:
                    if (!state.Ball.IsCarried)
                    {
                        SetPhase(state, MatchPhase.Playing); // الكرة انلعبت في الخطوة اللي قبل
                        AdvanceClock(state, config);
                    }
                    else if (elapsed >= config.TicksFor(rules.KickoffAutoPassTime))
                    {
                        AutoKickoffPass(state, config);
                    }
                    break;

                case MatchPhase.Playing:
                    AdvanceClock(state, config);
                    break;

                case MatchPhase.GoalScored:
                    if (elapsed < config.TicksFor(rules.GoalCelebrationTime)) break;
                    if (state.Period >= 2) SetPhase(state, MatchPhase.FullTime); // هدف ذهبي
                    else ResetForKickoff(state, config, state.KickoffTeam);
                    break;
            }
        }

        /// <summary>يسجل هدف للفريق ويوقف اللعب للاحتفال. الفريق اللي انسجل عليه يبدأ.</summary>
        public static void RegisterGoal(MatchState state, MatchConfig config, int scoringTeam)
        {
            state.Score[scoringTeam]++;
            state.KickoffTeam = (scoringTeam + 1) % config.Teams.TeamCount;
            SetPhase(state, MatchPhase.GoalScored);
        }

        /// <summary>
        /// يرتب اللاعبين للبداية: كل فريق في نصه حسب جهة هجومه في الفترة الحالية،
        /// والكرة مع لاعب الوسط (الخانة 1) للفريق اللي يبدأ، والأيادي على لاعب الوسط.
        /// </summary>
        public static void ResetForKickoff(MatchState state, MatchConfig config, int kickoffTeam)
        {
            var teams = config.Teams;
            state.KickoffTeam = kickoffTeam;
            for (int team = 0; team < teams.TeamCount; team++)
            {
                Fixed side = Fixed.FromInt(PitchRules.AttackSign(state, team));
                for (int slot = 0; slot < teams.PlayersPerTeam; slot++)
                {
                    ref PlayerState p = ref state.Players[MatchState.PlayerIndex(config, team, slot)];
                    FixedVector2 f = teams.KickoffFormation[slot];
                    p.Position = new FixedVector2(f.X * config.Pitch.HalfLength * side, f.Y * config.Pitch.HalfWidth * side);
                    p.Velocity = FixedVector2.Zero;
                    p.Facing = new FixedVector2(side, Fixed.Zero);
                    p.Action = PlayerAction.None;
                    p.ActionStartTick = MatchState.Never;
                    p.RecoveryEndTick = MatchState.Never;
                    p.PickupLockUntilTick = MatchState.Never;
                    p.QueuedKick = InputButtons.None;
                    p.GkAlertTick = MatchState.Never;
                    p.GuardUntilTick = MatchState.Never;
                }
            }

            state.Specials = SpecialsState.None; // أي ضوء أو ضربة قاتلة تنتهي مع البداية الجديدة

            // لاعب الوسط للفريق اللي يبدأ يوقف ورا الكرة في نص الملعب
            int taker = MatchState.PlayerIndex(config, kickoffTeam, 1);
            Fixed takerSide = Fixed.FromInt(PitchRules.AttackSign(state, kickoffTeam));
            state.Players[taker].Position = new FixedVector2(-takerSide * config.Ball.CarryOffset, Fixed.Zero);

            for (int c = 0; c < state.ControlledPlayer.Length; c++)
                state.ControlledPlayer[c] = MatchState.PlayerIndex(config, MatchState.ControllerTeam(config, c), 1);

            state.Ball = new BallState { CarrierIndex = taker, CarrierSinceTick = state.Tick, IntendedReceiver = BallState.NoCarrier, LastKicker = BallState.NoCarrier };
            BallPhysicsSystem.FollowCarrier(state, config);
            SetPhase(state, MatchPhase.Kickoff);
        }

        /// <summary>مدة الفترة الحالية بالخطوات.</summary>
        public static int PeriodLengthTicks(MatchState state, MatchConfig config) =>
            config.TicksFor(state.Period < 2 ? config.Rules.HalfDuration : config.Rules.ExtraPeriodDuration);

        private static void AdvanceClock(MatchState state, MatchConfig config)
        {
            state.PeriodClockTicks++;
            if (state.PeriodClockTicks < PeriodLengthTicks(state, config)) return;

            // نهاية الفترة
            bool tied = state.Score[0] == state.Score[1];
            if (state.Period >= 1 && !tied)
            {
                SetPhase(state, MatchPhase.FullTime);
                return;
            }
            state.Period++;
            state.PeriodClockTicks = 0;
            // البدايات بالتناوب: الفترة الزوجية يبدأها الفريق 0، والفردية الفريق 1
            ResetForKickoff(state, config, state.Period % config.Teams.TeamCount);
        }

        private static void AutoKickoffPass(MatchState state, MatchConfig config)
        {
            int taker = state.Ball.CarrierIndex;
            if (state.Players[taker].Action != PlayerAction.None) return; // يجهز تمريرة بنفسه
            int mate = MatchState.PlayerIndex(config, state.Players[taker].Team, 2);
            KickSystem.ForceGroundPass(state, config, taker, mate);
        }

        private static void SetPhase(MatchState state, MatchPhase phase)
        {
            state.Phase = phase;
            state.PhaseStartTick = state.Tick;
        }
    }
}
