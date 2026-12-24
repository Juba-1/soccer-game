using Game.Presentation.View.Art;
using Game.Simulation.Config;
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
        // عتبات المؤثرات (م/ث). سرعة الكرة من حالة اللعب، والموقع من الإطار المرسوم.
        private const float StrongShot = 27f;        // تسديدة قوية: نار ووميض
        private const float TrailMinSpeed = 11f;
        private const float BounceMinSpeed = 9f;
        private const float SprintSpeed = 9.5f;      // الجري العادي 7، التيربو 12
        private const float ChestHeight = 1.25f;
        private const float DustInterval = 0.09f;

        private static readonly Color Dust = new Color(0.62f, 0.55f, 0.45f, 0.55f);
        private static readonly Color Ash = new Color(0.28f, 0.22f, 0.22f, 0.6f);
        private static readonly Color Turf = new Color(0.2f, 0.36f, 0.14f, 1f);
        private static readonly Color RockChip = new Color(0.32f, 0.22f, 0.18f, 1f);   // شظايا حجر (ملعب النار بدل العشب)
        private static readonly Color HotWhite = new Color(1f, 0.95f, 0.85f, 1f);
        private static readonly Color FireOrange = new Color(1f, 0.45f, 0.08f, 1f);

        private readonly TeamKit[] _kits;
        private readonly ArenaTheme _theme;
        private readonly MatchView _view;
        private readonly ArenaPostFx _post;
        private readonly Transform _root;
        private readonly float _moatX;
        private readonly int _chargeTicks, _spotTicks;
        private readonly ActionStrokes _strokes;

        private readonly ParticleSystem _glow, _sparks, _rings, _stars, _dust, _streaks, _debris, _fire;
        // على الأرض (مسطحة): موجة صدمة تمشي على الحجر، وشق متوهج مكان الضربة يبرد ويختفي (D-071)
        private readonly ParticleSystem _groundRings, _groundCracks;
        // عناصر الفرق (D-080): شظايا جليد، صقيع على الأرض، ندف ثلج، وألسنة نار
        private readonly ParticleSystem _shards, _frost, _flakes, _flames;
        private readonly CrystalField _crystals;
        private readonly TrailRenderer _trail;
        private readonly Transform _trailAnchor;
        private readonly Gradient _trailPass, _trailFire, _trailWind, _trailKiller, _trailIce;
        // أثر على الأرض تحت التسديدة الخارقة: خط صقيع (الثلج) أو خط محروق (النار)، يبرد ويختفي في أقل من ثانية
        private readonly TrailRenderer _frostStreak, _scorchStreak;
        private readonly Transform _streakAnchor;
        private float _superDistance;
        private int _superStep;
        private Gradient _activeGradient;

        private bool _initialized;
        private Vector3 _ballPos, _ballVel;
        private int _lastKicker = -1;
        private int _lastKind;
        private float _wakeLength, _emberDistance;
        private MatchPhase _lastPhase;
        private PlayerAction[] _lastAction;
        private Vector3[] _playerPos;
        private float[] _dustTimer;

        public VfxDirector(Transform parent, MatchView view, TeamKit[] kits, ArenaTheme theme, ArenaPostFx post, float halfLength, MatchConfig config = null)
        {
            config ??= MatchConfig.CreateDefault();
            _chargeTicks = config.TicksFor(config.Kick.FullChargeTime);
            _spotTicks = config.TicksFor(config.Specials.SpotlightShotWindup);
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
            _strokes = ActionStrokes.Create(_root, _streaks.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            _debris = System("Debris", ParticleKit.MakeMaterial(ParticleShape.Soft, false, 1f, 0.25f), 400, 2.2f);
            _fire = System("Fire", ParticleKit.MakeMaterial(ParticleShape.Soft, true, 2.8f, 0.55f), 800, -0.35f);
            _shards = System("IceShards", ParticleKit.MakeMaterial(ParticleShape.Shard, true, 2.1f), 500, 1.7f);
            _flakes = System("Snowflakes", ParticleKit.MakeMaterial(ParticleShape.Snowflake, true, 1.9f), 300, -0.04f);
            _frost = System("GroundFrost", ParticleKit.MakeMaterial(ParticleShape.Frost, false, 1.25f), 80, 0f);
            _flames = System("Flames", ParticleKit.MakeMaterial(ParticleShape.Flame, true, 1.7f), 400, -0.25f);
            Flat(_frost);
            ParticleKit.FadeOverLife(_shards, 1f, 0.5f, ParticleKit.Frost());
            ParticleKit.FadeOverLife(_flakes, 0.6f, 1.2f, ParticleKit.Frost());
            ParticleKit.FadeOverLife(_frost, 0.55f, 1.1f, ParticleKit.FadeOut(0.45f));
            ParticleKit.FadeOverLife(_flames, 0.7f, 1.1f, FlameColors());
            _crystals = CrystalField.Create(_root);
            _crystals.Shatter = ShatterCrystal;

            _groundRings = System("GroundRings", ParticleKit.MakeMaterial(ParticleShape.Ring, true, 2.0f), 40, 0f);
            _groundCracks = System("GroundCracks", ParticleKit.MakeMaterial(ParticleShape.Crack, true, 2.4f), 40, 0f);
            Flat(_groundRings);
            Flat(_groundCracks);
            ParticleKit.FadeOverLife(_groundRings, 0.2f, 1.5f, ParticleKit.FadeOut(0.05f));
            ParticleKit.FadeOverLife(_groundCracks, 1f, 1.15f, ParticleKit.Heat());
            ParticleKit.FadeOverLife(_glow, 0.6f, 1.6f);
            ParticleKit.FadeOverLife(_sparks, 1f, 0.3f, ParticleKit.FadeOut(0.22f));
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
            _trailKiller = TrailGradient(new Color(0.82f, 1f, 0.7f), new Color(0.1f, 1f, 0.35f, 0f));
            _trailIce = TrailGradient(new Color(1f, 1f, 1f, 1f), new Color(0.3f, 0.75f, 1f, 0f));

            // خط على الأرض (مسطح: وجه الشريط لفوق)
            _streakAnchor = new GameObject("GroundStreak").transform;
            _streakAnchor.SetParent(_root, false);
            _streakAnchor.rotation = Quaternion.Euler(-90f, 0f, 0f);
            _frostStreak = GroundStreak("FrostStreak", ParticleKit.MakeMaterial(ParticleShape.FrostLine, true, 0.7f),
                Gradient3(new Color(0.75f, 0.93f, 1f), 0.75f, new Color(0.42f, 0.75f, 1f), 0.5f, new Color(0.2f, 0.45f, 1f), 0f));
            _scorchStreak = GroundStreak("ScorchStreak", ParticleKit.MakeMaterial(ParticleShape.Streak, true, 2.3f),
                Gradient3(new Color(1f, 0.92f, 0.6f), 1f, new Color(1f, 0.4f, 0.06f), 0.8f, new Color(0.45f, 0.05f, 0.02f), 0f));
        }

        /// <summary>ألسنة النار: برتقالي دافي (مو أبيض: الجمع والتوهج يبيضونها لحالهم) ← أحمر ← يختفي.</summary>
        private static Gradient FlameColors()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.72f, 0.32f), 0f), new GradientColorKey(new Color(1f, 0.4f, 0.08f), 0.4f), new GradientColorKey(new Color(0.5f, 0.07f, 0.02f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        private TrailRenderer GroundStreak(string name, Material material, Gradient colors)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_streakAnchor, false);
            var t = go.AddComponent<TrailRenderer>();
            t.sharedMaterial = material;
            t.alignment = LineAlignment.TransformZ;
            t.textureMode = LineTextureMode.Tile;
            t.time = 0.85f;
            t.minVertexDistance = 0.25f;
            t.widthMultiplier = 1.1f;
            t.widthCurve = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.12f, 1f), new Keyframe(1f, 0.25f));
            t.colorGradient = colors;
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.receiveShadows = false;
            t.emitting = false;
            return t;
        }

        private static Gradient Gradient3(Color a, float aa, Color b, float ba, Color c, float ca)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 0.35f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(aa, 0f), new GradientAlphaKey(ba, 0.35f), new GradientAlphaKey(ca, 1f) });
            return g;
        }

        private ParticleSystem System(string name, Material material, int max, float gravity)
        {
            var ps = ParticleKit.Create(_root, name, material, max);
            var main = ps.main;
            main.gravityModifier = gravity;
            ps.Play();
            return ps;
        }

        private static void Flat(ParticleSystem ps)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }

        /// <summary>صدمة على الأرض: حلقة تمشي على الحجر، وشق حار (أو صقيع للثلج) مكان الضربة (أقوى = أكبر وأطول).</summary>
        private void GroundImpact(Vector3 at, float strength, Color ink, TeamElement element)
        {
            Vector3 g = new Vector3(at.x, 0.03f, at.z);
            // حلقة بلون الضارب (مو أبيض: الأبيض الشفاف يطلع مثل دخان رمادي على الحجر الغامق)
            Color ring = Color.Lerp(ink, HotWhite, 0.15f) * 0.75f;
            ParticleKit.One(_groundRings, g, Mathf.Lerp(2.0f, 5.0f, strength), Mathf.Lerp(0.24f, 0.42f, strength), ring);
            if (element == TeamElement.Ice)
                ParticleKit.One(_frost, g + Vector3.up * 0.01f, Mathf.Lerp(1.8f, 4.2f, strength), Mathf.Lerp(0.7f, 1.3f, strength), FrostTint, default, Random.Range(0f, 360f));
            else if (Fire || strength > 0.6f)
                ParticleKit.One(_groundCracks, g + Vector3.up * 0.01f, Mathf.Lerp(1.6f, 3.8f, strength), Mathf.Lerp(0.7f, 1.6f, strength), Fire ? new Color(1f, 0.62f, 0.25f) : Color.Lerp(ink, HotWhite, 0.3f), default, Random.Range(0f, 360f));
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
        // غبار وشظايا الأرض حسب الملعب: رماد وحجر في النار، ثلج مداس وأردواز في الثلج، تراب وعشب في الكلاسيكي
        private static readonly Color SnowDust = new Color(0.72f, 0.8f, 0.9f, 0.5f);
        private static readonly Color SlateChip = new Color(0.3f, 0.35f, 0.44f, 1f);
        private Color FloorDust => Fire ? Ash : _theme.Kind == ArenaKind.Ice ? SnowDust : Dust;
        private Color FloorChip => Fire ? RockChip : _theme.Kind == ArenaKind.Ice ? SlateChip : Turf;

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
                _lastKind = current.Ball.LastKickKind;
                _trailAnchor.position = ball;
                return;
            }
            float dt = Mathf.Max(deltaTime, 1e-4f);
            bool playing = current.Phase == MatchPhase.Playing;
            bool reset = current.Phase == MatchPhase.Kickoff && _lastPhase != MatchPhase.Kickoff;
            _strokes.BeginFrame(reset);
            if (reset) _crystals.Clear();
            Vector3 vel = playing && !current.Ball.IsCarried
                ? WorldSpace.ToWorld(current.Ball.Velocity, current.Ball.VerticalVelocity) : Vector3.zero;
            if (reset || (ball - _ballPos).sqrMagnitude > 64f) ResetTrail(ball);
            if (playing)
            {
                DetectKick(current, ball, vel);
                DetectSave(current, ball, vel);
                DetectBounce(current, ball, vel);
            }
            int kicker = current.Ball.LastKicker;
            bool shot = current.Ball.LastKickKind == BallState.KickShot || current.Ball.SpecialShot != BallState.SpecialNone;
            UpdateTrail(ball, vel, !current.Ball.IsCarried && current.Phase != MatchPhase.Kickoff, shot,
                kicker >= 0 ? current.Players[kicker].Team : -1, current.Ball.SpecialShot, _lastKicker == kicker);
            DetectGoal(current, ball);
            for (int i = 0; i < n; i++) UpdatePlayer(current, i, dt);
            _crystals.Tick(dt);
            _strokes.EndFrame(dt);

            _ballPos = ball;
            _ballVel = vel;
            _lastPhase = current.Phase;
            _lastKicker = current.Ball.LastKicker;
            _lastKind = current.Ball.LastKickKind;
        }

        private void ResetTrail(Vector3 ball)
        {
            _trail.Clear();
            _frostStreak.Clear();
            _scorchStreak.Clear();
            _wakeLength = _emberDistance = _superDistance = 0f;
            _ballPos = ball;
            _ballVel = Vector3.zero;
        }

        /// <summary>
        /// لقطة مؤثرات مبرمجة (?fxdemo=، FxDemo): نفس كود المؤثرات الحقيقي بس الكرة من سكربت عرض، والمحاكاة واقفة.
        /// kick = لحظة الركلة. عرض فقط: ما يلمس المحاكاة.
        /// </summary>
        public void UpdateScripted(Vector3 ball, Vector3 vel, int kickerTeam, int special, bool kick, bool charging, float charge, float dt)
        {
            if (!_initialized) { _initialized = true; _ballPos = ball; _trailAnchor.position = ball; _lastKicker = -1; }
            _strokes.BeginFrame(false);
            if (kick)
            {
                ResetTrail(ball);
                KickFx(ball, vel, kickerTeam, true, special);
            }
            if (charging)
            {
                Color ink = AccentColor(Element(kickerTeam));
                _strokes.Charge(ball, charge, Color.Lerp(ink, HotWhite, charge * 0.4f), true);
            }
            UpdateTrail(ball, vel, !charging, true, kickerTeam, special, !kick);
            _crystals.Tick(Mathf.Max(dt, 1e-4f));
            _strokes.EndFrame(Mathf.Max(dt, 1e-4f));
            _ballPos = ball;
            _ballVel = vel;
        }

        private Color TeamColor(int team) => _kits[team % _kits.Length].Primary;
        private TeamElement Element(int team) => _kits[team % _kits.Length].Element;

        // ألوان عنصر الفريق: النار برتقالي وجمر، والريح (صقور الصحراء) رمل ذهبي وهوا أزرق فاتح،
        // والثلج (D-080) أبيض جليدي وأزرق ثلجي مثل رسومات علي (بلورات وندف ثلج بدل الجمر)
        private static readonly Color Sand = new Color(1f, 0.8f, 0.42f, 1f);
        private static readonly Color WindBlue = new Color(0.55f, 0.85f, 1f, 1f);
        private static readonly Color KillerGreen = new Color(0.32f, 1f, 0.52f);
        private static readonly Color IceWhite = new Color(0.86f, 0.97f, 1f, 1f);
        private static readonly Color IceBlue = new Color(0.42f, 0.8f, 1f, 1f);
        private static readonly Color Mist = new Color(0.8f, 0.92f, 1f, 0.42f);
        private static readonly Color FrostTint = new Color(0.86f, 0.95f, 1f, 0.8f);
        private static Color SparkColor(TeamElement e) => e == TeamElement.Fire ? FireOrange : e == TeamElement.Ice ? IceWhite : Sand;
        private static Color AccentColor(TeamElement e) => e == TeamElement.Fire ? new Color(1f, 0.55f, 0.15f) : e == TeamElement.Ice ? IceBlue : WindBlue;
        private static ActionStrokes.WakeStyle WakeOf(TeamElement e) =>
            e == TeamElement.Wind ? ActionStrokes.WakeStyle.Wind : e == TeamElement.Ice ? ActionStrokes.WakeStyle.Ice : ActionStrokes.WakeStyle.Fire;
        /// <summary>القاتلة: الريح تبقى خضرا (العلامة القديمة). النار والثلج بألوان عنصرهم أقوى، والكرة نفسها تبقى خضرا (MatchView).</summary>
        private static Color ShotInk(TeamElement e, bool killer) =>
            killer && e == TeamElement.Wind ? KillerGreen : killer ? Color.Lerp(AccentColor(e), HotWhite, 0.25f) : AccentColor(e);

        // ---------- الكرة ----------

        private void DetectKick(MatchState s, Vector3 ball, Vector3 vel)
        {
            // Possession clears LastKicker. The release edge survives hit-stop and
            // interpolation, unlike speed jumps when the ball starts moving again.
            if (s.Ball.IsCarried || s.Ball.LastKicker < 0 || s.Ball.LastKicker == _lastKicker) return;
            _wakeLength = _emberDistance = _superDistance = 0f;
            _trail.Clear();
            bool shot = s.Ball.LastKickKind == BallState.KickShot;
            KickFx(ball, vel, s.Players[s.Ball.LastKicker].Team, shot, s.Ball.SpecialShot);
        }

        /// <summary>مؤثرات لحظة الركلة (من المباراة أو من لقطة FxDemo).</summary>
        private void KickFx(Vector3 ball, Vector3 vel, int kickerTeam, bool shot, int specialShot)
        {
            float speed = vel.magnitude;
            Vector3 dir = vel.sqrMagnitude > 0.01f ? vel.normalized : Vector3.forward;
            Color team = TeamColor(kickerTeam);
            var element = Element(kickerTeam);
            bool special = specialShot != BallState.SpecialNone;
            bool killer = specialShot == BallState.SpecialKiller;

            if (!shot && !special)
            {
                // تمريرة: نفخة صغيرة وحلقة خفيفة، ما تزحم الشاشة
                ParticleKit.One(_rings, ball, 1.2f, 0.25f, new Color(1f, 1f, 1f, 0.5f));
                ParticleKit.Burst(_dust, 4, ball, -dir + Vector3.up, 50f, 0.5f, 1.5f, 0.4f, 0.7f, 0.4f, 0.7f, FloorDust);
                return;
            }

            // تسديدة: وميض في نقطة اللمسة، حلقة صدمة، شرار باتجاه الكرة، وغبار من الأرض
            float power = Mathf.InverseLerp(20f, 36f, speed);
            Color ink = ShotInk(element, killer);
            _strokes.StartCue(ActionStrokes.Cue.Strike, ball, dir, ink, special ? 2.2f : 0.95f + power * 0.65f, 0.24f);
            ParticleKit.One(_stars, ball, Mathf.Lerp(2.2f, 3.6f, power), 0.16f, HotWhite);
            ParticleKit.One(_glow, ball, Mathf.Lerp(1.8f, 3.2f, power), 0.19f, Color.Lerp(ink, HotWhite, 0.25f) * 0.8f);
            ParticleKit.Burst(_sparks, N((int)Mathf.Lerp(14, 30, power)), ball, dir, 28f, speed * 0.35f, speed * 0.7f, 0.08f, 0.16f, 0.25f, 0.5f,
                SparkColor(element));
            if (element == TeamElement.Wind && !killer)
            {
                // الريح: حلقة هوا ثانية أوسع، وخطوط ريح حوالين الكرة
                ParticleKit.One(_rings, ball, Mathf.Lerp(3f, 4.5f, power), 0.4f, new Color(WindBlue.r, WindBlue.g, WindBlue.b, 0.7f));
                ParticleKit.Burst(_streaks, N(8), ball, dir, 35f, speed * 0.4f, speed * 0.7f, 0.08f, 0.14f, 0.2f, 0.35f, WindBlue, 0.4f);
            }
            else if (element == TeamElement.Ice)
            {
                // الثلج: شظايا جليد تتطاير مع الكرة، ندف ثلج تلمع، ونفخة برد حوالين الرجل
                ParticleKit.Burst(_shards, N(special ? 18 : 9), ball, dir + Vector3.up * 0.3f, 50f, speed * 0.15f, speed * 0.35f, 0.14f, 0.3f, 0.3f, 0.55f, IceWhite, 0.2f);
                ParticleKit.Burst(_flakes, N(special ? 12 : 6), ball, Vector3.up, 80f, 0.6f, 2.2f, 0.22f, 0.42f, 0.6f, 1.1f, IceWhite, 0.5f);
                ParticleKit.Burst(_dust, N(special ? 8 : 4), ball, -dir + Vector3.up * 0.4f, 70f, 0.6f, 1.8f, 0.9f, 1.5f, 0.5f, 0.9f, Mist, 0.3f);
                ParticleKit.One(_rings, ball, Mathf.Lerp(2.6f, 4f, power), 0.32f, new Color(IceWhite.r, IceWhite.g, IceWhite.b, 0.75f));
                if (special) IceBurst(ball, dir);
            }
            else if (element == TeamElement.Fire && (special || speed > StrongShot))
            {
                // النار: وميض حرارة، ألسنة نار حوالين نقطة الركلة، وجمر يطلع
                ParticleKit.One(_glow, ball, special ? 4.4f : 3f, 0.24f, new Color(1f, 0.5f, 0.12f) * 0.9f);
                ParticleKit.Burst(_flames, N(special ? 10 : 5), new Vector3(ball.x, 0.15f, ball.z), Vector3.up - dir * 0.3f, 40f, 1f, 3f, 0.7f, 1.3f, 0.3f, 0.5f, Color.white, 0.5f, 30f);
                ParticleKit.Burst(_fire, N(special ? 16 : 8), ball, Vector3.up, 60f, 2f, 5f, 0.08f, 0.16f, 0.5f, 0.9f, new Color(1f, 0.7f, 0.3f), 0.4f);
            }
            ParticleKit.Burst(_dust, N(8), new Vector3(ball.x, 0.1f, ball.z), Vector3.up - dir * 0.5f, 60f, 1f, 3f, 0.6f, 1.1f, 0.5f, 0.9f, FloorDust, 0.3f);
            ParticleKit.Burst(_debris, N(special ? 14 : 6), new Vector3(ball.x, 0.05f, ball.z), Vector3.up, 45f, 2f, special ? 8f : 5f, 0.08f, 0.18f, 0.6f, 1f, FloorChip, 0.4f);
            if (ball.y < 1.2f) GroundImpact(ball, special ? 1f : power * 0.7f, ink, element);
            if (speed > StrongShot || special)
            {
                if (GameSession.Shake) _post?.Flash(element == TeamElement.Ice ? IceWhite : ink, special ? 0.23f : 0.13f);
                if (special && GameSession.Shake) _post?.Impact();
                ParticleKit.Burst(_streaks, N(10), ball, dir, 8f, speed * 0.6f, speed * 0.9f, 0.12f, 0.2f, 0.18f, 0.3f, Color.Lerp(team, Color.white, 0.6f), 0.6f);
            }
        }

        /// <summary>الثلج، لحظة الضربة الخارقة: مروحة بلورات تنفجر من الأرض ورا الكرة (عكس اتجاهها).</summary>
        private void IceBurst(Vector3 ball, Vector3 dir)
        {
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            flat = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.right;
            Vector3 side = Vector3.Cross(flat, Vector3.up);
            int count = DeviceTier.Low ? 3 : 6;
            for (int k = 0; k < count; k++)
            {
                float a = Mathf.Lerp(-1.1f, 1.1f, k / (float)(count - 1));
                Vector3 outward = (-flat * Mathf.Cos(a) + side * Mathf.Sin(a)).normalized;
                Vector3 g = new Vector3(ball.x, 0f, ball.z) + outward * Random.Range(0.45f, 0.8f);
                _crystals.Spawn(g, outward * 0.75f, Random.Range(0.8f, 1.25f), Random.Range(0.35f, 0.5f), k * 0.012f, Random.Range(0.32f, 0.45f));
            }
        }

        /// <summary>بلورة تتكسر: شظايا صغيرة تطير وتنزل، ونفخة برد، ولمعة.</summary>
        private void ShatterCrystal(Vector3 at, float height)
        {
            ParticleKit.Burst(_shards, N(Mathf.RoundToInt(Mathf.Lerp(3f, 7f, height / 1.6f))), at, Vector3.up, 75f, 1.8f, 4.6f, 0.1f, 0.24f, 0.32f, 0.55f, IceWhite, height * 0.3f);
            if (Random.value < 0.5f) ParticleKit.Burst(_dust, 1, new Vector3(at.x, 0.3f, at.z), Vector3.up, 30f, 0.3f, 0.8f, 0.9f, 1.4f, 0.4f, 0.7f, Mist, 0.2f);
            if (Random.value < 0.35f) ParticleKit.Burst(_flakes, 1, at, Vector3.up, 60f, 0.4f, 1f, 0.2f, 0.32f, 0.5f, 0.8f, IceWhite, 0.3f);
        }

        private void DetectSave(MatchState s, Vector3 ball, Vector3 vel)
        {
            // A catch grants possession. A parry clears the shot and reverses its
            // longitudinal velocity. A wall rebound retains LastKicker.
            if (_lastKind != BallState.KickShot || _lastKicker < 0 || s.Ball.LastKicker >= 0) return;
            for (int i = 0; i < s.Players.Length; i++)
            {
                var keeper = s.Players[i];
                if (!keeper.IsGoalkeeper || keeper.Team == s.Players[_lastKicker].Team) continue;
                bool caught = s.Ball.CarrierIndex == i;
                if (!caught && (s.Ball.IsCarried || vel.x * _ballVel.x >= 0f)) continue;
                Vector3 outward = -_ballVel.normalized;
                Color ink = AccentColor(Element(keeper.Team));
                _strokes.StartCue(ActionStrokes.Cue.Block, ball, outward, ink, caught ? 1.05f : 1.7f, 0.28f);
                ParticleKit.Burst(_sparks, N(caught ? 6 : 15), ball, outward, 65f, 3f, 9f,
                    0.07f, 0.14f, 0.18f, 0.35f, ink);
                _trail.Clear();
                break;
            }
        }

        private void DetectBounce(MatchState s, Vector3 ball, Vector3 vel)
        {
            if (s.Ball.IsCarried || s.Ball.LastKicker != _lastKicker) return;
            float prev = _ballVel.magnitude;
            if (prev < BounceMinSpeed || vel.sqrMagnitude < 1f) return;
            float turn = Vector3.Dot(_ballVel.normalized, vel.normalized);
            if (turn > 0.2f) return;   // ما غيرت اتجاهها بقوة = مو ارتداد
            _wakeLength = _emberDistance = 0f;
            // ارتداد من جدار أو قائم: شرار صغير
            ParticleKit.One(_stars, ball, 1.3f, 0.1f, HotWhite);
            ParticleKit.Burst(_sparks, N(10), ball, vel, 60f, 3f, 8f, 0.06f, 0.12f, 0.2f, 0.4f, Fire ? FireOrange : new Color(1f, 0.95f, 0.8f));
        }

        private void UpdateTrail(Vector3 ball, Vector3 vel, bool free, bool shot, int kickerTeam, int specialShot, bool sameKicker)
        {
            _trailAnchor.position = ball;
            _streakAnchor.position = new Vector3(ball.x, 0.025f, ball.z);
            float speed = vel.magnitude;
            bool on = free && speed > TrailMinSpeed;
            if (on != _trail.emitting)
            {
                if (on) _trail.Clear();
                _trail.emitting = on;
            }
            var element = kickerTeam >= 0 ? Element(kickerTeam) : TeamElement.Fire;
            bool killer = specialShot == BallState.SpecialKiller;
            bool special = specialShot != BallState.SpecialNone;
            bool hot = on && shot && (speed > StrongShot || special);
            // الخط الأرضي: الثلج صقيع والنار محروق، للتسديدة القوية والخارقة بس، والكرة قريبة من الأرض
            bool streak = hot && ball.y < 3f && element != TeamElement.Wind && GameSession.Has(VisualFx.Particles);   // مفتاح الجزيئات (D-078)
            SetStreak(_frostStreak, streak && element == TeamElement.Ice, special);
            SetStreak(_scorchStreak, streak && element == TeamElement.Fire, special);
            if (!on)
            {
                _wakeLength = _emberDistance = _superDistance = 0f;
                return;
            }
            var gradient = !shot ? _trailPass
                : killer && element == TeamElement.Wind ? _trailKiller
                : element == TeamElement.Fire ? _trailFire : element == TeamElement.Ice ? _trailIce : _trailWind;
            if (_activeGradient != gradient)
            {
                _activeGradient = gradient;
                _trail.colorGradient = gradient;
            }
            _trail.widthMultiplier = shot ? Mathf.Lerp(0.3f, 0.55f, Mathf.InverseLerp(20f, 36f, speed)) : 0.2f;
            if (hot)
            {
                float distance = Vector3.Distance(_ballPos, ball);
                bool headingChanged = sameKicker && _ballVel.sqrMagnitude > 1f &&
                                      Vector3.Dot(_ballVel.normalized, vel.normalized) < 0.94f;
                if (headingChanged) _wakeLength = _emberDistance = _superDistance = 0f;
                else _wakeLength = Mathf.Min(_wakeLength + distance, killer ? 3.8f : 2.9f);
                Color ink = ShotInk(element, killer);
                _strokes.Wake(ball, vel, ink, WakeOf(element), _wakeLength);

                // Fixed spacing, including fractional distance carried between frames.
                // Hit-stop and high refresh rates must not multiply the emission rate.
                if (distance < 0.0001f || headingChanged) return;
                float spacing = DeviceTier.Low ? 0.94f : 0.52f;
                float first = spacing - _emberDistance;
                _emberDistance = (_emberDistance + distance) % spacing;
                for (float d = first; d <= distance; d += spacing)
                {
                    Vector3 p = Vector3.Lerp(_ballPos, ball, d / distance);
                    if (killer && element == TeamElement.Wind)
                        ParticleKit.Burst(_streaks, 2, p, -vel, 20f, 4f, 9f, 0.08f, 0.14f, 0.18f, 0.3f, KillerGreen, 0.28f);
                    else if (element == TeamElement.Fire)
                        ParticleKit.Burst(_fire, 1, p, Vector3.up, 80f, 0.3f, 1.4f, 0.3f, 0.52f, 0.18f, 0.32f, new Color(1f, 0.7f, 0.3f), 0.15f);
                    else if (element == TeamElement.Ice)
                        ParticleKit.Burst(_shards, 1, p, -vel + Vector3.up * 2f, 40f, 1f, 3f, 0.1f, 0.2f, 0.25f, 0.4f, IceWhite, 0.15f);
                    else
                    {
                        ParticleKit.Burst(_glow, 1, p, Vector3.up, 90f, 0.5f, 1.5f, 0.3f, 0.55f, 0.25f, 0.4f, Sand * 0.8f, 0.2f);
                        ParticleKit.Burst(_streaks, 1, p, -vel, 15f, 4f, 8f, 0.06f, 0.1f, 0.15f, 0.25f, WindBlue, 0.4f);
                    }
                }
                if (element == TeamElement.Ice || element == TeamElement.Fire) SuperTrail(ball, vel, distance, element, special, killer);
            }
        }

        private static void SetStreak(TrailRenderer t, bool on, bool special)
        {
            if (on != t.emitting)
            {
                if (on) t.Clear();
                t.emitting = on;
            }
            if (on) t.widthMultiplier = special ? 0.95f : 0.6f;
        }

        /// <summary>
        /// أثر الضربة على الأرض ورا الكرة (طلب علي، D-080): الثلج = خط بلورات جليد تطلع وتتكسر، النار = ألسنة نار وجمر
        /// وشقوق حارة. التسديدة الخارقة: الخط كامل. القوية العادية: أخف وأصغر. كله يختفي في أقل من ثانية.
        /// المسافة بين كل دفعة ثابتة بالمتر (مو بالإطار)، فسرعة الجهاز ووقف الاصطدام ما يغيرون الكمية.
        /// </summary>
        private void SuperTrail(Vector3 ball, Vector3 vel, float distance, TeamElement element, bool special, bool killer)
        {
            float height = ball.y;
            float tall = 1f - Mathf.Clamp01((height - 1.2f) / 2.8f);   // الكرة عالية: البلورات أصغر، وفوق 4 م ما فيه
            if (tall <= 0.05f) { _superDistance = 0f; return; }
            bool low = DeviceTier.Low;
            float spacing = element == TeamElement.Ice
                ? (special ? (low ? 1.3f : 0.72f) : (low ? 2.6f : 1.45f))
                : (special ? (low ? 1.3f : 0.82f) : (low ? 2.4f : 1.5f));
            float first = spacing - _superDistance;
            _superDistance = (_superDistance + distance) % spacing;
            if (first > distance) return;
            Vector3 dir = new Vector3(vel.x, 0f, vel.z);
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.right;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            float size = (special ? 1f : 0.55f) * (killer ? 1.18f : 1f) * tall;
            for (float d = first; d <= distance; d += spacing)
            {
                Vector3 p = Vector3.Lerp(_ballPos, ball, d / distance);
                Vector3 g = new Vector3(p.x, 0f, p.z) - dir * 0.35f;
                float k = (_superStep++ & 1) == 0 ? 1f : -1f;
                if (element == TeamElement.Ice)
                {
                    // بلورة كبيرة على جنب، وصغار على الجنب الثاني، كلها مايلة لبرا ولورا (كأن الكرة شقت الأرض)
                    Vector3 main = g + side * (k * Random.Range(0.25f, 0.5f)) - dir * Random.Range(0f, 0.25f);
                    _crystals.Spawn(main, side * (k * 0.5f) - dir * 0.35f, Random.Range(1.05f, 1.6f) * size, Random.Range(0.5f, 0.72f) * Mathf.Sqrt(size), 0f, Random.Range(0.36f, 0.5f));
                    int smalls = special ? (low ? 1 : 2) : (low ? 0 : 1);
                    for (int j = 0; j < smalls; j++)
                    {
                        Vector3 sp = g - side * (k * Random.Range(0.15f, 0.55f)) + dir * Random.Range(-0.3f, 0.2f);
                        _crystals.Spawn(sp, -side * (k * 0.6f) - dir * 0.2f, Random.Range(0.45f, 0.85f) * size, Random.Range(0.32f, 0.46f) * Mathf.Sqrt(size), 0.02f + j * 0.02f, Random.Range(0.3f, 0.45f));
                    }
                    if (special || (_superStep & 1) == 0)
                        ParticleKit.One(_frost, g + Vector3.up * 0.02f, Random.Range(1.6f, 2.4f) * Mathf.Sqrt(size), Random.Range(0.75f, 0.95f), FrostTint, default, Random.Range(0f, 360f));
                    if ((_superStep % 3) == 0)
                        ParticleKit.Burst(_dust, 1, g + Vector3.up * 0.3f, Vector3.up, 40f, 0.3f, 1f, 1f, 1.6f, 0.5f, 0.8f, Mist, 0.3f);
                    if ((_superStep % 2) == 0)
                        ParticleKit.Burst(_flakes, 1, g + Vector3.up * 0.8f, Vector3.up, 70f, 0.3f, 1.2f, 0.18f, 0.32f, 0.5f, 0.9f, IceWhite, 0.4f);
                }
                else
                {
                    // ألسنة نار من الأرض على الجنبين، جمر يطلع، وشق حار يبرد
                    // لسان كبير على جنب وصغير على الجنب الثاني (ارتفاعات مختلفة = نار حية، مو جدار)
                    ParticleKit.Burst(_flames, 1, g + side * (k * 0.28f) + Vector3.up * 0.1f, Vector3.up, 12f, 0.6f, 2f,
                        1.1f * size, 1.9f * size, 0.32f, 0.55f, Color.white, 0.2f, 24f);
                    if (!low) ParticleKit.Burst(_flames, 1, g - side * (k * 0.22f) + Vector3.up * 0.1f, Vector3.up, 12f, 0.4f, 1.4f,
                        0.6f * size, 1.0f * size, 0.25f, 0.42f, Color.white, 0.2f, 24f);
                    ParticleKit.Burst(_fire, low ? 1 : 3, g + Vector3.up * 0.2f, Vector3.up, 35f, 1.5f, 4f, 0.07f, 0.14f, 0.5f, 0.9f, new Color(1f, 0.72f, 0.32f), 0.35f);
                    if ((_superStep % 3) == 0)
                        ParticleKit.One(_groundCracks, g + Vector3.up * 0.02f, Random.Range(2.2f, 3f) * Mathf.Sqrt(size), Random.Range(0.75f, 0.95f), new Color(1f, 0.6f, 0.22f), default, Random.Range(0f, 360f));
                    if ((_superStep % 3) == 0)
                        ParticleKit.One(_glow, g + Vector3.up * 0.4f, 2.2f * size, 0.3f, new Color(1f, 0.45f, 0.1f) * 0.6f);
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
            // انفجار: أشرطة صاعدة، وميض، شرار بكل اتجاه، وجمر نازل
            var element = Element(scoringTeam);
            _strokes.StartCue(ActionStrokes.Cue.Goal, ball, -Mathf.Sign(ball.x) * Vector3.right,
                Color.Lerp(team, AccentColor(element), 0.55f), 5.8f, 1.35f);
            ParticleKit.One(_stars, ball, 5.8f, 0.2f, HotWhite);
            ParticleKit.One(_glow, ball, 6.5f, 0.38f, Color.Lerp(team, HotWhite, 0.35f));
            ParticleKit.One(_rings, ball, 6f, 0.45f, Color.Lerp(team, Color.white, 0.3f));
            ParticleKit.One(_groundRings, new Vector3(ball.x, 0.04f, ball.z), 12f, 0.6f, Color.Lerp(team, HotWhite, 0.2f) * 0.8f);
            if (GameSession.Shake) _post?.Impact();
            ParticleKit.Burst(_sparks, N(140), ball, Vector3.up, 100f, 6f, 20f, 0.1f, 0.22f, 0.6f, 1.4f, SparkColor(element), 0.5f);
            if (element == TeamElement.Fire)
            {
                ParticleKit.Burst(_fire, N(90), ball, Vector3.up, 70f, 2f, 7f, 1f, 2.2f, 0.6f, 1.1f, new Color(1f, 0.55f, 0.15f), 1f);
                if (Fire) Geysers(ball);
            }
            else if (element == TeamElement.Ice)
            {
                // الثلج: تاج بلورات كبيرة يطلع من الأرض حوالين الكرة، ندف وشظايا، وصقيع كبير وضباب بارد
                Vector3 g = new Vector3(ball.x, 0f, ball.z);
                int count = DeviceTier.Low ? 6 : 12;
                for (int k = 0; k < count; k++)
                {
                    float a = k / (float)count * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                    Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    _crystals.Spawn(g + outward * Random.Range(0.8f, 1.5f), outward * 0.55f, Random.Range(1.3f, 2.2f), Random.Range(0.5f, 0.75f), k * 0.01f, Random.Range(0.55f, 0.75f));
                }
                ParticleKit.One(_frost, g + Vector3.up * 0.03f, 7f, 1.4f, FrostTint, default, Random.Range(0f, 360f));
                ParticleKit.Burst(_shards, N(50), ball, Vector3.up, 85f, 5f, 14f, 0.18f, 0.36f, 0.6f, 1.1f, IceWhite, 0.8f);
                ParticleKit.Burst(_flakes, N(45), ball + Vector3.up, Vector3.up, 90f, 1f, 5f, 0.25f, 0.5f, 1f, 1.8f, IceWhite, 1.5f);
                ParticleKit.Burst(_dust, N(30), new Vector3(ball.x, 0.4f, ball.z), Vector3.up, 88f, 4f, 9f, 1.2f, 2.2f, 0.8f, 1.3f, Mist, 0.8f);
                ParticleKit.One(_rings, ball, 12f, 0.75f, new Color(IceWhite.r, IceWhite.g, IceWhite.b, 0.65f));
            }
            else
            {
                // عاصفة رمل: حلقة رمل تنتشر على الأرض، وريح تلف لفوق
                ParticleKit.Burst(_dust, N(70), new Vector3(ball.x, 0.4f, ball.z), Vector3.up, 88f, 8f, 16f, 1.2f, 2.4f, 0.8f, 1.4f, new Color(0.95f, 0.78f, 0.45f, 0.7f), 0.8f);
                ParticleKit.Burst(_streaks, N(50), ball, Vector3.up, 60f, 8f, 18f, 0.1f, 0.18f, 0.5f, 0.9f, WindBlue, 1f);
                ParticleKit.One(_rings, ball, 13f, 0.8f, new Color(WindBlue.r, WindBlue.g, WindBlue.b, 0.6f));
            }
            if (GameSession.Shake) _post?.Flash(Color.Lerp(team, Color.white, 0.5f), 0.3f);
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
            if (s.Phase != MatchPhase.Playing)
            {
                _lastAction[i] = p.Action;
                _playerPos[i] = pos;
                _dustTimer[i] = 0f;
                return;
            }

            Color ink = AccentColor(Element(p.Team));
            Vector3 facing = WorldSpace.Direction(p.Facing);
            bool spot = p.Action == PlayerAction.SpotlightWindup;
            if ((spot || p.Action == PlayerAction.ShotWindup) && s.Ball.CarrierIndex == i)
            {
                float progress = Mathf.Clamp01((s.Tick - p.ActionStartTick) / (float)(spot ? _spotTicks : _chargeTicks));
                _strokes.Charge(_view.BallPosition, progress, Color.Lerp(ink, HotWhite, progress * 0.4f), spot);
            }

            if (p.Action != before)
            {
                switch (p.Action)
                {
                    case PlayerAction.KnockedDown:
                        // انطاح: ضوء موضعي وشرار بلون الفريق الخصم
                        Color hitter = TeamColor(1 - p.Team);
                        ParticleKit.One(_stars, chest, 3.2f, 0.14f, HotWhite);
                        ParticleKit.One(_glow, chest, 3.5f, 0.22f, Color.Lerp(hitter, HotWhite, 0.4f));
                        ParticleKit.One(_rings, chest, 2.6f, 0.28f, Color.Lerp(hitter, Color.white, 0.5f));
                        ParticleKit.Burst(_sparks, N(26), chest, move.sqrMagnitude > 0.1f ? move : Vector3.up, 75f, 4f, 11f, 0.07f, 0.15f, 0.25f, 0.55f, SparkColor(Element(1 - p.Team)));
                        _strokes.StartCue(ActionStrokes.Cue.Block, chest, -move, AccentColor(Element(1 - p.Team)), 1.8f, 0.28f);
                        ParticleKit.Burst(_dust, N(10), pos + Vector3.up * 0.2f, Vector3.up, 80f, 1f, 3f, 0.7f, 1.2f, 0.6f, 1f, FloorDust, 0.5f);
                        GroundImpact(pos, 0.75f, AccentColor(Element(1 - p.Team)), Element(1 - p.Team));
                        if (Element(1 - p.Team) == TeamElement.Ice)
                            ParticleKit.Burst(_shards, N(12), chest, Vector3.up + (move.sqrMagnitude > 0.1f ? move.normalized : Vector3.zero), 70f, 3f, 8f, 0.12f, 0.26f, 0.35f, 0.6f, IceWhite, 0.3f);
                        ParticleKit.Burst(_debris, N(8), pos + Vector3.up * 0.1f, Vector3.up, 55f, 2f, 6f, 0.08f, 0.16f, 0.5f, 0.9f, FloorChip, 0.4f);
                        break;
                    case PlayerAction.Slide:
                        _dustTimer[i] = 0f;
                        ParticleKit.One(_rings, pos + Vector3.up * 0.3f, 2f, 0.25f, new Color(team.r, team.g, team.b, 0.7f));
                        break;
                    case PlayerAction.Hit:
                        _strokes.StartCue(ActionStrokes.Cue.Sweep, chest, facing, ink, 1.2f, 0.2f);
                        ParticleKit.Burst(_streaks, 5, chest, facing, 12f, 10f, 14f, 0.1f, 0.16f, 0.12f, 0.2f, Color.Lerp(team, Color.white, 0.5f), 0.3f);
                        break;
                    case PlayerAction.GkDive:
                        ParticleKit.Burst(_dust, N(6), pos + Vector3.up * 0.15f, Vector3.up, 65f, 1f, 3f, 0.4f, 0.85f, 0.25f, 0.46f, FloorDust);
                        break;
                    case PlayerAction.Dodge:
                    case PlayerAction.Deke:
                    case PlayerAction.Protect:
                        _strokes.StartCue(ActionStrokes.Cue.Sweep, pos + Vector3.up * 0.58f, facing, Color.Lerp(ink, Color.white, 0.4f), 1.08f, 0.28f);
                        break;
                }
            }

            // الزحلقة: تراب وعشب يطيرون قدامها، وشرار في ملعب النار
            bool sliding = p.Action == PlayerAction.Slide && move.sqrMagnitude > 4f;
            if (sliding)
            {
                _strokes.Rush(pos, move.normalized, ink, true);
                _dustTimer[i] -= dt;
            }
            if (sliding && _dustTimer[i] <= 0f)
            {
                _dustTimer[i] += DeviceTier.Low ? 0.067f : 0.034f;
                _dustTimer[i] = Mathf.Max(0f, _dustTimer[i]);
                Vector3 foot = pos + move.normalized * 0.6f + Vector3.up * 0.1f;
                ParticleKit.Burst(_dust, 2, foot, Vector3.up - move.normalized * 0.4f, 40f, 1f, 2.5f, 0.6f, 1f, 0.5f, 0.8f, FloorDust, 0.2f);
                ParticleKit.Burst(_debris, 2, foot, Vector3.up + move.normalized * 0.5f, 35f, 2f, 5f, 0.08f, 0.15f, 0.5f, 0.8f, FloorChip, 0.2f);
                ParticleKit.Burst(_sparks, 2, foot, Vector3.up + move.normalized * 0.3f, 40f, 3f, 7f, 0.05f, 0.1f, 0.2f, 0.4f, SparkColor(Element(p.Team)));
                if (Element(p.Team) == TeamElement.Ice && Random.value < 0.3f)
                    ParticleKit.One(_frost, new Vector3(pos.x, 0.03f, pos.z), Random.Range(1.1f, 1.6f), 0.7f, FrostTint, default, Random.Range(0f, 360f));
            }

            // الجري السريع: نفخات غبار من الرجول وخطوط سرعة ورا اللاعب
            float speed = new Vector2(move.x, move.z).magnitude;
            if (speed > SprintSpeed && p.Action == PlayerAction.None)
            {
                if (p.Powered || !DeviceTier.Low) _strokes.Rush(pos, move.normalized, ink * (p.Powered ? 0.9f : 0.65f), false);
                _dustTimer[i] -= dt;
                if (_dustTimer[i] <= 0f)
                {
                    _dustTimer[i] = Mathf.Max(0f, _dustTimer[i] + DustInterval);
                    ParticleKit.Burst(_dust, 1, pos + Vector3.up * 0.15f - move.normalized * 0.3f, Vector3.up - move.normalized * 0.5f, 30f, 0.3f, 1f, 0.5f, 0.9f, 0.4f, 0.6f, FloorDust);
                    ParticleKit.Burst(_streaks, 1, chest + Random.insideUnitSphere * 0.5f - move.normalized * 0.5f, -move, 3f, speed * 0.25f, speed * 0.35f, 0.06f, 0.1f, 0.18f, 0.25f, Color.Lerp(AccentColor(Element(p.Team)), Color.white, 0.3f));
                    if (Element(p.Team) == TeamElement.Fire && Random.value < 0.5f)
                        ParticleKit.Burst(_fire, 1, pos + Vector3.up * 0.3f - move.normalized * 0.4f, Vector3.up, 40f, 0.3f, 1f, 0.25f, 0.45f, 0.2f, 0.35f, new Color(1f, 0.6f, 0.2f));
                    else if (Element(p.Team) == TeamElement.Ice && Random.value < 0.5f)
                        ParticleKit.Burst(Random.value < 0.5f ? _flakes : _shards, 1, pos + Vector3.up * 0.4f - move.normalized * 0.4f, Vector3.up, 40f, 0.3f, 1f, 0.14f, 0.24f, 0.3f, 0.5f, IceWhite);
                }
            }

            _lastAction[i] = p.Action;
            _playerPos[i] = pos;
        }
    }
}
