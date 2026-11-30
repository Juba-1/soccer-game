using Game.Simulation;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.Replay;
using NUnit.Framework;
using static Game.Tests.EditMode.MatchTestHelpers;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// اختبارات الدستور: نفس المدخلات = نفس المباراة 100%، والرجوع للخلف (rollback) يعطي نفس النتيجة.
    /// لو واحد منها فشل، فيه شي في المحاكاة مو حتمي أو حقل ناقص في MatchState.
    /// </summary>
    public class MatchDeterminismTests
    {
        private const int OneMinute = 60 * 60;

        private static ulong RunMatch(ulong inputSeed, int ticks)
        {
            var sim = NewSim();
            var rng = new DeterministicRandom(inputSeed);
            for (int t = 0; t < ticks; t++) sim.Step(RandomInput(ref rng));
            return sim.State.ComputeHash();
        }

        [Test]
        public void SameInputs_SameResult()
        {
            Assert.AreEqual(RunMatch(1, OneMinute), RunMatch(1, OneMinute));
        }

        [Test]
        public void DifferentInputs_DifferentResult()
        {
            Assert.AreNotEqual(RunMatch(1, OneMinute), RunMatch(2, OneMinute));
        }

        [Test]
        public void DifferentSeed_DifferentState()
        {
            var a = new MatchSimulation(MatchConfig.CreateDefault(), 1);
            var b = new MatchSimulation(MatchConfig.CreateDefault(), 2);
            Assert.AreNotEqual(a.State.ComputeHash(), b.State.ComputeHash());
        }

        [Test]
        public void Rollback_RestoreAndResimulate_GivesSameResult()
        {
            var sim = NewSim();
            var inputs = new FrameInput[2000];
            var rng = new DeterministicRandom(99);
            for (int t = 0; t < inputs.Length; t++) inputs[t] = RandomInput(ref rng);

            for (int t = 0; t < 1000; t++) sim.Step(inputs[t]);
            var snapshot = sim.State.Clone();
            for (int t = 1000; t < 2000; t++) sim.Step(inputs[t]);
            ulong expected = sim.State.ComputeHash();

            sim.Restore(snapshot);
            Assert.AreEqual(1000, sim.Tick);
            for (int t = 1000; t < 2000; t++) sim.Step(inputs[t]);

            Assert.AreEqual(expected, sim.State.ComputeHash());
        }

        [Test]
        public void Snapshot_IsIndependentOfLiveState()
        {
            var sim = NewSim();
            var snapshot = sim.State.Clone();
            ulong before = snapshot.ComputeHash();
            for (int t = 0; t < 120; t++) sim.Step(Controller0(127, 0));
            Assert.AreEqual(before, snapshot.ComputeHash(), "changing live state must not change the snapshot");
        }

        [Test]
        public void Replay_ReproducesTheMatch()
        {
            var sim = NewSim();
            var recording = new InputRecording(Seed);
            var rng = new DeterministicRandom(5);
            for (int t = 0; t < OneMinute; t++)
            {
                var input = RandomInput(ref rng);
                recording.Add(input);
                sim.Step(input);
            }

            var replayed = recording.Replay(MatchConfig.CreateDefault());
            Assert.AreEqual(OneMinute, replayed.Tick);
            Assert.AreEqual(sim.State.ComputeHash(), replayed.State.ComputeHash());
        }
    }
}
