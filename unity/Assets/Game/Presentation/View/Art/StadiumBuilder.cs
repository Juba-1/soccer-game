using System.Collections.Generic;
using Game.Simulation.Config;
using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>
    /// يبني الملعب كامل بالكود: العشب والعلامات، المرميين بشبكاتهم، المدرجات والجمهور، والسماء.
    /// الكلاسيكي: لوحات إعلانية مضيئة وأبراج إضاءة. ملعب النار: الزينة كلها في FireArenaDressing. عرض فقط.
    /// أبعاد اللعب من MatchConfig؛ أبعاد المناطق مقاسة من الأصلية (research/notes/04): نسبة من عرض الملعب.
    /// </summary>
    public sealed class StadiumBuilder
    {
        // نسب علامات الملعب من عرضه (مقاسة، mechanics-book §1)
        private const float BigBoxDepth = 0.23f, BigBoxWidth = 0.456f, SmallBoxDepth = 0.08f, SmallBoxWidth = 0.254f;
        private const float CenterCircle = 0.135f;
        private const float SpotOfBox = 0.667f, ArcOfBox = 0.555f;   // نقطة الجزاء والقوس نسبة لعمق المنطقة (مثل الملعب الحقيقي)

        public const float WallHeight = 1.2f;
        public const float WallThickness = 0.5f;
        private const float TrackWidth = 2.2f;
        private const int Rows = 11;
        private const float RowDepth = 0.85f, RowRise = 0.5f, SeatSpacing = 0.72f;

        private static readonly Color BoardBody = new Color(0.07f, 0.08f, 0.12f);
        private static readonly Color Concrete = new Color(0.33f, 0.35f, 0.4f);
        private static readonly Color Track = new Color(0.2f, 0.22f, 0.26f);
        private static readonly Color PostColor = new Color(0.97f, 0.97f, 0.97f);

        private readonly Transform _root;
        private Material _crowd;
        private ArenaTheme _theme = ArenaTheme.Classic;

        public StadiumBuilder(Transform parent) { _root = new GameObject("Stadium").transform; _root.SetParent(parent, false); }

        /// <summary>مادة الجمهور: الواجهة ترفع حماسهم بعد الهدف.</summary>
        public Material CrowdMaterial => _crowd;

        public void Build(PitchConfig pitch, TeamKit[] kits, ArenaTheme theme)
        {
            _theme = theme;
            bool fire = theme.Kind == ArenaKind.Fire;
            float hl = pitch.HalfLength.ToFloat(), hw = pitch.HalfWidth.ToFloat();
            float goalHalf = pitch.GoalHalfWidth.ToFloat(), goalH = pitch.GoalHeight.ToFloat(), goalD = pitch.GoalDepth.ToFloat();
            float W = hw * 2f;

            // السماء والأرض المحيطة
            var shapes = new PrototypeShapes();
            var sky = shapes.Create(PrototypeShapes.Kind.Sphere, "Sky", _root, Vector3.one * 700f, Color.white);
            sky.GetComponent<Renderer>().sharedMaterial = theme.CreateSkyMaterial();
            if (!fire)
                MeshBuilder.Spawn(_root, "Apron", MeshBuilder.Quad("Apron", 200f, 160f), ArtMaterials.Get(ArtMaterials.Lit, Track)).position = new Vector3(0, -0.03f, 0);

            // العشب والعلامات
            var pitchMat = ArtMaterials.Create(ArtMaterials.Pitch, Color.white);
            if (fire)
            {
                // أرض صخر بركاني (ألواح بازلت مكسرة) بدل العشب: الشخصيات تبان فاتحة عليها، والخطوط دافية تلمع، والجمر في الأطراف بس
                pitchMat.SetFloat("_Rock", 1f);
                if (Game.Presentation.Match.DeviceTier.Low) pitchMat.EnableKeyword("_LOW");
                pitchMat.SetColor("_RockA", new Color(0.4f, 0.29f, 0.22f));
                pitchMat.SetColor("_RockB", new Color(0.24f, 0.17f, 0.13f));
                pitchMat.SetColor("_LineColor", new Color(1f, 0.9f, 0.75f));
                pitchMat.SetFloat("_LineGlow", 1.12f);
                pitchMat.SetFloat("_Scorch", 0.6f);   // الشقوق الكبيرة عند الجدار أخف: الحمم صارت في كل الشقوق
                pitchMat.SetFloat("_SeamGlow", 1.3f);
            }
            float box = BigBoxDepth * W;
            pitchMat.SetVector("_Half", new Vector4(hl, hw, box * SpotOfBox, box * ArcOfBox));
            pitchMat.SetVector("_Box", new Vector4(box, BigBoxWidth * W * 0.5f, SmallBoxDepth * W, SmallBoxWidth * W * 0.5f));
            pitchMat.SetVector("_Circle", new Vector4(CenterCircle * W, 0f, 0.14f, hl / 6f));
            MeshBuilder.Spawn(_root, "Pitch", MeshBuilder.Quad("Pitch", hl * 2f + 1.2f, W + 1.2f), pitchMat).position = new Vector3(0, -0.005f, 0);

            for (int side = -1; side <= 1; side += 2) BuildGoal(side, hl, goalHalf, goalH, goalD, kits[side < 0 ? 0 : 1]);
            BuildStands(hl, hw, kits);
            if (fire)
            {
                new FireArenaDressing(_root).Build(hl, hw, goalHalf, WallThickness, WallHeight, TrackWidth, StandsDepth, StandsTop);
            }
            else
            {
                BuildBoards(hl, hw, goalHalf, kits);
                BuildFloodlights(hl, hw);
            }
        }

        /// <summary>عمق المدرجات من حد الملعب، وارتفاع آخر صف (للزينة حولها).</summary>
        public const float StandsDepth = WallThickness + TrackWidth + Rows * RowDepth;
        public const float StandsTop = 0.9f + Rows * RowRise;

        /// <summary>
        /// اللوحات حول الملعب (مكان الجدران في المحاكاة بالضبط): جسم غامق ووجه شاشة ملونة بألوان الفريقين.
        /// خلف المرمى اللوحة مقطوعة بعرض المرمى.
        /// </summary>
        private void BuildBoards(float hl, float hw, float goalHalf, TeamKit[] kits)
        {
            var mb = new MeshBuilder();
            float t = WallThickness, h = WallHeight;
            Color[] panels = { kits[0].Primary, new Color(0.95f, 0.95f, 0.98f), kits[1].Primary, new Color(1f, 0.75f, 0.15f) };
            void Run(Vector3 from, Vector3 to, Vector3 inward)
            {
                float len = Vector3.Distance(from, to);
                Vector3 dir = (to - from).normalized;
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                int count = Mathf.Max(1, Mathf.RoundToInt(len / 6f));
                float seg = len / count;
                for (int i = 0; i < count; i++)
                {
                    Vector3 c = from + dir * (seg * (i + 0.5f));
                    mb.AddBox(c + Vector3.up * (h * 0.5f), new Vector3(t, h, seg), BoardBody, yaw);
                    // الشاشة: لوحة ملونة على الوجه الداخلي، بخط أبيض فوق
                    Color col = panels[(i + Mathf.RoundToInt(c.x + c.z)) & 3];
                    mb.AddBox(c + inward * (t * 0.5f + 0.02f) + Vector3.up * (h * 0.52f), new Vector3(0.04f, h * 0.62f, seg - 0.25f), col, yaw);
                    mb.AddBox(c + inward * (t * 0.5f + 0.03f) + Vector3.up * (h * 0.52f), new Vector3(0.04f, 0.06f, (seg - 0.25f) * 0.55f), Color.white, yaw);
                }
            }
            float ox = hl + t * 0.5f, oz = hw + t * 0.5f;
            Run(new Vector3(-ox - t * 0.5f, 0, oz), new Vector3(ox + t * 0.5f, 0, oz), Vector3.back);
            Run(new Vector3(-ox - t * 0.5f, 0, -oz), new Vector3(ox + t * 0.5f, 0, -oz), Vector3.forward);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 inward = side < 0 ? Vector3.right : Vector3.left;
                Run(new Vector3(side * ox, 0, goalHalf), new Vector3(side * ox, 0, hw), inward);
                Run(new Vector3(side * ox, 0, -hw), new Vector3(side * ox, 0, -goalHalf), inward);
            }
            var mat = ArtMaterials.Create(ArtMaterials.VertexColor, Color.white);
            mat.SetFloat("_Emission", 0.35f);
            MeshBuilder.Spawn(_root, "Boards", mb.Build("Boards"), mat);
        }

        private void BuildGoal(int side, float hl, float goalHalf, float goalH, float goalD, TeamKit kit)
        {
            var g = new GameObject(side < 0 ? "GoalHome" : "GoalAway").transform;
            g.SetParent(_root, false);
            var shapes = new PrototypeShapes();
            float x = side * hl, back = side * (hl + goalD);
            const float r = 0.12f;
            var postMat = ArtMaterials.Get(ArtMaterials.Toon, _theme.Kind == ArenaKind.Fire ? new Color(1f, 0.93f, 0.85f) : PostColor);
            void Bar(Vector3 a, Vector3 b, float radius)
            {
                var t = shapes.Create(PrototypeShapes.Kind.Cylinder, "Bar", g, Vector3.one, PostColor);
                t.GetComponent<Renderer>().sharedMaterial = postMat;
                t.position = (a + b) * 0.5f;
                t.up = (b - a).normalized;
                t.localScale = new Vector3(radius * 2f, Vector3.Distance(a, b) + radius, radius * 2f);
            }
            for (int s = -1; s <= 1; s += 2) Bar(new Vector3(x, 0, s * goalHalf), new Vector3(x, goalH, s * goalHalf), r);
            Bar(new Vector3(x, goalH, -goalHalf), new Vector3(x, goalH, goalHalf), r);
            for (int s = -1; s <= 1; s += 2)
            {
                Bar(new Vector3(x, goalH, s * goalHalf), new Vector3(back, goalH * 0.8f, s * goalHalf), r * 0.45f);
                Bar(new Vector3(back, 0, s * goalHalf), new Vector3(back, goalH * 0.8f, s * goalHalf), r * 0.45f);
            }
            Bar(new Vector3(back, goalH * 0.8f, -goalHalf), new Vector3(back, goalH * 0.8f, goalHalf), r * 0.45f);

            // الشبكة: خلفية، سقف، جانبين. uv بالأمتار عشان المربعات متساوية
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int s0 = verts.Count;
                float u = Vector3.Distance(a, b), v = Vector3.Distance(a, d);
                verts.AddRange(new[] { a, b, c, d });
                uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(u, 0), new Vector2(u, v), new Vector2(0, v) });
                tris.AddRange(new[] { s0, s0 + 1, s0 + 2, s0, s0 + 2, s0 + 3 });
            }
            float bh = goalH * 0.8f;
            Panel(new Vector3(back, 0, -goalHalf), new Vector3(back, 0, goalHalf), new Vector3(back, bh, goalHalf), new Vector3(back, bh, -goalHalf));
            Panel(new Vector3(x, goalH, -goalHalf), new Vector3(x, goalH, goalHalf), new Vector3(back, bh, goalHalf), new Vector3(back, bh, -goalHalf));
            for (int s = -1; s <= 1; s += 2)
                Panel(new Vector3(x, 0, s * goalHalf), new Vector3(back, 0, s * goalHalf), new Vector3(back, bh, s * goalHalf), new Vector3(x, goalH, s * goalHalf));
            var net = new Mesh { name = "Net" };
            net.SetVertices(verts); net.SetUVs(0, uvs); net.SetTriangles(tris, 0); net.RecalculateNormals(); net.RecalculateBounds();
            MeshBuilder.Spawn(g, "Net", net, ArtMaterials.Get(ArtMaterials.Net, Color.white));

            // أرضية المرمى بلون الفريق الغامق (تبين مرمى مين)
            var floor = MeshBuilder.Spawn(g, "GoalFloor", MeshBuilder.Quad("GoalFloor", goalD, goalHalf * 2f), ArtMaterials.Get(ArtMaterials.Lit, kit.Primary * 0.35f + new Color(0.05f, 0.2f, 0.08f)));
            floor.position = new Vector3(side * (hl + goalD * 0.5f), -0.004f, 0);
        }

        /// <summary>
        /// مدرجات على الأربع جهات خلف المضمار، وكل كرسي فيه مشجع (صندوق جسم + رأس) بلون فريق.
        /// جمهور كل جهة يشجع الفريق اللي مرماه قريب منهم أكثر. كل هذا مجسم واحد.
        /// </summary>
        private void BuildStands(float hl, float hw, TeamKit[] kits)
        {
            var steps = new MeshBuilder();
            var crowd = new MeshBuilder();
            var rng = new System.Random(7);
            float start = WallThickness + TrackWidth;
            Color[] skin = { new Color(0.9f, 0.75f, 0.6f), new Color(0.75f, 0.55f, 0.4f), new Color(0.45f, 0.3f, 0.2f), new Color(0.3f, 0.2f, 0.14f) };

            void Side(Vector3 origin, Vector3 along, Vector3 outward, float length)
            {
                float yaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
                for (int row = 0; row < Rows; row++)
                {
                    float d = start + row * RowDepth;
                    float y = 0.9f + row * RowRise;
                    Vector3 c = origin + outward * (d + RowDepth * 0.5f);
                    steps.AddBox(c + Vector3.up * (y * 0.5f), new Vector3(length + row * RowDepth * 2f, y, RowDepth), StepColor(row), yaw);
                    int seats = Mathf.FloorToInt((length + row * RowDepth * 2f) / SeatSpacing);
                    for (int s = 0; s < seats; s++)
                    {
                        if (rng.NextDouble() < 0.1) continue;   // كراسي فاضية: أطبع
                        float a = (s + 0.5f) * SeatSpacing - (length + row * RowDepth * 2f) * 0.5f;
                        Vector3 p = c + along * a + Vector3.up * y;
                        // المشجع يشجع الفريق اللي مرماه أقرب لكرسيه (مع خلطة)
                        int team = (p.x < 0 ? 0 : 1);
                        if (rng.NextDouble() < 0.25) team = 1 - team;
                        Color shirt = rng.NextDouble() < 0.8 ? kits[team].Primary : kits[team].Secondary;
                        shirt *= 0.8f + (float)rng.NextDouble() * 0.3f;
                        float phase = (float)rng.NextDouble();
                        float bodyH = 0.5f + (float)rng.NextDouble() * 0.12f;
                        crowd.AddBox(p + Vector3.up * (bodyH * 0.5f), new Vector3(0.42f, bodyH, 0.3f), shirt, yaw, phase, 1f);
                        crowd.AddBox(p + Vector3.up * (bodyH + 0.13f), new Vector3(0.24f, 0.26f, 0.24f), skin[rng.Next(skin.Length)], yaw, phase, 1f);
                    }
                }
                // الجدار الخلفي والسقف المضيء
                float far = start + Rows * RowDepth;
                Vector3 bc = origin + outward * (far + 0.3f);
                float topY = 0.9f + Rows * RowRise;
                bool fire = _theme.Kind == ArenaKind.Fire;
                steps.AddBox(bc + Vector3.up * (topY + 1.5f) * 0.5f, new Vector3(length + Rows * RowDepth * 2f, topY + 1.5f, 0.6f),
                    fire ? new Color(0.1f, 0.08f, 0.09f, 0.35f) : new Color(0.12f, 0.13f, 0.18f), yaw);
                if (!fire) steps.AddBox(bc + Vector3.up * (topY + 1.6f), new Vector3(length + Rows * RowDepth * 2f, 0.12f, 0.7f), new Color(0.95f, 0.85f, 0.6f), yaw);
            }
            Side(new Vector3(0, 0, hw), Vector3.right, Vector3.forward, hl * 2f);
            Side(new Vector3(0, 0, -hw), Vector3.left, Vector3.back, hl * 2f);
            Side(new Vector3(hl, 0, 0), Vector3.back, Vector3.right, hw * 2f);
            Side(new Vector3(-hl, 0, 0), Vector3.forward, Vector3.left, hw * 2f);

            // ملعب النار: المدرجات صخر بازلت، وشقوق حمم خفيفة بين الصفوف (ألفا الرؤوس)
            var standsMat = _theme.Kind == ArenaKind.Fire ? ArtMaterials.Create(ArtMaterials.Rock, Color.white) : ArtMaterials.Create(ArtMaterials.VertexColor, Color.white);
            MeshBuilder.Spawn(_root, "Stands", steps.Build("Stands"), standsMat);
            _crowd = ArtMaterials.Create(ArtMaterials.VertexColor, Color.white);
            MeshBuilder.Spawn(_root, "Crowd", crowd.Build("Crowd"), _crowd);
        }

        private Color StepColor(int row)
        {
            if (_theme.Kind != ArenaKind.Fire) return Concrete * (0.85f + 0.03f * (row & 1));
            float v = 0.13f + 0.02f * (row & 1);
            return new Color(v * 1.08f, v * 0.9f, v * 0.92f, (row % 3 == 2) ? 0.55f : 0.08f);
        }

        private void BuildFloodlights(float hl, float hw)
        {
            var mb = new MeshBuilder();
            float far = WallThickness + TrackWidth + Rows * RowDepth + 2f;
            var glowMat = ArtMaterials.Create(ArtMaterials.Unlit, new Color(1f, 0.95f, 0.8f, 0.55f));
            glowMat.SetFloat("_Radial", 1f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var b = new Vector3(sx * (hl + far), 0, sz * (hw + far));
                    const float height = 24f;
                    mb.AddBox(b + Vector3.up * height * 0.5f, new Vector3(0.7f, height, 0.7f), new Color(0.3f, 0.32f, 0.36f));
                    float yaw = Mathf.Atan2(-b.x, -b.z) * Mathf.Rad2Deg;
                    Vector3 head = b + Vector3.up * height;
                    mb.AddBox(head, new Vector3(5f, 2.6f, 0.6f), new Color(0.15f, 0.16f, 0.2f), yaw);
                    for (int i = 0; i < 4; i++)
                        for (int j = 0; j < 2; j++)
                        {
                            Vector3 lamp = head + Quaternion.Euler(0, yaw, 0) * new Vector3((i - 1.5f) * 1.15f, (j - 0.5f) * 1.15f, 0.32f);
                            mb.AddBox(lamp, new Vector3(0.95f, 0.95f, 0.1f), new Color(1f, 0.97f, 0.85f), yaw);
                        }
                    var glow = MeshBuilder.Spawn(_root, "FloodGlow", MeshBuilder.Quad("Glow", 14f, 14f), glowMat);
                    glow.position = head + (Vector3.zero - b).normalized * 0.6f;
                    glow.rotation = Quaternion.FromToRotation(Vector3.up, (Vector3.zero - b).normalized);   // يطالع الملعب
                }
            var mat = ArtMaterials.Create(ArtMaterials.VertexColor, Color.white);
            mat.SetFloat("_Emission", 0.6f);
            MeshBuilder.Spawn(_root, "Floodlights", mb.Build("Floodlights"), mat);
        }
    }
}
