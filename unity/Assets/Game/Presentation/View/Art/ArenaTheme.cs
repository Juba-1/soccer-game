using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>أي ملعب نرسم. كل فريق له ملعب بطابع عنصره (docs/stadiums.md)، والكلاسيكي هو الملعب المحايد.</summary>
    public enum ArenaKind : byte
    {
        Classic = 0,
        Fire = 1,
        Ice = 2,   // ملعب الجليديين (D-080)
    }

    /// <summary>
    /// جو الملعب كامل في مكان واحد: الإضاءة اللي تقراها كل الشيدرات (ArenaLighting.cginc)، والسماء،
    /// وتدريج الألوان والتوهج بعد الرسم (ArenaPostFx). عرض فقط: الملعب ما يغير اللعب أبداً (D-042).
    /// </summary>
    public sealed class ArenaTheme
    {
        public ArenaKind Kind;
        public string Name;

        // الإضاءة (تنرسل للشيدرات كقيم عامة)
        public Vector3 LightDirection;
        public Color LightColor;
        public Color AmbientSky;
        public Color AmbientGround;
        public Color RimColor;
        public float RimStrength;
        public Color FogColor;
        public float FogStrength;
        public Color UnderGlow;
        public float UnderGlowStrength;

        // السماء
        public Color SkyTop, SkyHorizon, SkyGlow;
        public float SkySmoke;
        public Color Background;

        // ما بعد الرسم
        public float BloomThreshold, BloomStrength;
        public float Saturation, Contrast, Exposure;
        public Color ShadowTint;
        public float ShadowTintStrength;
        public float Vignette;
        // تدريج منقسم (إضاءات دافية) وتموج الحرارة فوق الحمم (D-071)
        public Color SplitHighlights = Color.white;
        public float SplitStrength;
        public float HeatHaze;

        /// <summary>الملعب الليلي المحايد (نفس شكل النموذج قبل الثيمات، مع توهج خفيف).</summary>
        public static readonly ArenaTheme Classic = new ArenaTheme
        {
            Kind = ArenaKind.Classic, Name = "Classic",
            LightDirection = new Vector3(-0.4f, 1f, -0.6f), LightColor = Color.white,
            AmbientSky = new Color(0.55f, 0.6f, 0.72f), AmbientGround = new Color(0.3f, 0.32f, 0.26f),
            RimColor = new Color(1f, 0.97f, 0.9f), RimStrength = 0.35f,
            FogColor = new Color(0.07f, 0.08f, 0.12f), FogStrength = 0.65f,
            UnderGlow = Color.black, UnderGlowStrength = 0f,
            SkyTop = new Color(0.03f, 0.04f, 0.09f), SkyHorizon = new Color(0.16f, 0.2f, 0.33f), SkyGlow = Color.black, SkySmoke = 0f,
            Background = new Color(0.07f, 0.08f, 0.12f),
            BloomThreshold = 1.1f, BloomStrength = 0.35f,
            Saturation = 1.12f, Contrast = 1.05f, Exposure = 1f,
            ShadowTint = new Color(0.55f, 0.65f, 1f), ShadowTintStrength = 0.12f, Vignette = 0.25f,
        };

        /// <summary>
        /// ملعب البركان (ملعب البراكين الحمر): ضوء دافي من فوق، وهج حمم من تحت، حافة برتقالية قوية على الشخصيات،
        /// وسماء حمرا بدخان. الملعب نفسه يبقى واضح، والشخصيات تبان فاتحة على أرض غامقة.
        /// </summary>
        public static readonly ArenaTheme Fire = new ArenaTheme
        {
            Kind = ArenaKind.Fire, Name = "Volcano",
            LightDirection = new Vector3(-0.3f, 1f, -0.45f), LightColor = new Color(1.07f, 0.99f, 0.93f),
            AmbientSky = new Color(0.48f, 0.53f, 0.70f), AmbientGround = new Color(0.47f, 0.25f, 0.24f),
            RimColor = new Color(1f, 0.63f, 0.27f), RimStrength = 0.9f,
            FogColor = new Color(0.21f, 0.095f, 0.15f), FogStrength = 0.65f,
            UnderGlow = new Color(1f, 0.42f, 0.12f), UnderGlowStrength = 0.36f,
            SkyTop = new Color(0.075f, 0.048f, 0.15f), SkyHorizon = new Color(0.39f, 0.09f, 0.065f),
            SkyGlow = new Color(0.9f, 0.28f, 0.05f), SkySmoke = 0.85f,
            Background = new Color(0.12f, 0.03f, 0.02f),
            BloomThreshold = 1.09f, BloomStrength = 0.37f,
            Saturation = 1.14f, Contrast = 1.075f, Exposure = 1.035f,
            ShadowTint = new Color(0.58f, 0.52f, 0.81f), ShadowTintStrength = 0.17f, Vignette = 0.31f,
            SplitHighlights = new Color(1f, 0.86f, 0.70f), SplitStrength = 0.22f, HeatHaze = 0.0026f,
        };

        /// <summary>
        /// ملعب الثلج (ملعب الجليديين، D-080): ضوء أبيض بارد، ارتداد أزرق من الأرض، حافة سماوية على الشخصيات،
        /// أرض حجر أردوازي غامق بشقوق تتوهج أزرق جليدي (نفس شيدر النار بـ_Frozen)، ثلج يتطاير، وسماء كحلية بجبال تلمع.
        /// الأرض غامقة ومطفية عشان الفريق الأزرق الفاتح يبان عليها (القراءة أولاً).
        /// </summary>
        public static readonly ArenaTheme Ice = new ArenaTheme
        {
            Kind = ArenaKind.Ice, Name = "Glacier",
            LightDirection = new Vector3(-0.35f, 1f, -0.5f), LightColor = new Color(1.0f, 1.01f, 1.06f),
            AmbientSky = new Color(0.55f, 0.65f, 0.84f), AmbientGround = new Color(0.3f, 0.38f, 0.5f),
            RimColor = new Color(0.62f, 0.88f, 1f), RimStrength = 0.72f,
            FogColor = new Color(0.09f, 0.14f, 0.24f), FogStrength = 0.6f,
            UnderGlow = new Color(0.3f, 0.7f, 1f), UnderGlowStrength = 0.2f,
            SkyTop = new Color(0.025f, 0.05f, 0.13f), SkyHorizon = new Color(0.1f, 0.24f, 0.38f),
            SkyGlow = new Color(0.32f, 0.72f, 1f), SkySmoke = 0.55f,
            Background = new Color(0.035f, 0.065f, 0.12f),
            BloomThreshold = 1.1f, BloomStrength = 0.36f,
            Saturation = 1.1f, Contrast = 1.07f, Exposure = 1.03f,
            ShadowTint = new Color(0.6f, 0.7f, 1f), ShadowTintStrength = 0.16f, Vignette = 0.3f,
            SplitHighlights = new Color(0.92f, 0.97f, 1.02f), SplitStrength = 0.12f, HeatHaze = 0f,
        };

        public static ArenaTheme For(ArenaKind kind) => kind == ArenaKind.Fire ? Fire : kind == ArenaKind.Ice ? Ice : Classic;

        /// <summary>ملعب صاحب الأرض حسب عنصره (docs/stadiums.md): النار بركان، الثلج جليد، والباقي الكلاسيكي.</summary>
        public static ArenaKind HomeArena(TeamKit home) =>
            home.Element == TeamElement.Fire ? ArenaKind.Fire : home.Element == TeamElement.Ice ? ArenaKind.Ice : ArenaKind.Classic;

        /// <summary>يرسل إضاءة الملعب لكل الشيدرات (قيم عامة).</summary>
        public void ApplyLighting()
        {
            Vector3 l = LightDirection.normalized;
            Shader.SetGlobalVector("_ArenaLightDir", new Vector4(l.x, l.y, l.z, 0f));
            Shader.SetGlobalColor("_ArenaLightColor", LightColor);
            Shader.SetGlobalColor("_ArenaSky", AmbientSky);
            Shader.SetGlobalColor("_ArenaGround", AmbientGround);
            Shader.SetGlobalVector("_ArenaRim", new Vector4(RimColor.r, RimColor.g, RimColor.b, RimStrength));
            Shader.SetGlobalVector("_ArenaFog", new Vector4(FogColor.r, FogColor.g, FogColor.b, FogStrength));
            Shader.SetGlobalVector("_ArenaGlow", new Vector4(UnderGlow.r, UnderGlow.g, UnderGlow.b, UnderGlowStrength));
        }

        public Material CreateSkyMaterial()
        {
            var m = ArtMaterials.Create(ArtMaterials.Sky, Color.white);
            m.SetColor("_Top", SkyTop);
            m.SetColor("_Horizon", SkyHorizon);
            m.SetColor("_GlowColor", SkyGlow);
            m.SetFloat("_Clouds", SkySmoke);
            m.SetFloat("_Ridge", Kind != ArenaKind.Classic ? 1f : 0f);   // جبال بعيدة: بركانية للنار، جليدية للثلج (لونها من SkyGlow)
            return m;
        }
    }
}
