using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// الاحتكاك (GDD §5) والمثلث:
    ///   المراوغة تغلب الزحلقة · الحماية تغلب الضربة · الضربة تغلب المراوغة · الزحلقة تغلب الحماية.
    ///
    /// الأزرار:            مع الكرة            بدون كرة
    ///   تسديد (X/□)      (تسديدة: KickSystem)  ضربة جسدية
    ///   مراوغة (B/○)     قفزة                  زحلقة سرقة
    ///   حماية (Y/△)      لفّة                  تفادي
    ///
    /// العد: إطار الضغطة = 1. تجهيز ← فعّال ← رجوع. الضربة تصيب مرة وحدة (أول إطار فعّال فيه هدف).
    /// الضربة اللي تصيب تطيّح الهدف دائماً، وتطيّر الكرة منه لو معه (D-028: بدون حظ).
    /// </summary>
    public static class ContactSystem
    {
        public static void Step(MatchState state, MatchConfig config, in FrameInput input)
        {
            bool live = PitchRules.IsLive(state);
            for (int i = 0; i < state.Players.Length; i++)
            {
                ref PlayerState p = ref state.Players[i];
                if (p.Action == PlayerAction.None)
                {
                    if (live) TryStart(state, config, i);
                    continue;
                }
                if (!IsContactAction(p.Action)) continue;
                Advance(state, config, i);
            }
        }

        public static bool IsContactAction(PlayerAction a) =>
            a == PlayerAction.Hit || a == PlayerAction.Slide || a == PlayerAction.Deke ||
            a == PlayerAction.Protect || a == PlayerAction.Dodge || a == PlayerAction.KnockedDown;

        /// <summary>
        /// هل الفعل يتحكم في سرعة اللاعب بنفسه؟ القفزة واللفّة تكمل بزخمها، والزحلقة تندفع.
        /// PlayerMovementSystem ما يلمس سرعتهم.
        /// </summary>
        public static bool KeepsMomentum(MatchState state, MatchConfig config, int i)
        {
            var p = state.Players[i];
            if (p.Action == PlayerAction.Deke || p.Action == PlayerAction.Protect) return true;
            if (p.Action == PlayerAction.GkDive)
                return state.Tick - p.ActionStartTick < config.TicksFor(config.Goalkeeper.DiveTime);
            if (p.Action != PlayerAction.Slide) return false;
            int frame = state.Tick - p.ActionStartTick + 1;
            var c = config.Contact;
            int s = config.TicksFor(c.SlideStartup);
            return frame > s && frame <= s + config.TicksFor(c.SlideActive) && !p.ActionResolved;
        }

        private static void TryStart(MatchState state, MatchConfig config, int i)
        {
            int c = PitchRules.ControllerOf(state, i);
            if (c < 0 || KillerKickSystem.IsReceiver(state, i)) return;
            bool carrying = state.Ball.CarrierIndex == i;
            if (carrying)
            {
                if (state.Players[i].IsGoalkeeper) return; // الحارس الماسك يمرر أو يشتت بس (D-046)
                // التسديد مع الكرة لـKickSystem؛ هنا القفزة واللفّة بس
                if (Begin(state, config, i, c, InputButtons.Deke, PlayerAction.Deke)) return;
                Begin(state, config, i, c, InputButtons.Protect, PlayerAction.Protect);
                return;
            }
            if (Begin(state, config, i, c, InputButtons.Shoot, PlayerAction.Hit)) return;
            if (Begin(state, config, i, c, InputButtons.Deke, PlayerAction.Slide)) return;
            Begin(state, config, i, c, InputButtons.Protect, PlayerAction.Dodge);
        }

        private static bool Begin(MatchState state, MatchConfig config, int i, int c, InputButtons button, PlayerAction action)
        {
            if (!InputTrackingSystem.HasBufferedPress(state, config, c, button)) return false;
            ref PlayerState p = ref state.Players[i];
            p.Action = action;
            p.ActionStartTick = state.PressTick[MatchState.ButtonSlot(c, InputTrackingSystem.IndexOf(button))];
            p.ActionResolved = false;
            p.ActionRecoveryOverride = MatchState.Never;
            InputTrackingSystem.ConsumePress(state, c, button);
            if (action == PlayerAction.Slide) p.Velocity = FixedVector2.Zero; // يجهز من الوقوف
            Advance(state, config, i);
            return true;
        }

        private static void Advance(MatchState state, MatchConfig config, int i)
        {
            ref PlayerState p = ref state.Players[i];
            var c = config.Contact;
            int frame = state.Tick - p.ActionStartTick + 1;

            if (p.Action == PlayerAction.KnockedDown)
            {
                if (frame > config.TicksFor(c.KnockdownTime))
                {
                    End(ref p);
                    p.GuardUntilTick = state.Tick + config.TicksFor(c.GetUpGuardTime);
                }
                return;
            }

            Timing(config, p.Action, out int startup, out int active, out int recovery);
            if (p.ActionRecoveryOverride != MatchState.Never) recovery = p.ActionRecoveryOverride;
            bool isActive = frame > startup && frame <= startup + active;

            if (isActive && !p.ActionResolved)
            {
                if (p.Action == PlayerAction.Hit) ResolveHit(state, config, i);
                else if (p.Action == PlayerAction.Slide) ResolveSlide(state, config, i, frame - startup);
            }

            // الزحلقة أو الضربة اللي خلصت فعّالها بدون ما تصيب = رجوع طويل (عقاب)
            if (frame == startup + active && !p.ActionResolved)
            {
                if (p.Action == PlayerAction.Slide)
                {
                    p.ActionResolved = true;
                    p.ActionRecoveryOverride = config.TicksFor(c.SlideMissRecovery);
                }
                else if (p.Action == PlayerAction.Hit)
                {
                    p.ActionResolved = true;
                    p.ActionRecoveryOverride = config.TicksFor(c.HitWhiffRecovery);
                }
            }

            if (frame > startup + active + recovery) End(ref p);
        }

        private static void End(ref PlayerState p)
        {
            p.Action = PlayerAction.None;
            p.ActionResolved = false;
            p.ActionRecoveryOverride = MatchState.Never;
        }

        /// <summary>أرقام التوقيت لكل فعل احتكاك، بالخطوات.</summary>
        public static void Timing(MatchConfig config, PlayerAction action, out int startup, out int active, out int recovery)
        {
            var c = config.Contact;
            switch (action)
            {
                case PlayerAction.Hit: startup = config.TicksFor(c.HitStartup); active = config.TicksFor(c.HitActive); recovery = config.TicksFor(c.HitRecovery); return;
                case PlayerAction.Slide: startup = config.TicksFor(c.SlideStartup); active = config.TicksFor(c.SlideActive); recovery = config.TicksFor(c.SlideHitRecovery); return;
                case PlayerAction.Deke: startup = config.TicksFor(c.DekeStartup); active = config.TicksFor(c.DekeActive); recovery = config.TicksFor(c.DekeRecovery); return;
                case PlayerAction.Protect: startup = config.TicksFor(c.ProtectStartup); active = config.TicksFor(c.ProtectActive); recovery = config.TicksFor(c.ProtectRecovery); return;
                case PlayerAction.Dodge: startup = config.TicksFor(c.DodgeStartup); active = config.TicksFor(c.DodgeActive); recovery = config.TicksFor(c.DodgeRecovery); return;
                default: startup = active = recovery = 0; return;
            }
        }

        /// <summary>اللاعب في الإطارات الفعالة لهذا الفعل بالذات؟</summary>
        public static bool IsActiveFrame(MatchState state, MatchConfig config, int i, PlayerAction action)
        {
            var p = state.Players[i];
            if (p.Action != action) return false;
            Timing(config, action, out int s, out int a, out _);
            int frame = state.Tick - p.ActionStartTick + 1;
            return frame > s && frame <= s + a;
        }

        private static void ResolveHit(MatchState state, MatchConfig config, int i)
        {
            var c = config.Contact;
            var hitter = state.Players[i];
            Fixed cosCone = FixedMath.Cos(FixedMath.DegreesToRadians(c.HitConeHalfAngleDegrees));
            Fixed rangeSq = c.HitRange * c.HitRange;
            int target = -1;
            Fixed bestSq = Fixed.Zero;
            for (int j = 0; j < state.Players.Length; j++)
            {
                var t = state.Players[j];
                if (t.Team == hitter.Team || t.Action == PlayerAction.KnockedDown || state.Tick < t.GuardUntilTick) continue;
                FixedVector2 delta = t.Position - hitter.Position;
                Fixed d = delta.SqrMagnitude;
                if (d > rangeSq) continue;
                if (d > Fixed.Zero && FixedVector2.Dot(delta.Normalized, hitter.Facing) < cosCone) continue;
                if (target < 0 || d < bestSq) { target = j; bestSq = d; }
            }
            if (target < 0) return; // ما فيه أحد بعد: الإطار الفعّال الجاي يحاول

            ref PlayerState h = ref state.Players[i];
            h.ActionResolved = true;

            int targetTeam = state.Players[target].Team;
            // الحماية (مع الكرة) والتفادي (بدونها) بتوقيت: الضربة تنصد والضارب يتعاقب برجوع أطول
            if (IsActiveFrame(state, config, target, PlayerAction.Protect) || IsActiveFrame(state, config, target, PlayerAction.Dodge))
            {
                Timing(config, PlayerAction.Hit, out _, out _, out int rec);
                h.ActionRecoveryOverride = rec + config.TicksFor(c.DodgedHitExtraRecovery);
                ScoringSystem.Award(state, config, targetTeam, ScoreKind.Block);
                return;
            }
            // المقوّى ما يطيح (GDD §6)
            if (state.Players[target].Powered) return;
            // الحارس الماسك الكرة محمي أول ثواني (GDD §2)، بعدها ينضرب عادي (يمنع إضاعة الوقت)
            if (state.Players[target].IsGoalkeeper && state.Ball.CarrierIndex == target
                && state.Tick - state.Ball.CarrierSinceTick < config.TicksFor(config.Goalkeeper.HoldProtection)) return;

            KnockDown(state, config, target, hitter.Facing);
            ScoringSystem.Award(state, config, hitter.Team, ScoreKind.Knockdown);
            HitStopSystem.Start(state, config, c.HitStopOnHit);
        }

        public static void KnockDown(MatchState state, MatchConfig config, int target, FixedVector2 direction)
        {
            ref PlayerState t = ref state.Players[target];
            t.Action = PlayerAction.KnockedDown;
            t.ActionStartTick = state.Tick;
            t.ActionResolved = false;
            t.ActionRecoveryOverride = MatchState.Never;
            t.QueuedKick = InputButtons.None;
            t.Velocity = direction * (config.Contact.BallPopSpeed / 2);

            if (state.Ball.CarrierIndex != target) return;
            ref BallState ball = ref state.Ball;
            ball.CarrierIndex = BallState.NoCarrier;
            ball.IntendedReceiver = BallState.NoCarrier;
            ball.Velocity = direction * config.Contact.BallPopSpeed;
            ball.VerticalVelocity = config.Contact.BallPopLift;
        }

        /// <summary>زحلقة: يندفع للأمام خلال الفعّال، ويسرق الكرة لو لمسها مع خصم ما يقفز.</summary>
        private static void ResolveSlide(MatchState state, MatchConfig config, int i, int activeFrame)
        {
            var c = config.Contact;
            ref PlayerState s = ref state.Players[i];
            Fixed slideSpeed = c.SlideDistance / c.SlideActive;
            s.Velocity = s.Facing * slideSpeed;

            int carrier = state.Ball.CarrierIndex;
            if (carrier < 0 || state.Players[carrier].Team == s.Team) return;
            Fixed reachSq = c.SlideContactRadius * c.SlideContactRadius;
            if ((state.Ball.Position - s.Position).SqrMagnitude > reachSq &&
                (state.Players[carrier].Position - s.Position).SqrMagnitude > reachSq) return;

            // المراوغة (القفزة) تغلب الزحلقة: تعدي من فوقها (مرة وحدة لكل زحلقة)
            if (IsActiveFrame(state, config, carrier, PlayerAction.Deke))
            {
                if (!s.ActionResolved)
                {
                    s.ActionResolved = true;
                    s.ActionRecoveryOverride = config.TicksFor(c.SlideMissRecovery);
                    ScoringSystem.Award(state, config, state.Players[carrier].Team, ScoreKind.Deke);
                }
                return;
            }

            // سرقة: الكرة للمتزحلق، والزحلقة تنتهي برجوع قصير
            ScoringSystem.BreakCombo(state, state.Players[carrier].Team);
            ScoringSystem.Award(state, config, s.Team, ScoreKind.Steal);
            state.Ball.CarrierIndex = i;
            state.Ball.CarrierSinceTick = state.Tick;
            state.Ball.LastKicker = BallState.NoCarrier;
            state.Ball.LastKickKind = BallState.KickNone;
            state.Ball.SpecialShot = BallState.SpecialNone;
            state.Ball.IntendedReceiver = BallState.NoCarrier;
            ref PlayerState victim = ref state.Players[carrier];
            if (KickSystem.IsKickWindup(victim.Action)) victim.Action = PlayerAction.None;
            s.ActionResolved = true;
            s.Velocity = FixedVector2.Zero;
            Timing(config, PlayerAction.Slide, out int startup, out int active, out _);
            // نخلّص الفعّال الحين: الرجوع القصير يبدأ من الإطار الجاي
            s.ActionStartTick = state.Tick - (startup + active) + 1;
            s.ActionRecoveryOverride = config.TicksFor(c.SlideHitRecovery);
            for (int ctl = 0; ctl < state.ControlledPlayer.Length; ctl++)
                if (MatchState.ControllerTeam(config, ctl) == s.Team) { state.ControlledPlayer[ctl] = i; break; }
            BallPhysicsSystem.FollowCarrier(state, config);
            HitStopSystem.Start(state, config, c.HitStopOnSteal);
        }
    }
}
