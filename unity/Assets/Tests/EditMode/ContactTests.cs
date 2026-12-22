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
    /// الاحتكاك والمثلث (GDD §5). المهاجم = اللاعب 1 (يد 0) في (0,0) يطالع +X.
    /// المدافع = اللاعب 5 (يد 1) قدامه يطالع -X، وماسك الكرة.
    /// </summary>
    public class ContactTests
    {
        private const int Attacker = 1;
        private const int Defender = 5;

        private static MatchSimulation Duel(Fixed distance, bool defenderHasBall = true)
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            ref var a = ref sim.State.Players[Attacker];
            a.Position = FixedVector2.Zero;
            a.Facing = new FixedVector2(Fixed.One, Fixed.Zero);
            ref var d = ref sim.State.Players[Defender];
            d.Position = new FixedVector2(distance, Fixed.Zero);
            d.Facing = new FixedVector2(-Fixed.One, Fixed.Zero);
            if (defenderHasBall)
            {
                sim.State.Ball.CarrierIndex = Defender;
                BallPhysicsSystem.FollowCarrier(sim.State, sim.Config);
            }
            return sim;
        }

        private static FrameInput Both(InputButtons attacker, InputButtons defender)
        {
            var f = new FrameInput();
            f[0] = new PlayerInput(0, 0, attacker);
            f[1] = new PlayerInput(0, 0, defender);
            return f;
        }

        private static void Idle(MatchSimulation sim, int ticks)
        {
            for (int t = 0; t < ticks; t++) sim.Step(new FrameInput());
        }

        private static PlayerAction ActionOf(MatchSimulation sim, int p) => sim.State.Players[p].Action;

        // ---------- الضربة ----------

        [Test]
        public void Hit_LandsOnFrame9_KnocksDownAndPopsBall_WithHitStop()
        {
            var sim = Duel(Fixed.FromRatio(6, 5));
            sim.Step(Both(InputButtons.Shoot, InputButtons.None)); // إطار 1
            for (int f = 2; f <= 8; f++)
            {
                Assert.AreNotEqual(PlayerAction.KnockedDown, ActionOf(sim, Defender), $"startup frame {f - 1}");
                sim.Step(new FrameInput());
            }
            Assert.AreNotEqual(PlayerAction.KnockedDown, ActionOf(sim, Defender), "still startup after frame 8");
            sim.Step(new FrameInput()); // إطار 9 = أول فعّال (D-072: تجهيز 8)
            Assert.AreEqual(PlayerAction.KnockedDown, ActionOf(sim, Defender));
            Assert.IsFalse(sim.State.Ball.IsCarried, "ball knocked loose (always, D-028), and the hitter can't grab it mid-hit");
            Assert.IsTrue(HitStopSystem.IsFrozen(sim.State), "hit-stop starts");

            var ballBefore = sim.State.Ball.Position;
            Idle(sim, sim.Config.TicksFor(sim.Config.Contact.HitStopOnHit));
            Assert.AreEqual(ballBefore, sim.State.Ball.Position, "everything frozen during hit-stop");
            Assert.IsFalse(HitStopSystem.IsFrozen(sim.State));
        }

        [Test]
        public void Hit_Whiff_HasFullFrameData_8_4_28()
        {
            // الضربة اللي طاشت: رجوعها 28 بدل 18 (D-072)
            var sim = Duel(Fixed.FromInt(10)); // بعيد
            sim.Step(Both(InputButtons.Shoot, InputButtons.None));
            for (int f = 2; f <= 40; f++)
            {
                Assert.AreEqual(PlayerAction.Hit, ActionOf(sim, Attacker), $"frame {f - 1}");
                sim.Step(new FrameInput());
            }
            Assert.AreEqual(PlayerAction.Hit, ActionOf(sim, Attacker), "frame 40 = last recovery frame");
            sim.Step(new FrameInput());
            Assert.AreEqual(PlayerAction.None, ActionOf(sim, Attacker), "free on frame 41");
        }

        [Test]
        public void GetUp_HasGuard_SoAHitTimedOnWakeUpCannotReKnock()
        {
            var sim = Duel(Fixed.FromRatio(6, 5), defenderHasBall: false);
            sim.State.Ball.Position = new FixedVector2(Fixed.FromInt(10), Fixed.FromInt(10));
            sim.Step(Both(InputButtons.Shoot, InputButtons.None));
            Idle(sim, 8 + sim.Config.TicksFor(sim.Config.Contact.HitStopOnHit));
            Assert.AreEqual(PlayerAction.KnockedDown, ActionOf(sim, Defender));
            // الضارب يضغط ضربة ثانية بحيث تصيب أول إطار بعد ما يقوم المدافع
            int down = sim.Config.TicksFor(sim.Config.Contact.KnockdownTime);
            while (ActionOf(sim, Attacker) != PlayerAction.None) Idle(sim, 1);
            int ticksLeftDown = down - (sim.State.Tick - sim.State.Players[Defender].ActionStartTick + 1);
            Idle(sim, ticksLeftDown + 1 - 8);
            sim.State.Players[Defender].Position = new FixedVector2(Fixed.FromRatio(6, 5), Fixed.Zero);
            sim.Step(Both(InputButtons.Shoot, InputButtons.None));
            Idle(sim, 12);
            Assert.AreNotEqual(PlayerAction.KnockedDown, ActionOf(sim, Defender), "guarded right after getting up");
            Assert.AreEqual(PlayerAction.Hit, ActionOf(sim, Attacker));
            Assert.AreEqual(sim.Config.TicksFor(sim.Config.Contact.HitWhiffRecovery), sim.State.Players[Attacker].ActionRecoveryOverride, "the hit whiffed");
        }

        [Test]
        public void Knockdown_Lasts45Frames_AfterHitStop_AndCannotPickUpBall()
        {
            var sim = Duel(Fixed.FromRatio(6, 5));
            sim.Step(Both(InputButtons.Shoot, InputButtons.None));
            Idle(sim, 8); // الضربة تصيب في الإطار 9
            Assert.AreEqual(PlayerAction.KnockedDown, ActionOf(sim, Defender));
            Idle(sim, sim.Config.TicksFor(sim.Config.Contact.HitStopOnHit));
            sim.State.Ball.Position = sim.State.Players[Defender].Position; // الكرة عند رجله
            sim.State.Ball.Velocity = FixedVector2.Zero;
            for (int f = 2; f <= 45; f++)
            {
                sim.Step(new FrameInput());
                Assert.AreEqual(PlayerAction.KnockedDown, ActionOf(sim, Defender), $"down frame {f}");
                Assert.AreNotEqual(Defender, sim.State.Ball.CarrierIndex, "knocked-down player cannot grab the ball");
            }
            sim.Step(new FrameInput());
            Assert.AreEqual(PlayerAction.None, ActionOf(sim, Defender), "up again after 45 frames");
        }

        [Test]
        public void Hit_DoesNotHitTeammates()
        {
            var sim = Duel(Fixed.FromRatio(6, 5));
            sim.State.Players[2].Position = new FixedVector2(Fixed.FromRatio(1, 2), Fixed.Zero); // زميل بالنص
            sim.Step(Both(InputButtons.Shoot, InputButtons.None));
            Idle(sim, 8);
            Assert.AreNotEqual(PlayerAction.KnockedDown, ActionOf(sim, 2));
        }

        // ---------- المثلث ----------

        [Test]
        public void Protect_Beats_Hit()
        {
            var sim = Duel(Fixed.FromRatio(6, 5));
            sim.Step(Both(InputButtons.Shoot, InputButtons.Protect)); // اللفّة فعّالة من 4 إلى 15، والضربة 9
            Idle(sim, 10);
            Assert.AreNotEqual(PlayerAction.KnockedDown, ActionOf(sim, Defender));
            Assert.AreEqual(Defender, sim.State.Ball.CarrierIndex, "keeps the ball");
            // الضارب يتعاقب مثل التفادي (D-072): رجوع عادي + عقاب
            var c = sim.Config.Contact;
            Assert.AreEqual(sim.Config.TicksFor(c.HitRecovery) + sim.Config.TicksFor(c.DodgedHitExtraRecovery), sim.State.Players[Attacker].ActionRecoveryOverride);
        }

        [Test]
        public void Hit_Beats_Deke()
        {
            var sim = Duel(Fixed.FromRatio(6, 5));
            sim.Step(Both(InputButtons.Shoot, InputButtons.Deke));
            Idle(sim, 10);
            Assert.AreEqual(PlayerAction.KnockedDown, ActionOf(sim, Defender));
        }

        [Test]
        public void Slide_StealsBall_FromStandingCarrier()
        {
            var sim = Duel(Fixed.FromRatio(5, 2));
            sim.Step(Both(InputButtons.Deke, InputButtons.None));
            Idle(sim, 16);
            Assert.AreEqual(Attacker, sim.State.Ball.CarrierIndex, "stolen");
            Assert.AreEqual(Attacker, sim.State.ControlledPlayer[0], "control on the stealer");
        }

        [Test]
        public void Deke_Beats_Slide_AndMissedSlideIsPunished()
        {
            var sim = Duel(Fixed.FromRatio(5, 2));
            sim.Step(Both(InputButtons.Deke, InputButtons.Deke)); // زحلقة ضد قفزة (فعّالة 3..16)
            Idle(sim, 15);
            Assert.AreEqual(Defender, sim.State.Ball.CarrierIndex, "jumped over the slide");

            // زحلقة طايشة: 6 تجهيز + 10 فعّال + 28 رجوع = 44 إطار
            var sim2 = Duel(Fixed.FromInt(10));
            sim2.Step(Both(InputButtons.Deke, InputButtons.None));
            Idle(sim2, 42);
            Assert.AreEqual(PlayerAction.Slide, ActionOf(sim2, Attacker), "frame 43 still recovering");
            Idle(sim2, 1);
            Assert.AreEqual(PlayerAction.Slide, ActionOf(sim2, Attacker), "frame 44 = last recovery frame");
            Idle(sim2, 1);
            Assert.AreEqual(PlayerAction.None, ActionOf(sim2, Attacker));
        }

        [Test]
        public void Slide_Beats_Protect()
        {
            var sim = Duel(Fixed.FromRatio(5, 2));
            sim.Step(Both(InputButtons.Deke, InputButtons.Protect));
            Idle(sim, 16);
            Assert.AreEqual(Attacker, sim.State.Ball.CarrierIndex, "the spin does not stop a slide");
        }

        [Test]
        public void Dodge_MakesHitWhiff_AndPunishesHitter()
        {
            var sim = Duel(Fixed.FromRatio(6, 5), defenderHasBall: false);
            sim.State.Ball.Position = new FixedVector2(Fixed.FromInt(10), Fixed.FromInt(10));
            // التفادي فعّال من 3 إلى 10؛ نضغطه بعد الضربة بإطارين عشان يغطي الإطار 9 (أول فعّال للضربة)
            sim.Step(Both(InputButtons.Shoot, InputButtons.None));
            sim.Step(Both(InputButtons.None, InputButtons.Protect));
            Idle(sim, 8);
            Assert.AreNotEqual(PlayerAction.KnockedDown, ActionOf(sim, Defender), "dodged");
            // الضارب: 30 إطار عادي + 20 عقاب
            Idle(sim, 28);
            Assert.AreEqual(PlayerAction.Hit, ActionOf(sim, Attacker), "hitter still punished after normal recovery");
            Idle(sim, 20);
            Assert.AreEqual(PlayerAction.None, ActionOf(sim, Attacker));
        }

        [Test]
        public void DodgeTooEarly_StillGetsHit()
        {
            var sim = Duel(Fixed.FromRatio(6, 5), defenderHasBall: false);
            sim.State.Ball.Position = new FixedVector2(Fixed.FromInt(10), Fixed.FromInt(10));
            sim.Step(Both(InputButtons.None, InputButtons.Protect)); // تفادي فعّال 3..10
            Idle(sim, 10);
            sim.Step(Both(InputButtons.Shoot, InputButtons.None)); // الضربة تصيب بعد ما خلص التفادي
            Idle(sim, 8);
            Assert.AreEqual(PlayerAction.KnockedDown, ActionOf(sim, Defender));
        }

        [Test]
        public void HitStop_PausesTimers_SoFrameDataIsUnchanged()
        {
            // الضربة اللي تصيب: 30 إطار حركة للضارب + 4 توقف = حر بعد 34 خطوة
            var sim = Duel(Fixed.FromRatio(6, 5));
            sim.Step(Both(InputButtons.Shoot, InputButtons.None));
            int hitStop = sim.Config.TicksFor(sim.Config.Contact.HitStopOnHit);
            Idle(sim, 29 + hitStop);
            Assert.AreEqual(PlayerAction.Hit, ActionOf(sim, Attacker), "last recovery frame");
            Idle(sim, 1);
            Assert.AreEqual(PlayerAction.None, ActionOf(sim, Attacker));
        }

        [Test]
        public void DekeAndProtect_KeepMomentum_WithBall()
        {
            var sim = Duel(Fixed.FromInt(10));
            for (int t = 0; t < 30; t++)
            {
                var f = new FrameInput();
                f[1] = new PlayerInput(-127, 0, InputButtons.None);
                sim.Step(f);
            }
            Fixed speed = sim.State.Players[Defender].Velocity.Magnitude;
            sim.Step(Both(InputButtons.None, InputButtons.Deke));
            Idle(sim, 5);
            Assert.AreEqual(speed, sim.State.Players[Defender].Velocity.Magnitude, "deke carries momentum");
            Assert.AreEqual(Defender, sim.State.Ball.CarrierIndex);
        }
    }
}
