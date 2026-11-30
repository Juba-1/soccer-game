using System;
using Game.Simulation.Config;
using Game.Simulation.Input;
using Game.Simulation.State;
using Game.Simulation.Systems;

namespace Game.Simulation
{
    /// <summary>
    /// قلب المباراة: خطوة وحدة = تشغيل كل الأنظمة بترتيب ثابت.
    /// هذا الملف الوحيد اللي يحدد الترتيب. نظام جديد = سطر جديد هنا + ملف في Systems.
    /// ممنوع يعرف عن العرض أو الوقت الحقيقي أو الشبكة: ياخذ مدخلات ويطلع حالة، بس.
    /// </summary>
    public sealed class MatchSimulation
    {
        public MatchConfig Config { get; }
        public MatchState State { get; }

        public MatchSimulation(MatchConfig config, ulong seed)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            State = MatchState.Create(config, seed);
            MatchFlowSystem.ResetForKickoff(State, Config, kickoffTeam: 0);
        }

        public int Tick => State.Tick;

        public void Step(in FrameInput input)
        {
            InputTrackingSystem.Step(State, input);
            if (HitStopSystem.IsFrozen(State))
            {
                HitStopSystem.FreezeOneTick(State);
                State.Tick++;
                return;
            }
            MatchFlowSystem.Step(State, Config);
            PowerSystem.Step(State, Config, input);
            SpotlightSystem.Step(State, Config);
            KillerKickSystem.Step(State, Config, input);
            KickSystem.Step(State, Config, input);
            SwitchSystem.Step(State, Config, input);
            ContactSystem.Step(State, Config, input);
            PlayerMovementSystem.Step(State, Config, input);
            PlayerCollisionSystem.Step(State, Config);
            BallPhysicsSystem.Step(State, Config);
            GoalkeeperSystem.Step(State, Config);
            GoalSystem.Step(State, Config);
            PossessionSystem.Step(State, Config);
            State.Tick++;
        }

        /// <summary>يرجع المباراة للحظة محفوظة (rollback).</summary>
        public void Restore(MatchState snapshot) => State.CopyFrom(snapshot);
    }
}
