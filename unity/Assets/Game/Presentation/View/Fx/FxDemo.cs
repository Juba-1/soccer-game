using Game.Presentation.View.Art;
using Game.Simulation.State;
using UnityEngine;

namespace Game.Presentation.View.Fx
{
    /// <summary>
    /// لقطة مؤثرات مبرمجة للصور في CI (D-080): ?demo=1&amp;fxdemo=iceshot (أو fireshot، واختياري @0.6 = ثواني بعد الركلة).
    /// المحاكاة واقفة على صفارة البداية، ولاعب من الفريق المطلوب يسدد ضربة خارقة من سكربت عرض:
    /// شحن، ركلة، والكرة تطير على خط ثابت بنفس كود المؤثرات الحقيقي (VfxDirector.UpdateScripted).
    /// الوقت ثابت 1/60 لكل إطار (Time.captureDeltaTime)، فالمتصفح البطيء في CI يطلع نفس الصورة، وبعد اللحظة المطلوبة
    /// كل شي يتجمد ويكتب FXDEMO_READY في الكونسول عشان سكربت التصوير يصور.
    /// عرض فقط: ما يلمس المحاكاة.
    /// </summary>
    public sealed class FxDemo
    {
        private const float Step = 1f / 60f;
        private const int WarmupFrames = 40;   // الكاميرا تستقر على نص مسار الكرة
        private const int ChargeFrames = 22;   // شحن الضربة الخارقة (~0.37 ث)
        private const float ShotSpeed = 30f;   // م/ث (الضربة الخارقة الحقيقية ~30-36)
        private const float DefaultAt = 0.42f;

        private readonly MatchView _view;
        private readonly VfxDirector _vfx;
        private readonly int _team;
        private readonly float _freezeAt;
        private readonly Vector3 _start, _dir, _focus;
        private readonly Color _glow;
        private int _frame;
        private Vector3 _ball;

        /// <summary>اللقطة وقفت: كل شي متجمد (الوقت صفر)، والكاميرا ثابتة.</summary>
        public bool Frozen { get; private set; }

        /// <summary>زمن العرض لهالإطار (ثابت قبل التجميد، صفر بعده).</summary>
        public float Delta => Frozen ? 0f : Step;

        /// <summary>زمن الكاميرا: تتبع نص المسار في البداية، وبعدين تثبت عشان الخط كامل يبان.</summary>
        public float CameraDelta => _frame < WarmupFrames ? Step : 0f;

        public static FxDemo TryCreate(string raw, MatchView view, VfxDirector vfx, MatchState state)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string name = raw;
            float at = DefaultAt;
            int sep = raw.IndexOf('@');
            if (sep >= 0)
            {
                name = raw.Substring(0, sep);
                if (!float.TryParse(raw.Substring(sep + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out at)) at = DefaultAt;
            }
            TeamElement element;
            if (name == "iceshot") element = TeamElement.Ice;
            else if (name == "fireshot") element = TeamElement.Fire;
            else return null;
            int team = -1;
            for (int t = 0; t < view.Kits.Length && t < 2; t++)
                if (view.Kits[t].Element == element) team = t;
            if (team < 0) { Debug.LogWarning($"FxDemo: no team with element {element}"); return null; }
            return new FxDemo(view, vfx, state, team, Mathf.Clamp(at, 0.05f, 1.5f));
        }

        private FxDemo(MatchView view, VfxDirector vfx, MatchState state, int team, float freezeAt)
        {
            _view = view;
            _vfx = vfx;
            _team = team;
            _freezeAt = freezeAt;
            // المسدد: أقرب لاعب ميدان من الفريق لنص الملعب، يسدد على مرمى الخصم
            int kicker = -1;
            float best = float.MaxValue, sideSum = 0f;
            for (int i = 0; i < state.Players.Length; i++)
            {
                var p = state.Players[i];
                if (p.Team != team) continue;
                Vector3 pos = WorldSpace.ToWorld(p.Position);   // من الحالة: المجسمات ما انرسمت للحين
                sideSum += pos.x;
                if (p.IsGoalkeeper) continue;
                if (pos.sqrMagnitude < best) { best = pos.sqrMagnitude; kicker = i; }
            }
            float attack = sideSum > 0f ? -1f : 1f;
            _dir = new Vector3(attack, 0f, 0.14f).normalized;
            Vector3 foot = kicker >= 0 ? WorldSpace.ToWorld(state.Players[kicker].Position) : Vector3.zero;
            _start = new Vector3(foot.x, 0f, foot.z) + _dir * 0.8f;
            // نص الخط لحظة الصورة، ناقص ميلان الكاميرا لقدام (~1.8 م على x، CameraProfile.Arena)
            _focus = _start + _dir * 6.5f - Vector3.right * 1.8f;
            _ball = _focus;
            _glow = view.Kits[team].Primary * 1.4f;
            Time.captureDeltaTime = Step;
            Debug.Log($"FXDEMO start: team {team} ({view.Kits[team].Name}), freeze {freezeAt:0.00}s after the kick");
        }

        /// <summary>كل إطار بعد MatchView.Render وقبل الكاميرا.</summary>
        public void Update()
        {
            if (Frozen) { _view.OverrideBall(_ball, _glow); return; }
            int f = _frame++;
            if (f < WarmupFrames)
            {
                // الكاميرا تتبع "الكرة" على نص المسار وتستقر
                _view.OverrideBall(_focus, Color.clear);
                return;
            }
            int c = f - WarmupFrames;
            if (c < ChargeFrames)
            {
                _ball = _start;
                _view.OverrideBall(_ball, _glow * (c / (float)ChargeFrames));
                _vfx.UpdateScripted(_ball + Vector3.up * 0.2f, Vector3.zero, _team, BallState.SpecialSpotlight, false, true, c / (float)ChargeFrames, Step);
                return;
            }
            float t = (c - ChargeFrames) * Step;
            bool kick = c == ChargeFrames;
            // الكرة تطير منخفضة (قوس خفيف)، فالبلورات والنار ورها بحجمها الكامل
            float y = 0.25f + 2.2f * t - 1.6f * t * t;
            _ball = _start + _dir * (ShotSpeed * t);
            _ball.y = Mathf.Max(0f, y);
            Vector3 vel = _dir * ShotSpeed + Vector3.up * (2.2f - 3.2f * t);
            _view.OverrideBall(_ball, _glow);
            _vfx.UpdateScripted(_ball + Vector3.up * 0.2f, vel, _team, BallState.SpecialSpotlight, kick, false, 1f, Step);
            if (t + 1e-4f >= _freezeAt)
            {
                Frozen = true;
                Time.captureDeltaTime = 0f;
                Debug.Log("FXDEMO_READY");
            }
        }
    }
}
