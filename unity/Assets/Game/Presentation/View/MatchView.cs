using Game.Simulation.Config;
using Game.Simulation.State;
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
        private const float PlayerHeight = 1.8f;
        private const float WallHeight = 1.2f;
        private const float WallThickness = 0.5f;

        private readonly Transform _root;
        private readonly Transform[] _players;
        private readonly Transform _ball;
        private readonly Transform[] _controlMarkers;
        private readonly float _ballRadius;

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

            _ballRadius = config.Ball.Radius.ToFloat();
            _ball = CreateShape(PrimitiveType.Sphere, "Ball", Vector3.one * (_ballRadius * 2f), Color.white);

            _controlMarkers = new Transform[initial.ControlledPlayer.Length];
            for (int c = 0; c < _controlMarkers.Length; c++)
                _controlMarkers[c] = CreateShape(PrimitiveType.Cylinder, $"ControlMarker{c}", new Vector3(radius * 3f, 0.02f, radius * 3f), ControlledMarkerColor);
        }

        /// <summary>يرسم الحالة بين previous وcurrent بنسبة alpha (0..1).</summary>
        public void Render(MatchState previous, MatchState current, float alpha)
        {
            for (int i = 0; i < _players.Length; i++)
            {
                var a = previous.Players[i];
                var b = current.Players[i];
                Vector3 pos = Vector3.Lerp(WorldSpace.ToWorld(a.Position), WorldSpace.ToWorld(b.Position), alpha);
                _players[i].position = pos + Vector3.up * (PlayerHeight * 0.5f);
                Vector3 facing = WorldSpace.Direction(b.Facing);
                if (facing.sqrMagnitude > 0f) _players[i].rotation = Quaternion.LookRotation(facing, Vector3.up);
            }

            var ballA = previous.Ball;
            var ballB = current.Ball;
            Vector3 ballPos = Vector3.Lerp(WorldSpace.ToWorld(ballA.Position, ballA.Height), WorldSpace.ToWorld(ballB.Position, ballB.Height), alpha);
            _ball.position = ballPos + Vector3.up * _ballRadius;

            for (int c = 0; c < _controlMarkers.Length; c++)
            {
                int idx = current.ControlledPlayer[c];
                Vector3 under = _players[idx].position;
                _controlMarkers[c].position = new Vector3(under.x, 0.02f, under.z);
            }
        }

        /// <summary>موقع الكرة المرسوم (للكاميرا).</summary>
        public Vector3 BallPosition => _ball.position;

        private void BuildPitch(PitchConfig pitch)
        {
            float len = pitch.HalfLength.ToFloat() * 2f;
            float wid = pitch.HalfWidth.ToFloat() * 2f;
            float goalWidth = pitch.GoalHalfWidth.ToFloat() * 2f;
            float goalHeight = pitch.GoalHeight.ToFloat();

            var ground = CreateShape(PrimitiveType.Cube, "Pitch", new Vector3(len, 0.1f, wid), PitchColor);
            ground.position = new Vector3(0f, -0.05f, 0f);

            CreateShape(PrimitiveType.Cube, "CenterLine", new Vector3(0.15f, 0.01f, wid), Color.white).position = new Vector3(0f, 0.005f, 0f);

            float hw = wid * 0.5f + WallThickness * 0.5f;
            float hl = len * 0.5f + WallThickness * 0.5f;
            CreateShape(PrimitiveType.Cube, "WallNorth", new Vector3(len + WallThickness * 2f, WallHeight, WallThickness), WallColor).position = new Vector3(0f, WallHeight * 0.5f, hw);
            CreateShape(PrimitiveType.Cube, "WallSouth", new Vector3(len + WallThickness * 2f, WallHeight, WallThickness), WallColor).position = new Vector3(0f, WallHeight * 0.5f, -hw);

            for (int side = -1; side <= 1; side += 2)
            {
                // الجدار الخلفي على جزئين، والمرمى بينهم
                float segment = (wid - goalWidth) * 0.5f;
                float segZ = goalWidth * 0.5f + segment * 0.5f;
                CreateShape(PrimitiveType.Cube, "EndWall", new Vector3(WallThickness, WallHeight, segment), WallColor).position = new Vector3(side * hl, WallHeight * 0.5f, segZ);
                CreateShape(PrimitiveType.Cube, "EndWall", new Vector3(WallThickness, WallHeight, segment), WallColor).position = new Vector3(side * hl, WallHeight * 0.5f, -segZ);

                var goalColor = TeamColors[side < 0 ? 0 : 1];
                CreateShape(PrimitiveType.Cube, "GoalPost", new Vector3(0.15f, goalHeight, 0.15f), goalColor).position = new Vector3(side * len * 0.5f, goalHeight * 0.5f, goalWidth * 0.5f);
                CreateShape(PrimitiveType.Cube, "GoalPost", new Vector3(0.15f, goalHeight, 0.15f), goalColor).position = new Vector3(side * len * 0.5f, goalHeight * 0.5f, -goalWidth * 0.5f);
                CreateShape(PrimitiveType.Cube, "Crossbar", new Vector3(0.15f, 0.15f, goalWidth), goalColor).position = new Vector3(side * len * 0.5f, goalHeight, 0f);
            }
        }

        private Transform CreatePlayer(string name, float radius, Color color)
        {
            var body = CreateShape(PrimitiveType.Capsule, name, new Vector3(radius * 2f, PlayerHeight * 0.5f, radius * 2f), color);
            // "أنف" صغير يبين اتجاه الوجه
            var nose = CreateShape(PrimitiveType.Cube, "Facing", new Vector3(0.2f, 0.2f, 0.4f), Color.white);
            nose.SetParent(body, false);
            nose.localPosition = new Vector3(0f, 0.25f, 0.55f);
            nose.localScale = new Vector3(0.25f, 0.12f, 0.5f);
            return body;
        }

        private Transform CreateShape(PrimitiveType type, string name, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var collider = go.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider); // فيزياء Unity ممنوعة، الشكل للعرض فقط
            go.transform.SetParent(_root, false);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().material.color = color;
            return go.transform;
        }
    }
}
