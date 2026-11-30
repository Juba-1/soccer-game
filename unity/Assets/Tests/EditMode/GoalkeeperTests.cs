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
    /// الحارس الآلي (GDD §8). حارس الفريق 1 (رقم 4) يدافع عن مرمى +X في الشوط الأول.
    /// </summary>
    public class GoalkeeperTests
    {
        private const int Keeper = 4;

        private static MatchSimulation WithKeeperInGoal()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Players[Keeper].Position = new FixedVector2(Fixed.FromRatio(288, 10), Fixed.Zero);
            sim.State.Players[Keeper].Facing = new FixedVector2(-Fixed.One, Fixed.Zero);
            return sim;
        }

        /// <summary>تسديدة من (x,y) لنقطة على خط المرمى +X بسرعة speed.</summary>
        private static void Shoot(MatchSimulation sim, int fromX, int fromY, Fixed targetY, int speed)
        {
            ref var ball = ref sim.State.Ball;
            ball.Position = new FixedVector2(Fixed.FromInt(fromX), Fixed.FromInt(fromY));
            var dir = (new FixedVector2(Fixed.FromInt(30), targetY) - ball.Position).Normalized;
            ball.Velocity = dir * Fixed.FromInt(speed);
            ball.LastKicker = 1;
            ball.LastKickKind = BallState.KickShot;
        }

        private static void RunUntilResolved(MatchSimulation sim, int maxTicks = 120)
        {
            for (int t = 0; t < maxTicks && sim.State.Phase == MatchPhase.Playing && !sim.State.Ball.IsCarried && sim.State.Ball.Velocity.X > Fixed.Zero; t++)
                sim.Step(new FrameInput());
        }

        [Test]
        public void Positioning_StandsBetweenBallAndGoalCenter()
        {
            var sim = WithKeeperInGoal();
            sim.State.Ball.Position = new FixedVector2(Fixed.FromInt(15), Fixed.FromInt(12));
            for (int t = 0; t < 120; t++) sim.Step(new FrameInput());
            var k = sim.State.Players[Keeper].Position;
            Assert.Greater(k.Y, Fixed.Zero, "shifts toward the ball's side");
            Assert.Less(k.X, Fixed.FromInt(30), "in front of the line");
            Assert.Greater(k.X, Fixed.FromInt(20), "stays in his box");
        }

        [Test]
        public void ShotStraightAtKeeper_IsCaught()
        {
            var sim = WithKeeperInGoal();
            Shoot(sim, 18, 0, Fixed.Zero, 26);
            RunUntilResolved(sim);
            Assert.AreEqual(Keeper, sim.State.Ball.CarrierIndex);
            Assert.AreEqual(0, sim.State.Score[0]);
        }

        [Test]
        public void CornerShot_WithFullArmor_IsSavedByADive()
        {
            var sim = WithKeeperInGoal();
            Shoot(sim, 16, 0, Fixed.FromRatio(5, 2), 26); // 2.5 م من النص
            bool dived = false;
            for (int t = 0; t < 120 && sim.State.Phase == MatchPhase.Playing && !sim.State.Ball.IsCarried && sim.State.Ball.Velocity.X > Fixed.Zero; t++)
            {
                sim.Step(new FrameInput());
                dived |= sim.State.Players[Keeper].Action == PlayerAction.GkDive;
            }
            Assert.IsTrue(dived, "keeper dived");
            Assert.AreEqual(0, sim.State.Score[0], "no goal");
        }

        [Test]
        public void ShotIntoTheTopCornerArea_BeatsTheKeeper()
        {
            var sim = WithKeeperInGoal();
            Shoot(sim, 22, 0, Fixed.FromRatio(32, 10), 36); // قريب وسريع، على طرف المرمى
            for (int t = 0; t < 120 && sim.State.Phase == MatchPhase.Playing; t++) sim.Step(new FrameInput());
            Assert.AreEqual(1, sim.State.Score[0], "a well-placed, fast shot still scores");
        }

        [Test]
        public void Reaction_StartsDiveExactlyAfterReactionTime()
        {
            var sim = WithKeeperInGoal();
            Shoot(sim, 10, 0, Fixed.FromRatio(5, 2), 20);
            int reaction = GoalkeeperSystem.ReactionTicks(sim.Config, sim.State.Players[Keeper].Armor);
            Assert.AreEqual(sim.Config.TicksFor(sim.Config.Goalkeeper.ReactionAtFullArmor), reaction, "full armor = fastest reaction");
            int alertTick = -1, diveTick = -1;
            for (int t = 0; t < 60 && diveTick < 0; t++)
            {
                sim.Step(new FrameInput());
                var k = sim.State.Players[Keeper];
                if (alertTick < 0 && k.GkAlertTick != MatchState.Never) alertTick = k.GkAlertTick;
                if (k.Action == PlayerAction.GkDive) diveTick = k.ActionStartTick;
            }
            Assert.AreEqual(reaction, diveTick - alertTick);
        }

        [Test]
        public void Dive_StopsWhereTheBallCrosses_InsteadOfOvershooting()
        {
            var sim = WithKeeperInGoal();
            sim.State.Players[Keeper].Position = new FixedVector2(Fixed.FromRatio(288, 10), -Fixed.One);
            // تسديدة من زاوية للنص: الحارس يطير شوي لفوق ولازم يوقف عند Y≈0، مو يكمل لآخر مداه
            Shoot(sim, 20, -8, Fixed.Zero, 26);
            RunUntilResolved(sim);
            Assert.AreEqual(0, sim.State.Score[0], "a shot at the middle is saved");
        }

        [Test]
        public void LowArmor_SlowerReactionAndShorterReach()
        {
            var cfg = Game.Simulation.Config.MatchConfig.CreateDefault();
            Assert.AreEqual(14, GoalkeeperSystem.ReactionTicks(cfg, Fixed.Zero), "14 frames at zero armor");
            Assert.Less(GoalkeeperSystem.ArmorFactor(cfg, Fixed.Zero), GoalkeeperSystem.ArmorFactor(cfg, cfg.Goalkeeper.ArmorMax));
        }

        [Test]
        public void ChargedShotSave_CostsArmor_ThenArmorRegenerates()
        {
            var sim = WithKeeperInGoal();
            Shoot(sim, 18, 0, Fixed.Zero, 34);
            RunUntilResolved(sim);
            Fixed after = sim.State.Players[Keeper].Armor;
            Assert.AreEqual(85.0, after.ToDouble(), 0.01, "100 - 15");
            sim.State.Ball.CarrierIndex = BallState.NoCarrier; // نبعد الكرة عشان يرتاح
            sim.State.Ball.Position = new FixedVector2(Fixed.FromInt(-20), Fixed.Zero);
            sim.State.Ball.Velocity = FixedVector2.Zero;
            for (int t = 0; t < 60; t++) sim.Step(new FrameInput());
            Assert.AreEqual(90.0, sim.State.Players[Keeper].Armor.ToDouble(), 0.1, "+5 per second");
        }

        [Test]
        public void TooFastToHold_IsParriedAwayFromGoal()
        {
            var sim = WithKeeperInGoal();
            sim.State.Players[Keeper].Armor = Fixed.Zero; // الإمساك = 28 × 0.6 = 16.8 م/ث
            Shoot(sim, 18, 0, Fixed.Zero, 26);
            RunUntilResolved(sim);
            Assert.AreNotEqual(Keeper, sim.State.Ball.CarrierIndex, "not held");
            Assert.Less(sim.State.Ball.Velocity.X, Fixed.Zero, "ball goes back out");
            Assert.AreEqual(0, sim.State.Score[0]);
        }

        [Test]
        public void KeeperOfATeamWithNoController_DistributesByItself_AfterOneSecond()
        {
            // يد وحدة بس (للفريق 0)، فحارس الفريق 1 آلي بالكامل
            var config = Game.Simulation.Config.MatchConfig.CreateDefault();
            config.Teams.ControllerCount = 1;
            config.Ai.OffBallMovement = false;
            var sim = new MatchSimulation(config, Seed);
            sim.State.Phase = MatchPhase.Playing;
            sim.State.Ball = new BallState { CarrierIndex = BallState.NoCarrier, IntendedReceiver = BallState.NoCarrier, LastKicker = BallState.NoCarrier };
            sim.State.Players[Keeper].Position = new FixedVector2(Fixed.FromRatio(288, 10), Fixed.Zero);
            sim.State.Ball.Position = sim.State.Players[Keeper].Position + new FixedVector2(-Fixed.FromRatio(1, 2), Fixed.Zero);
            sim.Step(new FrameInput());
            Assert.AreEqual(Keeper, sim.State.Ball.CarrierIndex);
            for (int t = 0; t < 58; t++) sim.Step(new FrameInput());
            Assert.AreEqual(Keeper, sim.State.Ball.CarrierIndex, "still holding before 1 s");
            for (int t = 0; t < 4; t++) sim.Step(new FrameInput());
            Assert.IsFalse(sim.State.Ball.IsCarried, "released at 1 s");
            Assert.AreEqual(1, sim.State.Players[sim.State.Ball.IntendedReceiver].Team, "to a teammate");
        }

        /// <summary>الحارس يمسك كرة بطيئة واليد 1 (فريقه) تنتقل له.</summary>
        private static MatchSimulation KeeperHoldingBall()
        {
            var sim = WithKeeperInGoal();
            sim.State.Ball.Position = sim.State.Players[Keeper].Position + new FixedVector2(-Fixed.FromRatio(1, 2), Fixed.Zero);
            sim.Step(new FrameInput());
            Assert.AreEqual(Keeper, sim.State.Ball.CarrierIndex);
            return sim;
        }

        private static FrameInput Controller1(sbyte x, sbyte y, InputButtons buttons = InputButtons.None)
        {
            var input = new FrameInput();
            input[1] = new PlayerInput(x, y, buttons);
            return input;
        }

        [Test]
        public void KeeperWithTheBall_IsControlledByThePlayer_AndCannotWalkWithIt()
        {
            var sim = KeeperHoldingBall();
            Assert.AreEqual(Keeper, sim.State.ControlledPlayer[1], "the player directs the keeper's pass (D-046)");
            var before = sim.State.Players[Keeper].Position;
            for (int t = 0; t < 30; t++) sim.Step(Controller1(-127, 0, InputButtons.Turbo));
            Assert.AreEqual(Keeper, sim.State.Ball.CarrierIndex);
            Assert.Less((sim.State.Players[Keeper].Position - before).Magnitude, Fixed.FromRatio(1, 10), "turns to aim, does not run");
        }

        [Test]
        public void KeeperPass_GoesWhereTheStickPoints_AndControlMovesToTheReceiver()
        {
            var sim = KeeperHoldingBall();
            // الزميل 7 فوق (+Y) والزميل 6 تحت: العصا لفوق تختار 7
            sim.State.Players[7].Position = new FixedVector2(Fixed.FromInt(20), Fixed.FromInt(10));
            sim.State.Players[6].Position = new FixedVector2(Fixed.FromInt(20), Fixed.FromInt(-10));
            var aim = (sim.State.Players[7].Position - sim.State.Players[Keeper].Position).Normalized;
            sbyte ax = (sbyte)(aim.X * 127).FloorToInt(), ay = (sbyte)(aim.Y * 127).FloorToInt();
            sim.Step(Controller1(ax, ay, InputButtons.Pass));
            for (int t = 0; t < 8; t++) sim.Step(Controller1(ax, ay));
            Assert.IsFalse(sim.State.Ball.IsCarried);
            Assert.AreEqual(7, sim.State.Ball.IntendedReceiver);
            Assert.AreEqual(7, sim.State.ControlledPlayer[1]);
        }

        [Test]
        public void KeeperClearance_KicksHighAndLongTowardTheStick_AndHandsControlBack()
        {
            var sim = KeeperHoldingBall();
            sim.Step(Controller1(-127, 0, InputButtons.Shoot));
            for (int t = 0; t < 12; t++) sim.Step(Controller1(-127, 0));
            var ball = sim.State.Ball;
            Assert.IsFalse(ball.IsCarried);
            Assert.Less(ball.Velocity.X, -Fixed.FromInt(15), "long clearance up the pitch (toward -X)");
            Assert.Greater(ball.Height, Fixed.Zero, "lofted");
            Assert.IsFalse(sim.State.Players[sim.State.ControlledPlayer[1]].IsGoalkeeper, "control returns to an outfield player");
        }

        [Test]
        public void KeeperHeldTooLong_PassesAutomatically()
        {
            var sim = KeeperHoldingBall();
            int limit = sim.Config.TicksFor(sim.Config.Goalkeeper.ManualHoldLimit);
            for (int t = 0; t < limit - 2; t++) sim.Step(new FrameInput());
            Assert.AreEqual(Keeper, sim.State.Ball.CarrierIndex, "the player still has time");
            for (int t = 0; t < 4; t++) sim.Step(new FrameInput());
            Assert.AreNotEqual(Keeper, sim.State.Ball.CarrierIndex, "no time wasting");
            Assert.IsFalse(sim.State.Players[sim.State.ControlledPlayer[1]].IsGoalkeeper);
        }

        [Test]
        public void KeeperHoldingBall_IsProtectedFromHits()
        {
            var sim = WithKeeperInGoal();
            Shoot(sim, 18, 0, Fixed.Zero, 20);
            RunUntilResolved(sim);
            Assert.AreEqual(Keeper, sim.State.Ball.CarrierIndex);
            ref var attacker = ref sim.State.Players[1];
            attacker.Position = sim.State.Players[Keeper].Position + new FixedVector2(-Fixed.FromRatio(6, 5), Fixed.Zero);
            attacker.Facing = new FixedVector2(Fixed.One, Fixed.Zero);
            sim.Step(Controller0(0, 0, InputButtons.Shoot));
            for (int t = 0; t < 8; t++) sim.Step(new FrameInput());
            Assert.AreNotEqual(PlayerAction.KnockedDown, sim.State.Players[Keeper].Action);
        }

        [Test]
        public void BothKeepersFollowTheSameRules()
        {
            // نفس التسديدة معكوسة على الجهة الثانية = نفس النتيجة للحارس الثاني (عدالة)
            var a = WithKeeperInGoal();
            Shoot(a, 16, 0, Fixed.FromRatio(5, 2), 26);
            RunUntilResolved(a);

            var b = NewSim();
            SpreadPlayersApart(b);
            b.State.Players[0].Position = new FixedVector2(-Fixed.FromRatio(288, 10), Fixed.Zero);
            ref var ball = ref b.State.Ball;
            ball.Position = new FixedVector2(-Fixed.FromInt(16), Fixed.Zero);
            ball.Velocity = (new FixedVector2(-Fixed.FromInt(30), -Fixed.FromRatio(5, 2)) - ball.Position).Normalized * Fixed.FromInt(26);
            ball.LastKicker = 5;
            ball.LastKickKind = BallState.KickShot;
            for (int t = 0; t < 120 && b.State.Phase == MatchPhase.Playing && !b.State.Ball.IsCarried && b.State.Ball.Velocity.X < Fixed.Zero; t++) b.Step(new FrameInput());

            Assert.AreEqual(a.State.Score[0], b.State.Score[1]);
            Assert.AreEqual(a.State.Ball.CarrierIndex == Keeper, b.State.Ball.CarrierIndex == 0);
        }
    }
}
