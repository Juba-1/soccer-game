using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    public class FixedTests
    {
        [Test]
        public void Arithmetic_IsExact()
        {
            var a = Fixed.FromInt(3);
            var b = Fixed.FromRatio(1, 2);
            Assert.AreEqual(Fixed.FromRatio(7, 2), a + b);
            Assert.AreEqual(Fixed.FromRatio(5, 2), a - b);
            Assert.AreEqual(Fixed.FromRatio(3, 2), a * b);
            Assert.AreEqual(Fixed.FromInt(6), a / b);
            Assert.AreEqual(Fixed.FromInt(-3), -a);
        }

        [Test]
        public void Sqrt_IsAccurate()
        {
            Assert.AreEqual(Fixed.FromInt(3), Fixed.Sqrt(Fixed.FromInt(9)));
            Assert.AreEqual(Fixed.FromInt(12), Fixed.Sqrt(Fixed.FromInt(144)));
            Assert.AreEqual(Fixed.Zero, Fixed.Sqrt(Fixed.FromInt(-4)));
            Assert.AreEqual(1.41421, Fixed.Sqrt(Fixed.FromInt(2)).ToDouble(), 0.0001);
        }

        [Test]
        public void Vector_NormalizedHasUnitLength()
        {
            var v = new FixedVector2(Fixed.FromInt(3), Fixed.FromInt(4));
            Assert.AreEqual(Fixed.FromInt(5), v.Magnitude);
            Assert.AreEqual(1.0, v.Normalized.Magnitude.ToDouble(), 0.001);
            Assert.AreEqual(FixedVector2.Zero, FixedVector2.Zero.Normalized);
        }

        [Test]
        public void Vector_ClampMagnitude()
        {
            var v = new FixedVector2(Fixed.FromInt(30), Fixed.FromInt(40));
            Assert.AreEqual(10.0, v.ClampMagnitude(Fixed.FromInt(10)).Magnitude.ToDouble(), 0.01);
        }
    }

    public class DeterministicRandomTests
    {
        [Test]
        public void SameSeed_GivesSameSequence()
        {
            var a = new DeterministicRandom(42);
            var b = new DeterministicRandom(42);
            for (int i = 0; i < 10000; i++) Assert.AreEqual(a.NextULong(), b.NextULong());
        }

        [Test]
        public void DifferentSeeds_GiveDifferentSequences()
        {
            var a = new DeterministicRandom(1);
            var b = new DeterministicRandom(2);
            Assert.AreNotEqual(a.NextULong(), b.NextULong());
        }

        [Test]
        public void KnownSequence_NeverChanges()
        {
            // بصمة ثابتة: لو تغيرت، معناه إن أحد عدّل المولد وكسر توافق الإعادات والأونلاين
            // القيمة محسوبة مرة وحدة (2026-11-30) ومثبتة هنا للأبد
            var r = new DeterministicRandom(12345);
            var h = new StateHasher();
            for (int i = 0; i < 1000; i++) h.Add(r.NextULong());
            Assert.AreEqual(0x68CEBDF94A44D907UL, h.Value);
        }

        [Test]
        public void NextInt_StaysInRange()
        {
            var r = new DeterministicRandom(7);
            for (int i = 0; i < 10000; i++)
            {
                int v = r.NextInt(-3, 5);
                Assert.That(v, Is.InRange(-3, 4));
            }
        }

        [Test]
        public void NextFixed01_StaysInRange()
        {
            var r = new DeterministicRandom(9);
            for (int i = 0; i < 10000; i++)
            {
                var v = r.NextFixed01();
                Assert.That(v >= Fixed.Zero && v < Fixed.One);
            }
        }
    }

    public class SimClockTests
    {
        [Test]
        public void SixtyTicks_EqualsOneSecond()
        {
            var c = new SimClock(60);
            for (int i = 0; i < 60; i++) c.Advance();
            Assert.AreEqual(1.0, c.ElapsedSeconds.ToDouble(), 0.0001);
            Assert.AreEqual(90, c.SecondsToTicks(Fixed.FromRatio(3, 2)));
        }
    }
}
