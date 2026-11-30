namespace Game.Simulation.Core
{
    /// <summary>
    /// بصمة لحالة المحاكاة (FNV-1a 64 بت). جهازين بنفس البصمة = نفس الحالة بالضبط.
    /// نستخدمها في: اختبارات الحتمية، وكشف عدم التطابق في الأونلاين (desync)، ومنع الغش.
    /// </summary>
    public struct StateHasher
    {
        private const ulong OffsetBasis = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        private ulong _hash;
        private bool _started;

        public ulong Value => _started ? _hash : OffsetBasis;

        public void Add(long value)
        {
            if (!_started) { _hash = OffsetBasis; _started = true; }
            ulong v = (ulong)value;
            for (int i = 0; i < 8; i++)
            {
                _hash ^= (v >> (i * 8)) & 0xFF;
                _hash *= Prime;
            }
        }

        public void Add(int value) => Add((long)value);
        public void Add(ulong value) => Add((long)value);
        public void Add(bool value) => Add(value ? 1L : 0L);
        public void Add(Fixed value) => Add(value.Raw);
        public void Add(FixedVector2 value) { Add(value.X); Add(value.Y); }
    }
}
