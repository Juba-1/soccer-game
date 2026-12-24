using Game.Presentation.View.Art;
using UnityEngine;

namespace Game.Presentation.View.Fx
{
    /// <summary>شكل الجزيء في شيدر Game/Particle (يترسم رياضياً، بدون خامات).</summary>
    public enum ParticleShape { Soft = 0, Ring = 1, Star = 2, Streak = 3, Crack = 4, Shard = 5, Frost = 6, Snowflake = 7, Flame = 8, FrostLine = 9 }

    /// <summary>
    /// يصنع أنظمة جزيئات (ParticleSystem) جاهزة من الكود بشيدرنا. كل المؤثرات (الملعب والضربات) تمر من هنا،
    /// فالشكل والأداء متناسقين. عرض فقط: الجزيئات ما تأثر على المحاكاة ولا تعرف عنها.
    /// </summary>
    public static class ParticleKit
    {
        public const string ShaderName = "Game/Particle";

        public static Material MakeMaterial(ParticleShape shape, bool additive, float intensity = 1.5f, float softness = 0.6f)
        {
            var m = new Material(ArtMaterials.Find(ShaderName));
            m.SetFloat("_Shape", (float)shape);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_Softness", softness);
            // الجمع: One One. العادي: SrcAlpha OneMinusSrcAlpha
            m.SetFloat("_SrcBlend", additive ? 1f : 5f);
            m.SetFloat("_DstBlend", additive ? 1f : 10f);
            m.renderQueue = additive ? 3100 : 3050;
            return m;
        }

        /// <summary>
        /// نظام جزيئات فاضي متوقف، جزيئاته في عالم المشهد. المنادي يضبطه وبعدين ينادي Play
        /// (بعض الإعدادات ما تنضبط والنظام شغال). للانطلاق اليدوي فقط: Emit.
        /// </summary>
        public static ParticleSystem Create(Transform parent, string name, Material material, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.startSize = 1f;
            var emission = ps.emission;
            emission.enabled = false;   // افتراضياً: انطلاق يدوي فقط
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = 0f;
            return ps;
        }

        /// <summary>تلاشي حجم ولون على عمر الجزيء (يكبر ويختفي، أو يصغر ويختفي).</summary>
        public static void FadeOverLife(ParticleSystem ps, float startSize, float endSize, Gradient colors = null)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, startSize, 1f, endSize));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = colors ?? FadeOut();
        }

        public static Gradient FadeOut(float holdUntil = 0.3f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>تدرج حرارة: أبيض مصفر ← برتقالي ← أحمر غامق ← يختفي (شرار وجمر).</summary>
        public static Gradient Heat()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.08f), 0.35f), new GradientColorKey(new Color(0.6f, 0.08f, 0.02f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>تدرج صقيع: أبيض ← أزرق ثلجي ← يختفي (شظايا وصقيع وندف).</summary>
        public static Gradient Frost()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 1f, 1f), 0f), new GradientColorKey(new Color(0.7f, 0.92f, 1f), 0.4f), new GradientColorKey(new Color(0.35f, 0.65f, 1f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.55f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>يطلق جزيئات بموقع وسرعة واتجاه عشوائي داخل مخروط (عشوائية عرض، مو محاكاة).</summary>
        public static void Burst(ParticleSystem ps, int count, Vector3 position, Vector3 direction, float spreadDegrees,
            float speedMin, float speedMax, float sizeMin, float sizeMax, float lifeMin, float lifeMax, Color color, float positionJitter = 0f, float rotationRange = 360f)
        {
            if (!Game.Presentation.Match.GameSession.Has(Game.Presentation.Match.VisualFx.Particles)) return;   // مفتاح الجزيئات (D-078)
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            Vector3 dir = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                Vector3 d = Quaternion.AngleAxis(Random.Range(0f, 360f), dir)
                            * Quaternion.AngleAxis(Random.Range(0f, spreadDegrees), Perpendicular(dir)) * dir;
                p.position = position + Random.insideUnitSphere * positionJitter;
                p.velocity = d * Random.Range(speedMin, speedMax);
                p.startSize = Random.Range(sizeMin, sizeMax);
                p.startLifetime = Random.Range(lifeMin, lifeMax);
                p.startColor = color;
                p.rotation = Random.Range(-0.5f, 0.5f) * rotationRange;   // ألسنة النار تبقى واقفة (مدى صغير)
                ps.Emit(p, 1);
            }
        }

        /// <summary>جزيء واحد ثابت (وميض، حلقة صدمة).</summary>
        public static void One(ParticleSystem ps, Vector3 position, float size, float life, Color color, Vector3 velocity = default, float rotation = 0f)
        {
            if (!Game.Presentation.Match.GameSession.Has(Game.Presentation.Match.VisualFx.Particles)) return;
            var p = new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startSize = size, startLifetime = life, startColor = color,
                applyShapeToPosition = false, rotation = rotation,
            };
            ps.Emit(p, 1);
        }

        private static Vector3 Perpendicular(Vector3 v) =>
            Mathf.Abs(v.y) < 0.9f ? Vector3.Cross(v, Vector3.up).normalized : Vector3.Cross(v, Vector3.right).normalized;
    }
}
