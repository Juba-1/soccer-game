using System;

namespace Game.Simulation.Core
{
    /// <summary>
    /// رقم بفاصلة ثابتة (Q48.16): 48 بت للجزء الصحيح و16 بت للكسر، مخزن في long.
    /// كل العمليات حسابات أعداد صحيحة، فالنتيجة متطابقة 100% على أي جهاز أو معالج.
    /// هذا أساس المحاكاة الحتمية (الأونلاين بتقنية rollback والإعادات).
    /// ممنوع استخدام float/double داخل منطق اللعب. التحويل لـfloat للعرض فقط.
    /// </summary>
    [Serializable]
    public readonly struct Fixed : IEquatable<Fixed>, IComparable<Fixed>, IComparable
    {
        public const int FractionBits = 16;
        public const long OneRaw = 1L << FractionBits;

        public readonly long Raw;

        private Fixed(long raw) { Raw = raw; }

        public static Fixed FromRaw(long raw) => new Fixed(raw);
        public static Fixed FromInt(int value) => new Fixed((long)value << FractionBits);

        /// <summary>كسر دقيق بدون float: FromRatio(7, 10) = 0.7</summary>
        public static Fixed FromRatio(long numerator, long denominator)
        {
            if (denominator == 0) throw new DivideByZeroException();
            return new Fixed((numerator << FractionBits) / denominator);
        }

        public static readonly Fixed Zero = new Fixed(0);
        public static readonly Fixed One = new Fixed(OneRaw);
        public static readonly Fixed Half = new Fixed(OneRaw / 2);
        public static readonly Fixed MaxValue = new Fixed(long.MaxValue);
        public static readonly Fixed MinValue = new Fixed(long.MinValue);

        public static Fixed operator +(Fixed a, Fixed b) => new Fixed(a.Raw + b.Raw);
        public static Fixed operator -(Fixed a, Fixed b) => new Fixed(a.Raw - b.Raw);
        public static Fixed operator -(Fixed a) => new Fixed(-a.Raw);
        public static Fixed operator *(Fixed a, Fixed b) => new Fixed((a.Raw * b.Raw) >> FractionBits);
        public static Fixed operator *(Fixed a, int b) => new Fixed(a.Raw * b);
        public static Fixed operator /(Fixed a, Fixed b)
        {
            if (b.Raw == 0) throw new DivideByZeroException();
            return new Fixed((a.Raw << FractionBits) / b.Raw);
        }
        public static Fixed operator /(Fixed a, int b)
        {
            if (b == 0) throw new DivideByZeroException();
            return new Fixed(a.Raw / b);
        }

        public static bool operator ==(Fixed a, Fixed b) => a.Raw == b.Raw;
        public static bool operator !=(Fixed a, Fixed b) => a.Raw != b.Raw;
        public static bool operator <(Fixed a, Fixed b) => a.Raw < b.Raw;
        public static bool operator >(Fixed a, Fixed b) => a.Raw > b.Raw;
        public static bool operator <=(Fixed a, Fixed b) => a.Raw <= b.Raw;
        public static bool operator >=(Fixed a, Fixed b) => a.Raw >= b.Raw;

        public static Fixed Abs(Fixed a) => a.Raw < 0 ? new Fixed(-a.Raw) : a;
        public static Fixed Min(Fixed a, Fixed b) => a.Raw < b.Raw ? a : b;
        public static Fixed Max(Fixed a, Fixed b) => a.Raw > b.Raw ? a : b;
        public static Fixed Clamp(Fixed v, Fixed min, Fixed max) => v.Raw < min.Raw ? min : (v.Raw > max.Raw ? max : v);

        /// <summary>جذر تربيعي بأعداد صحيحة فقط (طريقة نيوتن). يرجع صفر للقيم السالبة.</summary>
        public static Fixed Sqrt(Fixed a)
        {
            if (a.Raw <= 0) return Zero;
            ulong n = (ulong)a.Raw << FractionBits;
            ulong x = n;
            ulong y = (x + 1) >> 1;
            while (y < x)
            {
                x = y;
                y = (x + n / x) >> 1;
            }
            return new Fixed((long)x);
        }

        public int FloorToInt() => (int)(Raw >> FractionBits);

        /// <summary>للعرض والتشخيص فقط. ممنوع داخل منطق المحاكاة.</summary>
        public float ToFloat() => (float)Raw / OneRaw;
        public double ToDouble() => (double)Raw / OneRaw;

        public bool Equals(Fixed other) => Raw == other.Raw;
        public override bool Equals(object obj) => obj is Fixed f && f.Raw == Raw;
        public override int GetHashCode() => Raw.GetHashCode();
        public int CompareTo(Fixed other) => Raw.CompareTo(other.Raw);
        public int CompareTo(object obj) => obj is Fixed other ? CompareTo(other) : throw new ArgumentException("Object must be Fixed.");
        public override string ToString() => ToDouble().ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
    }
}
