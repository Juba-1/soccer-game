using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>
    /// هوية فريق في العرض: الاسم والاختصار وألوان الطقم وأشكال اللاعبين. عرض فقط، ما يأثر على اللعب.
    /// فريقين النموذج الأولي أصليين (ما فيه أي اسم أو شعار من لعبة ثانية، CLAUDE.md).
    /// </summary>
    public sealed class TeamKit
    {
        public string Name;
        public string Short;
        public Color Primary;
        public Color Secondary;
        public Color Shirt, Shorts, Socks, Trim, Boots;
        public Color KeeperShirt, KeeperShorts, KeeperSocks;
        /// <summary>اللاعب i (حسب ترتيبه في الفريق): رأسه ولون بشرته وشعره.</summary>
        public Look[] Looks;

        public struct Look
        {
            public string Head;
            public Color Skin;
            public Color Hair;
            public Look(string head, Color skin, Color hair) { Head = head; Skin = skin; Hair = hair; }
        }

        private static Color C(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);

        // ألوان بشرة وشعر متنوعة (اللعبة عالمية)
        private static readonly Color SkinLight = C(0xE8BFA0), SkinTan = C(0xC99470), SkinBrown = C(0x8D5B3E), SkinDark = C(0x5E3B28);
        private static readonly Color HairBlack = C(0x1A1412), HairBrown = C(0x4A2E1C), HairBlond = C(0xE2C25A), HairRed = C(0xB8402A);

        /// <summary>الصقور: أزرق ملكي، شورت أبيض. الحارس: فيروزي.</summary>
        public static readonly TeamKit Falcons = new TeamKit
        {
            Name = "DESERT FALCONS", Short = "FAL",
            Primary = C(0x1E5BD8), Secondary = Color.white,
            Shirt = C(0x1E5BD8), Shorts = C(0xF4F6FA), Socks = C(0x1E5BD8), Trim = C(0xF4F6FA), Boots = C(0x15161A),
            KeeperShirt = C(0x16C2B0), KeeperShorts = C(0x10313A), KeeperSocks = C(0x16C2B0),
            Looks = new[]
            {
                new Look("Head_Neat", SkinTan, HairBlack),
                new Look("Head_Beard", SkinBrown, HairBlack),
                new Look("Head_Casual", SkinLight, HairBrown),
                new Look("Head_Hoodie", SkinDark, HairBlack),
                new Look("Head_Beach", SkinTan, HairBrown),
            },
        };

        /// <summary>البراكين: أحمر ناري، شورت أسود. الحارس: أصفر.</summary>
        public static readonly TeamKit Volcanoes = new TeamKit
        {
            Name = "RED VOLCANOES", Short = "VOL",
            Primary = C(0xE0321E), Secondary = C(0x16161C),
            Shirt = C(0xE0321E), Shorts = C(0x16161C), Socks = C(0xE0321E), Trim = C(0xFFB21A), Boots = C(0xF1F1F1),
            KeeperShirt = C(0xFFC21A), KeeperShorts = C(0x16161C), KeeperSocks = C(0xFFC21A),
            Looks = new[]
            {
                new Look("Head_Casual", SkinBrown, HairBlack),
                new Look("Head_Mohawk", SkinLight, HairBlond),
                new Look("Head_Beard", SkinTan, HairRed),
                new Look("Head_Neat", SkinDark, HairBlack),
                new Look("Head_Hoodie", SkinLight, HairBrown),
            },
        };

        public static readonly TeamKit[] Default = { Falcons, Volcanoes };
    }
}
