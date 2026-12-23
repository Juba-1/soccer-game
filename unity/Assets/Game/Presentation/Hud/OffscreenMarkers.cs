using Game.Presentation.View;
using Game.Presentation.View.Art;
using Game.Simulation.State;
using UnityEngine;

namespace Game.Presentation.Hud
{
    /// <summary>
    /// مؤشرات حافة الشاشة (GDD §9): أي لاعب طالع من الكاميرا يبان كدائرة بلون فريقه على الحافة باتجاهه.
    /// مهمة مع كاميرا الأركيد القريبة (D-059): الشخصيات كبيرة، فما يبان الملعب كامل.
    /// </summary>
    public sealed class OffscreenMarkers
    {
        private const float Margin = 0.035f;     // نسبة من الشاشة
        private const float SizeFraction = 0.034f;

        private readonly TeamKit[] _kits;
        private Texture2D _dot;

        public OffscreenMarkers(TeamKit[] kits) { _kits = kits; }

        /// <summary>أزرار اللمس ظاهرة: المؤشرات تبعد عن مجموعة الأزرار تحت يمين.</summary>
        public bool TouchMode { get; set; }

        // الشريط اللي فوق (النتيجة وزر الإيقاف) ما تنحط فيه مؤشرات: تنزل تحته
        private const float TopBand = 0.17f;

        public void Draw(Camera camera, MatchState state, MatchView view)
        {
            if (camera == null || Event.current.type != EventType.Repaint) return;
            if (_dot == null) _dot = MakeDot(64);
            float size = Screen.height * SizeFraction;
            for (int i = 0; i < state.Players.Length; i++)
            {
                Vector3 world = view.PlayerPosition(i) + Vector3.up * 1.1f;
                Vector3 vp = camera.WorldToViewportPoint(world);
                bool behind = vp.z < 0f;
                if (!behind && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f) continue;
                if (behind) { vp.x = 1f - vp.x; vp.y = 1f - vp.y; }
                float x = Mathf.Clamp(vp.x, Margin, 1f - Margin);
                // مع اللمس زر الإيقاف أكبر، فالحد أنزل شوي
                float y = Mathf.Clamp(vp.y, Margin, 1f - (TouchMode ? TopBand + 0.05f : TopBand));
                // أزرار اللمس تحت يمين (تقريباً ربع الشاشة): المؤشر يطلع فوقها
                if (TouchMode && x > 0.6f && y < 0.52f) y = 0.52f;
                var rect = new Rect(x * Screen.width - size * 0.5f, (1f - y) * Screen.height - size * 0.5f, size, size);
                Color team = _kits[state.Players[i].Team % _kits.Length].Primary;
                bool controlled = System.Array.IndexOf(state.ControlledPlayer, i) >= 0;
                var old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(Grow(rect, size * 0.18f), _dot);
                GUI.color = controlled ? Color.Lerp(team, Color.white, 0.35f) : team;
                GUI.DrawTexture(rect, _dot);
                GUI.color = old;
            }
        }

        private static Rect Grow(Rect r, float d) => new Rect(r.x - d, r.y - d, r.width + d * 2f, r.height + d * 2f);

        private static Texture2D MakeDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * size * 0.25f)));
                }
            tex.Apply();
            return tex;
        }
    }
}
