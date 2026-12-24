using System.Collections.Generic;
using Game.Presentation.Match;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.View.Fx
{
    /// <summary>
    /// Short, tapered brush strokes in world space. One dynamic mesh shares the streak
    /// shader with the particles. No per-player renderers or objects spawned on contact.
    /// </summary>
    internal sealed class ActionStrokes : MonoBehaviour
    {
        internal enum Cue { Strike, Sweep, Block, Goal }

        private struct Pulse
        {
            public Cue Kind;
            public Vector3 Center, Forward;
            public Color Ink;
            public float Age, Duration, Radius;
        }

        private const float Tau = Mathf.PI * 2f;
        private readonly Pulse[] _pulses = new Pulse[12];
        private readonly List<Vector3> _points = new List<Vector3>(2048);
        private readonly List<Vector2> _uv = new List<Vector2>(2048);
        private readonly List<Color32> _colors = new List<Color32>(2048);
        private readonly List<int> _indices = new List<int>(6144);
        private int _next;
        private Mesh _mesh;
        private MeshRenderer _renderer;

        public static ActionStrokes Create(Transform parent, Material streak)
        {
            var go = new GameObject("ActionStrokes");
            go.transform.SetParent(parent, false);
            var strokes = go.AddComponent<ActionStrokes>();
            strokes._mesh = new Mesh { name = "Action strokes" };
            strokes._mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = strokes._mesh;
            strokes._renderer = go.AddComponent<MeshRenderer>();
            strokes._renderer.sharedMaterial = streak;
            strokes._renderer.shadowCastingMode = ShadowCastingMode.Off;
            strokes._renderer.receiveShadows = false;
            strokes._renderer.enabled = false;
            return strokes;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }

        public void StartCue(Cue kind, Vector3 center, Vector3 forward, Color ink, float radius, float duration)
        {
            forward.y = 0f;
            _pulses[_next] = new Pulse
            {
                Kind = kind, Center = center, Ink = ink, Radius = radius, Duration = duration,
                Forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.right
            };
            _next = (_next + 1) % _pulses.Length;
        }

        public void BeginFrame(bool reset)
        {
            if (reset) System.Array.Clear(_pulses, 0, _pulses.Length);
            _points.Clear();
            _uv.Clear();
            _colors.Clear();
            _indices.Clear();
        }

        public void EndFrame(float dt)
        {
            for (int i = 0; i < _pulses.Length; i++)
            {
                ref Pulse pulse = ref _pulses[i];
                if (pulse.Age >= pulse.Duration) continue;
                float t = pulse.Age / pulse.Duration;
                pulse.Age += dt;
                float ease = 1f - (1f - t) * (1f - t);
                var x = pulse.Forward;
                var z = Vector3.Cross(x, Vector3.up);
                var o = pulse.Center;
                float r = pulse.Radius;
                var ink = pulse.Ink;
                ink.a *= 1f - t * t;
                switch (pulse.Kind)
                {
                    case Cue.Strike:
                        // A split pressure front travelling along the launch axis.
                        for (int k = -1; k <= 1; k += 2)
                            Arc(o + x * (ease * 0.9f), z * k, Vector3.up,
                                r * (0.28f + 0.72f * ease), -0.25f, 1.68f, 0.28f, ink);
                        break;
                    case Cue.Sweep:
                        // Follow-through, banked slightly toward the turf.
                        Arc(o, x, z + Vector3.up * 0.24f, r * (0.78f + 0.22f * ease),
                            -2.9f + ease * 2.65f, 2.85f, 0.32f * (1f - t), ink);
                        break;
                    case Cue.Block:
                        // Two opposed crescents recoil from the point of impact.
                        for (int k = -1; k <= 1; k += 2)
                            Arc(o - x * (ease * 0.4f), x, z * k + Vector3.up * 0.3f,
                                r * (0.32f + 0.68f * ease), 0.08f, 1.55f, 0.36f, ink);
                        break;
                    case Cue.Goal:
                        Crown(o, x, z, r, t, ease, ink);
                        break;
                }
            }

            _renderer.enabled = _indices.Count != 0;
            if (!_renderer.enabled) return;
            _mesh.Clear(false);
            _mesh.SetVertices(_points);
            _mesh.SetColors(_colors);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_indices, 0, true);
        }

        // The negative space between the two spirals keeps the ball visible.
        public void Charge(Vector3 ball, float progress, Color ink, bool spotlight)
        {
            float radius = Mathf.Lerp(1.45f, 0.52f, progress);
            ball.y = 0.09f;
            int count = spotlight ? 3 : 2;
            ink.a = 0.45f + progress * 0.5f;
            for (int k = 0; k < count; k++)
                Arc(ball, Vector3.right, Vector3.forward, radius, progress * 4.5f + Tau * k / count,
                    (0.28f + progress * 0.52f) * Tau / count, 0.15f + 0.13f * progress, ink);
        }

        // A pair of speed strokes anchored to the moving player, clear of control markers.
        public void Rush(Vector3 position, Vector3 forward, Color ink, bool slide)
        {
            var side = Vector3.Cross(forward, Vector3.up);
            for (int k = -1; k <= 1; k += 2)
            {
                var start = position + side * (0.43f * k) + Vector3.up * (slide ? 0.11f : 0.85f + k * 0.23f);
                Pair(start, side, 0f, ink, false);
                Pair(start - forward * 0.55f, side, 0.12f, ink, true);
                Pair(start - forward * (slide ? 1.65f : 2.15f + k * 0.25f), side, 0f, ink, true);
            }
        }

        // شكل أثر الكرة القريب حسب العنصر (D-080).
        internal enum WakeStyle { Fire = 0, Wind = 1, Ice = 2 }

        // Wind wraps around the ball. Fire splits into two angular, flaring tongues.
        // Ice: two jagged, saw-toothed blades, like frost cracking open behind the ball.
        // Only the near section is procedural. The actual trail retains all changes of direction.
        public void Wake(Vector3 ball, Vector3 velocity, Color ink, WakeStyle style, float length)
        {
            if (length < 0.5f) return;
            Vector3 forward = velocity.normalized;
            Vector3 side = Vector3.Cross(forward, Vector3.up).normalized;
            if (side.sqrMagnitude < 0.01f) return;
            bool wind = style == WakeStyle.Wind, ice = style == WakeStyle.Ice;
            int steps = DeviceTier.Low ? 6 : (ice ? 16 : 12);
            for (int k = -1; k <= 1; k += 2)
            {
                for (int i = 0; i <= steps; i++)
                {
                    float u = i / (float)steps;
                    float saw = Mathf.Abs(Mathf.Repeat(u * 4f + (k > 0 ? 0.5f : 0f), 1f) - 0.5f) * 2f;
                    float spread = wind ? Mathf.Cos(4.7f * u) : ice ? 0.5f + 0.55f * saw : 0.67f + 0.46f * Mathf.Sin(8f * u);
                    float lift = wind ? k * 0.24f * Mathf.Sin(4.7f * u) : ice ? 0.12f * u : 0.32f * u * u;
                    var p = ball - forward * (0.22f + u * length) +
                            side * (k * (0.3f + 0.35f * u) * spread) + Vector3.up * lift;
                    p.y = Mathf.Max(p.y, 0.075f);
                    float width = (ice ? 0.13f : 0.17f) * Mathf.Sin(Mathf.PI * u) * (1f - 0.62f * u);
                    Pair(p, side + Vector3.up * (k * 0.45f), width, ink, i > 0);
                }
            }
        }

        private void Crown(Vector3 origin, Vector3 x, Vector3 z, float radius, float t, float ease, Color ink)
        {
            origin.y = 0.1f;
            int count = DeviceTier.Low ? 4 : 7;
            for (int j = 0; j < count; j++)
            {
                float angle = Tau * j / count;
                if (t < 0.58f)
                    Arc(origin, x, z, radius * (0.16f + ease), angle + ease, Tau * 0.85f / count,
                        0.48f * (1f - t / 0.58f), ink);
                // Rising, staggered ribbons peel away from the net and fall in an arc.
                for (int i = 0; i <= 10; i++)
                {
                    float u = i * 0.1f;
                    float a = Mathf.Max(0f, t - (1f - u) * 0.38f);
                    float theta = angle + a * 1.7f;
                    var radial = Mathf.Cos(theta) * x + Mathf.Sin(theta) * z;
                    var p = origin + radial * (radius * (0.12f + a)) +
                            Vector3.up * (a * (1.05f - a) * (j % 2 == 0 ? 19f : 13f));
                    Pair(p, radial, 0.32f * Mathf.Sin(u * Mathf.PI), ink, i > 0);
                }
            }
        }

        private void Arc(Vector3 origin, Vector3 x, Vector3 z, float radius, float start, float span, float width, Color ink)
        {
            int steps = DeviceTier.Low ? 8 : 14;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float angle = start + u * span;
                var dir = x * Mathf.Cos(angle) + z * Mathf.Sin(angle);
                Pair(origin + radius * dir, dir, width * Mathf.Sin(Mathf.PI * u), ink, i > 0);
            }
        }

        // Cross-strip UVs feed the soft profile already used by Game/Particle.
        private void Pair(Vector3 center, Vector3 normal, float halfWidth, Color color, bool connect)
        {
            int n = _points.Count;
            _points.Add(center - normal * halfWidth);
            _points.Add(center + normal * halfWidth);
            _uv.Add(Vector2.zero);
            _uv.Add(Vector2.up);
            _colors.Add(color);
            _colors.Add(color);
            if (!connect) return;
            _indices.Add(n - 2); _indices.Add(n - 1); _indices.Add(n);
            _indices.Add(n); _indices.Add(n - 1); _indices.Add(n + 1);
        }
    }
}
