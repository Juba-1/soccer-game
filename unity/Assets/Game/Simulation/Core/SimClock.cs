namespace Game.Simulation.Core
{
    /// <summary>
    /// ساعة المحاكاة: عدد الخطوات الثابتة اللي مرت. المحاكاة ما تعرف شي اسمه "وقت حقيقي".
    /// الوقت كله بالخطوات، والتحويل للثواني بقسمة ثابتة. (قرار D-015)
    /// </summary>
    public struct SimClock
    {
        public int TicksPerSecond;
        public int Tick;

        public SimClock(int ticksPerSecond)
        {
            TicksPerSecond = ticksPerSecond;
            Tick = 0;
        }

        /// <summary>زمن الخطوة الواحدة بالثواني، كرقم ثابت الفاصلة.</summary>
        public Fixed DeltaTime => Fixed.FromRatio(1, TicksPerSecond);

        public Fixed ElapsedSeconds => Fixed.FromRatio(Tick, TicksPerSecond);

        public int SecondsToTicks(Fixed seconds) => (seconds * TicksPerSecond).FloorToInt();

        public void Advance() => Tick++;
    }
}
