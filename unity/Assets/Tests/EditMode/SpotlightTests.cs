using Game.Simulation;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;
using Game.Simulation.Systems;
using NUnit.Framework;
using static Game.Tests.EditMode.MatchTestHelpers;

namespace Game.Tests.EditMode
{
    /// <summary>الضوء وتسديدته (GDD §7، D-048). الفريق 0 يهاجم +X في الشوط الأول، واللاعب 1 عليه اليد 0.</summary>
    public class SpotlightTests
    {
        /// <summary>اللاعب 1 ماسك الكرة في (x, 0).</summary>
        private static MatchSimulation CarrierAt(int x)
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Players[1].Position = new FixedVector2(Fixed.FromInt(x), Fixed.Zero);
            sim.State.Players[1].Facing = new FixedVector2(Fixed.One, Fixed.Zero);
            sim.State.Ball.CarrierIndex = 1;
            sim.Step(new FrameInput());
            return sim;
        }

        private static void RunUntilSpotlight(MatchSimulation sim, int maxTicks)
        {
            for (int t = 0; t < maxTicks && !sim.State.Specials.SpotlightActive; t++) sim.Step(new FrameInput());
        }

        [Test]
        public void AppearsAfterAttackingTimeInTheOpponentHalf_InThatHalf_AndMoves()
        {
            var sim = CarrierAt(5);
            int max = sim.Config.TicksFor(sim.Config.Specials.SpotlightMaxAttackTime);
            RunUntilSpotlight(sim, max + 2);
            var s = sim.State.Specials;
            Assert.IsTrue(s.SpotlightActive);
            Assert.AreEqual(0, s.SpotlightTeam);
            Assert.Greater(s.SpotlightPosition.X, Fixed.Zero, "in the opponent's half");
            Assert.LessOrEqual(s.SpotlightPosition.X, sim.Config.Pitch.HalfLength - sim.Config.Specials.SpotlightGoalLineGap);
            var before = s.SpotlightPosition;
            for (int t = 0; t < 30; t++) sim.Step(new FrameInput());
            Assert.AreNotEqual(before, sim.State.Specials.SpotlightPosition, "the spotlight sweeps across the pitch");
        }

        [Test]
        public void TimeInYourOwnHalf_DoesNotCount()
        {
            var sim = CarrierAt(-5);
            RunUntilSpotlight(sim, sim.Config.TicksFor(sim.Config.Specials.SpotlightMaxAttackTime) + 10);
            Assert.IsFalse(sim.State.Specials.SpotlightActive);
        }

        [Test]
        public void Disappears_WhenItsTimeRunsOut_OrTheOpponentsTakeTheBall()
        {
            var sim = CarrierAt(5);
            RunUntilSpotlight(sim, 2000);
            int life = sim.Config.TicksFor(sim.Config.Specials.SpotlightLifetime);
            for (int t = 0; t <= life; t++) sim.Step(new FrameInput());
            Assert.IsFalse(sim.State.Specials.SpotlightActive, "lifetime over");

            sim = CarrierAt(5);
            RunUntilSpotlight(sim, 2000);
            PossessionSystem.TakeBall(sim.State, sim.Config, 6); // الخصم ياخذها
            sim.Step(new FrameInput());
            Assert.IsFalse(sim.State.Specials.SpotlightActive, "opponents took the ball");
        }

        private static MatchSimulation CarrierInsideSpotlight()
        {
            var sim = CarrierAt(5);
            RunUntilSpotlight(sim, 2000);
            ref var s = ref sim.State.Specials;
            s.SpotlightVelocity = FixedVector2.Zero;
            sim.State.Players[1].Position = s.SpotlightPosition;
            sim.Step(new FrameInput());
            Assert.IsTrue(SpotlightSystem.IsInside(sim.State, sim.Config, 1));
            return sim;
        }

        [Test]
        public void ShootInsideTheSpotlight_JumpsThenFiresAPowerfulSpecialShot()
        {
            var sim = CarrierInsideSpotlight();
            sim.Step(Controller0(0, 0, InputButtons.Shoot));
            Assert.AreEqual(PlayerAction.SpotlightWindup, sim.State.Players[1].Action);
            Assert.IsFalse(sim.State.Specials.SpotlightActive, "the spotlight is used up");
            int windup = sim.Config.TicksFor(sim.Config.Specials.SpotlightShotWindup);
            for (int t = 0; t < windup + 1 && sim.State.Ball.IsCarried; t++) sim.Step(new FrameInput());

            var ball = sim.State.Ball;
            Assert.IsFalse(ball.IsCarried);
            Assert.AreEqual(BallState.SpecialSpotlight, ball.SpecialShot);
            Assert.AreEqual(sim.Config.Specials.SpotlightShotSpeed.ToFloat(), ball.Velocity.Magnitude.ToFloat(), 0.05);
            Assert.Greater(ball.Velocity.X, Fixed.Zero, "toward the attacked goal");
            Assert.IsTrue(HitStopSystem.IsFrozen(sim.State), "the big moment freezes the match briefly");
        }

        [Test]
        public void ShootOutsideTheSpotlight_IsANormalShot()
        {
            var sim = CarrierInsideSpotlight();
            sim.State.Players[1].Position = sim.State.Specials.SpotlightPosition + new FixedVector2(Fixed.Zero, Fixed.FromInt(4));
            sim.Step(Controller0(0, 0, InputButtons.Shoot));
            Assert.AreEqual(PlayerAction.ShotWindup, sim.State.Players[1].Action);
            Assert.IsTrue(sim.State.Specials.SpotlightActive);
        }

        [Test]
        public void TheOtherTeamCannotUseYourSpotlight()
        {
            var sim = CarrierInsideSpotlight();
            sim.State.Players[5].Position = sim.State.Specials.SpotlightPosition;
            Assert.IsFalse(SpotlightSystem.IsInside(sim.State, sim.Config, 5));
        }
    }
}
