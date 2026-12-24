using System;
using System.Collections.Generic;
using Game.Presentation.View;
using Game.Presentation.View.Art;
using Game.Presentation.Match;
using Game.Simulation.AI;
using UnityEngine;
using Gamepad = UnityEngine.InputSystem.Gamepad;
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Mouse = UnityEngine.InputSystem.Mouse;
using Pointer = UnityEngine.InputSystem.Pointer;

namespace Game.Presentation.Hud
{
    /// <summary>
    /// قوائم داخل المباراة (الإيقاف، نهاية المباراة، حالة الأونلاين) والإعدادات والأزرار (من المباراة أو من الواجهة، FrontEnd).
    /// تشتغل بالكيبورد (أسهم + Enter/Esc) واليد (العصا أو الأسهم + A، Start للإيقاف) والماوس واللمس.
    /// النصوص بحروف لاتينية بس: خط Russo One ما فيه رموز الأسهم وأزرار سوني. الشكل من MenuArt (D-079).
    /// الإعدادات تنحفظ (GameSession)، والقرارات (كمّل، أعد، غيّر الشخصيات، القائمة) ترجع لـMatchRunner كفعل.
    /// </summary>
    public sealed class GameMenu
    {
        /// <summary>Main = فُتحت من الواجهة (FrontEnd): الرجوع يقفلها وترجع الواجهة.</summary>
        public enum Page { None, Main, Pause, FullTime, Controls, Settings, Online }
        public enum Command { None, Resume, Restart, MainMenu, PlayOnline, ChangeSquad, Quit }

        /// <summary>سطر الحالة في صفحة الأونلاين (ينتظر خصم، انقطع، ...).</summary>
        public string OnlineStatus { get; set; }
        public string OnlineRoom { get; set; }
        /// <summary>مباراة أونلاين: الإيقاف بدون "إعادة" (ما نقدر نوقف الخصم)، وصفحة الأونلاين فيها "العب مرة ثانية".</summary>
        public bool Online { get; set; }
        /// <summary>صفحة الأونلاين: الاتصال انقطع أو فشل (تطلع "العب مرة ثانية").</summary>
        public bool OnlineFailed { get; set; }

        private sealed class Row
        {
            public string Label;
            public Func<string> Value;          // null = زر
            public Action<int> Change;          // يسار/يمين
            public Command Action;
            public Rect Rect;
        }

        private readonly UiPainter _ui = new UiPainter();
        private readonly TeamKit[] _kits;
        private readonly List<Row> _rows = new List<Row>();
        private Page _page = Page.None;
        private int _focus;
        private float _stickCooldown;
        private float _openedAt;
        private float _lastInputAt;
        private bool _armed;       // الأزرار كلها انرفعت بعد فتح الصفحة
        private bool _stickArmed;  // العصا رجعت للوسط بعد فتح الصفحة
        private int[] _finalScore;

        /// <summary>تغيّر إعداد يحتاج مباراة جديدة (الملعب أو مدة الشوط).</summary>
        public bool NeedsRestart { get; private set; }

        /// <summary>ثواني من آخر حركة في القائمة.</summary>
        public float IdleSeconds => Time.unscaledTime - _lastInputAt;

        public GameMenu(TeamKit[] kits) { _kits = kits; }

        public Page Current => _page;
        public bool IsOpen => _page != Page.None;

        public void Open(Page page, int[] score = null)
        {
            if (page == Page.Pause) _parent = page;
            _page = page;
            _focus = 0;
            _openedAt = Time.unscaledTime;
            _lastInputAt = Time.unscaledTime;
            _armed = false;
            _stickArmed = false;
            if (score != null) _finalScore = (int[])score.Clone();
            Build();
        }

        /// <summary>الإعدادات أو الأزرار من الواجهة: الرجوع يقفل الصفحة (الواجهة ترجع).</summary>
        public void OpenSub(Page page)
        {
            _parent = Page.Main;
            Open(page);
        }

        public void Close() => _page = Page.None;

        private void Build()
        {
            _rows.Clear();
            switch (_page)
            {
                case Page.Pause:
                    Button("RESUME", Command.Resume);
                    if (!Online) Button("RESTART MATCH", Command.Restart);
                    Button("SETTINGS", Command.None, () => Open(Page.Settings));
                    Button("CONTROLS", Command.None, () => Open(Page.Controls));
                    Button("MAIN MENU", Command.MainMenu);
                    break;
                case Page.Online:
                    if (OnlineFailed) Button("PLAY AGAIN", Command.PlayOnline);
                    Button("MAIN MENU", Command.MainMenu);
                    break;
                case Page.Settings:
                    Settings();
                    Button("BACK", Command.None, GoBack);
                    break;
                case Page.FullTime:
                    if (Online) Button("PLAY AGAIN", Command.PlayOnline); else Button("REMATCH", Command.Restart);
                    Button("CHANGE CHARACTERS", Command.ChangeSquad);
                    Button("MAIN MENU", Command.MainMenu);
                    break;
                case Page.Controls:
                    Button("BACK", Command.None, GoBack);
                    break;
            }
        }

        /// <summary>صفحات الإعدادات والأزرار ترجع للصفحة اللي فتحتها (الإيقاف، أو الواجهة).</summary>
        private Page _parent = Page.Pause;

        private void GoBack()
        {
            GameSession.Save();   // الويب: الإعدادات تنكتب على القرص بس مع Save
            if (_parent == Page.Main) Close(); else Open(_parent);
        }

        private void Settings()
        {
            Option("DIFFICULTY", () => DifficultyName(GameSession.Difficulty),
                d => GameSession.Difficulty = (CpuLevel)Mod((int)GameSession.Difficulty + d, 3));
            Option("ARENA", () => GameSession.Arena == ArenaKind.Fire ? "VOLCANO" : "CLASSIC",
                d => { GameSession.Arena = (ArenaKind)Mod((int)GameSession.Arena + d, 2); NeedsRestart = true; });
            Option("HALF LENGTH", () => $"{GameSession.HalfSeconds / 60} MIN",
                d =>
                {
                    int i = Array.IndexOf(GameSession.HalfOptions, GameSession.HalfSeconds);
                    GameSession.HalfSeconds = GameSession.HalfOptions[Mod(i + d, GameSession.HalfOptions.Length)];
                    NeedsRestart = true;
                });
            Option("CAMERA", () => CameraName(GameSession.CameraView),
                d => { var m = GameSession.CameraView; for (int k = 0; k < Mod(d, 4); k++) m = CameraProfile.Next(m); GameSession.CameraView = m; });
            Option("SCREEN SHAKE", () => GameSession.Shake ? "ON" : "OFF", d => GameSession.Shake = !GameSession.Shake);
            Option("SOUND", () => GameSession.Sound ? "ON" : "OFF", d => GameSession.Sound = !GameSession.Sound);
            // مؤثرات الشكل (D-078): كل واحد بمفتاح
            FxOption("CEL SHADING", VisualFx.Cel);
            FxOption("RIM LIGHT", VisualFx.Rim);
            FxOption("BLOOM", VisualFx.Bloom);
            FxOption("SQUASH & STRETCH", VisualFx.Squash);
            FxOption("ANTICIPATION", VisualFx.Anticipation);
            FxOption("PARTICLES", VisualFx.Particles);
        }

        private void FxOption(string label, VisualFx fx) =>
            Option(label, () => GameSession.Has(fx) ? "ON" : "OFF", _ => GameSession.Toggle(fx));

        /// <summary>ثلاث مستويات بس في القائمة (سهل، متوسط، صعب). Expert يبقى للتجارب (botmatch).</summary>
        public static string DifficultyName(CpuLevel l) => l switch
        {
            CpuLevel.Easy => "EASY",
            CpuLevel.Normal => "MEDIUM",
            _ => "HARD",
        };

        public static string CameraName(CameraMode m) => m switch
        {
            CameraMode.Arena => "ARCADE",
            CameraMode.Competitive => "WIDE",
            CameraMode.Classic => "SIDE",
            _ => "CINEMATIC",
        };

        private void Button(string label, Command action, Action extra = null) =>
            _rows.Add(new Row { Label = label, Action = action, Change = extra == null ? null : _ => extra() });

        private void Option(string label, Func<string> value, Action<int> change) =>
            _rows.Add(new Row { Label = label, Value = value, Change = change });

        private static int Mod(int a, int n) => ((a % n) + n) % n;

        /// <summary>يقرأ تنقل القائمة كل إطار. يرجع الأمر لو انختار.</summary>
        public Command Update()
        {
            if (!IsOpen || _rows.Count == 0) return Command.None;
            var kb = Keyboard.current;
            var pointer = Pointer.current;
            // ضغطة الفتح نفسها ما تختار: الأزرار لازم تنرفع كلها بعد الفتح، وفي نهاية المباراة ننتظر أطول
            // (اللي يضغط وقت الصافرة ما يعيد المباراة بالغلط)
            if (!_armed)
            {
                float guard = _page == Page.FullTime ? 0.8f : 0.2f;
                bool held = pointer != null && pointer.press.isPressed;
                if (kb != null) held |= kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed || kb.jKey.isPressed || kb.escapeKey.isPressed;
                foreach (var pad in Gamepad.all) held |= pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.startButton.isPressed;
                if (held || Time.unscaledTime - _openedAt < guard) return Command.None;
                _armed = true;
            }
            int move = 0, change = 0;
            bool select = false, back = false;
            if (kb != null)
            {
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) move--;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) move++;
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) change--;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) change++;
                select |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame;
                back |= kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame;
            }
            _stickCooldown -= Time.unscaledDeltaTime;
            foreach (var pad in Gamepad.all)
            {
                if (pad.dpad.up.wasPressedThisFrame) move--;
                if (pad.dpad.down.wasPressedThisFrame) move++;
                if (pad.dpad.left.wasPressedThisFrame) change--;
                if (pad.dpad.right.wasPressedThisFrame) change++;
                Vector2 st = pad.leftStick.ReadValue();
                if (st.magnitude < 0.3f) _stickArmed = true;   // عصا ماسكها من اللعب ما تحرك القائمة
                if (_stickArmed && _stickCooldown <= 0f && st.magnitude > 0.6f)
                {
                    if (Mathf.Abs(st.y) > Mathf.Abs(st.x)) move += st.y > 0 ? -1 : 1; else change += st.x > 0 ? 1 : -1;
                    _stickCooldown = 0.22f;
                }
                select |= pad.buttonSouth.wasPressedThisFrame;
                back |= pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;
            }

            // الماوس واللمس: ضغطة على صف تختاره، وعلى نص الصف الأيمن تغير قيمته
            bool pressed = pointer != null && pointer.press.wasPressedThisFrame;
            if (pressed || (pointer is Mouse && pointer.delta.ReadValue().sqrMagnitude > 0f))
            {
                Vector2 p = _ui.FromScreen(pointer.position.ReadValue());
                if (pressed && _backRect.Contains(p)) back = true;
                for (int i = 0; i < _rows.Count; i++)
                {
                    if (!_rows[i].Rect.Contains(p)) continue;
                    if (_focus != i && !pressed) MenuSfx.Play(MenuSfx.Cue.Move, 0.5f);
                    _focus = i;
                    if (!pressed) break;
                    if (_rows[i].Value != null) change = p.x > _rows[i].Rect.center.x ? 1 : -1; else select = true;
                }
            }

            if (move != 0 || change != 0 || select || back) _lastInputAt = Time.unscaledTime;
            if (move != 0) { _focus = Mod(_focus + move, _rows.Count); MenuSfx.Play(MenuSfx.Cue.Move); }
            var row = _rows[_focus];
            if (change != 0 && row.Value != null) { row.Change(change); MenuSfx.Play(MenuSfx.Cue.Move); }
            if (select)
            {
                if (row.Value != null) { row.Change(1); MenuSfx.Play(MenuSfx.Cue.Move); }
                else if (row.Action != Command.None) { MenuSfx.Play(MenuSfx.Cue.Confirm); return row.Action; }
                else { MenuSfx.Play(MenuSfx.Cue.Confirm); row.Change?.Invoke(0); }
            }
            if (back)
            {
                if (_page == Page.Pause) { MenuSfx.Play(MenuSfx.Cue.Back); return Command.Resume; }
                if (_page == Page.Controls || _page == Page.Settings) { MenuSfx.Play(MenuSfx.Cue.Back); GoBack(); }
            }
            return Command.None;
        }

        private Rect _backRect;
        private static bool Touch => DeviceTier.Low || LaunchOptions.ForceTouch || Application.isMobilePlatform;
        private static int F(float s) => Mathf.RoundToInt(s * (DeviceTier.Low ? 0.86f : 1f));

        public void Draw()
        {
            if (!IsOpen) return;
            var old = _ui.Begin();
            float w = _ui.Width, h = _ui.Height;
            var safe = _ui.Safe;
            float since = Time.unscaledTime - _openedAt;
            float enter = MenuArt.Enter(since, 0f, 0.3f);
            bool sub = _parent == Page.Main;

            // ستارة: الملعب يبان وراها حي. لوح غامق يسار بخط مواجهة (نار فوق ← ثلج تحت) على حافته
            if (!sub) MenuArt.Fill(new Rect(0f, 0f, w, h), MenuArt.A(MenuArt.Ink, 0.35f * enter));
            float slabW = Mathf.Min(w * 0.5f, _page == Page.Settings ? w : 900f);
            if (_page == Page.Settings) slabW = w;
            float sx = -slabW * (1f - enter);
            MenuArt.Fill(new Rect(sx, 0f, slabW, h), MenuArt.A(MenuArt.Ink, _page == Page.Settings ? 0.8f : 0.86f));
            if (_page != Page.Settings)
            {
                int n = 12;
                for (int i = 0; i < n; i++)
                    MenuArt.Fill(new Rect(sx + slabW, h * i / n, 8f, h / n + 1f), Color.Lerp(MenuArt.Molten, MenuArt.Glacier, i / (float)(n - 1)));
                MenuArt.Draw(new Rect(sx + slabW - 60f, 0f, 120f, h), MenuArt.Glow, MenuArt.A(MenuArt.Gold, 0.08f));
            }

            float x = Mathf.Max(safe.x + 30f, w * 0.05f) + sx, y = Mathf.Max(safe.y + 20f, h * 0.06f);
            float panelW = Mathf.Min(slabW - (x - sx) - 70f, 760f);
            if (Touch && (_page == Page.Settings || _page == Page.Controls))
            {
                _backRect = new Rect(x, y, 150f, 92f);
                MenuArt.Plate(_backRect, MenuArt.A(MenuArt.Bone, 0.95f), 5f);
                _ui.Text(_backRect, "BACK", F(34), MenuArt.Ink, TextAnchor.MiddleCenter, 0f);
            }
            else _backRect = default;
            float tx = _backRect.width > 0f ? x + 180f : x;
            switch (_page)
            {
                case Page.Pause:
                    _ui.TextOutlined(new Rect(x, y, panelW, 110f), "PAUSED", F(96), MenuArt.Bone, MenuArt.Ink, 5f, TextAnchor.MiddleLeft);
                    y += 150f;
                    break;
                case Page.FullTime:
                    y = DrawResult(x, y, panelW, w, h, since);
                    break;
                case Page.Controls:
                    DrawControls(tx, y, panelW, h);
                    y = h - Mathf.Max(safe.y, 0f) - 130f;
                    break;
                case Page.Settings:
                    _ui.TextOutlined(new Rect(tx, y, panelW, 100f), "SETTINGS", F(80), MenuArt.Bone, MenuArt.Ink, 4.5f, TextAnchor.MiddleLeft);
                    y += 130f;
                    break;
                case Page.Online:
                    _ui.Text(new Rect(x, y, panelW, 40f), "ONLINE   ROOM " + (OnlineRoom ?? "").ToUpperInvariant(), F(26), MenuArt.Gold, TextAnchor.MiddleLeft, 0f);
                    _ui.TextOutlined(new Rect(x, y + 50f, panelW, 90f), OnlineStatus ?? "", F(48), MenuArt.Bone, MenuArt.Ink, 3.5f, TextAnchor.MiddleLeft);
                    _ui.Text(new Rect(x, y + 150f, panelW, 70f), "OPEN THE GAME ON A SECOND DEVICE AND PICK ONLINE.\nBOTH OF YOU JOIN THE SAME ROOM.", F(20), MenuArt.Mute, TextAnchor.UpperLeft, 0f);
                    y += 250f;
                    break;
            }

            // الصفوف: لو ما تكفي بعمود واحد (الإعدادات على الجوال) تنقسم أعمدة. الصف ما يصغر عن حجم الإصبع
            float bottom = h - Mathf.Max(safe.y, 0f) - (Touch ? 20f : 90f);
            float minStep = Touch ? 90f : 56f, maxStep = 92f;
            int perCol = Mathf.Max(1, Mathf.FloorToInt((bottom - y) / minStep));
            int cols = Mathf.CeilToInt(_rows.Count / (float)perCol);
            int rowsPerCol = Mathf.CeilToInt(_rows.Count / (float)cols);
            float step = Mathf.Clamp((bottom - y) / rowsPerCol, minStep, maxStep);
            float colGap = 40f;
            float colW = cols == 1 ? panelW : Mathf.Min(720f, (w - (x - sx) * 2f - colGap * (cols - 1)) / cols);
            float rowH = step - (Touch ? 14f : 12f);
            float t = Time.unscaledTime;
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                bool focus = i == _focus;
                int c = i / rowsPerCol, rI = i % rowsPerCol;
                float e2 = MenuArt.Enter(since, 0.03f * i, 0.28f);
                float rx = x + c * (colW + colGap) - (1f - e2) * 60f + (focus ? 16f : 0f);
                row.Rect = new Rect(rx, y + rI * step, colW, rowH);
                if (focus)
                {
                    MenuArt.Draw(new Rect(row.Rect.x - 24f, row.Rect.y - 18f, row.Rect.width + 48f, row.Rect.height + 36f), MenuArt.Glow, MenuArt.A(MenuArt.Molten, 0.3f + 0.08f * Mathf.Sin(t * 4f)));
                    MenuArt.Plate(row.Rect, MenuArt.Gold, 6f);
                    MenuArt.Draw(new Rect(row.Rect.x + rowH * 0.18f, row.Rect.y, 12f, row.Rect.height), MenuArt.SlantTex, MenuArt.Molten);
                }
                else MenuArt.Plate(row.Rect, MenuArt.A(MenuArt.Bone, 0.07f), 3f, false, 0.6f);
                float fs = row.Value == null ? Mathf.Min(38f, rowH * 0.48f) : Mathf.Min(30f, rowH * 0.42f);
                _ui.Text(new Rect(row.Rect.x + 40f, row.Rect.y, colW * 0.6f, rowH), row.Label, F(fs), focus ? MenuArt.Ink : MenuArt.Bone, TextAnchor.MiddleLeft, focus ? 0f : 2f);
                if (row.Value != null)
                {
                    string v = row.Value();
                    bool on = v == "ON";
                    Color vc = focus ? MenuArt.Ink : v == "OFF" ? MenuArt.Mute : on ? MenuArt.Gold : MenuArt.Bone;
                    _ui.Text(new Rect(row.Rect.x + colW * 0.4f, row.Rect.y, colW * 0.6f - 36f, rowH), focus ? $"<  {v}  >" : v, F(Mathf.Min(28f, rowH * 0.4f)), vc, TextAnchor.MiddleRight, 0f);
                }
            }

            float footY = h - Mathf.Max(safe.y, 0f) - 64f;
            if (NeedsRestart && _parent == Page.Pause && (_page == Page.Pause || _page == Page.Settings))
                _ui.Text(new Rect(x, footY - 40f, w - x * 2f, 30f), "ARENA AND HALF LENGTH START WITH THE NEXT MATCH", F(18), MenuArt.Mute, TextAnchor.MiddleLeft, 0f);
            if (!Touch)
                _ui.Text(new Rect(x, footY, w - x - 40f, 40f), "UP / DOWN  SELECT     LEFT / RIGHT  CHANGE     ENTER / A  CONFIRM     ESC / B  BACK", F(18), MenuArt.Mute, TextAnchor.MiddleLeft, 0f);
            _ui.End(old);
        }

        /// <summary>نهاية المباراة: الفائز بألوان عنصره، النتيجة كبيرة، وقائد الفائز واقف يمين فوق الملعب.</summary>
        private float DrawResult(float x, float y, float panelW, float w, float h, float since)
        {
            int a = _finalScore != null ? _finalScore[0] : 0, b = _finalScore != null ? _finalScore[1] : 0;
            int win = a == b ? -1 : a > b ? 0 : 1;
            var wk = win >= 0 ? _kits[win] : null;
            // قائد الفائز (أو قائدين التعادل) على يمين الشاشة
            float ch = h * 0.84f;
            float pop = MenuArt.Enter(since, 0.15f, 0.5f);
            for (int team = 0; team < 2; team++)
            {
                if (win >= 0 && team != win) continue;
                var cap = CaptainOf(team);
                if (cap == null) continue;
                float cx = win >= 0 ? w * 0.74f : w * (team == 0 ? 0.64f : 0.86f);
                MenuArt.Character(_ui, cap, new Rect(cx - ch * 0.5f + (1f - pop) * 200f, h - ch, ch, ch), Time.unscaledTime, new Color(1f, 1f, 1f, pop), true);
            }
            _ui.Text(new Rect(x, y, panelW, 40f), "FULL TIME", F(30), MenuArt.Gold, TextAnchor.MiddleLeft, 0f);
            string title = win < 0 ? "DRAW" : wk.Name + "\nWIN";
            Color top = win < 0 ? MenuArt.Bone : MenuArt.Light(wk.Element), bottom = win < 0 ? MenuArt.Mute : MenuArt.Main(wk.Element);
            float bp = MenuArt.Pop(since, 0.05f, 0.4f);
            int fs = Mathf.RoundToInt(F(win < 0 ? 110 : 78) * Mathf.Lerp(0.7f, 1f, bp));
            _ui.TextTwoTone(new Rect(x, y + 44f, panelW, win < 0 ? 130f : 190f), title, fs, top, bottom, MenuArt.Ink, 5f, 0.5f, TextAnchor.MiddleLeft);
            y += win < 0 ? 190f : 250f;
            // النتيجة: شارة كل فريق بلونه
            float bw = 150f, bh = 84f;
            float[] px = { x, x + bw + 300f };
            for (int team = 0; team < 2; team++)
            {
                var k = _kits[team];
                var r = new Rect(px[team], y, bw, bh);
                MenuArt.Plate(r, MenuArt.Main(k.Element), 6f);
                _ui.TextOutlined(r, k.Short, F(40), Color.white, MenuArt.Ink, 3f);
            }
            _ui.TextOutlined(new Rect(x + bw + 10f, y - 14f, 110f, bh + 28f), a.ToString(), F(80), MenuArt.Bone, MenuArt.Ink, 4f);
            _ui.Text(new Rect(x + bw + 120f, y, 60f, bh), "-", F(60), MenuArt.Mute, TextAnchor.MiddleCenter, 0f);
            _ui.TextOutlined(new Rect(x + bw + 180f, y - 14f, 110f, bh + 28f), b.ToString(), F(80), MenuArt.Bone, MenuArt.Ink, 4f);
            y += bh + 50f;
            if (Online && OnlineFailed && !string.IsNullOrEmpty(OnlineStatus))
            {
                _ui.Text(new Rect(x, y - 20f, panelW, 36f), OnlineStatus, F(22), MenuArt.Gold, TextAnchor.MiddleLeft, 0f);
                y += 30f;
            }
            return y;
        }

        /// <summary>قائد الفريق من تشكيلة المباراة (GameSession)، أو أول شخصية في عنصره.</summary>
        private RosterCharacter CaptainOf(int team)
        {
            var e = _kits[team].Element;
            var pick = GameSession.Squads[team];
            if (pick != null && pick.Element == e && pick.Valid) return pick.At(0);
            var roster = CharacterRoster.OfElement(e);
            return roster.Length > 1 ? roster[1] : roster.Length > 0 ? roster[0] : null;
        }

        private static readonly string[,] TouchLines = new string[,]
            {
                { "MOVE", "DRAG ON THE LEFT" },
                { "SHOOT / HIT", "HOLD TO CHARGE, RELEASE TO SHOOT" },
                { "PASS / SWITCH", "PASS OR CHANGE PLAYER" },
                { "JUMP / SLIDE", "BEAT A SLIDE OR SLIDE TACKLE" },
                { "GUARD / DODGE", "DOUBLE-TAP THE MOVE STICK" },
                { "TURBO / POWER", "HOLD FOR SPEED / USE POWER" },
                { "POWER LOB", "HOLD TURBO + TAP PASS WHEN READY" },
                { "FINISH", "TAP SHOOT INSIDE THE RING" },
                { "PAUSE", "TOP LEFT  ·  CAMERA IN SETTINGS" }
            };

        private static readonly string[,] PadLines = new string[,]
            {
                { "MOVE", "LEFT STICK  ·  WASD  ·  TOUCH LEFT SIDE" },
                { "TOUCH BUTTONS", "CHANGE WITH THE BALL: SHOOT / HIT" },
                { "PASS / SWITCH", "A (CROSS)  ·  J" },
                { "SHOOT / HIT", "X (SQUARE)  ·  K   (HOLD TO CHARGE)" },
                { "SLIDE · JUMP", "B (CIRCLE)  ·  L" },
                { "SPIN / DODGE", "Y (TRIANGLE)  ·  I" },
                { "POWER LOB / FINISH", "TURBO + PASS, THEN SHOOT IN CIRCLE" },
                { "TURBO", "R2 / RT  ·  SHIFT" },
                { "POWER", "L2 / LT  ·  SPACE" },
                { "CAMERA", "SHARE / VIEW  ·  C" },
                { "PAUSE", "START / MENU  ·  ESC / P" },
            };


        private void DrawControls(float x, float y, float panelW, float h)
        {
            _ui.TextOutlined(new Rect(x, y, panelW, 90f), "CONTROLS", F(72), MenuArt.Bone, MenuArt.Ink, 4f, TextAnchor.MiddleLeft);
            string[,] lines = DeviceTier.Low || LaunchOptions.ForceTouch ? TouchLines : PadLines;
            float ly = y + 110f;
            float lineStep = Mathf.Min(54f, (h - 160f - ly) / lines.GetLength(0));
            for (int i = 0; i < lines.GetLength(0); i++)
            {
                if (i % 2 == 0) MenuArt.Fill(new Rect(x - 16f, ly - 4f, panelW + 32f, lineStep), MenuArt.A(MenuArt.Bone, 0.04f));
                _ui.Text(new Rect(x, ly, panelW * 0.5f, lineStep - 8f), lines[i, 0], F(22), MenuArt.Gold, TextAnchor.MiddleLeft, 0f);
                _ui.Text(new Rect(x + panelW * 0.3f, ly, panelW * 0.7f, lineStep - 8f), lines[i, 1], F(20), MenuArt.Bone, TextAnchor.MiddleRight, 0f);
                ly += lineStep;
            }
        }
    }
}
