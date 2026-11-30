using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// الضوء (GDD §7، D-048): بعد فترة من هجوم الفريق في نص الخصم، ينزل ضوء بشعاره على أرض نص الخصم
    /// ويمشي عليها. حامل الكرة من نفس الفريق يدخله ويضغط تسديد = تسديدة الضوء (KickSystem).
    ///
    /// - المكان والاتجاه من مولد المباراة (حتمي: نفس البذرة = نفس الضوء).
    /// - الوقت ينحسب بس وفريقك ماسك الكرة في نص الخصم، فالفريق اللي يهاجم أكثر ياخذ أضواء أكثر (بجهده، مو بالحظ).
    /// - يختفي لما يخلص وقته، أو الخصم ياخذ الكرة، أو يتوقف اللعب.
    /// </summary>
    public static class SpotlightSystem
    {
        public static void Step(MatchState state, MatchConfig config)
        {
            ref SpecialsState s = ref state.Specials;
            if (!PitchRules.IsLive(state))
            {
                s.SpotlightTeam = SpecialsState.NoTeam;
                return;
            }

            int carrier = state.Ball.CarrierIndex;
            int owner = carrier >= 0 ? state.Players[carrier].Team : SpecialsState.NoTeam;

            if (s.SpotlightActive)
            {
                bool expired = state.Tick >= s.SpotlightEndTick;
                bool lostBall = owner != SpecialsState.NoTeam && owner != s.SpotlightTeam;
                if (expired || lostBall) { s.SpotlightTeam = SpecialsState.NoTeam; return; }
                Move(state, config);
                return;
            }

            if (owner == SpecialsState.NoTeam) return;
            if (state.Players[carrier].Position.X * PitchRules.AttackSign(state, owner) <= Fixed.Zero) return; // مو في نص الخصم

            if (state.SpotlightThreshold[owner] == 0) state.SpotlightThreshold[owner] = DrawThreshold(state, config);
            if (++state.SpotlightProgress[owner] < state.SpotlightThreshold[owner]) return;

            state.SpotlightProgress[owner] = 0;
            state.SpotlightThreshold[owner] = DrawThreshold(state, config);
            Spawn(state, config, owner);
        }

        /// <summary>اللاعب داخل ضوء فريقه؟</summary>
        public static bool IsInside(MatchState state, MatchConfig config, int player)
        {
            var s = state.Specials;
            if (!s.SpotlightActive || state.Players[player].Team != s.SpotlightTeam) return false;
            Fixed r = config.Specials.SpotlightRadius;
            return (state.Players[player].Position - s.SpotlightPosition).SqrMagnitude <= r * r;
        }

        /// <summary>الضوء انستخدم (طلعت تسديدته).</summary>
        public static void Consume(MatchState state) => state.Specials.SpotlightTeam = SpecialsState.NoTeam;

        private static int DrawThreshold(MatchState state, MatchConfig config)
        {
            var sp = config.Specials;
            int min = config.TicksFor(sp.SpotlightMinAttackTime);
            int max = config.TicksFor(sp.SpotlightMaxAttackTime);
            return state.Rng.NextInt(min, max + 1);
        }

        private static void Spawn(MatchState state, MatchConfig config, int team)
        {
            var sp = config.Specials;
            ref SpecialsState s = ref state.Specials;
            GetBounds(state, config, team, out Fixed minX, out Fixed maxX, out Fixed maxY);
            Fixed x = minX + (maxX - minX) * state.Rng.NextFixed01();
            Fixed y = -maxY + maxY * 2 * state.Rng.NextFixed01();
            Fixed angle = FixedMath.TwoPi * state.Rng.NextFixed01();
            s.SpotlightTeam = team;
            s.SpotlightPosition = new FixedVector2(x, y);
            s.SpotlightVelocity = new FixedVector2(FixedMath.Cos(angle), FixedMath.Sin(angle)) * sp.SpotlightSpeed;
            s.SpotlightEndTick = state.Tick + config.TicksFor(sp.SpotlightLifetime);
        }

        /// <summary>يمشي بخط مستقيم ويرتد من حدود منطقته (نص الخصم، بعيد عن الجدران وخط المرمى).</summary>
        private static void Move(MatchState state, MatchConfig config)
        {
            ref SpecialsState s = ref state.Specials;
            GetBounds(state, config, s.SpotlightTeam, out Fixed minX, out Fixed maxX, out Fixed maxY);
            FixedVector2 p = s.SpotlightPosition + s.SpotlightVelocity * config.DeltaTime;
            Fixed vx = s.SpotlightVelocity.X, vy = s.SpotlightVelocity.Y;
            Fixed x = p.X, y = p.Y;
            if (x < minX) { x = minX + (minX - x); vx = Fixed.Abs(vx); }
            else if (x > maxX) { x = maxX - (x - maxX); vx = -Fixed.Abs(vx); }
            if (y < -maxY) { y = -maxY + (-maxY - y); vy = Fixed.Abs(vy); }
            else if (y > maxY) { y = maxY - (y - maxY); vy = -Fixed.Abs(vy); }
            s.SpotlightPosition = new FixedVector2(x, y);
            s.SpotlightVelocity = new FixedVector2(vx, vy);
        }

        /// <summary>منطقة الضوء في نص الخصم: مدى التسديد قدام المرمى، مو جنب القائم ولا من بعيد ولا لاصق بالجدار.</summary>
        private static void GetBounds(MatchState state, MatchConfig config, int team, out Fixed minX, out Fixed maxX, out Fixed maxY)
        {
            var sp = config.Specials;
            int attack = PitchRules.AttackSign(state, team);
            Fixed near = config.Pitch.HalfLength - sp.SpotlightMaxDistance; // أقرب للنص
            Fixed far = config.Pitch.HalfLength - sp.SpotlightGoalLineGap;  // أقرب للمرمى
            minX = attack > 0 ? near : -far;
            maxX = attack > 0 ? far : -near;
            maxY = Fixed.Min(sp.SpotlightMaxLateral, config.Pitch.HalfWidth - sp.SpotlightRadius);
        }
    }
}
