using Game.Simulation.Input;
using UnityEngine;

namespace Game.Presentation.Input
{
    /// <summary>
    /// يحول الكيبورد لمدخلات المحاكاة. مؤقت للنموذج الأولي؛ يد التحكم وتخصيص الأزرار يجون لاحقاً
    /// في نفس المكان، والمحاكاة ما تتغير لأنها تشوف PlayerInput بس.
    /// اللاعب 1: WASD + Shift يسار (تيربو).  اللاعب 2: الأسهم + Shift يمين.
    /// </summary>
    public static class KeyboardInputSource
    {
#if !ENABLE_LEGACY_INPUT_MANAGER
        private static bool _warned;
#endif

        public static FrameInput Read()
        {
            var frame = new FrameInput();
#if ENABLE_LEGACY_INPUT_MANAGER
            frame[0] = ReadPlayer(KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D, KeyCode.LeftShift);
            frame[1] = ReadPlayer(KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.RightShift);
#else
            if (!_warned)
            {
                _warned = true;
                UnityEngine.Debug.LogError("KeyboardInputSource: legacy input manager is disabled; keyboard input unavailable.");
            }
#endif
            return frame;
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        private static PlayerInput ReadPlayer(KeyCode up, KeyCode down, KeyCode left, KeyCode right, KeyCode turbo)
        {
            int x = (UnityEngine.Input.GetKey(right) ? PlayerInput.AxisMax : 0) - (UnityEngine.Input.GetKey(left) ? PlayerInput.AxisMax : 0);
            int y = (UnityEngine.Input.GetKey(up) ? PlayerInput.AxisMax : 0) - (UnityEngine.Input.GetKey(down) ? PlayerInput.AxisMax : 0);
            var buttons = UnityEngine.Input.GetKey(turbo) ? InputButtons.Turbo : InputButtons.None;
            return new PlayerInput((sbyte)x, (sbyte)y, buttons);
        }
#endif
    }
}
