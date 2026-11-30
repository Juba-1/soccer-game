using Game.Simulation;
using Game.Simulation.Core;
using Game.Simulation.Input;
using NUnit.Framework;
using static Game.Tests.EditMode.MatchTestHelpers;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// التبديل. فريق 0: حارس 0، ولاعبين 1 و2 و3. اليد 0 على اللاعب 1.
    /// </summary>
    public class SwitchTests
    {
        private static MatchSimulation Setup(FixedVector2 ball, FixedVector2 p1, FixedVector2 p2, FixedVector2 p3)
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Players[1].Position = p1;
            sim.State.Players[2].Position = p2;
            sim.State.Players[3].Position = p3;
            sim.State.Ball.Position = ball;
            return sim;
        }

        private static FixedVector2 V(int x, int y) => new FixedVector2(Fixed.FromInt(x), Fixed.FromInt(y));

        [Test]
        public void SmartSwitch_PicksTeammateNearestTheBall()
        {
            var sim = Setup(V(10, 10), V(-20, 0), V(8, 8), V(-5, -10));
            sim.Step(Controller0(0, 0, InputButtons.Pass));
            Assert.AreEqual(2, ControlledBy0(sim));
        }

        [Test]
        public void SmartSwitch_PrefersGoalSidePlayer_WhenNearlyAsClose()
        {
            // الكرة في (0,0). اللاعب 2 أقرب بمتر بس قدام الكرة؛ اللاعب 3 ورا الكرة (بينها وبين مرمى فريقه في -X)
            var sim = Setup(V(0, 0), V(-25, 10), V(4, 0), V(-5, 0));
            sim.Step(Controller0(0, 0, InputButtons.Pass));
            Assert.AreEqual(3, ControlledBy0(sim));
        }

        [Test]
        public void SmartSwitch_NeverPicksGoalkeeper()
        {
            var sim = Setup(V(-27, 0), V(10, 10), V(12, 10), V(14, 10));
            sim.State.Players[0].Position = V(-28, 0); // الحارس جنب الكرة
            sim.Step(Controller0(0, 0, InputButtons.Pass));
            Assert.AreNotEqual(0, ControlledBy0(sim));
        }

        [Test]
        public void PassButton_WithBall_PassesInsteadOfSwitching()
        {
            var sim = Setup(V(0, 0), V(0, 0), V(6, 0), V(-6, 0));
            sim.Step(new FrameInput()); // اللاعب 1 يلتقط الكرة
            Assert.AreEqual(1, sim.State.Ball.CarrierIndex);
            sim.Step(Controller0(0, 0, InputButtons.Pass));
            Assert.AreEqual(1, ControlledBy0(sim), "no switch while carrying");
        }

        [Test]
        public void RightStickFlick_SwitchesToTeammateInThatDirection_OncePerFlick()
        {
            var sim = Setup(V(0, 15), V(0, 0), V(10, 0), V(-10, 0));
            var flickRight = new FrameInput();
            flickRight[0] = new PlayerInput(0, 0, 127, 0, InputButtons.None);
            sim.Step(flickRight);
            Assert.AreEqual(2, ControlledBy0(sim), "flick right → player on the right");

            sim.Step(flickRight); // العصا لسا ممسوكة: ما يبدل مرة ثانية
            Assert.AreEqual(2, ControlledBy0(sim));

            var flickLeft = new FrameInput();
            flickLeft[0] = new PlayerInput(0, 0, -127, 0, InputButtons.None);
            sim.Step(new FrameInput());
            sim.Step(flickLeft);
            Assert.AreEqual(1, ControlledBy0(sim), "flick left from player 2 → player 1 (nearest on that side)");
        }

        [Test]
        public void RightStickFlick_WithNobodyInDirection_KeepsCurrentPlayer()
        {
            var sim = Setup(V(0, 15), V(0, 0), V(10, 0), V(-10, 0));
            var flickDown = new FrameInput();
            flickDown[0] = new PlayerInput(0, 0, 0, -127, InputButtons.None);
            sim.Step(flickDown);
            Assert.AreEqual(1, ControlledBy0(sim));
        }
    }
}
