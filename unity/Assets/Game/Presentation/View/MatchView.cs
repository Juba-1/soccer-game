using Game.Presentation.View.Art;
using Game.Simulation.Config;
using Game.Simulation.State;
using Game.Simulation.Systems;
using UnityEngine;

namespace Game.Presentation.View
{
    /// <summary>
    /// يرسم المباراة: الملعب (StadiumBuilder)، اللاعبين بشخصيات حقيقية (PlayerAvatar)، الكرة، والضربات الخاصة.
    /// يقرأ الحالة فقط ويرسمها بين خطوتين (Interpolation) عشان النعومة على أي عدد إطارات.
    /// المحاكاة ما تعرف عن أي شي هنا.
    /// </summary>
    public sealed class MatchView
    {
        // طول اللاعب = 0.062 من عرض الملعب في الأصلية (2.2 م على عرض 36)، مقاس (mechanics-book §2، D-053)
        private const float PlayerHeight = 2.2f;
        /// <summary>الكرة ترتسم أكبر من حجمها في المحاكاة عشان تنقرأ من الكاميرا البعيدة (عرض فقط).</summary>
        private const float BallVisualScale = 2.2f;
        private const float KillerBeamHeight = 7f;
        private const float SpotBeamHeight = 9f;

        private static readonly Color[] ControllerColors = { new Color(1f, 0.92f, 0.25f), new Color(0.35f, 0.95f, 1f) };
        private static readonly Color KillerColor = new Color(0.3f, 1f, 0.4f);
        private static readonly Color ShadowColor = new Color(0.012f, 0.008f, 0.04f, 0.5f);
        // ظل التلامس في شيدر الأرضية (_Casters): 8 لاعبين + الكرة، بنفس حجم المصفوفة في Pitch.shader
        private const int CasterSlots = 10;
        private static readonly int CastersId = Shader.PropertyToID("_Casters");
        private readonly Vector4[] _casters = new Vector4[CasterSlots];
        private readonly Vector2 _shadowLean;

        private readonly Transform _root;
        private readonly MatchConfig _config;
        private readonly TeamKit[] _kits;
        private readonly PlayerAvatar[] _avatars;
        private readonly Transform[] _fallbacks;
        private readonly Transform[] _shadows;
        private readonly Transform[] _powerAuras;
        private readonly Transform _ball;
        private readonly Transform _ballShadow;
        private readonly Material _ballMaterial;
        private readonly float _ballRadius;
        private readonly Transform[] _controlMarkers;
        private readonly Transform _spotlight;
        private readonly Transform _spotBeam;
        private readonly Transform _spotEmblem;
        private readonly Material _spotMaterial;
        private readonly Material _spotBeamMaterial;
        private readonly Transform _killerCircle;
        private readonly Transform _killerBeam;
        private readonly Material _crowd;
        private float _cheer;
        private readonly MatchState _lineup;
        private bool _showingLineup;

        public TeamKit[] Kits => _kits;
        public Transform Root => _root;

        public MatchView(MatchConfig config, MatchState initial, ArenaTheme theme, TeamKit[] kits = null)
        {
            _config = config;
            _kits = kits ?? TeamKit.Default;   // أطقم مختارة من قائمة الشخصيات (D-079)
            _lineup = initial.Clone();
            _root = new GameObject("MatchView").transform;
            theme.ApplyLighting();
            // الظل يميل عكس الضوء شوي (الضوء من فوق-يسار-قدام)
            Vector3 light = theme.LightDirection.normalized;
            _shadowLean = new Vector2(-light.x, -light.z) / Mathf.Max(0.3f, light.y) * 0.22f;
            var stadium = new StadiumBuilder(_root);
            stadium.Build(config.Pitch, _kits, theme);
            _crowd = stadium.CrowdMaterial;

            var shapes = new PrototypeShapes();
            int n = initial.Players.Length;
            _avatars = new PlayerAvatar[n];
            _fallbacks = new Transform[n];
            _shadows = new Transform[n];
            _powerAuras = new Transform[n];
            var shadowMat = Radial(ShadowColor, 1f, 0f);
            int[] slotInTeam = new int[2];
            for (int i = 0; i < n; i++)
            {
                var p = initial.Players[i];
                var kit = _kits[p.Team % _kits.Length];
                // الخانة 0 = الحارس، والخانات 1..3 = لاعبين الميدان بنفس ترتيب المحاكاة (الأول = القائد، D-079)
                int slot = p.IsGoalkeeper ? 0 : 1 + slotInTeam[p.Team % 2]++;
                _avatars[i] = new PlayerAvatar(_root, $"Player{i}", kit, slot, p.IsGoalkeeper, PlayerHeight);
                if (!_avatars[i].IsValid)
                {
                    // احتياط لو الشخصية ما انحملت: كبسولة بلون الفريق، عشان اللعبة تبقى تشتغل
                    _fallbacks[i] = shapes.Create(PrototypeShapes.Kind.Cylinder, $"Fallback{i}", _root, new Vector3(0.8f, PlayerHeight, 0.8f), kit.Shirt);
                }
                _shadows[i] = Disc($"Shadow{i}", 1.95f, shadowMat);
                _shadows[i].localScale = new Vector3(1.13f, 1f, .78f);
                _powerAuras[i] = Disc($"PowerAura{i}", 2.4f, Radial(new Color(1f, 0.85f, 0.25f, 0.9f), 0f, 0.72f));
                _powerAuras[i].gameObject.SetActive(false);
            }

            _ballRadius = config.Ball.Radius.ToFloat() * BallVisualScale;
            _ball = shapes.Create(PrototypeShapes.Kind.Sphere, "Ball", _root, Vector3.one * (_ballRadius * 2f), Color.white);
            _ballMaterial = ArtMaterials.Create(ArtMaterials.Ball, Color.white);
            _ball.GetComponent<Renderer>().sharedMaterial = _ballMaterial;
            _ballShadow = Disc("BallShadow", _ballRadius * 3.2f, shadowMat);

            _controlMarkers = new Transform[initial.ControlledPlayer.Length];
            for (int c = 0; c < _controlMarkers.Length; c++)
                _controlMarkers[c] = Disc($"ControlMarker{c}", 2.1f, Radial(ControllerColors[c % ControllerColors.Length], 0f, 0.8f));

            // الضوء: بقعة ضوء بلون الفريق، وعمود ضوء نازل من فوق، وشعار يلف فيها
            float spot = config.Specials.SpotlightRadius.ToFloat() * 2f;
            _spotMaterial = Radial(Color.white, 1f, 0f);
            _spotlight = Disc("Spotlight", spot * 1.15f, _spotMaterial);
            _spotBeamMaterial = ArtMaterials.Create(ArtMaterials.Unlit, new Color(1f, 1f, 1f, 0.16f));
            _spotBeam = shapes.Create(PrototypeShapes.Kind.Cylinder, "SpotBeam", _root, new Vector3(spot, SpotBeamHeight, spot), Color.white);
            _spotBeam.GetComponent<Renderer>().sharedMaterial = _spotBeamMaterial;
            _spotEmblem = new GameObject("SpotEmblem").transform;
            _spotEmblem.SetParent(_spotlight, false);
            var emblemMat = ArtMaterials.Get(ArtMaterials.Unlit, new Color(1f, 1f, 1f, 0.85f));
            for (int arm = 0; arm < 3; arm++)
            {
                var a = shapes.Create(PrototypeShapes.Kind.Box, "EmblemArm", _spotEmblem, new Vector3(spot * 0.75f, 0.01f, 0.22f), Color.white);
                a.GetComponent<Renderer>().sharedMaterial = emblemMat;
                a.localRotation = Quaternion.Euler(0f, arm * 60f, 0f);
                a.localPosition = Vector3.up * 0.02f;
            }
            _spotlight.gameObject.SetActive(false);
            _spotBeam.gameObject.SetActive(false);

            // الضربة القاتلة: حلقة خضراء على الأرض، وعمود أخضر لما تفتح نافذة اللمسة
            float circle = config.Specials.KillerCircleRadius.ToFloat() * 2f;
            _killerCircle = Disc("KillerCircle", circle, Radial(KillerColor, 0f, 0.82f));
            _killerBeam = shapes.Create(PrototypeShapes.Kind.Cylinder, "KillerBeam", _root, new Vector3(circle * 0.4f, KillerBeamHeight, circle * 0.4f), KillerColor);
            _killerBeam.GetComponent<Renderer>().sharedMaterial = ArtMaterials.Create(ArtMaterials.Unlit, new Color(KillerColor.r, KillerColor.g, KillerColor.b, 0.35f));
            _killerCircle.gameObject.SetActive(false);
            _killerBeam.gameObject.SetActive(false);
        }

        private static Material Radial(Color color, float radial, float ring)
        {
            var m = ArtMaterials.Create(ArtMaterials.Unlit, color);
            m.SetFloat("_Radial", radial);
            m.SetFloat("_Ring", ring);
            return m;
        }

        private Transform Disc(string name, float size, Material material) =>
            MeshBuilder.Spawn(_root, name, MeshBuilder.Quad(name, size, size), material);

        /// <summary>يرسم الحالة بين previous وcurrent بنسبة alpha (0..1).</summary>
        public void Render(MatchState previous, MatchState current, float alpha, float deltaTime)
        {
            for (int i = 0; i < _avatars.Length; i++)
            {
                var a = previous.Players[i];
                var b = current.Players[i];
                Vector3 pos = Vector3.Lerp(WorldSpace.ToWorld(a.Position), WorldSpace.ToWorld(b.Position), alpha);
                Vector3 facing = WorldSpace.Direction(b.Facing);
                Quaternion look = facing.sqrMagnitude > 0f ? Quaternion.LookRotation(facing, Vector3.up) : Quaternion.identity;
                if (_fallbacks[i] != null) _fallbacks[i].SetPositionAndRotation(pos + Vector3.up * PlayerHeight * 0.5f, look);
                else _avatars[i].Render(a, b, current, _config, i, pos, look, alpha, deltaTime);
                _shadows[i].position = new Vector3(pos.x, 0.012f, pos.z);
                _powerAuras[i].gameObject.SetActive(b.Powered);
                if (b.Powered)
                {
                    _powerAuras[i].position = new Vector3(pos.x, 0.02f, pos.z);
                    _powerAuras[i].localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 9f) * 0.08f);
                }
            }

            DrawBall(previous, current, alpha, deltaTime);
            PushCasters();
            DrawSpotlight(previous, current, alpha);
            DrawKillerCircle(current);

            for (int c = 0; c < _controlMarkers.Length; c++)
            {
                bool show = current.Phase != MatchPhase.GoalScored && current.Phase != MatchPhase.FullTime;
                if (_controlMarkers[c].gameObject.activeSelf != show) _controlMarkers[c].gameObject.SetActive(show);
                if (!show) continue;
                int idx = current.ControlledPlayer[c];
                Vector3 under = PlayerPosition(idx);
                _controlMarkers[c].position = new Vector3(under.x, 0.018f + c * 0.002f, under.z);
            }

            // الجمهور: يهيج مع الهدف ويهدأ بعده
            float target = current.Phase == MatchPhase.GoalScored ? 1f : 0.12f;
            _cheer = Mathf.MoveTowards(_cheer, target, deltaTime * (target > _cheer ? 4f : 0.5f));
            if (_crowd != null) _crowd.SetFloat("_Cheer", _cheer);
        }

        // Photograph the actual starters on the pitch. The live simulation continues untouched in the background.
        public void PresentLineup(Camera cam, float dt)
        {
            int left = MatchState.PlayerIndex(_config, 0, 1);
            int right = MatchState.PlayerIndex(_config, 1, 2);
            if (!_showingLineup)
            {
                _showingLineup = true;
                for (int i = 0; i < _avatars.Length; i++)
                {
                    bool show = i == left || i == right;
                    (_fallbacks[i] ?? _avatars[i].Root).gameObject.SetActive(show);
                    _shadows[i].gameObject.SetActive(show);
                    _powerAuras[i].gameObject.SetActive(false);
                }
                foreach (var ring in _controlMarkers) ring.gameObject.SetActive(false);
                _spotlight.gameObject.SetActive(false);
                _spotBeam.gameObject.SetActive(false);
                _killerCircle.gameObject.SetActive(false);
                _killerBeam.gameObject.SetActive(false);
                _ballMaterial.SetColor("_Glow", Color.clear);
            }
            float t = Time.unscaledTime;
            _lineup.Tick = Mathf.FloorToInt(t * _config.TicksPerSecond);
            float turn = Mathf.Sin(.68f*t);
            PoseRival(left, new Vector3(-.77f, 0f, -.05f), 153f + turn*4f, dt);
            PoseRival(right, new Vector3(.74f, 0f, .09f), 209f + turn*5f, dt);
            _ball.position = new Vector3(-.08f, _ballRadius, -.59f);
            _ballShadow.position = new Vector3(-.08f, .014f, -.59f);
            _ballShadow.localScale = Vector3.one;
            _ball.rotation = Quaternion.Euler(18f, 15f + t * 9f, 7f);
            PushCasters();
            cam.fieldOfView = 31f;
            float distance = Mathf.Max(5.25f, 8.15f / cam.aspect) + .12f * Mathf.Cos(t*.43f);
            float shift = .212f * 2f * distance * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f) * cam.aspect;
            var aim = new Vector3(-shift, 1.14f, 0f);
            var eye = aim + new Vector3(.32f * turn, -.16f + .09f*Mathf.Cos(t*.54f), -distance);
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
        }

        private void PoseRival(int i, Vector3 ground, float yaw, float dt)
        {
            var p = _lineup.Players[i];
            if (_fallbacks[i] != null) _fallbacks[i].position = ground + Vector3.up * (PlayerHeight*.5f);
            else _avatars[i].Render(p, p, _lineup, _config, i, ground, Quaternion.Euler(0, yaw, 0), 1f, dt);
            _shadows[i].position = ground + Vector3.up*.012f;
        }

        public void EndLineup()
        {
            if (!_showingLineup) return;
            _showingLineup = false;
            for (int i = 0; i < _avatars.Length; i++)
            {
                (_fallbacks[i] ?? _avatars[i].Root).gameObject.SetActive(true);
                _shadows[i].gameObject.SetActive(true);
            }
            foreach (var ring in _controlMarkers) ring.gameObject.SetActive(true);
        }

        /// <summary>
        /// ظل التلامس: يرسل مواقع اللاعبين الظاهرين والكرة لشيدر الأرضية، فيغمق الحجر وتخف الحمم تحت القدم
        /// (أنعم وأثبت من قرص شفاف لحاله). نفس المصفوفة كل إطار بدون تخصيص ذاكرة.
        /// </summary>
        private void PushCasters()
        {
            int k = 0;
            for (int i = 0; i < _shadows.Length && k < CasterSlots - 1; i++)
            {
                var t = _shadows[i];
                bool on = t.gameObject.activeInHierarchy;
                Vector3 c = t.position;
                _casters[k++] = new Vector4(c.x + _shadowLean.x, c.z + _shadowLean.y, 0.95f, on ? 0.62f : 0f);
            }
            {
                Vector3 c = _ballShadow.position;
                float s = _ballShadow.localScale.x;   // 1 على الأرض، 0.5 عالية
                bool on = _ballShadow.gameObject.activeInHierarchy;
                _casters[k++] = new Vector4(c.x + _shadowLean.x * 0.4f, c.z + _shadowLean.y * 0.4f, _ballRadius * 2.4f * s, on ? 0.7f * (s * 2f - 1f) : 0f);
            }
            while (k < CasterSlots) _casters[k++] = Vector4.zero;
            Shader.SetGlobalVectorArray(CastersId, _casters);
        }

        private Vector3 _lastBallPos;
        private void DrawBall(MatchState previous, MatchState current, float alpha, float deltaTime)
        {
            var ballA = previous.Ball;
            var ballB = current.Ball;
            Vector3 ballPos = Vector3.Lerp(WorldSpace.ToWorld(ballA.Position, ballA.Height), WorldSpace.ToWorld(ballB.Position, ballB.Height), alpha);
            _ball.position = ballPos + Vector3.up * _ballRadius;
            // تدحرج: تدور بقدر المسافة اللي قطعتها (عرض فقط)
            Vector3 moved = _ball.position - _lastBallPos;
            moved.y = 0f;
            if (moved.sqrMagnitude > 1e-6f && moved.magnitude < 3f)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, moved.normalized);
                _ball.rotation = Quaternion.AngleAxis(moved.magnitude / _ballRadius * Mathf.Rad2Deg, axis) * _ball.rotation;
            }
            _lastBallPos = _ball.position;
            float h = ballPos.y;
            _ballShadow.position = new Vector3(ballPos.x, 0.014f, ballPos.z);
            _ballShadow.localScale = Vector3.one * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(h / 6f));

            Color glow = Color.clear;
            if (ballB.SpecialShot == BallState.SpecialKiller) glow = KillerColor;
            else if (ballB.SpecialShot == BallState.SpecialSpotlight && ballB.LastKicker >= 0)
                glow = _kits[current.Players[ballB.LastKicker].Team % _kits.Length].Primary * 1.4f;
            _ballMaterial.SetColor("_Glow", glow);
        }

        private void DrawKillerCircle(MatchState current)
        {
            var s = current.Specials;
            _killerCircle.gameObject.SetActive(s.KillerActive);
            bool beam = KillerKickSystem.InTimingWindow(current, _config);
            _killerBeam.gameObject.SetActive(beam);
            if (!s.KillerActive) return;
            Vector3 spot = WorldSpace.ToWorld(s.KillerSpot);
            _killerCircle.position = new Vector3(spot.x, 0.025f, spot.z);
            _killerCircle.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 10f) * 0.05f);
            if (beam) _killerBeam.position = new Vector3(spot.x, KillerBeamHeight * 0.5f, spot.z);
        }

        private void DrawSpotlight(MatchState previous, MatchState current, float alpha)
        {
            var s = current.Specials;
            _spotlight.gameObject.SetActive(s.SpotlightActive);
            _spotBeam.gameObject.SetActive(s.SpotlightActive);
            if (!s.SpotlightActive) return;
            var from = previous.Specials.SpotlightActive ? previous.Specials.SpotlightPosition : s.SpotlightPosition;
            Vector3 pos = Vector3.Lerp(WorldSpace.ToWorld(from), WorldSpace.ToWorld(s.SpotlightPosition), alpha);
            _spotlight.position = new Vector3(pos.x, 0.03f, pos.z);
            _spotBeam.position = new Vector3(pos.x, SpotBeamHeight * 0.5f, pos.z);
            Color team = _kits[s.SpotlightTeam % _kits.Length].Primary;
            float pulse = 0.8f + Mathf.Sin(Time.time * 7f) * 0.2f;
            _spotMaterial.color = new Color(Mathf.Lerp(team.r, 1f, 0.45f), Mathf.Lerp(team.g, 1f, 0.45f), Mathf.Lerp(team.b, 1f, 0.45f), 0.85f * pulse);
            _spotBeamMaterial.color = new Color(1f, 1f, 1f, 0.13f * pulse);
            _spotEmblem.localRotation = Quaternion.Euler(0f, Time.time * 120f, 0f);
        }

        /// <summary>موقع الكرة المرسوم (للكاميرا).</summary>
        public Vector3 BallPosition => _ball.position;

        /// <summary>لقطة المؤثرات المبرمجة (?fxdemo=، D-080): الكرة من سكربت عرض بدل المحاكاة، بعد Render. عرض فقط.</summary>
        public void OverrideBall(Vector3 groundPoint, Color glow)
        {
            _ball.position = groundPoint + Vector3.up * _ballRadius;
            _ballShadow.position = new Vector3(groundPoint.x, 0.014f, groundPoint.z);
            _ballShadow.localScale = Vector3.one * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(groundPoint.y / 6f));
            _ballMaterial.SetColor("_Glow", glow);
        }

        /// <summary>موقع اللاعب المرسوم على الأرض (للكاميرا).</summary>
        public Vector3 PlayerPosition(int index)
        {
            Vector3 p = _fallbacks[index] != null ? _fallbacks[index].position : _avatars[index].Root.position;
            return new Vector3(p.x, 0f, p.z);
        }
    }
}
