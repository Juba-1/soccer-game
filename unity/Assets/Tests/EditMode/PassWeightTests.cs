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
    /// وزن التمريرة والتصويب قدام الزميل (D-073): التمريرة توصل الزميل الجاري في رجله، وبنفس السرعة تقريباً
    /// مهما كانت المسافة (القصيرة ناعمة والطويلة قوية).
    /// </summary>
    public class PassWeightTests
    {
        private const int Passer = 1;
        private const int Receiver = 2;

        /// <summary>الزميل على بعد distance قدام الممرر، يجري عرضياً (+Y) بالسرعة العادية، واليد تكمل تجريه بعد التمريرة.</summary>
        private static (bool received, Fixed arriveSpeed) PassToRunner(int distance)
        {
            var sim = NewSim();
            SpreadPlayersApart(sim);
            var s = sim.State;
            s.Players[Passer].Position = new FixedVector2(Fixed.FromInt(-15), Fixed.FromInt(-10));
            s.Players[Passer].Facing = new FixedVector2(Fixed.One, Fixed.Zero);
            s.Players[Receiver].Position = new FixedVector2(Fixed.FromInt(-15 + distance), Fixed.FromInt(-10));
            s.Players[Receiver].Facing = new FixedVector2(Fixed.Zero, Fixed.One);
            s.Players[Receiver].Velocity = new FixedVector2(Fixed.Zero, sim.Config.Movement.RunSpeed);
            s.Ball.CarrierIndex = Passer;
            BallPhysicsSystem.FollowCarrier(s, sim.Config);
            KickSystem.ForceGroundPass(s, sim.Config, Passer, Receiver);
            Assert.AreEqual(Receiver, s.ControlledPlayer[0], "control moved to the receiver");

            Fixed speed = Fixed.Zero;
            for (int t = 0; t < 180 && !s.Ball.IsCarried; t++)
            {
                speed = s.Ball.Velocity.Magnitude;
                sim.Step(Controller0(0, 127)); // يكمل جريه بنفس الاتجاه
            }
            return (s.Ball.CarrierIndex == Receiver, speed);
        }

        [TestCase(8)]
        [TestCase(15)]
        [TestCase(22)]
        [TestCase(30)]
        public void Pass_LeadsARunningTeammate_AndReachesHisFeet(int distance)
        {
            var (received, _) = PassToRunner(distance);
            Assert.IsTrue(received, $"a {distance} m pass finds the runner without him changing course");
        }

        [Test]
        public void LongPass_IsHitHarder_SoItStillArrivesCrisp()
        {
            var k = MatchConfigDefaults.Kick;
            foreach (int d in new[] { 10, 18, 26, 32 })
            {
                var (received, speed) = PassToRunner(d);
                Assert.IsTrue(received);
                Assert.GreaterOrEqual(speed.ToDouble(), k.GroundPassArriveSpeed.ToDouble() - 1.5, $"{d} m pass does not arrive dead");
            }
            var config = MatchConfigDefaults;
            var sim = NewSim();
            var from = new FixedVector2(Fixed.FromInt(-6), Fixed.Zero);
            sim.State.Players[Receiver].Velocity = FixedVector2.Zero;
            sim.State.Players[Receiver].Position = new FixedVector2(Fixed.FromInt(4), Fixed.Zero);
            var near = KickSystem.WeightedPass(sim.State, config, from, Receiver, new FixedVector2(Fixed.One, Fixed.Zero));
            sim.State.Players[Receiver].Position = new FixedVector2(Fixed.FromInt(24), Fixed.Zero);
            var far = KickSystem.WeightedPass(sim.State, config, from, Receiver, new FixedVector2(Fixed.One, Fixed.Zero));
            Assert.AreEqual(k.GroundPassMinSpeed, near.Magnitude, "short passes stay crisp at the base speed");
            Assert.Greater(far.Magnitude, near.Magnitude, "a 30 m pass is struck harder");
            Assert.LessOrEqual(far.Magnitude, k.GroundPassMaxSpeed);
        }

        private static Game.Simulation.Config.MatchConfig MatchConfigDefaults => Game.Simulation.Config.MatchConfig.CreateDefault();
    }
}
