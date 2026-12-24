using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>
    /// قائمة الشخصيات القابلة للاختيار (من رسومات علي، 24 ديسمبر 2026). عرض فقط: كل الشخصيات بنفس أرقام اللعب
    /// في المحاكاة (لعب عادل، ما فيه شخصية أقوى). الاسم والدور والشكل والمؤثرات بس.
    /// السكن = مجسم + خامة على نفس هيكل لاعبنا، فيتبدل بدون ما تتغير الحركات (Skins).
    /// </summary>
    public sealed class RosterCharacter
    {
        public string Id;
        public string Name;
        public TeamElement Element;
        public int Number;
        /// <summary>دور قصير يظهر في قائمة الاختيار (وصف فقط، ما يغير اللعب).</summary>
        public string Role;
        public string Tagline;
        /// <summary>صورة القائمة (Resources، بدون امتداد).</summary>
        public string Portrait;
        /// <summary>السكنات: الأول هو الأساسي. Kit = قطع الشخصية في ملف الأطقم (D-081)، Model = مجسم كامل خاص.</summary>
        public Skin[] Skins;
        /// <summary>البشرة والشعر، والرأس البديل لو ملف الأطقم مو موجود.</summary>
        public TeamKit.Look Fallback;
        /// <summary>حجم الجسم في العرض (1 = عادي). الضخم أكبر شوي (وعضلاته منفوخة في المجسم)، بدون أي أثر على اللعب.</summary>
        public float Bulk = 1f;

        public struct Skin
        {
            public string Id, Name;
            public string Model, Texture;
            /// <summary>قطع الشخصية في ملف الأطقم (Acc_&lt;Kit&gt;_*، رأس Head_&lt;Kit&gt;). فاضي = بدون.</summary>
            public string Kit;
            public float HeadRatio;
            public MoveSet Moves;
        }

        public TeamKit.Look LookFor(int skin = 0)
        {
            if (Skins != null && skin >= 0 && skin < Skins.Length && !string.IsNullOrEmpty(Skins[skin].Model))
            {
                var s = Skins[skin];
                return TeamKit.Look.Custom(s.Model, s.Texture, s.HeadRatio, -1f, s.Moves);
            }
            var look = Fallback;
            look.Bulk = Bulk;
            if (Skins != null && skin >= 0 && skin < Skins.Length && !string.IsNullOrEmpty(Skins[skin].Kit))
            {
                string kit = Skins[skin].Kit;
                look.Kit = kit;
                look.AltHead = Fallback.Head;
                look.Head = CharacterRoster.HeadFor(kit);
            }
            return look;
        }
    }

    public static class CharacterRoster
    {
        private static Color C(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);

        private static RosterCharacter.Skin[] Base(string id) => new[]
        {
            new RosterCharacter.Skin { Id = id + "_base", Name = "ORIGINAL", Kit = id, Model = null, Texture = null, HeadRatio = 0f, Moves = null },
        };

        public static readonly RosterCharacter[] All =
        {
            // ── فريق النار (أحمر) ──
            new RosterCharacter { Id = "kindle", Name = "KINDLE", Element = TeamElement.Fire, Number = 7, Role = "TRICKSTER",
                Tagline = "Dances past you, laughs about it.", Portrait = "Characters/Portraits/kindle",
                Skins = Base("kindle"), Fallback = new TeamKit.Look("Head_Casual", C(0xC99470), C(0x3A2416)) },
            new RosterCharacter { Id = "flint", Name = "FLINT", Element = TeamElement.Fire, Number = 10, Role = "STRIKER",
                Tagline = "One spark, one goal.", Portrait = "Characters/Portraits/flint",
                Skins = Base("flint"), Fallback = new TeamKit.Look("Head_Mohawk", C(0xE0B08C), C(0x4A2E1C)) },
            new RosterCharacter { Id = "magmo", Name = "MAGMO", Element = TeamElement.Fire, Number = 9, Role = "BRUISER",
                Tagline = "Champion of the molten ring.", Portrait = "Characters/Portraits/magmo",
                Skins = Base("magmo"), Fallback = new TeamKit.Look("Head_Hoodie", C(0xC99470), C(0x1A1412)), Bulk = 1.12f },
            // ── فريق الثلج (أزرق) ──
            new RosterCharacter { Id = "sleet", Name = "SLEET", Element = TeamElement.Ice, Number = 11, Role = "SPEEDSTER",
                Tagline = "Gone before the frost settles.", Portrait = "Characters/Portraits/sleet",
                Skins = Base("sleet"), Fallback = new TeamKit.Look("Head_Neat", C(0xE8BFA0), C(0xDDEFFF)) },
            new RosterCharacter { Id = "tundra", Name = "TUNDRA", Element = TeamElement.Ice, Number = 1, Role = "ENFORCER",
                Tagline = "Old, cold, and immovable.", Portrait = "Characters/Portraits/tundra",
                Skins = Base("tundra"), Fallback = new TeamKit.Look("Head_Beard", C(0xE8BFA0), C(0xE8EEF5)), Bulk = 1.14f },
            new RosterCharacter { Id = "rime", Name = "RIME", Element = TeamElement.Ice, Number = 4, Role = "ANCHOR",
                Tagline = "Wraps the game in a deep freeze.", Portrait = "Characters/Portraits/rime",
                Skins = Base("rime"), Fallback = new TeamKit.Look("Head_Hoodie", C(0xE0B08C), C(0x9FD8FF)), Bulk = 1.05f },
        };

        /// <summary>اسم رأس الشخصية في ملف الأطقم: kindle ← Head_Kindle (tools/art/build_roster.py).</summary>
        public static string HeadFor(string kit)
        {
            int bar = kit.IndexOf('_');
            string id = bar > 0 ? kit.Substring(0, bar) : kit;
            return "Head_" + char.ToUpperInvariant(id[0]) + id.Substring(1);
        }

        public static RosterCharacter Find(string id)
        {
            foreach (var c in All) if (c.Id == id) return c;
            return null;
        }

        /// <summary>شخصيات عنصر واحد بالترتيب (الفريق الأحمر = نار، الأزرق = ثلج).</summary>
        public static RosterCharacter[] OfElement(TeamElement e)
        {
            int n = 0;
            foreach (var c in All) if (c.Element == e) n++;
            var r = new RosterCharacter[n]; n = 0;
            foreach (var c in All) if (c.Element == e) r[n++] = c;
            return r;
        }
    }
}
