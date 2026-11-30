using Game.Simulation;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;
using Game.Simulation.Systems;
using NUnit.Framework;
using static Game.Tests.EditMode.MatchTestHelpers;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// الضربة القاتلة (GDD §7، D-050). الفريق 0 يهاجم +X. اللاعب 1 ماسك الكرة في (0,0) والزميل 2 قدامه في (8,0).
    /// </summary>
    public class KillerKickTests
    {
        private static MatchSimulation Setup(bool fullMeter = true)
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Players[1].Position = FixedVector2.Zero;
            sim.State.Players[1].Facing = new FixedVector2(Fixed.One, Fixed.Zero);
            sim.State.Players[2].Position = new FixedVector2(Fixed.FromInt(8), Fixed.Zero);
            sim.State.Ball.CarrierIndex = 1;
            if (fullMeter) sim.State.Meter[0] = sim.Config.Scoring.MeterMax;
            sim.Step(new FrameInput());
            return sim;
        }

        private static void Launch(MatchSimulation sim)
        {
            sim.Step(Controller0(127, 0, InputButtons.Turbo | InputButtons.Pass));
            sim.Step(Controller0(0, 0));
        }

        /// <summary>المستلم يوقف في الدائرة، وننتظر لين الكرة تنزل لارتفاع معين.</summary>
        private static void WaitInCircleUntilBallBelow(MatchSimulation sim, Fixed height)
        {
            sim.State.Players[2].Position = sim.State.Specials.KillerSpot;
            sim.State.Players[2].Velocity = FixedVector2.Zero;
            for (int t = 0; t < 200; t++)
            {
                var b = sim.State.Ball;
                if (b.VerticalVelocity < Fixed.Zero && b.Height <= height) return;
                sim.Step(new FrameInput());
            }
            Assert.Fail("the ball never came down");
        }

        [Test]
        public void FullMeter_TurboPlusPass_LobsToTheMate_HalfTheMeter_ControlMoves()
        {
            var sim = Setup();
            Launch(sim);
            var s = sim.State.Specials;
            Assert.IsTrue(s.KillerActive);
            Assert.AreEqual(2, s.KillerReceiver);
            Assert.AreEqual(2, sim.State.ControlledPlayer[0]);
            Assert.Greater(s.KillerSpot.X, sim.State.Players[2].Position.X, "the circle lands ahead of the mate, toward goal");
            Assert.AreEqual((sim.Config.Scoring.MeterMax / 2).ToFloat(), sim.State.Meter[0].ToFloat(), 0.01);
            Assert.Greater(sim.State.Ball.VerticalVelocity, Fixed.Zero, "the ball goes up high");
        }

        [Test]
        public void WithoutAFullMeter_TurboPlusPass_IsAnOrdinaryPass()
        {
            var sim = Setup(fullMeter: false);
            Launch(sim);
            Assert.IsFalse(sim.State.Specials.KillerActive);
        }

        [Test]
        public void ShootInTheCircleDuringTheLightWindow_FiresTheKillerKick()
        {
            var sim = Setup();
            Launch(sim);
            WaitInCircleUntilBallBelow(sim, sim.Config.Specials.KillerVolleyHeight);
            Assert.IsTrue(KillerKickSystem.InTimingWindow(sim.State, sim.Config));
            sim.Step(Controller0(0, 127, InputButtons.Shoot));

            var ball = sim.State.Ball;
            Assert.AreEqual(BallState.SpecialKiller, ball.SpecialShot);
            Assert.AreEqual(sim.Config.Specials.KillerShotSpeed.ToFloat(), ball.Velocity.Magnitude.ToFloat(), 0.05);
            Assert.Greater(ball.Velocity.X, Fixed.Zero);
            Assert.AreEqual(0f, sim.State.Meter[0].ToFloat(), 0.01, "the second half is spent");
            Assert.IsFalse(sim.State.Specials.KillerActive);
            Assert.IsTrue(HitStopSystem.IsFrozen(sim.State));
        }

        [Test]
        public void ShootTooEarly_NoKillerKick_NoBodyHit_AndTheSecondHalfStays()
        {
            var sim = Setup();
            Launch(sim);
            WaitInCircleUntilBallBelow(sim, Fixed.FromInt(6)); // الكرة لسا عالية: العمود ما ظهر، والضغطة تنتهي قبله
            sim.Step(Controller0(0, 0, InputButtons.Shoot));
            Assert.AreNotEqual(PlayerAction.Hit, sim.State.Players[2].Action, "the press belongs to the killer kick");
            for (int t = 0; t < 40; t++) sim.Step(new FrameInput());
            Assert.AreNotEqual(BallState.SpecialKiller, sim.State.Ball.SpecialShot);
            Assert.GreaterOrEqual(sim.State.Meter[0], sim.Config.Scoring.MeterMax / 2, "the second half stays in the meter");
        }

        [Test]
        public void ADefenderReachingTheCircleFirst_CutsIt()
        {
            var sim = Setup();
            Launch(sim);
            sim.State.Players[6].Position = sim.State.Specials.KillerSpot;
            sim.Step(new FrameInput());
            Assert.IsFalse(sim.State.Specials.KillerActive);
        }
    }
}
