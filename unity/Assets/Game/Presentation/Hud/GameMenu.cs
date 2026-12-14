using System;
using System.Collections.Generic;
using Game.Presentation.View;
using Game.Presentation.View.Art;
using Game.Presentation.Match;
using Game.Simulation.AI;
using UnityEngine;
using Gamepad = UnityEngine.InputSystem.Gamepad;
using Keyboard = UnityEngine.InputSystem.Keyboard;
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
        public enum Page { None, Main, Pause, FullTime, Controls }
        public enum Command { None, Play, Resume, Restart, MainMenu }

        private static readonly Color Ink = new Color(0.03f, 0.03f, 0.06f, 0.92f);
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
        private Page _back;
        private int _focus;
        private float _stickCooldown;
        private float _openedAt;
        private string _note;
        private int[] _finalScore;

        /// <summary>تغيّر إعداد يحتاج مباراة جديدة (الملعب أو مدة الشوط).</summary>
        public bool NeedsRestart { get; private set; }

        public GameMenu(TeamKit[] kits) { _kits = kits; }

        public Page Current => _page;
        public bool IsOpen => _page != Page.None;

        public void Open(Page page, int[] score = null)
        {
            _back = _page;
            _page = page;
            _focus = 0;
            _openedAt = Time.unscaledTime;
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
                    Button("PLAY", Command.Play);
                    Settings();
                    Button("CONTROLS", Command.None, () => Open(Page.Controls));
                    break;
                case Page.Pause:
                    Button("RESUME", Command.Resume);
                    Button("RESTART MATCH", Command.Restart);
                    Settings();
                    Button("CONTROLS", Command.None, () => Open(Page.Controls));
                    Button("MAIN MENU", Command.MainMenu);
                    break;
                case Page.FullTime:
                    Button("REMATCH", Command.Restart);
                    Button("MAIN MENU", Command.MainMenu);
                    break;
                case Page.Controls:
                    Button("BACK", Command.None, () => { var back = _back == Page.Controls ? Page.Main : _back; Open(back); });
                    break;
            }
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
        }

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
            if (Time.unscaledTime - _openedAt < 0.2f) return Command.None;   // ضغطة الفتح نفسها ما تختار
            var kb = Keyboard.current;
            int move = 0, change = 0;
            bool select = false, back = false;
            if (kb != null)
            {
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) move--;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) move++;
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) change--;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) change++;
                select |= kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame;
                back |= kb.escapeKey.wasPressedThisFrame;
            }
            _stickCooldown -= Time.unscaledDeltaTime;
            foreach (var pad in Gamepad.all)
            {
                if (pad.dpad.up.wasPressedThisFrame) move--;
                if (pad.dpad.down.wasPressedThisFrame) move++;
                if (pad.dpad.left.wasPressedThisFrame) change--;
                if (pad.dpad.right.wasPressedThisFrame) change++;
                Vector2 st = pad.leftStick.ReadValue();
                if (_stickCooldown <= 0f && st.magnitude > 0.6f)
                {
                    if (Mathf.Abs(st.y) > Mathf.Abs(st.x)) move += st.y > 0 ? -1 : 1; else change += st.x > 0 ? 1 : -1;
                    _stickCooldown = 0.22f;
                }
                select |= pad.buttonSouth.wasPressedThisFrame;
                back |= pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;
            }

            // الماوس واللمس: ضغطة على صف تختاره، وعلى نص الصف الأيمن تغير قيمته
            var pointer = Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame)
            {
                Vector2 p = _ui.FromScreen(pointer.position.ReadValue());
                for (int i = 0; i < _rows.Count; i++)
                {
                    if (!_rows[i].Rect.Contains(p)) continue;
                    _focus = i;
                    if (_rows[i].Value != null) change = p.x > _rows[i].Rect.center.x ? 1 : -1; else select = true;
                }
            }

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
                if (_page == Page.Controls) Open(_back == Page.Controls ? Page.Main : _back);
            }
            return Command.None;
        }

        public void Draw()
        {
            if (!IsOpen) return;
            var old = _ui.Begin();
            float w = _ui.Width, h = _ui.Height;

            // ستارة: تغميق من اليسار، والملعب يبان وراها حي
            _ui.Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, _page == Page.Main ? 0.25f : 0.45f));
            float panelW = 760f, x = 110f;
            _ui.Fill(new Rect(0f, 0f, x + panelW + 60f, h), new Color(0.02f, 0.015f, 0.03f, 0.72f));
            _ui.Fill(new Rect(x + panelW + 60f, 0f, 6f, h), new Color(Ember.r, Ember.g, Ember.b, 0.8f));

            float y = 120f;
            switch (_page)
            {
                case Page.Main:
                    _ui.Text(new Rect(x, y, panelW, 40f), "ARCADE SOCCER  ·  PROTOTYPE", 26, Ember, TextAnchor.MiddleLeft);
                    _ui.Text(new Rect(x, y + 44f, panelW, 90f), _kits[0].Short + "  VS  " + _kits[1].Short, 84, Color.white, TextAnchor.MiddleLeft, 4f);
                    _ui.Text(new Rect(x, y + 136f, panelW, 34f), _kits[0].Name + "  ·  " + _kits[1].Name, 22, Muted, TextAnchor.MiddleLeft);
                    y += 230f;
                    break;
                case Page.Pause:
                    _ui.Text(new Rect(x, y, panelW, 90f), "PAUSED", 80, Color.white, TextAnchor.MiddleLeft, 4f);
                    y += 130f;
                    break;
                case Page.FullTime:
                    DrawResult(x, y, panelW);
                    y += 300f;
                    break;
                case Page.Controls:
                    DrawControls(x, y, panelW);
                    y = h - 200f;
                    break;
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                bool focus = i == _focus;
                row.Rect = new Rect(x, y, panelW, 66f);
                if (focus)
                {
                    _ui.Panel(row.Rect, new Color(1f, 1f, 1f, 0.1f));
                    _ui.Fill(new Rect(x, y + 10f, 6f, 46f), Ember);
                }
                _ui.Text(new Rect(x + 30f, y, panelW * 0.5f, 66f), row.Label, row.Value == null ? 34 : 28,
                    focus ? Color.white : new Color(1f, 1f, 1f, 0.78f), TextAnchor.MiddleLeft);
                if (row.Value != null)
                {
                    string v = row.Value();
                    _ui.Text(new Rect(x + panelW * 0.45f, y, panelW * 0.5f, 66f), focus ? $"<  {v}  >" : v, 28, focus ? Ember : Muted, TextAnchor.MiddleRight);
                }
                y += 74f;
            }

            if (NeedsRestart && _page == Page.Pause)
                _ui.Text(new Rect(x, y + 10f, panelW, 30f), "ARENA AND HALF LENGTH APPLY ON RESTART", 18, Muted, TextAnchor.MiddleLeft, 0f);
            _ui.Text(new Rect(x, h - 70f, panelW, 30f), "UP / DOWN  SELECT     LEFT / RIGHT  CHANGE     ENTER / A  CONFIRM     ESC / START  BACK", 16, new Color(1f, 1f, 1f, 0.4f), TextAnchor.MiddleLeft, 0f);
            _ui.End(old);
        }

        private void DrawResult(float x, float y, float panelW)
        {
            int a = _finalScore != null ? _finalScore[0] : 0, b = _finalScore != null ? _finalScore[1] : 0;
            string title = a == b ? "DRAW" : (a > b ? _kits[0].Short : _kits[1].Short) + " WIN";
            Color c = a == b ? Color.white : (a > b ? _kits[0].Primary : _kits[1].Primary);
            _ui.Text(new Rect(x, y, panelW, 40f), "FULL TIME", 30, Ember, TextAnchor.MiddleLeft);
            _ui.Text(new Rect(x, y + 44f, panelW, 100f), title, 92, Color.Lerp(c, Color.white, 0.25f), TextAnchor.MiddleLeft, 4f);
            _ui.Text(new Rect(x, y + 160f, panelW, 80f), $"{_kits[0].Short}  {a}  -  {b}  {_kits[1].Short}", 56, Color.white, TextAnchor.MiddleLeft, 3f);
        }

        private void DrawControls(float x, float y, float panelW)
        {
            _ui.Text(new Rect(x, y, panelW, 60f), "CONTROLS", 56, Color.white, TextAnchor.MiddleLeft, 3f);
            string[,] lines =
            {
                { "MOVE", "LEFT STICK  ·  WASD  ·  TOUCH LEFT SIDE" },
                { "PASS / SWITCH", "A (CROSS)  ·  J" },
                { "SHOOT (HOLD TO CHARGE)", "X (SQUARE)  ·  K" },
                { "SLIDE · JUMP", "B (CIRCLE)  ·  L" },
                { "HIT · SPIN", "Y (TRIANGLE)  ·  I" },
                { "TURBO", "R2 / RT  ·  SHIFT" },
                { "POWER", "L2 / LT  ·  SPACE" },
                { "CAMERA", "SHARE / VIEW  ·  C" },
                { "PAUSE", "START / MENU  ·  ESC" },
            };
            float ly = y + 90f;
            for (int i = 0; i < lines.GetLength(0); i++)
            {
                _ui.Text(new Rect(x, ly, panelW * 0.5f, 40f), lines[i, 0], 22, Muted, TextAnchor.MiddleLeft, 0f);
                _ui.Text(new Rect(x + panelW * 0.45f, ly, panelW * 0.55f, 40f), lines[i, 1], 22, Color.white, TextAnchor.MiddleRight, 0f);
                ly += 50f;
            }
        }
    }
}
