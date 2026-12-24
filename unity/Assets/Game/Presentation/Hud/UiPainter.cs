using Game.Presentation.Match;
using UnityEngine;

namespace Game.Presentation.Hud
{
    /// <summary>
    /// أدوات رسم الواجهات بـIMGUI على شاشة مرجعية 1920×1080 (تتكبر وتتصغر مع الشاشة): لوحات بحواف دائرية،
    /// ونص بخط Russo One بظل. القوائم وأزرار اللمس تستخدمها. (MatchHud عنده نسخته القديمة.)
    /// </summary>
    public sealed class UiPainter
    {
        /// <summary>
        /// ارتفاع الشاشة المرجعية. الجوال 700 بدل 1080: نفس التصميم يطلع أكبر بـ1.5 مرة،
        /// فالأزرار والنص يكفون للإصبع على شاشة ارتفاعها ~390 بكسل.
        /// </summary>
        public static float RefHeight => DeviceTier.Low ? 700f : 1080f;

        private Font _font;
        private Texture2D _round, _circle;
        private GUIStyle _box, _circleBox, _text;

        public float Scale => Screen.height / RefHeight;
        public float Width => Screen.width / Scale;
        public float Height => RefHeight;

        /// <summary>يبدأ الرسم بمقاس الشاشة المرجعية. يرجع المصفوفة القديمة لـEnd.</summary>
        public Matrix4x4 Begin()
        {
            Ensure();
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Scale, Scale, 1f));
            return old;
        }

        public void End(Matrix4x4 old) => GUI.matrix = old;

        /// <summary>نقطة شاشة (بكسل، الأصل تحت) لإحداثيات الرسم المرجعية (الأصل فوق).</summary>
        public Vector2 FromScreen(Vector2 pixels) => new Vector2(pixels.x / Scale, (Screen.height - pixels.y) / Scale);

        /// <summary>المنطقة الآمنة (بعيد عن النتوء والزوايا الدائرية) بإحداثيات الرسم المرجعية.</summary>
        public Rect Safe
        {
            get
            {
                var a = Screen.safeArea;
                float k = Scale;
                return new Rect(a.x / k, (Screen.height - a.yMax) / k, a.width / k, a.height / k);
            }
        }

        private void Ensure()
        {
            if (_box != null) return;
            _font = Resources.Load<Font>("Fonts/RussoOne");
            _round = Rounded(48, 16);
            _circle = Rounded(64, 31);
            _box = new GUIStyle { normal = { background = _round }, border = new RectOffset(16, 16, 16, 16) };
            _circleBox = new GUIStyle { normal = { background = _circle } };
            _text = new GUIStyle { font = _font, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        }

        public void Panel(Rect r, Color c) => Draw(r, c, _box);
        public void Circle(Rect r, Color c) => Draw(r, c, _circleBox);

        public void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public void Text(Rect r, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, float shadow = 2f)
        {
            _text.fontSize = size;
            _text.alignment = anchor;
            if (shadow > 0f)
            {
                _text.normal.textColor = new Color(0f, 0f, 0f, 0.6f * color.a);
                GUI.Label(new Rect(r.x + shadow, r.y + shadow, r.width, r.height), text, _text);
            }
            _text.normal.textColor = color;
            GUI.Label(r, text, _text);
        }

        /// <summary>نص بحد غامق سميك (شكل ملصق كرتوني مثل رسومات الشخصيات). الجوال: 4 اتجاهات بدل 8.</summary>
        public void TextOutlined(Rect r, string text, int size, Color fill, Color outline, float thickness, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            if (Event.current.type != EventType.Repaint) return;
            _text.fontSize = size;
            _text.alignment = anchor;
            _text.normal.textColor = outline;
            int dirs = DeviceTier.Low ? 4 : 8;
            for (int i = 0; i < dirs; i++)
            {
                float a = i * Mathf.PI * 2f / dirs + (dirs == 4 ? Mathf.PI / 4f : 0f);
                GUI.Label(new Rect(r.x + Mathf.Cos(a) * thickness, r.y + Mathf.Sin(a) * thickness, r.width, r.height), text, _text);
            }
            // ظل تحت (عمق)
            GUI.Label(new Rect(r.x, r.y + thickness * 1.8f, r.width, r.height), text, _text);
            _text.normal.textColor = fill;
            GUI.Label(r, text, _text);
        }

        /// <summary>نص بلونين: النص الفوقي لون والتحتي لون (تدرج كرتوني بدرجتين)، بحد غامق.</summary>
        public void TextTwoTone(Rect r, string text, int size, Color top, Color bottom, Color outline, float thickness, float split = 0.52f, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            if (Event.current.type != EventType.Repaint) return;
            TextOutlined(r, text, size, bottom, outline, thickness, anchor);
            _text.fontSize = size;
            _text.alignment = anchor;
            _text.normal.textColor = top;
            // نقص النص عند خط وسط الحروف: نحسب ارتفاع السطر الفعلي من الخط
            float lineH = _text.CalcHeight(new GUIContent(text), r.width);
            float top0 = r.y + (r.height - lineH) * (anchor == TextAnchor.UpperLeft || anchor == TextAnchor.UpperCenter || anchor == TextAnchor.UpperRight ? 0f : anchor == TextAnchor.LowerLeft || anchor == TextAnchor.LowerCenter || anchor == TextAnchor.LowerRight ? 1f : 0.5f);
            float cut = top0 + lineH * split;
            GUI.BeginClip(new Rect(r.x - 40f, r.y - 40f, r.width + 80f, cut - r.y + 40f));
            GUI.Label(new Rect(40f, 40f, r.width, r.height), text, _text);
            GUI.EndClip();
        }

        /// <summary>عرض النص بالبكسل المرجعي (للتوسيط اليدوي والشارات).</summary>
        public float TextWidth(string text, int size)
        {
            Ensure();
            _text.fontSize = size;
            return _text.CalcSize(new GUIContent(text)).x;
        }

        /// <summary>صورة بلون، مع جزء من الخامة (uv: x,y,w,h من 0 لـ1، الأصل تحت).</summary>
        public void Image(Rect r, Texture tex, Color tint, Rect? uv = null)
        {
            if (tex == null || Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = tint;
            if (uv.HasValue) GUI.DrawTextureWithTexCoords(r, tex, uv.Value, true);
            else GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        /// <summary>صورة تغطي المستطيل كامل (تنقص من الأطراف وما تتمطط)، مع إزاحة للنقطة المهمة (0..1).</summary>
        public void ImageCover(Rect r, Texture tex, Color tint, float focusX = 0.5f, float focusY = 0.5f)
        {
            if (tex == null) return;
            float ta = (float)tex.width / tex.height, ra = r.width / r.height;
            Rect uv;
            if (ra > ta) { float hh = ta / ra; uv = new Rect(0f, (1f - hh) * (1f - focusY), 1f, hh); }
            else { float ww = ra / ta; uv = new Rect((1f - ww) * focusX, 0f, ww, 1f); }
            Image(r, tex, tint, uv);
        }

        private void Draw(Rect r, Color c, GUIStyle style)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = c;
            style.Draw(r, GUIContent.none, false, false, false, false);
            GUI.color = old;
        }

        private static Texture2D Rounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
