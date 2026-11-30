namespace Game.Simulation.Core
{
    /// <summary>
    /// دوال مثلثية بالأرقام الثابتة الفاصلة. ممنوع Math.Sin/Cos في المحاكاة لأن نتيجتها
    /// ممكن تختلف بآخر خانة بين المعالجات، وهذا يكفي يفك تزامن الأونلاين.
    /// هنا كل شي ضرب وجمع أعداد صحيحة، فالنتيجة نفسها على أي جهاز.
    /// </summary>
    public static class FixedMath
    {
        /// <summary>π مقربة لأقرب خانة (205887 / 65536).</summary>
        public static readonly Fixed Pi = Fixed.FromRaw(205887);
        public static readonly Fixed HalfPi = Fixed.FromRaw(102944);
        public static readonly Fixed TwoPi = Fixed.FromRaw(411775);

        public static Fixed DegreesToRadians(Fixed degrees) => degrees * Pi / 180;

        public static Fixed Sin(Fixed x)
        {
            x = WrapPi(x);
            // نرجع الزاوية لنطاق [-π/2, π/2] حيث سلسلة تايلور دقيقة
            if (x > HalfPi) x = Pi - x;
            else if (x < -HalfPi) x = -Pi - x;
            return SinTaylor(x);
        }

        public static Fixed Cos(Fixed x) => Sin(x + HalfPi);

        /// <summary>يلف الزاوية لنطاق [-π, π].</summary>
        public static Fixed WrapPi(Fixed x)
        {
            long raw = x.Raw % TwoPi.Raw;
            if (raw > Pi.Raw) raw -= TwoPi.Raw;
            else if (raw < -Pi.Raw) raw += TwoPi.Raw;
            return Fixed.FromRaw(raw);
        }

        /// <summary>
        /// يدوّر متجه الاتجاه current باتجاه target بزاوية أقصاها maxRadians.
        /// الاثنين لازم طولهم 1. لو الفرق أصغر من الحد، يرجع target بالضبط.
        /// لو متعاكسين تماماً، يلف عكس عقارب الساعة (اتجاه ثابت = حتمية).
        /// </summary>
        public static FixedVector2 RotateTowards(FixedVector2 current, FixedVector2 target, Fixed maxRadians)
        {
            Fixed cosMax = Cos(maxRadians);
            if (FixedVector2.Dot(current, target) >= cosMax) return target;

            Fixed cross = current.X * target.Y - current.Y * target.X;
            Fixed s = cross >= Fixed.Zero ? Sin(maxRadians) : -Sin(maxRadians);
            var rotated = new FixedVector2(current.X * cosMax - current.Y * s, current.X * s + current.Y * cosMax);
            return rotated.Normalized; // نصحح أي انحراف صغير في الطول من التقريب
        }

        private static Fixed SinTaylor(Fixed x)
        {
            // x - x³/3! + x⁵/5! - x⁷/7! + x⁹/9!  (الخطأ < 0.00001 على [-π/2, π/2])
            Fixed x2 = x * x;
            Fixed term = x;
            Fixed sum = x;
            term = -term * x2 / 6; sum = sum + term;
            term = -term * x2 / 20; sum = sum + term;
            term = -term * x2 / 42; sum = sum + term;
            term = -term * x2 / 72; sum = sum + term;
            return sum;
        }
    }
}
