namespace Game.Simulation.Core
{
    /// <summary>
    /// مولد أرقام عشوائية حتمي (xorshift64*). نفس البذرة = نفس السلسلة على كل جهاز.
    /// هو الوحيد المسموح داخل المحاكاة. ممنوع UnityEngine.Random وSystem.Random.
    /// الحالة رقم واحد (State)، فتنحفظ وترجع بسهولة مع الـrollback.
    /// </summary>
    public struct DeterministicRandom
    {
        public ulong State;

        public DeterministicRandom(ulong seed)
        {
            // SplitMix64 لتوزيع البذرة، عشان البذور المتقاربة تعطي سلاسل مختلفة تماماً
            ulong z = seed + 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            State = z == 0 ? 0x9E3779B97F4A7C15UL : z;
        }

        public ulong NextULong()
        {
            ulong x = State;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            State = x;
            return x * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>رقم صحيح في المدى [0, maxExclusive) بدون انحياز.</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0) return 0;
            ulong bound = (ulong)maxExclusive;
            ulong threshold = (0UL - bound) % bound;
            while (true)
            {
                ulong r = NextULong();
                if (r >= threshold) return (int)(r % bound);
            }
        }

        /// <summary>رقم صحيح في المدى [min, maxExclusive).</summary>
        public int NextInt(int min, int maxExclusive) => min + NextInt(maxExclusive - min);

        /// <summary>رقم ثابت الفاصلة في المدى [0, 1).</summary>
        public Fixed NextFixed01() => Fixed.FromRaw((long)(NextULong() >> (64 - Fixed.FractionBits)));
    }
}
