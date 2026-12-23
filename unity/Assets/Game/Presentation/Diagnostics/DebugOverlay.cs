using Game.Simulation.State;
using UnityEngine;

namespace Game.Presentation.Diagnostics
{
    /// <summary>
    /// شاشة معلومات المطور: إطارات العرض، وخطوة المحاكاة، وبصمة الحالة.
    /// البصمة تفيد في الأونلاين: لو اختلفت بين جهازين في نفس الخطوة = عدم تزامن.
    /// </summary>
    public sealed class DebugOverlay
    {
        private float _fpsTimer;
        private int _framesThisSecond;
        private int _fps;
        private GUIStyle _style;

        public void CountFrame(float unscaledDeltaTime)
        {
            _framesThisSecond++;
            _fpsTimer += unscaledDeltaTime;
            if (_fpsTimer < 1f) return;
            _fps = _framesThisSecond;
            _framesThisSecond = 0;
            _fpsTimer -= 1f;
        }

        public void Draw(MatchState state, int ticksPerSecond)
        {
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                _style.normal.textColor = Color.white;
            }
            // GUI عادي (بدون GUILayout): MatchRunner يطفي مرور Layout
            float y = Screen.height - 84;
            GUI.Label(new Rect(16, y, 1200, 24), $"FPS {_fps} (uncapped)   Tick {state.Tick} ({ticksPerSecond}/s)   Hash {state.ComputeHash():X16}", _style);
            string carrier = state.Ball.IsCarried ? $"P{state.Ball.CarrierIndex}" : "free";
            GUI.Label(new Rect(16, y + 24, 1200, 24), $"Ball: {carrier}   Pad: A/Cross pass·switch  X/Square shoot·hit  B/Circle deke·slide  Y/Triangle spin·dodge  RT/R2 turbo  LT/L2 power  R-stick switch", _style);
            GUI.Label(new Rect(16, y + 48, 1200, 24), "Keys: WASD move  J pass·switch  K shoot·hit  L deke·slide  I spin·dodge  Shift turbo  Space power  arrows switch", _style);
        }
    }
}
