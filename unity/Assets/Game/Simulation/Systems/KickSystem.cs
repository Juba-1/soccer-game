using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// التمرير والتسديد للاعب الماسك الكرة (GDD §5).
    ///
    /// العد: الضغطة نفسها = إطار 1. الكرة تطلع في الإطار (التجهيز + 1)، وبعده إطارات الرجوع.
    /// - تمرير: إفلات قبل نهاية تجهيز العالية = أرضية (تطلع بعد 5 إطارات على الأقل)،
    ///   مسك لين نهاية تجهيز العالية = تمريرة عالية.
    /// - تسديد: إفلات خلال تجهيز العادية = تسديدة عادية. مسك أطول = شحن يزيد السرعة لين الامتلاء.
    ///   إفلات خلال النافذة المثالية بعد الامتلاء = بونص. مسك بعدها = تنطلق تلقائياً بدون بونص.
    /// </summary>
    public static class KickSystem
    {
        public static void Step(MatchState state, MatchConfig config, in FrameInput input)
        {
            if (state.Phase != MatchPhase.Playing && state.Phase != MatchPhase.Kickoff) return;
            for (int i = 0; i < state.Players.Length; i++)
            {
                ref PlayerState p = ref state.Players[i];
                int c = PitchRules.ControllerOf(state, i);
                PlayerInput pin = c >= 0 ? input[c] : PlayerInput.Neutral;
                switch (p.Action)
                {
                    case PlayerAction.None:
                        TryStart(state, config, i, c, pin);
                        break;
                    case PlayerAction.PassWindup:
                    case PlayerAction.ShotWindup:
                    case PlayerAction.SpotlightWindup:
                        // لو الكرة راحت منه وهو يجهز (خطف لاحقاً)، الفعل ينلغي
                        if (state.Ball.CarrierIndex != i) { p.Action = PlayerAction.None; break; }
                        Advance(state, config, i, c, pin);
                        break;
                    case PlayerAction.Recovery:
                        if (state.Tick > p.RecoveryEndTick) p.Action = PlayerAction.None;
                        break;
                }
            }
        }

        /// <summary>اللاعب يجهز ركلة (تمريرة، تسديدة، تسديدة ضوء).</summary>
        public static bool IsKickWindup(PlayerAction a) =>
            a == PlayerAction.PassWindup || a == PlayerAction.ShotWindup || a == PlayerAction.SpotlightWindup;

        private static void TryStart(MatchState state, MatchConfig config, int i, int c, PlayerInput pin)
        {
            if (state.Ball.CarrierIndex != i || c < 0) return;

            // لمسة أولى محجوزة: تبدأ أول ما يستلم (الإطار 1 = خطوة الاستلام)
            if (state.Players[i].QueuedKick != InputButtons.None && state.Phase == MatchPhase.Playing)
            {
                ref PlayerState q = ref state.Players[i];
                q.Action = q.QueuedKick == InputButtons.Shoot ? PlayerAction.ShotWindup : PlayerAction.PassWindup;
                q.ActionStartTick = state.Tick;
                q.QueuedKick = InputButtons.None;
                Advance(state, config, i, c, pin);
                return;
            }

            // في البداية من الوسط مسموح التمرير بس
            if (state.Phase == MatchPhase.Kickoff)
            {
                Begin(state, config, i, c, pin, InputButtons.Pass, PlayerAction.PassWindup);
                return;
            }
            // داخل ضوء فريقك: ضغطة التسديد = تسديدة الضوء
            if (SpotlightSystem.IsInside(state, config, i) && Begin(state, config, i, c, pin, InputButtons.Shoot, PlayerAction.SpotlightWindup))
            {
                SpotlightSystem.Consume(state);
                return;
            }
            // التسديد أولاً لو انضغط الاثنين مع بعض (ترتيب ثابت)
            if (Begin(state, config, i, c, pin, InputButtons.Shoot, PlayerAction.ShotWindup)) return;
            Begin(state, config, i, c, pin, InputButtons.Pass, PlayerAction.PassWindup);
        }

        private static bool Begin(MatchState state, MatchConfig config, int i, int c, PlayerInput pin, InputButtons button, PlayerAction action)
        {
            if (!InputTrackingSystem.HasBufferedPress(state, config, c, button)) return false;
            ref PlayerState p = ref state.Players[i];
            p.Action = action;
            p.ActionStartTick = state.PressTick[MatchState.ButtonSlot(c, InputTrackingSystem.IndexOf(button))];
            InputTrackingSystem.ConsumePress(state, c, button);
            Advance(state, config, i, c, pin); // يمكن تطلع في نفس الخطوة لو الضغطة محفوظة من قبل
            return true;
        }

        private static void Advance(MatchState state, MatchConfig config, int i, int c, PlayerInput pin)
        {
            ref PlayerState p = ref state.Players[i];
            var k = config.Kick;
            int frame = state.Tick - p.ActionStartTick + 1;

            if (p.Action == PlayerAction.SpotlightWindup)
            {
                // قفزة وضربة بطيئة: ما تنشحن، تطلع بعد التجهيز بقوتها الخاصة
                if (frame > config.TicksFor(config.Specials.SpotlightShotWindup)) FireSpotlightShot(state, config, i, pin);
                return;
            }

            if (p.Action == PlayerAction.PassWindup)
            {
                bool held = c >= 0 && InputTrackingSystem.IsHeld(state, c, InputButtons.Pass);
                int lobStartup = config.TicksFor(k.LobPassStartup);
                if (held && frame > lobStartup) FireLob(state, config, i, pin);
                else if (!held && frame > config.TicksFor(k.GroundPassStartup)) FireGroundPass(state, config, i, pin);
                return;
            }

            // تسديد
            bool shootHeld = c >= 0 && InputTrackingSystem.IsHeld(state, c, InputButtons.Shoot);
            int startup = config.TicksFor(k.ShotStartup);
            int full = config.TicksFor(k.FullChargeTime);
            int perfect = config.TicksFor(k.PerfectReleaseWindow);
            int heldFrames = shootHeld ? frame : ReleasedHeldFrames(state, c, p.ActionStartTick, frame);

            if (shootHeld && frame >= full + perfect)
            {
                FireShot(state, config, i, c, pin, k.MaxChargedShotSpeed, config.TicksFor(k.ChargedShotRecovery));
                HitStopSystem.Start(state, config, config.Contact.HitStopOnChargedShot);
                return;
            }
            if (shootHeld || frame <= startup) return;

            if (heldFrames <= startup)
            {
                FireShot(state, config, i, c, pin, k.ShotSpeed, config.TicksFor(k.ShotRecovery));
                return;
            }
            int charged = heldFrames < full ? heldFrames : full;
            Fixed t = Fixed.FromRatio(charged - startup, full - startup);
            Fixed speed = k.ShotSpeed + (k.MaxChargedShotSpeed - k.ShotSpeed) * t;
            if (heldFrames >= full) speed = speed * k.PerfectReleaseBonus;
            FireShot(state, config, i, c, pin, speed, config.TicksFor(k.ChargedShotRecovery));
            HitStopSystem.Start(state, config, config.Contact.HitStopOnChargedShot);
        }

        /// <summary>كم إطار انمسك الزر قبل ما ينفلت (للفعل اللي بدأ في startTick).</summary>
        private static int ReleasedHeldFrames(MatchState state, int c, int startTick, int frameNow)
        {
            if (c < 0) return frameNow;
            int release = state.ReleaseTick[MatchState.ButtonSlot(c, InputTrackingSystem.IndexOf(InputButtons.Shoot))];
            return release == MatchState.Never || release < startTick ? 1 : release - startTick;
        }

        private static void FireGroundPass(MatchState state, MatchConfig config, int i, PlayerInput pin)
        {
            var k = config.Kick;
            FixedVector2 from = state.Ball.Position;
            FixedVector2 aim = AimDirection(state, i, pin);
            int mate = FindPassTarget(state, config, i, aim, ConeFor(config, pin));
            if (mate < 0 && state.Phase == MatchPhase.Kickoff) mate = NearestTeammate(state, i);
            FixedVector2 velocity = aim * k.GroundPassSpeed;
            if (mate >= 0) velocity = WeightedPass(state, config, from, mate, aim);
            Release(state, config, i, velocity, Fixed.Zero, config.TicksFor(k.GroundPassRecovery));
            GiveControlToReceiver(state, config, i, mate);
        }

        /// <summary>تمريرة أرضية فورية لزميل محدد (البداية التلقائية من الوسط، وتوزيع الحارس).</summary>
        public static void ForceGroundPass(MatchState state, MatchConfig config, int passer, int mate)
        {
            FixedVector2 fallback = state.Players[passer].Facing;
            Release(state, config, passer, WeightedPass(state, config, state.Ball.Position, mate, fallback), Fixed.Zero, config.TicksFor(config.Kick.GroundPassRecovery));
            GiveControlToReceiver(state, config, passer, mate);
        }

        /// <summary>
        /// سرعة واتجاه التمريرة الأرضية لزميل (D-073): تنطلق بسرعة توصله بـGroundPassArriveSpeed
        /// (الاحتكاك النسبي ينقص السرعة بقدر ثابت لكل متر: v = v0 - احتكاك × مسافة)، وتصوب على مكانه
        /// لما توصله الكرة، محسوب بنفس خطوات فيزياء الكرة (مع الاحتكاك)، مرتين عشان المكان والزمن يتفقون.
        /// </summary>
        public static FixedVector2 WeightedPass(MatchState state, MatchConfig config, FixedVector2 from, int mate, FixedVector2 fallback)
        {
            var k = config.Kick;
            var m = state.Players[mate];
            FixedVector2 target = m.Position;
            Fixed speed = k.GroundPassSpeed;
            for (int pass = 0; pass < 2; pass++)
            {
                Fixed distance = (target - from).Magnitude;
                speed = Fixed.Clamp(k.GroundPassArriveSpeed + config.Ball.GroundFriction * distance, k.GroundPassMinSpeed, k.GroundPassMaxSpeed);
                int ticks = BallTravelTicks(config, speed, distance);
                target = m.Position + m.Velocity * (config.DeltaTime * ticks);
            }
            FixedVector2 dir = (target - from).Normalized;
            if (dir == FixedVector2.Zero) dir = fallback;
            return dir * speed;
        }

        /// <summary>كم خطوة تحتاج كرة أرضية بسرعة speed عشان تقطع distance (نفس ترتيب BallPhysicsSystem: احتكاك ثم حركة).</summary>
        public static int BallTravelTicks(MatchConfig config, Fixed speed, Fixed distance)
        {
            Fixed dt = config.DeltaTime;
            Fixed v = speed, covered = Fixed.Zero;
            int maxTicks = config.TicksPerSecond * 3;
            for (int t = 1; t <= maxTicks; t++)
            {
                v = v - v * (config.Ball.GroundFriction * dt);
                covered = covered + v * dt;
                if (covered >= distance) return t;
            }
            return maxTicks;
        }

        private static void FireLob(MatchState state, MatchConfig config, int i, PlayerInput pin)
        {
            var k = config.Kick;
            FixedVector2 from = state.Ball.Position;
            FixedVector2 aim = AimDirection(state, i, pin);
            int mate = FindPassTarget(state, config, i, aim, ConeFor(config, pin));
            if (mate < 0 && state.Phase == MatchPhase.Kickoff) mate = NearestTeammate(state, i);
            FixedVector2 target = from + aim * k.LobDefaultDistance;
            if (mate >= 0)
            {
                var m = state.Players[mate];
                target = m.Position + m.Velocity * k.LobFlightTime;
            }
            // تطير LobFlightTime بالضبط وتنزل على الهدف (ما فيه احتكاك في الهوا)
            FixedVector2 horizontal = (target - from) / k.LobFlightTime;
            Fixed up = config.Ball.Gravity * k.LobFlightTime / 2;
            Release(state, config, i, horizontal, up, config.TicksFor(k.LobPassRecovery));
            GiveControlToReceiver(state, config, i, mate);
        }

        private static void FireShot(MatchState state, MatchConfig config, int i, int c, PlayerInput pin, Fixed speed, int recovery)
        {
            var k = config.Kick;
            var p = state.Players[i];
            if (p.IsGoalkeeper)
            {
                FireClearance(state, config, i, pin, speed, recovery);
                return;
            }
            FixedVector2 goal = PitchRules.OpponentGoalCenter(state, config, p.Team);
            // العصا الجانبية (على عرض الملعب) تختار نقطة على خط المرمى
            Fixed aimY = Fixed.Zero;
            if (c >= 0)
            {
                Fixed side = Fixed.FromRatio(pin.MoveY, PlayerInput.AxisMax);
                aimY = side * config.Pitch.GoalHalfWidth * k.ShotAimSpread;
            }
            FixedVector2 target = new FixedVector2(goal.X, aimY);
            FixedVector2 dir = (target - state.Ball.Position).Normalized;
            if (dir == FixedVector2.Zero) dir = p.Facing;
            if (p.Powered) speed = speed * config.Scoring.PowerShotFactor;
            Release(state, config, i, dir * speed, k.ShotLift, recovery);
            state.Ball.LastKickKind = BallState.KickShot;
        }

        private static void FireSpotlightShot(MatchState state, MatchConfig config, int i, PlayerInput pin)
        {
            var sp = config.Specials;
            FireSpecialShot(state, config, i, pin, sp.SpotlightShotSpeed, sp.SpotlightShotLift, BallState.SpecialSpotlight);
        }

        /// <summary>
        /// تسديدة خاصة (الضوء أو الضربة القاتلة) لمرمى الخصم، والعصا الجانبية تختار الزاوية مثل التسديدة العادية.
        /// الكرة تطلع من مكانها الحالي (حتى لو في الهوا، مثل لمسة الضربة القاتلة).
        /// </summary>
        public static void FireSpecialShot(MatchState state, MatchConfig config, int i, PlayerInput pin, Fixed speed, Fixed lift, int special)
        {
            var p = state.Players[i];
            FixedVector2 goal = PitchRules.OpponentGoalCenter(state, config, p.Team);
            Fixed side = Fixed.FromRatio(pin.MoveY, PlayerInput.AxisMax);
            FixedVector2 target = new FixedVector2(goal.X, side * config.Pitch.GoalHalfWidth * config.Kick.ShotAimSpread);
            FixedVector2 dir = (target - state.Ball.Position).Normalized;
            if (dir == FixedVector2.Zero) dir = p.Facing;
            if (p.Powered) speed = speed * config.Scoring.PowerShotFactor;
            state.Ball.CarrierIndex = i; // Release يفترض إن الكرة عنده (اللمسة في الهوا تاخذها لحظة الضربة)
            Release(state, config, i, dir * speed, lift, config.TicksFor(config.Kick.ChargedShotRecovery));
            state.Ball.LastKickKind = BallState.KickShot;
            state.Ball.SpecialShot = special;
            HitStopSystem.Start(state, config, config.Specials.SpecialHitStop);
        }

        /// <summary>
        /// تشتيت الحارس (زر التسديد وهو ماسك): كرة عالية طويلة باتجاه العصا، أو لنص ملعب الخصم لو العصا في النص.
        /// تنحسب تمريرة مو تسديدة (ما تعطي نقاط تسديدة على المرمى).
        /// </summary>
        private static void FireClearance(MatchState state, MatchConfig config, int i, PlayerInput pin, Fixed speed, int recovery)
        {
            var p = state.Players[i];
            FixedVector2 dir = pin.HasMove
                ? pin.MoveVector.Normalized
                : new FixedVector2(Fixed.FromInt(PitchRules.AttackSign(state, p.Team)), Fixed.Zero);
            Release(state, config, i, dir * speed, config.Goalkeeper.ClearanceLift, recovery);
            GiveControlToReceiver(state, config, i, BallState.NoCarrier);
        }

        /// <summary>الكرة تطلع من اللاعب i بسرعة معينة، واللاعب يدخل الرجوع. كل ركلة تمر من هنا.</summary>
        public static void Release(MatchState state, MatchConfig config, int i, FixedVector2 velocity, Fixed up, int recovery)
        {
            ref PlayerState p = ref state.Players[i];
            ref BallState ball = ref state.Ball;
            ball.CarrierIndex = BallState.NoCarrier;
            ball.IntendedReceiver = BallState.NoCarrier;
            ball.LastKicker = i;
            ball.LastKickKind = BallState.KickPass; // التسديدة تغيره بعد الإطلاق
            ball.SpecialShot = BallState.SpecialNone;
            ball.Velocity = velocity;
            ball.VerticalVelocity = up;
            FixedVector2 dir = velocity.Normalized;
            if (dir != FixedVector2.Zero) p.Facing = dir;
            p.Action = PlayerAction.Recovery;
            p.RecoveryEndTick = state.Tick + recovery;
            p.PickupLockUntilTick = state.Tick + config.TicksFor(config.Kick.KickerPickupLock);
        }

        /// <summary>
        /// التحكم ينتقل للمستلم لحظة التمريرة (مو لما يلتقطها)، عشان تقدر تحركه
        /// وتحجز له لمسة أولى والكرة في الطريق.
        /// </summary>
        private static void GiveControlToReceiver(MatchState state, MatchConfig config, int passer, int receiver)
        {
            state.Ball.IntendedReceiver = receiver >= 0 ? receiver : BallState.NoCarrier;
            int c = PitchRules.ControllerOf(state, passer);
            if (c < 0) return;
            if (receiver >= 0) state.ControlledPlayer[c] = receiver;
            // الحارس ما يبقى تحت اليد بعد ما تطلع الكرة منه: ترجع اليد لأهم لاعب ميدان
            else if (state.Players[passer].IsGoalkeeper)
            {
                int target = SwitchSystem.SmartTarget(state, config, passer);
                if (target >= 0) state.ControlledPlayer[c] = target;
            }
        }

        /// <summary>اتجاه العصا لو فيه، وإلا اتجاه الوجه.</summary>
        private static FixedVector2 AimDirection(MatchState state, int i, PlayerInput pin) =>
            pin.HasMove ? pin.MoveVector.Normalized : state.Players[i].Facing;

        /// <summary>العصا موجهة = المخروط الضيق؛ العصا في النص = المخروط الواسع حول الوجه.</summary>
        private static Fixed ConeFor(MatchConfig config, PlayerInput pin) =>
            pin.HasMove ? config.Kick.PassConeHalfAngleDegrees : config.Kick.NeutralPassConeHalfAngleDegrees;

        /// <summary>
        /// أقرب زميل ميدان (غير الحارس) بأي اتجاه. للبداية من الوسط: GDD §2 تقول "تمريرة لزميل"،
        /// فلو العصا مو باتجاه أحد، ما تروح الكرة للخصم.
        /// </summary>
        public static int NearestTeammate(MatchState state, int passer)
        {
            var from = state.Players[passer];
            int best = -1;
            Fixed bestSq = Fixed.Zero;
            for (int j = 0; j < state.Players.Length; j++)
            {
                var p = state.Players[j];
                if (j == passer || p.Team != from.Team || p.IsGoalkeeper) continue;
                Fixed d = (p.Position - from.Position).SqrMagnitude;
                if (best < 0 || d < bestSq) { best = j; bestSq = d; }
            }
            return best;
        }

        /// <summary>
        /// أفضل زميل داخل مخروط التوجيه: الأقرب للاتجاه، ثم الأقرب مسافة، ثم الرقم الأصغر.
        /// يرجع -1 لو ما فيه أحد (التمريرة تروح باتجاه العصا).
        /// </summary>
        public static int FindPassTarget(MatchState state, MatchConfig config, int passer, FixedVector2 aim, Fixed coneHalfAngleDegrees)
        {
            var k = config.Kick;
            Fixed cosCone = FixedMath.Cos(FixedMath.DegreesToRadians(coneHalfAngleDegrees));
            Fixed maxRangeSq = k.PassMaxRange * k.PassMaxRange;
            var from = state.Players[passer];
            int best = -1;
            Fixed bestCos = Fixed.Zero, bestDistSq = Fixed.Zero;

            for (int j = 0; j < state.Players.Length; j++)
            {
                if (j == passer || state.Players[j].Team != from.Team) continue;
                FixedVector2 delta = state.Players[j].Position - from.Position;
                Fixed distSq = delta.SqrMagnitude;
                if (distSq == Fixed.Zero || distSq > maxRangeSq) continue;
                Fixed cos = FixedVector2.Dot(delta.Normalized, aim);
                if (cos < cosCone) continue;
                if (best < 0 || cos > bestCos || (cos == bestCos && distSq < bestDistSq))
                {
                    best = j;
                    bestCos = cos;
                    bestDistSq = distSq;
                }
            }
            return best;
        }
    }
}
