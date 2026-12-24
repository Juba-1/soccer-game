using System.Collections.Generic;
using Game.Presentation.View.Fx;
using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>
    /// زينة ملعب الثلج (ملعب الجليديين، D-080): أبراج بلورات جليد ضخمة ورا المدرجات وفي الزوايا، وثلج يتطاير في الجو.
    /// نفس هيكل الملعب الكلاسيكي (اللوحات وأبراج الإضاءة)، والأرض من StadiumBuilder (حجر بشقوق جليد).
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

        public void Build(float hl, float hw, float standsDepth, float standsTop)
        {
            BuildSpires(hl, hw, standsDepth);
            BuildSnow(hl, hw);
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
