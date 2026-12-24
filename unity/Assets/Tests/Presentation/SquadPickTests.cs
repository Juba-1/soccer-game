using Game.Presentation.Match;
using Game.Presentation.View.Art;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// اختيار التشكيلة (D-079): الحزمة اللي تنرسل في لوبي الأونلاين ترجع نفسها بالضبط، والحزمة الغلط ما تنقبل،
    /// والطقم المبني يحط الحارس في الخانة 0 والقائد في الخانة 1 بأرقام الشخصيات، وصورة كل شخصية في القائمة موجودة.
    /// </summary>
    public sealed class SquadPickTests
    {
        [Test]
        public void WireRoundTripKeepsOrderAndSkins()
        {
            var p = SquadPick.Default(TeamElement.Ice);
            p.Order[0] = 2; p.Order[1] = 0; p.Order[2] = 1;
            var buf = new byte[16];
            p.Write(buf, 3);
            var back = SquadPick.Read(buf, 3);
            Assert.NotNull(back);
            Assert.IsTrue(back.SameAs(p));
        }

        [Test]
        public void BadPacketsAreRejected()
        {
            var buf = new byte[7];
            SquadPick.Default(TeamElement.Fire).Write(buf, 0);
            buf[2] = buf[1];                       // نفس الشخصية مرتين
            Assert.IsNull(SquadPick.Read(buf, 0));
            SquadPick.Default(TeamElement.Fire).Write(buf, 0);
            buf[4] = 9;                            // سكن ما هو موجود
            Assert.IsNull(SquadPick.Read(buf, 0));
            SquadPick.Default(TeamElement.Fire).Write(buf, 0);
            buf[0] = (byte)TeamElement.Wind;       // عنصر ما له شخصيات
            Assert.IsNull(SquadPick.Read(buf, 0));
        }

        [Test]
        public void KitPutsKeeperFirstAndCaptainInSlotOne()
        {
            var fire = SquadPick.Default(TeamElement.Fire);
            fire.Order[0] = 2; fire.Order[1] = 0; fire.Order[2] = 1;   // القائد = Magmo
            var kits = MatchSquads.Build(SquadPick.Default(TeamElement.Ice), fire);
            Assert.AreEqual(TeamElement.Ice, kits[0].Element);
            Assert.AreEqual(TeamElement.Fire, kits[1].Element);
            var magmo = CharacterRoster.Find("magmo");
            Assert.AreEqual(4, kits[1].Looks.Length);
            Assert.AreEqual(magmo.LookFor(0).Head, kits[1].Looks[1].Head);
            Assert.AreEqual(magmo.Number, kits[1].NumberFor(1));
            Assert.AreEqual(TeamKit.Volcanoes.Looks[0].Head, kits[1].Looks[0].Head);   // الحارس العام
            Assert.IsNull(TeamKit.Volcanoes.Numbers, "building a squad must not change the shared kit");
        }

        [Test]
        public void SameElementTwiceFallsBackToTheOtherTeam()
        {
            var kits = MatchSquads.Build(SquadPick.Default(TeamElement.Fire), SquadPick.Default(TeamElement.Fire));
            Assert.AreEqual(TeamElement.Fire, kits[0].Element);
            Assert.AreEqual(TeamElement.Ice, kits[1].Element);
        }

        [Test]
        public void EveryRosterCharacterHasMenuArt()
        {
            foreach (var c in CharacterRoster.All)
            {
                Assert.NotNull(Resources.Load<Texture2D>("Menu/Cut/" + c.Id), c.Id + " cut-out missing");
                Assert.NotNull(Resources.Load<Texture2D>(c.Portrait), c.Id + " portrait missing");
            }
            Assert.NotNull(Resources.Load<Texture2D>("Menu/clash"));
            Assert.NotNull(Resources.Load<Texture2D>("Menu/fire"));
            Assert.NotNull(Resources.Load<Texture2D>("Menu/ice"));
        }
    }
}
