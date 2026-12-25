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
        private static readonly Color IceApron = new Color(0.2f, 0.28f, 0.42f);   // ثلج مزرق بالظل حول ملعب الثلج (D-084: كان رمادي فاتح يشد العين)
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
            bool ice = theme.Kind == ArenaKind.Ice;   // D-080: نفس هيكل الكلاسيكي + أرض حجر بشقوق جليد + IceArenaDressing
            float hl = pitch.HalfLength.ToFloat(), hw = pitch.HalfWidth.ToFloat();
            float goalHalf = pitch.GoalHalfWidth.ToFloat(), goalH = pitch.GoalHeight.ToFloat(), goalD = pitch.GoalDepth.ToFloat();
            float W = hw * 2f;

            // السماء والأرض المحيطة
            var shapes = new PrototypeShapes();
            var sky = shapes.Create(PrototypeShapes.Kind.Sphere, "Sky", _root, Vector3.one * 700f, Color.white);
            sky.GetComponent<Renderer>().sharedMaterial = theme.CreateSkyMaterial();
            if (!fire)
                MeshBuilder.Spawn(_root, "Apron", MeshBuilder.Quad("Apron", 200f, 160f), ArtMaterials.Get(ArtMaterials.Lit, ice ? IceApron : Track)).position = new Vector3(0, -0.03f, 0);

            // العشب والعلامات
            var pitchMat = ArtMaterials.Create(ArtMaterials.Pitch, Color.white);
            if (fire)
            {
                // أرض صخر بركاني (ألواح بازلت مكسرة) بدل العشب: الشخصيات تبان فاتحة عليها، والخطوط دافية تلمع، والجمر في الأطراف بس
                pitchMat.SetFloat("_Rock", 1f);
                if (Game.Presentation.Match.DeviceTier.Low) pitchMat.EnableKeyword("_LOW");
                // A: الحجر الدافي (بني محمر)، B: البازلت البارد. مناطق كبيرة تخلط بينهم (D-076)
                pitchMat.SetColor("_RockA", new Color(0.42f, 0.29f, 0.22f));
                pitchMat.SetColor("_RockB", new Color(0.25f, 0.215f, 0.235f));
                pitchMat.SetColor("_LineColor", new Color(1f, 0.925f, 0.79f));
                pitchMat.SetFloat("_LineGlow", 1.02f);
                pitchMat.SetFloat("_Scorch", 0.35f);   // الشقوق الكبيرة عند الجدار أخف: الحمم صارت في كل الشقوق
                pitchMat.SetFloat("_SeamGlow", 1.05f);
                pitchMat.SetFloat("_SeamCalm", 0.55f);
            }
            else if (ice)
            {
                // أرض حجر أردوازي غامق بشقوق تتوهج أزرق جليدي (نفس شيدر النار بـ_Frozen، D-080)
                pitchMat.SetFloat("_Rock", 1f);
                if (Game.Presentation.Match.DeviceTier.Low) pitchMat.EnableKeyword("_LOW");
                pitchMat.SetFloat("_Frozen", 1f);
                pitchMat.SetColor("_RockA", new Color(0.33f, 0.39f, 0.47f));
                pitchMat.SetColor("_RockB", new Color(0.2f, 0.24f, 0.32f));
                pitchMat.SetColor("_LineColor", new Color(0.93f, 0.97f, 1f));
                pitchMat.SetColor("_EmberColor", new Color(0.3f, 0.75f, 1f));
                pitchMat.SetFloat("_LineGlow", 1.02f);
                pitchMat.SetFloat("_Scorch", 0.25f);
                pitchMat.SetFloat("_SeamGlow", 0.9f);
                pitchMat.SetFloat("_SeamCalm", 0.5f);
            }
            pitchMat.SetColor("_Home", kits[0].Primary);
            pitchMat.SetColor("_Away", kits[1].Primary);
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
                if (!ice) BuildBoards(hl, hw, goalHalf, kits);
                BuildFloodlights(hl, hw);
                if (ice) new IceArenaDressing(_root).Build(hl, hw, goalHalf, WallThickness, WallHeight, StandsDepth, StandsTop);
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
            postMat.SetFloat("_Surface", 3f);   // قوائم مطلية لامعة
            postMat.SetFloat("_Outline", 1.6f);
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
            var floor = MeshBuilder.Spawn(g, "GoalFloor", MeshBuilder.Quad("GoalFloor", goalD, goalHalf * 2f), ArtMaterials.Get(ArtMaterials.Lit, Color.Lerp(new Color(0.08f, 0.065f, 0.13f), kit.Primary, 0.42f)));
            floor.position = new Vector3(side * (hl + goalD * 0.5f), -0.004f, 0);

            // Recessed team fascia and corner sleeves. Keep the entire goal mouth clear.
            var trim = new MeshBuilder();
            var baseTone = new Color(0.055f, 0.065f, 0.115f);
            trim.AddBox(new Vector3(back + side * 0.12f, 0.22f, 0), new Vector3(0.20f, 0.44f, goalHalf * 2), baseTone);
            trim.AddBox(new Vector3(back, 0.32f, 0), new Vector3(0.055f, 0.13f, goalHalf * 2), kit.Primary);
            for (int s = -1; s <= 1; s += 2)
            {
                float edgeZ = s * goalHalf;
                trim.AddBox(new Vector3(x, 0.21f, edgeZ), new Vector3(0.27f, 0.42f, 0.27f), kit.Primary);
                trim.AddBox(new Vector3(x, 0.46f, edgeZ), new Vector3(0.26f, 0.05f, 0.26f), kit.Trim);
                trim.AddBox(new Vector3(back, bh, edgeZ * 0.5f), new Vector3(0.15f, 0.15f, goalHalf), kit.Primary);
                trim.AddBox(new Vector3((back + x) * 0.5f, 0.065f, edgeZ), new Vector3(goalD, 0.13f, 0.16f), kit.Primary);
            }
            var fascia = ArtMaterials.Create(ArtMaterials.VertexColor, Color.white);
            fascia.SetFloat("_Emission", 0.42f);
            MeshBuilder.Spawn(g, "GoalTrim", trim.Build("GoalTrim"), fascia);
        }

        /// <summary>
        /// مدرجات على الأربع جهات خلف المضمار، وكل كرسي فيه مشجع منخفض المضلعات بلون فريق.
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
                        if (s % 22 == 10 || rng.NextDouble() < 0.085) continue;   // كراسي فاضية: أطبع
                        float a = (s + 0.5f) * SeatSpacing - (length + row * RowDepth * 2f) * 0.5f;
                        Vector3 p = c + along * a + Vector3.up * y;
                        // المشجع يشجع الفريق اللي مرماه أقرب لكرسيه (مع خلطة)
                        int team = (p.x < 0 ? 0 : 1);
                        if (rng.NextDouble() < 0.12) team = 1 - team;
                        Color shirt = rng.NextDouble() < 0.8 ? kits[team].Primary : kits[team].Secondary;
                        float phase = (float)rng.NextDouble();
                        float shade = Mathf.Lerp(0.82f, 0.47f, row / (Rows - 1f)) * (0.79f + 0.21f * phase);
                        // Keep the team blocks visible behind the players without competing
                        // with their brighter kits. The upper rows fall into the shade.
                        shirt = Color.Lerp(new Color(0.14f, 0.135f, 0.20f), shirt, 0.59f) * shade;
                        var face = skin[rng.Next(skin.Length)] * (shade * 0.80f);
                        Color hair = (rng.NextDouble() < 0.83 ? new Color(0.106f, 0.078f, 0.1f)
                                                              : new Color(0.41f, 0.24f, 0.15f)) * shade;
                        float height = 0.47f + (float)rng.NextDouble() * 0.21f;
                        float width = 0.215f + (float)rng.NextDouble() * 0.075f;
                        var front = (-outward + along * (0.36f * phase - 0.18f)).normalized;
                        bool raised = !Game.Presentation.Match.DeviceTier.Low && rng.NextDouble() < 0.088;
                        crowd.AddSupporter(p, front, height, width, phase, shirt, face, hair, kits[team].Trim * shade, raised);
                    }
                }
                // الجدار الخلفي والسقف المضيء
                float far = start + Rows * RowDepth;
                Vector3 bc = origin + outward * (far + 0.3f);
                float topY = 0.9f + Rows * RowRise;
                bool fire = _theme.Kind == ArenaKind.Fire;
                steps.AddBox(bc + Vector3.up * (topY + 1.5f) * 0.5f, new Vector3(length + Rows * RowDepth * 2f, topY + 1.5f, 0.6f),
                    fire ? new Color(0.092f, 0.081f, 0.138f, 0.06f) : new Color(0.12f, 0.13f, 0.18f), yaw);
                if (fire)
                {
                    // Dark basalt parapet with narrow copper coping and recessed uprights.
                    float span = length + Rows * RowDepth * 2f;
                    var copper = new Color(0.38f, 0.18f, 0.088f, 0.19f);
                    steps.AddBox(bc + Vector3.up * (topY + 1.44f), new Vector3(span, 0.12f, 0.74f), copper, yaw);
                    steps.AddBox(bc + Vector3.up * (topY + 0.51f), new Vector3(span, 0.24f, 0.88f), new Color(0.14f, 0.12f, 0.17f, 0.03f), yaw);
                    int bays = Mathf.Max(1, Mathf.RoundToInt(span / 5f));
                    for (int j = 0; j < bays; j++)
                    {
                        var post = bc + along * (span * ((j + 0.5f) / bays - 0.5f)) - outward * 0.36f;
                        steps.AddBox(post + Vector3.up * (topY + 0.96f), new Vector3(0.34f, 1.12f, 0.29f), new Color(0.185f, 0.149f, 0.18f, 0.05f), yaw);
                    }
                }
                if (!fire) steps.AddBox(bc + Vector3.up * (topY + 1.6f), new Vector3(length + Rows * RowDepth * 2f, 0.12f, 0.7f),
                    _theme.Kind == ArenaKind.Ice ? new Color(0.78f, 0.9f, 1f) : new Color(0.95f, 0.85f, 0.6f), yaw);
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
            if (_theme.Kind == ArenaKind.Ice)   // حجر كحلي، وكل رابع درجة عليها ثلج (D-084)
                return row % 4 == 3 ? new Color(0.4f, 0.52f, 0.68f) : new Color(0.13f, 0.18f, 0.29f) * (0.92f + 0.12f * (row & 1));
            if (_theme.Kind != ArenaKind.Fire) return Concrete * (0.85f + 0.03f * (row & 1));
            float v = 0.122f + 0.021f * (row & 1);   // أفتح شوي: المدرجات كانت تبان سواد من كاميرا القائمة
            return new Color(v, v * 0.91f, v * 1.32f, row % 4 == 3 ? 0.17f : 0.025f);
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
