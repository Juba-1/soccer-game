using System.Collections.Generic;
using Game.Presentation.Match;
using Game.Presentation.View.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.View.Fx
{
    /// <summary>
    /// بلورات جليد تطلع من الأرض (D-080): التسديدة الخارقة لفريق الثلج تخلي ورا الكرة خط بلورات حادة،
    /// تطلع بسرعة مع ارتداد بسيط، توقف لحظة، وبعدين تتكسر شظايا وتنزل وتختفي (أقل من ثانية).
    /// كلها مجسم واحد يتبنى كل إطار (رسمة وحدة)، بدون تصادم وبدون أي أثر على اللعب.
    /// الأشكال تتولد بالكود (منشور مدبب بأوجه مسطحة)، فما فيه ملفات.
    /// </summary>
    internal sealed class CrystalField : MonoBehaviour
    {
        private struct Crystal
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale;        // x,z العرض، y الطول
            public int Variant;
            public float Age, Delay, Stand, Life;
            public bool Shattered;
        }

        /// <summary>لحظة تكسر بلورة: المنادي يطلق الشظايا (VfxDirector)، عشان كل الجزيئات تمر من ParticleKit.</summary>
        public System.Action<Vector3, float> Shatter;

        private const int Variants = 4;
        private const float GrowTime = 0.11f;
        private const float SinkTime = 0.14f;

        private Crystal[] _pool;
        private int _count;
        // أشكال البلورات: تتبنى مرة وحدة لكل اللعبة (بذرة ثابتة)
        private static List<Vector3>[] _tplPos, _tplNormal, _tplBary;
        private static List<Vector2>[] _tplUv;

        private static void EnsureTemplates()
        {
            if (_tplPos != null) return;
            _tplPos = new List<Vector3>[Variants]; _tplNormal = new List<Vector3>[Variants];
            _tplBary = new List<Vector3>[Variants]; _tplUv = new List<Vector2>[Variants];
            var rng = new System.Random(80);
            for (int v = 0; v < Variants; v++) BuildTemplate(v, rng);
        }

        private readonly List<Vector3> _pos = new List<Vector3>(4096);
        private readonly List<Vector3> _normals = new List<Vector3>(4096);
        private readonly List<Vector2> _uv = new List<Vector2>(4096);
        private readonly List<Vector3> _bary = new List<Vector3>(4096);
        private readonly List<Color32> _colors = new List<Color32>(4096);
        private readonly List<int> _indices = new List<int>(4096);
        private Mesh _mesh;
        private MeshRenderer _renderer;

        public int Active => _count;

        public static CrystalField Create(Transform parent)
        {
            var go = new GameObject("IceCrystals");
            go.transform.SetParent(parent, false);
            var field = go.AddComponent<CrystalField>();
            field._pool = new Crystal[DeviceTier.Low ? 40 : 110];
            field._mesh = new Mesh { name = "Ice crystals" };
            field._mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = field._mesh;
            field._renderer = go.AddComponent<MeshRenderer>();
            field._renderer.sharedMaterial = new Material(ArtMaterials.Find("Game/Crystal")) { renderQueue = 3060 };
            field._renderer.shadowCastingMode = ShadowCastingMode.Off;
            field._renderer.receiveShadows = false;
            field._renderer.enabled = false;
            EnsureTemplates();
            return field;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_renderer != null && _renderer.sharedMaterial != null) Destroy(_renderer.sharedMaterial);
        }

        public void Clear() => _count = 0;

        /// <summary>
        /// بلورة وحدة: من نقطة على الأرض، مايلة لبرا (side) ولورا (back)، بطول height.
        /// delay: كم تنتظر قبل ما تطلع (الخط يطلع ورا الكرة بالترتيب). stand: كم توقف قبل التكسر.
        /// </summary>
        public void Spawn(Vector3 ground, Vector3 lean, float height, float width, float delay, float stand)
        {
            if (!GameSession.Has(VisualFx.Particles) || height < 0.05f) return;
            if (_count >= _pool.Length)
            {
                // الممتلئ: نشيل أقدم وحدة (الأقدم غالباً تتكسر أصلاً)
                System.Array.Copy(_pool, 1, _pool, 0, _pool.Length - 1);
                _count = _pool.Length - 1;
            }
            Vector3 up = (Vector3.up + lean).normalized;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up);
            _pool[_count++] = new Crystal
            {
                Position = new Vector3(ground.x, -0.12f * height, ground.z),
                Rotation = rot,
                Scale = new Vector3(width * Random.Range(0.85f, 1.15f), height, width * Random.Range(0.75f, 1.05f)),
                Variant = Random.Range(0, Variants),
                Age = -delay, Delay = delay, Stand = stand, Life = GrowTime + stand + SinkTime,
            };
        }

        public void Tick(float dt)
        {
            _pos.Clear(); _normals.Clear(); _uv.Clear(); _bary.Clear(); _colors.Clear(); _indices.Clear();
            int w = 0;
            for (int i = 0; i < _count; i++)
            {
                ref Crystal c = ref _pool[i];
                c.Age += dt;
                if (c.Age >= c.Life) continue;   // انتهت: تنشال
                if (c.Age >= 0f) Append(ref c);
                _pool[w++] = c;
            }
            _count = w;
            _renderer.enabled = _indices.Count != 0;
            if (!_renderer.enabled) return;
            _mesh.Clear(false);
            _mesh.SetVertices(_pos);
            _mesh.SetNormals(_normals);
            _mesh.SetUVs(0, _uv);
            _mesh.SetUVs(1, _bary);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_indices, 0, true);
        }

        private void Append(ref Crystal c)
        {
            float t = c.Age;
            float grow, alpha = 1f, whiten = 0f;
            if (t < GrowTime)
            {
                // طلوع سريع مع ارتداد (easeOutBack)، وأبيض شوي لحظة الطلوع
                float u = t / GrowTime;
                const float s = 2.2f;
                float k = u - 1f;
                grow = 1f + (s + 1f) * k * k * k + s * k * k;
                whiten = 1f - u;
            }
            else if (t < GrowTime + c.Stand)
            {
                grow = 1f;
            }
            else
            {
                // تكسر: شظايا مرة وحدة، والبلورة تنزل في الأرض وتختفي
                if (!c.Shattered)
                {
                    c.Shattered = true;
                    Shatter?.Invoke(c.Position + c.Rotation * new Vector3(0f, c.Scale.y * 0.55f, 0f), c.Scale.y);
                }
                float u = Mathf.Clamp01((t - GrowTime - c.Stand) / SinkTime);
                grow = 1f - 0.35f * u;
                alpha = 1f - u * u;
                whiten = 0.6f * (1f - u);
            }
            Vector3 scale = new Vector3(c.Scale.x * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(grow)), c.Scale.y * grow, c.Scale.z * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(grow)));
            Vector3 sink = c.Shattered ? Vector3.down * (c.Scale.y * 0.4f * Mathf.Clamp01((t - GrowTime - c.Stand) / SinkTime)) : Vector3.zero;
            // الرأس: r = وميض أبيض (لحظة الطلوع والتكسر)، a = الظهور
            var col = new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(whiten) * 255f), 0, 0, (byte)Mathf.RoundToInt(alpha * 255f));
            var tp = _tplPos[c.Variant];
            var tn = _tplNormal[c.Variant];
            var tu = _tplUv[c.Variant];
            var tb = _tplBary[c.Variant];
            int baseIndex = _pos.Count;
            for (int v = 0; v < tp.Count; v++)
            {
                Vector3 p = tp[v];
                _pos.Add(c.Position + sink + c.Rotation * Vector3.Scale(p, scale));
                _normals.Add(c.Rotation * tn[v]);
                _uv.Add(tu[v]);
                _bary.Add(tb[v]);
                _colors.Add(col);
                _indices.Add(baseIndex + v);
            }
        }

        // ---------- الأشكال ----------

        /// <summary>
        /// مجسم ثابت من بلورات (زينة ملعب الثلج): نفس الأشكال، بس تتبنى مرة وحدة.
        /// كل عنصر: موقع القاعدة، الدوران، والحجم (x,z عرض، y طول).
        /// </summary>
        public static Mesh BuildStatic(System.Collections.Generic.IList<(Vector3 pos, Quaternion rot, Vector3 scale)> items, int seed)
        {
            EnsureTemplates();
            var rng = new System.Random(seed);
            var pos = new List<Vector3>(); var nor = new List<Vector3>(); var uv = new List<Vector2>(); var bary = new List<Vector3>();
            var col = new List<Color32>(); var idx = new List<int>();
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                int variant = rng.Next(Variants);
                var tp = _tplPos[variant];
                for (int k = 0; k < tp.Count; k++)
                {
                    idx.Add(pos.Count);
                    pos.Add(it.pos + it.rot * Vector3.Scale(tp[k], it.scale));
                    nor.Add(it.rot * _tplNormal[variant][k]);
                    uv.Add(_tplUv[variant][k]);
                    bary.Add(_tplBary[variant][k]);
                    col.Add(new Color32(0, 0, 0, 255));
                }
            }
            var mesh = new Mesh { name = "Ice spires" };
            if (pos.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(pos);
            mesh.SetNormals(nor);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, bary);
            mesh.SetColors(col);
            mesh.SetTriangles(idx, 0, true);
            return mesh;
        }

        /// <summary>
        /// منشور مدبب: قاعدة (أضلاع 5-6) ← وسط أعرض شوي ومزاح ← رأس حاد. كل وجه له رؤوسه ونورمال مسطح.
        /// الارتفاع 1 والعرض ~1 (يتكبر بـScale). شكل حاد مثل البلورة في رسومات علي.
        /// </summary>
        private static void BuildTemplate(int variant, System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            int sides = variant % 2 == 0 ? 5 : 6;
            var pos = new List<Vector3>(); var nor = new List<Vector3>(); var uv = new List<Vector2>(); var bary = new List<Vector3>();
            var ring0 = new Vector3[sides];
            var ring1 = new Vector3[sides];
            float midH = 0.5f + 0.2f * R();
            Vector3 midShift = new Vector3((R() - 0.5f) * 0.12f, 0f, (R() - 0.5f) * 0.12f);
            for (int s = 0; s < sides; s++)
            {
                float a = (s + (R() - 0.5f) * 0.35f) / sides * Mathf.PI * 2f;
                float r0 = 0.42f * (0.8f + 0.3f * R());
                float r1 = 0.5f * (0.8f + 0.3f * R());
                ring0[s] = new Vector3(Mathf.Cos(a) * r0, 0f, Mathf.Sin(a) * r0);
                ring1[s] = new Vector3(Mathf.Cos(a) * r1, midH + (R() - 0.5f) * 0.12f, Mathf.Sin(a) * r1) + midShift;
            }
            Vector3 tip = new Vector3((R() - 0.5f) * 0.18f, 1f, (R() - 0.5f) * 0.18f);
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                float f = R();
                // جانب: مربع بين القاعدة والوسط (مثلثين، القطر مخفي)
                Quad(ring0[s], ring0[n], ring1[n], ring1[s], f, pos, nor, uv, bary);
                // رأس: مثلث للقمة
                Tri(ring1[s], ring1[n], tip, R(), pos, nor, uv, bary);
            }
            _tplPos[variant] = pos; _tplNormal[variant] = nor; _tplUv[variant] = uv; _tplBary[variant] = bary;
        }

        private static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float facet,
            List<Vector3> pos, List<Vector3> nor, List<Vector2> uv, List<Vector3> bary)
        {
            // ترتيب المثلث بحيث الوجه يطالع لبرا (Unity: مع عقارب الساعة من برا)
            Vector3 n = Vector3.Cross(d - a, b - a).normalized;
            // المثلث 1: a d b ، القطر d-b: المكون x (مقابل a) = 1 على كل الرؤوس فيختفي
            Add(a, n, facet, new Vector3(1, 0, 0), pos, nor, uv, bary);
            Add(d, n, facet, new Vector3(1, 1, 0), pos, nor, uv, bary);
            Add(b, n, facet, new Vector3(1, 0, 1), pos, nor, uv, bary);
            // المثلث 2: b d c ، القطر b-d: المكون z (مقابل c) = 1
            Add(b, n, facet, new Vector3(1, 0, 1), pos, nor, uv, bary);
            Add(d, n, facet, new Vector3(0, 1, 1), pos, nor, uv, bary);
            Add(c, n, facet, new Vector3(0, 0, 1), pos, nor, uv, bary);
        }

        private static void Tri(Vector3 a, Vector3 b, Vector3 c, float facet,
            List<Vector3> pos, List<Vector3> nor, List<Vector2> uv, List<Vector3> bary)
        {
            Vector3 n = Vector3.Cross(c - a, b - a).normalized;
            Add(a, n, facet, new Vector3(1, 0, 0), pos, nor, uv, bary);
            Add(c, n, facet, new Vector3(0, 1, 0), pos, nor, uv, bary);
            Add(b, n, facet, new Vector3(0, 0, 1), pos, nor, uv, bary);
        }

        private static void Add(Vector3 p, Vector3 n, float facet, Vector3 b,
            List<Vector3> pos, List<Vector3> nor, List<Vector2> uv, List<Vector3> bary)
        {
            pos.Add(p); nor.Add(n); uv.Add(new Vector2(p.y, facet)); bary.Add(b);
        }
    }
}
