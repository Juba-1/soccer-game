using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>
    /// الألوان الثابتة لقطع الشخصيات (مواد Fx* في ملف الأطقم، tools/art/build_roster.py، D-081): ذهب الحزام، جلد البوت،
    /// فرو الأوشانكا، بلور الجليد... مأخوذة من رسومات علي. ألوان الطقم (Shirt, Shorts, Socks...) ما تمر من هنا: تجي من الفريق.
    /// نفس الأرقام في PALETTE داخل build_roster.py (للمعاينة في Blender فقط).
    /// </summary>
    public static class KitPalette
    {
        private static Color C(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);

        private static readonly Dictionary<string, Color> Colors = new Dictionary<string, Color>
        {
            { "FxGold", C(0xE0A92E) }, { "FxLeather", C(0x6E3D20) }, { "FxLeatherDark", C(0x3A2416) }, { "FxMetal", C(0xB4BCC6) },
            { "FxRed", C(0xC9202B) }, { "FxRedDark", C(0x7E141C) }, { "FxBlack", C(0x1E1B22) }, { "FxNavy", C(0x1F2D4C) },
            { "FxWhite", C(0xEEF3F8) }, { "FxGrey", C(0x9FADBB) }, { "FxBlue", C(0x52AEE6) }, { "FxCream", C(0xEDE3D2) },
            { "FxFur", C(0xD6CBB6) }, { "FxMaskRed", C(0xD02A2A) }, { "FxGlowFlame", C(0xFF7A1A) }, { "FxGlowEmber", C(0xFFC23A) },
            { "FxGlowIce", C(0xA8E8FF) }, { "FxIce", C(0xDDF3FF) }, { "FxGlass", C(0x7FD4FF) }, { "FxRope", C(0xB81E2A) },
            { "FxGoldDark", C(0xA8741C) },
        };

        public static bool TryGet(string material, out Color color) => Colors.TryGetValue(material, out color);

        /// <summary>نوع السطح في CharacterToon: الجلد والذهب والمعدن والنظارة لامعة، الفرو مثل الشعر، Glow يتوهج (لهب، بلور).</summary>
        public static int SurfaceFor(string material)
        {
            if (material.StartsWith("FxGlow", System.StringComparison.Ordinal)) return 5;
            if (material == "FxFur") return 2;
            if (material.StartsWith("FxLeather", System.StringComparison.Ordinal) || material == "FxGold" || material == "FxMetal"
                || material == "FxGoldDark" || material == "FxGlass" || material == "FxIce") return 3;
            return 0;
        }
    }
}
