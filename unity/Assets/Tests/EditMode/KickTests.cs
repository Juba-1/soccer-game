using Game.Simulation;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;
using NUnit.Framework;
using static Game.Tests.EditMode.MatchTestHelpers;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// التمرير والتسديد بأرقام GDD §5. اللاعب المتحكم فيه رقم 1 (فريق 0) في (-18,-12)،
    /// وزملاؤه 0 و2 و3 على نفس الخط Y=-12 عند X = -24 و-12 و-6.
    /// </summary>
    public class KickTests
    {
        private const double SpeedTolerance = 0.02;

        private static MatchSimulation SimWithBall(out int carrier)
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            carrier = ControlledBy0(sim);
            sim.State.Ball.Position = sim.State.Players[carrier].Position;
            sim.Step(new FrameInput());
            Assert.AreEqual(carrier, sim.State.Ball.CarrierIndex, "setup: carrier has the ball");
            return sim;
        }

        /// <summary>يمسك الزر heldFrames خطوة ثم يفلته، ويرجع رقم الإطار (من الضغطة = 1) اللي طلعت فيه الكرة.</summary>
        private static int KickFrame(MatchSimulation sim, InputButtons button, int heldFrames, sbyte x = 0, sbyte y = 0, int maxFrames = 120)
        {
            for (int frame = 1; frame <= maxFrames; frame++)
            {
                var buttons = frame <= heldFrames ? button : InputButtons.None;
                sim.Step(Controller0(x, y, buttons));
                if (!sim.State.Ball.IsCarried) return frame;
            }
            return -1;
        }

        private static double HorizontalSpeed(MatchSimulation sim) => sim.State.Ball.Velocity.Magnitude.ToDouble();

        [Test]
        public void GroundPass_LeavesOnFrame6_AfterFiveStartupFrames()
        {
            var sim = SimWithBall(out _);
            Assert.AreEqual(6, KickFrame(sim, InputButtons.Pass, 1, 127, 0));
        }

        [Test]
        public void GroundPass_AutoAimsAtTeammateInCone_AndTeammateReceives()
        {
            var sim = SimWithBall(out int carrier);
            KickFrame(sim, InputButtons.Pass, 1, 127, 10); // العصا تقريباً +X، الزميل 2 على +X تماماً
            Assert.AreEqual(sim.Config.Kick.GroundPassSpeed.ToDouble(), HorizontalSpeed(sim), 0.5, "≈20 m/s (one tick of friction applied)");
            // الكرة تمشي على الخط من مكانها لمكان الزميل (مو مع العصا اللي فيها ميلان لفوق)
            var toMate = (sim.State.Players[2].Position - sim.State.Ball.Position).Normalized;
            var dir = sim.State.Ball.Velocity.Normalized;
            Assert.AreEqual(1.0, FixedVector2.Dot(toMate, dir).ToDouble(), 0.001, "aimed at the teammate");

            for (int t = 0; t < 120 && !sim.State.Ball.IsCarried; t++) sim.Step(new FrameInput());
            Assert.AreEqual(2, sim.State.Ball.CarrierIndex);
            Assert.AreEqual(2, ControlledBy0(sim), "control follows the ball to the receiver");
        }

        [Test]
        public void GroundPass_IgnoresTeammateOutsideCone()
        {
            var sim = SimWithBall(out _);
            // الزميل 2 على +X؛ العصا 45° (أكثر من 35°) → الكرة تمشي مع العصا
            KickFrame(sim, InputButtons.Pass, 1, 127, 127);
            var v = sim.State.Ball.Velocity;
            Assert.AreEqual(v.X.ToDouble(), v.Y.ToDouble(), 0.05, "ball follows the 45° stick");
        }

        [Test]
        public void NeutralStickPass_FindsTeammateBesideYou_NotTheOpponentAhead()
        {
            var sim = SimWithBall(out int p); // يطالع +Y؛ الزملاء على الجنب (±X)، وخصم قدامه
            sim.State.Players[6].Position = sim.State.Players[p].Position + new FixedVector2(Fixed.Zero, Fixed.FromInt(8));
            // زميل على الجنب وقدام شوي (60° من الوجه): خارج 35° وداخل 90°
            sim.State.Players[2].Position = sim.State.Players[p].Position + new FixedVector2(Fixed.FromInt(6), Fixed.FromRatio(346, 100));
            KickFrame(sim, InputButtons.Pass, 1);
            int r = sim.State.Ball.IntendedReceiver;
            Assert.AreEqual(2, r, "the teammate 60° to the side, not the opponent straight ahead");
        }

        [Test]
        public void AimedStickPass_KeepsTheNarrowCone()
        {
            var sim = SimWithBall(out _);
            // العصا لفوق (+Y)؛ الزملاء على ±X خارج 35° → تروح مع العصا بدون مستلم
            KickFrame(sim, InputButtons.Pass, 1, 0, 127);
            Assert.AreEqual(-1, sim.State.Ball.IntendedReceiver);
        }

        [Test]
        public void LobPass_HoldFor10Frames_LeavesOnFrame11_FliesAboutOneSecondAndReachesTeammate()
        {
            var sim = SimWithBall(out _);
            Assert.AreEqual(11, KickFrame(sim, InputButtons.Pass, 20, 127, 0));
            Assert.Greater(sim.State.Ball.Height, Fixed.Zero, "ball is in the air");

            double peak = 0;
            int airTicks = 0;
            while (!sim.State.Ball.IsCarried && sim.State.Ball.Height > Fixed.Zero && airTicks < 200)
            {
                sim.Step(new FrameInput());
                peak = System.Math.Max(peak, sim.State.Ball.Height.ToDouble());
                airTicks++;
            }
            // الطيران الكامل ~59 خطوة؛ الزميل الواقف في الهدف يلقطها لما تنزل تحت ارتفاع الالتقاط (0.5 م)
            Assert.That(airTicks, Is.InRange(52, 60), "caught at the end of a ≈1.0 s flight");
            Assert.AreEqual(2.5, peak, 0.15, "peak from 1.0 s flight at 20 m/s² (D-021)");
            Assert.AreEqual(2, sim.State.Ball.CarrierIndex, "lands on the teammate");
        }

        [Test]
        public void TapShot_LeavesOnFrame9_At26_TowardOpponentGoal()
        {
            var sim = SimWithBall(out int carrier);
            Assert.AreEqual(9, KickFrame(sim, InputButtons.Shoot, 1));
            Assert.AreEqual(26.0, HorizontalSpeed(sim), SpeedTolerance);
            Assert.Greater(sim.State.Ball.Velocity.X, Fixed.Zero, "team 0 shoots at +X");
            Assert.AreEqual(sim.Config.Kick.ShotLift - sim.Config.Ball.Gravity * sim.Config.DeltaTime, sim.State.Ball.VerticalVelocity);
            Assert.AreNotEqual(carrier, sim.State.Ball.CarrierIndex, "kicker cannot grab his own shot");
        }

        [Test]
        public void ChargedShot_IsFasterThanTap_AndSlowerThanFull()
        {
            var sim = SimWithBall(out _);
            Assert.AreEqual(21, KickFrame(sim, InputButtons.Shoot, 20));
            double speed = HorizontalSpeed(sim);
            Assert.Greater(speed, 26.0);
            Assert.Less(speed, 36.0);
            // 20 إطار مسك: (20-8)/(36-8) من الطريق بين 26 و36
            Assert.AreEqual(26.0 + 10.0 * 12 / 28, speed, SpeedTolerance);
        }

        [Test]
        public void PerfectRelease_AtFullCharge_Gets10PercentBonus()
        {
            var sim = SimWithBall(out _);
            Assert.AreEqual(37, KickFrame(sim, InputButtons.Shoot, 36));
            Assert.AreEqual(36.0 * 1.1, HorizontalSpeed(sim), SpeedTolerance);
        }

        [Test]
        public void HoldingTooLong_FiresAutomatically_WithoutBonus()
        {
            var sim = SimWithBall(out _);
            Assert.AreEqual(42, KickFrame(sim, InputButtons.Shoot, 999), "36 full + 6 perfect window");
            Assert.AreEqual(36.0, HorizontalSpeed(sim), SpeedTolerance);
        }

        [Test]
        public void ShotAim_SideStickMovesTargetAcrossGoal()
        {
            var up = SimWithBall(out _);
            KickFrame(up, InputButtons.Shoot, 1, 0, 127);
            var down = SimWithBall(out _);
            KickFrame(down, InputButtons.Shoot, 1, 0, -127);
            Assert.Greater(up.State.Ball.Velocity.Y, down.State.Ball.Velocity.Y);
        }

        [Test]
        public void Recovery_FreezesPlayer_ForExactlyRecoveryFrames()
        {
            var sim = SimWithBall(out int p);
            KickFrame(sim, InputButtons.Pass, 1, 127, 0); // طلعت في الإطار 6
            Assert.AreEqual(2, ControlledBy0(sim), "control moves to the receiver at the pass");
            sim.State.ControlledPlayer[0] = p; // نرجع اليد للممرر عشان نختبر رجوعه
            for (int t = 0; t < 10; t++)
            {
                sim.Step(Controller0(0, 127));
                Assert.AreEqual(PlayerAction.Recovery, sim.State.Players[p].Action, $"recovery frame {t + 1}");
                Assert.AreEqual(Fixed.Zero, sim.State.Players[p].Velocity.Magnitude, $"frozen on recovery frame {t + 1}");
            }
            sim.Step(Controller0(0, 127));
            Assert.AreEqual(PlayerAction.None, sim.State.Players[p].Action, "free on the 11th frame");
            Assert.Greater(sim.State.Players[p].Velocity.Magnitude, Fixed.Zero, "and moves right away");
        }

        [Test]
        public void PlayerCannotMove_DuringWindup()
        {
            var sim = SimWithBall(out int p);
            for (int t = 0; t < 20; t++) sim.Step(Controller0(0, 127));
            Fixed before = sim.State.Players[p].Velocity.Magnitude;
            sim.Step(Controller0(0, 127, InputButtons.Shoot));
            sim.Step(Controller0(0, 127, InputButtons.Shoot));
            Assert.Less(sim.State.Players[p].Velocity.Magnitude, before, "stick ignored while winding up");
        }

        [Test]
        public void OneTouch_PassPressedWhileBallTravels_PassesOnArrival()
        {
            var sim = SimWithBall(out _);
            KickFrame(sim, InputButtons.Pass, 1, 127, 0); // تمريرة للاعب 2
            Assert.AreEqual(2, ControlledBy0(sim));
            sim.Step(Controller0(127, 0, InputButtons.Pass)); // والكرة في الطريق
            Assert.AreEqual(2, ControlledBy0(sim), "press was queued as a one-touch, not a switch");
            Assert.AreEqual(InputButtons.Pass, sim.State.Players[2].QueuedKick);

            int received = -1;
            for (int t = 0; t < 60; t++)
            {
                sim.Step(Controller0(127, 0));
                if (received < 0 && sim.State.Ball.CarrierIndex == 2) received = t;
                if (received >= 0 && !sim.State.Ball.IsCarried) break;
            }
            Assert.GreaterOrEqual(received, 0, "player 2 received");
            Assert.IsFalse(sim.State.Ball.IsCarried, "and passed it straight on");
            Assert.AreEqual(3, sim.State.Ball.IntendedReceiver, "to the next teammate along +X");
        }

        [Test]
        public void PassPressWithBallFarAway_SwitchesInstead()
        {
            var sim = SimWithBall(out _);
            KickFrame(sim, InputButtons.Shoot, 1); // تسديدة: ما فيها مستلم
            for (int t = 0; t < 30; t++) sim.Step(new FrameInput());
            int before = ControlledBy0(sim);
            sim.Step(Controller0(0, 0, InputButtons.Pass));
            Assert.AreNotEqual(before, ControlledBy0(sim), "switched");
        }

        [Test]
        public void BufferedPress_BeforeGettingBall_StillPasses()
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            int p = ControlledBy0(sim);
            // الكرة توصل له بعد 3 خطوات من الضغطة
            sim.State.Ball.Position = sim.State.Players[p].Position + new FixedVector2(Fixed.Zero, Fixed.FromInt(2));
            sim.State.Ball.Velocity = new FixedVector2(Fixed.Zero, -Fixed.FromInt(25));
            sim.Step(Controller0(127, 0, InputButtons.Pass));
            Assert.IsFalse(sim.State.Ball.IsCarried, "press happened before the ball arrived");
            for (int t = 0; t < 12; t++) sim.Step(Controller0(127, 0));
            Assert.IsFalse(sim.State.Ball.IsCarried, "buffered press passed the ball on");
            Assert.Greater(sim.State.Ball.Velocity.X, Fixed.FromInt(15));
        }
    }
}
