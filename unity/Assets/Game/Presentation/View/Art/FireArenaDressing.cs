using Game.Presentation.View.Fx;
using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>
    /// زينة ملعب النار (البركان، ملعب البراكين الحمر): جدار أوبسيديان بحافة حمم بدل اللوحات، خندق حمم حول الملعب،
    /// أرض حمم بين المدرجات والجروف، جروف وبركان من Blender (tools/art/build_fire_arena.py)، أعمدة صخر فوقها مشاعل،
    /// ألسنة نار فوق المدرجات، وجمر يطير في الجو. عرض فقط، وأبعاد اللعب ما تتغير (D-042).
    /// </summary>
    public sealed class FireArenaDressing
    {
        private const string ModelFolder = "Arenas/Fire/";
        private static readonly Color Obsidian = new Color(0.07f, 0.055f, 0.065f, 0.18f);

        private readonly Transform _root;

        public FireArenaDressing(Transform parent)
        {
            _root = new GameObject("FireArena").transform;
            _root.SetParent(parent, false);
        }

        public void Build(float hl, float hw, float goalHalf, float wallT, float wallH, float track, float standsDepth, float standsTop)
        {
            BuildWalls(hl, hw, goalHalf, wallT, wallH);
            BuildLavaMoat(hl, hw, wallT, track);
            BuildLavaField();
            var rock = ArtMaterials.Create(ArtMaterials.Rock, Color.white);
            Place("FireCliffs", rock, Vector3.zero, 0f);
            var volcanoRock = ArtMaterials.Create(ArtMaterials.Rock, Color.white);
            volcanoRock.SetFloat("_CrackIntensity", 3.2f);
            Place("FireVolcano", volcanoRock, new Vector3(-25f, -4f, 185f), 20f);
            BuildSpires(hl, hw, standsDepth, rock);
            BuildStandFlames(hl, hw, standsDepth, standsTop);
            BuildEmbers(hl, hw);
        }

        /// <summary>جدار أوبسيديان مكان الجدار في المحاكاة بالضبط، وفوقه شريط حمم يمشي.</summary>
        private void BuildWalls(float hl, float hw, float goalHalf, float t, float h)
        {
            var body = new MeshBuilder();
            var rim = new MeshBuilder();
            var inlays = new MeshBuilder();
            var bronze = new Color(0.64f, 0.29f, 0.145f);
            var brass = new Color(0.95f, 0.57f, 0.205f);
            var steel = new Color(0.17f, 0.145f, 0.21f);
            void Run(Vector3 from, Vector3 to)
            {
                float len = Vector3.Distance(from, to);
                Vector3 dir = (to - from).normalized;
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                int count = Mathf.Max(1, Mathf.RoundToInt(len / 4f));
                float seg = len / count;
                for (int i = 0; i < count; i++)
                {
                    Vector3 c = from + dir * (seg * (i + 0.5f));
                    // كتل بارتفاعات مختلفة شوي، وبينها شقوق تلمع (ألفا)
                    float hh = h * (0.92f + 0.08f * Mathf.PerlinNoise(c.x * 0.3f, c.z * 0.3f));
                    // A low camera-side rail keeps the ball and the player's boots visible at the wall.
                    if (c.z < -hw && Mathf.Abs(dir.x) > .5f) hh *= .19f;
                    body.AddBox(c + Vector3.up * (hh * 0.5f), new Vector3(t, hh, seg - 0.06f), Obsidian, yaw);
                    body.AddBox(c + Vector3.up * (hh * 0.5f) + dir * (seg * 0.5f), new Vector3(t * 0.7f, hh * 0.95f, 0.08f), new Color(0.2f, 0.06f, 0.03f, 1f), yaw);
                    rim.AddBox(c + Vector3.up * (hh + 0.04f), new Vector3(t * 0.52f, 0.085f, seg - 0.13f), Color.white, yaw);

                    // Recessed metal plates with a split mountain insignia. All panels
                    // share one draw and stay within the original wall silhouette.
                    Vector3 inward = Mathf.Abs(dir.x) > 0.5f ? Vector3.back * Mathf.Sign(c.z) : Vector3.left * Mathf.Sign(c.x);
                    Vector3 across = Vector3.Cross(Vector3.up, inward);
                    Vector3 face = c + inward * (t * 0.5f + 0.008f);
                    Vector3 P(float u, float v) => face + across * u + Vector3.up * (v * hh);
                    float w = seg * 0.43f;
                    inlays.AddQuad(P(-w, 0.21f), P(w, 0.21f), P(w - 0.22f, 0.76f), P(-w + 0.22f, 0.76f), steel);
                    face += inward * 0.01f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        inlays.AddQuad(P(0f, 0.58f), P(s * 0.4f, 0.30f), P(s * 0.60f, 0.30f), P(0f, 0.78f), s < 0 ? bronze : brass);
                        inlays.AddQuad(P(s * 0.64f, 0.45f), P(s * (w - 0.08f), 0.45f), P(s * (w - 0.12f), 0.54f), P(s * 0.78f, 0.54f), bronze);
                    }
                }
            }
            float ox = hl + t * 0.5f, oz = hw + t * 0.5f;
            Run(new Vector3(-ox - t * 0.5f, 0, oz), new Vector3(ox + t * 0.5f, 0, oz));
            Run(new Vector3(-ox - t * 0.5f, 0, -oz), new Vector3(ox + t * 0.5f, 0, -oz));
            for (int side = -1; side <= 1; side += 2)
            {
                Run(new Vector3(side * ox, 0, goalHalf), new Vector3(side * ox, 0, hw));
                Run(new Vector3(side * ox, 0, -hw), new Vector3(side * ox, 0, -goalHalf));
            }
            MeshBuilder.Spawn(_root, "Walls", body.Build("Walls"), ArtMaterials.Create(ArtMaterials.Rock, Color.white));
            var metal = ArtMaterials.Create(ArtMaterials.VertexColor, Color.white);
            metal.SetFloat("_Emission", 0.24f);
            MeshBuilder.Spawn(_root, "BronzeInlays", inlays.Build("BronzeInlays"), metal);
            var rimMat = LavaMaterial(crust: 0.26f, intensity: 1.58f, flow: new Vector4(1f, 0.3f, 0.6f, 0.9f));
            MeshBuilder.Spawn(_root, "WallLava", rim.Build("WallLava"), rimMat);
        }

        /// <summary>خندق حمم ضيق بين الجدار والمدرجات (مكان المضمار في الكلاسيكي).</summary>
        private void BuildLavaMoat(float hl, float hw, float t, float track)
        {
            var mb = new MeshBuilder();
            float inX = hl + t, inZ = hw + t, outX = inX + track, outZ = inZ + track;
            const float y = -0.15f;
            void Ring(float x0, float z0, float x1, float z1)
            {
                // أربع شرائح حول الملعب (مستطيل مفرغ)
                mb.AddQuad(new Vector3(-x1, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(-x1, y, z1), Color.white);
                mb.AddQuad(new Vector3(-x1, y, -z1), new Vector3(x1, y, -z1), new Vector3(x1, y, -z0), new Vector3(-x1, y, -z0), Color.white);
                mb.AddQuad(new Vector3(x0, y, -z0), new Vector3(x1, y, -z0), new Vector3(x1, y, z0), new Vector3(x0, y, z0), Color.white);
                mb.AddQuad(new Vector3(-x1, y, -z0), new Vector3(-x0, y, -z0), new Vector3(-x0, y, z0), new Vector3(-x1, y, z0), Color.white);
            }
            Ring(inX, inZ, outX, outZ);
            MeshBuilder.Spawn(_root, "LavaMoat", mb.Build("LavaMoat"), LavaMaterial(crust: 0.68f, intensity: 1.04f, flow: new Vector4(1f, 0.2f, 0.45f, 0.35f)));
        }

        /// <summary>أرض حمم كبيرة تحت كل شي: تبان بين المدرجات والجروف، أغلبها قشرة سودا وشقوق تلمع.</summary>
        private void BuildLavaField()
        {
            var field = MeshBuilder.Spawn(_root, "LavaField", MeshBuilder.Quad("LavaField", 320f, 320f),
                LavaMaterial(crust: 0.75f, intensity: 2.2f, flow: new Vector4(0.3f, 1f, 0.12f, 0.08f)));
            field.position = new Vector3(0f, -0.8f, 0f);
        }

        private static Material LavaMaterial(float crust, float intensity, Vector4 flow)
        {
            var m = ArtMaterials.Create(ArtMaterials.Lava, Color.white);
            m.SetFloat("_Crust", crust);
            m.SetFloat("_Intensity", intensity);
            m.SetVector("_Flow", flow);
            return m;
        }

        /// <summary>مجسم من Blender بمادة اللعبة (المواد المستوردة ما نستخدمها).</summary>
        private Transform Place(string model, Material material, Vector3 position, float yaw)
        {
            var prefab = Resources.Load<GameObject>(ModelFolder + model);
            if (prefab == null) { Debug.LogError($"FireArenaDressing: model '{model}' missing."); return null; }
            var t = Object.Instantiate(prefab, _root, false).transform;
            t.name = model;
            t.localPosition = position;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return t;
        }

        /// <summary>أعمدة صخر عند الزوايا الأربع وجنب خط النص، وفوق كل واحد شعلة كبيرة وجمر.</summary>
        private void BuildSpires(float hl, float hw, float standsDepth, Material rock)
        {
            // الزوايا ورا المدرجات (ما تغطي الملعب عن الكاميرا)، واثنين ورا المرميين
            float cx = hl + standsDepth + 2f, cz = hw + standsDepth + 2f;
            var spots = new[]
            {
                new Vector3(-cx, 0f, cz), new Vector3(cx, 0f, cz), new Vector3(-cx, 0f, -cz), new Vector3(cx, 0f, -cz),
                new Vector3(-(hl + standsDepth + 4f), 0f, 0f), new Vector3(hl + standsDepth + 4f, 0f, 0f),
            };
            var sparkMat = ParticleKit.MakeMaterial(ParticleShape.Soft, true, 3f, 0.45f);
            int i = 0;
            foreach (var p in spots)
            {
                var spire = Place("FireSpire", rock, p, i * 47f);
                bool big = i >= 4;
                float scale = big ? 1.6f : 1.4f;
                if (spire != null) spire.localScale = Vector3.one * scale;
                float top = 6.2f * scale;
                Flame(p + Vector3.up * top, 3f * scale, 5.2f * scale, i);
                RisingSparks(sparkMat, p + Vector3.up * (top + 1f));
                i++;
            }
        }

        /// <summary>ألسنة نار على طول أعلى المدرجات البعيدة (اللي تبان ورا الملعب من الكاميرا).</summary>
        private void BuildStandFlames(float hl, float hw, float standsDepth, float standsTop)
        {
            float z = hw + standsDepth + 0.3f;
            for (int k = -3; k <= 3; k++)
            {
                Vector3 p = new Vector3(k * (hl * 2f / 7f), standsTop + 1.5f, z);
                Flame(p, 2.2f, 3.6f, 10 + k);
            }
        }

        private void Flame(Vector3 position, float width, float height, int seed)
        {
            var quad = new Mesh { name = "FlameQuad" };
            quad.SetVertices(new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) });
            quad.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            quad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            // الحدود كبيرة لأن الشيدر يلف المستطيل لوجه الكاميرا (ما ينقص من الرسم وهو داخل الشاشة)
            quad.bounds = new Bounds(Vector3.up * 0.5f, Vector3.one * 2f);
            var m = ArtMaterials.Create(ArtMaterials.Flame, Color.white);
            m.SetFloat("_Seed", seed * 1.37f);
            var t = MeshBuilder.Spawn(_root, "Flame", quad, m);
            t.position = position;
            t.localScale = new Vector3(width, height, 1f);
        }

        /// <summary>شرار يطلع من الشعلة ويتلاشى.</summary>
        private void RisingSparks(Material material, Vector3 position)
        {
            var ps = ParticleKit.Create(_root, "Sparks", material, 80);
            ps.transform.position = position;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startColor = new Color(1f, 0.6f, 0.2f);
            main.gravityModifier = -0.15f;
            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = Game.Presentation.Match.DeviceTier.Scale(14f, 0.5f);
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.8f;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 1.2f;
            noise.frequency = 0.6f;
            noise.scrollSpeed = 0.4f;
            ParticleKit.FadeOverLife(ps, 1f, 0.2f, ParticleKit.Heat());
            ps.Play();
        }

        /// <summary>جمر يطير فوق الملعب كله ببطء (جو، مو تشويش: صغير وخفيف).</summary>
        private void BuildEmbers(float hl, float hw)
        {
            var ps = ParticleKit.Create(_root, "Embers", ParticleKit.MakeMaterial(ParticleShape.Soft, true, 2.6f, 0.4f), Game.Presentation.Match.DeviceTier.Low ? 220 : 600);
            ps.transform.position = new Vector3(0f, 1f, 0f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.095f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.85f, 0.4f));
            main.gravityModifier = -0.04f;
            main.prewarm = true;
            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = Game.Presentation.Match.DeviceTier.Scale(43f);
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3((hl + 30f) * 2f, 2f, (hw + 30f) * 2f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.8f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.2f;
            ParticleKit.FadeOverLife(ps, 1f, 0.4f, ParticleKit.Heat());
            ps.Play();
        }
    }
}
