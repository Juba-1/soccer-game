namespace Game.Simulation.Core
{
    /// <summary>هندسة مشتركة بالأرقام الثابتة (مكان واحد بدل نسخ في كل نظام).</summary>
    public static class FixedGeometry
    {
        /// <summary>مربع أقصر مسافة من نقطة لقطعة خط من a إلى b.</summary>
        public static Fixed DistanceSqToSegment(FixedVector2 point, FixedVector2 a, FixedVector2 b)
        {
            FixedVector2 ab = b - a;
            Fixed lenSq = ab.SqrMagnitude;
            if (lenSq == Fixed.Zero) return (point - a).SqrMagnitude;
            Fixed t = Fixed.Clamp(FixedVector2.Dot(point - a, ab) / lenSq, Fixed.Zero, Fixed.One);
            return (point - (a + ab * t)).SqrMagnitude;
        }

        /// <summary>أقصر مسافة من نقطة لقطعة خط من a إلى b.</summary>
        public static Fixed DistanceToSegment(FixedVector2 point, FixedVector2 a, FixedVector2 b) =>
            Fixed.Sqrt(DistanceSqToSegment(point, a, b));
    }
}
