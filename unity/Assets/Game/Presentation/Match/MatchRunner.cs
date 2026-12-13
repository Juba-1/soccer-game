using Game.Presentation.Diagnostics;
using Game.Presentation.Hud;
using Game.Presentation.Input;
using Game.Presentation.View;
using Game.Presentation.View.Art;
using Game.Presentation.View.Fx;
using Game.Simulation;
using Game.Simulation.AI;
using Game.Simulation.Config;
using Game.Simulation.Input;
using Game.Simulation.State;
using UnityEngine;
using UnityEngine.InputSystem;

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
        /// <summary>مفتاح جديد مع كاميرا الأركيد (D-059)، عشان الاختيار القديم المحفوظ ما يغطي الافتراضي الجديد.</summary>
        private const string CameraModePref = "camera.mode.v2";
        private const string CameraShakePref = "camera.shake";
        /// <summary>مستوى الكمبيوتر الافتراضي لين تجي قائمة الإعدادات.</summary>
        private const CpuLevel DefaultCpuLevel = CpuLevel.Normal;
        private const int CpuControllerSlot = 1;
        private const int HumanControllerSlot = 0;

        private MatchSimulation _simulation;
        private MatchState _previous;
        private MatchView _view;
        private CameraRig _camera;
        private DebugOverlay _overlay;
        private LocalInputReader _input;
        private CpuController _cpu;
        /// <summary>وضع العرض (?demo=1): الكمبيوتر يلعب الجهتين. للصور والمقاطع في CI، وللعرض على الشاشات.</summary>
        private CpuController _demoCpu;
        private MatchHud _hud;
        private VfxDirector _vfx;
        private OffscreenMarkers _markers;
        private double _accumulator;
        private double _tickDuration;
        /// <summary>معلومات المطور (إطارات، بصمة، الأزرار) مخفية، وتطلع بـF1.</summary>
        private bool _showDebug;

        private void Awake()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1; // بدون سقف

            var config = MatchConfig.CreateDefault();
            _simulation = new MatchSimulation(config, DefaultSeed);
            _previous = _simulation.State.Clone();
            _tickDuration = 1.0 / config.TicksPerSecond;

            var theme = ArenaTheme.For(LaunchOptions.Arena);
            _view = new MatchView(config, _simulation.State, theme);
            var cam = Camera.main;
            var post = cam.gameObject.AddComponent<ArenaPostFx>();
            post.SetTheme(theme);
            int storedMode = LaunchOptions.CameraOverride ?? PlayerPrefs.GetInt(CameraModePref, (int)CameraMode.Arena);
            _camera = new CameraRig(cam, config, CameraProfile.Sanitize(storedMode));
            cam.backgroundColor = theme.Background;
            _vfx = new VfxDirector(_view.Root, _view, _view.Kits, theme, post, config.Pitch.HalfLength.ToFloat());
            _markers = new OffscreenMarkers(_view.Kits);
            if (LaunchOptions.Demo) _demoCpu = new CpuController(config, HumanControllerSlot, DefaultCpuLevel, DefaultSeed + 7);
            _camera.ShakeStrength = Mathf.Clamp01(PlayerPrefs.GetFloat(CameraShakePref, 1f)); // قائمة الإعدادات تكتبه لاحقاً
            _overlay = new DebugOverlay();
            _input = new LocalInputReader();
            _cpu = new CpuController(config, CpuControllerSlot, DefaultCpuLevel, DefaultSeed);
            _hud = new MatchHud(_view.Kits);
        }

        private void Update()
        {
            _accumulator += Time.unscaledDeltaTime;
            int ticks = 0;
            while (_accumulator >= _tickDuration && ticks < MaxTicksPerFrame)
            {
                // المدخلات تنقرأ لكل خطوة، فما تضيع ضغطة بين الإطارات
                var input = _input.Read();
                for (int c = 0; c < FrameInput.MaxControllers; c++) input[c] = CameraRelativeInput.Rotate(input[c], _camera.YawDegrees);
                if (!_input.SecondPlayerPresent) input[CpuControllerSlot] = _cpu.Decide(_simulation.State);
                if (_demoCpu != null) input[HumanControllerSlot] = _demoCpu.Decide(_simulation.State);
                _previous.CopyFrom(_simulation.State);
                _simulation.Step(input);
                _accumulator -= _tickDuration;
                ticks++;
            }
            if (ticks == MaxTicksPerFrame) _accumulator = 0;

            float alpha = (float)(_accumulator / _tickDuration);
            _view.Render(_previous, _simulation.State, alpha, Time.unscaledDeltaTime);
            _vfx.Update(_simulation.State, Time.unscaledDeltaTime);
            if (_input.CameraCyclePressed()) CycleCamera();
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) _showDebug = !_showDebug;
            _camera.Update(_simulation.State, _view, Time.unscaledDeltaTime);
            _overlay.CountFrame(Time.unscaledDeltaTime);
        }

        private void CycleCamera()
        {
            var next = CameraProfile.Next(_camera.Mode);
            _camera.SetMode(next);
            PlayerPrefs.SetInt(CameraModePref, (int)next);
            _hud.ShowNotice($"Camera: {CameraProfile.For(next).Name}");
        }

        private void OnGUI()
        {
            _markers.Draw(Camera.main, _simulation.State, _view);
            _hud.Draw(_simulation.State, _simulation.Config, !_input.SecondPlayerPresent);
            if (_showDebug) _overlay.Draw(_simulation.State, _simulation.Config.TicksPerSecond);
        }
    }
}
