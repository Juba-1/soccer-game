using Game.Presentation.Diagnostics;
using Game.Presentation.Hud;
using Game.Presentation.Input;
using Game.Presentation.Net;
using Game.Presentation.View;
using Game.Presentation.View.Art;
using Game.Presentation.View.Fx;
using Game.Simulation;
using Game.Simulation.AI;
using Game.Simulation.Config;
using Game.Simulation.Input;
using Game.Simulation.State;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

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
        private const int CpuControllerSlot = 1;
        private const int HumanControllerSlot = 0;
        /// <summary>بعد صافرة النهاية: ثانيتين للشعار والاحتفال، بعدها تطلع قائمة النهاية.</summary>
        private const float FullTimeMenuDelay = 2f;

        private MatchSimulation _simulation;
        private MatchState _previous;
        private MatchView _view;
        private CameraRig _camera;
        private DebugOverlay _overlay;
        private LocalInputReader _input;
        private TouchControls _touch;
        private CpuController _cpu;
        /// <summary>الكمبيوتر يلعب الجهتين: خلف القائمة الرئيسية، أو بـ?demo=1 للصور في CI.</summary>
        private CpuController _demoCpu;
        private MatchHud _hud;
        private GameMenu _menu;
        /// <summary>الواجهة قبل المباراة (العنوان، الرئيسية، الاختيار، اللوبي). موجودة في مشهد القائمة بس (D-079).</summary>
        private FrontEnd _front;
        private ArenaPostFx _post;
        private bool _worldHidden;
        private int _worldMask;
        /// <summary>المباراة الأونلاين جت من اللوبي: "العب مرة ثانية" يرجع لنفس الغرفة في اللوبي.</summary>
        private bool _fromLobby;
        private static bool _screenOptionUsed;
        private VfxDirector _vfx;
        /// <summary>?fxdemo=: لقطة مؤثرات مبرمجة للصور (D-080). المحاكاة واقفة طول ما هي شغالة.</summary>
        private FxDemo _fxDemo;
        /// <summary>?showcase=: صف الشخصيات للصور (D-081). المباراة مخفية وواقفة.</summary>
        private RosterShowcase _showcase;
        private MatchAudio _audio;
        private OffscreenMarkers _markers;
        private double _accumulator;
        private double _tickDuration;
        private float _fullTimeAt = -1f;
        private ulong _seed;
        /// <summary>
        /// بعد "العب" و"كمّل": الأزرار اللي كانت مضغوطة وقت الرجوع ما تدخل المباراة لين تنرفع، كل زر لحاله
        /// (فما تطلع تمريرة بالغلط). زر كانت المحاكاة شايفته مضغوط قبل الإيقاف (شحن تسديدة) يكمل عادي.
        /// </summary>
        private InputButtons _swallowMask;
        private bool _armSwallow = true;
        private CpuLevel _cpuLevel;
        /// <summary>معلومات المطور (إطارات، بصمة، الأزرار) مخفية، وتطلع بـF1.</summary>
        private bool _showDebug;

        private bool InMenuScreen => GameSession.Current == GameSession.Mode.Menu;
        private bool IsOnline => _online != null;

        /// <summary>الحالة اللي نرسمها: المحاكاة المحلية، أو جلسة الأونلاين لما تبدأ.</summary>
        private MatchState State => _online?.Session != null ? _online.Session.State : _simulation.State;
        private MatchConfig Config => _simulation.Config;

        /// <summary>يد اللاعب على هالجهاز: 0 محلياً، وفي الأونلاين اللي يعطيها الخادم.</summary>
        private int _localSlot = HumanControllerSlot;
        private OnlineMatch _online;
        private bool _onlineStarted;
        private int _waitTicks;
        private CpuController _onlineBot;
        private MatchState _scratch;
        /// <summary>أي قائمة مفتوحة وسط مباراة (إيقاف، إعدادات، أزرار) توقف اللعب.</summary>
        /// <summary>الأونلاين ما يوقف أبداً (الخصم يكمل): القائمة تفتح فوق اللعب واللاعب يوقف مكانه.</summary>
        private bool Paused => !InMenuScreen && !IsOnline && ((_menu.IsOpen && _menu.Current != GameMenu.Page.FullTime) || Portrait || _fxFrozen || _fxDemo != null);
        private bool _fxFrozen;   // ?fxkeys=1 بعد أول F8: اللقطة تتجمد عشان نقارن المؤثرات على نفس الإطار

        /// <summary>جوال واقف: اللعبة توقف لين يلفه بالعرض.</summary>
        private bool Portrait => (_touch.Active || DeviceTier.Low) && Screen.height > Screen.width;

        private void Awake()
        {
            GameSession.ApplyFxGlobals();   // مفاتيح المؤثرات للشيدرات (D-078)
            // تنعيم الحواف (MSAA 4x) على الكمبيوتر: خط حول الشخصيات كان يطلع مسنن. الجوال بدونه (الدقة العالية تكفي، والذاكرة أهم)
            QualitySettings.antiAliasing = DeviceTier.Low ? 0 : 4;
            useGUILayout = false;   // ما نستخدم GUILayout: نوفر مرور Layout كل إطار
#if !UNITY_WEBGL
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Application.isMobilePlatform ? 60 : 144;
#endif
            // الويب: المتصفح يحدد الإيقاع (requestAnimationFrame). تحديد فريمات يدوي هناك يسبب تقطيع.

            var config = MatchConfig.CreateDefault();
            bool online = GameSession.Current == GameSession.Mode.Online;
            // اتصال اللوبي (لو جينا من قائمة الأونلاين): الجلسة جاهزة والتشكيلتين متفق عليها
            var pending = online ? GameSession.PendingOnline : null;
            GameSession.PendingOnline = null;
            // "فيرسس" بيد وحدة: الكيبورد للأول واليد للثاني (D-079)
            Game.Presentation.Input.LocalInputReader.SplitKeyboard = GameSession.Current == GameSession.Mode.Match
                && GameSession.Play == GameSession.PlayMode.Versus && !GameSession.Spectating && !LaunchOptions.Demo;
            config.Rules.HalfDuration = Fixed.FromInt(online ? GameSession.OnlineHalfSeconds : GameSession.HalfSeconds);
            ulong seed = DefaultSeed + (ulong)System.Environment.TickCount % 1000;
            if (LaunchOptions.Demo) seed = DefaultSeed;
            _seed = seed;   // الصور في CI نفس المباراة كل مرة
            _simulation = new MatchSimulation(config, seed);
            _previous = State.Clone();
            _tickDuration = 1.0 / config.TicksPerSecond;

            var theme = ArenaTheme.For(GameSession.Arena);
            // التشكيلتين من قائمة الاختيار (عرض فقط). صور CI (?demo=1) والأونلاين من الرابط بالأطقم الأساسية
            TeamKit[] kits = LaunchOptions.Demo || (online && pending == null) ? null : GameSession.MatchKits;
            _view = new MatchView(config, State, theme, kits);
            var cam = Camera.main;
            var post = cam.gameObject.AddComponent<ArenaPostFx>();
            _post = post;
            post.SetTheme(theme);
            _camera = new CameraRig(cam, config, GameSession.CameraView);
            _camera.ShakeStrength = GameSession.Shake ? 1f : 0f;
            cam.backgroundColor = theme.Background;
            _vfx = new VfxDirector(_view.Root, _view, _view.Kits, theme, post, config.Pitch.HalfLength.ToFloat(), config);
            if (LaunchOptions.Demo) _fxDemo = FxDemo.TryCreate(LaunchOptions.FxDemo, _view, _vfx, State);
            if (LaunchOptions.Demo && !string.IsNullOrEmpty(LaunchOptions.Showcase))
            {
                _showcase = new RosterShowcase(cam, LaunchOptions.Showcase);
                _view.Root.gameObject.SetActive(false);
            }
            if (!InMenuScreen) _audio = new MatchAudio(cam, _view.Root, State.Players.Length, config.Pitch.HalfLength.ToFloat());
            _markers = new OffscreenMarkers(_view.Kits);
            _overlay = new DebugOverlay();
            _input = new LocalInputReader();
            _touch = new TouchControls { ForceVisible = LaunchOptions.ForceTouch };
            _cpuLevel = GameSession.Difficulty;
            _cpu = new CpuController(config, CpuControllerSlot, _cpuLevel, seed);
            if (LaunchOptions.Demo || GameSession.Spectating || InMenuScreen) _demoCpu = new CpuController(config, HumanControllerSlot, CpuLevel.Hard, seed + 7);
            _hud = new MatchHud(_view.Kits);
            _menu = new GameMenu(_view.Kits);
            if (InMenuScreen && !LaunchOptions.Demo) _front = new FrontEnd(_view.Kits);
            if (online)
            {
                _menu.Online = true;
                if (pending != null)
                {
                    // من اللوبي: نفس الاتصال والجلسة، والمباراة تبدأ على طول
                    _online = pending;
                    _online.BeginMatch();
                    _fromLobby = true;
                    _menu.OnlineRoom = GameSession.LobbyRoom;
                }
                else
                {
                    // المحاكاة المحلية للعرض بس لين يجي خصم؛ بعدها جلسة الأونلاين هي اللي تحسب
                    _online = new OnlineMatch(config, GameSession.Room);
                    _menu.OnlineRoom = GameSession.Room;
                    _menu.OnlineStatus = "CONNECTING...";
                    _menu.Open(GameMenu.Page.Online);
                }
            }
            // ?play=1&screen=pause|fulltime: لقطات CI لقوائم المباراة (مرة وحدة بس، مو بعد كل إعادة)
            if (!InMenuScreen && !_screenOptionUsed)
            {
                _screenOptionUsed = true;
                if (LaunchOptions.Screen == "pause") _menu.Open(GameMenu.Page.Pause);
                else if (LaunchOptions.Screen == "fulltime") _menu.Open(GameMenu.Page.FullTime, new[] { 2, 1 });
            }
        }

        private void OnDestroy()
        {
            _online?.Dispose();
            _audio?.Dispose();
        }

        /// <summary>الأونلاين: يقرأ الشبكة، ويحدث صفحة الحالة. يرجع true لو اللعب شغال.</summary>
        private bool UpdateOnline()
        {
            _online.Poll();
            switch (_online.Current)
            {
                case OnlineMatch.Phase.Connecting:
                    _menu.OnlineStatus = "CONNECTING...";
                    return false;
                case OnlineMatch.Phase.Waiting:
                    _menu.OnlineStatus = "WAITING FOR AN OPPONENT";
                    return false;
                case OnlineMatch.Phase.Failed:
                    _menu.OnlineStatus = _online.Error;
                    // بعد الصافرة: الخصم طلع (ضغط "العب مرة ثانية") = تبقى شاشة النهاية، وسطر الحالة يبين
                    if (State.Phase == MatchPhase.FullTime) { _menu.OnlineFailed = true; return false; }
                    if (!_menu.OnlineFailed || _menu.Current != GameMenu.Page.Online)
                    {
                        _menu.OnlineFailed = true;
                        _menu.Open(GameMenu.Page.Online);   // يعيد بناء الصفحة مع "العب مرة ثانية"
                    }
                    return false;
            }
            if (!_onlineStarted)
            {
                _onlineStarted = true;
                _localSlot = _online.LocalSlot;
                _camera.LocalSlot = _localSlot;
                _previous = State.Clone();
                _accumulator = 0;
                _armSwallow = true;
                if (_menu.Current == GameMenu.Page.Online) _menu.Close();
                _hud.ShowNotice("YOU ARE " + _view.Kits[_localSlot].Name.ToUpperInvariant());
                if (LaunchOptions.Bot) _onlineBot = new CpuController(Config, _localSlot, CpuLevel.Hard, 99UL + (ulong)_localSlot);
            }
            return true;
        }

        private void Update()
        {
            TickFrameTime();
            if (_showcase != null) { _showcase.Update(); return; }
            if (_front != null)
            {
                if (HandleFront(_front.Update())) return;
                // الواجهة تغطي الشاشة: ما نرسم الملعب ولا نشغل مباراة العرض (أخف على الجوال)
                SetWorldVisible(!_front.CoversScreen);
                if (_front.CoversScreen)
                {
                    _touch.Reset();
                    _overlay.CountFrame(Time.unscaledDeltaTime);
                    return;
                }
            }
            if (_menu.IsOpen || Portrait) _touch.Reset(); else _touch.Poll();
            if (!Portrait && HandleMenu()) return;   // المشهد يتحمّل من جديد
            if (_menu.IsOpen) _touch.Reset();
            bool onlineLive = IsOnline && UpdateOnline();
            var st = State;
            // "معي الكرة": أحملها، أو جاية لي (تسديدة أو تمريرة على طول)، فالأزرار تكون أزرار هجوم
            int me = st.ControlledPlayer[_localSlot];
            _touch.HasBall = (st.Ball.IsCarried && st.Ball.CarrierIndex == me)
                || Game.Simulation.Systems.SwitchSystem.BallComingTo(st, Config, me)
                || Game.Simulation.Systems.KillerKickSystem.IsReceiver(st, me);

            if (IsOnline)
            {
                if (onlineLive) StepOnline();
            }
            else if (!Paused)
            {
                _accumulator += Time.unscaledDeltaTime;
                int ticks = 0;
                while (_accumulator >= _tickDuration && ticks < MaxTicksPerFrame)
                {
                    // المدخلات تنقرأ لكل خطوة، فما تضيع ضغطة بين الإطارات
                    var input = _input.Read();
                    var human = LocalInputReader.Combine(input[HumanControllerSlot], _touch.Read());
                    if (_armSwallow)
                    {
                        _swallowMask = human.Buttons & ~State.HeldButtons[HumanControllerSlot];
                        _armSwallow = false;
                    }
                    _swallowMask &= human.Buttons;   // الزر يطلع من القناع أول ما ينرفع
                    human.Buttons &= ~_swallowMask;
                    input[HumanControllerSlot] = human;
                    for (int c = 0; c < FrameInput.MaxControllers; c++) input[c] = CameraRelativeInput.Rotate(input[c], _camera.YawDegrees);
                    if (SecondIsCpu) input[CpuControllerSlot] = _cpu.Decide(State);
                    if (_demoCpu != null) input[HumanControllerSlot] = _demoCpu.Decide(State);
                    _previous.CopyFrom(State);
                    _simulation.Step(input);
                    _accumulator -= _tickDuration;
                    ticks++;
                }
                if (ticks == MaxTicksPerFrame) _accumulator = 0;
            }
            Time.timeScale = Paused && (_fxDemo == null || _fxDemo.Frozen) ? 0f : 1f;   // الجزيئات تتجمد مع الإيقاف

            float alpha = Mathf.Clamp01((float)(_accumulator / _tickDuration));
            _view.EndLineup();
            _view.Render(_previous, State, alpha, _fxDemo != null ? _fxDemo.Delta : Paused ? 0f : Time.unscaledDeltaTime);
            _audio?.Update(State, Paused || (IsOnline && !onlineLive), Time.unscaledDeltaTime);
            if (_fxDemo != null) _fxDemo.Update();
            else if (!Paused) _vfx.Update(State, Time.unscaledDeltaTime);
            if (!_menu.IsOpen && _input.CameraCyclePressed()) CycleCamera();
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) _showDebug = !_showDebug;
            _camera.Update(State, _view, _fxDemo != null ? _fxDemo.CameraDelta : Paused ? 0f : Time.unscaledDeltaTime);
            if (InMenuScreen) _camera.FrameAttractMode(_view);
            _overlay.CountFrame(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// خطوات الأونلاين: نفس الإيقاع الثابت (60/ث)، بس كل خطوة تمر بجلسة الـRollback.
        /// لو الجلسة قالت انتظر (متقدمين على الخصم)، الوقت يتجمع وما نتقدم. القائمة مفتوحة = لاعبنا واقف.
        /// </summary>
        private void StepOnline()
        {
            var session = _online.Session;
            _accumulator = System.Math.Min(_accumulator + Time.unscaledDeltaTime, _tickDuration * MaxTicksPerFrame);
            int ticks = 0;
            while (_accumulator >= _tickDuration && ticks < MaxTicksPerFrame)
            {
                if (_waitTicks > 0) { _waitTicks--; _accumulator -= _tickDuration; ticks++; continue; }   // مزامنة الوقت
                var keys = _input.Read();
                var human = _menu.IsOpen ? default(Game.Simulation.Input.PlayerInput) : LocalInputReader.Combine(keys[HumanControllerSlot], _touch.Read());
                if (!_online.PeerVerified) human = default;   // ما نلعب لين نتأكد إن الخصم نفس النسخة
                else if (_onlineBot != null) human = _onlineBot.Decide(session.State);
                if (_armSwallow)
                {
                    _swallowMask = human.Buttons & ~session.State.HeldButtons[_localSlot];
                    _armSwallow = false;
                }
                _swallowMask &= human.Buttons;
                human.Buttons &= ~_swallowMask;
                var frame = new FrameInput();
                frame[_localSlot] = CameraRelativeInput.Rotate(human, _camera.YawDegrees);
                if (_scratch == null) _scratch = session.State.Clone(); else _scratch.CopyFrom(session.State);
                if (!session.AdvanceFrame(frame)) break;   // ننتظر الخصم: نفس المدخلات تنعاد الإطار الجاي
                _previous.CopyFrom(_scratch);              // الرسم بين آخر إطارين تقدمنا فيهم فعلاً
                _online.MarkAdvanced();
                _waitTicks += session.TakeRecommendedWait();
                _accumulator -= _tickDuration;
                ticks++;
            }
            _online.Flush();
        }

        /// <summary>القوائم: فتح الإيقاف، قائمة النهاية، وتنفيذ أوامر القائمة.</summary>
        /// <summary>يرجع true لو المشهد بيتحمّل من جديد (ما نكمل الإطار).</summary>
        private bool HandleMenu()
        {
            bool inMatch = !InMenuScreen && !LaunchOptions.Demo;
            if (inMatch && !_menu.IsOpen)
            {
                if (_input.PausePressed() || _touch.PausePressed) _menu.Open(GameMenu.Page.Pause);
                if (State.Phase == MatchPhase.FullTime)
                {
                    if (_fullTimeAt < 0f) _fullTimeAt = Time.unscaledTime;
                    else if (Time.unscaledTime - _fullTimeAt > FullTimeMenuDelay) _menu.Open(GameMenu.Page.FullTime, State.Score);
                }
            }
            // خلف القائمة الرئيسية: مباراة العرض تبدأ من جديد لما تخلص
            if (InMenuScreen && State.Phase == MatchPhase.FullTime)
            {
                if (_fullTimeAt < 0f) _fullTimeAt = Time.unscaledTime;
                else if (Time.unscaledTime - _fullTimeAt > 4f && _front != null && _front.Idle && _front.IdleSeconds > 4f)
                {
                    Reload();
                    return true;
                }
            }
            // الإعدادات اللي تتغير وسط المباراة تنطبق فوراً (الكاميرا والاهتزاز)
            if (_menu.IsOpen && _camera.Mode != GameSession.CameraView) _camera.SetMode(GameSession.CameraView);
            _camera.ShakeStrength = GameSession.Shake ? 1f : 0f;

            var command = _menu.Update();
            switch (command)
            {
                case GameMenu.Command.Quit:
                    GameSession.Save();
                    Application.Quit();
                    return true;
                case GameMenu.Command.Restart:
                    if (_fromLobby) { BackToLobby(); return true; }
                    // الأونلاين: "إعادة" = ندخل نفس الغرفة من جديد (الخصم يضغط إعادة كمان)
                    if (!IsOnline) GameSession.Current = GameSession.Mode.Match;
                    Reload();
                    return true;
                case GameMenu.Command.ChangeSquad:
                    // نرجع لقائمة اختيار الشخصيات بنفس النوع (الأونلاين: نفس الغرفة)
                    GameSession.Spectating = false;
                    GameSession.Current = GameSession.Mode.Menu;
                    GameSession.FrontEndStart = _fromLobby ? "lobby" : IsOnline ? "online" : "select";
                    Reload();
                    return true;
                case GameMenu.Command.PlayOnline:
                    if (_fromLobby) { BackToLobby(); return true; }
                    GameSession.Spectating = false;
                    GameSession.Current = GameSession.Mode.Online;
                    Reload();
                    return true;
                case GameMenu.Command.Resume:
                    _menu.Close();
                    _armSwallow = true;
                    GameSession.Save();
                    // الصعوبة تنطبق على طول، والكمبيوتر يكمل خطته بدون ما يرجع من الصفر
                    if (GameSession.Difficulty != _cpuLevel) { _cpuLevel = GameSession.Difficulty; _cpu.SetLevel(_cpuLevel); }
                    break;
                case GameMenu.Command.MainMenu:
                    GameSession.Spectating = false;
                    GameSession.Current = GameSession.Mode.Menu;
                    GameSession.FrontEndStart = "main";
                    Reload();
                    return true;
            }
            return false;
        }

        /// <summary>اللاعب 2 يلعبه الكمبيوتر: مباراة سريعة، أو فيرسس بدون جهاز ثاني، أو مباراة العرض.</summary>
        private bool SecondIsCpu => _demoCpu != null || GameSession.Play != GameSession.PlayMode.Versus || !_input.SecondPlayerPresent;

        /// <summary>أوامر الواجهة: تبدأ مباراة محلية أو أونلاين (التشكيلتين صارت في GameSession).</summary>
        private bool HandleFront(FrontEnd.Command command)
        {
            switch (command)
            {
                case FrontEnd.Command.StartMatch:
                    GameSession.Spectating = false;
                    GameSession.Current = GameSession.Mode.Match;
                    Reload();
                    return true;
                case FrontEnd.Command.StartOnline:
                    GameSession.Spectating = false;
                    GameSession.Current = GameSession.Mode.Online;
                    Reload();
                    return true;
                case FrontEnd.Command.Quit:
                    GameSession.Save();
                    Application.Quit();
                    return true;
            }
            return false;
        }

        /// <summary>مباراة أونلاين من اللوبي خلصت: نرجع لنفس الغرفة (الخصم يرجع لها كمان).</summary>
        private void BackToLobby()
        {
            GameSession.Spectating = false;
            GameSession.Current = GameSession.Mode.Menu;
            GameSession.FrontEndStart = "lobby";
            Reload();
        }

        /// <summary>تحت الواجهة المرسومة الملعب ما يحتاج يرتسم: الكاميرا ما تشوف شي ووهج الشاشة يوقف.</summary>
        private void SetWorldVisible(bool visible)
        {
            var cam = Camera.main;
            if (cam == null || visible != _worldHidden) return;
            if (!visible) { _worldMask = cam.cullingMask; cam.cullingMask = 0; }
            else cam.cullingMask = _worldMask;
            if (_post != null) _post.enabled = visible;
            _worldHidden = !visible;
        }

        private static void Reload()
        {
            GameSession.Save();
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>
        /// الجوال: لما يطلع من المتصفح أو يقفل الشاشة وسط مباراة، نفتح الإيقاف (سفاري يوقف الوقت أصلاً،
        /// والرجوع بدون إيقاف يعني أهداف ضده ما شافها).
        /// </summary>
        private void OnApplicationFocus(bool focus)
        {
            if (!focus) _touch?.Reset();
            if (focus || _menu == null || InMenuScreen || IsOnline || LaunchOptions.Demo || _menu.IsOpen) return;
            if (State.Phase == MatchPhase.FullTime) return;
            _menu.Open(GameMenu.Page.Pause);
        }

        private void CycleCamera()
        {
            var next = CameraProfile.Next(_camera.Mode);
            _camera.SetMode(next);
            GameSession.CameraView = next;
            GameSession.Save();
            _hud.ShowNotice($"Camera: {GameMenu.CameraName(next)}");
        }

        private void OnGUI()
        {
            if (_showcase != null) return;   // صور الشخصيات بدون واجهة
            bool menuScreen = InMenuScreen && !LaunchOptions.Demo;
            if (!menuScreen)
            {
                if (State.Phase == MatchPhase.Playing || State.Phase == MatchPhase.Kickoff)
                {
                    _markers.TouchMode = _touch.Active;
                    _markers.Draw(Camera.main, State, _view);
                }
                _hud.TouchMode = _touch.Active;
                _hud.Draw(State, Config, !IsOnline && SecondIsCpu);
                if (!_menu.IsOpen) _touch.Draw();
            }
            if (menuScreen && _front != null) _front.Draw();
            _menu.Draw();
            _touch.DrawRotateHint();
            if (_showDebug) _overlay.Draw(State, Config.TicksPerSecond);
            if (IsOnline && _online.StalledSeconds > 0.5f && !_menu.IsOpen) _hud.DrawWaiting();
            if (LaunchOptions.ShowFps && Event.current.type == EventType.Repaint) DrawFrameTime();
        }

        // ?fps=1: متوسط زمن الإطار لكل ثانية في الزاوية (لقياس كل مؤثر على جوال حقيقي، D-078)
        private float _fpsAccum; private int _fpsFrames; private string _fpsText = "";
        private GUIStyle _fpsStyle;
        private void TickFrameTime()
        {
            // ?fxkeys=1: F8 يجمد اللقطة ويقلب كل المؤثرات (مقارنة نفس الإطار بالصور، D-078). F1 للمطور.
            if (LaunchOptions.FxKeys)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && kb.f8Key.wasPressedThisFrame)
                {
                    _fxFrozen = true;
                    GameSession.Effects = GameSession.Effects == VisualFx.None ? VisualFx.All : VisualFx.None;
                }
            }
            if (!LaunchOptions.ShowFps) return;
            _fpsAccum += Time.unscaledDeltaTime; _fpsFrames++;
            if (_fpsAccum >= 1f)
            {
                float ms = _fpsAccum * 1000f / _fpsFrames;
                _fpsText = $"{ms:0.0} ms  {1000f / ms:0} fps";
                _fpsAccum = 0f; _fpsFrames = 0;
            }
        }
        private void DrawFrameTime()
        {
            _fpsStyle ??= new GUIStyle { fontSize = Mathf.RoundToInt(Screen.height * 0.03f), normal = { textColor = Color.yellow } };
            GUI.Label(new Rect(Screen.width * 0.42f, Screen.height * 0.93f, Screen.width * 0.3f, Screen.height * 0.06f), _fpsText, _fpsStyle);
        }
    }
}
