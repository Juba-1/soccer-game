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
    /// <summary>النقاط والكومبو والعداد والتقوية (GDD §6).</summary>
    public class ScoringTests
    {
        private static int Meter(MatchSimulation sim, int team) => sim.State.Meter[team].FloorToInt();

        [Test]
        public void Combo_MultiplierIsTwiceTheDistinctActions()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Pass);      // 10 × 2
            Assert.AreEqual(20, Meter(sim, 0));
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Deke);      // 20 × 4
            Assert.AreEqual(100, Meter(sim, 0));
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Steal);     // 20 × 6
            Assert.AreEqual(220, Meter(sim, 0));
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Knockdown); // 20 × 8
            Assert.AreEqual(380, Meter(sim, 0), "a strong 4-action combo ≈ 400 (GDD: two great team attacks ≈ a full meter)");
        }

        [Test]
        public void RepeatingTheSameAction_DoesNotRaiseTheMultiplier()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            for (int k = 0; k < 4; k++) ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Pass);
            Assert.AreEqual(80, Meter(sim, 0), "4 passes × 10 × 2");
        }

        [Test]
        public void FifthAction_StartsANewCombo()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Pass);
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Deke);
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Steal);
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Knockdown);
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Block);
            Assert.AreEqual(380 + 30, Meter(sim, 0), "5th action: 15 × 2");
            Assert.AreEqual(1, sim.State.ComboCount[0]);
        }

        [Test]
        public void ComboWindowExpires_After3Seconds()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Pass);
            for (int t = 0; t < 181; t++) sim.Step(new FrameInput());
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Deke);
            Assert.AreEqual(20 + 40, Meter(sim, 0), "deke started a new combo: 20 × 2");
        }

        [Test]
        public void Meter_IsCappedAt1000()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            for (int k = 0; k < 50; k++) ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Steal);
            Assert.AreEqual(1000, Meter(sim, 0));
        }

        [Test]
        public void CompletedPass_Scores_InRealPlay()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Ball.Position = sim.State.Players[1].Position;
            sim.Step(new FrameInput()); // اللاعب 1 يمسك الكرة
            sim.Step(Controller0(127, 0, InputButtons.Pass)); // تمريرة للاعب 2 على +X
            for (int t = 0; t < 60 && sim.State.Ball.CarrierIndex != 2; t++) sim.Step(Controller0(127, 0)); // العصا ممسوكة لين تطلع
            Assert.AreEqual(2, sim.State.Ball.CarrierIndex);
            Assert.AreEqual(20, Meter(sim, 0), "pass 10 × 2");
            Assert.AreEqual((int)ScoreKind.Pass, sim.State.LastAwardKind[0]);
        }

        [Test]
        public void OpponentGainingPossession_BreaksTheCombo()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Pass);
            sim.State.Ball.Position = sim.State.Players[5].Position; // خصم ياخذ الكرة الحرة
            sim.Step(new FrameInput());
            Assert.AreEqual(5, sim.State.Ball.CarrierIndex);
            Assert.AreEqual(0, sim.State.ComboCount[0]);
            ScoringSystem.Award(sim.State, sim.Config, 0, ScoreKind.Deke);
            Assert.AreEqual(20 + 40, Meter(sim, 0), "new combo after losing the ball");
        }

        [Test]
        public void Power_DrainsMeter150PerSecond_AndMakesPlayerFaster()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Meter[0] = Fixed.FromInt(500);
            for (int t = 0; t < 60; t++) sim.Step(Controller0(0, 127, InputButtons.Power));
            Assert.AreEqual(350, Meter(sim, 0), "150 per second");
            var p = sim.State.Players[ControlledBy0(sim)];
            Assert.IsTrue(p.Powered);
            Assert.AreEqual((sim.Config.Movement.RunSpeed * sim.Config.Scoring.PowerSpeedFactor).ToDouble(), p.Velocity.Y.ToDouble(), 0.001);
        }

        [Test]
        public void Power_StopsWhenMeterIsEmpty()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Meter[0] = Fixed.FromInt(10);
            for (int t = 0; t < 10; t++) sim.Step(Controller0(0, 0, InputButtons.Power));
            Assert.AreEqual(Fixed.Zero, sim.State.Meter[0]);
            Assert.IsFalse(sim.State.Players[ControlledBy0(sim)].Powered);
        }

        [Test]
        public void PoweredPlayer_IsNotKnockedDown()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            // المهاجم 5 (يد 1) يضرب اللاعب 1 (يد 0، مقوّى)
            sim.State.Players[1].Position = FixedVector2.Zero;
            sim.State.Players[5].Position = new FixedVector2(Fixed.FromRatio(6, 5), Fixed.Zero);
            sim.State.Players[5].Facing = new FixedVector2(-Fixed.One, Fixed.Zero);
            sim.State.Meter[0] = Fixed.FromInt(500);
            for (int t = 0; t < 10; t++)
            {
                var f = new FrameInput();
                f[0] = new PlayerInput(0, 0, InputButtons.Power);
                f[1] = new PlayerInput(0, 0, t == 0 ? InputButtons.Shoot : InputButtons.None);
                sim.Step(f);
            }
            Assert.AreNotEqual(PlayerAction.KnockedDown, sim.State.Players[1].Action);
        }

        [Test]
        public void ContactSuccess_ScoresForTheRightTeam()
        {
            // ضربة تطيّح: +40 للضارب (20 × 2)
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Players[1].Position = FixedVector2.Zero;
            sim.State.Players[1].Facing = new FixedVector2(Fixed.One, Fixed.Zero);
            sim.State.Players[5].Position = new FixedVector2(Fixed.FromRatio(6, 5), Fixed.Zero);
            sim.Step(Controller0(0, 0, InputButtons.Shoot));
            for (int t = 0; t < 8; t++) sim.Step(new FrameInput());
            Assert.AreEqual(PlayerAction.KnockedDown, sim.State.Players[5].Action);
            Assert.AreEqual(40, Meter(sim, 0));
            Assert.AreEqual(0, Meter(sim, 1));
        }

        [Test]
        public void GoalFromShot_ScoresShotOnTarget()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            sim.State.Players[1].Position = new FixedVector2(Fixed.FromInt(20), Fixed.Zero);
            sim.State.Players[1].Facing = new FixedVector2(Fixed.One, Fixed.Zero);
            sim.State.Players[4].Position = new FixedVector2(Fixed.FromInt(10), Fixed.FromInt(15)); // الحارس بعيد
            sim.State.Ball.Position = sim.State.Players[1].Position;
            sim.Step(new FrameInput());
            sim.Step(Controller0(0, 0, InputButtons.Shoot));
            for (int t = 0; t < 120 && sim.State.Phase == MatchPhase.Playing; t++) sim.Step(new FrameInput());
            Assert.AreEqual(1, sim.State.Score[0]);
            Assert.AreEqual(20, Meter(sim, 0), "shot on target 10 × 2");
        }
    }
}
