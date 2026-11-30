using Game.Simulation;
using Game.Simulation.AI;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// تحمل: مباريات كثيرة بمدخلات عشوائية وكمبيوتر، ومن مواقف متطرفة (لاعبين لاصقين بالجدار، كرة سريعة جداً).
    /// في الأونلاين أي استثناء = الجهازين يطيحون، وأي خروج من الملعب = خطأ. فنثبت إنه ما يصير.
    /// </summary>
    public class RobustnessTests
    {
        [Test]
        public void ManyChaoticMatches_NeverThrow_AndEverythingStaysInsideThePitch()
        {
            var config = MatchConfig.CreateDefault();
            Fixed maxX = config.Pitch.HalfLength + config.Pitch.GoalDepth;
            Fixed maxY = config.Pitch.HalfWidth;
            for (int m = 0; m < 40; m++)
            {
                var sim = new MatchSimulation(config, (ulong)(m + 1));
                var rng = new DeterministicRandom((ulong)(m * 31 + 7));
                var cpu = new CpuController(config, 1, (CpuLevel)(m % 4), (ulong)m);
                Disturb(sim.State, config, ref rng);
                for (int t = 0; t < 900; t++)
                {
                    var input = new FrameInput();
                    input[0] = new PlayerInput((sbyte)rng.NextInt(-127, 128), (sbyte)rng.NextInt(-127, 128), (sbyte)rng.NextInt(-127, 128), (sbyte)rng.NextInt(-127, 128), (InputButtons)rng.NextInt(0, 64));
                    input[1] = cpu.Decide(sim.State);
                    sim.Step(input);
                    if (t % 150 == 0) Disturb(sim.State, config, ref rng);

                    var s = sim.State;
                    Assert.LessOrEqual(Fixed.Abs(s.Ball.Position.X), maxX, $"ball x, match {m} tick {t}");
                    Assert.LessOrEqual(Fixed.Abs(s.Ball.Position.Y), maxY, $"ball y, match {m} tick {t}");
                    for (int i = 0; i < s.Players.Length; i++)
                    {
                        Assert.LessOrEqual(Fixed.Abs(s.Players[i].Position.X), maxX, $"player {i} x, match {m} tick {t}");
                        Assert.LessOrEqual(Fixed.Abs(s.Players[i].Position.Y), maxY, $"player {i} y, match {m} tick {t}");
                    }
                }
            }
        }

        /// <summary>مواقف متطرفة: كرة حرة بسرعة عالية جداً لاتجاه عشوائي، ولاعب لاصق بالزاوية، وعداد ممتلئ.</summary>
        private static void Disturb(MatchState s, MatchConfig config, ref DeterministicRandom rng)
        {
            if (s.Phase != MatchPhase.Playing) return;
            int i = rng.NextInt(s.Players.Length);
            s.Players[i].Position = new FixedVector2(config.Pitch.HalfLength * (rng.NextInt(2) * 2 - 1), config.Pitch.HalfWidth * (rng.NextInt(2) * 2 - 1));
            if (!s.Ball.IsCarried)
            {
                Fixed a = FixedMath.TwoPi * rng.NextFixed01();
                s.Ball.Velocity = new FixedVector2(FixedMath.Cos(a), FixedMath.Sin(a)) * Fixed.FromInt(60);
            }
            s.Meter[rng.NextInt(2)] = config.Scoring.MeterMax;
        }
    }
}
