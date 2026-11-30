using System;

namespace Game.Simulation.Core
{
    /// <summary>متجه ثنائي الأبعاد على أرض الملعب (X = طول الملعب، Y = عرضه)، بأرقام ثابتة الفاصلة.</summary>
    [Serializable]
    public readonly struct FixedVector2 : IEquatable<FixedVector2>
    {
        public readonly Fixed X;
        public readonly Fixed Y;

        public FixedVector2(Fixed x, Fixed y) { X = x; Y = y; }

        public static readonly FixedVector2 Zero = new FixedVector2(Fixed.Zero, Fixed.Zero);

        public static FixedVector2 operator +(FixedVector2 a, FixedVector2 b) => new FixedVector2(a.X + b.X, a.Y + b.Y);
        public static FixedVector2 operator -(FixedVector2 a, FixedVector2 b) => new FixedVector2(a.X - b.X, a.Y - b.Y);
        public static FixedVector2 operator -(FixedVector2 a) => new FixedVector2(-a.X, -a.Y);
        public static FixedVector2 operator *(FixedVector2 a, Fixed s) => new FixedVector2(a.X * s, a.Y * s);
        public static FixedVector2 operator /(FixedVector2 a, Fixed s) => new FixedVector2(a.X / s, a.Y / s);
        public static bool operator ==(FixedVector2 a, FixedVector2 b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(FixedVector2 a, FixedVector2 b) => !(a == b);

        public static Fixed Dot(FixedVector2 a, FixedVector2 b) => a.X * b.X + a.Y * b.Y;

        public Fixed SqrMagnitude => X * X + Y * Y;
        public Fixed Magnitude => Fixed.Sqrt(SqrMagnitude);

        /// <summary>متجه بطول 1. يرجع صفر لو المتجه صفر.</summary>
        public FixedVector2 Normalized
        {
            get
            {
                var m = Magnitude;
                return m == Fixed.Zero ? Zero : this / m;
            }
        }

        /// <summary>يقص المتجه لو طوله أكبر من الحد.</summary>
        public FixedVector2 ClampMagnitude(Fixed max)
        {
            var sq = SqrMagnitude;
            if (sq <= max * max) return this;
            return Normalized * max;
        }

        public bool Equals(FixedVector2 other) => this == other;
        public override bool Equals(object obj) => obj is FixedVector2 v && this == v;
        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Y.GetHashCode();
        public override string ToString() => $"({X}, {Y})";
    }
}
