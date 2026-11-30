using Game.Simulation.Core;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// نقطة البداية مؤقتاً (المرحلة 0). تثبت إن:
    /// 1. المحاكاة تمشي بخطوات ثابتة (60/ث) مهما كان عدد إطارات العرض.
    /// 2. العرض بدون سقف للإطارات (قرار D-015).
    /// تنستبدل بمشهد المباراة في المرحلة 3.
    /// </summary>
    public sealed class Bootstrap : MonoBehaviour
    {
        private const int TicksPerSecond = 60;   // ينتقل لملف إعدادات مع أول نظام لعب
        private const int MaxTicksPerFrame = 8;  // حماية من "دوامة الموت" لو الجهاز علّق

        private SimClock _clock;
        private DeterministicRandom _rng;
        private double _accumulator;
        private float _fpsTimer;
        private int _framesThisSecond;
        private int _fps;
        private GUIStyle _style;

        private void Awake()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1; // بدون سقف
            _clock = new SimClock(TicksPerSecond);
            _rng = new DeterministicRandom(12345);
        }

        private void Update()
        {
            _accumulator += Time.unscaledDeltaTime;
            double step = 1.0 / TicksPerSecond;
            int ticks = 0;
            while (_accumulator >= step && ticks < MaxTicksPerFrame)
            {
                _rng.NextULong();
                _clock.Advance();
                _accumulator -= step;
                ticks++;
            }
            if (ticks == MaxTicksPerFrame) _accumulator = 0;

            _framesThisSecond++;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 1f)
            {
                _fps = _framesThisSecond;
                _framesThisSecond = 0;
                _fpsTimer -= 1f;
            }
        }

        private void OnGUI()
        {
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontSize = 28 };
                _style.normal.textColor = Color.white;
            }
            GUILayout.BeginArea(new Rect(24, 24, 900, 400));
            GUILayout.Label("soccer-game · Phase 0", _style);
            GUILayout.Label($"Render FPS: {_fps}   (uncapped)", _style);
            GUILayout.Label($"Sim ticks: {_clock.Tick}   ({TicksPerSecond}/s fixed)", _style);
            GUILayout.Label($"Sim time: {_clock.ElapsedSeconds}s", _style);
            GUILayout.Label($"RNG state: {_rng.State:X16}", _style);
            GUILayout.EndArea();
        }
    }
}
