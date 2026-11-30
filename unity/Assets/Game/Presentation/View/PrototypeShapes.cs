using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.View
{
    /// <summary>
    /// أشكال النموذج الأولي (صندوق، كرة، أسطوانة) نبنيها بالكود بدل GameObject.CreatePrimitive،
    /// لأن CreatePrimitive يضيف مصادم فيزياء (ممنوعة عندنا ومو موجودة في البناء)
    /// ويعتمد على شيدر Unity الافتراضي اللي ينحذف من نسخة الويب.
    /// كل الأشكال بحجم 1 (من -0.5 إلى 0.5) وتتكبر بالـscale.
    /// </summary>
    public sealed class PrototypeShapes
    {
        public enum Kind { Box, Sphere, Cylinder }

        private const string ShaderName = "Game/PrototypeLit";
        private const int SphereSegments = 16;
        private const int CylinderSegments = 20;

        private readonly Mesh _box = BuildBox();
        private readonly Mesh _sphere = BuildSphere(SphereSegments);
        private readonly Mesh _cylinder = BuildCylinder(CylinderSegments);
        private readonly Shader _shader;
        private readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();

        public PrototypeShapes()
        {
            _shader = Shader.Find(ShaderName);
            if (_shader == null) Debug.LogError($"PrototypeShapes: shader '{ShaderName}' not found in build.");
        }

        public Transform Create(Kind kind, string name, Transform parent, Vector3 scale, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = MeshFor(kind);
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(color);
            return go.transform;
        }

        private Mesh MeshFor(Kind kind)
        {
            switch (kind)
            {
                case Kind.Sphere: return _sphere;
                case Kind.Cylinder: return _cylinder;
                default: return _box;
            }
        }

        private Material MaterialFor(Color color)
        {
            if (_materials.TryGetValue(color, out var m)) return m;
            m = new Material(_shader) { color = color };
            _materials.Add(color, m);
            return m;
        }

        private static Mesh BuildBox()
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var n in dirs)
            {
                // محورين عموديين على الوجه، بترتيب يخلي الوجه يطالع برا
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(n, u);
                int start = verts.Count;
                verts.Add((n - u - v) * 0.5f);
                verts.Add((n - u + v) * 0.5f);
                verts.Add((n + u + v) * 0.5f);
                verts.Add((n + u - v) * 0.5f);
                for (int k = 0; k < 4; k++) normals.Add(n);
                // Unity: الوجه الأمامي = Cross(b-a, c-a) يطالع برا
                tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
            return Finish("ProtoBox", verts, normals, tris);
        }

        private static Mesh BuildSphere(int segments)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            int rings = segments / 2;
            for (int r = 0; r <= rings; r++)
            {
                float phi = Mathf.PI * r / rings;
                for (int s = 0; s <= segments; s++)
                {
                    float theta = 2f * Mathf.PI * s / segments;
                    var n = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    verts.Add(n * 0.5f);
                    normals.Add(n);
                }
            }
            int row = segments + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * row + s, b = a + row;
                    tris.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            }
            return Finish("ProtoSphere", verts, normals, tris);
        }

        private static Mesh BuildCylinder(int segments)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();

            // الجوانب
            for (int s = 0; s <= segments; s++)
            {
                float theta = 2f * Mathf.PI * s / segments;
                var n = new Vector3(Mathf.Cos(theta), 0f, Mathf.Sin(theta));
                verts.Add(n * 0.5f + Vector3.down * 0.5f); normals.Add(n);
                verts.Add(n * 0.5f + Vector3.up * 0.5f); normals.Add(n);
            }
            for (int s = 0; s < segments; s++)
            {
                int a = s * 2;
                tris.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
            }

            // الغطاء العلوي والسفلي
            for (int cap = 0; cap < 2; cap++)
            {
                float y = cap == 0 ? 0.5f : -0.5f;
                var n = cap == 0 ? Vector3.up : Vector3.down;
                int center = verts.Count;
                verts.Add(new Vector3(0f, y, 0f)); normals.Add(n);
                for (int s = 0; s <= segments; s++)
                {
                    float theta = 2f * Mathf.PI * s / segments;
                    verts.Add(new Vector3(Mathf.Cos(theta) * 0.5f, y, Mathf.Sin(theta) * 0.5f)); normals.Add(n);
                }
                for (int s = 0; s < segments; s++)
                {
                    int a = center + 1 + s;
                    if (cap == 0) tris.AddRange(new[] { center, a + 1, a });
                    else tris.AddRange(new[] { center, a, a + 1 });
                }
            }
            return Finish("ProtoCylinder", verts, normals, tris);
        }

        private static Mesh Finish(string name, List<Vector3> verts, List<Vector3> normals, List<int> tris)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
