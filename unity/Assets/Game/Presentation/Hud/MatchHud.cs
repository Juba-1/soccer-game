using Game.Presentation.View.Art;
using Game.Simulation.Config;
using Game.Simulation.State;
using Game.Simulation.Systems;
using UnityEngine;

namespace Game.Presentation.Hud
{
    /// <summary>
    /// واجهة المباراة: لوحة النتيجة بأسماء الفريقين، عدادات القوة، الشعارات (هدف، بداية، ضربات خاصة)،
    /// شريط الشحن، وعلامة اللاعب المتحكم فيه. تقرأ الحالة بس (عرض فقط).
    /// مرسومة بـIMGUI بقوام مولد بالكود (لوحات بحواف دائرية) وخط Russo One (OFL، ASSETS.md).
    /// كل المقاسات على شاشة 1080 وتتكبر وتتصغر معها.
    /// </summary>
    public sealed class MatchHud
    {
        /// <summary>الجوال يرسم على مرجع أصغر فكل شي يطلع أكبر ويتقرا (UiPainter نفس الفكرة).</summary>
        private static float RefHeight => Game.Presentation.Match.DeviceTier.Low ? 860f : 1080f;
        private const float NoticeSeconds = 1.6f;
        private static readonly Color Panel = new Color(0.04f, 0.05f, 0.09f, 0.86f);
        private static readonly Color PanelLight = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color Gold = new Color(1f, 0.8f, 0.2f);
        private static readonly Color ChargeColor = new Color(1f, 0.85f, 0.2f);
        private static readonly Color PerfectColor = new Color(0.3f, 1f, 0.45f);
        private static readonly Color KillerColor = new Color(0.3f, 1f, 0.4f);
        private static readonly string[] AwardNames = { "PASS", "SHOT", "BLOCK", "DEKE", "KNOCKDOWN", "STEAL" };
        private static readonly string[] ControllerTags = { "P1", "P2" };
        private static readonly Color[] ControllerColors = { new Color(1f, 0.92f, 0.25f), new Color(0.35f, 0.95f, 1f) };

        private readonly TeamKit[] _kits;
        private Font _font;
        private Texture2D _round;
        private Texture2D _pill;
        private GUIStyle _box, _pillBox, _text;
        private string _notice;
        private float _noticeUntil;
        private float _bannerStart;
        private string _lastBanner;
        private MatchPhase _lastPhase;
        private float _wipeStart = -10f;
        private const float WipeSeconds = 0.45f;

        /// <summary>أزرار اللمس ظاهرة: نخفي تلميحات الكيبورد.</summary>
        public bool TouchMode { get; set; }

        public MatchHud(TeamKit[] kits) { _kits = kits; }

        /// <summary>رسالة قصيرة (مثل وضع الكاميرا الجديد). وقت حقيقي لأنها عرض فقط.</summary>
        public void ShowNotice(string text)
        {
            _notice = text;
            _noticeUntil = Time.unscaledTime + NoticeSeconds;
        }

        /// <summary>الأونلاين: الخصم ما يرد (شبكته وقفت). سطر صغير فوق النص بدل ما يبان إن اللعبة علقت.</summary>
        public void DrawWaiting()
        {
            EnsureStyles();
            float scale = Screen.height / RefHeight;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            DrawPillText(new Rect(w * 0.5f - 230f, RefHeight * 0.45f, 460f, 50f), "WAITING FOR OPPONENT...", 26, Color.white);
            GUI.matrix = old;
        }

        /// <summary>secondIsCpu: الخصم يلعبه الكمبيوتر (علامته CPU بدل P2).</summary>
        public void Draw(MatchState state, MatchConfig config, bool secondIsCpu)
        {
            EnsureStyles();
            float scale = Screen.height / RefHeight;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;

            DrawControllerTags(state, scale, secondIsCpu);
            DrawChargeBars(state, config, scale);
            DrawScoreboard(state, config, w);
            DrawMeters(state, config, w);
            DrawBanner(state, w);
            if (_notice != null && Time.unscaledTime < _noticeUntil) DrawPillText(new Rect(w * 0.5f - 170f, 196f, 340f, 40f), _notice, 22, Color.white);
            if (!TouchMode) Label(new Rect(24f, RefHeight - 44f, 400f, 24f), "ESC / P  PAUSE     C  CAMERA", 15, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleLeft);
            DrawResetWipe(state, w);

            GUI.matrix = old;
        }

        /// <summary>
        /// إعادة نظيفة: لحظة رجوع اللاعبين لمراكزهم بعد الهدف أو بين الأشواط، الشاشة تغمق وترجع بسرعة
        /// فما يبين القفز. عرض فقط (وقت حقيقي)، ما يلمس المحاكاة.
        /// </summary>
        private void DrawResetWipe(MatchState state, float w)
        {
            if (Event.current.type == EventType.Repaint)
            {
                if (state.Phase == MatchPhase.Kickoff && _lastPhase != MatchPhase.Kickoff && state.Tick > 1) _wipeStart = Time.unscaledTime;
                _lastPhase = state.Phase;
            }
            float t = (Time.unscaledTime - _wipeStart) / WipeSeconds;
            if (t < 0f || t >= 1f) return;
            float a = 0.9f * (1f - t * t);
            Box(new Rect(0f, 0f, w, RefHeight), new Color(0.02f, 0.02f, 0.04f, a));
        }

        // ---------- لوحة النتيجة ----------
        private void DrawScoreboard(MatchState state, MatchConfig config, float w)
        {
            const float top = 18f, h = 64f, teamW = 210f, scoreW = 70f, clockW = 150f;
            float total = teamW * 2f + scoreW * 2f + clockW;
            float x = w * 0.5f - total * 0.5f;
            Box(new Rect(x - 6f, top - 6f, total + 12f, h + 12f), Panel);

            for (int team = 0; team < 2; team++)
            {
                var kit = _kits[team];
                bool left = team == 0;
                float tx = left ? x : x + total - teamW;
                float sx = left ? x + teamW : x + total - teamW - scoreW;
                // شريط لون الفريق + الاسم
                Box(new Rect(left ? tx : tx + teamW - 10f, top, 10f, h), kit.Primary);
                Label(new Rect(tx + (left ? 18f : 0f), top + 4f, teamW - 18f, 34f), kit.Short, 34, Color.white, left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
                Label(new Rect(tx + (left ? 18f : 0f), top + 38f, teamW - 18f, 20f), kit.Name, 13, new Color(1f, 1f, 1f, 0.6f), left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
                // النتيجة على خلفية لون الفريق
                Box(new Rect(sx, top, scoreW, h), Color.Lerp(kit.Primary, Color.black, 0.15f));
                Label(new Rect(sx, top, scoreW, h), state.Score[team].ToString(), 44, Color.white, TextAnchor.MiddleCenter);
            }

            int remaining = Mathf.Max(0, MatchFlowSystem.PeriodLengthTicks(state, config) - state.PeriodClockTicks);
            int seconds = Mathf.CeilToInt(remaining / (float)config.TicksPerSecond);
            float cx = x + teamW + scoreW;
            Box(new Rect(cx, top, clockW, h), PanelLight);
            Label(new Rect(cx, top + 2f, clockW, 40f), $"{seconds / 60}:{seconds % 60:00}", 36, Color.white, TextAnchor.MiddleCenter);
            Label(new Rect(cx, top + 40f, clockW, 20f), PeriodName(state), 13, Gold, TextAnchor.MiddleCenter);
        }

        private static string PeriodName(MatchState state)
        {
            if (state.Period == 0) return "1ST HALF";
            if (state.Period == 1) return "2ND HALF";
            return $"GOLDEN GOAL {state.Period - 1}";
        }

        // ---------- عدادات القوة ----------
        private void DrawMeters(MatchState state, MatchConfig config, float w)
        {
            const float barW = 300f, barH = 16f, top = 100f;
            float max = config.Scoring.MeterMax.ToFloat();
            for (int team = 0; team < state.Meter.Length && team < 2; team++)
            {
                var kit = _kits[team];
                float x = team == 0 ? w * 0.5f - 24f - barW : w * 0.5f + 24f;
                float fill = Mathf.Clamp01(state.Meter[team].ToFloat() / max);
                Box(new Rect(x - 4f, top - 4f, barW + 8f, barH + 8f), Panel, _pillBox);
                bool ready = KillerKickSystem.IsReady(state, config, team);
                Color c = ready ? Color.Lerp(Gold, Color.white, Mathf.PingPong(Time.unscaledTime * 3f, 1f) * 0.5f) : kit.Primary;
                float fx = team == 0 ? x + barW * (1f - fill) : x;
                if (fill > 0.01f) Box(new Rect(fx, top, Mathf.Max(barH, barW * fill), barH), c, _pillBox);
                // علامة نص العداد (الضربة القاتلة تصرف نصه)
                Box(new Rect(x + barW * 0.5f - 1f, top - 2f, 2f, barH + 4f), new Color(1f, 1f, 1f, 0.5f));

                float lx = team == 0 ? x : x;
                if (ready && (Time.unscaledTime * 2.5f) % 1f < 0.7f)
                    DrawPillText(new Rect(lx + barW * 0.5f - 120f, top + 26f, 240f, 30f), "KILLER KICK READY", 17, KillerColor);

                int age = state.Tick - state.LastAwardTick[team];
                if (state.LastAwardTick[team] != MatchState.Never && age >= 0 && age < config.TicksPerSecond * 2)
                {
                    int kind = state.LastAwardKind[team];
                    string name = kind >= 0 && kind < AwardNames.Length ? AwardNames[kind] : "";
                    string text = $"+{state.LastAwardPoints[team]} {name}  x{state.LastAwardMultiplier[team]}";
                    float pop = Mathf.Clamp01(age / 8f);
                    DrawPillText(new Rect(lx + barW * 0.5f - 110f, top + (ready ? 60f : 26f) - (1f - pop) * 8f, 220f, 28f), text, 16, Color.white);
                }
            }
        }

        // ---------- الشعارات ----------
        private void DrawBanner(MatchState state, float w)
        {
            string text = BannerText(state, out Color color, out string sub);
            if (text != _lastBanner) { _lastBanner = text; _bannerStart = Time.unscaledTime; }
            if (text == null) return;
            float t = Time.unscaledTime - _bannerStart;
            // يدخل بتكبير سريع ويستقر (ease-out back)
            float k = Mathf.Clamp01(t / 0.28f);
            float s = Mathf.Max(0.05f, 1f + 2.2f * Mathf.Pow(k - 1f, 3) + 1.2f * Mathf.Pow(k - 1f, 2));   // صفر يخلي المصفوفة غير قابلة للعكس
            float h = 150f, y = RefHeight * 0.36f;
            var slab = new Rect(0f, y - h * 0.5f * k, w, h * k);
            Box(slab, new Color(color.r * 0.5f, color.g * 0.5f, color.b * 0.5f, 0.75f));
            Box(new Rect(0f, slab.y, w, 4f), color);
            Box(new Rect(0f, slab.yMax - 4f, w, 4f), color);
            var old = GUI.matrix;
            Vector2 pivot = new Vector2(w * 0.5f, y);
            GUIUtility.ScaleAroundPivot(new Vector2(s, s), pivot * old.m00);
            Label(new Rect(0f, y - 62f, w, 100f), text, 92, Color.white, TextAnchor.MiddleCenter, true);
            GUI.matrix = old;
            if (sub != null && k >= 1f) Label(new Rect(0f, y + 36f, w, 30f), sub, 22, Color.white, TextAnchor.MiddleCenter);
        }

        private string BannerText(MatchState state, out Color color, out string sub)
        {
            color = Gold; sub = null;
            switch (state.Phase)
            {
                case MatchPhase.GoalScored:
                {
                    int scorer = (state.KickoffTeam + 1) % 2;   // بعد الهدف اللي استقبل يبدأ
                    color = _kits[scorer].Primary; sub = _kits[scorer].Name + " SCORE";
                    return "GOAL!";
                }
                case MatchPhase.FullTime:
                    if (state.Score[0] == state.Score[1]) { sub = $"{state.Score[0]} - {state.Score[1]}"; return "FULL TIME"; }
                    int win = state.Score[0] > state.Score[1] ? 0 : 1;
                    color = _kits[win].Primary; sub = $"{state.Score[0]} - {state.Score[1]}";
                    return _kits[win].Short + " WIN";
                case MatchPhase.Kickoff:
                    if (state.Tick - state.PhaseStartTick >= 60) return null;
                    sub = $"{_kits[0].Name}  vs  {_kits[1].Name}";
                    return "KICK OFF";
                default:
                    if (state.Ball.SpecialShot == BallState.SpecialSpotlight) { color = Gold; return "SPOTLIGHT SHOT!"; }
                    if (state.Ball.SpecialShot == BallState.SpecialKiller) { color = KillerColor; return "KILLER KICK!"; }
                    return null;
            }
        }

        // ---------- فوق اللاعبين ----------
        private void DrawControllerTags(MatchState state, float scale, bool secondIsCpu)
        {
            var cam = Camera.main;
            if (cam == null) return;
            for (int c = 0; c < state.ControlledPlayer.Length && c < 2; c++)
            {
                var p = state.Players[state.ControlledPlayer[c]];
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(p.Position.X.ToFloat(), 2.95f, p.Position.Y.ToFloat()));
                if (sp.z <= 0f) continue;
                float x = sp.x / scale, y = (Screen.height - sp.y) / scale;
                string tag = c == 1 && secondIsCpu ? "CPU" : ControllerTags[c];
                var col = ControllerColors[c];
                DrawPillText(new Rect(x - 26f, y - 34f, 52f, 26f), tag, 16, col);
                // سهم صغير تحت العلامة
                Box(new Rect(x - 3f, y - 9f, 6f, 6f), col);
            }
        }

        /// <summary>عداد الشحن فوق اللاعب اللي يشحن تسديدة. الجزء الأخضر = نافذة الإفلات المثالي.</summary>
        private void DrawChargeBars(MatchState state, MatchConfig config, float scale)
        {
            var cam = Camera.main;
            if (cam == null) return;
            int full = config.TicksFor(config.Kick.FullChargeTime);
            int perfect = config.TicksFor(config.Kick.PerfectReleaseWindow);
            int total = full + perfect;
            for (int i = 0; i < state.Players.Length; i++)
            {
                var p = state.Players[i];
                if (p.Action != PlayerAction.ShotWindup) continue;
                int frames = state.Tick - p.ActionStartTick;
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(p.Position.X.ToFloat(), 3.3f, p.Position.Y.ToFloat()));
                if (sp.z <= 0f) continue;
                const float barW = 110f, barH = 12f;
                float x = sp.x / scale - barW * 0.5f, y = (Screen.height - sp.y) / scale - 40f;
                Box(new Rect(x - 3f, y - 3f, barW + 6f, barH + 6f), Panel, _pillBox);
                Box(new Rect(x + barW * full / total, y, barW * perfect / total, barH), PerfectColor * new Color(1f, 1f, 1f, 0.45f));
                float fill = Mathf.Clamp01(frames / (float)total);
                if (fill > 0.02f) Box(new Rect(x, y, Mathf.Max(barH, barW * fill), barH), frames >= full ? PerfectColor : ChargeColor, _pillBox);
            }
        }

        // ---------- أدوات الرسم ----------
        private void EnsureStyles()
        {
            if (_box != null) return;
            _font = Resources.Load<Font>("Fonts/RussoOne");
            if (_font == null) Debug.LogError("MatchHud: font 'Fonts/RussoOne' missing.");
            _round = RoundedTexture(32, 10);
            _pill = RoundedTexture(32, 15);
            _box = new GUIStyle { normal = { background = _round }, border = new RectOffset(10, 10, 10, 10) };
            _pillBox = new GUIStyle { normal = { background = _pill }, border = new RectOffset(15, 15, 15, 15) };
            _text = new GUIStyle { font = _font, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        }

        /// <summary>مربع أبيض بحواف دائرية ناعمة (يتلون بـGUI.color ويتمدد 9-slice).</summary>
        private static Texture2D RoundedTexture(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private void Box(Rect r, Color c, GUIStyle style = null)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.Box(r, GUIContent.none, style ?? _box);
            GUI.color = old;
        }

        private void DrawPillText(Rect r, string text, int size, Color color)
        {
            Box(r, Panel, _pillBox);
            Label(r, text, size, color, TextAnchor.MiddleCenter);
        }

        private void Label(Rect r, string text, int size, Color color, TextAnchor anchor, bool heavyShadow = false)
        {
            _text.fontSize = size;
            _text.alignment = anchor;
            float off = heavyShadow ? 4f : 2f;
            _text.normal.textColor = new Color(0f, 0f, 0f, 0.65f);
            GUI.Label(new Rect(r.x + off, r.y + off, r.width, r.height), text, _text);
            _text.normal.textColor = color;
            GUI.Label(r, text, _text);
        }
    }
}
