using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// التوقف عند الاصطدام (Hit-stop، GDD §5): المباراة كلها توقف كم إطار لحظة الضربة أو السرقة
    /// أو التسديدة المشحونة، عشان الضربة "تنحس".
    /// وقت التوقف كل المؤقتات توقف معها (الأفعال، الرجوع، البداية، الضغطات المحفوظة والمسك)،
    /// فأرقام الإطارات ما تتغير. الأزرار تنقرأ عادي، فضغطة وقت التوقف تنفذ بعده.
    /// </summary>
    public static class HitStopSystem
    {
        public static bool IsFrozen(MatchState state) => state.Tick < state.HitStopUntilTick;

        /// <summary>يوقف المباراة duration ثانية من الخطوة الجاية. لو فيه توقف شغال، ياخذ الأطول.</summary>
        public static void Start(MatchState state, MatchConfig config, Fixed duration)
        {
            int until = state.Tick + 1 + config.TicksFor(duration);
            if (until > state.HitStopUntilTick) state.HitStopUntilTick = until;
        }

        /// <summary>خطوة متوقفة: كل توقيت مرتبط بالخطوات يتأخر خطوة، فكأن الوقت ما مشى.</summary>
        public static void FreezeOneTick(MatchState state)
        {
            state.PhaseStartTick = Shift(state.PhaseStartTick);
            for (int i = 0; i < state.Players.Length; i++)
            {
                ref PlayerState p = ref state.Players[i];
                p.ActionStartTick = Shift(p.ActionStartTick);
                p.RecoveryEndTick = Shift(p.RecoveryEndTick);
                p.PickupLockUntilTick = Shift(p.PickupLockUntilTick);
                p.GkAlertTick = Shift(p.GkAlertTick);
            }
            state.Ball.CarrierSinceTick = Shift(state.Ball.CarrierSinceTick);
            state.Specials.SpotlightEndTick = Shift(state.Specials.SpotlightEndTick);
            state.Specials.KillerLandTick = Shift(state.Specials.KillerLandTick);
            for (int s = 0; s < state.PressTick.Length; s++)
            {
                state.PressTick[s] = Shift(state.PressTick[s]);
                state.HoldStartTick[s] = Shift(state.HoldStartTick[s]);
                state.ReleaseTick[s] = Shift(state.ReleaseTick[s]);
            }
        }

        private static int Shift(int tick) => tick == MatchState.Never ? tick : tick + 1;
    }
}
