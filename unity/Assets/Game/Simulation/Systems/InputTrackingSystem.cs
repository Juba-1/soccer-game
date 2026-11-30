using Game.Simulation.Config;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// أول نظام في كل خطوة: يحدّث ذاكرة الأزرار (ضغطة جديدة، مسكة، إفلات).
    /// وفيه الأسئلة اللي تسألها الأنظمة الثانية: "انضغط الزر قريب؟" و"صار له كم ممسوك؟".
    /// الضغطة تنحفظ لمدة InputBufferTime (GDD §3: 6 إطارات) عشان التحكم يحس متجاوب.
    /// </summary>
    public static class InputTrackingSystem
    {
        public static void Step(MatchState state, in FrameInput input)
        {
            for (int c = 0; c < state.HeldButtons.Length; c++)
            {
                InputButtons now = input[c].Buttons;
                InputButtons before = state.HeldButtons[c];
                for (int b = 0; b < MatchState.ButtonCount; b++)
                {
                    var bit = (InputButtons)(1 << b);
                    bool down = (now & bit) != 0;
                    bool wasDown = (before & bit) != 0;
                    int slot = MatchState.ButtonSlot(c, b);
                    if (down && !wasDown)
                    {
                        state.PressTick[slot] = state.Tick;
                        state.HoldStartTick[slot] = state.Tick;
                    }
                    else if (!down && wasDown)
                    {
                        state.ReleaseTick[slot] = state.Tick;
                        state.HoldStartTick[slot] = MatchState.Never;
                    }
                }
                state.HeldButtons[c] = now;
            }
        }

        /// <summary>رقم الزر (Pass = 0، Shoot = 1، …). لازم زر واحد بس.</summary>
        public static int IndexOf(InputButtons button)
        {
            int v = (int)button;
            for (int b = 0; b < MatchState.ButtonCount; b++) if (v == 1 << b) return b;
            throw new System.ArgumentException($"{button} is not a single tracked button.");
        }

        /// <summary>فيه ضغطة محفوظة (ما انستهلكت) عمرها أقل من نافذة الحفظ؟</summary>
        public static bool HasBufferedPress(MatchState state, MatchConfig config, int controller, InputButtons button)
        {
            int t = state.PressTick[MatchState.ButtonSlot(controller, IndexOf(button))];
            return t != MatchState.Never && state.Tick - t < config.TicksFor(config.Controls.InputBufferTime);
        }

        /// <summary>يستهلك الضغطة المحفوظة عشان ما تنفذ فعلين بضغطة وحدة.</summary>
        public static void ConsumePress(MatchState state, int controller, InputButtons button) =>
            state.PressTick[MatchState.ButtonSlot(controller, IndexOf(button))] = MatchState.Never;

        public static bool IsHeld(MatchState state, int controller, InputButtons button) =>
            (state.HeldButtons[controller] & button) != 0;

        /// <summary>كم خطوة صار الزر ممسوك (0 لو مو ممسوك).</summary>
        public static int HeldTicks(MatchState state, int controller, InputButtons button)
        {
            int start = state.HoldStartTick[MatchState.ButtonSlot(controller, IndexOf(button))];
            return start == MatchState.Never ? 0 : state.Tick - start + 1;
        }

        /// <summary>انفلت الزر في هذي الخطوة بالذات؟</summary>
        public static bool ReleasedThisTick(MatchState state, int controller, InputButtons button) =>
            state.ReleaseTick[MatchState.ButtonSlot(controller, IndexOf(button))] == state.Tick;
    }
}
