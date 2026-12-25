using System.Collections.Generic;
using Game.Presentation.View.Fx;
using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>
    /// زينة ملعب الثلج (ملعب الجليديين، D-080): أبراج بلورات جليد ضخمة ورا المدرجات وفي الزوايا، وثلج يتطاير في الجو.
    /// جدار كتل جليد بغطاء ثلج وشريط متوهج مكان اللوحات الإعلانية (D-084)، وأبراج إضاءة، والأرض من StadiumBuilder (حجر بشقوق جليد).
    /// كل شي بالكود (بدون ملفات). عرض فقط، وأبعاد اللعب ما تتغير (D-042).
    /// </summary>
    public sealed class IceArenaDressing
    {
        private readonly Transform _root;

        public IceArenaDressing(Transform parent)
        {
            _root = new GameObject("IceArena").transform;
            _root.SetParent(parent, false);
        }

        public void Build(float hl, float hw, float goalHalf, float wallT, float wallH, float standsDepth, float standsTop)
        {
            BuildWalls(hl, hw, goalHalf, wallT, wallH);
            BuildSpires(hl, hw, standsDepth);
            BuildSnow(hl, hw);
        }

        /// <summary>
        /// جدار الجليد مكان الجدار في المحاكاة بالضبط (D-084): كتل جليد أزرق بارتفاعات مختلفة، فوقها ثلج،
        /// وعلى الوجه لوح غامق فيه شعار بلورة، وشريط سماوي يتوهج. ثلاث رسمات بس للملعب كله.
        /// </summary>
        private void BuildWalls(float hl, float hw, float goalHalf, float t, float h)
        {
            var body = new MeshBuilder();
            var glow = new MeshBuilder();
            var plates = new MeshBuilder();
            var plate = new Color(0.075f, 0.13f, 0.25f);
            var frost = new Color(0.62f, 0.84f, 1f);
            var steel = new Color(0.2f, 0.42f, 0.66f);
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
                    float vary = Mathf.PerlinNoise(c.x * 0.37f + 11f, c.z * 0.37f + 5f);
                    float hh = h * (0.9f + 0.1f * vary);
                    // جهة الكاميرا واطية (مثل ملعب النار): الكرة والأقدام تبان عند الجدار
                    bool near = c.z < -hw && Mathf.Abs(dir.x) > 0.5f;
                    if (near) hh *= 0.19f;
                    body.AddBox(c + Vector3.up * (hh * 0.5f), new Vector3(t, hh, seg - 0.05f), Color.Lerp(new Color(0.13f, 0.25f, 0.44f), new Color(0.2f, 0.36f, 0.56f), vary), yaw);
                    // غطاء ثلج غير متساوي
                    float cap = near ? 0.05f : 0.09f + 0.07f * vary;
                    body.AddBox(c + Vector3.up * (hh + cap * 0.5f), new Vector3(t * 1.12f, cap, seg * 0.97f), new Color(0.78f, 0.87f, 0.97f), yaw);
                    body.AddBox(c + Vector3.up * (hh + cap) + dir * (seg * (0.24f - 0.4f * vary)), new Vector3(t * 0.8f, cap * 0.8f, seg * 0.34f), new Color(0.86f, 0.93f, 1f), yaw);
                    if (near) continue;

                    Vector3 inward = Mathf.Abs(dir.x) > 0.5f ? Vector3.back * Mathf.Sign(c.z) : Vector3.left * Mathf.Sign(c.x);
                    Vector3 across = Vector3.Cross(Vector3.up, inward);
                    Vector3 face = c + inward * (t * 0.5f + 0.008f);
                    Vector3 P(float u, float v) => face + across * u + Vector3.up * (v * hh);
                    float w = seg * 0.43f;
                    plates.AddQuad(P(-w, 0.2f), P(w, 0.2f), P(w - 0.22f, 0.74f), P(-w + 0.22f, 0.74f), plate);
                    face += inward * 0.01f;
                    // بلورة بنصين (فاتح وغامق) وجناحين
                    for (int s = -1; s <= 1; s += 2)
                    {
                        plates.AddQuad(P(0f, 0.25f), P(s * 0.17f, 0.42f), P(s * 0.12f, 0.6f), P(0f, 0.71f), s < 0 ? frost : steel);
                        plates.AddQuad(P(s * 0.3f, 0.36f), P(s * 0.62f, 0.44f), P(s * 0.62f, 0.52f), P(s * 0.3f, 0.6f), s < 0 ? steel : frost);
                        plates.AddQuad(P(s * 0.74f, 0.45f), P(s * (w - 0.1f), 0.45f), P(s * (w - 0.13f), 0.51f), P(s * 0.74f, 0.51f), steel);
                    }
                    glow.AddBox(c + inward * (t * 0.5f + 0.015f) + Vector3.up * (hh * 0.85f), new Vector3(0.05f, 0.075f, seg - 0.3f), new Color(0.35f, 0.8f, 1f), yaw);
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
            Spawn("IceWalls", body, 0.12f);
            Spawn("IcePlates", plates, 0.3f);
            Spawn("IceGlow", glow, 1.15f);
        }

        private void Spawn(string name, MeshBuilder mesh, float emission)
        {
            var m = ArtMaterials.Create(ArtMaterials.VertexColor, Color.white);
            m.SetFloat("_Emission", emission);
            MeshBuilder.Spawn(_root, name, mesh.Build(name), m);
        }

        /// <summary>أبراج بلورات: مجموعات ورا المدرجات (مايلة لبرا شوي)، أطول في الزوايا وورا المرمى. مجسم واحد ورسمة وحدة.</summary>
        private void BuildSpires(float hl, float hw, float depth)
        {
            var items = new List<(Vector3, Quaternion, Vector3)>();
            var rng = new System.Random(2080);
            float R() => (float)rng.NextDouble();
            void Cluster(Vector3 c, float height, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = R() * Mathf.PI * 2f;
                    Vector3 off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (R() * height * 0.28f);
                    float h = height * (i == 0 ? 1f : 0.35f + 0.5f * R());
                    Vector3 outward = (off + (c - Vector3.zero).normalized * 0.6f).normalized;
                    Quaternion rot = Quaternion.FromToRotation(Vector3.up, (Vector3.up + outward * (0.12f + 0.25f * R())).normalized)
                                     * Quaternion.AngleAxis(R() * 360f, Vector3.up);
                    float w = h * (0.28f + 0.1f * R());
                    items.Add((c + off + Vector3.down * (h * 0.08f), rot, new Vector3(w, h, w * (0.8f + 0.3f * R()))));
                }
            }
            float ox = hl + depth + 3f, oz = hw + depth + 3f;
            // الزوايا: أطول
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Cluster(new Vector3(sx * ox, 0f, sz * oz), 15f + 4f * R(), 7);
            // ورا المرمى والجهة البعيدة (الكاميرا تشوفها): متوسطة
            for (int sx = -1; sx <= 1; sx += 2)
                for (int k = -1; k <= 1; k++)
                    Cluster(new Vector3(sx * (ox + 2f), 0f, k * hw * 0.7f), 9f + 4f * R(), 5);
            for (int k = -2; k <= 2; k++)
                Cluster(new Vector3(k * hl * 0.42f, 0f, oz + 2f), 8f + 5f * R(), 5);
            var mesh = CrystalField.BuildStatic(items, 2081);
            var mat = new Material(ArtMaterials.Find("Game/Crystal")) { renderQueue = 3001 };
            mat.SetFloat("_Opacity", 0.86f);
            mat.SetFloat("_Glow", 0.7f);
            MeshBuilder.Spawn(_root, "IceSpires", mesh, mat);
        }

        /// <summary>ثلج خفيف يتطاير فوق الملعب (مثل جمر ملعب النار، بس نازل وأبطأ).</summary>
        private void BuildSnow(float hl, float hw)
        {
            var ps = ParticleKit.Create(_root, "Snow", ParticleKit.MakeMaterial(ParticleShape.Soft, true, 1.4f, 0.5f), Game.Presentation.Match.DeviceTier.Low ? 220 : 650);
            ps.transform.position = new Vector3(0f, 14f, 0f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.88f, 1f, 0.8f), new Color(1f, 1f, 1f, 0.9f));
            main.gravityModifier = 0.03f;
            main.prewarm = true;
            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = Game.Presentation.Match.DeviceTier.Scale(60f);
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3((hl + 25f) * 2f, 2f, (hw + 25f) * 2f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.7f;
            noise.frequency = 0.2f;
            noise.scrollSpeed = 0.15f;
            ParticleKit.FadeOverLife(ps, 1f, 0.8f, ParticleKit.FadeOut(0.7f));
            ps.Play();
        }
    }
}
