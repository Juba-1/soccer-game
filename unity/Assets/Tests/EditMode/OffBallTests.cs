using Game.Simulation;
using Game.Simulation.AI;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;
using NUnit.Framework;
using static Game.Tests.EditMode.MatchTestHelpers;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// حركة الزملاء اللي ما عليهم يد (GDD §10). الفريق 0: 0 حارس، 1 خلفي، 2 جناح (+Y)، 3 جناح (-Y)،
    /// ويهاجم +X في الشوط الأول. الفريق 1: 4 حارس، 5، 6، 7.
    /// </summary>
    public class OffBallTests
    {
        private static MatchSimulation Setup()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.Config.Ai.OffBallMovement = true;
            return sim;
        }

        private static void Place(MatchSimulation sim, int player, int x, int y) =>
            sim.State.Players[player].Position = new FixedVector2(Fixed.FromInt(x), Fixed.FromInt(y));

        private static void GiveBall(MatchSimulation sim, int player)
        {
            sim.State.Ball.CarrierIndex = player;
            sim.State.Ball.Position = sim.State.Players[player].Position;
        }

        private static void Run(MatchSimulation sim, int ticks)
        {
            for (int t = 0; t < ticks; t++) sim.Step(new FrameInput());
        }

        [Test]
        public void Attacking_WingRunsAheadIntoItsLane_CoverStaysBehindTheBall()
        {
            var sim = Setup();
            sim.State.ControlledPlayer[0] = 2;
            Place(sim, 2, 0, 5);
            GiveBall(sim, 2);
            for (int j = 4; j < 8; j++) Place(sim, j, -26, -14 + (j - 4) * 9); // الخصوم بعيد عن الخطوط
            Run(sim, 150);

            var s = sim.State;
            var cfg = sim.Config;
            Assert.AreEqual(2, s.Ball.CarrierIndex);
            Assert.Greater(s.Players[3].Position.X, Fixed.FromInt(5), "wing ran ahead toward the attacked goal");
            Assert.Less(s.Players[3].Position.Y, -cfg.Pitch.HalfWidth * Fixed.FromRatio(4, 10), "wing went wide into its lane");
            Assert.Less(s.Players[1].Position.X, Fixed.FromInt(-4), "cover stayed behind the ball");
        }

        [Test]
        public void Attacking_SupportSpotMovesOutOfABlockedPassingLane()
        {
            var sim = Setup();
            sim.State.ControlledPlayer[0] = 2;
            Place(sim, 2, 0, 5);
            GiveBall(sim, 2);
            for (int j = 4; j < 8; j++) Place(sim, j, -26, -14 + (j - 4) * 9);
            FixedVector2 open = OffBallPositioning.Target(sim.State, sim.Config, 3);

            // خصم في نص الخط بين الحامل ومكان الجناح
            FixedVector2 carrier = sim.State.Players[2].Position;
            sim.State.Players[6].Position = carrier + (open - carrier) * Fixed.FromRatio(1, 2);
            FixedVector2 moved = OffBallPositioning.Target(sim.State, sim.Config, 3);

            Assert.AreEqual(open.X, moved.X);
            Assert.AreNotEqual(open.Y, moved.Y, "the wing shifts sideways to reopen the lane");
            Assert.GreaterOrEqual(OffBallPositioning.DistanceToSegment(sim.State.Players[6].Position, carrier, moved), sim.Config.Ai.OffBall.LaneClearance);
        }

        [Test]
        public void Defending_EachUncontrolledPlayerMarksADifferentOpponent_GoalSide()
        {
            var sim = Setup();
            Place(sim, 5, 5, 0);
            GiveBall(sim, 5); // الفريق 1 معه الكرة
            Place(sim, 6, 8, 10);
            Place(sim, 7, 8, -10);

            var s = sim.State;
            var cfg = sim.Config;
            FixedVector2 t2 = OffBallPositioning.Target(s, cfg, 2);
            FixedVector2 t3 = OffBallPositioning.Target(s, cfg, 3);
            // كل هدف على بعد مسافة المراقبة من خصم مختلف، ومن جهة مرمانا (-X)
            int m2 = NearestOpponent(s, t2), m3 = NearestOpponent(s, t3);
            Assert.AreNotEqual(m2, m3, "two markers never take the same opponent");
            foreach (var (t, m) in new[] { (t2, m2), (t3, m3) })
            {
                Assert.AreEqual(cfg.Ai.OffBall.MarkDistance.ToFloat(), (t - s.Players[m].Position).Magnitude.ToFloat(), 0.01);
                Assert.Less(t.X, s.Players[m].Position.X, "goal side of the opponent");
            }
            Assert.AreNotEqual(5, m2, "the carrier is left to the human");
            Assert.AreNotEqual(5, m3);
        }

        private static int NearestOpponent(MatchState s, FixedVector2 p)
        {
            int best = -1;
            Fixed bestSq = Fixed.Zero;
            for (int j = 5; j < 8; j++)
            {
                Fixed d = (s.Players[j].Position - p).SqrMagnitude;
                if (best < 0 || d < bestSq) { best = j; bestSq = d; }
            }
            return best;
        }

        [Test]
        public void LooseBall_NearestUncontrolledPlayerRunsToItAndPicksItUp()
        {
            var sim = Setup();
            // اللاعب 2 (-12,-12) أقرب من 1 (عليه يد، -18,-12) ومن 3 (-6,-12)
            sim.State.Ball.Position = new FixedVector2(Fixed.FromInt(-10), Fixed.FromInt(-6));
            for (int t = 0; t < 120 && sim.State.Ball.CarrierIndex < 0; t++) sim.Step(new FrameInput());
            Assert.AreEqual(2, sim.State.Ball.CarrierIndex);
        }

        [Test]
        public void LooseBall_WhenTheControlledPlayerIsNearest_TeammatesLeaveItToTheHuman()
        {
            var sim = Setup();
            sim.State.Ball.Position = new FixedVector2(Fixed.FromInt(-18), Fixed.FromInt(-9)); // جنب اللاعب 1 (عليه يد)
            for (int i = 2; i <= 3; i++)
            {
                FixedVector2 t = OffBallPositioning.Target(sim.State, sim.Config, i);
                Assert.AreNotEqual(sim.State.Ball.Position, t, $"player {i} holds the shape instead of chasing");
            }
        }

        [Test]
        public void LooseBall_WhenTheControlledPlayerIsBusy_ANearbyTeammateGoesForIt()
        {
            var sim = Setup();
            sim.State.Ball.Position = new FixedVector2(Fixed.FromInt(-18), Fixed.FromInt(-9)); // جنب اللاعب 1 (عليه يد)
            ref var human = ref sim.State.Players[1];
            human.Action = PlayerAction.Recovery; // راجع من ضربة، ما يقدر يتحرك
            human.RecoveryEndTick = sim.State.Tick + 60;
            Assert.AreEqual(sim.State.Ball.Position, OffBallPositioning.Target(sim.State, sim.Config, 2), "the nearest free teammate chases");
        }

        [Test]
        public void WholeMatch_WithEveryoneOnAutopilot_IsDeterministic()
        {
            var config = Game.Simulation.Config.MatchConfig.CreateDefault();
            config.Rules.HalfDuration = Fixed.FromInt(30);
            var a = new MatchSimulation(config, Seed);
            var b = new MatchSimulation(config, Seed);
            for (int t = 0; t < 60 * 70; t++)
            {
                a.Step(new FrameInput());
                b.Step(new FrameInput());
            }
            Assert.AreEqual(a.State.ComputeHash(), b.State.ComputeHash());
        }
    }
}
