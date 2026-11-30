using Game.Simulation;
using Game.Simulation.AI;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// خصم الكمبيوتر (GDD §10). يلعب بيد تحكم مثل الإنسان، فالاختبار يشغل مباريات كاملة ويقيس النتيجة.
    /// "بوت يلعب مباراة كاملة بدون أخطاء" شرط قبل أي نسخة تجريبية (CLAUDE.md).
    /// </summary>
    public class CpuTests
    {
        private static MatchConfig ShortMatchConfig()
        {
            var config = MatchConfig.CreateDefault();
            config.Rules.HalfDuration = Fixed.FromInt(60);
            return config;
        }

        /// <summary>يلعب مباراة كاملة. cpu1 = null يعني اليد الثانية ما تلمس شي.</summary>
        private static MatchState Play(MatchConfig config, ulong seed, CpuController cpu0, CpuController cpu1)
        {
            var sim = new MatchSimulation(config, seed);
            for (int t = 0; t < 60 * 60 * 10 && sim.State.Phase != MatchPhase.FullTime; t++)
            {
                var input = new FrameInput();
                input[0] = cpu0.Decide(sim.State);
                if (cpu1 != null) input[1] = cpu1.Decide(sim.State);
                sim.Step(input);
            }
            Assert.AreEqual(MatchPhase.FullTime, sim.State.Phase, "the match finished");
            return sim.State;
        }

        [Test]
        public void AgainstAnIdleOpponent_AttacksAndScores()
        {
            var config = ShortMatchConfig();
            var end = Play(config, 11, new CpuController(config, 0, CpuLevel.Normal, 1), null);
            Assert.GreaterOrEqual(end.Score[0], 2);
            Assert.AreEqual(0, end.Score[1]);
        }

        [Test]
        public void CpuVsCpu_FullMatch_FinishesWithGoals_AndIsDeterministic()
        {
            var config = ShortMatchConfig();
            MatchState RunOnce() => Play(config, 21,
                new CpuController(config, 0, CpuLevel.Normal, 5),
                new CpuController(config, 1, CpuLevel.Normal, 6));
            var a = RunOnce();
            var b = RunOnce();
            Assert.Greater(a.Score[0] + a.Score[1], 0, "somebody scored");
            Assert.AreEqual(a.ComputeHash(), b.ComputeHash(), "same seeds, same match");
        }

        [Test]
        public void HigherDifficulty_BeatsLowerDifficulty_WithoutExtraStats()
        {
            // نفس الفرق ونفس السرعات: الفرق بس في رد الفعل ودقة القرار والتنفيذ
            var config = ShortMatchConfig();
            int expertWins = 0;
            const int matches = 6;
            for (int m = 0; m < matches; m++)
            {
                // نبدل الجهات: الخبير يلعب مرة باليد 0 ومرة باليد 1
                bool expertFirst = m % 2 == 0;
                var expert = new CpuController(config, expertFirst ? 0 : 1, CpuLevel.Expert, (ulong)(100 + m));
                var easy = new CpuController(config, expertFirst ? 1 : 0, CpuLevel.Easy, (ulong)(200 + m));
                var end = Play(config, (ulong)(300 + m), expertFirst ? expert : easy, expertFirst ? easy : expert);
                int expertTeam = expertFirst ? 0 : 1;
                if (end.Score[expertTeam] > end.Score[1 - expertTeam]) expertWins++;
            }
            Assert.GreaterOrEqual(expertWins, matches - 1);
        }
    }
}
