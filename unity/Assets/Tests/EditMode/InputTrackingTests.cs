using Game.Simulation.Input;
using Game.Simulation.Systems;
using NUnit.Framework;
using static Game.Tests.EditMode.MatchTestHelpers;

namespace Game.Tests.EditMode
{
    public class InputTrackingTests
    {
        [Test]
        public void BufferedPress_LastsExactlySixTicks()
        {
            var sim = NewSim();
            sim.State.Phase = Game.Simulation.State.MatchPhase.FullTime; // ما فيه نظام يستهلك الضغطات: نختبر الذاكرة بس
            Assert.AreEqual(6, sim.Config.TicksFor(sim.Config.Controls.InputBufferTime));

            sim.Step(Controller0(0, 0, InputButtons.Pass)); // انضغط في الخطوة 0
            for (int t = 1; t < 6; t++)
            {
                Assert.IsTrue(InputTrackingSystem.HasBufferedPress(sim.State, sim.Config, 0, InputButtons.Pass), $"still buffered at tick {sim.State.Tick}");
                sim.Step(Controller0(0, 0));
            }
            Assert.IsFalse(InputTrackingSystem.HasBufferedPress(sim.State, sim.Config, 0, InputButtons.Pass), "expired after 6 ticks");
        }

        [Test]
        public void ConsumedPress_IsGone()
        {
            var sim = NewSim();
            sim.State.Phase = Game.Simulation.State.MatchPhase.FullTime; // ما فيه نظام يستهلك الضغطات: نختبر الذاكرة بس
            sim.Step(Controller0(0, 0, InputButtons.Shoot));
            InputTrackingSystem.ConsumePress(sim.State, 0, InputButtons.Shoot);
            Assert.IsFalse(InputTrackingSystem.HasBufferedPress(sim.State, sim.Config, 0, InputButtons.Shoot));
        }

        [Test]
        public void HoldingButton_DoesNotCreateNewPresses_AndCountsHeldTicks()
        {
            var sim = NewSim();
            sim.State.Phase = Game.Simulation.State.MatchPhase.FullTime; // ما فيه نظام يستهلك الضغطات: نختبر الذاكرة بس
            sim.Step(Controller0(0, 0, InputButtons.Shoot));
            InputTrackingSystem.ConsumePress(sim.State, 0, InputButtons.Shoot);
            for (int t = 0; t < 9; t++) sim.Step(Controller0(0, 0, InputButtons.Shoot));
            Assert.IsFalse(InputTrackingSystem.HasBufferedPress(sim.State, sim.Config, 0, InputButtons.Shoot), "holding is not pressing again");
            // آخر خطوة اشتغلت هي 9؛ الحالة الحين على 10، والمسكة بدأت في 0
            Assert.AreEqual(11, InputTrackingSystem.HeldTicks(sim.State, 0, InputButtons.Shoot));
        }

        [Test]
        public void Release_IsRecordedOnTheTickItHappens()
        {
            var sim = NewSim();
            sim.State.Phase = Game.Simulation.State.MatchPhase.FullTime; // ما فيه نظام يستهلك الضغطات: نختبر الذاكرة بس
            sim.Step(Controller0(0, 0, InputButtons.Pass));
            sim.Step(Controller0(0, 0));
            Assert.AreEqual(1, sim.State.ReleaseTick[0]);
            Assert.AreEqual(0, InputTrackingSystem.HeldTicks(sim.State, 0, InputButtons.Pass));
        }
    }
}
