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
