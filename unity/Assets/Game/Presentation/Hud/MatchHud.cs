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

            if (state.Phase == MatchPhase.Playing || state.Phase == MatchPhase.Kickoff)
            {
                DrawControllerTags(state, scale, secondIsCpu);
                DrawChargeBars(state, config, scale);
            }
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
            const float y = 18f, height = 67f;
            float mid = w * .5f;
            BroadcastArt.Tab(new Rect(mid-373f,y-5f,746f,height+12f), BroadcastArt.Ink);
            for (int team=0; team<2; team++)
            {
                bool home = team == 0;
                var kit = _kits[team];
                float start = mid + (home ? -348f : 72f);
                float score = start + (home ? 194f : 0f);
                float logo = start + (home ? 6f : 205f);
                float name = start + (home ? 70f : 75f);
                Color highlight = kit.Element == Game.Presentation.View.Art.TeamElement.Fire ? BroadcastArt.Flare : BroadcastArt.Ice;   // لون العنصر، مو جهة الشاشة
                BroadcastArt.Tab(new Rect(start,y,270f,height), Color.Lerp(BroadcastArt.Ink,kit.Primary,.29f));
                BroadcastArt.Crest(new Rect(logo, y+3f, 60f,60f),kit.Element,highlight);
                Label(new Rect(name,y,125f,height),kit.Short,38,Color.white,TextAnchor.MiddleCenter);
                BroadcastArt.Tab(new Rect(score,y,76f,height), kit.Primary);
                Label(new Rect(score,y-1f,76f,height),Num(state.Score[team]),46,Color.white,TextAnchor.MiddleCenter);
            }
            int remaining = Mathf.Max(0,MatchFlowSystem.PeriodLengthTicks(state,config)-state.PeriodClockTicks);
            int seconds = Mathf.CeilToInt(remaining/(float)config.TicksPerSecond);
            Label(new Rect(mid-72f,y+1,144f,41f),Clock(seconds),35,seconds<=10 ? BroadcastArt.Flare : Color.white,TextAnchor.MiddleCenter);
            Label(new Rect(mid-80f,y+40,160f,21f),PeriodName(state),14,Gold,TextAnchor.MiddleCenter);
        }

        // نصوص النتيجة والوقت تتكرر كل إطار: نخزنها بدل ما نصنع نص جديد كل مرة (أقل تعليق على الجوال)
        private static readonly string[] Numbers = BuildNumbers();
        private static string[] BuildNumbers() { var n = new string[100]; for (int i = 0; i < n.Length; i++) n[i] = i.ToString(); return n; }
        private static string Num(int v) => v >= 0 && v < Numbers.Length ? Numbers[v] : v.ToString();
        private static int _clockSeconds = -1;
        private static string _clockText = "";
        private static string Clock(int seconds)
        {
            if (seconds != _clockSeconds) { _clockSeconds = seconds; _clockText = $"{seconds / 60}:{seconds % 60:00}"; }
            return _clockText;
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
            const float bw = 266f, top = 92f;
            for (int team = 0; team < 2; team++)
            {
                float x = w * .5f + (team == 0 ? -344f : 78f);
                float fill = Mathf.Clamp01(state.Meter[team].ToFloat()/config.Scoring.MeterMax.ToFloat());
                bool ready = KillerKickSystem.IsReady(state, config, team);
                Color tint = ready ? Gold : team == 0 ? BroadcastArt.Ice : BroadcastArt.Flare;
                BroadcastArt.Tab(new Rect(x-4,top-3,bw+8,17),BroadcastArt.Ink);
                for (int j=0;j<8;j++)
                {
                    float at = x + (team==0 ? 7-j : j)*(bw/8f);
                    float segment = Mathf.Clamp01(fill*8 - j);
                    BroadcastArt.Tab(new Rect(at,top,31,10),new Color(.23f,.26f,.34f));
                    if (segment > .01f) BroadcastArt.Tab(new Rect(at+(team==0 ? (1-segment)*31 : 0),top,31*segment,10),tint);
                }
                if (state.Phase != MatchPhase.Playing) continue;
                int age = state.Tick - state.LastAwardTick[team];
                bool lift = state.Specials.KillerActive && state.Specials.KillerTeam == team;
                if (lift || ready)
                {
                    string prompt = lift ? (KillerKickSystem.InTimingWindow(state,config) ? "SHOOT NOW!" : "REACH THE RING") : "READY   /   TURBO + PASS";
                    DrawPillText(new Rect(x-1,top+18,bw,31),prompt,18,lift ? KillerColor : Gold);
                }
                else if (state.LastAwardTick[team] != MatchState.Never && age>=0 && age<config.TicksPerSecond*1.55f)
                {
                    int kind = state.LastAwardKind[team];
                    string name = kind >= 0 && kind < AwardNames.Length ? AwardNames[kind] : "";
                    string text = $"+{state.LastAwardPoints[team]}   {name}   x{state.LastAwardMultiplier[team]}";
                    float pop = Mathf.Clamp01(age/8f);
                    DrawPillText(new Rect(x+12, top+18f-6f*(1-pop), bw-24,30),text,17,Color.Lerp(tint,Color.white,.62f));
                }
            }
        }

        private void DrawBanner(MatchState state, float w)
        {
            string text = BannerText(state, out Color color, out string sub);
            if (text != _lastBanner) { _lastBanner = text; _bannerStart = Time.time; }
            if (text == null) return;
            float t = Mathf.Max(0, Time.time - _bannerStart);
            float k = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t/.18f));
            bool goal = state.Phase == MatchPhase.GoalScored;
            bool big = goal || state.Phase == MatchPhase.FullTime;
            // Cover neither an airborne strike nor the face of the celebrating player.
            float y = big ? RefHeight*.82f : 192f;
            float ww = big ? 532f : 432f;
            float h = big ? 116f : 61f;
            float x = w*.5f - ww*.5f - (1-k)*106f;
            if (k < .02f) return;
            var old = GUI.color;
            BroadcastArt.Tab(new Rect(x-10,y-h*.5f+7,ww,h),new Color(color.r,color.g,color.b,k));
            BroadcastArt.Tab(new Rect(x,y-h*.5f,ww,h),new Color(.025f,.034f,.075f,.96f*k));
            Color ink = Color.Lerp(color, Color.white, .48f);
            ink.a = k;
            if (goal)
            {
                int team = 1-state.KickoffTeam;
                BroadcastArt.Crest(new Rect(x+42,y-40,80,80),_kits[team].Element,ink);
                BroadcastArt.Crest(new Rect(x+ww-122,y-40,80,80),_kits[team].Element,ink);
            }
            Label(new Rect(x,y-(big?57:31),ww,big?81:62), text, big?65:31, new Color(1,1,1,k),TextAnchor.MiddleCenter,true);
            if (big && sub != null) Label(new Rect(x,y+20,ww,28),sub,20,ink,TextAnchor.MiddleCenter);
            GUI.color = old;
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
                string tag = Game.Presentation.Match.GameSession.Spectating || Game.Presentation.Match.LaunchOptions.Demo
                    ? _kits[p.Team].Short : c == 1 && secondIsCpu ? "CPU" : ControllerTags[c];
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
