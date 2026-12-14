using Game.Presentation.Hud;
using Game.Presentation.Match;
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

        /// <summary>
        /// زر لمس له اسمين حسب الموقف، مثل ألعاب الكورة: نفس الزر يسوي شي ثاني لما الكرة معك ولما تدافع
        /// (المحاكاة نفسها تفرق، الأسماء بس تتغير). كذا 5 أزرار تكفي بدل ما نملأ الشاشة.
        /// </summary>
        private struct Button
        {
            public InputButtons Bit;
            public string Attack, Defend;
            public Color AttackColor, DefendColor;
            public Vector2 Center;   // من الزاوية اليمنى تحت (مرجعي)
            public float Size;
        }

        private static readonly Color Fire = new Color(1f, 0.42f, 0.2f), Green = new Color(0.3f, 0.85f, 0.45f),
            Red = new Color(0.95f, 0.3f, 0.35f), Blue = new Color(0.4f, 0.75f, 1f), Purple = new Color(0.85f, 0.55f, 1f),
            Gold = new Color(1f, 0.78f, 0.25f), Teal = new Color(0.3f, 0.85f, 0.85f);

        // الأزرار حسب منطق المحاكاة: Shoot بدون كرة = ضربة، Deke بدون كرة = زحلقة، Pass بدون كرة = تبديل اللاعب
        private static readonly Button[] Buttons =
        {
            new Button { Bit = InputButtons.Shoot, Attack = "SHOOT", Defend = "TACKLE", AttackColor = Fire, DefendColor = Red, Center = new Vector2(190f, 200f), Size = 168f },
            new Button { Bit = InputButtons.Pass, Attack = "PASS", Defend = "SWITCH", AttackColor = Green, DefendColor = Teal, Center = new Vector2(390f, 120f), Size = 138f },
            new Button { Bit = InputButtons.Deke, Attack = "JUMP", Defend = "SLIDE", AttackColor = Gold, DefendColor = new Color(1f, 0.55f, 0.15f), Center = new Vector2(200f, 400f), Size = 124f },
            new Button { Bit = InputButtons.Turbo, Attack = "TURBO", Defend = "TURBO", AttackColor = Blue, DefendColor = Blue, Center = new Vector2(570f, 110f), Size = 116f },
            new Button { Bit = InputButtons.Power, Attack = "POWER", Defend = "POWER", AttackColor = Purple, DefendColor = Purple, Center = new Vector2(400f, 330f), Size = 104f },
        };

        /// <summary>الكرة مع لاعبي (MatchRunner يحدثها كل إطار). تغير أسماء الأزرار وألوانها.</summary>
        public bool HasBall
        {
            get => _hasBall;
            set { if (value != _hasBall) _flipAt = Time.unscaledTime; _hasBall = value; }
        }
        private bool _hasBall;
        private float _flipAt = -10f;

        private readonly UiPainter _ui = new UiPainter();
        private bool _seenTouch;
        private int _stickTouch = -1;
        private Vector2 _stickOrigin, _stickNow;
        private InputButtons _held;
        private Vector2 _move;
        private bool _pauseDown, _pausePressed;
        private const float PauseSize = 120f;

        /// <summary>زر الإيقاف فوق يسار، داخل المنطقة الآمنة (بعيد عن النتوء).</summary>
        private Rect PauseRect
        {
            get
            {
                var safe = _ui.Safe;
                return new Rect(safe.x + 28f, safe.y + 24f, PauseSize, PauseSize);
            }
        }

        /// <summary>الجوال: الأزرار أقرب لبعض شوي، عشان الإبهام يوصلها كلها.</summary>
        private static float Cluster => DeviceTier.Low ? 0.85f : 1f;

        /// <summary>زر الإيقاف (فوق يسار) انضغط هذا الإطار.</summary>
        public bool PausePressed => _pausePressed;

        public bool Active => ForceVisible || Application.isMobilePlatform || _seenTouch;

        /// <summary>يطلعها حتى بدون لمس (?touch=1 من الرابط، يمررها MatchRunner).</summary>
        public bool ForceVisible { get; set; }

        /// <summary>
        /// القائمة مفتوحة: ننسى كل اللمسات. وأي إصبع كان على الشاشة ما يصير عصا أو زر
        /// لين يرفعه (عشان لمسة "كمّل" ما تتحول حركة أو تمريرة).
        /// </summary>
        public void Reset()
        {
            _held = InputButtons.None;
            _move = Vector2.zero;
            _stickTouch = -1;
            _pausePressed = false;
            _blockUntilRelease = true;
        }

        private bool _blockUntilRelease = true;   // إصبع باقي من زر "العب" ما يصير عصا

        /// <summary>يقرأ اللمسات مرة كل إطار عرض (قبل خطوات المحاكاة).</summary>
        public void Poll()
        {
            _held = InputButtons.None;
            _move = Vector2.zero;
            bool pauseNow = false;
            var ts = Touchscreen.current;
            _pausePressed = false;
            if (ts == null) { _stickTouch = -1; return; }
            float scale = _ui.Scale;
            float width = _ui.Width;
            bool stickAlive = false;
            if (_blockUntilRelease)
            {
                bool any = false;
                foreach (var t in ts.touches) any |= t.press.isPressed;
                if (any) return;
                _blockUntilRelease = false;
            }
            var pauseRect = PauseRect;
            _safe = _ui.Safe;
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
                if (pauseRect.Contains(p)) { pauseNow = true; continue; }
                bool onButton = false;
                foreach (var b in Buttons)
                {
                    var c = ButtonCenter(b, width);
                    float reach = b.Size * Cluster * 0.62f;
                    if ((p - c).sqrMagnitude <= reach * reach) { _held |= b.Bit; onButton = true; }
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
            _safe = _ui.Safe;
            // العصا: قاعدة باهتة مكان البداية، ومقبض يتبع الإصبع
            if (_stickTouch >= 0)
            {
                _ui.Circle(new Rect(_stickOrigin.x - StickRadius, _stickOrigin.y - StickRadius, StickRadius * 2f, StickRadius * 2f), new Color(1f, 1f, 1f, 0.12f));
                Vector2 knob = _stickOrigin + Vector2.ClampMagnitude(_stickNow - _stickOrigin, StickRadius);
                _ui.Circle(new Rect(knob.x - 54f, knob.y - 54f, 108f, 108f), new Color(1f, 1f, 1f, 0.45f));
            }
            else
            {
                var hint = new Vector2(_ui.Safe.x + 260f, _ui.Height - 260f);
                _ui.Circle(new Rect(hint.x - StickRadius, hint.y - StickRadius, StickRadius * 2f, StickRadius * 2f), new Color(1f, 1f, 1f, 0.07f));
                _ui.Text(new Rect(hint.x - 150f, hint.y - 20f, 300f, 40f), "MOVE", 22, new Color(1f, 1f, 1f, 0.35f));
            }
            var pr = PauseRect;
            _ui.Circle(pr, new Color(0.03f, 0.03f, 0.06f, 0.55f));
            _ui.Fill(new Rect(pr.x + pr.width * 0.36f, pr.y + pr.height * 0.3f, pr.width * 0.1f, pr.height * 0.4f), Color.white);
            _ui.Fill(new Rect(pr.x + pr.width * 0.54f, pr.y + pr.height * 0.3f, pr.width * 0.1f, pr.height * 0.4f), Color.white);
            foreach (var b in Buttons)
            {
                var c = ButtonCenter(b, w);
                bool down = (_held & b.Bit) != 0;
                float flip = Mathf.Clamp01((Time.unscaledTime - _flipAt) / 0.18f);   // نبضة صغيرة لما تتغير الأزرار
                float s = b.Size * Cluster * (down ? 0.92f : 1f) * (1f + 0.12f * Mathf.Sin(flip * Mathf.PI));
                var r = new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s);
                _ui.Circle(r, new Color(0.03f, 0.03f, 0.06f, down ? 0.75f : 0.5f));
                Color col = _hasBall ? b.AttackColor : b.DefendColor;
                _ui.Circle(new Rect(r.x + 6f, r.y + 6f, s - 12f, s - 12f), new Color(col.r, col.g, col.b, down ? 0.95f : 0.55f));
                string label = _hasBall ? b.Attack : b.Defend;
                _ui.Text(r, label, Mathf.RoundToInt(b.Size * Mathf.Min(0.18f, 1.05f / Mathf.Max(4, label.Length))), Color.white);
            }
            _ui.End(old);
        }

        private Rect _safe;

        private Vector2 ButtonCenter(Button b, float width)
        {
            var safe = _safe;
            float right = safe.xMax, bottom = Mathf.Min(safe.yMax, _ui.Height);
            return new Vector2(right - b.Center.x * Cluster, bottom - b.Center.y * Cluster);
        }

        /// <summary>الجوال واقف: اللعبة بالعرض، فنطلب يلفه.</summary>
        public void DrawRotateHint()
        {
            if (!(Active || DeviceTier.Low) || Screen.height <= Screen.width) return;
            var old = _ui.Begin();
            float w = _ui.Width, h = _ui.Height;
            _ui.Fill(new Rect(0f, 0f, w, h), new Color(0.02f, 0.015f, 0.03f, 0.94f));
            _ui.Text(new Rect(0f, h * 0.4f, w, 80f), "ROTATE YOUR PHONE", Mathf.RoundToInt(w * 0.075f), Color.white);
            _ui.Text(new Rect(0f, h * 0.4f + 90f, w, 50f), "THE GAME PLAYS IN LANDSCAPE", Mathf.RoundToInt(w * 0.04f), new Color(1f, 1f, 1f, 0.6f));
            _ui.End(old);
        }
    }
}
