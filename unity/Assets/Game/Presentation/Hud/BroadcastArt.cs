using UnityEngine;

namespace Game.Presentation.Hud
{
    // A small set of original, resolution-independent team marks and sports broadcast shapes.
    internal static class BroadcastArt
    {
        private static Texture2D falcon, volcano, crystal, tab;
        internal static readonly Color Ink = new Color(.026f,.038f,.078f,.97f);
        internal static readonly Color Ice = new Color(.33f,.86f,1f);
        internal static readonly Color Flare = new Color(1f,.39f,.19f);

        public static void Draw(Rect rect, Color tint, Texture2D tex = null)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, tex != null ? tex : Texture2D.whiteTexture);
            GUI.color = old;
        }
        public static void Tab(Rect r, Color c)
        {
            if (tab == null) tab = Texture(512, 128, (x,y) => Mathf.Clamp01(500f * Mathf.Min(x-(1-y)*.043f, 1f-x-y*.043f)));
            Draw(r, c, tab);
        }
        public static void Crest(Rect rect, int team, Color c)
        {
            if (falcon == null)
            {
                // Falcon in flight with a cut-out eye and two trailing feathers.
                falcon = Emblem(
                    new float[]{3,14, 69,24, 80,34, 97,40, 88,56, 86,47, 71,47, 56,65, 39,63, 49,51, 24,44, 14,34, 48,39, 10,27},
                    new float[]{27,52, 47,56, 32,75, 17,80, 29,65, 18,60},
                    new float[]{38,72, 59,67, 44,85, 24,90});
                volcano = Emblem(
                    new float[]{3,82, 36,31, 46,42, 21,83},
                    new float[]{29,83, 55,40, 62,30, 98,83, 75,83, 59,58, 45,83},
                    new float[]{49,39, 33,19, 49,24, 55,5, 62,22},
                    new float[]{52,83, 59,69, 68,83});
            }
            Draw(rect, c, team == 0 ? falcon : volcano);
        }
        /// <summary>شعار الفريق حسب عنصره: الريح صقر، النار بركان، الثلج بلورة.</summary>
        public static void Crest(Rect rect, Game.Presentation.View.Art.TeamElement element, Color c)
        {
            if (element == Game.Presentation.View.Art.TeamElement.Ice)
            {
                if (crystal == null)
                    // بلورة ثلج: رأس طويل بالنص وبلورتين جانبيات أقصر وقطعة صغيرة تحت
                    crystal = Emblem(
                        new float[]{50,4, 64,30, 60,78, 50,92, 40,78, 36,30},
                        new float[]{22,26, 33,40, 32,72, 24,82, 14,66, 12,40},
                        new float[]{78,26, 88,40, 86,66, 76,82, 68,72, 67,40});
                Draw(rect, c, crystal);
                return;
            }
            Crest(rect, element == Game.Presentation.View.Art.TeamElement.Wind ? 0 : 1, c);
        }
        private static Texture2D Emblem(params float[][] outlines)
        {
            return Texture(160,160,(x,y) =>
            {
                x *= 100; y *= 100;
                foreach (var poly in outlines)
                {
                    bool inside = false;
                    for (int i=0,j=poly.Length-2; i<poly.Length; j=i,i+=2)
                        if ((poly[i+1] > y) != (poly[j+1] > y) &&
                            x < (poly[j]-poly[i])*(y-poly[i+1])/(poly[j+1]-poly[i+1])+poly[i]) inside = !inside;
                    if (inside) return 1f;
                }
                return 0f;
            });
        }
        private static Texture2D Texture(int w, int h, System.Func<float,float,float> alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
                { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[w*h];
            for (int y=0; y<h; y++)
                for (int x=0; x<w; x++)
                    pixels[(h-y-1)*w+x] = new Color32(255,255,255,(byte)(255*alpha((x+.5f)/w,(y+.5f)/h)));
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }
    }
}
