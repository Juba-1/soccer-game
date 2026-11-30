using Game.Simulation;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;
using Game.Simulation.Systems;
using NUnit.Framework;
using static Game.Tests.EditMode.MatchTestHelpers;

namespace Game.Tests.EditMode
{
    /// <summary>سير المباراة (GDD §2): الأهداف، البداية من الوسط، الوقت، الأشواط، الهدف الذهبي.</summary>
    public class MatchFlowTests
    {
        private static MatchSimulation ShortMatch(int halfSeconds = 2)
        {
            var cfg = MatchConfig.CreateDefault();
            cfg.Rules.HalfDuration = Fixed.FromInt(halfSeconds);
            cfg.Rules.ExtraPeriodDuration = Fixed.FromInt(1);
            return new MatchSimulation(cfg, Seed);
        }

        /// <summary>يحط الكرة رايحة لمرمى جهة side بسرعة، واللعب حر.</summary>
        private static void BallTowardGoal(MatchSimulation sim, int side, int heightMeters = 0)
        {
            SpreadPlayersApart(sim);
            sim.State.Ball.Position = new FixedVector2(Fixed.FromInt(26 * side), Fixed.Zero);
            sim.State.Ball.Velocity = new FixedVector2(Fixed.FromInt(25 * side), Fixed.Zero);
            sim.State.Ball.Height = Fixed.FromInt(heightMeters);
        }

        private static void RunUntil(MatchSimulation sim, System.Func<bool> done, int maxTicks = 2000)
        {
            for (int t = 0; t < maxTicks && !done(); t++) sim.Step(new FrameInput());
        }

        [Test]
        public void BallInGoalMouth_ScoresForTheAttackingTeam()
        {
            var sim = NewSim();
            BallTowardGoal(sim, +1);
            RunUntil(sim, () => sim.State.Phase != MatchPhase.Playing, 60);
            Assert.AreEqual(MatchPhase.GoalScored, sim.State.Phase);
            Assert.AreEqual(1, sim.State.Score[0], "team 0 attacks +X in the first half");
            Assert.AreEqual(0, sim.State.Score[1]);
        }

        [Test]
        public void BallOverTheCrossbar_BouncesBack_NoGoal()
        {
            var sim = NewSim();
            BallTowardGoal(sim, +1, heightMeters: 4);
            sim.State.Ball.VerticalVelocity = Fixed.FromInt(5); // يبقى فوق العارضة لين يوصل
            for (int t = 0; t < 30; t++) sim.Step(new FrameInput());
            Assert.AreEqual(MatchPhase.Playing, sim.State.Phase);
            Assert.AreEqual(0, sim.State.Score[0]);
            Assert.Less(sim.State.Ball.Velocity.X, Fixed.Zero);
        }

        [Test]
        public void AfterCelebration_ConcedingTeamKicksOff_FromResetPositions()
        {
            var sim = NewSim();
            BallTowardGoal(sim, +1);
            RunUntil(sim, () => sim.State.Phase == MatchPhase.GoalScored);
            int celebration = sim.Config.TicksFor(sim.Config.Rules.GoalCelebrationTime);
            for (int t = 0; t < celebration; t++)
            {
                Assert.AreEqual(MatchPhase.GoalScored, sim.State.Phase, $"celebrating, tick {t}");
                sim.Step(new FrameInput());
            }
            sim.Step(new FrameInput());
            Assert.AreEqual(MatchPhase.Kickoff, sim.State.Phase);
            int taker = MatchState.PlayerIndex(sim.Config, 1, 1);
            Assert.AreEqual(taker, sim.State.Ball.CarrierIndex, "team 1 conceded, team 1 kicks off");
            Assert.AreEqual(taker, sim.State.ControlledPlayer[1]);
        }

        [Test]
        public void Kickoff_EveryoneFrozen_ShootIgnored_PassStartsPlay()
        {
            var sim = NewSim();
            var before = (PlayerState[])sim.State.Players.Clone();
            var input = new FrameInput();
            input[0] = new PlayerInput(127, 127, InputButtons.Shoot);
            input[1] = new PlayerInput(-127, 0, InputButtons.Turbo);
            for (int t = 0; t < 30; t++) sim.Step(input);
            for (int i = 0; i < before.Length; i++)
                Assert.AreEqual(before[i].Position, sim.State.Players[i].Position, $"player {i} frozen at kickoff");
            Assert.IsTrue(sim.State.Ball.IsCarried, "shooting is not allowed at kickoff");

            for (int t = 0; t < 10 && sim.State.Ball.IsCarried; t++) sim.Step(Controller0(0, 127, t == 0 ? InputButtons.Pass : InputButtons.None));
            Assert.IsFalse(sim.State.Ball.IsCarried, "pass released");
            sim.Step(new FrameInput());
            Assert.AreEqual(MatchPhase.Playing, sim.State.Phase);
        }

        [Test]
        public void KickoffPass_WithNeutralStick_GoesToATeammate_NotForward()
        {
            var sim = NewSim();
            // العصا في النص: الوجه +X، وكل الزملاء ورا. لازم تروح لزميل مو للخصم اللي قدام
            for (int t = 0; t < 10 && sim.State.Ball.IsCarried; t++) sim.Step(Controller0(0, 0, t == 0 ? InputButtons.Pass : InputButtons.None));
            Assert.IsFalse(sim.State.Ball.IsCarried);
            int receiver = sim.State.Ball.IntendedReceiver;
            Assert.GreaterOrEqual(receiver, 0);
            Assert.AreEqual(0, sim.State.Players[receiver].Team);
            RunUntil(sim, () => sim.State.Ball.IsCarried, 180);
            Assert.AreEqual(0, sim.State.Players[sim.State.Ball.CarrierIndex].Team, "the kicking team keeps the ball");
        }

        [Test]
        public void Kickoff_AutoPassesAfterThreeSeconds()
        {
            var sim = NewSim();
            int autoTicks = sim.Config.TicksFor(sim.Config.Rules.KickoffAutoPassTime);
            for (int t = 0; t < autoTicks; t++)
            {
                sim.Step(new FrameInput());
                Assert.IsTrue(sim.State.Ball.IsCarried, $"still waiting at tick {t}");
            }
            sim.Step(new FrameInput());
            Assert.IsFalse(sim.State.Ball.IsCarried, "auto pass after 3 s");
            RunUntil(sim, () => sim.State.Ball.IsCarried, 180);
            Assert.AreEqual(MatchState.PlayerIndex(sim.Config, 0, 2), sim.State.Ball.CarrierIndex, "reaches a teammate");
        }

        [Test]
        public void Clock_RunsOnlyDuringPlay()
        {
            var sim = NewSim();
            for (int t = 0; t < 60; t++) sim.Step(new FrameInput());
            Assert.AreEqual(0, sim.State.PeriodClockTicks, "clock stopped during kickoff");
            SpreadPlayersApart(sim);
            for (int t = 0; t < 60; t++) sim.Step(new FrameInput());
            Assert.AreEqual(60, sim.State.PeriodClockTicks);
        }

        [Test]
        public void HalfTime_SwapsSides_AndOtherTeamKicksOff()
        {
            var sim = ShortMatch();
            SpreadPlayersApart(sim);
            RunUntil(sim, () => sim.State.Period == 1);
            Assert.AreEqual(MatchPhase.Kickoff, sim.State.Phase);
            Assert.AreEqual(1, sim.State.KickoffTeam);
            Assert.AreEqual(-1, PitchRules.AttackSign(sim.State, 0), "team 0 now attacks -X");
            var homeKeeper = sim.State.Players[MatchState.PlayerIndex(sim.Config, 0, 0)];
            Assert.Greater(homeKeeper.Position.X, Fixed.Zero, "home keeper moved to the +X goal");
        }

        [Test]
        public void SecondHalfGoal_CountsForTeamNowAttackingThatSide()
        {
            var sim = ShortMatch();
            SpreadPlayersApart(sim);
            RunUntil(sim, () => sim.State.Period == 1);
            BallTowardGoal(sim, -1);
            RunUntil(sim, () => sim.State.Phase == MatchPhase.GoalScored, 60);
            Assert.AreEqual(1, sim.State.Score[0], "team 0 attacks -X in the second half");
        }

        [Test]
        public void NotTiedAfterSecondHalf_FullTime()
        {
            var sim = ShortMatch();
            BallTowardGoal(sim, +1);
            RunUntil(sim, () => sim.State.Phase == MatchPhase.FullTime, 5000);
            Assert.AreEqual(MatchPhase.FullTime, sim.State.Phase);
            Assert.AreEqual(1, sim.State.Period, "ended after two halves");
        }

        [Test]
        public void TiedAfterSecondHalf_GoldenGoalEndsTheMatch()
        {
            var sim = ShortMatch();
            RunUntil(sim, () => sim.State.Period == 2, 5000);
            Assert.AreEqual(0, sim.State.Score[0] + sim.State.Score[1]);
            Assert.AreEqual(MatchPhase.Kickoff, sim.State.Phase, "extra period starts with a kickoff");

            BallTowardGoal(sim, +1);
            RunUntil(sim, () => sim.State.Phase == MatchPhase.FullTime, 400);
            Assert.AreEqual(MatchPhase.FullTime, sim.State.Phase, "golden goal ends it after the celebration");
            Assert.AreEqual(1, sim.State.Score[0]);
        }

        [Test]
        public void FullTime_FreezesEverything()
        {
            var sim = ShortMatch();
            BallTowardGoal(sim, +1);
            RunUntil(sim, () => sim.State.Phase == MatchPhase.FullTime, 5000);
            var before = sim.State.Clone();
            for (int t = 0; t < 60; t++) sim.Step(Controller0(127, 127, InputButtons.Shoot | InputButtons.Turbo));
            for (int i = 0; i < before.Players.Length; i++)
                Assert.AreEqual(before.Players[i].Position, sim.State.Players[i].Position);
            Assert.AreEqual(before.Score[0], sim.State.Score[0]);
        }
    }
}
