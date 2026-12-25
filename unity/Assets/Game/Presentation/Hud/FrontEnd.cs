using System.Collections.Generic;
using Game.Presentation.Match;
using Game.Presentation.Net;
using Game.Presentation.View.Art;
using Game.Simulation.AI;
using Game.Simulation.Config;
using UnityEngine;
using Pointer = UnityEngine.InputSystem.Pointer;
using Mouse = UnityEngine.InputSystem.Mouse;

namespace Game.Presentation.Hud
{
    /// <summary>
    /// واجهة اللعبة قبل المباراة (D-079): العنوان ← الرئيسية ← (الصعوبة) ← اختيار الجهة ← اختيار التشكيلة ← شاشة المواجهة ← المباراة.
    /// ثلاث طرق: مباراة سريعة ضد الكمبيوتر، فيرسس محلي (لاعبين)، وأونلاين (غرفة برمز، أو دخول سريع) عبر خادم الترحيل.
    /// كل شي بالكيبورد واليد (كل لاعب بيده) والماوس واللمس. الرسم IMGUI بشكل MenuArt.
    /// النتيجة تنكتب في GameSession (النوع والتشكيلتين)، وMatchRunner يحمّل المباراة لما يجيه الأمر.
    /// </summary>
    public sealed class FrontEnd
    {
        public enum Command { None, StartMatch, StartOnline, Quit }
        private enum Screen { Title, Main, Difficulty, OnlineHub, CodeEntry, Lobby, Side, Squad, Versus }

        private const string Wordmark1 = "FIRE", Wordmark2 = "ICE";
        private const float AttractAfter = 45f;
        private const float VersusSeconds = 2.8f;
        private static readonly char[] CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ".ToCharArray();

        private readonly UiPainter _ui = new UiPainter();
        private readonly MenuInput _in = new MenuInput();
        private readonly GameMenu _sub;
        private Screen _screen = Screen.Title;
        private float _enteredAt;
        private float _lastInput;
        private int _focus;
        private bool _attract;
        private readonly float _createdAt;
        private string _toast; private float _toastAt;

        // الجهات: اللاعب p (0 = هالجهاز/الأول، 1 = الثاني أو الكمبيوتر أو الخصم أونلاين)
        private readonly TeamElement[] _hover = { TeamElement.Fire, TeamElement.Ice };
        private readonly bool[] _sideLocked = new bool[2];
        private bool _p2Joined;
        private float _sideDoneAt = -1f;

        // التشكيلة
        private readonly List<int>[] _order = { new List<int>(3), new List<int>(3) };
        private readonly int[] _cardFocus = new int[2];
        private readonly bool[] _ready = new bool[2];
        private readonly int[][] _skin = { new int[3], new int[3] };
        private float _allReadyAt = -1f;

        // الأونلاين
        private OnlineMatch _lobby;
        private string _room, _code = "";
        private bool _quick;
        private int _quickIndex = 1;

        private struct Hit { public Rect R; public int Kind, A, B; }
        private readonly List<Hit> _hits = new List<Hit>();
        private const int KMenu = 1, KCard = 2, KReady = 3, KSkin = 4, KSide = 5, KKey = 6, KBack = 7, KOpt = 8, KRetry = 9;

        private static bool Touch => DeviceTier.Low || LaunchOptions.ForceTouch || Application.isMobilePlatform;
        private static bool Web =>
#if UNITY_WEBGL && !UNITY_EDITOR
            true;
#else
            false;
#endif
        private float Since => Time.unscaledTime - _enteredAt;
        private float K => DeviceTier.Low ? 0.86f : 1f;
        private int F(float size) => Mathf.RoundToInt(size * K);

        /// <summary>الواجهة تغطي الشاشة كاملة (المباراة الحية وراها ما تحتاج ترتسم).</summary>
        public bool CoversScreen => !_attract;
        /// <summary>على شاشة العنوان أو الرئيسية (مباراة العرض تقدر تعيد نفسها).</summary>
        public bool Idle => _attract || _screen == Screen.Title || _screen == Screen.Main;
        public float IdleSeconds => Time.unscaledTime - _lastInput;

        public FrontEnd(TeamKit[] kits)
        {
            _sub = new GameMenu(kits);
            _createdAt = Time.unscaledTime;
            _lastInput = Time.unscaledTime;
            LocalInputReader_Split(false);
            var p1 = GameSession.Squads[0];
            _hover[0] = p1.Element;
            _hover[1] = SquadPick.Other(p1.Element);

            string start = LaunchOptions.Screen ?? GameSession.FrontEndStart;
            GameSession.FrontEndStart = null;
            if (start == null && GameSession.TitleSeen) start = "main";
            GameSession.TitleSeen = true;
            Begin(start);
        }

        private static void LocalInputReader_Split(bool on) => Game.Presentation.Input.LocalInputReader.SplitKeyboard = on;

        /// <summary>يفتح شاشة البداية (من الرابط ?screen= أو بعد الرجوع من مباراة).</summary>
        private void Begin(string start)
        {
            switch (start)
            {
                case "main": Go(Screen.Main); break;
                case "difficulty": GameSession.Play = GameSession.PlayMode.Quick; Go(Screen.Difficulty); _focus = (int)GameSession.Difficulty; break;
                case "online": Go(Screen.OnlineHub); break;
                case "code": Go(Screen.CodeEntry); _code = LaunchOptions.Value("code")?.ToUpperInvariant() ?? "KQ"; break;
                case "side":
                    if (LaunchOptions.Value("mode") == "versus") { GameSession.Play = GameSession.PlayMode.Versus; _p2Joined = true; }
                    else GameSession.Play = GameSession.PlayMode.Quick;
                    EnterSide();
                    break;
                case "select":
                    if (LaunchOptions.Screen == "select")
                    {
                        // لقطة CI: مباراة سريعة، اللاعب الأول نار واختار قائده، والتركيز على الثانية
                        GameSession.Play = GameSession.PlayMode.Quick;
                        _hover[0] = TeamElement.Fire; _hover[1] = TeamElement.Ice;
                        EnterSquad();
                        _order[0].Add(1); _cardFocus[0] = 0;
                    }
                    else
                    {
                        // "غير الشخصيات" بعد مباراة: نفس النوع ونفس الجهات
                        _hover[0] = GameSession.Squads[0].Element;
                        _hover[1] = GameSession.Squads[1].Element;
                        if (GameSession.Play == GameSession.PlayMode.Online) Go(Screen.OnlineHub);
                        else { _p2Joined = GameSession.Play == GameSession.PlayMode.Versus; EnterSquad(); }
                    }
                    break;
                case "vs":
                    GameSession.Play = GameSession.PlayMode.Quick;
                    GameSession.Squads[0] = SquadPick.Default(TeamElement.Fire);
                    GameSession.Squads[0].Order[0] = 1; GameSession.Squads[0].Order[1] = 0;
                    GameSession.Squads[1] = SquadPick.Default(TeamElement.Ice);
                    Go(Screen.Versus);
                    _versusNoStart = LaunchOptions.Screen == "vs";
                    break;
                case "lobby":
                    if (!string.IsNullOrEmpty(GameSession.LobbyRoom)) { Connect(GameSession.LobbyRoom, GameSession.LobbyRoom.StartsWith("quick")); break; }
                    Go(Screen.OnlineHub);
                    break;
                default: Go(Screen.Title); break;
            }
        }

        private bool _versusNoStart;

        private void Go(Screen s)
        {
            _screen = s;
            _enteredAt = Time.unscaledTime;
            _focus = 0;
            _in.TypingMode = s == Screen.CodeEntry;
        }

        // ───────────────────────── التحديث ─────────────────────────

        public Command Update()
        {
            if (_lobby != null) PollLobby();
            if (_sub.IsOpen)
            {
                _sub.Update();
                if (!_sub.IsOpen) { _lastInput = Time.unscaledTime; MenuSfx.Play(MenuSfx.Cue.Back); }
                return Command.None;
            }
            if (Time.unscaledTime - _createdAt < 0.25f) return Command.None;   // ضغطة الرجوع من المباراة ما تختار شي

            var a = _in.Read(0);
            var b = _in.Read(1);
            bool pointer = PointerPressed(out Vector2 pp);
            if (a.Any || b.Any || pointer) _lastInput = Time.unscaledTime;

            if (_attract)
            {
                if (MenuInput.AnyPressed()) { _attract = false; Go(Screen.Title); }
                return Command.None;
            }
            HoverFromMouse();

            switch (_screen)
            {
                case Screen.Title:
                    if (IdleSeconds > AttractAfter) { _attract = true; return Command.None; }
                    if (Since > 0.4f && MenuInput.AnyPressed()) { MenuSfx.Play(MenuSfx.Cue.Confirm); Go(Screen.Main); }
                    break;
                case Screen.Main: return UpdateMain(a, pointer, pp);
                case Screen.Difficulty: UpdateDifficulty(a, pointer, pp); break;
                case Screen.OnlineHub: UpdateHub(a, pointer, pp); break;
                case Screen.CodeEntry: UpdateCode(a, pointer, pp); break;
                case Screen.Lobby: UpdateLobbyScreen(a, pointer, pp); break;
                case Screen.Side: UpdateSide(a, b, pointer, pp); break;
                case Screen.Squad: UpdateSquad(a, b, pointer, pp); break;
                case Screen.Versus:
                    if (Since > VersusSeconds && !_versusNoStart)
                    {
                        if (GameSession.Play != GameSession.PlayMode.Online) return Command.StartMatch;
                        if (_lobby == null) { Go(Screen.OnlineHub); break; }
                        // نفس الاتصال يكمل في المباراة
                        GameSession.PendingOnline = _lobby;
                        GameSession.LobbyRoom = _room;
                        _lobby = null;
                        return Command.StartOnline;
                    }
                    break;
            }
            return Command.None;
        }

        private bool PointerPressed(out Vector2 p)
        {
            var ptr = Pointer.current;
            p = default;
            if (ptr == null || !ptr.press.wasPressedThisFrame) return false;
            p = _ui.FromScreen(ptr.position.ReadValue());
            return true;
        }

        /// <summary>أعلى منطقة ضغط تحت النقطة (آخر شي انرسم فوق).</summary>
        private bool HitAt(Vector2 p, out Hit hit)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
                if (_hits[i].R.Contains(p)) { hit = _hits[i]; return true; }
            hit = default;
            return false;
        }

        private void HoverFromMouse()
        {
            if (!(Pointer.current is Mouse m) || m.delta.ReadValue().sqrMagnitude <= 0f) return;
            if (!HitAt(_ui.FromScreen(m.position.ReadValue()), out var h)) return;
            if (h.Kind == KMenu || h.Kind == KKey || h.Kind == KOpt) { if (_focus != h.A) { _focus = h.A; MenuSfx.Play(MenuSfx.Cue.Move, 0.5f); } }
            else if (h.Kind == KCard && Owner(h.A) == 0 && _cardFocus[0] != h.B) { _cardFocus[0] = h.B; MenuSfx.Play(MenuSfx.Cue.Move, 0.5f); }
            else if (h.Kind == KSide && CanSteerSide(0)) _hover[0] = h.A == 0 ? TeamElement.Fire : TeamElement.Ice;
        }

        private void Move(ref int focus, int delta, int count)
        {
            if (delta == 0 || count <= 0) return;
            focus = ((focus + delta) % count + count) % count;
            MenuSfx.Play(MenuSfx.Cue.Move);
        }

        // ── الرئيسية ──
        private enum MainItem { Quick, Versus, Online, Settings, Controls, Quit }
        private readonly List<MainItem> _mainItems = new List<MainItem>();

        private List<MainItem> MainItems()
        {
            _mainItems.Clear();
            _mainItems.Add(MainItem.Quick);
            _mainItems.Add(MainItem.Versus);
            _mainItems.Add(MainItem.Online);
            _mainItems.Add(MainItem.Settings);
            _mainItems.Add(MainItem.Controls);
#if UNITY_STANDALONE && !UNITY_EDITOR
            _mainItems.Add(MainItem.Quit);
#endif
            return _mainItems;
        }

        private Command UpdateMain(MenuInput.Nav a, bool pointer, Vector2 pp)
        {
            var items = MainItems();
            Move(ref _focus, a.Y, items.Count);
            bool pick = a.Confirm;
            if (pointer && HitAt(pp, out var h) && h.Kind == KMenu) { _focus = h.A; pick = true; }
            if (a.Back) { MenuSfx.Play(MenuSfx.Cue.Back); Go(Screen.Title); return Command.None; }
            if (!pick) return Command.None;
            MenuSfx.Play(MenuSfx.Cue.Confirm);
            switch (items[_focus])
            {
                case MainItem.Quick:
                    GameSession.Play = GameSession.PlayMode.Quick;
                    Go(Screen.Difficulty);
                    _focus = (int)GameSession.Difficulty;
                    break;
                case MainItem.Versus:
                    // الجوال بدون يد: فيرسس = ضد الكمبيوتر (ما فيه جهاز للاعب الثاني)
                    bool pads = UnityEngine.InputSystem.Gamepad.all.Count > 0;
                    GameSession.Play = Touch && !pads ? GameSession.PlayMode.Quick : GameSession.PlayMode.Versus;
                    if (GameSession.Play == GameSession.PlayMode.Quick) { Go(Screen.Difficulty); _focus = (int)GameSession.Difficulty; }
                    else EnterSide();
                    break;
                case MainItem.Online:
                    Go(Screen.OnlineHub);
                    break;
                case MainItem.Settings: _sub.OpenSub(GameMenu.Page.Settings); break;
                case MainItem.Controls: _sub.OpenSub(GameMenu.Page.Controls); break;
                case MainItem.Quit: return Command.Quit;
            }
            return Command.None;
        }

        // ── الصعوبة ──
        private void UpdateDifficulty(MenuInput.Nav a, bool pointer, Vector2 pp)
        {
            // 0..2 البطاقات، 3 الملعب، 4 مدة الشوط
            if (_focus < 3)
            {
                if (a.X != 0) Move(ref _focus, a.X, 3);
                if (a.Y > 0) { _focus = 3; MenuSfx.Play(MenuSfx.Cue.Move); }
            }
            else
            {
                if (a.Y < 0) { _focus = _focus == 4 ? 3 : (int)GameSession.Difficulty; MenuSfx.Play(MenuSfx.Cue.Move); }
                else if (a.Y > 0 && _focus == 3) { _focus = 4; MenuSfx.Play(MenuSfx.Cue.Move); }
                if (a.X != 0) ChangeOption(_focus, a.X);
            }
            bool pick = a.Confirm;
            if (pointer && HitAt(pp, out var h))
            {
                if (h.Kind == KMenu) { _focus = h.A; pick = true; }
                else if (h.Kind == KOpt) { _focus = h.A; ChangeOption(h.A, h.B); }
                else if (h.Kind == KBack) a.Back = true;
            }
            if (a.Back) { MenuSfx.Play(MenuSfx.Cue.Back); Go(Screen.Main); return; }
            if (!pick) return;
            if (_focus >= 3) { ChangeOption(_focus, 1); return; }
            GameSession.Difficulty = (CpuLevel)_focus;
            MenuSfx.Play(MenuSfx.Cue.Confirm);
            EnterSide();
        }

        private static string ArenaLabel(ArenaKind a) => a == ArenaKind.Fire ? "VOLCANO" : a == ArenaKind.Ice ? "GLACIER" : "CLASSIC";

        private void ChangeOption(int which, int d)
        {
            MenuSfx.Play(MenuSfx.Cue.Move);
            if (which == 3) GameSession.Arena = (ArenaKind)(((int)GameSession.Arena + d % 3 + 3) % 3);
            else
            {
                int i = System.Array.IndexOf(GameSession.HalfOptions, GameSession.HalfSeconds);
                int n = GameSession.HalfOptions.Length;
                GameSession.HalfSeconds = GameSession.HalfOptions[((i + d) % n + n) % n];
            }
        }

        // ── اختيار الجهة ──
        private bool Online => GameSession.Play == GameSession.PlayMode.Online;
        private bool Versus => GameSession.Play == GameSession.PlayMode.Versus;
        private bool Host => _lobby != null && _lobby.LocalSlot == 0;

        private void EnterSide()
        {
            Go(Screen.Side);
            _sideLocked[0] = _sideLocked[1] = false;
            _sideDoneAt = -1f;
            LocalInputReader_Split(Versus && UnityEngine.InputSystem.Gamepad.all.Count == 1);
            if (!Versus && !Online) _p2Joined = false;
            if (_hover[1] == _hover[0] && !Versus) _hover[1] = SquadPick.Other(_hover[0]);
        }

        /// <summary>اللاعب يقدر يحرك اختيار الجهة؟ (أونلاين: المضيف بس يختار، والضيف ياخذ الجهة الثانية)</summary>
        private bool CanSteerSide(int p)
        {
            if (_sideLocked[p]) return false;
            if (Online) return p == 0 && Host;
            if (p == 1) return Versus && _p2Joined;
            return true;
        }

        private void UpdateSide(MenuInput.Nav a, MenuInput.Nav b, bool pointer, Vector2 pp)
        {
            if (_sideDoneAt >= 0f)
            {
                if (Time.unscaledTime - _sideDoneAt > 0.45f) EnterSquad();
                return;
            }
            var navs = new[] { a, b };
            if (pointer && HitAt(pp, out var h))
            {
                if (h.Kind == KBack) navs[0].Back = true;
                else if (h.Kind == KSide && CanSteerSide(0)) { _hover[0] = h.A == 0 ? TeamElement.Fire : TeamElement.Ice; navs[0].Confirm = true; }
            }
            if (Versus && !_p2Joined && (b.Confirm || b.Start) && MenuInput.SecondDevice) { _p2Joined = true; MenuSfx.Play(MenuSfx.Cue.Confirm); navs[1] = default; }

            for (int p = 0; p < 2; p++)
            {
                var n = navs[p];
                if (n.Back && p == 0)
                {
                    if (_sideLocked[0] && !Online) { _sideLocked[0] = false; MenuSfx.Play(MenuSfx.Cue.Back); continue; }
                    MenuSfx.Play(MenuSfx.Cue.Back);
                    if (Online) { LeaveLobby(); Go(Screen.OnlineHub); }
                    else Go(Versus ? Screen.Main : Screen.Difficulty);
                    if (_screen == Screen.Difficulty) _focus = (int)GameSession.Difficulty;
                    return;
                }
                if (n.Back && p == 1 && _sideLocked[1]) { _sideLocked[1] = false; MenuSfx.Play(MenuSfx.Cue.Back); continue; }
                if (!CanSteerSide(p)) continue;
                if (n.X != 0)
                {
                    var want = n.X < 0 ? TeamElement.Fire : TeamElement.Ice;
                    if (want != _hover[p]) { _hover[p] = want; MenuSfx.Play(MenuSfx.Cue.Move); }
                }
                if (n.Confirm || n.Start)
                {
                    int other = 1 - p;
                    if (Versus && _sideLocked[other] && _hover[other] == _hover[p]) { MenuSfx.Play(MenuSfx.Cue.Error); Toast("THAT SIDE IS TAKEN"); continue; }
                    if (Versus && !_p2Joined) { MenuSfx.Play(MenuSfx.Cue.Error); Toast(MenuInput.SecondDevice ? "PLAYER 2: PRESS A TO JOIN" : "CONNECT A SECOND CONTROLLER FOR PLAYER 2"); continue; }
                    _sideLocked[p] = true;
                    MenuSfx.Play(MenuSfx.Cue.Lock);
                    // الثاني ينزاح للجهة الفاضية
                    if (Versus && !_sideLocked[other] && _hover[other] == _hover[p]) _hover[other] = SquadPick.Other(_hover[p]);
                }
            }

            if (Online)
            {
                if (Host) _hover[1] = SquadPick.Other(_hover[0]);
                else if (_lobby.PeerPick != null) { _hover[1] = _lobby.PeerPick.Element; _hover[0] = SquadPick.Other(_hover[1]); }
                bool hostLocked = Host ? _sideLocked[0] : _lobby.PeerSideLocked;
                if (hostLocked) { _sideLocked[0] = _sideLocked[1] = true; _sideDoneAt = Time.unscaledTime; }
                return;
            }
            if (!Versus && _sideLocked[0]) { _hover[1] = SquadPick.Other(_hover[0]); _sideLocked[1] = true; }
            if (_sideLocked[0] && _sideLocked[1]) _sideDoneAt = Time.unscaledTime;
        }

        // ── اختيار التشكيلة ──
        private void EnterSquad()
        {
            Go(Screen.Squad);
            _allReadyAt = -1f;
            for (int p = 0; p < 2; p++)
            {
                _order[p].Clear();
                _ready[p] = false;
                _cardFocus[p] = 0;
                for (int i = 0; i < 3; i++) _skin[p][i] = 0;
                // آخر اختيار محفوظ للاعب الأول: التركيز على قائده القديم
                if (p == 0 && GameSession.Squads[0].Element == _hover[0]) _cardFocus[0] = GameSession.Squads[0].Order[0];
            }
        }

        /// <summary>صاحب اللوحة: 0 لو جهة هاللاعب الأول، و1 للثاني (أو الكمبيوتر أو الخصم).</summary>
        private int Owner(int side) => (side == 0 ? TeamElement.Fire : TeamElement.Ice) == _hover[0] ? 0 : 1;
        private bool HumanPanel(int p) => p == 0 || (Versus && _p2Joined);

        private void UpdateSquad(MenuInput.Nav a, MenuInput.Nav b, bool pointer, Vector2 pp)
        {
            var navs = new[] { a, b };
            if (pointer && HitAt(pp, out var h))
            {
                if (h.Kind == KBack) navs[0].Back = true;
                else if (h.Kind == KCard && Owner(h.A) == 0) { _cardFocus[0] = h.B; navs[0].Confirm = true; }
                else if (h.Kind == KReady && Owner(h.A) == 0) navs[0].Confirm = true;
                else if (h.Kind == KSkin && Owner(h.A) == 0) navs[0].Y = h.B;
            }

            for (int p = 0; p < 2; p++)
            {
                if (!HumanPanel(p)) continue;
                var n = navs[p];
                if (n.Back)
                {
                    MenuSfx.Play(MenuSfx.Cue.Back);
                    if (_ready[p] && !Online) { _ready[p] = false; continue; }
                    if (_ready[p]) continue;   // الأونلاين: الجاهز ثابت (الخصم ممكن يكون بدأ)
                    if (_order[p].Count == 3) { _order[p].RemoveAt(2); _order[p].RemoveAt(1); continue; }
                    if (_order[p].Count > 0) { _order[p].RemoveAt(_order[p].Count - 1); continue; }
                    if (p == 1) continue;
                    if (Online) { LeaveLobby(); Go(Screen.OnlineHub); }
                    else EnterSide();
                    return;
                }
                if (_ready[p]) continue;
                if (n.X != 0) Move(ref _cardFocus[p], n.X, 3);
                if (n.Y != 0 || n.Alt)
                {
                    var c = CharacterRoster.OfElement(_hover[p])[_cardFocus[p]];
                    int count = c.Skins == null ? 1 : c.Skins.Length;
                    int d = n.Y != 0 ? n.Y : 1;
                    _skin[p][_cardFocus[p]] = ((_skin[p][_cardFocus[p]] + d) % count + count) % count;
                    MenuSfx.Play(count > 1 ? MenuSfx.Cue.Move : MenuSfx.Cue.Error, 0.6f);
                    if (count == 1) Toast("MORE SKINS ARRIVE WITH THE STORE");
                }
                if (n.Confirm || n.Start)
                {
                    if (_order[p].Count == 3) { _ready[p] = true; MenuSfx.Play(MenuSfx.Cue.Confirm); continue; }
                    int card = _cardFocus[p];
                    if (_order[p].Contains(card)) { MenuSfx.Play(MenuSfx.Cue.Error); continue; }
                    _order[p].Add(card);
                    MenuSfx.Play(MenuSfx.Cue.Lock);
                    if (_order[p].Count == 2) for (int i = 0; i < 3; i++) if (!_order[p].Contains(i)) { _order[p].Add(i); break; }
                    // التركيز يروح لأول بطاقة ما انختارت
                    for (int i = 0; i < 3; i++) if (!_order[p].Contains(i)) { _cardFocus[p] = i; break; }
                }
            }

            // الكمبيوتر: يختار بالترتيب الأساسي بتتابع (عرض فقط)
            if (!Online && !HumanPanel(1))
            {
                int want = Mathf.Clamp(Mathf.FloorToInt((Since - 0.25f) / 0.3f) + 1, 0, 3);
                while (_order[1].Count < want) { _order[1].Add(_order[1].Count); MenuSfx.Play(MenuSfx.Cue.Move, 0.4f); }
                _ready[1] = _order[1].Count == 3 && Since > 1.2f;
            }
            if (Online && _lobby != null)
            {
                _order[1].Clear();
                var peer = _lobby.PeerPick;
                if (peer != null && peer.Element == _hover[1])
                    for (int i = 0; i < _lobby.PeerPicked; i++) _order[1].Add(peer.Order[i]);
                _ready[1] = _lobby.PeerReady && peer != null && peer.Element == _hover[1];
            }

            if (_ready[0] && _ready[1])
            {
                if (_allReadyAt < 0f) _allReadyAt = Time.unscaledTime;
                else if (Time.unscaledTime - _allReadyAt > 0.5f) Commit();
            }
            else _allReadyAt = -1f;
        }

        /// <summary>اختيار اللاعب p كـSquadPick (المختارين أول، والباقي بالترتيب).</summary>
        private SquadPick PickOf(int p)
        {
            var s = SquadPick.Default(_hover[p]);
            int k = 0;
            foreach (int c in _order[p]) s.Order[k++] = c;
            for (int i = 0; i < 3 && k < 3; i++) if (!_order[p].Contains(i)) s.Order[k++] = i;
            for (int i = 0; i < 3; i++) s.Skins[i] = _skin[p][s.Order[i]];
            return s;
        }

        /// <summary>الكل جاهز: التشكيلتين في GameSession، وشاشة المواجهة.</summary>
        private void Commit()
        {
            var mine = PickOf(0);
            mine.Save();
            if (Online)
            {
                var theirs = _lobby.PeerPick != null && _lobby.PeerPick.Element == _hover[1] ? _lobby.PeerPick.Clone() : SquadPick.Default(_hover[1]);
                int me = _lobby.LocalSlot;
                GameSession.Squads[me] = mine;
                GameSession.Squads[1 - me] = theirs;
            }
            else
            {
                GameSession.Squads[0] = mine;
                GameSession.Squads[1] = PickOf(1);
            }
            GameSession.Save();
            LocalInputReader_Split(Versus && UnityEngine.InputSystem.Gamepad.all.Count == 1);
            MenuSfx.Play(MenuSfx.Cue.Slam);
            Go(Screen.Versus);
        }

        // ── الأونلاين ──
        private void UpdateHub(MenuInput.Nav a, bool pointer, Vector2 pp)
        {
            Move(ref _focus, a.Y, 3);
            bool pick = a.Confirm;
            if (pointer && HitAt(pp, out var h))
            {
                if (h.Kind == KMenu) { _focus = h.A; pick = true; }
                else if (h.Kind == KBack) a.Back = true;
            }
            if (a.Back) { MenuSfx.Play(MenuSfx.Cue.Back); Go(Screen.Main); return; }
            if (!pick) return;
            if (!Web) { MenuSfx.Play(MenuSfx.Cue.Error); Toast("ONLINE PLAY RUNS IN THE WEB BUILD FOR NOW"); return; }
            MenuSfx.Play(MenuSfx.Cue.Confirm);
            switch (_focus)
            {
                case 0:
                    var r = new System.Random(System.Environment.TickCount);
                    _code = "";
                    for (int i = 0; i < 4; i++) _code += CodeLetters[r.Next(CodeLetters.Length)];
                    Connect("r-" + _code.ToLowerInvariant(), false);
                    break;
                case 1: _code = ""; Go(Screen.CodeEntry); break;
                case 2: _quickIndex = 1; Connect("quick-1", true); break;
            }
        }

        private void UpdateCode(MenuInput.Nav a, bool pointer, Vector2 pp)
        {
            // لوحة: 24 حرف (8×3) ثم "امسح" و"ادخل"
            int keys = CodeLetters.Length + 2;
            if (a.X != 0) { int row = _focus / 8; int col = _focus % 8; if (_focus < CodeLetters.Length) { col = (col + a.X + 8) % 8; _focus = row * 8 + col; } else _focus = _focus == keys - 2 ? keys - 1 : keys - 2; MenuSfx.Play(MenuSfx.Cue.Move); }
            if (a.Y != 0)
            {
                if (_focus < CodeLetters.Length) { int nf = _focus + a.Y * 8; _focus = nf >= CodeLetters.Length ? (_focus % 8 < 4 ? keys - 2 : keys - 1) : nf < 0 ? _focus : nf; }
                else if (a.Y < 0) _focus = _focus == keys - 2 ? 16 : 20;
                MenuSfx.Play(MenuSfx.Cue.Move);
            }
            int typed = MenuInput.TypedLetter();
            bool press = a.Confirm;
            if (pointer && HitAt(pp, out var h))
            {
                if (h.Kind == KKey) { _focus = h.A; press = true; }
                else if (h.Kind == KBack) a.Back = true;
            }
            if (typed > 0 && System.Array.IndexOf(CodeLetters, (char)typed) >= 0 && _code.Length < 4) { _code += (char)typed; MenuSfx.Play(MenuSfx.Cue.Move); }
            else if (typed == -1 && _code.Length > 0) { _code = _code.Substring(0, _code.Length - 1); MenuSfx.Play(MenuSfx.Cue.Back, 0.6f); }
            if (a.Back) { MenuSfx.Play(MenuSfx.Cue.Back); Go(Screen.OnlineHub); _focus = 1; return; }
            bool enter = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.enterKey.wasPressedThisFrame;
            if (press && _focus < CodeLetters.Length && !enter) { if (_code.Length < 4) { _code += CodeLetters[_focus]; MenuSfx.Play(MenuSfx.Cue.Move); } else _focus = keys - 1; }
            else if (press && _focus == keys - 2 && _code.Length > 0) { _code = _code.Substring(0, _code.Length - 1); MenuSfx.Play(MenuSfx.Cue.Back, 0.6f); }
            else if ((press && _focus == keys - 1) || enter)
            {
                if (_code.Length == 4) { MenuSfx.Play(MenuSfx.Cue.Confirm); Connect("r-" + _code.ToLowerInvariant(), false); }
                else { MenuSfx.Play(MenuSfx.Cue.Error); Toast("THE CODE HAS 4 LETTERS"); }
            }
            if (_code.Length == 4 && _focus < CodeLetters.Length && press) _focus = keys - 1;
        }

        private void Connect(string room, bool quick)
        {
            LeaveLobby();
            _room = room;
            _quick = quick;
            if (room.StartsWith("r-")) _code = room.Substring(2).ToUpperInvariant();
            var config = MatchConfig.CreateDefault();
            config.Rules.HalfDuration = Game.Simulation.Core.Fixed.FromInt(GameSession.OnlineHalfSeconds);
            _lobby = new OnlineMatch(config, room, lobby: true);
            GameSession.Play = GameSession.PlayMode.Online;
            Go(Screen.Lobby);
        }

        private void LeaveLobby()
        {
            if (_lobby != null && GameSession.PendingOnline != _lobby) _lobby.Dispose();
            _lobby = null;
        }

        private void PollLobby()
        {
            _lobby.Poll();
            if (_lobby == null) return;
            // الاختيار الحالي ينرسل للخصم (يتجاهل لو ما تغير)
            bool squad = _screen == Screen.Squad || _screen == Screen.Versus;
            var pick = squad ? PickOf(0) : SquadPick.Default(_hover[0]);
            _lobby.SetLobby(pick, squad ? _order[0].Count : 0, squad && _ready[0], _sideLocked[0] && _screen != Screen.Lobby);

            if (_lobby.Current == OnlineMatch.Phase.Failed)
            {
                if (_quick && _lobby.RoomWasFull && _quickIndex < 9) { _quickIndex++; Connect("quick-" + _quickIndex, true); return; }
                if (_screen != Screen.Lobby && _screen != Screen.Versus) { Go(Screen.Lobby); }
                if (_screen == Screen.Versus) Go(Screen.Lobby);
                return;
            }
            if (_screen == Screen.Lobby && _lobby.Current == OnlineMatch.Phase.Playing && _lobby.PeerVerified)
            {
                MenuSfx.Play(MenuSfx.Cue.Lock);
                _hover[0] = GameSession.Squads[0].Element;
                EnterSide();
            }
        }

        private void UpdateLobbyScreen(MenuInput.Nav a, bool pointer, Vector2 pp)
        {
            bool failed = _lobby == null || _lobby.Current == OnlineMatch.Phase.Failed;
            if (pointer && HitAt(pp, out var h))
            {
                if (h.Kind == KBack) a.Back = true;
                else if (h.Kind == KRetry) a.Confirm = true;
            }
            if (failed && a.Confirm && !string.IsNullOrEmpty(_room)) { MenuSfx.Play(MenuSfx.Cue.Confirm); _quickIndex = 1; Connect(_quick ? "quick-1" : _room, _quick); return; }
            if (a.Back) { MenuSfx.Play(MenuSfx.Cue.Back); LeaveLobby(); Go(Screen.OnlineHub); }
        }

        private void Toast(string text) { _toast = text; _toastAt = Time.unscaledTime; }

        // ───────────────────────── الرسم ─────────────────────────

        public void Draw()
        {
            if (Event.current.type == EventType.Repaint) _hits.Clear();
            var old = _ui.Begin();
            float w = _ui.Width, h = _ui.Height;
            if (_attract) { DrawAttract(w, h); _ui.End(old); return; }
            if (_sub.IsOpen)
            {
                MenuArt.Background(_ui, MenuArt.Clash, 0.5f, 0.35f);
                _ui.End(old);
                _sub.Draw();
                return;
            }
            switch (_screen)
            {
                case Screen.Title: DrawTitle(w, h); break;
                case Screen.Main: DrawMain(w, h); break;
                case Screen.Difficulty: DrawDifficulty(w, h); break;
                case Screen.OnlineHub: DrawHub(w, h); break;
                case Screen.CodeEntry: DrawCode(w, h); break;
                case Screen.Lobby: DrawLobby(w, h); break;
                case Screen.Side: DrawSide(w, h); break;
                case Screen.Squad: DrawSquad(w, h); break;
                case Screen.Versus: DrawVersus(w, h); break;
            }
            DrawToast(w, h);
            _ui.End(old);
        }

        private void AddHit(Rect r, int kind, int a = 0, int b = 0)
        {
            if (Event.current.type == EventType.Repaint) _hits.Add(new Hit { R = r, Kind = kind, A = a, B = b });
        }

        private Rect Safe => _ui.Safe;
        private float Left => Mathf.Max(Safe.x + 28f, _ui.Width * 0.045f);
        private float Top => Mathf.Max(Safe.y + 18f, _ui.Height * 0.045f);

        /// <summary>عنوان الشاشة فوق يسار + خطوات الطريق فوق يمين + زر رجوع للمس.</summary>
        private void Chrome(string title, int step, float w, float h)
        {
            float x = Left, y = Top;
            if (Touch)
            {
                var back = new Rect(x, y, 150f, 92f);
                MenuArt.Plate(back, MenuArt.A(MenuArt.Ink, 0.85f), 5f);
                _ui.Text(back, "BACK", F(34), MenuArt.Bone, TextAnchor.MiddleCenter, 0f);
                AddHit(new Rect(back.x - 10f, back.y - 10f, back.width + 20f, back.height + 20f), KBack);
                x += 180f;
            }
            float enter = MenuArt.Enter(Since, 0f, 0.28f);
            _ui.TextOutlined(new Rect(x - 30f * (1f - enter), y - 6f, w * 0.6f, 96f), title, F(66), MenuArt.Bone, MenuArt.Ink, 4f, TextAnchor.MiddleLeft);

            string[] steps = StepNames();
            if (steps == null || step < 0) return;
            float sx = w - Mathf.Max(Safe.x + 28f, w * 0.045f);
            for (int i = steps.Length - 1; i >= 0; i--)
            {
                bool on = i == step, done = i < step;
                float tw = _ui.TextWidth(steps[i], F(22)) + 54f;
                var r = new Rect(sx - tw, y + 22f, tw, 52f);
                MenuArt.Plate(r, on ? MenuArt.Gold : MenuArt.A(MenuArt.Ink, done ? 0.85f : 0.6f), 4f, on);
                _ui.Text(r, steps[i], F(22), on ? MenuArt.Ink : done ? MenuArt.Bone : MenuArt.Mute, TextAnchor.MiddleCenter, 0f);
                sx -= tw + 8f;
            }
        }

        private string[] StepNames()
        {
            switch (GameSession.Play)
            {
                case GameSession.PlayMode.Quick: return Touch ? null : new[] { "DIFFICULTY", "SIDE", "SQUAD", "KICK OFF" };
                case GameSession.PlayMode.Versus: return Touch ? null : new[] { "SIDE", "SQUAD", "KICK OFF" };
                default: return Touch ? null : new[] { "ROOM", "SIDE", "SQUAD", "KICK OFF" };
            }
        }

        private int StepOf(Screen s)
        {
            int baseStep = GameSession.Play == GameSession.PlayMode.Versus ? 0 : 1;
            switch (s)
            {
                case Screen.Difficulty: case Screen.Lobby: case Screen.CodeEntry: return 0;
                case Screen.Side: return baseStep;
                case Screen.Squad: return baseStep + 1;
                default: return -1;
            }
        }

        /// <summary>شريط الأزرار تحت (الكيبورد واليد). اللمس ما يحتاجه.</summary>
        private void Hints(float w, float h, string text)
        {
            if (Touch) return;
            float y = h - Mathf.Max(Safe.y, 0f) - 62f;
            MenuArt.Fill(new Rect(0f, y - 10f, w, 72f), MenuArt.A(MenuArt.Ink, 0.55f));
            _ui.Text(new Rect(Left, y, w - Left * 2f, 52f), text, F(21), MenuArt.Mute, TextAnchor.MiddleLeft, 0f);
        }

        private void DrawToast(float w, float h)
        {
            if (_toast == null) return;
            float age = Time.unscaledTime - _toastAt;
            if (age > 2.4f) { _toast = null; return; }
            float a = Mathf.Clamp01(age * 8f) * Mathf.Clamp01((2.4f - age) * 3f);
            float tw = _ui.TextWidth(_toast, F(28)) + 90f;
            var r = new Rect((w - tw) * 0.5f, h * 0.78f, tw, 74f);
            MenuArt.Plate(r, MenuArt.A(MenuArt.Gold, a), 6f, true, a);
            _ui.Text(r, _toast, F(28), MenuArt.A(MenuArt.Ink, a), TextAnchor.MiddleCenter, 0f);
        }

        /// <summary>شعار اللعبة: FIRE (ذهبي/برتقالي) VS ICE (أبيض/سماوي)، بحد غامق سميك.</summary>
        private void Wordmark(float cx, float cy, float scale, float since)
        {
            float pop = MenuArt.Pop(since, 0.1f, 0.5f);
            float size = 150f * scale * Mathf.Lerp(0.6f, 1f, pop);
            int fs = Mathf.RoundToInt(size);
            float gap = 74f * scale;
            float wf = _ui.TextWidth(Wordmark1, fs), wi = _ui.TextWidth(Wordmark2, fs);
            float th = Mathf.Max(4f, 9f * scale);
            _ui.TextTwoTone(new Rect(cx - gap - wf - 20f, cy - size * 0.75f, wf + 40f, size * 1.5f), Wordmark1, fs, MenuArt.Gold, MenuArt.Molten, MenuArt.Ink, th);
            _ui.TextTwoTone(new Rect(cx + gap - 20f, cy - size * 0.75f, wi + 40f, size * 1.5f), Wordmark2, fs, MenuArt.Frost, MenuArt.Glacier, MenuArt.Ink, th);
            var vs = new Rect(cx - 62f * scale, cy - 40f * scale, 124f * scale, 80f * scale);
            MenuArt.PlateGradient(vs, MenuArt.Molten, MenuArt.Glacier, 6f * scale);
            _ui.TextOutlined(vs, "VS", Mathf.RoundToInt(52f * scale), Color.white, MenuArt.Ink, 3f * scale);
        }

        private void DrawTitle(float w, float h)
        {
            MenuArt.Background(_ui, MenuArt.Clash, 0.5f);
            MenuArt.TickMotes(w, h, w * 0.5f);
            MenuArt.DrawMotes();
            var fire = CharacterRoster.Find("flint");
            var ice = CharacterRoster.Find("sleet");
            float t = Time.unscaledTime;
            float ch = h * 0.9f;
            float inF = MenuArt.Enter(Since, 0.05f, 0.55f), inI = MenuArt.Enter(Since, 0.15f, 0.55f);
            // بوستر: الضخام ورا بالنص، والقادة قدام على الجنبين. الوجوه فوق والعنوان تحتها (ما يغطي أي وجه)
            float bk = h * 0.8f;
            var dimBack = new Color(0.62f, 0.62f, 0.7f, 1f);
            MenuArt.Character(_ui, CharacterRoster.Find("magmo"), new Rect(w * 0.375f - bk * 0.5f - (1f - inF) * w * 0.3f, h * 0.98f - bk, bk, bk), t + 1f, dimBack, false);
            MenuArt.Character(_ui, CharacterRoster.Find("tundra"), new Rect(w * 0.625f - bk * 0.5f + (1f - inI) * w * 0.3f, h * 0.98f - bk, bk, bk), t + 2f, dimBack, false);
            MenuArt.Character(_ui, fire, new Rect(w * 0.19f - ch * 0.5f - (1f - inF) * w * 0.3f, h - ch, ch, ch), t, Color.white, true);
            MenuArt.Character(_ui, ice, new Rect(w * 0.81f - ch * 0.5f + (1f - inI) * w * 0.3f, h - ch, ch, ch), t, Color.white, true);
            MenuArt.Draw(new Rect(0f, h * 0.42f, w, h * 0.58f), MenuArt.VFade, MenuArt.A(MenuArt.Ink, 0.95f));

            float s = Mathf.Min(1.15f, w / 1700f) * (DeviceTier.Low ? 1.05f : 1f);
            float my = h * 0.645f;   // خط العنوان: تحت الوجوه
            MenuArt.Plate(new Rect(w * 0.5f - 170f, my - 142f * s + 4f, 340f, 42f), MenuArt.A(MenuArt.Ink, 0.72f), 4f);
            _ui.Text(new Rect(0f, my - 142f * s, w, 50f), "ARCADE  SOCCER", F(30), MenuArt.Bone, TextAnchor.MiddleCenter, 2f);
            Wordmark(w * 0.5f, my, s, Since);
            MenuArt.Plate(new Rect(w * 0.5f - 300f, my + 98f * s + 2f, 600f, 40f), MenuArt.A(MenuArt.Ink, 0.72f), 4f);
            _ui.Text(new Rect(0f, my + 98f * s, w, 44f), "3 v 3   ELEMENT TEAMS   ONLINE TRIAL", F(24), MenuArt.Bone, TextAnchor.MiddleCenter, 0f);

            float pulse = 0.55f + 0.45f * Mathf.Sin(t * 3.2f);
            string prompt = Touch ? "TAP TO START" : "PRESS ANY BUTTON";
            var pr = new Rect(w * 0.5f - 300f, h * 0.855f, 600f, 86f);
            MenuArt.Plate(pr, MenuArt.A(MenuArt.Ink, 0.7f), 5f);
            _ui.Text(pr, prompt, F(36), MenuArt.A(MenuArt.Gold, 0.45f + 0.55f * pulse), TextAnchor.MiddleCenter, 0f);
            _ui.Text(new Rect(w - Left - 400f, h - Mathf.Max(Safe.y, 0f) - 54f, 400f, 40f), "PROTOTYPE  v" + Application.version, F(18), MenuArt.Mute, TextAnchor.MiddleRight, 0f);
        }

        private void DrawAttract(float w, float h)
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3f);
            var r = new Rect(w * 0.5f - 340f, h - Mathf.Max(Safe.y, 0f) - 130f, 680f, 84f);
            MenuArt.Plate(r, MenuArt.A(MenuArt.Ink, 0.8f), 5f);
            _ui.Text(r, Touch ? "TAP TO PLAY" : "PRESS ANY BUTTON", F(34), MenuArt.A(MenuArt.Gold, pulse), TextAnchor.MiddleCenter, 0f);
            _ui.Text(new Rect(Left, Top, 600f, 40f), "LIVE  CPU MATCH", F(22), MenuArt.Bone, TextAnchor.MiddleLeft, 2f);
        }

        private void DrawMain(float w, float h)
        {
            MenuArt.Background(_ui, MenuArt.Clash, 0.42f);
            MenuArt.TickMotes(w, h, w * 0.6f);
            MenuArt.DrawMotes(0.8f);
            float t = Time.unscaledTime;
            // التشكيلتين الأخيرتين: قائد النار وقائد الثلج متقابلين
            var fs = GameSession.Squads[0].Element == TeamElement.Fire ? GameSession.Squads[0] : GameSession.Squads[1];
            var isq = GameSession.Squads[0].Element == TeamElement.Ice ? GameSession.Squads[0] : GameSession.Squads[1];
            float ch = h * (DeviceTier.Low ? 0.82f : 0.86f);
            float inC = MenuArt.Enter(Since, 0.05f, 0.45f);
            MenuArt.Character(_ui, fs.At(0), new Rect(w * 0.56f - ch * 0.5f + (1f - inC) * 120f, h - ch, ch, ch), t, Color.white, true);
            MenuArt.Character(_ui, isq.At(0), new Rect(w * 0.83f - ch * 0.5f + (1f - inC) * 200f, h - ch, ch, ch), t, Color.white, true);
            // تغميق جهة القائمة
            MenuArt.Draw(new Rect(0f, 0f, w * 0.62f, h), MenuArt.HFade, MenuArt.A(MenuArt.Ink, 0.9f));

            float x = Left, y = Top;
            float colW = Mathf.Min(w * 0.38f, 700f);
            float s = DeviceTier.Low ? 0.62f : 0.7f;
            _ui.Text(new Rect(x, y, colW, 40f), "ARCADE  SOCCER", F(24), MenuArt.Mute, TextAnchor.MiddleLeft, 0f);
            float wf = _ui.TextWidth(Wordmark1, Mathf.RoundToInt(150f * s));
            Wordmark(x + wf + 74f * s + 6f, y + 112f * s + 34f, s, Since + 1f);

            var items = MainItems();
            float listTop = y + 236f * s + 46f;
            float bottom = h - Mathf.Max(Safe.y, 0f) - (Touch ? 24f : 96f);
            float step = Mathf.Min(DeviceTier.Low ? 112f : 104f, (bottom - listTop) / items.Count);
            float plateH = step - (DeviceTier.Low ? 16f : 20f);
            for (int i = 0; i < items.Count; i++)
            {
                bool on = i == _focus;
                float enter = MenuArt.Enter(Since, 0.04f * i, 0.3f);
                float px = x - (1f - enter) * 80f + (on ? 26f : 0f) + i * 0f;
                var r = new Rect(px, listTop + step * i, colW * (on ? 1.02f : 1f), plateH);
                string label, sub;
                bool enabled = true;
                switch (items[i])
                {
                    case MainItem.Quick: label = "QUICK MATCH"; sub = "VS CPU"; break;
                    case MainItem.Versus:
                        label = "VERSUS";
                        sub = Touch && UnityEngine.InputSystem.Gamepad.all.Count == 0 ? "VS CPU ON PHONE" : "2 PLAYERS, 1 SCREEN";
                        break;
                    case MainItem.Online: label = "ONLINE"; sub = Web ? "PLAY A FRIEND" : "WEB BUILD ONLY"; enabled = Web; break;
                    case MainItem.Settings: label = "SETTINGS"; sub = ""; break;
                    case MainItem.Controls: label = "CONTROLS"; sub = ""; break;
                    default: label = "QUIT"; sub = ""; break;
                }
                if (on)
                {
                    MenuArt.Draw(new Rect(r.x - 30f, r.y - 24f, r.width + 60f, r.height + 48f), MenuArt.Glow, MenuArt.A(MenuArt.Molten, 0.35f + 0.1f * Mathf.Sin(t * 4f)));
                    MenuArt.Plate(r, MenuArt.Gold, 7f);
                    MenuArt.Draw(new Rect(r.x + plateH * 0.18f, r.y, 16f, r.height), MenuArt.SlantTex, MenuArt.Molten);
                    MenuArt.Draw(new Rect(r.xMax - plateH * 0.22f - 30f, r.y, 16f, r.height), MenuArt.SlantTex, MenuArt.Glacier);
                }
                else MenuArt.Plate(r, MenuArt.A(MenuArt.Ink, 0.72f), 4f, false);
                Color ink = on ? MenuArt.Ink : enabled ? MenuArt.Bone : MenuArt.Mute;
                _ui.Text(new Rect(r.x + 52f, r.y, r.width * 0.62f, r.height), label, F(on ? 44 : 38), ink, TextAnchor.MiddleLeft, on ? 0f : 2f);
                if (sub.Length > 0)
                    _ui.Text(new Rect(r.x + r.width * 0.4f, r.y, r.width * 0.6f - 64f, r.height), sub, F(20), on ? MenuArt.A(MenuArt.Ink, 0.75f) : MenuArt.Mute, TextAnchor.MiddleRight, 0f);
                AddHit(r, KMenu, i);
            }
            Hints(w, h, "UP / DOWN  MOVE        A / ENTER  SELECT        B / ESC  BACK");
        }

        private static readonly string[] LevelNames = { "EASY", "MEDIUM", "HARD" };
        private static readonly string[] LevelLines = { "LEARN THE MOVES", "A FAIR FIGHT", "NO MERCY" };

        private void DrawDifficulty(float w, float h)
        {
            MenuArt.Background(_ui, MenuArt.Clash, 0.5f, 0.45f);
            MenuArt.TickMotes(w, h, w * 0.5f);
            MenuArt.DrawMotes(0.6f);
            Chrome("QUICK MATCH", StepOf(Screen.Difficulty), w, h);
            float t = Time.unscaledTime;
            float top = Top + 150f;
            float optH = DeviceTier.Low ? 96f : 84f;
            float bottom = h - Mathf.Max(Safe.y, 0f) - (Touch ? 30f : 100f) - optH - 30f;
            float gap = 36f;
            float cw = Mathf.Min(420f, (w - Left * 2f - gap * 2f) / 3f);
            float chh = Mathf.Min(cw * 1.15f, bottom - top);
            float x0 = (w - (cw * 3f + gap * 2f)) * 0.5f;
            Color[] tone = { MenuArt.Glacier, MenuArt.Gold, MenuArt.Lava };
            for (int i = 0; i < 3; i++)
            {
                bool on = _focus == i;
                float pop = MenuArt.Pop(Since, 0.06f * i, 0.4f);
                float lift = on ? 18f : 0f;
                var r = new Rect(x0 + i * (cw + gap), top + (1f - pop) * 80f - lift, cw, chh);
                if (on) MenuArt.Draw(new Rect(r.x - 40f, r.y - 40f, r.width + 80f, r.height + 80f), MenuArt.Glow, MenuArt.A(tone[i], 0.45f + 0.1f * Mathf.Sin(t * 4f)));
                MenuArt.Plate(r, on ? MenuArt.Bone : MenuArt.A(MenuArt.Ink, 0.82f), 8f);
                // شارة المستوى: لهب/بلور بعدد المستوى
                for (int k = 0; k <= i; k++)
                {
                    float d = Mathf.Min(70f, r.width * 0.16f);
                    var dr = new Rect(r.center.x - (i + 1) * d * 0.6f + k * d * 1.2f, r.y + r.height * 0.16f, d, d);
                    MenuArt.Draw(new Rect(dr.x - d * 0.4f, dr.y - d * 0.4f, d * 1.8f, d * 1.8f), MenuArt.Glow, MenuArt.A(tone[i], 0.6f));
                    MenuArt.Draw(dr, MenuArt.Diamond, MenuArt.Ink);
                    MenuArt.Draw(new Rect(dr.x + d * 0.14f, dr.y + d * 0.14f, d * 0.72f, d * 0.72f), MenuArt.Diamond, tone[i]);
                }
                _ui.TextOutlined(new Rect(r.x, r.y + r.height * 0.42f, r.width, r.height * 0.22f), LevelNames[i], F(58), on ? MenuArt.Ink : MenuArt.Bone, on ? MenuArt.A(tone[i], 0.9f) : MenuArt.Ink, 3f);
                _ui.Text(new Rect(r.x, r.y + r.height * 0.66f, r.width, r.height * 0.14f), LevelLines[i], F(24), on ? MenuArt.A(MenuArt.Ink, 0.8f) : MenuArt.Mute, TextAnchor.MiddleCenter, 0f);
                AddHit(r, KMenu, i);
            }
            // الملعب ومدة الشوط
            float ow = Mathf.Min(560f, (w - Left * 2f - gap) / 2f);
            float oy = top + chh + 40f;
            string[] labels = { "ARENA", "HALF LENGTH" };
            string[] values = { ArenaLabel(GameSession.Arena), $"{GameSession.HalfSeconds / 60} MIN" };
            float ox0 = (w - (ow * 2f + gap)) * 0.5f;
            for (int i = 0; i < 2; i++)
            {
                bool on = _focus == 3 + i;
                var r = new Rect(ox0 + i * (ow + gap), oy, ow, optH);
                MenuArt.Plate(r, on ? MenuArt.Gold : MenuArt.A(MenuArt.Ink, 0.78f), 5f, on);
                _ui.Text(new Rect(r.x + 40f, r.y, r.width * 0.5f, r.height), labels[i], F(26), on ? MenuArt.Ink : MenuArt.Mute, TextAnchor.MiddleLeft, 0f);
                _ui.Text(new Rect(r.x + r.width * 0.4f, r.y, r.width * 0.6f - 40f, r.height), "<  " + values[i] + "  >", F(30), on ? MenuArt.Ink : MenuArt.Bone, TextAnchor.MiddleRight, 0f);
                AddHit(new Rect(r.x, r.y, r.width * 0.5f, r.height), KOpt, 3 + i, -1);
                AddHit(new Rect(r.x + r.width * 0.5f, r.y, r.width * 0.5f, r.height), KOpt, 3 + i, 1);
            }
            Hints(w, h, "LEFT / RIGHT  CHOOSE        DOWN  ARENA & TIME        A / ENTER  NEXT        B / ESC  BACK");
        }

        private string Tag(int p)
        {
            if (Online) return p == 0 ? "YOU" : "RIVAL";
            if (p == 0) return "P1";
            return Versus ? "P2" : "CPU";
        }

        private void DrawSide(float w, float h)
        {
            MenuArt.Background(_ui, MenuArt.Clash, 0.5f);
            MenuArt.TickMotes(w, h, w * 0.5f);
            MenuArt.DrawMotes();
            float t = Time.unscaledTime;
            // الشخصيات كلها أول (الجهتين)، ثم اللوحات فوقها: كتف الجهة الثانية ما يغطي اسم الأولى
            for (int i = 0; i < 4; i++)
            {
                int side = i & 1;
                var e = side == 0 ? TeamElement.Fire : TeamElement.Ice;
                bool hovered = _hover[0] == e || (_hover[1] == e && (Versus || Online));
                bool locked = (_sideLocked[0] && _hover[0] == e) || (_sideLocked[1] && _hover[1] == e);
                var roster = CharacterRoster.OfElement(e);
                float cx = side == 0 ? w * 0.27f : w * 0.73f;
                float big = Mathf.Min(h * 0.86f, w * 0.5f) * (hovered ? 1.03f : 1f);
                float small = big * 0.84f;
                float baseY = h * 0.8f;   // خط لوحة الاسم. الشخصيات نفسها واقفة على حافة الشاشة (ما يبان خط القص)
                Color dim = hovered ? Color.white : new Color(0.5f, 0.5f, 0.55f, 1f);
                float enter = MenuArt.Enter(Since, 0.08f * side, 0.45f);
                float slide = (1f - enter) * (side == 0 ? -w * 0.25f : w * 0.25f);
                if (i < 2)
                {
                    // الاثنين ورا ثم القائد قدام
                    MenuArt.Character(_ui, roster[0], new Rect(cx - small * (side == 0 ? 0.98f : 0.8f) + slide, h - small, small, small), t + 1f, dim * new Color(0.8f, 0.8f, 0.85f, 1f), false);
                    MenuArt.Character(_ui, roster[2], new Rect(cx - small * (side == 0 ? 0.2f : 0.02f) + slide, h - small, small, small), t + 2f, dim * new Color(0.8f, 0.8f, 0.85f, 1f), false);
                    MenuArt.Character(_ui, roster[1], new Rect(cx - big * 0.5f + slide, h - big, big, big), t, dim, hovered);
                    continue;
                }
                // لوحة الاسم
                var kit = MatchSquads.KitOf(e);
                float pw = Mathf.Min(w * 0.4f, 700f);
                var plate = new Rect(cx - pw * 0.5f + slide, baseY - 10f, pw, DeviceTier.Low ? 104f : 112f);
                MenuArt.Plate(plate, hovered ? MenuArt.Main(e) : MenuArt.A(MenuArt.Dark(e), 0.92f), 8f);
                _ui.TextOutlined(new Rect(plate.x, plate.y, plate.width, plate.height * 0.72f), kit.Name, F(50), hovered ? Color.white : MenuArt.Bone, MenuArt.Ink, 3.5f);
                _ui.Text(new Rect(plate.x, plate.y + plate.height * 0.6f, plate.width, plate.height * 0.36f), MenuArt.ElementName(e) + " TEAM", F(22), hovered ? MenuArt.Ink : MenuArt.Mute, TextAnchor.MiddleCenter, 0f);
                AddHit(new Rect(side == 0 ? 0f : w * 0.5f, h * 0.12f, w * 0.5f, h * 0.86f), KSide, side);

                // شارات اللاعبين فوق لوحة الاسم
                int count = 0;
                for (int p = 0; p < 2; p++)
                {
                    bool show = _hover[p] == e && (p == 0 || Versus && _p2Joined || Online || (!Versus && _sideLocked[0]));
                    if (!show) continue;
                    float bw = 190f;
                    var br = new Rect(cx - (bw + 14f) + count * (bw + 28f) + slide + (count == 0 && !OtherHere(p, e) ? bw * 0.5f + 7f : 0f), plate.y - 96f, bw, 76f);
                    count++;
                    bool lk = _sideLocked[p];
                    float bob = lk ? 0f : Mathf.Sin(t * 5f + p) * 5f;
                    br.y += bob;
                    MenuArt.Plate(br, p == 0 ? MenuArt.Gold : MenuArt.Frost, 6f);
                    _ui.Text(br, lk ? Tag(p) + "  READY" : Tag(p), F(lk ? 26 : 32), MenuArt.Ink, TextAnchor.MiddleCenter, 0f);
                }
            }
            Chrome(Online && !Host ? "YOUR RIVAL PICKS THE SIDE" : "CHOOSE YOUR SIDE", StepOf(Screen.Side), w, h);
            if (Versus && !_p2Joined)
            {
                var r = new Rect(w * 0.5f - 330f, h * 0.15f + 40f, 660f, 80f);
                MenuArt.Plate(r, MenuArt.A(MenuArt.Ink, 0.85f), 5f);
                _ui.Text(r, MenuInput.SecondDevice ? "PLAYER 2: PRESS A TO JOIN" : "PLAYER 2: CONNECT A CONTROLLER", F(28), MenuArt.Frost, TextAnchor.MiddleCenter, 0f);
            }
            Hints(w, h, Versus ? "EACH PLAYER: LEFT / RIGHT  CHOOSE     A  LOCK IN     B  UNDO" : "LEFT / RIGHT  CHOOSE        A / ENTER  LOCK IN        B / ESC  BACK");
        }

        private bool OtherHere(int p, TeamElement e)
        {
            int o = 1 - p;
            return _hover[o] == e && (o == 0 || Versus && _p2Joined || Online || (!Versus && _sideLocked[0]));
        }

        private void DrawSquad(float w, float h)
        {
            MenuArt.Background(_ui, MenuArt.Clash, 0.5f, 0.3f);
            MenuArt.TickMotes(w, h, w * 0.5f);
            MenuArt.DrawMotes(0.7f);
            Chrome("PICK YOUR SQUAD", StepOf(Screen.Squad), w, h);
            float gap = Mathf.Max(40f, w * 0.03f);
            float panelW = (w - Left * 2f - gap) * 0.5f;
            float top = Top + (DeviceTier.Low ? 118f : 136f);
            float bottom = h - Mathf.Max(Safe.y, 0f) - (Touch ? 18f : 84f);
            for (int side = 0; side < 2; side++)
            {
                float x = Left + side * (panelW + gap);
                DrawPanel(side, new Rect(x, top, panelW, bottom - top));
            }
            Hints(w, h, "LEFT / RIGHT  CARD     A  PICK (1ST = CAPTAIN)     UP / DOWN  SKIN     B  UNDO");
        }

        private void DrawPanel(int side, Rect area)
        {
            var e = side == 0 ? TeamElement.Fire : TeamElement.Ice;
            int p = Owner(side);
            var roster = CharacterRoster.OfElement(e);
            var kit = MatchSquads.KitOf(e);
            float t = Time.unscaledTime;
            bool human = HumanPanel(p) && !(Online && p == 1);
            float enter = MenuArt.Enter(Since, 0.05f + side * 0.08f, 0.4f);

            // رأس اللوحة: اسم الفريق + صاحب اللوحة + الحالة
            float headH = DeviceTier.Low ? 74f : 78f;
            var head = new Rect(area.x, area.y, area.width, headH);
            MenuArt.Plate(new Rect(head.x, head.y, head.width * 0.62f, head.height), MenuArt.Main(e), 6f);
            _ui.TextOutlined(new Rect(head.x + 30f, head.y, head.width * 0.6f - 40f, head.height), kit.Name, F(36), Color.white, MenuArt.Ink, 3f, TextAnchor.MiddleLeft);
            var tag = new Rect(head.x + head.width * 0.64f, head.y + 6f, 130f, head.height - 12f);
            MenuArt.Plate(tag, p == 0 ? MenuArt.Gold : MenuArt.Frost, 5f);
            _ui.Text(tag, Tag(p), F(28), MenuArt.Ink, TextAnchor.MiddleCenter, 0f);
            int picked = _order[p].Count;
            string status = _ready[p] ? "READY" : picked == 0 ? "PICK A CAPTAIN" : picked < 3 ? "PICK 2ND" : human ? "READY?" : "...";
            if (!human && !_ready[p]) status = Online ? (picked == 0 ? "CHOOSING..." : "PICKING...") : "CHOOSING...";
            // الحالة سطر تحت الرأس (كانت تتداخل مع لوحة اللاعب في الشاشات الضيقة)
            _ui.Text(new Rect(area.x, head.yMax + 1f, area.width, 24f), status, F(20), _ready[p] ? MenuArt.Light(e) : MenuArt.Bone, TextAnchor.MiddleRight, 2f);

            // البطاقات
            float cardGap = Mathf.Max(14f, area.width * 0.025f);
            float footer = DeviceTier.Low ? 92f : 150f;
            float cw = (area.width - cardGap * 2f) / 3f;
            float chh = Mathf.Min(cw * 1.72f, area.height - headH - footer - 30f);
            float cy = area.y + headH + 26f;
            for (int i = 0; i < 3; i++)
            {
                var c = roster[i];
                bool focus = human && _cardFocus[p] == i && !_ready[p];
                int order = _order[p].IndexOf(i);
                float pop = MenuArt.Pop(Since, 0.12f + side * 0.1f + i * 0.06f, 0.42f);
                float lift = focus ? 14f + 3f * Mathf.Sin(t * 4f) : 0f;
                var r = new Rect(area.x + i * (cw + cardGap), cy + (1f - pop) * 70f - lift, cw, chh);
                DrawCard(r, c, e, focus, order, _ready[p], t, i);
                AddHit(r, KCard, side, i);
                if (focus)
                {
                    // السكن تحت البطاقة (واحد بس الحين: الأساسي)
                    int skin = _skin[p][i];
                    string skinName = c.Skins != null && skin < c.Skins.Length ? c.Skins[skin].Name : "ORIGINAL";
                    var sr = new Rect(r.x, r.yMax + 14f, r.width, DeviceTier.Low ? 0f : 52f);
                    if (sr.height > 0f)
                    {
                        MenuArt.Plate(sr, MenuArt.A(MenuArt.Ink, 0.85f), 4f, false);
                        _ui.Text(sr, "<  " + skinName + "  >", F(20), MenuArt.Bone, TextAnchor.MiddleCenter, 0f);
                        AddHit(new Rect(sr.x, sr.y, sr.width * 0.5f, sr.height), KSkin, side, -1);
                        AddHit(new Rect(sr.x + sr.width * 0.5f, sr.y, sr.width * 0.5f, sr.height), KSkin, side, 1);
                    }
                }
            }

            // تحت: سطر الشخصية المركزة، أو زر الجاهزية
            float fy = cy + chh + (DeviceTier.Low ? 14f : 80f);
            var fr = new Rect(area.x, fy, area.width, Mathf.Min(DeviceTier.Low ? 84f : 62f, area.yMax - fy));
            if (human && picked == 3 && !_ready[p])
            {
                var rb = new Rect(area.x + area.width * 0.25f, fr.y, area.width * 0.5f, Mathf.Max(fr.height, 70f));
                MenuArt.Draw(new Rect(rb.x - 30f, rb.y - 20f, rb.width + 60f, rb.height + 40f), MenuArt.Glow, MenuArt.A(MenuArt.Main(e), 0.5f + 0.2f * Mathf.Sin(t * 5f)));
                MenuArt.Plate(rb, MenuArt.Gold, 6f);
                _ui.Text(rb, "READY", F(34), MenuArt.Ink, TextAnchor.MiddleCenter, 0f);
                AddHit(rb, KReady, side);
            }
            else if (_ready[p])
            {
                _ui.TextOutlined(fr, Online && p == 0 && !_ready[1] ? "LOCKED IN  WAITING FOR RIVAL" : "LOCKED IN", F(32), MenuArt.Light(e), MenuArt.Ink, 3f);
            }
            else if (human)
            {
                var c = roster[_cardFocus[p]];
                _ui.Text(fr, "\"" + c.Tagline.ToUpperInvariant() + "\"", F(DeviceTier.Low ? 24 : 22), MenuArt.Bone, TextAnchor.MiddleCenter, 2f);
            }
        }

        /// <summary>بطاقة شخصية: خلفية مرسومة بلون العنصر، الشخصية مقصوصة، رقمها كبير وراها، اسمها ودورها تحت، وشارة الترتيب.</summary>
        private void DrawCard(Rect r, RosterCharacter c, TeamElement e, bool focus, int order, bool locked, float t, int i)
        {
            float border = 6f;
            if (focus) MenuArt.Draw(new Rect(r.x - 34f, r.y - 34f, r.width + 68f, r.height + 68f), MenuArt.Glow, MenuArt.A(MenuArt.Main(e), 0.6f));
            MenuArt.Fill(new Rect(r.x - border, r.y - border, r.width + border * 2f, r.height + border * 2f + 6f), MenuArt.Ink);
            if (focus) MenuArt.Fill(new Rect(r.x - border, r.y - border, r.width + border * 2f, r.height + border * 2f), MenuArt.Gold);
            // جزء مختلف من الخلفية لكل بطاقة
            var bg = MenuArt.Bg(e);
            float uw = 0.3f;
            float uh = Mathf.Min(1f, uw * (16f / 9f) / Mathf.Max(0.1f, r.width / r.height));
            _ui.Image(r, bg, order >= 0 || focus ? Color.white : new Color(0.75f, 0.75f, 0.8f, 1f), new Rect(0.06f + i * 0.3f, (1f - uh) * 0.5f, uw, uh));
            MenuArt.Fill(r, MenuArt.A(MenuArt.Ink, focus ? 0.05f : 0.25f));
            // الرقم الكبير
            _ui.TextOutlined(new Rect(r.x, r.y + 4f, r.width - 14f, r.height * 0.32f), c.Number.ToString(), F(r.width * 0.44f), MenuArt.A(MenuArt.Light(e), 0.32f), MenuArt.A(MenuArt.Ink, 0.25f), 3f, TextAnchor.UpperRight);
            // الشخصية
            float ph = r.height * 0.78f;
            GUI.BeginClip(r);
            MenuArt.Character(_ui, c, new Rect((r.width - ph) * 0.5f, r.height * 0.82f - ph, ph, ph), t, Color.white, false);
            GUI.EndClip();
            // الاسم والدور
            float nh = r.height * 0.24f;
            var nr = new Rect(r.x, r.yMax - nh, r.width, nh);
            MenuArt.Fill(nr, MenuArt.A(MenuArt.Ink, 0.92f));
            MenuArt.Fill(new Rect(nr.x, nr.y, nr.width, 5f), MenuArt.Main(e));
            _ui.TextOutlined(new Rect(nr.x, nr.y + 2f, nr.width, nh * 0.6f), c.Name, F(Mathf.Min(44f, r.width * 0.17f)), Color.white, MenuArt.Ink, 2.5f);
            _ui.Text(new Rect(nr.x, nr.y + nh * 0.56f, nr.width, nh * 0.38f), c.Role, F(Mathf.Min(22f, r.width * 0.085f)), MenuArt.Light(e), TextAnchor.MiddleCenter, 0f);
            // شارة الترتيب (1 = القائد)
            if (order >= 0)
            {
                float d = Mathf.Min(86f, r.width * 0.3f);
                var dr = new Rect(r.x - d * 0.22f, r.y - d * 0.22f, d, d);
                MenuArt.Draw(new Rect(dr.x - 4f, dr.y - 4f, dr.width + 8f, dr.height + 8f), MenuArt.Diamond, MenuArt.Ink);
                MenuArt.Draw(dr, MenuArt.Diamond, order == 0 ? MenuArt.Gold : MenuArt.Bone);
                _ui.Text(dr, (order + 1).ToString(), F(d * 0.46f), MenuArt.Ink, TextAnchor.MiddleCenter, 0f);
                if (order == 0)
                {
                    float tw = _ui.TextWidth("CAPTAIN", F(18)) + 34f;
                    var cr = new Rect(dr.xMax - 6f, dr.y + d * 0.28f, tw, d * 0.44f);
                    MenuArt.Plate(cr, MenuArt.Gold, 3f);
                    _ui.Text(cr, "CAPTAIN", F(18), MenuArt.Ink, TextAnchor.MiddleCenter, 0f);
                }
            }
        }

        private void DrawVersus(float w, float h)
        {
            MenuArt.Background(_ui, MenuArt.Clash, 0.5f);
            MenuArt.TickMotes(w, h, w * 0.5f);
            MenuArt.DrawMotes();
            float t = Time.unscaledTime;
            float s = Since;
            for (int i = 0; i < 4; i++)   // الشخصيات أول، ثم اللوحات
            {
                int side = i & 1;
                var e = side == 0 ? TeamElement.Fire : TeamElement.Ice;
                var pick = GameSession.Squads[0].Element == e ? GameSession.Squads[0] : GameSession.Squads[1];
                float enter = MenuArt.Enter(s, 0.05f, 0.45f);
                float dir = side == 0 ? -1f : 1f;
                float slide = (1f - enter) * w * 0.4f * dir;
                float cx = side == 0 ? w * 0.25f : w * 0.75f;
                float big = Mathf.Min(h * 0.94f, w * 0.52f), small = big * 0.8f;
                float baseY = h * (DeviceTier.Low ? 0.7f : 0.76f);   // لوحة الاسم فوق شريط التحميل بمسافة
                if (i < 2)
                {
                    var tint = new Color(0.72f, 0.72f, 0.78f, 1f);
                    MenuArt.Character(_ui, pick.At(1), new Rect(cx - small * (side == 0 ? 1f : 0.8f) + slide, h - small, small, small), t + 1f, tint, false);
                    MenuArt.Character(_ui, pick.At(2), new Rect(cx - small * (side == 0 ? 0.2f : 0f) + slide, h - small, small, small), t + 2f, tint, false);
                    MenuArt.Character(_ui, pick.At(0), new Rect(cx - big * 0.5f + slide, h - big, big, big), t, Color.white, true);
                    continue;
                }
                var kit = MatchSquads.KitOf(e);
                float pw = Mathf.Min(w * 0.38f, 640f);
                var plate = new Rect(cx - pw * 0.5f + slide, baseY - 8f, pw, 100f);
                MenuArt.Plate(plate, MenuArt.Main(e), 8f);
                _ui.TextOutlined(new Rect(plate.x, plate.y, plate.width, plate.height * 0.7f), kit.Name, F(46), Color.white, MenuArt.Ink, 3.5f);
                int me = Online && _lobby != null ? _lobby.LocalSlot : 0;
                int owner = GameSession.Squads[me].Element == e ? 0 : 1;
                _ui.Text(new Rect(plate.x, plate.y + plate.height * 0.6f, plate.width, plate.height * 0.38f), Tag(owner) + "   CAPTAIN " + pick.At(0).Name, F(22), MenuArt.Ink, TextAnchor.MiddleCenter, 0f);
            }
            // VS في النص مع وميض على خط المواجهة
            float flash = Mathf.Clamp01(1f - (s - 0.35f) * 2.2f) * (s > 0.35f ? 1f : 0f);
            if (flash > 0f) MenuArt.Fill(new Rect(0f, 0f, w, h), MenuArt.A(Color.white, flash * 0.55f));
            float ring = Mathf.Clamp01((s - 0.35f) / 0.6f);
            if (ring > 0f && ring < 1f)
            {
                float rs = Mathf.Lerp(120f, h * 1.4f, ring);
                MenuArt.Draw(new Rect(w * 0.5f - rs * 0.5f, h * 0.42f - rs * 0.5f, rs, rs), MenuArt.Ring, MenuArt.A(MenuArt.Bone, 1f - ring));
            }
            if (s > 0.3f)
            {
                float pop = MenuArt.Pop(s, 0.3f, 0.35f);
                float vs = 260f * pop * (DeviceTier.Low ? 0.85f : 1f);
                var vr = new Rect(w * 0.5f - vs, h * 0.42f - vs * 0.6f, vs * 2f, vs * 1.2f);
                _ui.TextTwoTone(vr, "VS", Mathf.RoundToInt(vs), MenuArt.Gold, MenuArt.Glacier, MenuArt.Ink, 10f * pop, 0.5f);
            }
            // التحميل
            float prog = Mathf.Clamp01(s / VersusSeconds);
            float bw = Mathf.Min(620f, w * 0.4f);
            var bar = new Rect(w * 0.5f - bw * 0.5f, h - Mathf.Max(Safe.y, 0f) - 70f, bw, 18f);
            MenuArt.Fill(new Rect(bar.x - 4f, bar.y - 4f, bar.width + 8f, bar.height + 8f), MenuArt.Ink);
            MenuArt.Fill(new Rect(bar.x, bar.y, bar.width * prog * 0.5f, bar.height), MenuArt.Molten);
            MenuArt.Fill(new Rect(bar.x + bar.width * (1f - prog * 0.5f), bar.y, bar.width * prog * 0.5f, bar.height), MenuArt.Glacier);
            string arena = ArenaLabel(Online ? ArenaKind.Fire : GameSession.Arena) + " ARENA";
            _ui.Text(new Rect(0f, bar.y - 50f, w, 40f), "LOADING  " + arena, F(22), MenuArt.Bone, TextAnchor.MiddleCenter, 2f);
        }

        private void DrawHub(float w, float h)
        {
            MenuArt.Background(_ui, MenuArt.Clash, 0.5f, 0.45f);
            MenuArt.TickMotes(w, h, w * 0.5f);
            MenuArt.DrawMotes(0.6f);
            Chrome("ONLINE", -1, w, h);
            float t = Time.unscaledTime;
            string[] labels = { "CREATE ROOM", "JOIN WITH CODE", "QUICK JOIN" };
            string[] subs = { "GET A CODE AND SEND IT TO A FRIEND", "TYPE THE CODE YOUR FRIEND SENT", "PLAY THE NEXT PLAYER WHO JOINS" };
            float x = Left, top = Top + 170f;
            float colW = Mathf.Min(w * 0.5f, 860f);
            float step = DeviceTier.Low ? 150f : 160f;
            for (int i = 0; i < 3; i++)
            {
                bool on = _focus == i;
                float enter = MenuArt.Enter(Since, 0.05f * i, 0.3f);
                var r = new Rect(x - (1f - enter) * 80f + (on ? 24f : 0f), top + step * i, colW, step - 30f);
                if (on) MenuArt.Draw(new Rect(r.x - 30f, r.y - 24f, r.width + 60f, r.height + 48f), MenuArt.Glow, MenuArt.A(MenuArt.Molten, 0.35f + 0.1f * Mathf.Sin(t * 4f)));
                MenuArt.Plate(r, on ? MenuArt.Gold : MenuArt.A(MenuArt.Ink, 0.78f), on ? 7f : 4f, on);
                _ui.Text(new Rect(r.x + 56f, r.y + 8f, r.width - 100f, r.height * 0.56f), labels[i], F(44), on ? MenuArt.Ink : Web ? MenuArt.Bone : MenuArt.Mute, TextAnchor.MiddleLeft, on ? 0f : 2f);
                _ui.Text(new Rect(r.x + 56f, r.y + r.height * 0.52f, r.width - 100f, r.height * 0.4f), subs[i], F(21), on ? MenuArt.A(MenuArt.Ink, 0.75f) : MenuArt.Mute, TextAnchor.MiddleLeft, 0f);
                AddHit(r, KMenu, i);
            }
            if (!DeviceTier.Low || w > 1400f)
            {
                var info = new Rect(w - Left - Mathf.Min(w * 0.34f, 560f), top, Mathf.Min(w * 0.34f, 560f), step * 3f - 30f);
                MenuArt.Plate(info, MenuArt.A(MenuArt.Navy, 0.85f), 6f, false);
                _ui.Text(new Rect(info.x + 50f, info.y + 30f, info.width - 90f, 50f), "ONLINE TRIAL", F(30), MenuArt.Frost, TextAnchor.MiddleLeft, 0f);
                _ui.Text(new Rect(info.x + 50f, info.y + 90f, info.width - 90f, info.height - 120f),
                    "ONE PLAYER CREATES A ROOM,\nTHE OTHER TYPES ITS CODE.\n\nBOTH OPEN THE SAME GAME LINK,\nON PHONE OR COMPUTER.\n\nHALVES ARE " + (GameSession.OnlineHalfSeconds / 60) + " MINUTES ONLINE.",
                    F(22), MenuArt.Bone, TextAnchor.UpperLeft, 0f);
            }
            Hints(w, h, "UP / DOWN  MOVE        A / ENTER  SELECT        B / ESC  BACK");
        }

        private void CodeTiles(float cx, float y, float tile, string code, bool blink)
        {
            float gap = tile * 0.18f;
            float x0 = cx - (tile * 4f + gap * 3f) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(x0 + i * (tile + gap), y, tile, tile * 1.12f);
                bool filled = i < code.Length;
                MenuArt.Plate(r, filled ? MenuArt.Bone : MenuArt.A(MenuArt.Ink, 0.8f), 7f, filled);
                string ch = filled ? code[i].ToString() : (blink && i == code.Length && Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f ? "_" : "");
                _ui.Text(r, ch, F(tile * 0.62f), filled ? MenuArt.Ink : MenuArt.Gold, TextAnchor.MiddleCenter, 0f);
            }
        }

        private void DrawCode(float w, float h)
        {
            MenuArt.Background(_ui, MenuArt.Clash, 0.5f, 0.5f);
            Chrome("JOIN WITH CODE", 0, w, h);
            bool low = DeviceTier.Low;
            float tile = low ? 96f : 120f;
            float ty = Top + (low ? 104f : 140f);
            CodeTiles(w * 0.5f, ty, tile, _code, true);
            float keyTop = ty + tile * 1.12f + (low ? 26f : 50f);
            float bottom = h - Mathf.Max(Safe.y, 0f) - (Touch ? 14f : 90f);
            float kh = Mathf.Min(low ? 100f : 96f, (bottom - keyTop) / 4f - 10f);
            float kw = Mathf.Min(low ? 124f : 112f, (w - Left * 2f) / 8f - 10f);
            float gap = 10f;
            float x0 = (w - (kw * 8f + gap * 7f)) * 0.5f;
            for (int i = 0; i < CodeLetters.Length; i++)
            {
                int row = i / 8, col = i % 8;
                var r = new Rect(x0 + col * (kw + gap), keyTop + row * (kh + gap), kw, kh);
                bool on = _focus == i;
                MenuArt.Plate(r, on ? MenuArt.Gold : MenuArt.A(MenuArt.Ink, 0.8f), 4f, on);
                _ui.Text(r, CodeLetters[i].ToString(), F(38), on ? MenuArt.Ink : MenuArt.Bone, TextAnchor.MiddleCenter, 0f);
                AddHit(r, KKey, i);
            }
            int del = CodeLetters.Length, join = del + 1;
            float ry = keyTop + 3f * (kh + gap);
            var dr = new Rect(x0, ry, kw * 3f + gap * 2f, kh);
            var jr = new Rect(x0 + 4f * (kw + gap), ry, kw * 4f + gap * 3f, kh);
            MenuArt.Plate(dr, _focus == del ? MenuArt.Gold : MenuArt.A(MenuArt.Ink, 0.8f), 4f, _focus == del);
            _ui.Text(dr, "DELETE", F(30), _focus == del ? MenuArt.Ink : MenuArt.Bone, TextAnchor.MiddleCenter, 0f);
            bool ready = _code.Length == 4;
            MenuArt.Plate(jr, _focus == join ? MenuArt.Gold : ready ? MenuArt.Molten : MenuArt.A(MenuArt.Ink, 0.8f), 5f, _focus == join || ready);
            _ui.Text(jr, "JOIN ROOM", F(32), _focus == join ? MenuArt.Ink : ready ? Color.white : MenuArt.Mute, TextAnchor.MiddleCenter, 0f);
            AddHit(dr, KKey, del);
            AddHit(jr, KKey, join);
            Hints(w, h, "TYPE THE 4 LETTERS        ENTER  JOIN        BACKSPACE  DELETE        ESC  BACK");
        }

        private void DrawLobby(float w, float h)
        {
            MenuArt.Background(_ui, MenuArt.Clash, 0.5f, 0.45f);
            MenuArt.TickMotes(w, h, w * 0.5f);
            MenuArt.DrawMotes(0.6f);
            Chrome("ONLINE", 0, w, h);
            float t = Time.unscaledTime;
            bool failed = _lobby == null || _lobby.Current == OnlineMatch.Phase.Failed;
            bool low = DeviceTier.Low;
            float cy = Top + (low ? 120f : 170f);
            if (!_quick && !string.IsNullOrEmpty(_code))
            {
                _ui.Text(new Rect(0f, cy, w, 40f), "ROOM CODE", F(26), MenuArt.Mute, TextAnchor.MiddleCenter, 0f);
                CodeTiles(w * 0.5f, cy + 50f, low ? 104f : 132f, _code, false);
                cy += 50f + (low ? 104f : 132f) * 1.12f + 40f;
            }
            string dots = new string('.', 1 + (int)(t * 2.5f) % 3);
            string status;
            if (failed) status = _lobby?.Error ?? "NOT CONNECTED";
            else if (_lobby.Current == OnlineMatch.Phase.Connecting) status = "CONNECTING" + dots;
            else if (_lobby.Current == OnlineMatch.Phase.Waiting) status = _quick ? "LOOKING FOR AN OPPONENT" + dots : "WAITING FOR YOUR FRIEND" + dots;
            else status = "OPPONENT FOUND" + dots;
            _ui.TextOutlined(new Rect(0f, cy, w, 80f), status, F(48), failed ? MenuArt.Gold : MenuArt.Bone, MenuArt.Ink, 3.5f);
            string help = failed ? "CHECK THE CODE AND THAT BOTH OF YOU OPENED THE SAME GAME LINK."
                : _quick ? "ROOM " + (_room ?? "").ToUpperInvariant() + "   THE NEXT PLAYER WHO PICKS QUICK JOIN PLAYS YOU."
                : "ON YOUR FRIEND'S DEVICE: ONLINE  >  JOIN WITH CODE";
            _ui.Text(new Rect(w * 0.1f, cy + 84f, w * 0.8f, 50f), help, F(22), MenuArt.Mute, TextAnchor.MiddleCenter, 0f);
            if (!failed)
            {
                // دوارة انتظار بلون النار والثلج
                for (int i = 0; i < 8; i++)
                {
                    float a = t * 4f + i * Mathf.PI / 4f;
                    var c = i % 2 == 0 ? MenuArt.Molten : MenuArt.Glacier;
                    float rr = 34f;
                    var pr = new Rect(w * 0.5f + Mathf.Cos(a) * rr - 7f, cy + 180f + Mathf.Sin(a) * rr - 7f, 14f, 14f);
                    MenuArt.Draw(pr, MenuArt.Diamond, MenuArt.A(c, 0.3f + 0.7f * ((i + (int)(t * 8f)) % 8) / 8f));
                }
            }
            float by = h - Mathf.Max(Safe.y, 0f) - (Touch ? 130f : 190f);
            if (failed)
            {
                var rr = new Rect(w * 0.5f - 300f, by, 280f, 88f);
                MenuArt.Plate(rr, MenuArt.Gold, 6f);
                _ui.Text(rr, "TRY AGAIN", F(32), MenuArt.Ink, TextAnchor.MiddleCenter, 0f);
                AddHit(rr, KRetry);
            }
            var br = failed ? new Rect(w * 0.5f + 20f, by, 280f, 88f) : new Rect(w * 0.5f - 140f, by, 280f, 88f);
            MenuArt.Plate(br, MenuArt.A(MenuArt.Ink, 0.85f), 5f);
            _ui.Text(br, failed ? "BACK" : "CANCEL", F(32), MenuArt.Bone, TextAnchor.MiddleCenter, 0f);
            AddHit(br, KBack);
            Hints(w, h, failed ? "A / ENTER  TRY AGAIN        B / ESC  BACK" : "B / ESC  CANCEL");
        }
    }
}
