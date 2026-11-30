using System;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public class FixedMathTests
    {
        private const double Tolerance = 0.0002;

        [Test]
        public void SinCos_MatchDoublePrecision_AcrossFullCircle()
        {
            for (int deg = -720; deg <= 720; deg += 5)
            {
                Fixed rad = FixedMath.DegreesToRadians(Fixed.FromInt(deg));
                double expected = deg * Math.PI / 180.0;
                Assert.AreEqual(Math.Sin(expected), FixedMath.Sin(rad).ToDouble(), Tolerance, $"sin {deg}°");
                Assert.AreEqual(Math.Cos(expected), FixedMath.Cos(rad).ToDouble(), Tolerance, $"cos {deg}°");
            }
        }

        [Test]
        public void RotateTowards_SnapsWhenWithinStep()
        {
            var from = new FixedVector2(Fixed.One, Fixed.Zero);
            var to = new FixedVector2(Fixed.Zero, Fixed.One);
            Assert.AreEqual(to, FixedMath.RotateTowards(from, to, FixedMath.Pi));
        }

        [Test]
        public void RotateTowards_StepsByMaxAngle_AndStaysUnitLength()
        {
            var from = new FixedVector2(Fixed.One, Fixed.Zero);
            var to = new FixedVector2(Fixed.Zero, Fixed.One);
            var step = FixedMath.DegreesToRadians(Fixed.FromInt(30));
            var r = FixedMath.RotateTowards(from, to, step);
            Assert.AreEqual(Math.Cos(Math.PI / 6), r.X.ToDouble(), Tolerance);
            Assert.AreEqual(Math.Sin(Math.PI / 6), r.Y.ToDouble(), Tolerance);
            Assert.AreEqual(1.0, r.Magnitude.ToDouble(), Tolerance);
        }

        [Test]
        public void RotateTowards_TurnsClockwiseWhenTargetIsClockwise()
        {
            var from = new FixedVector2(Fixed.One, Fixed.Zero);
            var to = new FixedVector2(Fixed.Zero, -Fixed.One);
            var r = FixedMath.RotateTowards(from, to, FixedMath.DegreesToRadians(Fixed.FromInt(10)));
            Assert.Less(r.Y, Fixed.Zero);
        }
    }
}
