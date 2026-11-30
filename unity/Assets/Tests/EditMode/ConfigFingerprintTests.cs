using Game.Simulation.Config;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>بصمة الإعدادات (D-052): نفس الأرقام = نفس البصمة، وأي رقم يختلف = بصمة ثانية.</summary>
    public class ConfigFingerprintTests
    {
        [Test]
        public void SameRules_SameFingerprint()
        {
            Assert.AreEqual(ConfigFingerprint.Compute(MatchConfig.CreateDefault()), ConfigFingerprint.Compute(MatchConfig.CreateDefault()));
        }

        [Test]
        public void AnySingleNumberChanged_ChangesTheFingerprint()
        {
            ulong baseline = ConfigFingerprint.Compute(MatchConfig.CreateDefault());

            var a = MatchConfig.CreateDefault();
            a.Goalkeeper.Reach = a.Goalkeeper.Reach + Fixed.FromRaw(1); // أصغر فرق ممكن
            Assert.AreNotEqual(baseline, ConfigFingerprint.Compute(a));

            var b = MatchConfig.CreateDefault();
            b.Ai.Cpu.Levels[3].SavesForKiller = !b.Ai.Cpu.Levels[3].SavesForKiller; // داخل مصفوفة
            Assert.AreNotEqual(baseline, ConfigFingerprint.Compute(b));

            var c = MatchConfig.CreateDefault();
            c.Teams.KickoffFormation[2] = new FixedVector2(c.Teams.KickoffFormation[2].X, Fixed.Zero);
            Assert.AreNotEqual(baseline, ConfigFingerprint.Compute(c));
        }
    }
}
