using Game.Presentation.Hud;
using Game.Simulation.Input;
using UnityEngine;
using Touchscreen = UnityEngine.InputSystem.Touchscreen;

namespace Game.Presentation.Input
{
    /// <summary>
    /// أزرار اللمس للجوال (نسخة الويب على المتصفح): عصا عائمة في يسار الشاشة (تبدأ مكان ما تلمس)،
    /// وأزرار اليد في اليمين بنفس توزيع يد سوني/إكسبوكس: تسديد، تمرير، زحلقة/قفزة، ضربة/لفة، تيربو، قوة.
    /// تطلع لحالها على الجوال أو أول ما يلمس الشاشة، أو بـ?touch=1. ترجع PlayerInput مثل أي يد.
    /// </summary>
    public sealed class TouchControls
    {
        private const float StickRadius = 120f;
        private const float StickZone = 0.42f;   // نسبة عرض الشاشة من اليسار

        private struct Button
        {
            public string Label;
            public InputButtons Bit;
            public Vector2 Center;   // من الزاوية اليمنى تحت (مرجعي)
            public float Size;
            public Color Color;
        }

        private static readonly Button[] Buttons =
        {
            new Button { Label = "SHOOT", Bit = InputButtons.Shoot, Center = new Vector2(190f, 200f), Size = 168f, Color = new Color(1f, 0.42f, 0.2f) },
            new Button { Label = "PASS", Bit = InputButtons.Pass, Center = new Vector2(390f, 120f), Size = 138f, Color = new Color(0.3f, 0.85f, 0.45f) },
            new Button { Label = "SLIDE", Bit = InputButtons.Deke, Center = new Vector2(170f, 410f), Size = 124f, Color = new Color(0.95f, 0.3f, 0.35f) },
            new Button { Label = "HIT", Bit = InputButtons.Protect, Center = new Vector2(370f, 320f), Size = 124f, Color = new Color(1f, 0.82f, 0.25f) },
            new Button { Label = "TURBO", Bit = InputButtons.Turbo, Center = new Vector2(580f, 110f), Size = 116f, Color = new Color(0.4f, 0.75f, 1f) },
            new Button { Label = "POWER", Bit = InputButtons.Power, Center = new Vector2(120f, 600f), Size = 100f, Color = new Color(0.85f, 0.55f, 1f) },
        };

        private readonly UiPainter _ui = new UiPainter();
        private bool _seenTouch;
        private int _stickTouch = -1;
        private Vector2 _stickOrigin, _stickNow;
        private InputButtons _held;
        private Vector2 _move;
        private bool _pauseDown, _pausePressed;
        private static readonly Rect PauseRect = new Rect(40f, 40f, 96f, 96f);

        /// <summary>زر الإيقاف (فوق يسار) انضغط هذا الإطار.</summary>
        public bool PausePressed => _pausePressed;

        public bool Active => ForceVisible || Application.isMobilePlatform || _seenTouch;

        /// <summary>يطلعها حتى بدون لمس (?touch=1 من الرابط، يمررها MatchRunner).</summary>
        public bool ForceVisible { get; set; }

        /// <summary>يقرأ اللمسات مرة كل إطار عرض (قبل خطوات المحاكاة).</summary>
        public void Poll()
        {
            _held = InputButtons.None;
            _move = Vector2.zero;
            bool pauseNow = false;
            var ts = Touchscreen.current;
            _pausePressed = false;
            if (ts == null) { _stickTouch = -1; return; }
            float scale = Screen.height / UiPainter.RefHeight;
            float width = Screen.width / scale;
            bool stickAlive = false;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                _seenTouch = true;
                int id = t.touchId.ReadValue();
                Vector2 px = t.position.ReadValue();
                var p = new Vector2(px.x / scale, (Screen.height - px.y) / scale);
                if (id == _stickTouch)
                {
                    stickAlive = true;
                    _stickNow = p;
                    continue;
                }
                if (PauseRect.Contains(p)) { pauseNow = true; continue; }
                bool onButton = false;
                foreach (var b in Buttons)
                {
                    var c = ButtonCenter(b, width);
                    if ((p - c).sqrMagnitude <= (b.Size * 0.62f) * (b.Size * 0.62f)) { _held |= b.Bit; onButton = true; }
                }
                if (!onButton && _stickTouch < 0 && p.x < width * StickZone)
                {
                    _stickTouch = id;
                    _stickOrigin = p;
                    _stickNow = p;
                    stickAlive = true;
                }
            }
            if (!stickAlive) _stickTouch = -1;
            _pausePressed = pauseNow && !_pauseDown && Active;
            _pauseDown = pauseNow;
            if (_stickTouch >= 0)
            {
                Vector2 d = (_stickNow - _stickOrigin) / StickRadius;
                if (d.magnitude > 1f) d.Normalize();
                _move = new Vector2(d.x, -d.y);   // فوق الشاشة = لقدام
            }
        }

        public PlayerInput Read()
        {
            if (!Active) return PlayerInput.Neutral;
            sbyte x = (sbyte)Mathf.RoundToInt(_move.x * PlayerInput.AxisMax);
            sbyte y = (sbyte)Mathf.RoundToInt(_move.y * PlayerInput.AxisMax);
            return new PlayerInput(x, y, 0, 0, _held);
        }

        public void Draw()
        {
            if (!Active) return;
            var old = _ui.Begin();
            float w = _ui.Width;
            // العصا: قاعدة باهتة مكان البداية، ومقبض يتبع الإصبع
            if (_stickTouch >= 0)
            {
                _ui.Circle(new Rect(_stickOrigin.x - StickRadius, _stickOrigin.y - StickRadius, StickRadius * 2f, StickRadius * 2f), new Color(1f, 1f, 1f, 0.12f));
                Vector2 knob = _stickOrigin + Vector2.ClampMagnitude(_stickNow - _stickOrigin, StickRadius);
                _ui.Circle(new Rect(knob.x - 54f, knob.y - 54f, 108f, 108f), new Color(1f, 1f, 1f, 0.45f));
            }
            else
            {
                var hint = new Vector2(260f, _ui.Height - 260f);
                _ui.Circle(new Rect(hint.x - StickRadius, hint.y - StickRadius, StickRadius * 2f, StickRadius * 2f), new Color(1f, 1f, 1f, 0.07f));
                _ui.Text(new Rect(hint.x - 150f, hint.y - 20f, 300f, 40f), "MOVE", 22, new Color(1f, 1f, 1f, 0.35f));
            }
            _ui.Circle(PauseRect, new Color(0.03f, 0.03f, 0.06f, 0.55f));
            _ui.Fill(new Rect(PauseRect.x + 34f, PauseRect.y + 28f, 10f, 40f), Color.white);
            _ui.Fill(new Rect(PauseRect.x + 52f, PauseRect.y + 28f, 10f, 40f), Color.white);
            foreach (var b in Buttons)
            {
                var c = ButtonCenter(b, w);
                bool down = (_held & b.Bit) != 0;
                float s = b.Size * (down ? 0.92f : 1f);
                var r = new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s);
                _ui.Circle(r, new Color(0.03f, 0.03f, 0.06f, down ? 0.75f : 0.5f));
                _ui.Circle(new Rect(r.x + 6f, r.y + 6f, s - 12f, s - 12f), new Color(b.Color.r, b.Color.g, b.Color.b, down ? 0.95f : 0.55f));
                _ui.Text(r, b.Label, Mathf.RoundToInt(b.Size * 0.18f), Color.white);
            }
            _ui.End(old);
        }

        private Vector2 ButtonCenter(Button b, float width) => new Vector2(width - b.Center.x, UiPainter.RefHeight - b.Center.y);
    }
}
