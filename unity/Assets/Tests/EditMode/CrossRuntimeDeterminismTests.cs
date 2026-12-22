using Game.Simulation;
using Game.Simulation.AI;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// نفس المباراة لازم تطلع نفس البصمة على كل محرك تشغيل: .NET (tools/simtest)، وMono داخل Unity (CI)،
    /// ولاحقاً IL2CPP والويب. لو اللاعبين على أجهزة مختلفة، هذا اللي يضمن إنهم يشوفون نفس المباراة.
    ///
    /// البصمة المتوقعة مكتوبة هنا. أي تعديل مقصود في قواعد اللعب أو أرقامها يغيرها: شغّل الاختبار،
    /// وانسخ البصمة الجديدة من رسالة الفشل، وتأكد إنها نفسها في Unity قبل الدمج.
    /// </summary>
    public class CrossRuntimeDeterminismTests
    {
        private const ulong ExpectedHash = 0x1D343480EC1CC01AUL; // D-072: الضربة التزام، حماية بعد الطيحة، والكمبيوتر يزحلق ويقرأ

        [Test]
        public void FixedCpuMatch_ProducesTheSameHash_OnEveryRuntime()
        {
            var config = MatchConfig.CreateDefault();
            config.Rules.HalfDuration = Fixed.FromInt(60);
            var sim = new MatchSimulation(config, 2026);
            var a = new CpuController(config, 0, CpuLevel.Expert, 11);
            var b = new CpuController(config, 1, CpuLevel.Hard, 12);
            for (int t = 0; t < 60 * 130; t++)
            {
                var input = new FrameInput();
                input[0] = a.Decide(sim.State);
                input[1] = b.Decide(sim.State);
                sim.Step(input);
            }
            ulong actual = sim.State.ComputeHash();
            Assert.AreEqual(ExpectedHash, actual, $"actual hash 0x{actual:X16}");
        }
    }
}
