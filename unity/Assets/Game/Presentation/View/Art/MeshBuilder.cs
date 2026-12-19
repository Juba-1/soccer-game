using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.View.Art
{
    /// <summary>
    /// يجمع آلاف الصناديق الملونة في مجسم واحد (مسودة رسم وحدة): المدرجات والجمهور واللوحات.
    /// اللون في الرؤوس، وuv = (مرحلة الاهتزاز، يهتز؟) لشيدر Game/VertexColorLit.
    /// </summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _n = new List<Vector3>();
        private readonly List<Color> _c = new List<Color>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int> _t = new List<int>();

        public int VertexCount => _v.Count;

        /// <summary>صندوق بمركز وحجم ودوران حول المحور الرأسي.</summary>
        public void AddBox(Vector3 center, Vector3 size, Color color, float yawDegrees = 0f, float phase = 0f, float bob = 0f)
        {
            var rot = Quaternion.Euler(0f, yawDegrees, 0f);
            Vector3 h = size * 0.5f;
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var n in dirs)
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(n, u);
                int start = _v.Count;
                Vector3[] corners = { n - u - w, n - u + w, n + u + w, n + u - w };
                // الوجه السفلي أغمق شوي، والعلوي أفتح (عمق بدون إضاءة إضافية)
                Color shade = n.y < -0.5f ? color * 0.6f : n.y > 0.5f ? color * 1.08f : color;
                shade.a = color.a;   // ألفا = قناع الشقوق المضيئة لشيدر Game/Rock (VertexColorLit يتجاهلها)
                foreach (var k in corners)
                {
                    _v.Add(center + rot * Vector3.Scale(k, h));
                    _n.Add(rot * n);
                    _c.Add(shade);
                    _uv.Add(new Vector2(phase, bob));
                }
                _t.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
        }

        /// <summary>مستطيل مسطح (وجهين) بنقاطه الأربع.</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int s = _v.Count;
            foreach (var p in new[] { a, b, c, d }) { _v.Add(p); _n.Add(n); _c.Add(color); _uv.Add(Vector2.zero); }
            _t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3, s, s + 2, s + 1, s, s + 3, s + 2 });
        }

        // Five shared vertices per ring. Like the seats, supporters are emitted once
        // into the single crowd mesh. No individual transforms or live skeletons.
        private static readonly Vector2[] FanRing =
        {
            new Vector2(0f, 1f), new Vector2(0.95f, 0.31f), new Vector2(0.59f, -0.81f),
            new Vector2(-0.59f, -0.81f), new Vector2(-0.95f, 0.31f)
        };

        public void AddSupporter(Vector3 seat, Vector3 front, float height, float width, float phase,
                                 Color jersey, Color skin, Color hair, Color scarf, bool raised)
        {
            var right = Vector3.Cross(Vector3.up, front);
            var motion = new Vector2(phase, 1f);
            Vector3 At(float x, float y, float z) => seat + right * x + Vector3.up * y + front * z;

            void Ring(float y, float rx, float rz, float lean, float slope, Color color, bool connect)
            {
                int start = _v.Count;
                for (int j = 0; j < FanRing.Length; j++)
                {
                    var u = FanRing[j];
                    _v.Add(At(u.x * rx, y, lean + u.y * rz));
                    _n.Add((right * u.x + front * u.y + Vector3.up * slope).normalized);
                    _c.Add(color);
                    _uv.Add(motion);
                    if (!connect) continue;
                    int a = start + j, b = start + (j + 1) % FanRing.Length;
                    int lower = a - FanRing.Length, next = b - FanRing.Length;
                    _t.Add(lower); _t.Add(next); _t.Add(a);
                    _t.Add(a); _t.Add(next); _t.Add(b);
                }
            }

            // Seated torso, sloping shoulders, jaw, temples and a cap of hair.
            Ring(-0.035f, width * 0.76f, 0.15f, 0f, -0.2f, jersey * 0.43f, false);
            Ring(height - 0.12f, width, 0.155f, 0.035f, 0.14f, jersey, true);
            Ring(height, 0.092f, 0.09f, 0.05f, 0.85f, jersey * 1.08f, true);
            Ring(height + 0.038f, 0.092f, 0.108f, 0.072f, -0.35f, skin * 0.72f, true);
            Ring(height + 0.16f, 0.128f, 0.133f, 0.06f, 0.1f, skin, true);
            Ring(height + 0.18f, 0.135f, 0.137f, 0.048f, 0.16f, hair, true);
            Ring(height + 0.246f + phase * 0.04f, 0.084f, 0.09f, 0.035f, 1.35f, hair * 1.25f, true);
            int top = _v.Count - FanRing.Length;
            for (int j = 1; j < FanRing.Length - 1; j++)
            {
                _t.Add(top); _t.Add(top + j); _t.Add(top + j + 1);
            }

            if (!raised) return;
            // Soft bend in the scarf. Its ends and arms share the upper body's bob.
            void Strip(Vector3 a, Vector3 b, Vector3 offset, Color tint)
            {
                int start = _v.Count;
                AddQuad(a, b, b + offset, a + offset, tint);
                for (int i = start; i < start + 4; i++) _uv[i] = motion;
            }
            float lift = height + 0.4f + phase * 0.08f;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var hand = At(sign * 0.292f, lift, 0.093f);
                Strip(At(sign * width * 0.69f, height - 0.13f, 0.097f), hand, right * (sign * 0.065f), skin);
                Strip(At(0, lift - 0.053f, 0.115f), hand, Vector3.up * 0.109f, scarf);
                Strip(hand, hand + right * (sign * 0.067f), Vector3.up * 0.109f, jersey);
            }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetColors(_c);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>مستطيل أفقي (للأرضية والظلال) بـuv من 0 لـ1.</summary>
        public static Mesh Quad(string name, float sizeX, float sizeZ)
        {
            float x = sizeX * 0.5f, z = sizeZ * 0.5f;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new List<Vector3> { new Vector3(-x, 0, -z), new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(x, 0, -z) });
            mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Transform Spawn(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }
    }
}
