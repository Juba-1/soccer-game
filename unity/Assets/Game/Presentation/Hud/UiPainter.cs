using UnityEngine;

namespace Game.Presentation.Hud
{
    /// <summary>
    /// أدوات رسم الواجهات بـIMGUI على شاشة مرجعية 1920×1080 (تتكبر وتتصغر مع الشاشة): لوحات بحواف دائرية،
    /// نص بخط Russo One بظل، وتدرجات. القوائم وأزرار اللمس تستخدمها. (MatchHud عنده نسخته القديمة.)
    /// </summary>
    public sealed class UiPainter
    {
        public const float RefHeight = 1080f;

        private Font _font;
        private Texture2D _round, _pill, _circle, _fade;
        private GUIStyle _box, _pillBox, _circleBox, _text;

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

        private void Ensure()
        {
            if (_box != null) return;
            _font = Resources.Load<Font>("Fonts/RussoOne");
            _round = Rounded(48, 16);
            _pill = Rounded(32, 15);
            _circle = Rounded(64, 31);
            _fade = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) _fade.SetPixel(0, y, new Color(1f, 1f, 1f, y / 63f));
            _fade.Apply();
            _box = new GUIStyle { normal = { background = _round }, border = new RectOffset(16, 16, 16, 16) };
            _pillBox = new GUIStyle { normal = { background = _pill }, border = new RectOffset(15, 15, 15, 15) };
            _circleBox = new GUIStyle { normal = { background = _circle } };
            _text = new GUIStyle { font = _font, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        }

        public void Panel(Rect r, Color c) => Draw(r, c, _box);
        public void Pill(Rect r, Color c) => Draw(r, c, _pillBox);
        public void Circle(Rect r, Color c) => Draw(r, c, _circleBox);

        /// <summary>تدرج رأسي من شفاف (فوق) للون (تحت). للخلفيات خلف القوائم.</summary>
        public void Fade(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _fade, ScaleMode.StretchToFill);
            GUI.color = old;
        }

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

        /// <summary>ضغطة ماوس أو لمس داخل المستطيل في هذا الحدث.</summary>
        public static bool Clicked(Rect r)
        {
            var e = Event.current;
            if (e.type != EventType.MouseDown || !r.Contains(e.mousePosition)) return false;
            e.Use();
            return true;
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
