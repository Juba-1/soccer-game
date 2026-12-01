using Game.Simulation.Config;
using Game.Simulation.State;
using Game.Simulation.Systems;
using UnityEngine;

namespace Game.Presentation.View
{
    /// <summary>
    /// يرسم المباراة بأشكال بسيطة (النموذج الأولي): أرضية، جدران، مرميين، لاعبين كبسولات، كرة.
    /// يقرأ الحالة فقط ويرسمها بين خطوتين (Interpolation) عشان النعومة على أي عدد إطارات.
    /// لما يجي الستايل الفني، هذا الملف اللي يتبدل، والمحاكاة ما تنلمس.
    /// </summary>
    public sealed class MatchView
    {
        // ألوان وأحجام العرض فقط (ما تأثر على اللعب)، فمكانها هنا مو في MatchConfig
        private static readonly Color PitchColor = new Color(0.16f, 0.45f, 0.2f);
        private static readonly Color WallColor = new Color(0.85f, 0.85f, 0.9f);
        private static readonly Color[] TeamColors = { new Color(0.15f, 0.45f, 0.95f), new Color(0.95f, 0.3f, 0.2f) };
        private static readonly Color[] KeeperColors = { new Color(0.1f, 0.8f, 0.9f), new Color(0.95f, 0.75f, 0.1f) };
        private static readonly Color ControlledMarkerColor = new Color(1f, 1f, 0.3f);
        // طول اللاعب = 0.062 من عرض الملعب في الأصلية (2.2 م على عرض 36)، مقاس (mechanics-book §2، D-053)
        private const float PlayerHeight = 2.2f;
        private const float WallHeight = 1.2f;
        private const float WallThickness = 0.5f;
        /// <summary>الكرة ترتسم أكبر من حجمها في المحاكاة عشان تنقرأ من الكاميرا البعيدة (عرض فقط).</summary>
        private const float BallVisualScale = 2.5f;

        private readonly Transform _root;
        private readonly PrototypeShapes _shapes = new PrototypeShapes();
        private readonly Transform[] _players;
        private readonly Transform[] _powerAuras;
        private readonly Transform _ball;
        private readonly Transform[] _controlMarkers;
        private readonly float _ballRadius;
        private readonly Transform _spotlight;
        private readonly Transform _spotlightEmblem;
        private readonly Renderer _spotlightRenderer;
        private readonly Transform _killerCircle;
        private readonly Transform _killerBeam;
        private readonly MatchConfig _config;
        private static readonly Color KillerCircleColor = new Color(0.3f, 1f, 0.35f);
        private static readonly Color KillerBeamColor = new Color(0.55f, 1f, 0.55f);
        private const float KillerBeamHeight = 6f;
        private static readonly Color[] SpotlightColors = { new Color(0.55f, 0.75f, 1f), new Color(1f, 0.65f, 0.55f) };

        public MatchView(MatchConfig config, MatchState initial)
        {
            _root = new GameObject("MatchView").transform;
            BuildPitch(config.Pitch);

            _players = new Transform[initial.Players.Length];
            float radius = config.Movement.Radius.ToFloat();
            for (int i = 0; i < _players.Length; i++)
            {
                var p = initial.Players[i];
                var color = p.IsGoalkeeper ? KeeperColors[p.Team % KeeperColors.Length] : TeamColors[p.Team % TeamColors.Length];
                _players[i] = CreatePlayer($"Player{i}", radius, color);
            }

            _powerAuras = new Transform[_players.Length];
            for (int i = 0; i < _players.Length; i++)
            {
                // هالة التقوية: أسطوانة رفيعة حول اللاعب تظهر بس وهو مقوّى
                _powerAuras[i] = CreateShape(PrototypeShapes.Kind.Cylinder, $"PowerAura{i}", new Vector3(radius * 3.2f, 0.05f, radius * 3.2f), new Color(1f, 0.9f, 0.3f));
                _powerAuras[i].gameObject.SetActive(false);
            }

            _ballRadius = config.Ball.Radius.ToFloat() * BallVisualScale;
            _ball = CreateShape(PrototypeShapes.Kind.Sphere, "Ball", Vector3.one * (_ballRadius * 2f), Color.white);

            // الضوء: دائرة بلون الفريق، وفيها شعار مؤقت (نجمة) يلف، لين يجي شعار كل فريق
            float spotDiameter = config.Specials.SpotlightRadius.ToFloat() * 2f;
            _spotlight = CreateShape(PrototypeShapes.Kind.Cylinder, "Spotlight", new Vector3(spotDiameter, 0.02f, spotDiameter), Color.white);
            _spotlightRenderer = _spotlight.GetComponent<Renderer>();
            _spotlightEmblem = new GameObject("SpotlightEmblem").transform;
            _spotlightEmblem.SetParent(_spotlight, false);
            for (int arm = 0; arm < 3; arm++)
                _shapes.Create(PrototypeShapes.Kind.Box, "EmblemArm", _spotlightEmblem, new Vector3(0.75f, 2f, 0.12f), Color.white)
                    .localRotation = Quaternion.Euler(0f, arm * 60f, 0f);
            _spotlight.gameObject.SetActive(false);

            // الضربة القاتلة: دائرة خضراء على الأرض، وعمود ضوء أخضر لما تفتح نافذة اللمسة
            _config = config;
            float circle = config.Specials.KillerCircleRadius.ToFloat() * 2f;
            _killerCircle = CreateShape(PrototypeShapes.Kind.Cylinder, "KillerCircle", new Vector3(circle, 0.015f, circle), KillerCircleColor);
            _killerBeam = CreateShape(PrototypeShapes.Kind.Cylinder, "KillerBeam", new Vector3(circle * 0.35f, KillerBeamHeight * 0.5f, circle * 0.35f), KillerBeamColor);
            _killerCircle.gameObject.SetActive(false);
            _killerBeam.gameObject.SetActive(false);

            _controlMarkers = new Transform[initial.ControlledPlayer.Length];
            for (int c = 0; c < _controlMarkers.Length; c++)
                _controlMarkers[c] = CreateShape(PrototypeShapes.Kind.Cylinder, $"ControlMarker{c}", new Vector3(radius * 3f, 0.02f, radius * 3f), ControlledMarkerColor);
        }

        /// <summary>يرسم الحالة بين previous وcurrent بنسبة alpha (0..1).</summary>
        public void Render(MatchState previous, MatchState current, float alpha)
        {
            for (int i = 0; i < _players.Length; i++)
            {
                var a = previous.Players[i];
                var b = current.Players[i];
                Vector3 pos = Vector3.Lerp(WorldSpace.ToWorld(a.Position), WorldSpace.ToWorld(b.Position), alpha);
                Vector3 facing = WorldSpace.Direction(b.Facing);
                Quaternion look = facing.sqrMagnitude > 0f ? Quaternion.LookRotation(facing, Vector3.up) : _players[i].rotation;
                PosePlayer(_players[i], pos, look, b, current.Tick);
                _powerAuras[i].gameObject.SetActive(b.Powered);
                if (b.Powered) _powerAuras[i].position = new Vector3(pos.x, 0.9f + Mathf.Sin(current.Tick * 0.3f) * 0.5f, pos.z);
            }

            var ballA = previous.Ball;
            var ballB = current.Ball;
            Vector3 ballPos = Vector3.Lerp(WorldSpace.ToWorld(ballA.Position, ballA.Height), WorldSpace.ToWorld(ballB.Position, ballB.Height), alpha);
            _ball.position = ballPos + Vector3.up * _ballRadius;

            DrawSpotlight(previous, current, alpha);
            DrawKillerCircle(current);

            for (int c = 0; c < _controlMarkers.Length; c++)
            {
                int idx = current.ControlledPlayer[c];
                Vector3 under = _players[idx].position;
                _controlMarkers[c].position = new Vector3(under.x, 0.02f, under.z);
            }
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
            if (beam) _killerBeam.position = new Vector3(spot.x, KillerBeamHeight * 0.5f, spot.z);
        }

        private void DrawSpotlight(MatchState previous, MatchState current, float alpha)
        {
            var s = current.Specials;
            _spotlight.gameObject.SetActive(s.SpotlightActive);
            if (!s.SpotlightActive) return;
            var from = previous.Specials.SpotlightActive ? previous.Specials.SpotlightPosition : s.SpotlightPosition;
            Vector3 pos = Vector3.Lerp(WorldSpace.ToWorld(from), WorldSpace.ToWorld(s.SpotlightPosition), alpha);
            _spotlight.position = new Vector3(pos.x, 0.03f, pos.z);
            // لون الفريق صاحب الضوء، مع نبض خفيف يلفت النظر
            float pulse = 0.85f + Mathf.Sin(current.Tick * 0.25f) * 0.15f;
            _spotlightRenderer.material.color = SpotlightColors[s.SpotlightTeam % SpotlightColors.Length] * pulse;
            _spotlightEmblem.localRotation = Quaternion.Euler(0f, current.Tick * 2f, 0f);
        }

        /// <summary>
        /// وضعية مؤقتة لكل فعل عشان اللاعب يقرأ وش يسوي الخصم (قبل الأنيميشن الحقيقية).
        /// عرض فقط: المحاكاة ما تعرف عنها شي.
        /// </summary>
        private static void PosePlayer(Transform body, Vector3 ground, Quaternion look, PlayerState p, int tick)
        {
            float frame = tick - p.ActionStartTick;
            Vector3 up = Vector3.up * (PlayerHeight * 0.5f);
            switch (p.Action)
            {
                case PlayerAction.KnockedDown: // طايح على ظهره
                    body.SetPositionAndRotation(ground + Vector3.up * 0.4f, look * Quaternion.Euler(-90f, 0f, 0f));
                    return;
                case PlayerAction.Slide: // مايل لورا وواطي
                    body.SetPositionAndRotation(ground + Vector3.up * 0.55f, look * Quaternion.Euler(-60f, 0f, 0f));
                    return;
                case PlayerAction.SpotlightWindup: // قفزة عالية وضربة بطيئة
                    float leap = Mathf.Sin(Mathf.Clamp01(frame / 14f) * Mathf.PI) * 1.2f;
                    body.SetPositionAndRotation(ground + up + Vector3.up * leap, look * Quaternion.Euler(-20f, 0f, 0f));
                    return;
                case PlayerAction.Deke: // قفزة
                    float hop = Mathf.Sin(Mathf.Clamp01(frame / 16f) * Mathf.PI) * 0.7f;
                    body.SetPositionAndRotation(ground + up + Vector3.up * hop, look);
                    return;
                case PlayerAction.Protect: // لفّة
                    body.SetPositionAndRotation(ground + up, look * Quaternion.Euler(0f, frame * 30f, 0f));
                    return;
                case PlayerAction.Hit: // يندفع لقدام
                    body.SetPositionAndRotation(ground + up, look * Quaternion.Euler(25f, 0f, 0f));
                    return;
                case PlayerAction.GkDive: // الحارس طاير على جنبه باتجاه الكرة
                    body.SetPositionAndRotation(ground + Vector3.up * 0.6f, look * Quaternion.Euler(0f, 0f, 75f));
                    return;
                case PlayerAction.Dodge: // يميل على الجنب
                    body.SetPositionAndRotation(ground + up, look * Quaternion.Euler(0f, 0f, 30f));
                    return;
                default:
                    body.SetPositionAndRotation(ground + up, look);
                    return;
            }
        }

        /// <summary>موقع الكرة المرسوم (للكاميرا).</summary>
        public Vector3 BallPosition => _ball.position;

        /// <summary>موقع اللاعب المرسوم على الأرض (للكاميرا).</summary>
        public Vector3 PlayerPosition(int index)
        {
            Vector3 p = _players[index].position;
            return new Vector3(p.x, 0f, p.z);
        }

        private void BuildPitch(PitchConfig pitch)
        {
            float len = pitch.HalfLength.ToFloat() * 2f;
            float wid = pitch.HalfWidth.ToFloat() * 2f;
            float goalWidth = pitch.GoalHalfWidth.ToFloat() * 2f;
            float goalHeight = pitch.GoalHeight.ToFloat();

            var ground = CreateShape(PrototypeShapes.Kind.Box, "Pitch", new Vector3(len, 0.1f, wid), PitchColor);
            ground.position = new Vector3(0f, -0.05f, 0f);

            CreateShape(PrototypeShapes.Kind.Box, "CenterLine", new Vector3(0.15f, 0.01f, wid), Color.white).position = new Vector3(0f, 0.005f, 0f);

            float hw = wid * 0.5f + WallThickness * 0.5f;
            float hl = len * 0.5f + WallThickness * 0.5f;
            CreateShape(PrototypeShapes.Kind.Box, "WallNorth", new Vector3(len + WallThickness * 2f, WallHeight, WallThickness), WallColor).position = new Vector3(0f, WallHeight * 0.5f, hw);
            CreateShape(PrototypeShapes.Kind.Box, "WallSouth", new Vector3(len + WallThickness * 2f, WallHeight, WallThickness), WallColor).position = new Vector3(0f, WallHeight * 0.5f, -hw);

            for (int side = -1; side <= 1; side += 2)
            {
                // الجدار الخلفي على جزئين، والمرمى بينهم
                float segment = (wid - goalWidth) * 0.5f;
                float segZ = goalWidth * 0.5f + segment * 0.5f;
                CreateShape(PrototypeShapes.Kind.Box, "EndWall", new Vector3(WallThickness, WallHeight, segment), WallColor).position = new Vector3(side * hl, WallHeight * 0.5f, segZ);
                CreateShape(PrototypeShapes.Kind.Box, "EndWall", new Vector3(WallThickness, WallHeight, segment), WallColor).position = new Vector3(side * hl, WallHeight * 0.5f, -segZ);

                var goalColor = TeamColors[side < 0 ? 0 : 1];
                CreateShape(PrototypeShapes.Kind.Box, "GoalPost", new Vector3(0.15f, goalHeight, 0.15f), goalColor).position = new Vector3(side * len * 0.5f, goalHeight * 0.5f, goalWidth * 0.5f);
                CreateShape(PrototypeShapes.Kind.Box, "GoalPost", new Vector3(0.15f, goalHeight, 0.15f), goalColor).position = new Vector3(side * len * 0.5f, goalHeight * 0.5f, -goalWidth * 0.5f);
                CreateShape(PrototypeShapes.Kind.Box, "Crossbar", new Vector3(0.15f, 0.15f, goalWidth), goalColor).position = new Vector3(side * len * 0.5f, goalHeight, 0f);
                // عمق المرمى: إطار علوي وخلفي يبين وين تمسك الشبكة الكرة
                float depth = pitch.GoalDepth.ToFloat();
                float backX = side * (len * 0.5f + depth);
                CreateShape(PrototypeShapes.Kind.Box, "GoalBackBar", new Vector3(0.1f, 0.1f, goalWidth), goalColor).position = new Vector3(backX, goalHeight, 0f);
                CreateShape(PrototypeShapes.Kind.Box, "GoalTopSide", new Vector3(depth, 0.1f, 0.1f), goalColor).position = new Vector3(side * (len * 0.5f + depth * 0.5f), goalHeight, goalWidth * 0.5f);
                CreateShape(PrototypeShapes.Kind.Box, "GoalTopSide", new Vector3(depth, 0.1f, 0.1f), goalColor).position = new Vector3(side * (len * 0.5f + depth * 0.5f), goalHeight, -goalWidth * 0.5f);
                CreateShape(PrototypeShapes.Kind.Box, "GoalFloor", new Vector3(depth, 0.02f, goalWidth), new Color(0.12f, 0.35f, 0.16f)).position = new Vector3(side * (len * 0.5f + depth * 0.5f), -0.04f, 0f);
            }
        }

        private Transform CreatePlayer(string name, float radius, Color color)
        {
            var body = CreateShape(PrototypeShapes.Kind.Cylinder, name, new Vector3(radius * 2f, PlayerHeight, radius * 2f), color);
            // "أنف" صغير يبين اتجاه الوجه (مقاساته نسبة لجسم اللاعب)
            _shapes.Create(PrototypeShapes.Kind.Box, "Facing", body, new Vector3(0.35f, 0.08f, 0.6f), Color.white).localPosition = new Vector3(0f, 0.3f, 0.45f);
            return body;
        }

        private Transform CreateShape(PrototypeShapes.Kind kind, string name, Vector3 scale, Color color) =>
            _shapes.Create(kind, name, _root, scale, color);
    }
}
