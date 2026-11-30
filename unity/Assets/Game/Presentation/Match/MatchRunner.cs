using Game.Presentation.Diagnostics;
using Game.Presentation.Input;
using Game.Presentation.View;
using Game.Simulation;
using Game.Simulation.Config;
using Game.Simulation.State;
using UnityEngine;

namespace Game.Presentation.Match
{
    /// <summary>
    /// الجسر الوحيد بين Unity والمحاكاة. شغله الوحيد: التوقيت.
    /// كل إطار عرض: يجمع الوقت الحقيقي، ويشغل خطوات محاكاة ثابتة بقدره، ثم يرسم بين آخر خطوتين.
    /// العرض بدون سقف (D-015)، والمحاكاة 60 خطوة بالثانية بالضبط مهما كان الجهاز.
    /// </summary>
    public sealed class MatchRunner : MonoBehaviour
    {
        /// <summary>حماية من "دوامة الموت": لو الجهاز علّق، ما نحاول نلحق أكثر من هذا في إطار واحد.</summary>
        private const int MaxTicksPerFrame = 8;
        private const ulong DefaultSeed = 1;

        private MatchSimulation _simulation;
        private MatchState _previous;
        private MatchView _view;
        private CameraRig _camera;
        private DebugOverlay _overlay;
        private double _accumulator;
        private double _tickDuration;

        private void Awake()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1; // بدون سقف

            var config = MatchConfig.CreateDefault();
            _simulation = new MatchSimulation(config, DefaultSeed);
            _previous = _simulation.State.Clone();
            _tickDuration = 1.0 / config.TicksPerSecond;

            _view = new MatchView(config, _simulation.State);
            _camera = new CameraRig(Camera.main, config.Pitch.HalfLength.ToFloat());
            _overlay = new DebugOverlay();
            CreateLight();
        }

        private void Update()
        {
            _accumulator += Time.unscaledDeltaTime;
            int ticks = 0;
            while (_accumulator >= _tickDuration && ticks < MaxTicksPerFrame)
            {
                // المدخلات تنقرأ لكل خطوة، فما تضيع ضغطة بين الإطارات
                var input = KeyboardInputSource.Read();
                _previous.CopyFrom(_simulation.State);
                _simulation.Step(input);
                _accumulator -= _tickDuration;
                ticks++;
            }
            if (ticks == MaxTicksPerFrame) _accumulator = 0;

            float alpha = (float)(_accumulator / _tickDuration);
            _view.Render(_previous, _simulation.State, alpha);
            _camera.Follow(_view.BallPosition, Time.unscaledDeltaTime);
            _overlay.CountFrame(Time.unscaledDeltaTime);
        }

        private void OnGUI() => _overlay.Draw(_simulation.State, _simulation.Config.TicksPerSecond);

        private static void CreateLight()
        {
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
        }
    }
}
