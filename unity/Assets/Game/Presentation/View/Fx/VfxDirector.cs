using Game.Presentation.View.Art;
using Game.Simulation.State;
using Game.Presentation.Match;
using UnityEngine;

namespace Game.Presentation.View.Fx
{
    /// <summary>
    /// مؤثرات الحركات: كل حركة لها شكل يفرق (تسديدة، تمريرة، زحلقة، ضربة، جري سريع، ارتداد، هدف).
    /// يكتشف الأحداث بمقارنة الحالة اللي رسمها قبل بالحالة الحين (ما يعرف المحاكاة ولا يغيرها)، فالإعادة والـrollback
    /// ما تطلع مؤثرات مكررة: الحدث يُكتشف مرة وحدة لما يتغير اللي على الشاشة.
    /// الأرقام هنا أرقام شكل، مو لعب (CLAUDE.md).
    /// </summary>
    public sealed class VfxDirector
    {
        // عتبات الأحداث (م/ث، على السرعة المرسومة)
        private const float KickJump = 6f;           // قفزة سرعة الكرة = ركلة
        private const float StrongShot = 27f;        // تسديدة قوية: نار ووميض
        private const float TrailMinSpeed = 11f;
        private const float BounceMinSpeed = 9f;
        private const float SprintSpeed = 9.5f;      // الجري العادي 7، التيربو 12
        private const float ChestHeight = 1.25f;
        private const float DustInterval = 0.09f;

        private static readonly Color Dust = new Color(0.62f, 0.55f, 0.45f, 0.55f);
        private static readonly Color Ash = new Color(0.28f, 0.22f, 0.22f, 0.6f);
        private static readonly Color Turf = new Color(0.2f, 0.36f, 0.14f, 1f);
        private static readonly Color HotWhite = new Color(1f, 0.95f, 0.85f, 1f);
        private static readonly Color FireOrange = new Color(1f, 0.45f, 0.08f, 1f);

        private readonly TeamKit[] _kits;
        private readonly ArenaTheme _theme;
        private readonly MatchView _view;
        private readonly ArenaPostFx _post;
        private readonly Transform _root;
        private readonly float _moatX;

        private readonly ParticleSystem _glow, _sparks, _rings, _stars, _dust, _streaks, _debris, _fire;
        private readonly TrailRenderer _trail;
        private readonly Transform _trailAnchor;
        private readonly Gradient _trailPass, _trailFire, _trailWind;

        private bool _initialized;
        private Vector3 _ballPos, _ballVel;
        private int _lastKicker = -1;
        private MatchPhase _lastPhase;
        private PlayerAction[] _lastAction;
        private Vector3[] _playerPos;
        private float[] _dustTimer;

        public VfxDirector(Transform parent, MatchView view, TeamKit[] kits, ArenaTheme theme, ArenaPostFx post, float halfLength)
        {
            _moatX = halfLength + StadiumBuilder.WallThickness + 1.1f;
            _view = view;
            _kits = kits;
            _theme = theme;
            _post = post;
            _root = new GameObject("Vfx").transform;
            _root.SetParent(parent, false);

            _glow = System("Glow", ParticleKit.MakeMaterial(ParticleShape.Soft, true, 2.4f, 0.5f), 600, 0f);
            _sparks = System("Sparks", ParticleKit.MakeMaterial(ParticleShape.Soft, true, 3.2f, 0.35f), 900, 1.1f);
            Stretch(_sparks, 0.035f);
            _rings = System("Rings", ParticleKit.MakeMaterial(ParticleShape.Ring, true, 2.2f), 60, 0f);
            _stars = System("Stars", ParticleKit.MakeMaterial(ParticleShape.Star, true, 3f), 40, 0f);
            _dust = System("Dust", ParticleKit.MakeMaterial(ParticleShape.Soft, false, 1f, 0.8f), 700, -0.05f);
            _streaks = System("Streaks", ParticleKit.MakeMaterial(ParticleShape.Streak, true, 1.6f), 300, 0f);
            Stretch(_streaks, 0.06f);
            _debris = System("Debris", ParticleKit.MakeMaterial(ParticleShape.Soft, false, 1f, 0.25f), 400, 2.2f);
            _fire = System("Fire", ParticleKit.MakeMaterial(ParticleShape.Soft, true, 2.8f, 0.55f), 800, -0.35f);

            ParticleKit.FadeOverLife(_glow, 0.6f, 1.6f);
            ParticleKit.FadeOverLife(_sparks, 1f, 0.3f, ParticleKit.Heat());
            ParticleKit.FadeOverLife(_rings, 0.25f, 1.6f, ParticleKit.FadeOut(0.1f));
            ParticleKit.FadeOverLife(_stars, 1.2f, 0.4f, ParticleKit.FadeOut(0.2f));
            ParticleKit.FadeOverLife(_dust, 0.5f, 1.8f, ParticleKit.FadeOut(0.15f));
            ParticleKit.FadeOverLife(_streaks, 1f, 0.6f, ParticleKit.FadeOut(0.2f));
            ParticleKit.FadeOverLife(_debris, 1f, 0.6f, ParticleKit.FadeOut(0.6f));
            ParticleKit.FadeOverLife(_fire, 1f, 0.15f, ParticleKit.Heat());
            var drag = _dust.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 2.5f;

            // أثر الكرة: يكبر ويتلون حسب نوع الركلة وقوتها
            _trailAnchor = new GameObject("BallTrail").transform;
            _trailAnchor.SetParent(_root, false);
            _trail = _trailAnchor.gameObject.AddComponent<TrailRenderer>();
            _trail.sharedMaterial = ParticleKit.MakeMaterial(ParticleShape.Streak, true, 2.2f);
            _trail.time = 0.22f;
            _trail.minVertexDistance = 0.15f;
            _trail.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.emitting = false;
            _trailPass = TrailGradient(new Color(1f, 1f, 1f, 0.35f), new Color(0.8f, 0.9f, 1f, 0f));
            _trailFire = TrailGradient(new Color(1f, 0.9f, 0.55f, 1f), new Color(1f, 0.25f, 0.02f, 0f));
            _trailWind = TrailGradient(new Color(0.95f, 0.98f, 1f, 1f), new Color(0.35f, 0.7f, 1f, 0f));
        }

        private ParticleSystem System(string name, Material material, int max, float gravity)
        {
            var ps = ParticleKit.Create(_root, name, material, max);
            var main = ps.main;
            main.gravityModifier = gravity;
            ps.Play();
            return ps;
        }

        private static void Stretch(ParticleSystem ps, float velocityScale)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = velocityScale;
            r.lengthScale = 1.2f;
        }

        private static Gradient TrailGradient(Color head, Color tail)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 1f) },
                      new[] { new GradientAlphaKey(head.a, 0f), new GradientAlphaKey(tail.a, 1f) });
            return g;
        }

        private bool Fire => _theme.Kind == ArenaKind.Fire;

        /// <summary>يُستدعى كل إطار عرض بعد MatchView.Render.</summary>
        public void Update(MatchState current, float deltaTime)
        {
            int n = current.Players.Length;
            Vector3 ball = _view.BallPosition;
            if (!_initialized)
            {
                _initialized = true;
                _lastAction = new PlayerAction[n];
                _playerPos = new Vector3[n];
                _dustTimer = new float[n];
                for (int i = 0; i < n; i++) { _lastAction[i] = current.Players[i].Action; _playerPos[i] = _view.PlayerPosition(i); }
                _ballPos = ball;
                _lastPhase = current.Phase;
                _lastKicker = current.Ball.LastKicker;
                return;
            }
            float dt = Mathf.Max(deltaTime, 1e-4f);
            Vector3 vel = (ball - _ballPos) / dt;
            // قفزة غير طبيعية في الموقع (بداية جديدة بعد هدف) ما تنحسب سرعة
            if (vel.magnitude > 80f) vel = _ballVel;

            DetectKick(current, ball, vel);
            DetectBounce(current, ball, vel);
            UpdateTrail(current, ball, vel);
            DetectGoal(current, ball);
            for (int i = 0; i < n; i++) UpdatePlayer(current, i, dt);

            _ballPos = ball;
            _ballVel = vel;
            _lastPhase = current.Phase;
            _lastKicker = current.Ball.LastKicker;
        }

        private Color TeamColor(int team) => _kits[team % _kits.Length].Primary;
        private TeamElement Element(int team) => _kits[team % _kits.Length].Element;

        // ألوان عنصر الفريق: النار برتقالي وجمر، والريح (صقور الصحراء) رمل ذهبي وهوا أزرق فاتح
        private static readonly Color Sand = new Color(1f, 0.8f, 0.42f, 1f);
        private static readonly Color WindBlue = new Color(0.55f, 0.85f, 1f, 1f);
        private static Color SparkColor(TeamElement e) => e == TeamElement.Fire ? FireOrange : Sand;
        private static Color AccentColor(TeamElement e) => e == TeamElement.Fire ? new Color(1f, 0.55f, 0.15f) : WindBlue;

        // ---------- الكرة ----------

        private void DetectKick(MatchState s, Vector3 ball, Vector3 vel)
        {
            if (s.Ball.IsCarried) return;
            float jump = vel.magnitude - _ballVel.magnitude;
            bool newKick = s.Ball.LastKicker != _lastKicker && s.Ball.LastKicker >= 0;
            if (!(newKick && vel.magnitude > 4f) && jump < KickJump) return;
            if (s.Ball.LastKicker < 0) return;

            float speed = vel.magnitude;
            Vector3 dir = vel.sqrMagnitude > 0.01f ? vel.normalized : Vector3.forward;
            int kickerTeam = s.Players[s.Ball.LastKicker].Team;
            Color team = TeamColor(kickerTeam);
            var element = Element(kickerTeam);
            bool shot = s.Ball.LastKickKind == BallState.KickShot;
            bool special = s.Ball.SpecialShot != BallState.SpecialNone;

            if (!shot && !special)
            {
                // تمريرة: نفخة صغيرة وحلقة خفيفة، ما تزحم الشاشة
                ParticleKit.One(_rings, ball, 1.2f, 0.25f, new Color(1f, 1f, 1f, 0.5f));
                ParticleKit.Burst(_dust, 4, ball, -dir + Vector3.up, 50f, 0.5f, 1.5f, 0.4f, 0.7f, 0.4f, 0.7f, Fire ? Ash : Dust);
                return;
            }

            // تسديدة: وميض في نقطة اللمسة، حلقة صدمة، شرار باتجاه الكرة، وغبار من الأرض
            float power = Mathf.InverseLerp(20f, 36f, speed);
            ParticleKit.One(_stars, ball, Mathf.Lerp(2.2f, 3.6f, power), 0.16f, HotWhite);
            ParticleKit.One(_glow, ball, Mathf.Lerp(2.5f, 4.5f, power), 0.25f, Color.Lerp(team, HotWhite, 0.5f));
            ParticleKit.One(_rings, ball, Mathf.Lerp(2f, 3.2f, power), 0.3f, Color.Lerp(team, Color.white, 0.4f));
            ParticleKit.Burst(_sparks, (int)Mathf.Lerp(14, 34, power), ball, dir, 28f, speed * 0.35f, speed * 0.7f, 0.08f, 0.16f, 0.25f, 0.5f,
                SparkColor(element));
            if (element == TeamElement.Wind)
            {
                // الريح: حلقة هوا ثانية أوسع، وخطوط ريح حوالين الكرة
                ParticleKit.One(_rings, ball, Mathf.Lerp(3f, 4.5f, power), 0.4f, new Color(WindBlue.r, WindBlue.g, WindBlue.b, 0.7f));
                ParticleKit.Burst(_streaks, N(8), ball, dir, 35f, speed * 0.4f, speed * 0.7f, 0.08f, 0.14f, 0.2f, 0.35f, WindBlue, 0.4f);
            }
            ParticleKit.Burst(_dust, N(8), new Vector3(ball.x, 0.1f, ball.z), Vector3.up - dir * 0.5f, 60f, 1f, 3f, 0.6f, 1.1f, 0.5f, 0.9f, Fire ? Ash : Dust, 0.3f);
            ParticleKit.Burst(_debris, 6, new Vector3(ball.x, 0.05f, ball.z), Vector3.up, 45f, 2f, 5f, 0.08f, 0.16f, 0.6f, 1f, Turf, 0.4f);
            if (speed > StrongShot || special)
            {
                _post?.Flash(element == TeamElement.Fire ? new Color(1f, 0.6f, 0.3f) : new Color(0.8f, 0.92f, 1f), special ? 0.45f : 0.22f);
                ParticleKit.Burst(_streaks, N(10), ball, dir, 8f, speed * 0.6f, speed * 0.9f, 0.12f, 0.2f, 0.18f, 0.3f, Color.Lerp(team, Color.white, 0.6f), 0.6f);
            }
        }

        private void DetectBounce(MatchState s, Vector3 ball, Vector3 vel)
        {
            if (s.Ball.IsCarried || s.Ball.LastKicker != _lastKicker) return;
            float prev = _ballVel.magnitude;
            if (prev < BounceMinSpeed || vel.sqrMagnitude < 1f) return;
            float turn = Vector3.Dot(_ballVel.normalized, vel.normalized);
            if (turn > 0.2f) return;   // ما غيرت اتجاهها بقوة = مو ارتداد
            // ارتداد من جدار أو قائم أو صدة حارس: شرار صغير
            ParticleKit.One(_stars, ball, 1.3f, 0.1f, HotWhite);
            ParticleKit.Burst(_sparks, N(10), ball, vel, 60f, 3f, 8f, 0.06f, 0.12f, 0.2f, 0.4f, Fire ? FireOrange : new Color(1f, 0.95f, 0.8f));
        }

        private void UpdateTrail(MatchState s, Vector3 ball, Vector3 vel)
        {
            _trailAnchor.position = ball;
            float speed = vel.magnitude;
            bool on = !s.Ball.IsCarried && speed > TrailMinSpeed && s.Phase != MatchPhase.Kickoff;
            if (on != _trail.emitting)
            {
                if (on) _trail.Clear();
                _trail.emitting = on;
            }
            if (!on) return;
            bool shot = s.Ball.LastKickKind == BallState.KickShot || s.Ball.SpecialShot != BallState.SpecialNone;
            var element = s.Ball.LastKicker >= 0 ? Element(s.Players[s.Ball.LastKicker].Team) : TeamElement.Fire;
            bool hot = shot && speed > StrongShot;
            _trail.colorGradient = !shot ? _trailPass : element == TeamElement.Fire ? _trailFire : _trailWind;
            _trail.widthMultiplier = shot ? Mathf.Lerp(0.35f, 0.8f, Mathf.InverseLerp(20f, 36f, speed)) : 0.2f;
            if (hot)
            {
                // التسديدة القوية: نار تتطاير ورا الكرة (البراكين)، أو رمل وريح (الصقور)
                int count = Mathf.CeilToInt((ball - _ballPos).magnitude / 0.6f);
                for (int k = 0; k < count && k < 8; k++)
                {
                    Vector3 p = Vector3.Lerp(_ballPos, ball, (k + 0.5f) / count);
                    if (element == TeamElement.Fire)
                        ParticleKit.Burst(_fire, 1, p, Vector3.up, 80f, 0.3f, 1.4f, 0.35f, 0.7f, 0.25f, 0.45f, new Color(1f, 0.7f, 0.3f), 0.15f);
                    else
                    {
                        ParticleKit.Burst(_glow, 1, p, Vector3.up, 90f, 0.5f, 1.5f, 0.3f, 0.55f, 0.25f, 0.4f, Sand * 0.8f, 0.2f);
                        if ((k & 1) == 0) ParticleKit.Burst(_streaks, 1, p, -vel, 15f, 4f, 8f, 0.06f, 0.1f, 0.15f, 0.25f, WindBlue, 0.4f);
                    }
                }
            }
        }

        /// <summary>عدد الجزيئات: الجوال ياخذ النص تقريباً.</summary>
        private static int N(int count) => DeviceTier.Low ? Mathf.Max(1, count / 2) : count;

        private void DetectGoal(MatchState s, Vector3 ball)
        {
            if (s.Phase != MatchPhase.GoalScored || _lastPhase == MatchPhase.GoalScored) return;
            // الفريق اللي سجل (حتى لو هدف عكسي): بعد الهدف، الفريق اللي انسجل عليه يبدأ
            int scoringTeam = (s.KickoffTeam + 1) % 2;
            Color team = TeamColor(scoringTeam);
            // انفجار: وميض، كرة نار، حلقتين، شرار بكل اتجاه، وجمر نازل
            ParticleKit.One(_stars, ball, 7f, 0.25f, HotWhite);
            ParticleKit.One(_glow, ball, 9f, 0.5f, Color.Lerp(team, HotWhite, 0.35f));
            ParticleKit.One(_rings, ball, 6f, 0.45f, Color.Lerp(team, Color.white, 0.3f));
            ParticleKit.One(_rings, ball, 10f, 0.7f, new Color(team.r, team.g, team.b, 0.6f));
            var element = Element(scoringTeam);
            ParticleKit.Burst(_sparks, N(140), ball, Vector3.up, 100f, 6f, 20f, 0.1f, 0.22f, 0.6f, 1.4f, SparkColor(element), 0.5f);
            if (element == TeamElement.Fire)
            {
                ParticleKit.Burst(_fire, N(90), ball, Vector3.up, 70f, 2f, 7f, 1f, 2.2f, 0.6f, 1.1f, new Color(1f, 0.55f, 0.15f), 1f);
                if (Fire) Geysers(ball);
            }
            else
            {
                // عاصفة رمل: حلقة رمل تنتشر على الأرض، وريح تلف لفوق
                ParticleKit.Burst(_dust, N(70), new Vector3(ball.x, 0.4f, ball.z), Vector3.up, 88f, 8f, 16f, 1.2f, 2.4f, 0.8f, 1.4f, new Color(0.95f, 0.78f, 0.45f, 0.7f), 0.8f);
                ParticleKit.Burst(_streaks, N(50), ball, Vector3.up, 60f, 8f, 18f, 0.1f, 0.18f, 0.5f, 0.9f, WindBlue, 1f);
                ParticleKit.One(_rings, ball, 13f, 0.8f, new Color(WindBlue.r, WindBlue.g, WindBlue.b, 0.6f));
            }
            _post?.Flash(Color.Lerp(team, Color.white, 0.5f), 0.6f);
        }

        /// <summary>ملعب النار: أعمدة نار تطلع من الخندق ورا المرمى اللي دخله الهدف.</summary>
        private void Geysers(Vector3 ball)
        {
            float side = Mathf.Sign(ball.x);
            for (int k = -2; k <= 2; k++)
            {
                Vector3 p = new Vector3(side * _moatX, 0f, k * 7.5f);
                ParticleKit.Burst(_fire, N(30), p, Vector3.up, 9f, 9f, 18f, 1f, 1.8f, 0.7f, 1.2f, new Color(1f, 0.5f, 0.1f), 0.6f);
                ParticleKit.Burst(_sparks, N(20), p + Vector3.up * 2f, Vector3.up, 25f, 8f, 16f, 0.08f, 0.16f, 0.8f, 1.4f, FireOrange, 0.5f);
            }
        }

        // ---------- اللاعبين ----------

        private void UpdatePlayer(MatchState s, int i, float dt)
        {
            var p = s.Players[i];
            Vector3 pos = _view.PlayerPosition(i);
            Vector3 move = (pos - _playerPos[i]) / dt;
            if (move.magnitude > 40f) move = Vector3.zero;   // انتقال للمواقع بعد هدف
            Vector3 chest = pos + Vector3.up * ChestHeight;
            Color team = TeamColor(p.Team);
            var before = _lastAction[i];

            if (p.Action != before)
            {
                switch (p.Action)
                {
                    case PlayerAction.KnockedDown:
                        // انطاح: وميض نجمة، حلقة، شرار بلون الفريق الخصم، ووميض شاشة خفيف
                        Color hitter = TeamColor(1 - p.Team);
                        ParticleKit.One(_stars, chest, 3.2f, 0.14f, HotWhite);
                        ParticleKit.One(_glow, chest, 3.5f, 0.22f, Color.Lerp(hitter, HotWhite, 0.4f));
                        ParticleKit.One(_rings, chest, 2.6f, 0.28f, Color.Lerp(hitter, Color.white, 0.5f));
                        ParticleKit.Burst(_sparks, N(26), chest, move.sqrMagnitude > 0.1f ? move : Vector3.up, 75f, 4f, 11f, 0.07f, 0.15f, 0.25f, 0.55f, SparkColor(Element(1 - p.Team)));
                        ParticleKit.One(_rings, chest, 3.6f, 0.35f, AccentColor(Element(1 - p.Team)));
                        ParticleKit.Burst(_dust, N(10), pos + Vector3.up * 0.2f, Vector3.up, 80f, 1f, 3f, 0.7f, 1.2f, 0.6f, 1f, Fire ? Ash : Dust, 0.5f);
                        _post?.Flash(Color.white, 0.18f);
                        break;
                    case PlayerAction.Slide:
                        ParticleKit.One(_rings, pos + Vector3.up * 0.3f, 2f, 0.25f, new Color(team.r, team.g, team.b, 0.7f));
                        break;
                    case PlayerAction.Hit:
                        ParticleKit.Burst(_streaks, 5, chest, WorldSpace.Direction(p.Facing), 12f, 10f, 14f, 0.1f, 0.16f, 0.12f, 0.2f, Color.Lerp(team, Color.white, 0.5f), 0.3f);
                        break;
                    case PlayerAction.Dodge:
                    case PlayerAction.Deke:
                    case PlayerAction.Protect:
                        ParticleKit.One(_rings, pos + Vector3.up * 0.8f, 2.2f, 0.22f, new Color(1f, 1f, 1f, 0.45f));
                        break;
                }
            }

            // الزحلقة: تراب وعشب يطيرون قدامها، وشرار في ملعب النار
            if (p.Action == PlayerAction.Slide && move.magnitude > 2f)
            {
                Vector3 foot = pos + move.normalized * 0.6f + Vector3.up * 0.1f;
                ParticleKit.Burst(_dust, 2, foot, Vector3.up - move.normalized * 0.4f, 40f, 1f, 2.5f, 0.6f, 1f, 0.5f, 0.8f, Fire ? Ash : Dust, 0.2f);
                ParticleKit.Burst(_debris, 2, foot, Vector3.up + move.normalized * 0.5f, 35f, 2f, 5f, 0.08f, 0.15f, 0.5f, 0.8f, Turf, 0.2f);
                ParticleKit.Burst(_sparks, 2, foot, Vector3.up + move.normalized * 0.3f, 40f, 3f, 7f, 0.05f, 0.1f, 0.2f, 0.4f, SparkColor(Element(p.Team)));
            }

            // الجري السريع: نفخات غبار من الرجول وخطوط سرعة ورا اللاعب
            float speed = new Vector2(move.x, move.z).magnitude;
            if (speed > SprintSpeed && p.Action == PlayerAction.None)
            {
                _dustTimer[i] -= dt;
                if (_dustTimer[i] <= 0f)
                {
                    _dustTimer[i] = DustInterval;
                    ParticleKit.Burst(_dust, 1, pos + Vector3.up * 0.15f - move.normalized * 0.3f, Vector3.up - move.normalized * 0.5f, 30f, 0.3f, 1f, 0.5f, 0.9f, 0.4f, 0.6f, Fire ? Ash : Dust);
                    ParticleKit.Burst(_streaks, 1, chest + Random.insideUnitSphere * 0.5f - move.normalized * 0.5f, -move, 3f, speed * 0.25f, speed * 0.35f, 0.06f, 0.1f, 0.18f, 0.25f, Color.Lerp(AccentColor(Element(p.Team)), Color.white, 0.3f));
                    if (Element(p.Team) == TeamElement.Fire && Random.value < 0.5f)
                        ParticleKit.Burst(_fire, 1, pos + Vector3.up * 0.3f - move.normalized * 0.4f, Vector3.up, 40f, 0.3f, 1f, 0.25f, 0.45f, 0.2f, 0.35f, new Color(1f, 0.6f, 0.2f));
                }
            }

            _lastAction[i] = p.Action;
            _playerPos[i] = pos;
        }
    }
}
