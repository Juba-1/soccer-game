using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;
using Game.Simulation.Systems;

namespace Game.Simulation.AI
{
    public enum CpuLevel : byte { Easy = 0, Normal = 1, Hard = 2, Expert = 3 }

    /// <summary>
    /// خصم الكمبيوتر (GDD §10، D-010): "يد تحكم" تطلع مدخلات مثل الإنسان بالضبط، وتدخل نفس المحاكاة.
    /// ما يشوف إلا اللي يشوفه اللاعب (المواقع والأفعال)، وما عنده أي سرعة أو قوة زيادة.
    ///
    /// يشتغل على مرحلتين مثل الإنسان:
    /// - <b>القرار</b> (كل زمن رد فعل): يقرأ الموقف ويختار خطة: يسدد، يمرر، يراوغ، يهاجم الحامل، يجري للكرة.
    /// - <b>التنفيذ</b> (كل خطوة): يوجه العصا للهدف ويضغط/يمسك/يفلت الأزرار.
    /// الصعوبة تغير بس: رد الفعل، ودقة التصويب، وإتقان الشحن، واستخدام الحركات المضادة (research/notes/03 §أ).
    ///
    /// ذاكرته (الخطة والزر الممسوك) برا MatchState، فهو للعب ضد الكمبيوتر والاختبارات، مو للأونلاين.
    /// نفس البذرة ونفس المباراة = نفس القرارات (حتمي).
    /// </summary>
    public sealed class CpuController
    {
        private enum Plan : byte { None, Kickoff, Shoot, Pass, Clear, Killer, CutKiller, Dribble, ChaseSpotlight, Counter, Press, Tackle, Chase, CutPassLane, Switch }

        private readonly MatchConfig _config;
        private readonly int _controller;
        private readonly int _team;
        private CpuLevelConfig _level;
        private DeterministicRandom _rng;

        private Plan _plan;
        private int _planUntilTick = MatchState.Never;
        private int _passTarget = -1;
        private InputButtons _counterButton;

        // التنفيذ: زر ممسوك لين خطوة معينة، والعصا تبقى باتجاه معين لين خطوة معينة
        private InputButtons _holding;
        private int _releaseAtTick;
        private FixedVector2 _lockedStick;
        private int _stickLockedUntilTick = MatchState.Never;
        private InputButtons _lastButtons;
        private int _volleyAtTick = MatchState.Never; // متى يضغط اللمسة القاتلة (توقيت إنسان بخطأ حسب المستوى)
        private PlayerInput _last;

        /// <summary>يغير المستوى وسط المباراة بدون ما يضيع خطته أو شحنته (من قائمة الإيقاف).</summary>
        public void SetLevel(CpuLevel level) => _level = _config.Ai.Cpu.Levels[(int)level];

        public CpuController(MatchConfig config, int controller, CpuLevel level, ulong seed)
        {
            _config = config;
            _controller = controller;
            _team = MatchState.ControllerTeam(config, controller);
            _level = config.Ai.Cpu.Levels[(int)level];
            _rng = new DeterministicRandom(seed ^ (0x9E3779B97F4A7C15UL * (ulong)(controller + 1)));
        }

        public PlayerInput Decide(MatchState state)
        {
            // توقف الاصطدام: الكل واقف، فنعيد نفس المدخلات ونأخر مؤقتاتنا مثل ما تتأخر مؤقتات المباراة
            if (HitStopSystem.IsFrozen(state))
            {
                _releaseAtTick++;
                _planUntilTick++;
                _stickLockedUntilTick++;
                return _last;
            }
            if (state.Phase == MatchPhase.GoalScored || state.Phase == MatchPhase.FullTime)
            {
                _holding = InputButtons.None;
                _plan = Plan.None;
                return Emit(PlayerInput.Neutral);
            }

            if (_holding == InputButtons.None && state.Tick >= _planUntilTick)
            {
                Think(state);
                _planUntilTick = state.Tick + ReactionTicks();
            }
            return Emit(Act(state));
        }

        // ───────────── القرار ─────────────

        private void Think(MatchState state)
        {
            int me = state.ControlledPlayer[_controller];
            var ball = state.Ball;
            _passTarget = -1;

            if (state.Phase == MatchPhase.Kickoff)
            {
                _plan = ball.CarrierIndex == me ? Plan.Kickoff : Plan.None;
                _passTarget = ball.CarrierIndex == me ? BestPass(state, me, mustBeOpen: false) : -1;
                return;
            }

            if (ball.CarrierIndex == me)
            {
                ThinkWithBall(state, me);
                return;
            }
            if (state.Specials.KillerActive && state.Specials.KillerTeam != _team)
            {
                _plan = Plan.CutKiller; // ضربة قاتلة للخصم: أسبق المستلم للدائرة
                return;
            }

            int owner = OffBallPositioning.PossessingTeam(state);
            if (owner >= 0 && owner != _team)
            {
                ThinkDefending(state, me);
                return;
            }
            if (owner == _team)
            {
                _plan = Plan.Chase; // تمريرة جاية لي: أروح لها
                return;
            }
            // كرة حرة: لو زميل أقرب بكثير، أنتقل له (التبديل الذكي)
            int better = SwitchSystem.SmartTarget(state, _config, me);
            if (better >= 0 && !SwitchSystem.BallComingTo(state, _config, me) &&
                Dist(state.Players[me].Position, ball.Position) - Dist(state.Players[better].Position, ball.Position) > _config.Ai.Cpu.SwitchMargin)
            {
                _plan = Plan.Switch;
                return;
            }
            _plan = Plan.Chase;
        }

        private void ThinkWithBall(MatchState state, int me)
        {
            var cpu = _config.Ai.Cpu;
            var p = state.Players[me];
            if (p.IsGoalkeeper)
            {
                // الحارس الماسك: يمرر لأفضل زميل (أرضية لو الخط مفتوح، عالية لو لا)، وإلا يشتت
                _passTarget = BestPass(state, me, mustBeOpen: false);
                _plan = _passTarget >= 0 ? Plan.Pass : Plan.Clear;
                return;
            }
            FixedVector2 goal = PitchRules.OpponentGoalCenter(state, _config, _team);
            int nearest = NearestOpponent(state, p.Position, includeKeeper: false);
            Fixed pressure = nearest >= 0 ? Dist(state.Players[nearest].Position, p.Position) : Fixed.FromInt(99);

            // حركة مضادة: الخصم بدأ ضربة = لفّة (الحماية تغلب الضربة)، بدأ زحلقة = قفزة (المراوغة تغلب الزحلقة)
            if (nearest >= 0 && pressure <= cpu.CounterRange && Roll(_level.CounterChance))
            {
                var a = state.Players[nearest].Action;
                if (a == PlayerAction.Hit) { _plan = Plan.Counter; _counterButton = InputButtons.Protect; return; }
                if (a == PlayerAction.Slide) { _plan = Plan.Counter; _counterButton = InputButtons.Deke; return; }
            }
            // قراءة مسبقة (D-072): مدافع لاصق ووجهه لي وحر = بيضرب غالباً، ألف قبلها (والزحلقة تعاقب اللي يبالغ فيها)
            if (nearest >= 0 && pressure <= _config.Contact.HitRange && state.Players[nearest].Action == PlayerAction.None
                && Faces(state.Players[nearest], p.Position) && Roll(_level.ReadChance))
            {
                _plan = Plan.Counter;
                _counterButton = InputButtons.Protect;
                return;
            }

            // الضوء: داخله = تسديدة الضوء. زميل أقرب له وخطه مفتوح = مرر له. وإلا الحق الضوء.
            if (state.Specials.SpotlightActive && state.Specials.SpotlightTeam == _team)
            {
                if (SpotlightSystem.IsInside(state, _config, me)) { _plan = Plan.Shoot; return; }
                int spotMate = NearestMateTo(state, me, state.Specials.SpotlightPosition);
                if (spotMate >= 0 && Dist(state.Players[spotMate].Position, state.Specials.SpotlightPosition) + cpu.SpotlightPassMargin < Dist(p.Position, state.Specials.SpotlightPosition)
                    && LaneOpen(state, p.Position, state.Players[spotMate].Position)
                    && KickSystem.FindPassTarget(state, _config, me, Toward(p.Position, state.Players[spotMate].Position), _config.Kick.PassConeHalfAngleDegrees) == spotMate)
                {
                    _plan = Plan.Pass;
                    _passTarget = spotMate;
                    return;
                }
                _plan = Plan.ChaseSpotlight;
                return;
            }

            // العداد ممتلئ: ضربة قاتلة لزميل دائرته في مدى التسديد وما حولها خصوم
            if (KillerKickSystem.IsReady(state, _config, _team))
            {
                int receiver = KillerTarget(state, me);
                if (receiver >= 0) { _plan = Plan.Killer; _passTarget = receiver; return; }
            }

            Fixed goalDist = Dist(p.Position, goal);
            bool angleOk = Fixed.Abs(goal.X - p.Position.X) > cpu.MinShotDepth;
            if (goalDist <= _level.ShootRange && angleOk && ShotLaneOpen(state, p.Position, goal))
            {
                _plan = Plan.Shoot;
                return;
            }

            int mate = BestPass(state, me, mustBeOpen: true);
            if (mate >= 0)
            {
                Fixed gain = goalDist - Dist(state.Players[mate].Position, goal);
                bool pressured = pressure <= cpu.PressureRadius;
                if (gain >= _level.PassAdvantage || (pressured && gain > -cpu.PressuredPassLoss))
                {
                    _plan = Plan.Pass;
                    _passTarget = mate;
                    return;
                }
            }
            _plan = Plan.Dribble;
        }

        private void ThinkDefending(MatchState state, int me)
        {
            var cpu = _config.Ai.Cpu;
            int carrier = state.Ball.CarrierIndex;
            FixedVector2 target = carrier >= 0 ? state.Players[carrier].Position : state.Ball.Position;

            int better = SwitchSystem.SmartTarget(state, _config, me);
            if (better >= 0 && Dist(state.Players[me].Position, target) - Dist(state.Players[better].Position, target) > cpu.SwitchMargin)
            {
                _plan = Plan.Switch;
                return;
            }
            if (carrier < 0)
            {
                _plan = Plan.Chase; // تمريرة الخصم في الطريق: أقرب لها وأقطعها
                return;
            }
            if (state.Players[carrier].IsGoalkeeper)
            {
                _plan = Plan.CutPassLane; // حارسهم بيمرر بعد شوي لأقرب زميل: أقف في الطريق
                return;
            }

            var p = state.Players[me];
            var c = state.Players[carrier];
            Fixed dist = Dist(p.Position, c.Position);
            bool facing = FixedVector2.Dot(p.Facing, (c.Position - p.Position).Normalized) >= FixedMath.Cos(FixedMath.DegreesToRadians(_config.Contact.HitConeHalfAngleDegrees));
            // الحامل يلف (حماية) = زحلقة تغلبها. غير كذا: ضربة لو قريب ووجهي له.
            if (c.Action == PlayerAction.Protect && dist <= cpu.SlideRange) { _plan = Plan.Tackle; _counterButton = InputButtons.Deke; return; }
            if (dist <= _config.Contact.HitRange * cpu.HitRangeFactor && facing) { _plan = Plan.Tackle; _counterButton = InputButtons.Shoot; return; }
            // برا مدى الضربة وداخل مدى الزحلقة وهو قدامي: زحلقة أحياناً (مخاطرة حسب المستوى)، ودائماً لو يجهز تسديدة/تمريرة (ما يقدر يقفز)
            if (dist <= cpu.SlideRange && facing && (KickSystem.IsKickWindup(c.Action) || Roll(_level.SlideChance)))
            {
                _plan = Plan.Tackle;
                _counterButton = InputButtons.Deke;
                return;
            }
            _plan = Plan.Press;
        }

        // ───────────── التنفيذ ─────────────

        private PlayerInput Act(MatchState state)
        {
            int me = state.ControlledPlayer[_controller];
            var p = state.Players[me];

            // زر ممسوك (تسديد مشحون، تمريرة عالية): نكمل المسك أو نفلت
            if (_holding != InputButtons.None)
            {
                bool lostBall = (_holding & InputButtons.Shoot) != 0 && p.Action != PlayerAction.ShotWindup && state.Ball.CarrierIndex != me;
                if (state.Tick >= _releaseAtTick || lostBall || ShouldReleaseEarly(state, me))
                {
                    _holding = InputButtons.None;
                    _planUntilTick = state.Tick + ReactionTicks();
                    return Stick(_lockedStick, InputButtons.None);
                }
                return Stick(_lockedStick, _holding);
            }
            if (KillerKickSystem.IsReceiver(state, me)) return KillerVolley(state, me);
            _volleyAtTick = MatchState.Never;

            // بعد الإفلات: العصا تبقى على الاتجاه لين تطلع الكرة (التمريرة تتوجه بالعصا لحظة خروجها)
            if (state.Tick <= _stickLockedUntilTick) return Stick(_lockedStick, InputButtons.None);

            switch (_plan)
            {
                case Plan.Kickoff:
                    if (_passTarget < 0) return PlayerInput.Neutral;
                    return Press(state, InputButtons.Pass, 1, Toward(p.Position, state.Players[_passTarget].Position));

                case Plan.Shoot:
                    return StartShot(state, me);

                case Plan.Pass:
                    if (state.Ball.CarrierIndex != me || _passTarget < 0) break;
                    var m = state.Players[_passTarget];
                    bool lob = !LaneOpen(state, p.Position, m.Position);
                    int hold = lob ? _config.TicksFor(_config.Kick.LobPassStartup) + 1 : 1;
                    return Press(state, InputButtons.Pass, hold, Toward(p.Position, m.Position + m.Velocity * _config.Ai.Cpu.PassLead));

                case Plan.Killer:
                    if (state.Ball.CarrierIndex != me || _passTarget < 0) break;
                    return Press(state, InputButtons.Pass | InputButtons.Turbo, 1, Toward(p.Position, state.Players[_passTarget].Position));

                case Plan.CutKiller:
                    if (!state.Specials.KillerActive) break;
                    return Stick(Toward(p.Position, state.Specials.KillerSpot), InputButtons.Turbo);

                case Plan.Clear:
                    if (state.Ball.CarrierIndex != me) break;
                    return Press(state, InputButtons.Shoot, 1, FixedVector2.Zero); // العصا في النص = لنص ملعب الخصم

                case Plan.Counter:
                    if (state.Ball.CarrierIndex != me) break;
                    return Press(state, _counterButton, 1, p.Facing);

                case Plan.Tackle:
                    int carrier = state.Ball.CarrierIndex;
                    if (carrier < 0 || state.Players[carrier].Team == _team) break;
                    return Press(state, _counterButton, 1, Toward(p.Position, state.Players[carrier].Position));

                case Plan.Switch:
                    _plan = Plan.Chase;
                    return Press(state, InputButtons.Pass, 1, FixedVector2.Zero);

                case Plan.Dribble:
                    if (state.Ball.CarrierIndex != me) break;
                    return Dribble(state, me);

                case Plan.ChaseSpotlight:
                    if (state.Ball.CarrierIndex != me || !state.Specials.SpotlightActive) break;
                    if (SpotlightSystem.IsInside(state, _config, me)) return StartShot(state, me); // وصل: يسدد على طول
                    return Stick(Toward(p.Position, OffBallPositioning.SpotlightIntercept(state, _config, me)), InputButtons.Turbo);

                case Plan.Press:
                    return PressCarrier(state, me);

                case Plan.CutPassLane:
                    return CutPassLane(state, me);
            }
            return ChaseBall(state, me);
        }

        private PlayerInput StartShot(MatchState state, int me)
        {
            if (state.Ball.CarrierIndex != me) return ChaseBall(state, me);
            var k = _config.Kick;
            int startup = _config.TicksFor(k.ShotStartup);
            int full = _config.TicksFor(k.FullChargeTime);
            int perfect = _config.TicksFor(k.PerfectReleaseWindow);
            // مسك N خطوة: N ≤ التجهيز = عادية، أكثر = شحن، بين الامتلاء ونهاية النافذة = مثالية
            int hold;
            // تسديدة الضوء ما تنشحن، بس العصا لازم تبقى على الزاوية لين نهاية القفزة
            if (SpotlightSystem.IsInside(state, _config, me)) hold = _config.TicksFor(_config.Specials.SpotlightShotWindup) + 1;
            else if (Roll(_level.PerfectReleaseChance)) hold = full + _rng.NextInt(perfect);
            else if (Dist(state.Players[me].Position, PitchRules.OpponentGoalCenter(state, _config, _team)) <= _config.Ai.Cpu.QuickShotRange
                     && Roll(_config.Ai.Cpu.QuickShotShare)) hold = 1 + _rng.NextInt(startup); // قريب: سريعة تكفي
            else hold = startup + 1 + _rng.NextInt(full - startup - 1);

            // يصوب للزاوية البعيدة عن الحارس، مع خطأ حسب المستوى
            int keeper = NearestOpponent(state, PitchRules.OpponentGoalCenter(state, _config, _team), includeKeeper: true);
            Fixed keeperY = keeper >= 0 ? state.Players[keeper].Position.Y : Fixed.Zero;
            Fixed aim = keeperY > Fixed.Zero ? -_config.Ai.Cpu.CornerAim : _config.Ai.Cpu.CornerAim;
            aim = Fixed.Clamp(aim + (_rng.NextFixed01() * 2 - Fixed.One) * _level.AimError, -Fixed.One, Fixed.One);
            var stick = new FixedVector2(Fixed.Zero, aim);
            return Press(state, InputButtons.Shoot, hold, stick);
        }

        /// <summary>يفلت التسديدة بدري لو الخصم بيوصله قبل الامتلاء (أحسن من ينضرب والكرة معه).</summary>
        private bool ShouldReleaseEarly(MatchState state, int me)
        {
            if ((_holding & InputButtons.Shoot) == 0 || state.Players[me].Action != PlayerAction.ShotWindup) return false;
            int n = NearestOpponent(state, state.Players[me].Position, includeKeeper: false);
            return n >= 0 && Dist(state.Players[n].Position, state.Players[me].Position) <= _config.Ai.Cpu.ShotPanicRange;
        }

        private PlayerInput Dribble(MatchState state, int me)
        {
            var cpu = _config.Ai.Cpu;
            var p = state.Players[me];
            FixedVector2 goal = PitchRules.OpponentGoalCenter(state, _config, _team);
            FixedVector2 toGoal = (goal - p.Position).Normalized;
            FixedVector2 target = goal;

            // خصم قدامي: ألف من جنبه (الجهة البعيدة عنه)
            int n = NearestOpponent(state, p.Position, includeKeeper: false);
            bool spaceAhead = true;
            if (n >= 0)
            {
                FixedVector2 d = state.Players[n].Position - p.Position;
                Fixed dist = d.Magnitude;
                if (dist < cpu.DribbleAvoidRange && FixedVector2.Dot(d, toGoal) > Fixed.Zero)
                {
                    spaceAhead = false;
                    var side = new FixedVector2(-toGoal.Y, toGoal.X);
                    if (FixedVector2.Dot(side, d) > Fixed.Zero) side = -side;
                    target = p.Position + toGoal * cpu.DribbleAvoidRange + side * cpu.DribbleSidestep;
                }
            }
            target = KeepInside(target);
            var buttons = spaceAhead ? InputButtons.Turbo : InputButtons.None;
            if (WantsPower(state, me)) buttons |= InputButtons.Power;
            return Stick(Toward(p.Position, target), buttons);
        }

        private PlayerInput PressCarrier(MatchState state, int me)
        {
            int carrier = state.Ball.CarrierIndex;
            if (carrier < 0) return ChaseBall(state, me);
            var p = state.Players[me];
            var c = state.Players[carrier];
            // يقرب من جهة مرماه (بين الحامل والمرمى) عشان ما يتعداه بسهولة
            FixedVector2 ownGoal = new FixedVector2(_config.Pitch.HalfLength * -PitchRules.AttackSign(state, _team), Fixed.Zero);
            FixedVector2 target = c.Position + (ownGoal - c.Position).Normalized * _config.Ai.Cpu.PressGoalSide;
            bool far = Dist(p.Position, c.Position) > _config.Ai.Cpu.PressTurboDistance;
            return Stick(Toward(p.Position, target), far ? InputButtons.Turbo : InputButtons.None);
        }

        /// <summary>
        /// المستلم في ضربة قاتلة: يروح للدائرة ويوقف فيها، ولما يظهر العمود يضغط بعد تأخير عشوائي حسب المستوى
        /// (الخبير شبه مثالي، السهل يفوّت كثير)، والعصا للزاوية البعيدة عن الحارس.
        /// </summary>
        private PlayerInput KillerVolley(MatchState state, int me)
        {
            var p = state.Players[me];
            if (KillerKickSystem.InTimingWindow(state, _config))
            {
                if (_volleyAtTick == MatchState.Never) _volleyAtTick = state.Tick + _rng.NextInt(_config.TicksFor(_level.KillerTimingError) + 1);
                if (state.Tick >= _volleyAtTick)
                {
                    int keeper = NearestOpponent(state, PitchRules.OpponentGoalCenter(state, _config, _team), includeKeeper: true);
                    Fixed side = keeper >= 0 && state.Players[keeper].Position.Y > Fixed.Zero ? -Fixed.One : Fixed.One;
                    return Press(state, InputButtons.Shoot, 1, new FixedVector2(Fixed.Zero, side * _config.Ai.Cpu.CornerAim));
                }
            }
            return Steering.Seek(p.Position, state.Specials.KillerSpot, _config.Ai.Cpu.CircleStopRadius, Fixed.One, InputButtons.None);
        }

        /// <summary>أفضل مستلم للضربة القاتلة: دائرته أقرب للمرمى، في مداها، وما حولها خصوم، والتوجيه يختاره. -1 لو ما فيه.</summary>
        private int KillerTarget(MatchState state, int me)
        {
            var cpu = _config.Ai.Cpu;
            FixedVector2 goal = PitchRules.OpponentGoalCenter(state, _config, _team);
            FixedVector2 from = state.Players[me].Position;
            int best = -1;
            Fixed bestDist = Fixed.Zero;
            for (int j = 0; j < state.Players.Length; j++)
            {
                var m = state.Players[j];
                if (j == me || m.Team != _team || m.IsGoalkeeper) continue;
                FixedVector2 spot = m.Position + (goal - m.Position).Normalized * _config.Specials.KillerLandingAhead;
                Fixed d = Dist(spot, goal);
                if (d > cpu.KillerMaxDistance) continue;
                int opp = NearestOpponent(state, spot, includeKeeper: false);
                if (opp >= 0 && Dist(state.Players[opp].Position, spot) < cpu.KillerSafeRadius) continue;
                if (KickSystem.FindPassTarget(state, _config, me, Toward(from, m.Position), _config.Kick.PassConeHalfAngleDegrees) != j) continue;
                if (best < 0 || d < bestDist) { best = j; bestDist = d; }
            }
            return best;
        }

        /// <summary>حارس الخصم ماسك الكرة: أقف في نص الطريق بينه وبين أقرب زميل له (اللي بيمرر له غالباً).</summary>
        private PlayerInput CutPassLane(MatchState state, int me)
        {
            int keeper = state.Ball.CarrierIndex;
            if (keeper < 0) return ChaseBall(state, me);
            FixedVector2 k = state.Players[keeper].Position;
            int mate = -1;
            Fixed bestSq = Fixed.Zero;
            for (int j = 0; j < state.Players.Length; j++)
            {
                var o = state.Players[j];
                if (o.Team == _team || o.IsGoalkeeper) continue;
                Fixed d = (o.Position - k).SqrMagnitude;
                if (mate < 0 || d < bestSq) { mate = j; bestSq = d; }
            }
            if (mate < 0) return ChaseBall(state, me);
            FixedVector2 target = k + (state.Players[mate].Position - k) * Fixed.FromRatio(1, 2);
            var p = state.Players[me];
            bool far = Dist(p.Position, target) > _config.Ai.Cpu.PressTurboDistance;
            return Stick(Toward(p.Position, target), far ? InputButtons.Turbo : InputButtons.None);
        }

        private PlayerInput ChaseBall(MatchState state, int me)
        {
            var p = state.Players[me];
            var ball = state.Ball;
            Fixed dist = Dist(p.Position, ball.Position);
            Fixed t = Fixed.Min(dist / _config.Movement.TurboSpeed, _config.Ai.OffBall.ChaseLookahead);
            FixedVector2 target = ball.Position + ball.Velocity * t;
            return Stick(Toward(p.Position, target), dist > _config.Ai.Cpu.PressTurboDistance ? InputButtons.Turbo : InputButtons.None);
        }

        // ───────────── أدوات التنفيذ ─────────────

        /// <summary>يضغط زر ويمسكه holdTicks خطوة، والعصا ثابتة على stick لين يطلع الفعل (StickHoldAfterRelease).</summary>
        private PlayerInput Press(MatchState state, InputButtons button, int holdTicks, FixedVector2 stick)
        {
            // لازم إفلات قبل الضغطة الجاية، وإلا ما تنحسب ضغطة جديدة
            if ((_lastButtons & button) != 0) return Stick(stick, InputButtons.None);
            _holding = button;
            _releaseAtTick = state.Tick + holdTicks;
            _lockedStick = stick;
            _stickLockedUntilTick = _releaseAtTick + _config.TicksFor(_config.Ai.Cpu.StickHoldAfterRelease);
            _plan = Plan.None;
            return Stick(stick, button);
        }

        private static PlayerInput Stick(FixedVector2 dir, InputButtons buttons) =>
            new PlayerInput(Steering.ToAxis(dir.X), Steering.ToAxis(dir.Y), buttons);

        private PlayerInput Emit(PlayerInput input)
        {
            _lastButtons = input.Buttons;
            _last = input;
            return input;
        }

        // ───────────── قراءة الموقف ─────────────

        /// <summary>أفضل زميل للتمرير: الأقرب لمرمى الخصم، وخطه مفتوح لو mustBeOpen، ومو مراقب لصيق.</summary>
        private int BestPass(MatchState state, int me, bool mustBeOpen)
        {
            var cpu = _config.Ai.Cpu;
            FixedVector2 goal = PitchRules.OpponentGoalCenter(state, _config, _team);
            FixedVector2 from = state.Players[me].Position;
            Fixed rangeSq = _config.Kick.PassMaxRange * _config.Kick.PassMaxRange;
            int best = -1;
            Fixed bestScore = Fixed.Zero;
            for (int j = 0; j < state.Players.Length; j++)
            {
                var m = state.Players[j];
                if (j == me || m.Team != _team || m.IsGoalkeeper) continue;
                if ((m.Position - from).SqrMagnitude > rangeSq) continue;
                if (mustBeOpen && !LaneOpen(state, from, m.Position)) continue;
                // التوجيه التلقائي يختار الأقرب لاتجاه العصا: لو زميل ثاني في نفس الخط، التمريرة تروح له مو لهذا
                FixedVector2 aim = Toward(from, m.Position);
                if (KickSystem.FindPassTarget(state, _config, me, aim, _config.Kick.PassConeHalfAngleDegrees) != j) continue;
                Fixed score = -Dist(m.Position, goal);
                int marker = NearestOpponent(state, m.Position, includeKeeper: false);
                if (marker >= 0 && Dist(state.Players[marker].Position, m.Position) < cpu.MarkedDistance) score = score - cpu.MarkedPenalty;
                if (best < 0 || score > bestScore) { best = j; bestScore = score; }
            }
            return best;
        }

        private int NearestMateTo(MatchState state, int me, FixedVector2 point)
        {
            int best = -1;
            Fixed bestSq = Fixed.Zero;
            for (int j = 0; j < state.Players.Length; j++)
            {
                var m = state.Players[j];
                if (j == me || m.Team != _team || m.IsGoalkeeper) continue;
                Fixed d = (m.Position - point).SqrMagnitude;
                if (best < 0 || d < bestSq) { best = j; bestSq = d; }
            }
            return best;
        }

        private bool LaneOpen(MatchState state, FixedVector2 a, FixedVector2 b)
        {
            for (int j = 0; j < state.Players.Length; j++)
            {
                if (state.Players[j].Team == _team) continue;
                if (FixedGeometry.DistanceToSegment(state.Players[j].Position, a, b) < _config.Ai.OffBall.LaneClearance) return false;
            }
            return true;
        }

        /// <summary>ما فيه لاعب ميدان خصم في طريق التسديدة (الحارس طبيعي يكون في الطريق).</summary>
        private bool ShotLaneOpen(MatchState state, FixedVector2 from, FixedVector2 goal)
        {
            for (int j = 0; j < state.Players.Length; j++)
            {
                var o = state.Players[j];
                if (o.Team == _team || o.IsGoalkeeper) continue;
                if (FixedGeometry.DistanceToSegment(o.Position, from, goal) < _config.Ai.Cpu.ShotLaneClearance) return false;
            }
            return true;
        }

        private bool WantsPower(MatchState state, int me)
        {
            var cpu = _config.Ai.Cpu;
            if (_level.SavesForKiller) return false; // يجمع العداد للضربة القاتلة بدل ما يصرفه قطعة قطعة (نصيحة دليل الأصلية)
            if (state.Meter[_team] < _config.Scoring.MeterMax * cpu.PowerMeterFraction) return false;
            return Dist(state.Players[me].Position, PitchRules.OpponentGoalCenter(state, _config, _team)) <= cpu.PowerRange;
        }

        private int NearestOpponent(MatchState state, FixedVector2 from, bool includeKeeper)
        {
            int best = -1;
            Fixed bestSq = Fixed.Zero;
            for (int j = 0; j < state.Players.Length; j++)
            {
                var o = state.Players[j];
                if (o.Team == _team || (!includeKeeper && o.IsGoalkeeper)) continue;
                Fixed d = (o.Position - from).SqrMagnitude;
                if (best < 0 || d < bestSq) { best = j; bestSq = d; }
            }
            return best;
        }

        private FixedVector2 KeepInside(FixedVector2 p)
        {
            Fixed m = _config.Ai.OffBall.EdgeMargin;
            Fixed x = _config.Pitch.HalfLength - m, y = _config.Pitch.HalfWidth - m;
            return new FixedVector2(Fixed.Clamp(p.X, -x, x), Fixed.Clamp(p.Y, -y, y));
        }

        /// <summary>اللاعب p وجهه باتجاه النقطة (داخل مخروط الضربة)؟</summary>
        private bool Faces(PlayerState p, FixedVector2 point) =>
            FixedVector2.Dot(p.Facing, (point - p.Position).Normalized) >= FixedMath.Cos(FixedMath.DegreesToRadians(_config.Contact.HitConeHalfAngleDegrees));

        private int ReactionTicks() =>
            _config.TicksFor(_level.ReactionTime) + _rng.NextInt(_config.TicksFor(_level.ReactionJitter) + 1);

        private bool Roll(Fixed chance) => _rng.NextFixed01() < chance;

        private static FixedVector2 Toward(FixedVector2 from, FixedVector2 to) => (to - from).Normalized;

        private static Fixed Dist(FixedVector2 a, FixedVector2 b) => (a - b).Magnitude;
    }
}
