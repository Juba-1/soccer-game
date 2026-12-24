using Game.Presentation.Match;
using Game.Presentation.View.Art;
using UnityEngine;

namespace Game.Presentation.Hud
{
    /// <summary>
    /// شكل القوائم الموحد (D-079، DESIGN.md): "مواجهة النار والثلج". خلفيات مرسومة (tools/art/build_menu_art.py)،
    /// صور الشخصيات مقصوصة، ولوحات مائلة سميكة بحد غامق مثل رسومات الشخصيات. ما فيه نيون: ألوان دافية مشبعة
    /// (حمم، ذهب، بازلت) ضد ألوان باردة (أبيض ثلجي، سماوي، كحلي)، والحبر الغامق يجمعهم.
    /// كل الخامات تنحمل أو تنرسم مرة وحدة.
    /// </summary>
    internal static class MenuArt
    {
        // ── الألوان ──
        public static readonly Color Ink = Hex(0x120B10);          // حبر الحدود والنص الغامق
        public static readonly Color Basalt = Hex(0x1A1015);       // أرضية جهة النار
        public static readonly Color Navy = Hex(0x0B1A33);         // أرضية جهة الثلج
        public static readonly Color Molten = Hex(0xFF5A1F);       // برتقالي الحمم
        public static readonly Color Lava = Hex(0xD7261E);         // أحمر الفريق
        public static readonly Color Gold = Hex(0xFFC23D);         // ذهب الجمر (التركيز)
        public static readonly Color Bone = Hex(0xFFF4E2);         // نص فاتح دافي
        public static readonly Color Frost = Hex(0xEAF7FF);        // أبيض ثلجي
        public static readonly Color Glacier = Hex(0x5CC8FF);      // سماوي الثلج
        public static readonly Color Deep = Hex(0x1C3F78);         // كحلي البلور
        public static readonly Color Mute = new Color(1f, 0.95f, 0.88f, 0.62f);

        public static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);

        public static Color Main(TeamElement e) => e == TeamElement.Ice ? Glacier : Molten;
        public static Color Light(TeamElement e) => e == TeamElement.Ice ? Frost : Gold;
        public static Color Dark(TeamElement e) => e == TeamElement.Ice ? Navy : Basalt;
        public static string ElementName(TeamElement e) => e == TeamElement.Ice ? "ICE" : "FIRE";

        // ── الخامات ──
        private static Texture2D _clash, _fire, _ice, _slant, _gloss, _glow, _hfade, _vfade, _diamond, _ring;
        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> _cut = new System.Collections.Generic.Dictionary<string, Texture2D>();

        public static Texture2D Clash => _clash != null ? _clash : (_clash = Resources.Load<Texture2D>("Menu/clash"));
        public static Texture2D FireBg => _fire != null ? _fire : (_fire = Resources.Load<Texture2D>("Menu/fire"));
        public static Texture2D IceBg => _ice != null ? _ice : (_ice = Resources.Load<Texture2D>("Menu/ice"));
        public static Texture2D Bg(TeamElement e) => e == TeamElement.Ice ? IceBg : FireBg;

        /// <summary>صورة الشخصية بدون خلفية (Menu/Cut/id)، وإلا الصورة الأصلية.</summary>
        public static Texture2D Cutout(RosterCharacter c)
        {
            if (c == null) return null;
            if (_cut.TryGetValue(c.Id, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>("Menu/Cut/" + c.Id);
            if (t == null) t = Resources.Load<Texture2D>(c.Portrait);
            _cut[c.Id] = t;
            return t;
        }

        /// <summary>متوازي أضلاع (ميلان 0.22 من الارتفاع) بحواف ناعمة.</summary>
        public static Texture2D SlantTex => _slant != null ? _slant : (_slant = Mask(256, 64, (x, y) =>
        {
            float k = 0.22f * 64f / 256f;   // الميلان بنسبة عرض الخامة
            float l = x - (1f - y) * k, r = (1f - y * k) - x;
            return Mathf.Clamp01(Mathf.Min(l, r) * 256f * 0.5f) * Mathf.Clamp01(Mathf.Min(y, 1f - y) * 64f * 0.5f);
        }));

        /// <summary>لمعة فوق اللوحة (من فوق فاتح لتحت شفاف)، بنفس الميلان.</summary>
        public static Texture2D GlossTex => _gloss != null ? _gloss : (_gloss = Mask(256, 64, (x, y) =>
        {
            float k = 0.22f * 64f / 256f;
            float l = x - (1f - y) * k, r = (1f - y * k) - x;
            float inside = Mathf.Clamp01(Mathf.Min(l, r) * 256f * 0.5f) * Mathf.Clamp01(Mathf.Min(y, 1f - y) * 64f * 0.5f);
            return inside * Mathf.Pow(1f - y, 2.2f);
        }));

        public static Texture2D Glow => _glow != null ? _glow : (_glow = Mask(64, 64, (x, y) =>
        {
            float d = Mathf.Sqrt((x - .5f) * (x - .5f) + (y - .5f) * (y - .5f)) * 2f;
            return Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
        }));

        public static Texture2D Ring => _ring != null ? _ring : (_ring = Mask(96, 96, (x, y) =>
        {
            float d = Mathf.Sqrt((x - .5f) * (x - .5f) + (y - .5f) * (y - .5f)) * 2f;
            return Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) * 18f);
        }));

        /// <summary>تدرج أفقي: معتم يسار، شفاف يمين.</summary>
        public static Texture2D HFade => _hfade != null ? _hfade : (_hfade = Mask(128, 2, (x, y) => 1f - x));
        /// <summary>تدرج عمودي: شفاف فوق، معتم تحت.</summary>
        public static Texture2D VFade => _vfade != null ? _vfade : (_vfade = Mask(2, 128, (x, y) => y * y));
        public static Texture2D Diamond => _diamond != null ? _diamond : (_diamond = Mask(64, 64, (x, y) => Mathf.Clamp01((0.5f - (Mathf.Abs(x - .5f) + Mathf.Abs(y - .5f))) * 64f)));

        private static Texture2D Mask(int w, int h, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[(h - y - 1) * w + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(alpha((x + .5f) / w, (y + .5f) / h))));
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        // ── أشكال ──
        public static void Draw(Rect r, Texture tex, Color c)
        {
            if (Event.current.type != EventType.Repaint || tex == null) return;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        /// <summary>لوحة مائلة سميكة: حد حبر، جسم بلون، لمعة فوق. "عمق" = ظل الحبر تحت (مثل الأزرار المرسومة).</summary>
        public static void Plate(Rect r, Color fill, float depth = 6f, bool gloss = true, float inkAlpha = 1f)
        {
            float o = Mathf.Max(3f, r.height * 0.06f);
            Draw(new Rect(r.x - o * 0.6f, r.y - o + depth, r.width + o * 1.2f, r.height + o * 2f), SlantTex, A(Ink, 0.95f * inkAlpha));
            Draw(r, SlantTex, fill);
            if (gloss) Draw(new Rect(r.x, r.y, r.width, r.height * 0.55f), GlossTex, new Color(1f, 1f, 1f, 0.22f * fill.a));
        }

        /// <summary>لوحة بتدرج لونين (من اليسار لليمين): نار ← ثلج في الشريط المميز.</summary>
        public static void PlateGradient(Rect r, Color left, Color right, float depth = 6f)
        {
            Plate(r, right, depth);
            // نفس الشكل، بلون اليسار ويختفي لليمين: خامة التدرج مضروبة في القناع ما تنفع في IMGUI، فنرسم شرائح
            int n = 10;
            for (int i = 0; i < n; i++)
            {
                float t0 = i / (float)n;
                var c = Color.Lerp(left, right, t0);
                var clip = new Rect(r.x + r.width * t0, r.y - 2f, r.width / n + 1f, r.height + 4f);
                GUI.BeginClip(clip);
                Draw(new Rect(r.x - clip.x, r.y - clip.y, r.width, r.height), SlantTex, c);
                GUI.EndClip();
            }
            Draw(new Rect(r.x, r.y, r.width, r.height * 0.55f), GlossTex, new Color(1f, 1f, 1f, 0.22f));
        }

        public static void Fill(Rect r, Color c) => Draw(r, Texture2D.whiteTexture, c);

        /// <summary>الخلفية المرسومة تغطي الشاشة، مع غطاء خفيف للقراءة.</summary>
        public static void Background(UiPainter ui, Texture tex, float focusX = 0.5f, float dim = 0f)
        {
            var full = new Rect(0f, 0f, ui.Width, ui.Height);
            Fill(full, Ink);
            ui.ImageCover(full, tex, Color.white, focusX, 0.5f);
            if (dim > 0f) Fill(full, A(Ink, dim));
        }

        /// <summary>شخصية مقصوصة واقفة على خط الأرض (أسفل المستطيل)، بتنفس خفيف وظل لون العنصر وراها.</summary>
        public static void Character(UiPainter ui, RosterCharacter c, Rect r, float t, Color tint, bool glow, bool mirror = false)
        {
            var tex = Cutout(c);
            if (tex == null) return;
            float breathe = 1f + 0.012f * Mathf.Sin(t * 2.1f + c.Number);
            float h = r.height * breathe;
            var rr = new Rect(r.center.x - r.width * breathe * 0.5f, r.yMax - h, r.width * breathe, h);
            if (glow)
            {
                var g = Main(c.Element);
                Draw(new Rect(rr.x - rr.width * 0.15f, rr.y + rr.height * 0.05f, rr.width * 1.3f, rr.height * 1.05f), Glow, A(g, 0.55f * tint.a));
            }
            if (mirror) rr = new Rect(rr.xMax, rr.y, -rr.width, rr.height);
            ui.Image(rr, tex, tint);
        }

        // ── جزيئات رخيصة (جمر يطلع وبلور ينزل) ──
        private struct Mote { public Vector2 P, V; public float Life, Max, Size, Seed; public bool Ice; }
        private static Mote[] _motes;
        private static float _lastTick = -1f;

        /// <summary>يحدث الجزيئات (مرة كل إطار). النار يسار خط المواجهة، الثلج يمينه.</summary>
        public static void TickMotes(float w, float h, float seamX)
        {
            if (Mathf.Approximately(_lastTick, Time.unscaledTime)) return;
            float dt = _lastTick < 0f ? 0f : Mathf.Min(0.05f, Time.unscaledTime - _lastTick);
            _lastTick = Time.unscaledTime;
            int n = DeviceTier.Low ? 46 : 110;
            if (_motes == null || _motes.Length != n)
            {
                _motes = new Mote[n];
                for (int i = 0; i < n; i++) { Spawn(ref _motes[i], w, h, seamX, i); _motes[i].Life = Random.value * _motes[i].Max; }
            }
            for (int i = 0; i < n; i++)
            {
                ref var m = ref _motes[i];
                m.Life += dt;
                if (m.Life >= m.Max) { Spawn(ref m, w, h, seamX, i); continue; }
                float sway = Mathf.Sin(m.Life * 2.3f + m.Seed * 6f) * (m.Ice ? 12f : 26f);
                m.P += (m.V + new Vector2(sway, 0f)) * dt;
            }
        }

        private static void Spawn(ref Mote m, float w, float h, float seamX, int i)
        {
            m.Ice = (i & 1) == 1;
            m.Seed = Random.value;
            m.Max = 2.5f + Random.value * 3.5f;
            m.Life = 0f;
            m.Size = (m.Ice ? 3f : 4f) + Random.value * Random.value * 9f;
            if (m.Ice) { m.P = new Vector2(Mathf.Lerp(seamX, w, Random.value), Random.value * h * 0.6f - 20f); m.V = new Vector2(-6f, 26f + Random.value * 30f); }
            else { m.P = new Vector2(Mathf.Lerp(0f, seamX, Random.value), h * (0.75f + Random.value * 0.3f)); m.V = new Vector2(8f, -(60f + Random.value * 90f)); }
        }

        public static void DrawMotes(float alpha = 1f)
        {
            if (_motes == null || Event.current.type != EventType.Repaint) return;
            for (int i = 0; i < _motes.Length; i++)
            {
                var m = _motes[i];
                float t = m.Life / m.Max;
                float a = Mathf.Sin(t * Mathf.PI) * alpha;
                if (m.Ice) a *= 0.55f + 0.45f * Mathf.Sin(m.Life * 9f + m.Seed * 20f);   // يلمع
                var c = m.Ice ? Color.Lerp(Frost, Glacier, m.Seed) : Color.Lerp(Gold, Molten, m.Seed);
                float s = m.Size * (m.Ice ? 1f : 1f - t * 0.5f);
                Draw(new Rect(m.P.x - s * 1.8f, m.P.y - s * 1.8f, s * 3.6f, s * 3.6f), Glow, A(c, a * 0.45f));
                Draw(new Rect(m.P.x - s * 0.35f, m.P.y - s * 0.35f, s * 0.7f, s * 0.7f), m.Ice ? Diamond : Glow, A(Color.Lerp(c, Color.white, 0.6f), a));
            }
        }

        /// <summary>منحنى الدخول (يبطى في الآخر)، من 0 لـ1 بعد تأخير.</summary>
        public static float Enter(float since, float delay = 0f, float duration = 0.32f)
        {
            float t = Mathf.Clamp01((since - delay) / duration);
            return 1f - Mathf.Pow(1f - t, 3f);
        }

        /// <summary>منحنى ارتداد خفيف (يتجاوز شوي ويرجع) للبطاقات والشارات.</summary>
        public static float Pop(float since, float delay = 0f, float duration = 0.38f)
        {
            float t = Mathf.Clamp01((since - delay) / duration);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
    }
}
