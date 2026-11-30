using Game.Simulation.AI;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// الحارس الآلي (GDD §8). كل شي حتمي ونفس القواعد للفريقين:
    /// 1. التمركز: يطلع مدخلات عصا (مثل أي لاعب) توديه للنقطة بين الكرة ومركز مرماه.
    /// 2. الإحساس: كرة حرة رايحة لمرماه بسرعة وبتوصل خلال مدة قصيرة = تسديدة. يبدأ يعد زمن رد الفعل.
    /// 3. الطيران: بعد رد الفعل، يطير جانبياً لمكان وصول الكرة على خط المرمى.
    /// 4. الصد: الكرة ضمن مداه وارتفاعه ← يمسكها لو سرعتها تنمسك، وإلا يصدها بعيد.
    /// 5. التمرير: بعد ما يمسك الكرة بفترة، يمررها لأفضل زميل.
    /// الدرع: كل صدة لتسديدة مشحونة تنقصه، وكل ما قل صار رد فعله أبطأ ومداه وإمساكه أقل. يرجع ببطء.
    /// الحارس الماسك الكرة عليه يد اللاعب (D-046): يوجه التمريرة أو يشتت، والنظام هنا يمرر بداله بس لو طوّل.
    /// </summary>
    public static class GoalkeeperSystem
    {
        public static void Step(MatchState state, MatchConfig config)
        {
            for (int k = 0; k < state.Players.Length; k++)
            {
                if (!state.Players[k].IsGoalkeeper) continue;
                if (PitchRules.ControllerOf(state, k) >= 0)
                {
                    // الحارس الماسك تحت يد اللاعب: لو طوّل، يمرر آلياً (D-046)
                    if (PitchRules.IsLive(state) && state.Ball.CarrierIndex == k &&
                        state.Tick - state.Ball.CarrierSinceTick >= config.TicksFor(config.Goalkeeper.ManualHoldLimit))
                        Distribute(state, config, k);
                    continue;
                }
                AdvanceDive(state, config, k);
                if (!PitchRules.IsLive(state)) continue;

                if (state.Ball.CarrierIndex == k) { Distribute(state, config, k); continue; }
                if (state.Ball.IsCarried) { Calm(state, config, k); continue; }

                if (TryPredictCrossing(state, config, k, out Fixed crossY))
                {
                    React(state, config, k, crossY);
                    StopDiveAtCrossing(state, config, k, crossY);
                }
                else Calm(state, config, k);
                TrySave(state, config, k);
            }
        }

        /// <summary>مدخلات عصا الحارس للتمركز (يستخدمها PlayerMovementSystem لما ما عليه يد).</summary>
        public static PlayerInput PositioningInput(MatchState state, MatchConfig config, int k)
        {
            var gk = config.Goalkeeper;
            var p = state.Players[k];
            int g = OwnGoalSign(state, p.Team);
            Fixed lineX = config.Pitch.HalfLength * g;
            FixedVector2 goalCenter = new FixedVector2(lineX, Fixed.Zero);

            // على الخط من مركز المرمى للكرة، بعمق ثابت قدام الخط
            FixedVector2 toBall = (state.Ball.Position - goalCenter).Normalized;
            if (toBall == FixedVector2.Zero) toBall = new FixedVector2(Fixed.FromInt(-g), Fixed.Zero);
            FixedVector2 target = goalCenter + toBall * gk.PositionDepth;

            // يبقى داخل منطقته: قدام الخط وما يبعد جانبياً
            Fixed minX = Fixed.Min(lineX, lineX - gk.BoxDepth * g);
            Fixed maxX = Fixed.Max(lineX, lineX - gk.BoxDepth * g);
            Fixed edge = config.Pitch.HalfLength - config.Movement.Radius;
            target = new FixedVector2(
                Fixed.Clamp(Fixed.Clamp(target.X, minX, maxX), -edge, edge),
                Fixed.Clamp(target.Y, -gk.MaxLateral, gk.MaxLateral));

            // العصا تخف لما يقرب، عشان يوقف في مكانه بدون ما يتعداه
            return Steering.Seek(p.Position, target, gk.ArriveStopRadius, gk.ArriveSlowRadius, InputButtons.None);
        }

        /// <summary>كم ينقص الدرع من صدة: الحركات الخاصة أكثر، والتسديدة المشحونة (أسرع من العادية) أقل، والعادية ولا شي.</summary>
        private static Fixed ArmorCost(MatchConfig config, BallState ball, Fixed speed)
        {
            if (ball.SpecialShot == BallState.SpecialKiller) return config.Specials.KillerArmorCost;
            if (ball.SpecialShot == BallState.SpecialSpotlight) return config.Specials.SpotlightArmorCost;
            return speed > config.Kick.ShotSpeed ? config.Goalkeeper.ArmorCostChargedShot : Fixed.Zero;
        }

        /// <summary>زمن رد الفعل حسب الدرع: كامل = أسرع، صفر = أبطأ.</summary>
        public static int ReactionTicks(MatchConfig config, Fixed armor)
        {
            var gk = config.Goalkeeper;
            Fixed missing = Fixed.One - Fixed.Clamp(armor / gk.ArmorMax, Fixed.Zero, Fixed.One);
            return config.TicksFor(gk.ReactionAtFullArmor + (gk.ReactionAtZeroArmor - gk.ReactionAtFullArmor) * missing);
        }

        /// <summary>
        /// الضربة الخاصة (ضربة بطيئة سينمائية) تربك قراءة الحارس: رد فعله يتأخر.
        /// هذا اللي يخليها أخطر من التسديدة المشحونة حتى لو سرعتها قريبة.
        /// </summary>
        private static int SpecialShotDelay(MatchConfig config, int special)
        {
            if (special == BallState.SpecialKiller) return config.TicksFor(config.Specials.KillerKeeperDelay);
            if (special == BallState.SpecialSpotlight) return config.TicksFor(config.Specials.SpotlightKeeperDelay);
            return 0;
        }

        /// <summary>نسبة المدى والإمساك حسب الدرع (من MinArmorFactor لين 1).</summary>
        public static Fixed ArmorFactor(MatchConfig config, Fixed armor)
        {
            var gk = config.Goalkeeper;
            Fixed ratio = Fixed.Clamp(armor / gk.ArmorMax, Fixed.Zero, Fixed.One);
            return gk.MinArmorFactor + (Fixed.One - gk.MinArmorFactor) * ratio;
        }

        private static int OwnGoalSign(MatchState state, int team) => -PitchRules.AttackSign(state, team);

        /// <summary>الكرة رايحة لمرماه بسرعة تسديدة، وبتوصل الخط داخل الفتحة خلال المدة؟ يرجع وين على عرض المرمى.</summary>
        private static bool TryPredictCrossing(MatchState state, MatchConfig config, int k, out Fixed crossY)
        {
            crossY = Fixed.Zero;
            var gk = config.Goalkeeper;
            var ball = state.Ball;
            int g = OwnGoalSign(state, state.Players[k].Team);
            Fixed towardGoal = ball.Velocity.X * g;
            if (towardGoal < gk.ShotDetectSpeed) return false;

            Fixed lineX = config.Pitch.HalfLength * g;
            Fixed time = (lineX - ball.Position.X) / ball.Velocity.X;
            if (time <= Fixed.Zero || time > gk.ShotDetectHorizon) return false;

            crossY = ball.Position.Y + ball.Velocity.Y * time;
            return Fixed.Abs(crossY) <= config.Pitch.GoalHalfWidth + config.Ball.Radius;
        }

        private static void React(MatchState state, MatchConfig config, int k, Fixed crossY)
        {
            ref PlayerState p = ref state.Players[k];
            if (p.GkAlertTick == MatchState.Never) p.GkAlertTick = state.Tick;
            if (p.Action != PlayerAction.None) return;
            if (state.Tick - p.GkAlertTick < ReactionTicks(config, p.Armor) + SpecialShotDelay(config, state.Ball.SpecialShot)) return;

            var gk = config.Goalkeeper;
            Fixed lateral = crossY - p.Position.Y;
            if (Fixed.Abs(lateral) <= gk.NoDiveDistance) return; // الكرة جاية عليه: يمسكها واقف

            p.Action = PlayerAction.GkDive;
            p.ActionStartTick = state.Tick;
            p.ActionResolved = false;
            p.Facing = new FixedVector2(Fixed.Zero, lateral > Fixed.Zero ? Fixed.One : -Fixed.One);
            p.Velocity = p.Facing * gk.DiveSpeed;
        }

        /// <summary>
        /// الطيران يوقف عند نقطة عبور الكرة، ما يتعداها: الحارس يطير للكرة مو لآخر مداه
        /// (لو تعداها، الكرة اللي جاية على النص تدخل وراه).
        /// </summary>
        private static void StopDiveAtCrossing(MatchState state, MatchConfig config, int k, Fixed crossY)
        {
            ref PlayerState p = ref state.Players[k];
            if (p.Action != PlayerAction.GkDive || p.Velocity.Y == Fixed.Zero) return;
            Fixed remaining = crossY - p.Position.Y;
            Fixed step = p.Velocity.Y * config.DeltaTime;
            bool passedOrArriving = remaining * p.Velocity.Y <= Fixed.Zero || Fixed.Abs(remaining) <= Fixed.Abs(step);
            if (!passedOrArriving) return;
            p.Position = new FixedVector2(p.Position.X, crossY);
            p.Velocity = FixedVector2.Zero;
        }

        private static void Calm(MatchState state, MatchConfig config, int k)
        {
            ref PlayerState p = ref state.Players[k];
            p.GkAlertTick = MatchState.Never;
            var gk = config.Goalkeeper;
            p.Armor = Fixed.Min(gk.ArmorMax, p.Armor + config.PerTickRate(gk.ArmorRegenPerSecond));
        }

        private static void AdvanceDive(MatchState state, MatchConfig config, int k)
        {
            ref PlayerState p = ref state.Players[k];
            if (p.Action != PlayerAction.GkDive) return;
            var gk = config.Goalkeeper;
            if (state.Tick - p.ActionStartTick >= config.TicksFor(gk.DiveTime) + config.TicksFor(gk.DiveRecovery))
                p.Action = PlayerAction.None;
        }

        /// <summary>الكرة الحرة ضمن مداه وارتفاعه، ورايحة لمرماه: يمسكها أو يصدها.</summary>
        private static void TrySave(MatchState state, MatchConfig config, int k)
        {
            var gk = config.Goalkeeper;
            ref PlayerState p = ref state.Players[k];
            if (p.Action != PlayerAction.None && p.Action != PlayerAction.GkDive) return;
            if (state.Tick < p.PickupLockUntilTick) return;

            ref BallState ball = ref state.Ball;
            int g = OwnGoalSign(state, p.Team);
            if (ball.Velocity.X * g <= Fixed.Zero || ball.Height > gk.ReachHeight) return;

            Fixed factor = ArmorFactor(config, p.Armor);
            bool diving = p.Action == PlayerAction.GkDive;
            Fixed reach = (gk.Reach + (diving ? gk.DiveReachBonus : Fixed.Zero)) * factor;
            // أقرب نقطة في مسار الكرة خلال هذي الخطوة (الكرة السريعة تقطع ~0.5 م بالخطوة وممكن تعدي المدى)
            FixedVector2 from = ball.Position - ball.Velocity * config.DeltaTime;
            if (DistanceSqToSegment(p.Position, from, ball.Position) > reach * reach) return;

            Fixed speed = ball.Velocity.Magnitude;
            p.Armor = Fixed.Max(Fixed.Zero, p.Armor - ArmorCost(config, ball, speed));

            p.Action = PlayerAction.None;
            p.GkAlertTick = MatchState.Never;
            if (speed <= gk.CatchMaxSpeed * factor)
            {
                p.Velocity = FixedVector2.Zero;
                PossessionSystem.TakeBall(state, config, k);
                return;
            }

            // صدة: الكرة ترجع للملعب أضعف، وتطلع لفوق شوي
            int shooter = ball.LastKicker;
            if (ball.LastKickKind == BallState.KickShot && shooter >= 0 && state.Players[shooter].Team != p.Team)
                ScoringSystem.Award(state, config, state.Players[shooter].Team, ScoreKind.ShotOnTarget);
            ball.Velocity = new FixedVector2(-ball.Velocity.X * gk.ParryRestitution, ball.Velocity.Y * gk.ParryRestitution);
            ball.VerticalVelocity = gk.ParryLift;
            ball.LastKicker = BallState.NoCarrier;
            ball.LastKickKind = BallState.KickNone;
            ball.SpecialShot = BallState.SpecialNone;
            p.PickupLockUntilTick = state.Tick + config.TicksFor(gk.ParryPickupLock);
        }

        /// <summary>بعد ما يمسك الكرة بفترة: يمرر لأقرب زميل مكشوف، وإلا لأقرب زميل.</summary>
        private static void Distribute(MatchState state, MatchConfig config, int k)
        {
            var gk = config.Goalkeeper;
            Calm(state, config, k);
            if (state.Players[k].Action != PlayerAction.None) return;
            bool controlled = PitchRules.ControllerOf(state, k) >= 0; // اللاعب طوّل: نمرر بداله فوراً
            if (!controlled && state.Tick - state.Ball.CarrierSinceTick < config.TicksFor(gk.DistributeDelay)) return;

            int team = state.Players[k].Team;
            int best = -1, bestOpen = -1;
            Fixed bestSq = Fixed.Zero, bestOpenSq = Fixed.Zero;
            Fixed openSq = gk.OpenMateDistance * gk.OpenMateDistance;
            for (int j = 0; j < state.Players.Length; j++)
            {
                var m = state.Players[j];
                if (j == k || m.Team != team || m.IsGoalkeeper) continue;
                Fixed d = (m.Position - state.Players[k].Position).SqrMagnitude;
                if (best < 0 || d < bestSq) { best = j; bestSq = d; }
                if (NearestOpponentSq(state, j) >= openSq && (bestOpen < 0 || d < bestOpenSq)) { bestOpen = j; bestOpenSq = d; }
            }
            int mate = bestOpen >= 0 ? bestOpen : best;
            if (mate >= 0) KickSystem.ForceGroundPass(state, config, k, mate);
        }

        /// <summary>
        /// الحارس الآلي يحكم بنفسه في الكرة السريعة الرايحة لمرماه (الصد والإمساك بقواعد الدرع)،
        /// فالالتقاط العادي ما يمسكها له.
        /// </summary>
        public static bool HandlesIncomingBall(MatchState state, MatchConfig config, int k)
        {
            var p = state.Players[k];
            if (!p.IsGoalkeeper || PitchRules.ControllerOf(state, k) >= 0) return false;
            return state.Ball.Velocity.X * OwnGoalSign(state, p.Team) >= config.Goalkeeper.ShotDetectSpeed;
        }

        private static Fixed DistanceSqToSegment(FixedVector2 point, FixedVector2 a, FixedVector2 b)
        {
            FixedVector2 ab = b - a;
            Fixed lenSq = ab.SqrMagnitude;
            if (lenSq == Fixed.Zero) return (point - a).SqrMagnitude;
            Fixed t = Fixed.Clamp(FixedVector2.Dot(point - a, ab) / lenSq, Fixed.Zero, Fixed.One);
            return (point - (a + ab * t)).SqrMagnitude;
        }

        private static Fixed NearestOpponentSq(MatchState state, int player)
        {
            var me = state.Players[player];
            Fixed best = Fixed.MaxValue;
            for (int j = 0; j < state.Players.Length; j++)
            {
                if (state.Players[j].Team == me.Team) continue;
                Fixed d = (state.Players[j].Position - me.Position).SqrMagnitude;
                if (d < best) best = d;
            }
            return best;
        }
    }
}
