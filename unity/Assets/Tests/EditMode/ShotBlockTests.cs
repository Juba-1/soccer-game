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
    /// صد التسديدة بالجسم (D-071): التسديدة السريعة ترتد من لاعب الميدان اللي في طريقها، ما تلتصق في رجله.
    /// التمريرات والكرات البطيئة تنمسك عادي.
    /// </summary>
    public class ShotBlockTests
    {
        private const int Blocker = 5; // لاعب الفريق 1

        /// <summary>كرة على الأرض جاية على اللاعب 5 من مسافة 3 م بسرعة speed.</summary>
        private static MatchSimulation Incoming(Fixed speed, int kickKind, int special = BallState.SpecialNone)
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Players[Blocker].Position = new FixedVector2(Fixed.FromInt(5), Fixed.Zero);
            sim.State.ControlledPlayer[1] = 6; // اللي يصد بدون يد (ما يحجز لمسة أولى)
            sim.State.Ball = new BallState
            {
                Position = new FixedVector2(Fixed.FromInt(2), Fixed.Zero),
                Velocity = new FixedVector2(speed, Fixed.Zero),
                CarrierIndex = BallState.NoCarrier,
                IntendedReceiver = BallState.NoCarrier,
                LastKicker = 1,
                LastKickKind = kickKind,
                SpecialShot = special,
            };
            return sim;
        }

        private static void StepUntilNear(MatchSimulation sim, int maxTicks = 20)
        {
            for (int t = 0; t < maxTicks; t++)
            {
                sim.Step(new FrameInput());
                if (sim.State.Ball.Velocity.X < Fixed.Zero || sim.State.Ball.IsCarried) return;
            }
        }

        [Test]
        public void FastShot_RicochetsOffFieldPlayer_AndBallStaysLoose()
        {
            var sim = Incoming(Fixed.FromInt(26), BallState.KickShot);
            int meterBefore = sim.State.Meter[1].FloorToInt();
            StepUntilNear(sim);
            var ball = sim.State.Ball;
            Assert.IsFalse(ball.IsCarried, "a rocket does not stick to the defender's foot");
            Assert.Less(ball.Velocity.X, Fixed.Zero, "bounces back toward the shooter");
            Assert.Less(ball.Velocity.Magnitude, Fixed.FromInt(12), "and loses most of its speed");
            Assert.Greater(ball.VerticalVelocity, Fixed.Zero, "pops up a little");
            Assert.AreEqual(BallState.KickNone, ball.LastKickKind, "no longer a shot");
            Assert.Greater(sim.State.Meter[1].FloorToInt(), meterBefore, "the block earns points");
            Assert.IsTrue(HitStopSystem.IsFrozen(sim.State), "short hit-stop on the block");
            Assert.AreNotEqual(PlayerAction.KnockedDown, sim.State.Players[Blocker].Action, "a normal shot does not knock him down");
        }

        [Test]
        public void Blocker_CannotGrabTheRebound_RightAway()
        {
            var sim = Incoming(Fixed.FromInt(26), BallState.KickShot);
            StepUntilNear(sim);
            sim.State.Ball.Velocity = FixedVector2.Zero; // الكرة تبقى عند رجله
            sim.State.Ball.Position = sim.State.Players[Blocker].Position + new FixedVector2(Fixed.FromRatio(1, 2), Fixed.Zero);
            sim.State.Ball.Height = Fixed.Zero;
            sim.State.Ball.VerticalVelocity = Fixed.Zero;
            int lockTicks = sim.Config.TicksFor(sim.Config.Contact.ShotBlockPickupLock);
            for (int t = 0; t < lockTicks - 2; t++) sim.Step(new FrameInput());
            Assert.IsFalse(sim.State.Ball.IsCarried, "loose for a moment: anyone can fight for it");
            for (int t = 0; t < 10; t++) sim.Step(new FrameInput());
            Assert.AreEqual(Blocker, sim.State.Ball.CarrierIndex, "then he can pick it up");
        }

        [Test]
        public void Pass_IsTrappedNormally()
        {
            var sim = Incoming(Fixed.FromInt(20), BallState.KickPass);
            StepUntilNear(sim);
            Assert.AreEqual(Blocker, sim.State.Ball.CarrierIndex, "an intercepted pass is controlled");
        }

        [Test]
        public void SlowShot_IsTrappedNormally()
        {
            var sim = Incoming(Fixed.FromInt(12), BallState.KickShot);
            StepUntilNear(sim);
            Assert.AreEqual(Blocker, sim.State.Ball.CarrierIndex, "a dying shot is just collected");
        }

        [Test]
        public void SpecialShot_KnocksTheBlockerDown()
        {
            var sim = Incoming(Fixed.FromInt(40), BallState.KickShot, BallState.SpecialKiller);
            StepUntilNear(sim);
            Assert.IsFalse(sim.State.Ball.IsCarried);
            Assert.AreEqual(PlayerAction.KnockedDown, sim.State.Players[Blocker].Action, "took the super shot in the body");
            Assert.AreEqual(BallState.SpecialNone, sim.State.Ball.SpecialShot);
        }

        [Test]
        public void ControlledPlayerWithQueuedOneTouch_HitsTheBallFirstTime()
        {
            var sim = Incoming(Fixed.FromInt(26), BallState.KickShot);
            sim.State.ControlledPlayer[1] = Blocker;
            sim.State.Players[Blocker].QueuedKick = InputButtons.Shoot;
            StepUntilNear(sim);
            Assert.AreEqual(Blocker, sim.State.Ball.CarrierIndex, "a queued one-touch takes the ball (and fires next frame)");
        }

        [Test]
        public void Goalkeeper_StillSavesNormally()
        {
            var sim = Incoming(Fixed.FromInt(26), BallState.KickShot);
            Assert.IsFalse(PossessionSystem.DeflectsShot(sim.State, sim.Config, 4), "goalkeepers catch or parry under their own rules");
        }
    }
}
