using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;
using NUnit.Framework;
using static Game.Tests.EditMode.MatchTestHelpers;

namespace Game.Tests.EditMode
{
    public class MatchSetupTests
    {
        [Test]
        public void Kickoff_TeamsAreMirrored_AndTakerHoldsBallOnCenterSpot()
        {
            var sim = NewSim();
            var cfg = sim.Config;
            Assert.AreEqual(8, sim.State.Players.Length);
            Assert.AreEqual(MatchPhase.Kickoff, sim.State.Phase);
            for (int slot = 0; slot < cfg.Teams.PlayersPerTeam; slot++)
            {
                var home = sim.State.Players[MatchState.PlayerIndex(cfg, 0, slot)];
                var away = sim.State.Players[MatchState.PlayerIndex(cfg, 1, slot)];
                Assert.AreEqual(slot == 0, home.IsGoalkeeper);
                Assert.Less(home.Position.X, Fixed.Zero, "home starts in own half");
                if (slot != 1) Assert.AreEqual(-home.Position, away.Position, "away is the point mirror of home (fairness)");
            }
            int taker = MatchState.PlayerIndex(cfg, 0, 1);
            Assert.AreEqual(taker, sim.State.Ball.CarrierIndex);
            Assert.AreEqual(FixedVector2.Zero, sim.State.Ball.Position, "ball on the center spot");
        }

        [Test]
        public void Controllers_StartOnFirstOutfieldPlayerOfTheirTeam()
        {
            var sim = NewSim();
            Assert.AreEqual(MatchState.PlayerIndex(sim.Config, 0, 1), sim.State.ControlledPlayer[0]);
            Assert.AreEqual(MatchState.PlayerIndex(sim.Config, 1, 1), sim.State.ControlledPlayer[1]);
        }
    }

    public class PlayerMovementTests
    {
        [Test]
        public void AccelTime_IsExactWholeTicks()
        {
            var cfg = MatchConfig.CreateDefault();
            Assert.AreEqual(12, cfg.TicksFor(cfg.Movement.AccelTime), "0.2 s at 60 Hz");
            Assert.AreEqual(9, cfg.TicksFor(cfg.Movement.StopTime), "0.15 s at 60 Hz");
        }

        [Test]
        public void FullStick_ReachesRunSpeed_ExactlyOnTheAccelTick()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            var move = sim.Config.Movement;
            int ticks = sim.Config.TicksFor(move.AccelTime);

            for (int t = 0; t < ticks - 1; t++) sim.Step(Controller0(0, 127));
            Assert.Less(sim.State.Players[ControlledBy0(sim)].Velocity.Y, move.RunSpeed, "not one tick early");

            sim.Step(Controller0(0, 127));
            var p = sim.State.Players[ControlledBy0(sim)];
            Assert.AreEqual(new FixedVector2(Fixed.Zero, move.RunSpeed), p.Velocity, "not one tick late");
            Assert.AreEqual(new FixedVector2(Fixed.Zero, Fixed.One), p.Facing);
        }

        [Test]
        public void ReleasingStick_Stops_ExactlyOnTheStopTick()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            for (int t = 0; t < 30; t++) sim.Step(Controller0(0, 127));
            int stopTicks = sim.Config.TicksFor(sim.Config.Movement.StopTime);

            for (int t = 0; t < stopTicks - 1; t++) sim.Step(Controller0(0, 0));
            Assert.Greater(sim.State.Players[ControlledBy0(sim)].Velocity.Y, Fixed.Zero, "not one tick early");

            sim.Step(Controller0(0, 0));
            var p = sim.State.Players[ControlledBy0(sim)];
            Assert.AreEqual(FixedVector2.Zero, p.Velocity, "not one tick late");
            Assert.AreEqual(new FixedVector2(Fixed.Zero, Fixed.One), p.Facing, "facing stays when stick released");
        }

        [Test]
        public void Diagonal_IsNotFasterThanStraight()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            for (int t = 0; t < 60; t++) sim.Step(Controller0(127, 127));
            var speed = sim.State.Players[ControlledBy0(sim)].Velocity.Magnitude;
            Assert.LessOrEqual(speed, sim.Config.Movement.RunSpeed);
        }

        [Test]
        public void Turbo_IsFasterThanRun()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            for (int t = 0; t < 120; t++) sim.Step(Controller0(0, 127, InputButtons.Turbo));
            Assert.AreEqual(sim.Config.Movement.TurboSpeed, sim.State.Players[ControlledBy0(sim)].Velocity.Y);
        }

        [Test]
        public void OffBallMovementOff_UncontrolledOutfieldPlayersStandStill()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            var before = (PlayerState[])sim.State.Players.Clone();
            // يجري في ممر فاضي (باتجاه +Y) عشان ما يدف أحد
            for (int t = 0; t < 60; t++) sim.Step(Controller0(0, 127));
            for (int i = 0; i < before.Length; i++)
            {
                if (i == ControlledBy0(sim) || before[i].IsGoalkeeper) continue; // الحراس يتمركزون آلياً
                Assert.AreEqual(before[i].Position, sim.State.Players[i].Position, $"player {i}");
            }
        }
    }

    public class PlayerTurnTests
    {
        private static int TicksToTurn90(InputButtons buttons, bool carrying)
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            int p = ControlledBy0(sim);
            if (carrying)
            {
                sim.State.Ball.Position = sim.State.Players[p].Position;
                sim.Step(new FrameInput());
                Assert.AreEqual(p, sim.State.Ball.CarrierIndex);
            }
            var target = new FixedVector2(Fixed.One, Fixed.Zero); // من +Y إلى +X
            for (int t = 1; t <= 60; t++)
            {
                sim.Step(Controller0(127, 0, buttons));
                if (sim.State.Players[p].Facing == target) return t;
            }
            return -1;
        }

        [Test]
        public void Turn90_WithoutBall_Takes8Ticks() => Assert.AreEqual(8, TicksToTurn90(InputButtons.None, false), "720°/s = 12° per tick");

        [Test]
        public void Turn90_WithBall_Takes10Ticks() => Assert.AreEqual(10, TicksToTurn90(InputButtons.None, true), "540°/s = 9° per tick");

        [Test]
        public void Turn90_WithTurbo_IsSlower() => Assert.AreEqual(11, TicksToTurn90(InputButtons.Turbo, false), "720 × 0.7 = 8.4° per tick");

        [Test]
        public void Turning_MovesAlongFacing_NotInstantlyTowardStick()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.Step(Controller0(127, 0));
            var p = sim.State.Players[ControlledBy0(sim)];
            Assert.Greater(p.Velocity.Y, Fixed.Zero, "first tick still mostly moving along the old facing");
            Assert.Less(p.Facing.X, Fixed.One);
        }

        [Test]
        public void FullReversal_TurnsTheSameWayEveryTime()
        {
            FixedVector2 Run()
            {
                var sim = NewSim();
                SpreadPlayersApart(sim);
                for (int t = 0; t < 4; t++) sim.Step(Controller0(0, -127));
                return sim.State.Players[ControlledBy0(sim)].Facing;
            }
            var a = Run();
            Assert.AreEqual(a, Run());
            Assert.Less(a.X, Fixed.Zero, "reversal from +Y to -Y turns counter-clockwise (through -X)");
        }
    }

    public class PlayerCollisionTests
    {
        [Test]
        public void RunningIntoWall_StaysInsidePitch()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            for (int t = 0; t < 600; t++) sim.Step(Controller0(127, -127, InputButtons.Turbo));

            var cfg = sim.Config;
            var p = sim.State.Players[ControlledBy0(sim)];
            Assert.AreEqual(cfg.Pitch.HalfLength - cfg.Movement.Radius, p.Position.X);
            Assert.AreEqual(-(cfg.Pitch.HalfWidth - cfg.Movement.Radius), p.Position.Y);
            Assert.AreEqual(FixedVector2.Zero, p.Velocity, "speed into the wall is cancelled");
        }

        [Test]
        public void OverlappingPlayers_AreSeparated()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Players[0].Position = new FixedVector2(Fixed.Zero, Fixed.Zero);
            sim.State.Players[1].Position = new FixedVector2(Fixed.FromRatio(1, 10), Fixed.Zero);
            sim.Step(new FrameInput());

            Fixed dist = (sim.State.Players[1].Position - sim.State.Players[0].Position).Magnitude;
            Fixed min = sim.Config.Movement.Radius * 2;
            Assert.GreaterOrEqual(dist.Raw, (min - Fixed.FromRaw(4)).Raw);
        }

        [Test]
        public void ExactlySamePosition_IsSeparatedDeterministically()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Players[0].Position = FixedVector2.Zero;
            sim.State.Players[1].Position = FixedVector2.Zero;
            sim.Step(new FrameInput());
            Assert.Less(sim.State.Players[0].Position.X, sim.State.Players[1].Position.X);
        }
    }

    public class BallPhysicsTests
    {
        [Test]
        public void RollingBall_SlowsDownAndStops()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Ball.Velocity = new FixedVector2(Fixed.FromInt(5), Fixed.Zero);

            sim.Step(new FrameInput());
            Assert.Less(sim.State.Ball.Velocity.X, Fixed.FromInt(5));
            Assert.Greater(sim.State.Ball.Velocity.X, Fixed.Zero);

            for (int t = 0; t < 60 * 30; t++) sim.Step(new FrameInput());
            Assert.AreEqual(FixedVector2.Zero, sim.State.Ball.Velocity);
        }

        [Test]
        public void DroppedBall_BouncesLowerThenSettles()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Ball.Height = Fixed.FromInt(2);

            bool touchedGround = false;
            Fixed peakAfterBounce = Fixed.Zero;
            for (int t = 0; t < 600; t++)
            {
                sim.Step(new FrameInput());
                if (sim.State.Ball.Height == Fixed.Zero) touchedGround = true;
                else if (touchedGround) peakAfterBounce = Fixed.Max(peakAfterBounce, sim.State.Ball.Height);
            }
            Assert.IsTrue(touchedGround);
            Assert.Greater(peakAfterBounce, Fixed.Zero, "ball bounces");
            Assert.Less(peakAfterBounce, Fixed.FromInt(2), "bounce is lower than drop");
            Assert.AreEqual(Fixed.Zero, sim.State.Ball.Height, "ball settles");
            Assert.AreEqual(Fixed.Zero, sim.State.Ball.VerticalVelocity);
        }

        [Test]
        public void FastBall_NeverLeavesTheEnclosure()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Ball.Velocity = new FixedVector2(Fixed.FromInt(40), Fixed.FromInt(31));
            var cfg = sim.Config;
            Fixed lineX = cfg.Pitch.HalfLength - cfg.Ball.Radius;
            Fixed backX = cfg.Pitch.HalfLength + cfg.Pitch.GoalDepth - cfg.Ball.Radius;
            Fixed mouthY = cfg.Pitch.GoalHalfWidth - cfg.Ball.Radius;
            Fixed maxY = cfg.Pitch.HalfWidth - cfg.Ball.Radius;

            for (int t = 0; t < 1200; t++)
            {
                sim.Step(new FrameInput());
                var b = sim.State.Ball;
                if (b.IsCarried) break;
                Assert.LessOrEqual(Fixed.Abs(b.Position.Y), maxY, $"tick {t}");
                Assert.LessOrEqual(Fixed.Abs(b.Position.X), backX, $"tick {t}");
                if (Fixed.Abs(b.Position.X) > lineX)
                    Assert.LessOrEqual(Fixed.Abs(b.Position.Y), mouthY, $"past the line only inside the goal mouth (tick {t})");
            }
        }

        [Test]
        public void BallHittingEndWallBesideGoal_BouncesBack_AndStaysOutOfGoal()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Ball.Position = new FixedVector2(Fixed.FromInt(25), Fixed.FromInt(10));
            sim.State.Ball.Velocity = new FixedVector2(Fixed.FromInt(30), Fixed.Zero);
            for (int t = 0; t < 30; t++) sim.Step(new FrameInput());
            Assert.Less(sim.State.Ball.Velocity.X, Fixed.Zero, "bounced");
            Assert.AreEqual(10.0, sim.State.Ball.Position.Y.ToDouble(), 0.01, "no sideways jump into the net");
            Assert.AreEqual(MatchPhase.Playing, sim.State.Phase);
        }
    }

    public class PossessionTests
    {
        [Test]
        public void FastBall_PassingCloseToAPlayer_IsStillPickedUp_NotTunnelledThrough()
        {
            // 44 م/ث = 0.73 م بالخطوة: لو نفحص نقطة الكرة بس، ممكن تعدي لاعب على بعد 0.85 م من طريقها (مدى الالتقاط 0.9)
            for (int offset = 0; offset < 12; offset++)
            {
                var sim = NewSim();
                SpreadPlayersApart(sim);
                var p = sim.State.Players[2].Position;
                sim.State.Ball.Position = p + new FixedVector2(-Fixed.FromInt(3) - Fixed.FromRatio(offset, 20), Fixed.FromRatio(17, 20));
                sim.State.Ball.Velocity = new FixedVector2(Fixed.FromInt(44), Fixed.Zero);
                for (int t = 0; t < 12 && !sim.State.Ball.IsCarried; t++) sim.Step(new FrameInput());
                Assert.AreEqual(2, sim.State.Ball.CarrierIndex, $"start offset {offset}");
            }
        }

        [Test]
        public void BallAtFeet_IsPickedUp_AndControlMovesToCarrier()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            int target = 2; // لاعب ميدان من فريق 0 مو عليه اليد
            Assert.AreNotEqual(target, ControlledBy0(sim));
            sim.State.Ball.Position = sim.State.Players[target].Position + new FixedVector2(Fixed.FromRatio(1, 2), Fixed.Zero);

            sim.Step(new FrameInput());

            Assert.AreEqual(target, sim.State.Ball.CarrierIndex);
            Assert.AreEqual(target, ControlledBy0(sim));
        }

        [Test]
        public void HighBall_IsNotPickedUp()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Ball.Position = sim.State.Players[2].Position;
            sim.State.Ball.Height = Fixed.FromInt(2);
            sim.Step(new FrameInput());
            Assert.IsFalse(sim.State.Ball.IsCarried);
        }

        [Test]
        public void EqualDistance_LowerIndexWins()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            var mid = new FixedVector2(Fixed.FromInt(5), Fixed.FromInt(5));
            var offset = new FixedVector2(Fixed.FromRatio(1, 2), Fixed.Zero);
            sim.State.Players[2].Position = mid - offset;
            sim.State.Players[5].Position = mid + offset;
            sim.State.Ball.Position = mid;
            sim.Step(new FrameInput());
            Assert.AreEqual(2, sim.State.Ball.CarrierIndex);
        }

        [Test]
        public void CarriedBall_FollowsCarrierInFront()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            int carrier = ControlledBy0(sim);
            sim.State.Ball.Position = sim.State.Players[carrier].Position;
            sim.Step(new FrameInput());
            Assert.AreEqual(carrier, sim.State.Ball.CarrierIndex);

            for (int t = 0; t < 60; t++) sim.Step(Controller0(0, 127));

            var p = sim.State.Players[carrier];
            Assert.AreEqual(p.Position + p.Facing * sim.Config.Ball.CarryOffset, sim.State.Ball.Position);
            Assert.AreEqual(sim.Config.Movement.RunSpeed * sim.Config.Movement.CarrySpeedFactor, p.Velocity.Y, "carrier is slower");
        }
    }
}
