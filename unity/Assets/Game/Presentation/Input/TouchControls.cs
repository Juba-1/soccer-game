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
        private const float StickRadius = 103f;
        private const float StickZone = 0.42f;   // نسبة عرض الشاشة من اليسار

        /// <summary>
        /// زر لمس له اسمين حسب الموقف، مثل ألعاب الكورة: نفس الزر يسوي شي ثاني لما الكرة معك ولما تدافع
        /// المحاكاة نفسها تفرق بين الحالتين. كل زر يرسل نفس الأمر الموجود في يد اللعب.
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
            // خمسة أزرار بس (D-069). الحماية/المراوغة: لمستين سريعتين على العصا، والكاميرا من الإعدادات.
            new Button { Bit = InputButtons.Shoot, Attack = "SHOOT", Defend = "HIT", AttackColor = Fire, DefendColor = Red, Center = new Vector2(140f, 162f), Size = 164f },
            new Button { Bit = InputButtons.Pass, Attack = "PASS", Defend = "SWITCH", AttackColor = Green, DefendColor = Teal, Center = new Vector2(317f, 111f), Size = 146f },
            new Button { Bit = InputButtons.Deke, Attack = "JUMP", Defend = "SLIDE", AttackColor = Gold, DefendColor = new Color(1f, 0.55f, 0.15f), Center = new Vector2(135f, 350f), Size = 132f },
            new Button { Bit = InputButtons.Power, Attack = "POWER", Defend = "POWER", AttackColor = Purple, DefendColor = Purple, Center = new Vector2(306f, 294f), Size = 128f },
            new Button { Bit = InputButtons.Turbo, Attack = "TURBO", Defend = "TURBO", AttackColor = Blue, DefendColor = Blue, Center = new Vector2(493f, 115f), Size = 136f },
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
        private InputButtons _held, _pending;
        private Vector2 _move;
        private bool _pauseDown, _pausePressed;
        private const float PauseSize = 98f;
        // لمستين سريعتين على العصا = حماية الكرة / مراوغة (Protect)، بدل زر سادس
        private const float DoubleTapTime = 0.3f, DoubleTapReach = 90f;
        private float _lastStickStart = -10f, _protectAt = -10f;
        private Vector2 _lastStickOrigin;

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
        private static float Cluster => DeviceTier.Low ? 0.9f : 1f;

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
            _held = _pending = InputButtons.None;
            _move = Vector2.zero;
            _stickTouch = -1;
            _pauseDown = _pausePressed = false;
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
            if (ts == null) { Reset(); _blockUntilRelease = false; return; }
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
                if (!t.press.isPressed && !t.press.wasPressedThisFrame) continue;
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
                // Only the nearest target can claim this finger. Independent fingers can combine actions.
                InputButtons nearest = InputButtons.None;
                float best = float.PositiveInfinity;
                foreach (var b in Buttons)
                {
                    var c = ButtonCenter(b, width);
                    float reach = b.Size * Cluster * 0.62f;
                    float distance = (p - c).sqrMagnitude;
                    if (distance > reach * reach || distance >= best) continue;
                    nearest = b.Bit;
                    best = distance;
                }
                if (nearest != InputButtons.None)
                {
                    _held |= nearest;
                    if (t.press.wasPressedThisFrame) _pending |= nearest;
                    continue;
                }
                if (_stickTouch < 0 && p.x < width * StickZone)
                {
                    if (Time.unscaledTime - _lastStickStart < DoubleTapTime && (p - _lastStickOrigin).sqrMagnitude < DoubleTapReach * DoubleTapReach)
                    {
                        _pending |= InputButtons.Protect;
                        _protectAt = Time.unscaledTime;
                        _lastStickStart = -10f;
                    }
                    else { _lastStickStart = Time.unscaledTime; _lastStickOrigin = p; }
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
            // Preserve taps on a display frame that had no simulation tick.
            var buttons = _held | _pending;
            _pending = InputButtons.None;
            return new PlayerInput(x, y, 0, 0, buttons);
        }

        public void Draw()
        {
            if (!Active) return;
            var old = _ui.Begin();
            float w = _ui.Width;
            _safe = _ui.Safe;
            // العصا: قاعدة باهتة مكان البداية، ومقبض يتبع الإصبع
            if (!GameSession.Spectating && _stickTouch >= 0)
            {
                _ui.Circle(new Rect(_stickOrigin.x - StickRadius, _stickOrigin.y - StickRadius, StickRadius * 2f, StickRadius * 2f), new Color(1f, 1f, 1f, 0.12f));
                Vector2 knob = _stickOrigin + Vector2.ClampMagnitude(_stickNow - _stickOrigin, StickRadius);
                _ui.Circle(new Rect(knob.x - 54f, knob.y - 54f, 108f, 108f), new Color(1f, 1f, 1f, 0.45f));
                float sinceProtect = Time.unscaledTime - _protectAt;
                if (sinceProtect < 0.45f)
                {
                    // تأكيد صغير إن اللمستين انحسبت: حلقة تكبر وتختفي، واسم الحركة حسب الموقف
                    float k = sinceProtect / 0.45f, rr = StickRadius * (0.7f + 0.6f * k);
                    _ui.Circle(new Rect(_stickOrigin.x - rr, _stickOrigin.y - rr, rr * 2f, rr * 2f), new Color(0.3f, 0.85f, 0.85f, 0.35f * (1f - k)));
                    _ui.Text(new Rect(_stickOrigin.x - 100f, _stickOrigin.y - StickRadius - 46f, 200f, 36f), _hasBall ? "GUARD" : "DODGE", 24, new Color(1f, 1f, 1f, 1f - k));
                }
            }
            else if (!GameSession.Spectating)
            {
                var hint = new Vector2(_ui.Safe.x + 224f, _ui.Safe.yMax - 178f);
                _ui.Circle(new Rect(hint.x - StickRadius, hint.y - StickRadius, StickRadius * 2f, StickRadius * 2f), new Color(1f, 1f, 1f, 0.07f));
                _ui.Text(new Rect(hint.x - 150f, hint.y - 20f, 300f, 40f), "MOVE", 22, new Color(1f, 1f, 1f, 0.35f));
            }
            var pr = PauseRect;
            _ui.Circle(pr, new Color(0.03f, 0.03f, 0.06f, 0.55f));
            _ui.Fill(new Rect(pr.x + pr.width * 0.36f, pr.y + pr.height * 0.3f, pr.width * 0.1f, pr.height * 0.4f), Color.white);
            _ui.Fill(new Rect(pr.x + pr.width * 0.54f, pr.y + pr.height * 0.3f, pr.width * 0.1f, pr.height * 0.4f), Color.white);
            if (GameSession.Spectating) { _ui.End(old); return; }
            foreach (var b in Buttons)
            {
                var c = ButtonCenter(b, w);
                bool down = (_held & b.Bit) != 0;
                float flip = Mathf.Clamp01((Time.unscaledTime - _flipAt) / 0.18f);   // نبضة صغيرة لما تتغير الأزرار
                float s = b.Size * Cluster * (down ? 0.92f : 1f) * (1f + 0.12f * Mathf.Sin(flip * Mathf.PI));
                var r = new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s);
                _ui.Circle(r, new Color(0.03f, 0.03f, 0.06f, down ? 0.88f : 0.67f));
                Color col = _hasBall ? b.AttackColor : b.DefendColor;
                _ui.Circle(new Rect(r.x + 4f, r.y + 4f, s - 8f, s - 8f), new Color(col.r, col.g, col.b, down ? 1f : 0.76f));
                _ui.Circle(new Rect(r.x + 9f, r.y + 9f, s - 18f, s - 18f), new Color(.025f, .04f, .095f, down ? .16f : .63f));
                string label = _hasBall ? b.Attack : b.Defend;
                _ui.Text(r, label, Mathf.RoundToInt(b.Size * Mathf.Min(.18f, 1f / Mathf.Max(4, label.Length))), Color.white);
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
