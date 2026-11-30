using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;
using Game.Simulation.Systems;

namespace Game.Simulation.AI
{
    /// <summary>
    /// حركة لاعب الميدان اللي ما عليه يد (GDD §10، research/notes/03 §د): يطلع عصا وتيربو بس، مثل الإنسان.
    /// ما يضغط أزرار: الأفعال (تمرير، ضربة...) للاعب اللي عليه يد فقط.
    ///
    /// ثلاث حالات حسب مين معه الكرة:
    /// - فريقي: الجناح يتقدم لممر جانبي قدام الكرة، والخلفي يغطي ورا الكرة. الاثنين يبعدون عن الحامل
    ///   ويتحركون لو خصم قاعد في خط التمرير، عشان دائماً فيه خيار تمرير مفتوح.
    /// - الخصم: كل واحد يراقب أقرب خصم ما عليه أحد (بين الخصم ومرمانا). لو ما بقى أحد، يغطي قدام المرمى.
    /// - كرة حرة: الأقرب لها من الفريق يجري لها لو ما عليه يد (لو الأقرب عليه يد، الإنسان يقرر)، والباقي يرجع للتشكيلة.
    ///
    /// دالة صافية من الحالة: نفس الحالة = نفس المدخلات (حتمية، وتمشي مع الأونلاين والإعادات).
    /// </summary>
    public static class OffBallPositioning
    {
        public static PlayerInput Input(MatchState state, MatchConfig config, int player)
        {
            var ai = config.Ai.OffBall;
            FixedVector2 from = state.Players[player].Position;
            FixedVector2 target = Target(state, config, player);
            Fixed dist = (target - from).Magnitude;
            var buttons = dist > ai.TurboDistance ? InputButtons.Turbo : InputButtons.None;
            return Steering.Seek(from, target, ai.ArriveStopRadius, ai.ArriveSlowRadius, buttons);
        }

        /// <summary>المكان اللي يبي يروح له الحين.</summary>
        public static FixedVector2 Target(MatchState state, MatchConfig config, int player)
        {
            int team = state.Players[player].Team;
            int owner = PossessingTeam(state);
            FixedVector2 target;
            // ضربة قاتلة للخصم: أقرب مدافع بدون يد يركض للدائرة يقطعها
            if (state.Specials.KillerActive && state.Specials.KillerTeam != team && NearestFreeTo(state, team, state.Specials.KillerSpot) == player)
                target = state.Specials.KillerSpot;
            // الضوء: أقرب زميل بدون يد يروح له (يستقبل فيه ويسدد)، وأقرب مدافع بدون يد يقف فيه (يسكره)
            else if (state.Specials.SpotlightActive && NearestFreeTo(state, team, state.Specials.SpotlightPosition) == player)
                target = SpotlightIntercept(state, config, player);
            else if (owner == team) target = SupportSpot(state, config, player);
            else if (owner >= 0) target = DefendSpot(state, config, player);
            else if (LooseBallChaser(state, config, team) == player) target = Intercept(state, config, player);
            else target = ShapeSpot(state, config, player);
            return KeepOnPitch(config, target);
        }

        /// <summary>الفريق اللي معه الكرة أو التمريرة رايحة له، أو -1 لو حرة.</summary>
        public static int PossessingTeam(MatchState state)
        {
            var ball = state.Ball;
            if (ball.CarrierIndex >= 0) return state.Players[ball.CarrierIndex].Team;
            if (ball.IntendedReceiver >= 0) return state.Players[ball.IntendedReceiver].Team;
            return -1;
        }

        private static FixedVector2 SupportSpot(MatchState state, MatchConfig config, int player)
        {
            var ai = config.Ai.OffBall;
            var pitch = config.Pitch;
            int team = state.Players[player].Team;
            int attack = PitchRules.AttackSign(state, team);
            FixedVector2 anchor = BallAnchor(state);
            Fixed formationY = FormationSlot(config, player).Y;

            FixedVector2 target;
            if (formationY == Fixed.Zero)
            {
                // الخلفي: يغطي ورا الكرة، وفي نص المسافة بينها ونص الملعب عرضياً
                target = new FixedVector2(anchor.X - ai.CoverBehind * attack, anchor.Y / 2);
            }
            else
            {
                // الجناح: قدام الكرة في ممره الجانبي، وما يتعدى خط المرمى
                Fixed x = anchor.X + ai.SupportAhead * attack;
                Fixed limit = pitch.HalfLength - ai.GoalLineGap;
                x = Fixed.Clamp(x, -limit, limit);
                Fixed side = formationY > Fixed.Zero ? Fixed.One : -Fixed.One;
                target = new FixedVector2(x, side * pitch.HalfWidth * ai.WingLaneFraction);
            }

            // يبعد عن الحامل: زحمة جنبه = ما فيه تمريرة
            FixedVector2 away = target - anchor;
            Fixed gap = away.Magnitude;
            if (gap < ai.SpaceFromCarrier)
            {
                FixedVector2 dir = gap == Fixed.Zero ? new FixedVector2(Fixed.Zero, Fixed.One) : away / gap;
                target = anchor + dir * ai.SpaceFromCarrier;
            }

            // يفتح خط التمرير: لو خصم قريب من الخط بين الحامل والمكان، يدور أقرب مكان عرضي الخط فيه مفتوح
            // (يبدأ باتجاه نص الملعب). لو ما لقى، يبقى مكانه.
            target = KeepOnPitch(config, target);
            if (LaneOpen(state, team, anchor, target, ai.LaneClearance)) return target;
            Fixed towardCenter = target.Y > Fixed.Zero ? -Fixed.One : Fixed.One;
            for (int k = 1; k <= ai.MaxLaneShifts; k++)
            {
                for (int s = 0; s < 2; s++)
                {
                    Fixed side = s == 0 ? towardCenter : -towardCenter;
                    FixedVector2 candidate = KeepOnPitch(config, new FixedVector2(target.X, target.Y + side * ai.LaneShift * k));
                    if (LaneOpen(state, team, anchor, candidate, ai.LaneClearance)) return candidate;
                }
            }
            return target;
        }

        private static FixedVector2 DefendSpot(MatchState state, MatchConfig config, int player)
        {
            var ai = config.Ai.OffBall;
            int team = state.Players[player].Team;
            FixedVector2 ownGoal = new FixedVector2(config.Pitch.HalfLength * -PitchRules.AttackSign(state, team), Fixed.Zero);
            int mark = AssignedMark(state, team, player);
            if (mark >= 0)
            {
                FixedVector2 o = state.Players[mark].Position;
                return o + (ownGoal - o).Normalized * ai.MarkDistance;
            }
            // ما بقى أحد يراقبه: يقف بين الكرة والمرمى
            FixedVector2 anchor = BallAnchor(state);
            return anchor + (ownGoal - anchor).Normalized * ai.ZoneCoverDistance;
        }

        /// <summary>
        /// توزيع المراقبة: لاعبينا اللي بدون يد، بترتيب الرقم، كل واحد ياخذ أقرب خصم ميدان ما عليه أحد
        /// (غير حامل الكرة: هذا للي عليه يد). ترتيب ثابت = نفس النتيجة دائماً.
        /// </summary>
        private static int AssignedMark(MatchState state, int team, int player)
        {
            ulong taken = 0;
            for (int i = 0; i < state.Players.Length; i++)
            {
                var me = state.Players[i];
                if (me.Team != team || me.IsGoalkeeper || PitchRules.ControllerOf(state, i) >= 0) continue;
                int best = -1;
                Fixed bestSq = Fixed.Zero;
                for (int j = 0; j < state.Players.Length; j++)
                {
                    var o = state.Players[j];
                    if (o.Team == team || o.IsGoalkeeper || j == state.Ball.CarrierIndex || (taken & (1UL << j)) != 0) continue;
                    Fixed d = (o.Position - me.Position).SqrMagnitude;
                    if (best < 0 || d < bestSq) { best = j; bestSq = d; }
                }
                if (i == player) return best;
                if (best >= 0) taken |= 1UL << best;
            }
            return -1;
        }

        /// <summary>
        /// أقرب لاعب ميدان من الفريق للكرة الحرة يقدر يتحرك الحين، لو ما عليه يد. وإلا -1 (الإنسان يقرر).
        /// اللي مشغول بفعل (رجوع ضربة، طايح) ما ينحسب: زميله يروح للكرة بداله.
        /// </summary>
        private static int LooseBallChaser(MatchState state, MatchConfig config, int team)
        {
            int best = -1;
            Fixed bestSq = Fixed.Zero;
            for (int i = 0; i < state.Players.Length; i++)
            {
                var p = state.Players[i];
                if (p.Team != team || p.IsGoalkeeper || p.Action != PlayerAction.None) continue;
                Fixed d = (p.Position - state.Ball.Position).SqrMagnitude;
                if (best < 0 || d < bestSq) { best = i; bestSq = d; }
            }
            return best >= 0 && PitchRules.ControllerOf(state, best) < 0 ? best : -1;
        }

        /// <summary>يجري لمكان الكرة المتوقع (يسبقها شوي بدل ما يلاحقها من ورا).</summary>
        private static FixedVector2 Intercept(MatchState state, MatchConfig config, int player)
        {
            var ball = state.Ball;
            Fixed dist = (ball.Position - state.Players[player].Position).Magnitude;
            Fixed t = Fixed.Min(dist / config.Movement.TurboSpeed, config.Ai.OffBall.ChaseLookahead);
            return ball.Position + ball.Velocity * t;
        }

        /// <summary>كرة حرة وأنا مو الأقرب: أرجع لمكاني في التشكيلة، والتشكيلة كلها تميل شوي مع الكرة.</summary>
        private static FixedVector2 ShapeSpot(MatchState state, MatchConfig config, int player)
        {
            var pitch = config.Pitch;
            int attack = PitchRules.AttackSign(state, state.Players[player].Team);
            FixedVector2 slot = FormationSlot(config, player);
            return new FixedVector2(
                slot.X * pitch.HalfLength * attack + state.Ball.Position.X * config.Ai.OffBall.ShapeBallFollow,
                slot.Y * pitch.HalfWidth);
        }

        /// <summary>ما فيه خصم أقرب من clearance لخط التمرير من a إلى b.</summary>
        private static bool LaneOpen(MatchState state, int team, FixedVector2 a, FixedVector2 b, Fixed clearance)
        {
            for (int j = 0; j < state.Players.Length; j++)
            {
                if (state.Players[j].Team == team) continue;
                if (DistanceToSegment(state.Players[j].Position, a, b) < clearance) return false;
            }
            return true;
        }

        /// <summary>لاعب ميدان بدون يد وما يسوي فعل، الأقرب لنقطة. -1 لو ما فيه.</summary>
        private static int NearestFreeTo(MatchState state, int team, FixedVector2 point)
        {
            int best = -1;
            Fixed bestSq = Fixed.Zero;
            for (int i = 0; i < state.Players.Length; i++)
            {
                var p = state.Players[i];
                if (p.Team != team || p.IsGoalkeeper || p.Action != PlayerAction.None || PitchRules.ControllerOf(state, i) >= 0) continue;
                Fixed d = (p.Position - point).SqrMagnitude;
                if (best < 0 || d < bestSq) { best = i; bestSq = d; }
            }
            return best;
        }

        /// <summary>وين بيكون الضوء لما يوصله (الضوء يمشي، فيسبقه بدل ما يلاحقه من ورا).</summary>
        public static FixedVector2 SpotlightIntercept(MatchState state, MatchConfig config, int player)
        {
            var s = state.Specials;
            Fixed dist = (s.SpotlightPosition - state.Players[player].Position).Magnitude;
            Fixed t = Fixed.Min(dist / config.Movement.TurboSpeed, config.Ai.OffBall.ChaseLookahead);
            return s.SpotlightPosition + s.SpotlightVelocity * t;
        }

        /// <summary>موقع الحامل، أو الكرة لو طايرة لزميل.</summary>
        private static FixedVector2 BallAnchor(MatchState state) =>
            state.Ball.CarrierIndex >= 0 ? state.Players[state.Ball.CarrierIndex].Position : state.Ball.Position;

        /// <summary>خانة اللاعب في تشكيلة البداية (نسب من نص الطول والعرض، للفريق اللي يهاجم +X).</summary>
        private static FixedVector2 FormationSlot(MatchConfig config, int player) =>
            config.Teams.KickoffFormation[player % config.Teams.PlayersPerTeam];

        private static FixedVector2 KeepOnPitch(MatchConfig config, FixedVector2 p)
        {
            Fixed m = config.Ai.OffBall.EdgeMargin;
            Fixed x = config.Pitch.HalfLength - m, y = config.Pitch.HalfWidth - m;
            return new FixedVector2(Fixed.Clamp(p.X, -x, x), Fixed.Clamp(p.Y, -y, y));
        }

        /// <summary>أقصر مسافة من نقطة لقطعة خط.</summary>
        public static Fixed DistanceToSegment(FixedVector2 p, FixedVector2 a, FixedVector2 b)
        {
            FixedVector2 ab = b - a;
            Fixed lenSq = ab.SqrMagnitude;
            if (lenSq == Fixed.Zero) return (p - a).Magnitude;
            Fixed t = Fixed.Clamp(FixedVector2.Dot(p - a, ab) / lenSq, Fixed.Zero, Fixed.One);
            return (p - (a + ab * t)).Magnitude;
        }
    }
}
