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
                _style = new GUIStyle(GUI.skin.label) { fontSize = 20 };
                _style.normal.textColor = Color.white;
            }
            GUILayout.BeginArea(new Rect(16, 12, 900, 200));
            GUILayout.Label($"FPS {_fps} (uncapped)   Tick {state.Tick} ({ticksPerSecond}/s)   Hash {state.ComputeHash():X16}", _style);
            string carrier = state.Ball.IsCarried ? $"P{state.Ball.CarrierIndex}" : "free";
            GUILayout.Label($"Ball: {carrier}   Gamepad (Xbox/PS) or keyboard: WASD move, Shift turbo, J pass, K shoot", _style);
            GUILayout.EndArea();
        }
    }
}
