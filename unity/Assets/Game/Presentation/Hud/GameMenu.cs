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
    /// القوائم: الرئيسية (فوق مباراة عرض الكمبيوتر ضد نفسه)، الإيقاف، ونهاية المباراة.
    /// تشتغل بالكيبورد (أسهم + Enter/Esc) واليد (العصا أو الأسهم + A، Start للإيقاف) والماوس واللمس.
    /// النصوص بحروف لاتينية بس: خط Russo One ما فيه رموز الأسهم وأزرار سوني.
    /// الإعدادات تنحفظ (GameSession)، والقرارات (العب، أعد، القائمة) ترجع لـMatchRunner كفعل.
    /// </summary>
    public sealed class GameMenu
    {
        public enum Page { None, Main, Pause, FullTime, Controls, Settings, Online }
        public enum Command { None, Play, Resume, Restart, MainMenu, PlayOnline, Watch, Quit }

        /// <summary>سطر الحالة في صفحة الأونلاين (ينتظر خصم، انقطع، ...).</summary>
        public string OnlineStatus { get; set; }
        public string OnlineRoom { get; set; }
        /// <summary>مباراة أونلاين: الإيقاف بدون "إعادة" (ما نقدر نوقف الخصم)، وصفحة الأونلاين فيها "العب مرة ثانية".</summary>
        public bool Online { get; set; }
        /// <summary>صفحة الأونلاين: الاتصال انقطع أو فشل (تطلع "العب مرة ثانية").</summary>
        public bool OnlineFailed { get; set; }

        private static readonly Color Ember = new Color(1f, 0.45f, 0.12f);
        private static readonly Color Muted = new Color(1f, 1f, 1f, 0.55f);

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

        /// <summary>ثواني من آخر حركة في القائمة (عشان مباراة العرض ما تعيد نفسها واللاعب يتنقل).</summary>
        public float IdleSeconds => Time.unscaledTime - _lastInputAt;

        public GameMenu(TeamKit[] kits) { _kits = kits; }

        public Page Current => _page;
        public bool IsOpen => _page != Page.None;

        public void Open(Page page, int[] score = null)
        {
            if (page == Page.Main || page == Page.Pause) _parent = page;
            _page = page;
            _focus = 0;
            _openedAt = Time.unscaledTime;
            _lastInputAt = Time.unscaledTime;
            _armed = false;
            _stickArmed = false;
            if (score != null) _finalScore = (int[])score.Clone();
            Build();
        }

        public void Close() => _page = Page.None;

        private void Build()
        {
            _rows.Clear();
            switch (_page)
            {
                case Page.Main:
                    Button("KICK OFF", Command.Play);
#if UNITY_WEBGL && !UNITY_EDITOR
                    Button("PLAY ONLINE", Command.PlayOnline);
#endif
                    Button("WATCH MATCH", Command.Watch);
                    Button("SETTINGS", Command.None, () => Open(Page.Settings));
                    Button("CONTROLS", Command.None, () => Open(Page.Controls));
#if UNITY_STANDALONE && !UNITY_EDITOR
                    Button("EXIT GAME", Command.Quit);
#endif
                    break;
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
                    Button("MAIN MENU", Command.MainMenu);
                    break;
                case Page.Controls:
                    Button("BACK", Command.None, GoBack);
                    break;
            }
        }

        /// <summary>صفحات الإعدادات والأزرار ترجع للصفحة اللي فتحتها (الرئيسية أو الإيقاف).</summary>
        private Page _parent = Page.Main;

        private void GoBack()
        {
            GameSession.Save();   // الويب: الإعدادات تنكتب على القرص بس مع Save
            Open(_parent);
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
            Option("MATCH AUDIO", () => GameSession.Sound ? "ON" : "OFF", d => GameSession.Sound = !GameSession.Sound);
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
                for (int i = 0; i < _rows.Count; i++)
                {
                    if (!_rows[i].Rect.Contains(p)) continue;
                    _focus = i;
                    if (!pressed) break;
                    if (_rows[i].Value != null) change = p.x > _rows[i].Rect.center.x ? 1 : -1; else select = true;
                }
            }

            if (move != 0 || change != 0 || select || back) _lastInputAt = Time.unscaledTime;
            if (move != 0) _focus = Mod(_focus + move, _rows.Count);
            var row = _rows[_focus];
            if (change != 0 && row.Value != null) row.Change(change);
            if (select)
            {
                if (row.Value != null) row.Change(1);
                else if (row.Action != Command.None) return row.Action;
                else row.Change?.Invoke(0);
            }
            if (back)
            {
                if (_page == Page.Pause) return Command.Resume;
                if (_page == Page.Controls || _page == Page.Settings) GoBack();
            }
            return Command.None;
        }

        public void Draw()
        {
            if (!IsOpen) return;
            var old = _ui.Begin();
            float w = _ui.Width, h = _ui.Height;
            if (_page == Page.Main)
            {
                DrawMain(w, h);
                _ui.End(old);
                return;
            }

            // ستارة: تغميق من اليسار، والملعب يبان وراها حي
            _ui.Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, _page == Page.Main ? 0.25f : 0.45f));
            float panelW = 760f, x = 110f;
            _ui.Fill(new Rect(0f, 0f, x + panelW + 60f, h), new Color(0.02f, 0.015f, 0.03f, 0.72f));
            _ui.Fill(new Rect(x + panelW + 60f, 0f, 6f, h), new Color(Ember.r, Ember.g, Ember.b, 0.8f));

            float y = h * 0.11f;
            switch (_page)
            {
                case Page.Pause:
                    _ui.Text(new Rect(x, y, panelW, 90f), "PAUSED", 80, Color.white, TextAnchor.MiddleLeft, 4f);
                    y += 130f;
                    break;
                case Page.FullTime:
                    DrawResult(x, y, panelW);
                    y += 300f;
                    break;
                case Page.Controls:
                    DrawControls(x, y, panelW, h);
                    y = h - 170f;
                    break;
                case Page.Settings:
                    _ui.Text(new Rect(x, y, panelW, 90f), "SETTINGS", 72, Color.white, TextAnchor.MiddleLeft, 4f);
                    y += 120f;
                    break;
                case Page.Online:
                    _ui.Text(new Rect(x, y, panelW, 40f), "ONLINE  ·  ROOM " + (OnlineRoom ?? "").ToUpperInvariant(), 26, Ember, TextAnchor.MiddleLeft);
                    _ui.Text(new Rect(x, y + 44f, panelW, 90f), OnlineStatus ?? "", 44, Color.white, TextAnchor.MiddleLeft, 3f);
                    _ui.Text(new Rect(x, y + 140f, panelW, 70f), "OPEN THE GAME ON A SECOND DEVICE AND PRESS PLAY ONLINE.\nBOTH OF YOU JOIN THE SAME ROOM.", 20, Muted, TextAnchor.UpperLeft, 0f);
                    y += 240f;
                    break;
            }

            // الصفوف تتقلص لو الشاشة قصيرة (الجوال)، بس ما تصغر عن حجم الإصبع
            float step = Mathf.Clamp((h - 88f - y) / Mathf.Max(1, _rows.Count), 50f, 74f);
            float rowH = step - 8f, k = step / 74f;

            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                bool focus = i == _focus;
                row.Rect = new Rect(x, y, panelW, rowH);
                if (focus)
                {
                    _ui.Panel(row.Rect, new Color(1f, 1f, 1f, 0.1f));
                    _ui.Fill(new Rect(x, y + rowH * 0.15f, 6f, rowH * 0.7f), Ember);
                }
                _ui.Text(new Rect(x + 30f, y, panelW * 0.5f, rowH), row.Label, Mathf.RoundToInt((row.Value == null ? 34 : 28) * k),
                    focus ? Color.white : new Color(1f, 1f, 1f, 0.78f), TextAnchor.MiddleLeft);
                if (row.Value != null)
                {
                    string v = row.Value();
                    _ui.Text(new Rect(x + panelW * 0.45f, y, panelW * 0.5f, rowH), focus ? $"<  {v}  >" : v, Mathf.RoundToInt(28 * k), focus ? Ember : Muted, TextAnchor.MiddleRight);
                }
                y += step;
            }

            if (NeedsRestart && _parent == Page.Pause && (_page == Page.Pause || _page == Page.Settings))
                _ui.Text(new Rect(x, y + 10f, panelW, 30f), "ARENA AND HALF LENGTH START WITH THE NEXT MATCH", 18, Muted, TextAnchor.MiddleLeft, 0f);
            if (!Game.Presentation.Match.DeviceTier.Low)
                _ui.Text(new Rect(x, h - 70f, panelW, 30f), "UP / DOWN  SELECT     LEFT / RIGHT  CHANGE     ENTER / A  CONFIRM     ESC / START  BACK", 16, new Color(1f, 1f, 1f, 0.4f), TextAnchor.MiddleLeft, 0f);
            _ui.End(old);
        }

        private void DrawMain(float w, float h)
        {
            BroadcastArt.Scrim(w, h);
            bool mobile = DeviceTier.Low;
            float k = Mathf.Min(h / 1080f, w / 1650f);
            float x = Mathf.Max(_ui.Safe.x + 24f, w * .052f);
            float y = mobile ? Mathf.Max(_ui.Safe.y + 5, h * .035f) : (h - 914f*k)*.5f;
            float width = 595f*k;
            Color ink = BroadcastArt.Ink;
            var gold = BroadcastArt.Citrus;
            bool fire = GameSession.Arena == ArenaKind.Fire;

            // Tie the wordmark and selection to the slanted edge of the score bug.
            for (int j=0; j<3; j++)
                BroadcastArt.Tab(new Rect(x + j*16*k, y+8*k, 10*k, 21*k), j==0 ? gold : j==1 ? Ember : BroadcastArt.Flare);
            _ui.Text(new Rect(x+63*k,y,width,36*k), "ARCADE SOCCER     /     3 v 3", Mathf.RoundToInt(23*k), Color.white, TextAnchor.MiddleLeft, 0);
            var old = GUI.matrix;
            var italic = Matrix4x4.identity;
            italic.m01 = -.115f;
            italic.m03 = (y+245*k)*.115f;
            GUI.matrix = old * italic;
            _ui.Text(new Rect(x-4*k, y+58*k,width,120*k), fire ? "VOLCANO" : "CLASSIC", Mathf.RoundToInt(119*k), Color.white, TextAnchor.MiddleLeft, 4*k);
            _ui.Text(new Rect(x-4*k, y+165*k,width,120*k), "ARENA", Mathf.RoundToInt(119*k), fire ? gold : BroadcastArt.Ice, TextAnchor.MiddleLeft, 4*k);
            GUI.matrix = old;
            float crestY = y+318*k;
            for (int i=0; i<2; i++)
            {
                float cx = x+(i==0 ? 0 : 334)*k;
                Color color = i==0 ? BroadcastArt.Ice : BroadcastArt.Flare;
                BroadcastArt.Crest(new Rect(cx,crestY,64*k,64*k), i, color);
                _ui.Text(new Rect(cx+73*k,crestY,220*k,64*k), _kits[i].Name, Mathf.RoundToInt(21*k), Color.white, TextAnchor.MiddleLeft, 0);
            }
            _ui.Text(new Rect(x+252*k,crestY,68*k,64*k), "VS", Mathf.RoundToInt(20*k), Muted, TextAnchor.MiddleCenter, 0);
            float firstY = y + (mobile ? 405 : 438)*k;
            float step = mobile ? Mathf.Min(86f, (_ui.Safe.yMax - firstY - 9f) / _rows.Count) : Mathf.Min(95f, 429f / _rows.Count)*k;
            for (int i=0; i<_rows.Count; i++)
            {
                var row = _rows[i];
                bool active = i==_focus;
                float entry = GameSession.Shake ? 1f - Mathf.SmoothStep(0f,1f,Mathf.Clamp01((Time.unscaledTime-_openedAt-i*.032f)/.24f)) : 0f;
                float rx=x-42*k*entry + (active ? 13*k : 0);
                row.Rect = new Rect(rx, firstY+step*i, width, step-10*k);
                if (active)
                {
                    BroadcastArt.Tab(new Rect(rx-7*k,row.Rect.y+6*k,width,row.Rect.height), fire ? new Color(.96f,.25f,.074f) : new Color(.09f,.35f,.96f));
                    BroadcastArt.Tab(row.Rect, fire ? gold : BroadcastArt.Ice);
                }
                else BroadcastArt.Tab(row.Rect,new Color(.14f,.17f,.25f,.65f));
                Color text = active ? ink : Color.white;
                _ui.Text(new Rect(rx+44*k,row.Rect.y,width*.75f,row.Rect.height),row.Label,Mathf.RoundToInt((active?37:30)*k*(mobile ? 1.15f : 1f)), text, TextAnchor.MiddleLeft,0);
                if (active) _ui.Text(new Rect(row.Rect.xMax-105*k,row.Rect.y,70*k,row.Rect.height),">>",Mathf.RoundToInt(32*k),ink,TextAnchor.MiddleRight,0);
            }
            if (!DeviceTier.Low)
                _ui.Text(new Rect(x,y+890*k,width,32*k),"W / S   SELECT          ENTER   CONFIRM",Mathf.RoundToInt(18*k), new Color(.78f,.83f,.93f,.8f), TextAnchor.MiddleLeft,0);
            if (IdleSeconds >= 12f)
                _ui.Text(new Rect(w-width-54*k,h-73*k,width,40*k),"LIVE   /   CPU MATCH",Mathf.RoundToInt(20*k),Color.white, TextAnchor.MiddleRight);
        }

        private void DrawResult(float x, float y, float panelW)
        {
            int a = _finalScore != null ? _finalScore[0] : 0, b = _finalScore != null ? _finalScore[1] : 0;
            string title = a == b ? "DRAW" : (a > b ? _kits[0].Short : _kits[1].Short) + " WINS";
            Color c = a == b ? Color.white : (a > b ? _kits[0].Primary : _kits[1].Primary);
            _ui.Text(new Rect(x, y, panelW, 40f), "FULL TIME", 30, Ember, TextAnchor.MiddleLeft);
            _ui.Text(new Rect(x, y + 44f, panelW, 100f), title, 92, Color.Lerp(c, Color.white, 0.25f), TextAnchor.MiddleLeft, 4f);
            _ui.Text(new Rect(x, y + 160f, panelW, 80f), $"{_kits[0].Short}  {a}  -  {b}  {_kits[1].Short}", 56, Color.white, TextAnchor.MiddleLeft, 3f);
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
            _ui.Text(new Rect(x, y, panelW, 60f), "CONTROLS", 56, Color.white, TextAnchor.MiddleLeft, 3f);
            string[,] lines = DeviceTier.Low || LaunchOptions.ForceTouch ? TouchLines : PadLines;
            float ly = y + 80f;
            float lineStep = Mathf.Min(50f, (h - 190f - ly) / lines.GetLength(0));
            for (int i = 0; i < lines.GetLength(0); i++)
            {
                _ui.Text(new Rect(x, ly, panelW * 0.5f, 40f), lines[i, 0], 22, Muted, TextAnchor.MiddleLeft, 0f);
                _ui.Text(new Rect(x + panelW * 0.34f, ly, panelW * 0.66f, 40f), lines[i, 1], 20, Color.white, TextAnchor.MiddleRight, 0f);
                ly += lineStep;
            }
        }
    }
}
