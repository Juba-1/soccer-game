using Game.Simulation.Core;

namespace Game.Simulation.State
{
    /// <summary>حالة لاعب واحد. بيانات فقط، بدون منطق (المنطق في Systems).</summary>
    public struct PlayerState
    {
        public int Team;
        public bool IsGoalkeeper;
        public FixedVector2 Position;
        public FixedVector2 Velocity;
        /// <summary>اتجاه وجه اللاعب، طوله 1 دائماً.</summary>
        public FixedVector2 Facing;

        public void AddToHash(ref StateHasher hasher)
        {
            hasher.Add(Team);
            hasher.Add(IsGoalkeeper);
            hasher.Add(Position);
            hasher.Add(Velocity);
            hasher.Add(Facing);
        }
    }
}
