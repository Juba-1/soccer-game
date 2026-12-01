using Game.Simulation.Config;
using Game.Simulation.State;
using Game.Simulation.Systems;
using UnityEngine;

namespace Game.Presentation.Hud
{
    /// <summary>
    /// واجهة المباراة المؤقتة (IMGUI): النتيجة، الوقت، الفترة، رسائل الهدف والنهاية، وعداد شحن التسديدة.
    /// تقرأ الحالة بس. الواجهة النهائية (GDD §14) تتبنى بعد ما يتقرر الستايل وتحل محل هذا الملف.
    /// </summary>
    public sealed class MatchHud
    {
        private static readonly Color[] TeamColors = { new Color(0.35f, 0.6f, 1f), new Color(1f, 0.45f, 0.35f) };
        private static readonly Color ChargeColor = new Color(1f, 0.85f, 0.2f);
        private static readonly Color PerfectColor = new Color(0.3f, 1f, 0.4f);

        private GUIStyle _score;
        private GUIStyle _info;
        private GUIStyle _banner;
        private const float NoticeSeconds = 1.5f;
        private string _notice;
        private float _noticeUntil;

        /// <summary>رسالة قصيرة أسفل الشاشة (مثل وضع الكاميرا الجديد). وقت حقيقي لأنها عرض فقط.</summary>
        public void ShowNotice(string text)
        {
            _notice = text;
            _noticeUntil = Time.unscaledTime + NoticeSeconds;
        }

        public void Draw(MatchState state, MatchConfig config)
        {
            EnsureStyles();
            float w = Screen.width;

            // النتيجة والوقت في النص فوق
            int remaining = Mathf.Max(0, MatchFlowSystem.PeriodLengthTicks(state, config) - state.PeriodClockTicks);
            int seconds = Mathf.CeilToInt(remaining / (float)config.TicksPerSecond);
            string clock = $"{seconds / 60}:{seconds % 60:00}";
            var rect = new Rect(w * 0.5f - 200f, 12f, 400f, 48f);
            DrawShadowed(rect, $"<color=#{Hex(TeamColors[0])}>{state.Score[0]}</color>  {clock}  <color=#{Hex(TeamColors[1])}>{state.Score[1]}</color>", _score);
            DrawShadowed(new Rect(w * 0.5f - 200f, 58f, 400f, 28f), PeriodName(state), _info);

            string banner = BannerText(state);
            if (banner != null)
                DrawShadowed(new Rect(0f, Screen.height * 0.35f, w, 90f), banner, _banner);

            DrawChargeBars(state, config);
            DrawMeters(state, config);
            if (_notice != null && Time.unscaledTime < _noticeUntil)
                // تحت العدادات وفوق شعار الهدف، بعيد عن سطور المساعدة اللي تحت
                DrawShadowed(new Rect(0f, Screen.height * 0.24f, w, 32f), _notice, _info);
        }

        private static string PeriodName(MatchState state)
        {
            if (state.Period == 0) return "1st half";
            if (state.Period == 1) return "2nd half";
            return $"Golden goal · extra {state.Period - 1}";
        }

        private static string BannerText(MatchState state)
        {
            switch (state.Phase)
            {
                case MatchPhase.GoalScored: return "GOAL!";
                case MatchPhase.FullTime:
                    if (state.Score[0] == state.Score[1]) return "FULL TIME";
                    return state.Score[0] > state.Score[1] ? "BLUE WINS" : "RED WINS";
                case MatchPhase.Kickoff: return state.Tick - state.PhaseStartTick < 60 ? "KICK OFF" : null;
                default:
                    // الضربة الخاصة طايرة: اسمها على الشاشة لين تنتهي
                    if (state.Ball.SpecialShot == BallState.SpecialSpotlight) return "SPOTLIGHT SHOT!";
                    if (state.Ball.SpecialShot == BallState.SpecialKiller) return "KILLER KICK!";
                    return null;
            }
        }

        private static readonly string[] AwardNames = { "PASS", "SHOT", "BLOCK", "DEKE", "KNOCKDOWN", "STEAL" };
        private static readonly Color MeterFullColor = new Color(1f, 0.95f, 0.4f);

        /// <summary>
        /// عداد القوة لكل فريق تحت النتيجة (يسار للأزرق ويمين للأحمر)، ورسالة آخر نقاط تحته لثانيتين.
        /// </summary>
        private void DrawMeters(MatchState state, MatchConfig config)
        {
            const float barW = 260f, barH = 14f, top = 92f;
            float w = Screen.width;
            float max = config.Scoring.MeterMax.ToFloat();
            for (int team = 0; team < state.Meter.Length && team < 2; team++)
            {
                float x = team == 0 ? w * 0.5f - 20f - barW : w * 0.5f + 20f;
                float fill = Mathf.Clamp01(state.Meter[team].ToFloat() / max);
                DrawRect(new Rect(x - 1f, top - 1f, barW + 2f, barH + 2f), Color.black);
                // الأزرق يتعبى من النص لليسار، والأحمر من النص لليمين
                float fx = team == 0 ? x + barW * (1f - fill) : x;
                DrawRect(new Rect(fx, top, barW * fill, barH), fill >= 1f ? MeterFullColor : TeamColors[team]);
                // عداد ممتلئ: تنبيه للفريقين (GDD §7) يومض
                if (KillerKickSystem.IsReady(state, config, team) && (Time.unscaledTime * 3f) % 1f < 0.6f)
                    DrawShadowed(new Rect(x, top + barH + 30f, barW, 24f), "KILLER KICK READY", _info);

                int age = state.Tick - state.LastAwardTick[team];
                if (state.LastAwardTick[team] != MatchState.Never && age >= 0 && age < config.TicksPerSecond * 2)
                {
                    int kind = state.LastAwardKind[team];
                    string name = kind >= 0 && kind < AwardNames.Length ? AwardNames[kind] : "";
                    string text = $"+{state.LastAwardPoints[team]} {name} x{state.LastAwardMultiplier[team]}";
                    DrawShadowed(new Rect(x, top + barH + 4f, barW, 28f), text, _info);
                }
            }
        }

        /// <summary>عداد الشحن فوق اللاعب اللي يشحن تسديدة. الجزء الأخضر = نافذة الإفلات المثالي.</summary>
        private void DrawChargeBars(MatchState state, MatchConfig config)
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
                Vector3 world = new Vector3(p.Position.X.ToFloat(), 2.6f, p.Position.Y.ToFloat());
                Vector3 screen = cam.WorldToScreenPoint(world);
                if (screen.z <= 0f) continue;

                const float barW = 90f, barH = 10f;
                float x = screen.x - barW * 0.5f;
                float y = Screen.height - screen.y;
                DrawRect(new Rect(x - 1f, y - 1f, barW + 2f, barH + 2f), Color.black);
                DrawRect(new Rect(x + barW * full / total, y, barW * perfect / total, barH), PerfectColor * 0.5f);
                float fill = Mathf.Clamp01(frames / (float)total);
                DrawRect(new Rect(x, y, barW * fill, barH), frames >= full ? PerfectColor : ChargeColor);
            }
        }

        private void EnsureStyles()
        {
            if (_score != null) return;
            _score = new GUIStyle(GUI.skin.label) { fontSize = 36, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            _info = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            _banner = new GUIStyle(GUI.skin.label) { fontSize = 72, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _score.normal.textColor = _info.normal.textColor = _banner.normal.textColor = Color.white;
        }

        private static void DrawShadowed(Rect r, string text, GUIStyle style)
        {
            var shadow = new GUIStyle(style) { richText = false };
            shadow.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), StripTags(text), shadow);
            GUI.Label(r, text, style);
        }

        private static string StripTags(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", string.Empty);

        private static void DrawRect(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
