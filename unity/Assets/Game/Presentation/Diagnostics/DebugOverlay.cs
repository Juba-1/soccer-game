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
            GUILayout.BeginArea(new Rect(16, Screen.height - 64, 1200, 60));
            GUILayout.Label($"FPS {_fps} (uncapped)   Tick {state.Tick} ({ticksPerSecond}/s)   Hash {state.ComputeHash():X16}", _style);
            string carrier = state.Ball.IsCarried ? $"P{state.Ball.CarrierIndex}" : "free";
            GUILayout.Label($"Ball: {carrier}   Pad: A/Cross pass+switch, X/Square shoot (hold = charge), RT/R2 turbo, right stick switch   Keys: WASD, J pass, K shoot, Shift turbo, arrows switch", _style);
            GUILayout.EndArea();
        }
    }
}
