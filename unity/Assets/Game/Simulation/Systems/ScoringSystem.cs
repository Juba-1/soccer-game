using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// النقاط والكومبو (GDD §6، D-008). الأنظمة الثانية تبلغ عن الأفعال الناجحة عن طريق Award،
    /// وهذا النظام يحسب المضاعف ويعبي عداد الفريق.
    ///
    /// الكومبو: أفعال ناجحة متتالية لنفس الفريق، كل واحد خلال ComboWindow من اللي قبله، لين ComboMaxActions.
    /// نقاط الفعل = نقاطه الأساسية × (MultiplierPerDistinctAction × عدد الأنواع المختلفة في الكومبو بعد إضافته).
    /// تكرار نفس النوع ما يرفع المضاعف (يكافئ التنويع واللعب الجماعي).
    /// فقدان الكرة للخصم يقطع الكومبو.
    /// </summary>
    public static class ScoringSystem
    {
        public static void Award(MatchState state, MatchConfig config, int team, ScoreKind kind)
        {
            var sc = config.Scoring;
            int window = config.TicksFor(sc.ComboWindow);
            bool continues = state.ComboCount[team] > 0
                && state.ComboCount[team] < sc.ComboMaxActions
                && state.Tick - state.ComboLastTick[team] <= window;
            if (!continues)
            {
                state.ComboCount[team] = 0;
                state.ComboKinds[team] = 0;
            }

            state.ComboCount[team]++;
            state.ComboKinds[team] |= 1 << (int)kind;
            state.ComboLastTick[team] = state.Tick;

            int multiplier = sc.MultiplierPerDistinctAction * CountBits(state.ComboKinds[team]);
            int points = sc.PointsFor(kind) * multiplier;
            state.Meter[team] = Fixed.Min(sc.MeterMax, state.Meter[team] + Fixed.FromInt(points));

            state.LastAwardTick[team] = state.Tick;
            state.LastAwardPoints[team] = points;
            state.LastAwardKind[team] = (int)kind;
            state.LastAwardMultiplier[team] = multiplier;
        }

        /// <summary>الفريق خسر الكرة للخصم: الكومبو ينقطع.</summary>
        public static void BreakCombo(MatchState state, int team)
        {
            state.ComboCount[team] = 0;
            state.ComboKinds[team] = 0;
        }

        private static int CountBits(int v)
        {
            int n = 0;
            while (v != 0) { n += v & 1; v >>= 1; }
            return n;
        }
    }
}
