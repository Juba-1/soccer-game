using Game.Presentation.View.Art;
using UnityEngine;

namespace Game.Presentation.Match
{
    /// <summary>
    /// اختيار فريق واحد في قائمة الاختيار (D-079): العنصر (نار/ثلج)، ترتيب شخصياته الثلاث، والسكن لكل وحدة.
    /// عرض فقط: المحاكاة ما تعرف عنه شي (كل الشخصيات بنفس الأرقام)، فالأونلاين يتبادله في التعارف بس.
    /// الترتيب: الأول = القائد (الخانة 1 في المحاكاة، اللي يتحكم فيه اللاعب أول ما تبدأ المباراة).
    /// </summary>
    public sealed class SquadPick
    {
        public const int Size = 3;
        /// <summary>طول الحزمة في رسالة التعارف (عنصر، ترتيب 3، سكن 3، كم اختار، أعلام).</summary>
        public const int WireLength = 9;

        public TeamElement Element;
        /// <summary>Order[i] = رقم الشخصية في CharacterRoster.OfElement(Element) للخانة i.</summary>
        public readonly int[] Order = { 0, 1, 2 };
        /// <summary>Skins[i] = السكن المختار للشخصية في الخانة i (0 = الأساسي).</summary>
        public readonly int[] Skins = { 0, 0, 0 };

        public static SquadPick Default(TeamElement e) => new SquadPick { Element = e };

        public SquadPick Clone()
        {
            var c = new SquadPick { Element = Element };
            for (int i = 0; i < Size; i++) { c.Order[i] = Order[i]; c.Skins[i] = Skins[i]; }
            return c;
        }

        public RosterCharacter[] Roster => CharacterRoster.OfElement(Element);

        /// <summary>شخصية الخانة i (0 = القائد).</summary>
        public RosterCharacter At(int slot) => Roster[Order[slot]];

        /// <summary>الترتيب سليم: كل شخصية مرة وحدة، والسكن موجود.</summary>
        public bool Valid
        {
            get
            {
                if (Element != TeamElement.Fire && Element != TeamElement.Ice) return false;
                var roster = Roster;
                if (roster.Length < Size) return false;
                int seen = 0;
                for (int i = 0; i < Size; i++)
                {
                    int o = Order[i];
                    if (o < 0 || o >= roster.Length || (seen & (1 << o)) != 0) return false;
                    seen |= 1 << o;
                    var skins = roster[o].Skins;
                    if (Skins[i] < 0 || Skins[i] >= (skins == null ? 1 : skins.Length)) return false;
                }
                return true;
            }
        }

        public bool SameAs(SquadPick o)
        {
            if (o == null || o.Element != Element) return false;
            for (int i = 0; i < Size; i++) if (o.Order[i] != Order[i] || o.Skins[i] != Skins[i]) return false;
            return true;
        }

        /// <summary>يكتب 7 بايت (العنصر، الترتيب، السكنات). الباقي (التقدم والأعلام) يكتبه اللوبي.</summary>
        public void Write(byte[] buf, int offset)
        {
            buf[offset] = (byte)Element;
            for (int i = 0; i < Size; i++) { buf[offset + 1 + i] = (byte)Order[i]; buf[offset + 4 + i] = (byte)Skins[i]; }
        }

        /// <summary>يقرأ 7 بايت. حزمة غلط (ترتيب مكرر، سكن ما هو موجود) ترجع null.</summary>
        public static SquadPick Read(byte[] buf, int offset)
        {
            var p = new SquadPick { Element = (TeamElement)buf[offset] };
            for (int i = 0; i < Size; i++) { p.Order[i] = buf[offset + 1 + i]; p.Skins[i] = buf[offset + 4 + i]; }
            return p.Valid ? p : null;
        }

        public static TeamElement Other(TeamElement e) => e == TeamElement.Fire ? TeamElement.Ice : TeamElement.Fire;

        // ── الحفظ: آخر اختيار للاعب الأول يرجع معه المرة الجاية ──
        private const string PrefsKey = "squad.p1.v1";

        public static SquadPick LoadSaved()
        {
            var raw = PlayerPrefs.GetString(PrefsKey, "");
            var p = Default(TeamElement.Fire);
            if (raw.Length == 7)
            {
                var b = new byte[7];
                for (int i = 0; i < 7; i++) b[i] = (byte)(raw[i] - '0');
                var r = Read(b, 0);
                if (r != null) return r;
            }
            return p;
        }

        public void Save()
        {
            var b = new byte[7];
            Write(b, 0);
            var chars = new char[7];
            for (int i = 0; i < 7; i++) chars[i] = (char)('0' + b[i]);
            PlayerPrefs.SetString(PrefsKey, new string(chars));
        }
    }

    /// <summary>يبني أطقم المباراة من الاختيارين: الخانة 0 الحارس العام، والخانات 1..3 شخصيات الاختيار بأرقامها.</summary>
    public static class MatchSquads
    {
        public static TeamKit KitOf(TeamElement e) => e == TeamElement.Ice ? TeamKit.Glaciers : TeamKit.Volcanoes;

        public static TeamKit Build(SquadPick pick)
        {
            var baseKit = KitOf(pick.Element);
            var looks = new TeamKit.Look[1 + SquadPick.Size];
            var numbers = new int[1 + SquadPick.Size];
            looks[0] = baseKit.Looks[0];   // الحارس
            numbers[0] = 1;
            for (int i = 0; i < SquadPick.Size; i++)
            {
                var c = pick.At(i);
                looks[1 + i] = c.LookFor(pick.Skins[i]);
                numbers[1 + i] = c.Number;
            }
            return baseKit.WithSquad(looks, numbers);
        }

        /// <summary>الفريق 0 والفريق 1. لو الاثنين نفس العنصر (ما المفروض يصير) الثاني ياخذ العنصر الثاني بالترتيب الأساسي.</summary>
        public static TeamKit[] Build(SquadPick team0, SquadPick team1)
        {
            if (team0 == null || !team0.Valid) team0 = SquadPick.Default(TeamElement.Ice);
            if (team1 == null || !team1.Valid || team1.Element == team0.Element) team1 = SquadPick.Default(SquadPick.Other(team0.Element));
            return new[] { Build(team0), Build(team1) };
        }
    }
}
