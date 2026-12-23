using Game.Presentation.View.Art;
using UnityEngine;

namespace Game.Presentation.View.Fx
{
    /// <summary>
    /// ما بعد الرسم على الكاميرا (Built-in): توهج للأشياء الساطعة (حمم، نار، شرار، الكرة المشحونة)،
    /// وتدريج ألوان لكل ملعب (تشبع وتباين وصبغة)، وتعتيم الأطراف، ووميض الشاشة في الضربات الكبيرة.
    /// شيدره: Resources/Shaders/PostFx.shader. لو الجهاز ما يدعمه، يطفي نفسه والصورة تطلع بدونه.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ArenaPostFx : MonoBehaviour
    {
        private const int Iterations = 5;
        private const float FlashDecayPerSecond = 5f;
        private const float ImpactSeconds = 0.05f;   // إطار الصدمة: ~3 إطارات

        private Material _material;
        private readonly RenderTexture[] _chain = new RenderTexture[Iterations];
        private ArenaTheme _theme = ArenaTheme.Classic;
        private Color _flashColor;
        private float _flash;
        private float _impact;
        private RenderTextureFormat _format;

        public void SetTheme(ArenaTheme theme) => _theme = theme;

        /// <summary>وميض قصير يغطي الشاشة (ضربة قوية، هدف). يتلاشى لحاله.</summary>
        public void Flash(Color color, float strength)
        {
            if (strength < _flash) return;
            _flashColor = color;
            _flash = Mathf.Clamp01(strength);
        }

        /// <summary>إطار صدمة معكوس قصير جداً (ضربة خارقة، هدف): يعطي الضربة وزن مثل ألعاب القتال.</summary>
        public void Impact() => _impact = ImpactSeconds;

        private void Awake()
        {
            var shader = ArtMaterials.Find("Hidden/Game/PostFx");
            if (shader == null || !shader.isSupported) { enabled = false; return; }
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            // الجوال: بدون HDR (ذاكرة ونطاق أقل بكثير). التوهج يشتغل بعتبة أقل تحت.
            bool hdr = !Game.Presentation.Match.DeviceTier.Low && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR);
            _format = hdr ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default;
            GetComponent<Camera>().allowHDR = _format == RenderTextureFormat.DefaultHDR;
        }

        private void Update()
        {
            _flash = Mathf.Max(0f, _flash - FlashDecayPerSecond * Time.unscaledDeltaTime);
            _impact = Mathf.Max(0f, _impact - Time.unscaledDeltaTime);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (_material == null) { Graphics.Blit(source, destination); return; }
            var t = _theme;
            // بدون HDR ما فيه ألوان فوق 1، فالعتبة تنزل عشان الحمم والنار تتوهج برضو
            float threshold = _format == RenderTextureFormat.DefaultHDR ? t.BloomThreshold : Mathf.Min(t.BloomThreshold, 0.9f);
            _material.SetVector("_Threshold", new Vector4(threshold, 0.6f, 0f, 0f));
            _material.SetVector("_Grade", new Vector4(t.Saturation, t.Contrast, t.Exposure, t.BloomStrength));
            _material.SetVector("_Tint", new Vector4(t.ShadowTint.r, t.ShadowTint.g, t.ShadowTint.b, t.ShadowTintStrength));
            _material.SetVector("_Vignette", new Vector4(t.Vignette, 0.9f, 0f, 0f));
            _material.SetVector("_Flash", new Vector4(_flashColor.r, _flashColor.g, _flashColor.b, _flash * 0.55f));
            _material.SetVector("_Split", new Vector4(t.SplitHighlights.r, t.SplitHighlights.g, t.SplitHighlights.b, t.SplitStrength));
            // الجوال: بدون تموج (عينة إضافية لكل بكسل ما تستاهل على الشاشة الصغيرة)
            float haze = Game.Presentation.Match.DeviceTier.Low ? 0f : t.HeatHaze;
            _material.SetVector("_Haze", new Vector4(haze, 0.9f, _impact > 0f ? 0.85f : 0f, 0f));

            // سلسلة التوهج: استخلاص الساطع بنص الدقة، تصغير لين 5 مستويات، ثم تكبير وجمع
            // الجوال: يبدأ بربع الدقة و3 مستويات بس (نفس الشكل تقريباً، أخف بكثير)
            bool low = Game.Presentation.Match.DeviceTier.Low;
            int div = low ? 4 : 2, maxLevels = !Game.Presentation.Match.GameSession.Has(Game.Presentation.Match.VisualFx.Bloom) ? 0 : low ? 3 : Iterations;
            int w = source.width / div, h = source.height / div;
            int levels = 0;
            for (int i = 0; i < maxLevels; i++)
            {
                if (w < 4 || h < 4) break;
                _chain[i] = RenderTexture.GetTemporary(w, h, 0, _format);
                _chain[i].filterMode = FilterMode.Bilinear;
                Graphics.Blit(i == 0 ? source : _chain[i - 1], _chain[i], _material, i == 0 ? 0 : 1);
                levels++;
                w /= 2; h /= 2;
            }
            for (int i = levels - 1; i > 0; i--)
                Graphics.Blit(_chain[i], _chain[i - 1], _material, 2);

            _material.SetTexture("_BloomTex", levels > 0 ? _chain[0] : (Texture)Texture2D.blackTexture);
            Graphics.Blit(source, destination, _material, 3);
            for (int i = 0; i < levels; i++) { RenderTexture.ReleaseTemporary(_chain[i]); _chain[i] = null; }
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
