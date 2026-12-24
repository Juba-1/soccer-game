using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>عنصر الفريق: يحدد شكل مؤثراته (تسديدة، ضربة، هدف) وملعبه (docs/stadiums.md).</summary>
    public enum TeamElement : byte { Fire = 0, Wind = 1, Ice = 2 }

    /// <summary>
    /// هوية فريق في العرض: الاسم والاختصار وألوان الطقم وأشكال اللاعبين. عرض فقط، ما يأثر على اللعب.
    /// فريقين النموذج الأولي أصليين (ما فيه أي اسم أو شعار من لعبة ثانية، CLAUDE.md).
    /// </summary>
    public sealed class TeamKit
    {
        public string Name;
        public TeamElement Element;
        public string Short;
        public Color Primary;
        public Color Secondary;
        public Color Shirt, Shorts, Socks, Trim, Boots;
        public Color KeeperShirt, KeeperShorts, KeeperSocks;
        /// <summary>اللاعب i (حسب ترتيبه في الفريق): رأسه ولون بشرته وشعره.</summary>
        public Look[] Looks;

        // أرقام قصيرة وواضحة على ظهر القميص من كاميرا المباراة. الرقم ١ للحارس.
        private static readonly int[] SquadNumbers = { 7, 8, 4, 9, 6, 2, 3, 5 };
        /// <summary>أرقام خاصة لكل خانة (من اختيار الشخصيات، D-079). فاضي = الأرقام العامة.</summary>
        public int[] Numbers;
        public int NumberFor(int slot) => Numbers != null && slot >= 0 && slot < Numbers.Length ? Numbers[slot] : SquadNumbers[slot % SquadNumbers.Length];

        /// <summary>نسخة من الطقم بأشكال وأرقام تشكيلة مختارة (قائمة اختيار الشخصيات، D-079).</summary>
        public TeamKit WithSquad(Look[] looks, int[] numbers)
        {
            var k = (TeamKit)MemberwiseClone();
            k.Looks = looks;
            k.Numbers = numbers;
            return k;
        }

        public struct Look
        {
            public string Head;
            public Color Skin;
            public Color Hair;
            /// <summary>مجسم خاص (Resources) بدل لاعبنا الافتراضي، على نفس الهيكل والحركات. فاضي = الافتراضي.</summary>
            public string Model;
            /// <summary>خامة المجسم الخاص (Resources).</summary>
            public string Texture;
            /// <summary>طول عظمة الرأس ÷ طول الشخصية (للحجم).</summary>
            public float HeadRatio;
            /// <summary>لون الطقم في الخامة (Hue من 0 لـ1) اللي يتحول للون الفريق. سالب = بدون تبديل.</summary>
            public float KitHue;
            /// <summary>حركات المجسم الخاص وتوقيتاتها. فاضي = حركات لاعبنا.</summary>
            public MoveSet Moves;
            /// <summary>
            /// قطع الشخصية في ملف الأطقم (Roster/FootballerKit، D-081): يبان بس Acc_&lt;Kit&gt;_*، والقطع اللي اسمها
            /// Acc_&lt;Kit&gt;_Shirt/Shorts/Boots تاخذ مكان القميص والشورت والحذاء العادية. فاضي = لاعب عادي.
            /// السكن الجديد = Kit جديد على نفس الهيكل (مثل kindle_gold)، فالحركات ما تتغير.
            /// </summary>
            public string Kit;
            /// <summary>الرأس البديل لو ملف الأطقم مو موجود (اللاعب العادي بشكل قريب).</summary>
            public string AltHead;
            /// <summary>حجم العرض (1 = عادي، الضخام أكبر شوي). عرض فقط، اللعب نفسه.</summary>
            public float Bulk;

            public Look(string head, Color skin, Color hair)
            {
                Head = head; Skin = skin; Hair = hair; Model = null; Texture = null; HeadRatio = 0f; KitHue = -1f; Moves = null;
                Kit = null; AltHead = null; Bulk = 1f;
            }

            /// <summary>شخصية بمجسم وخامة وحركات خاصة.</summary>
            public static Look Custom(string model, string texture, float headRatio, float kitHue, MoveSet moves) =>
                new Look(null, Color.white, Color.white) { Model = model, Texture = texture, HeadRatio = headRatio, KitHue = kitHue, Moves = moves };
        }

        private static Color C(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);

        // ألوان بشرة وشعر متنوعة (اللعبة عالمية)
        private static readonly Color SkinLight = C(0xE8BFA0), SkinTan = C(0xC99470), SkinBrown = C(0x8D5B3E), SkinDark = C(0x5E3B28);
        private static readonly Color HairBlack = C(0x1A1412), HairBrown = C(0x4A2E1C), HairBlond = C(0xE2C25A), HairRed = C(0xB8402A);

        /// <summary>الصقور: أزرق ملكي، شورت أبيض. الحارس: فيروزي.</summary>
        public static readonly TeamKit Falcons = new TeamKit
        {
            Name = "DESERT FALCONS", Short = "FAL", Element = TeamElement.Wind,
            Primary = C(0x1979FC), Secondary = C(0xEDFBFF),
            Shirt = C(0x1979FC), Shorts = C(0xE3F3FF), Socks = C(0x1650BF), Trim = C(0xA1F7FF), Boots = C(0x102440),
            KeeperShirt = C(0x19E5AE), KeeperShorts = C(0x10313A), KeeperSocks = C(0x16C2A2),
            Looks = new[]
            {
                // اللاعب الأول: شخصية علي الخاصة بهيكلها وحركاتها (Tripo3D، ASSETS.md، D-057).
                // نسبة الرأس من tools/art/build_hero.py، والأصفر المرسوم (43°) يصير أزرق الفريق
                Look.Custom("Characters/HeroP1", "Characters/HeroP1_Color", 0.833f, 43.5f / 360f, MoveSet.Hero),
                new Look("Head_Neat", SkinTan, C(0x243152)),
                new Look("Head_Beard", SkinBrown, C(0xDAE5F3)),
                new Look("Head_Casual", SkinLight, HairBrown),
                new Look("Head_Hoodie", SkinDark, HairBlack),
                new Look("Head_Beach", SkinTan, HairBrown),
            },
        };

        /// <summary>البراكين: أحمر ناري، شورت أسود. الحارس: أصفر.</summary>
        public static readonly TeamKit Volcanoes = new TeamKit
        {
            Name = "RED VOLCANOES", Short = "VOL", Element = TeamElement.Fire,
            Primary = C(0xFA343D), Secondary = C(0x24182D),
            Shirt = C(0xFA343D), Shorts = C(0x24182D), Socks = C(0xDF243E), Trim = C(0xFFC858), Boots = C(0xFFF0CB),
            KeeperShirt = C(0xFFCF23), KeeperShorts = C(0x362139), KeeperSocks = C(0xFFBF1D),
            Looks = new[]
            {
                // الخانة 0 = الحارس (MatchState)، وبعده شخصيات علي الثلاث
                new Look("Head_Neat", SkinDark, HairBlack),
                CharacterRoster.Find("kindle").LookFor(),
                CharacterRoster.Find("flint").LookFor(),
                CharacterRoster.Find("magmo").LookFor(),
            },
        };

        /// <summary>الجليديين: أزرق ثلجي، شورت كحلي. الحارس: أبيض فضي. شخصياتهم من رسومات علي (CharacterRoster).</summary>
        public static readonly TeamKit Glaciers = new TeamKit
        {
            Name = "IRON GLACIERS", Short = "GLA", Element = TeamElement.Ice,
            Primary = C(0x3FB6FF), Secondary = C(0x14243D),
            Shirt = C(0x8FD6FF), Shorts = C(0x1B2D4D), Socks = C(0x2F86D6), Trim = C(0xEAF8FF), Boots = C(0xDCEBF7),
            KeeperShirt = C(0xE9F1F8), KeeperShorts = C(0x22344F), KeeperSocks = C(0xB7C9DA),
            Looks = new[]
            {
                new Look("Head_Beard", SkinTan, C(0xDAE5F3)),
                CharacterRoster.Find("sleet").LookFor(),
                CharacterRoster.Find("tundra").LookFor(),
                CharacterRoster.Find("rime").LookFor(),
            },
        };

        /// <summary>فريقي النموذج: الثلج (أزرق) ضد النار (أحمر). الصقور تبقى للحفظ.</summary>
        public static readonly TeamKit[] Default = { Glaciers, Volcanoes };
    }
}
