using System.Collections.Generic;
using System.Diagnostics;
using Game.Simulation;
using Game.Simulation.AI;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.Netcode;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// إثبات الأونلاين: جهازين (A يتحكم باليد 0، B باليد 1) يلعبون عبر شبكة مُحاكاة فيها
    /// تأخير وتذبذب وضياع حزم. لازم الاثنين ينتهون بنفس الحالة بالبت، ونفس حالة المباراة
    /// لو انلعبت بدون شبكة أصلاً.
    /// </summary>
    public class RollbackTests
    {
        private const ulong MatchSeed = 4242;

        private sealed class NetConditions
        {
            public int LatencyTicks;   // تأخير الاتجاه الواحد بالإطارات (60/ث)
            public int JitterTicks;
            public int LossPercent;
        }

        private sealed class Result
        {
            public RollbackSession A, B;
            public List<PlayerInput> InputsA = new List<PlayerInput>(), InputsB = new List<PlayerInput>();
        }

        /// <summary>
        /// يشغل مباراة أونلاين مُحاكاة لين الطرفين يأكدون `frames` إطار.
        /// cpu = true: كل جهاز يلعبه الكمبيوتر من حالته المحلية (المتوقعة)، مثل لاعب حقيقي يشوف شاشته:
        /// مدخلات واقعية توصل للحركات الخاصة والحارس والتبديل، مو ضغطات عشوائية بس.
        /// </summary>
        private static Result Play(NetConditions net, int frames, NetcodeSettings settings = null, ulong inputSeed = 7, bool cpu = false)
        {
            settings = settings ?? new NetcodeSettings();
            var cfg = MatchConfig.CreateDefault();
            var r = new Result
            {
                A = new RollbackSession(cfg, MatchSeed, settings, 0),
                B = new RollbackSession(cfg, MatchSeed, settings, 1),
            };
            var rngA = new DeterministicRandom(inputSeed);
            var rngB = new DeterministicRandom(inputSeed + 1);
            var netRng = new DeterministicRandom(99);
            var inFlight = new List<(int deliverAt, bool toA, InputPacket packet)>();
            PlayerInput? pendingA = null, pendingB = null;
            var cpuA = cpu ? new CpuController(cfg, 0, CpuLevel.Expert, inputSeed) : null;
            var cpuB = cpu ? new CpuController(cfg, 1, CpuLevel.Expert, inputSeed + 1) : null;

            for (int tick = 0; tick < frames * 4; tick++)
            {
                bool done = Finished(r.A, frames) && Finished(r.B, frames);
                if (done) break;
                bool generating = r.A.Frame < frames || r.B.Frame < frames;

                Step(r.A, ref pendingA, ref rngA, r.InputsA, 0, generating, cpuA);
                Step(r.B, ref pendingB, ref rngB, r.InputsB, 1, generating, cpuB);

                Ship(r.A, false, tick, net, ref netRng, inFlight);
                Ship(r.B, true, tick, net, ref netRng, inFlight);

                for (int k = inFlight.Count - 1; k >= 0; k--)
                {
                    if (inFlight[k].deliverAt > tick) continue;
                    (inFlight[k].toA ? r.A : r.B).Receive(inFlight[k].packet);
                    inFlight.RemoveAt(k);
                }
            }
            return r;
        }

        /// <summary>الجهاز حسب لين الإطار، ومدخلاته كلها مؤكدة، وما عنده رجوع معلّق.</summary>
        private static bool Finished(RollbackSession s, int frames) =>
            s.Frame >= frames && s.ConfirmedFrame >= frames && !s.HasPendingRollback;

        private static void Step(RollbackSession s, ref PlayerInput? pending, ref DeterministicRandom rng, List<PlayerInput> log, int controller, bool generating, CpuController cpu)
        {
            if (pending == null)
                pending = !generating ? PlayerInput.Neutral : cpu != null ? cpu.Decide(s.State) : RandomPlayerInput(ref rng);
            var frame = new FrameInput();
            frame[controller] = pending.Value;
            if (s.AdvanceFrame(frame))
            {
                log.Add(pending.Value);
                pending = null;
            }
        }

        private static PlayerInput RandomPlayerInput(ref DeterministicRandom rng)
        {
            // تغيير المدخلات كل كم إطار مثل لاعب حقيقي (مو كل إطار)
            return new PlayerInput((sbyte)rng.NextInt(-127, 128), (sbyte)rng.NextInt(-127, 128), (InputButtons)rng.NextInt(0, 64));
        }

        private static void Ship(RollbackSession from, bool toA, int tick, NetConditions net, ref DeterministicRandom rng, List<(int, bool, InputPacket)> inFlight)
        {
            foreach (var p in from.Outbox)
            {
                if (rng.NextInt(100) < net.LossPercent) continue; // ضاعت
                int delay = net.LatencyTicks + (net.JitterTicks > 0 ? rng.NextInt(net.JitterTicks + 1) : 0);
                inFlight.Add((tick + delay, toA, p));
            }
            from.Outbox.Clear();
        }

        /// <summary>نفس المباراة بدون شبكة: مدخلات كل لاعب تطبق بعد تأخير المدخلات.</summary>
        private static ulong ReferenceHash(Result r, int frames, int delay)
        {
            var sim = new MatchSimulation(MatchConfig.CreateDefault(), MatchSeed);
            for (int f = 0; f < frames; f++)
            {
                var input = new FrameInput();
                int k = f - delay;
                if (k >= 0)
                {
                    input[0] = r.InputsA[k];
                    input[1] = r.InputsB[k];
                }
                sim.Step(input);
            }
            return sim.State.ComputeHash();
        }

        private static void AssertInSync(Result r, int frames, int delay)
        {
            Assert.IsTrue(r.A.TryGetFinalHash(frames, out ulong a), "A has a final state");
            Assert.IsTrue(r.B.TryGetFinalHash(frames, out ulong b), "B has a final state");
            Assert.AreEqual(a, b, "both machines agree bit for bit");
            Assert.AreEqual(ReferenceHash(r, frames, delay), a, "and match the no-network match");
            for (int f = 60; f < frames; f += 60)
            {
                Assert.IsTrue(r.A.TryGetFinalHash(f, out ulong ha));
                Assert.IsTrue(r.B.TryGetFinalHash(f, out ulong hb));
                Assert.AreEqual(ha, hb, $"in sync at frame {f}");
            }
        }

        private const int OneMinute = 3600;

        [Test]
        public void LanConditions_NoRollbackNeeded()
        {
            // تأخير 1 إطار < تأخير المدخلات 2: المدخلات توصل قبل ما نحتاجها
            var r = Play(new NetConditions { LatencyTicks = 1 }, 1200);
            AssertInSync(r, 1200, 2);
            Assert.AreEqual(0, r.A.RollbackCount);
            Assert.AreEqual(0, r.B.RollbackCount);
        }

        [Test]
        public void TypicalOnline_100msPing_RollsBackAndStaysInSync()
        {
            // 50 ms كل اتجاه = 3 إطارات، مع تذبذب
            var r = Play(new NetConditions { LatencyTicks = 3, JitterTicks = 2 }, OneMinute);
            AssertInSync(r, OneMinute, 2);
            Assert.Greater(r.A.RollbackCount, 0, "prediction was wrong sometimes and got corrected");
            Assert.LessOrEqual(r.A.MaxRollbackDepthSeen, 8);
        }

        [Test]
        public void PacketLoss20Percent_StillInSync()
        {
            var r = Play(new NetConditions { LatencyTicks = 4, JitterTicks = 3, LossPercent = 20 }, OneMinute);
            AssertInSync(r, OneMinute, 2);
        }

        [Test]
        public void HugeLatency_WaitsInsteadOfOverPredicting_StillInSync()
        {
            // 250 ms كل اتجاه: أكثر من أقصى رجوع، فلازم الجهاز ينتظر أحياناً
            var r = Play(new NetConditions { LatencyTicks = 15, JitterTicks = 3 }, 1200);
            AssertInSync(r, 1200, 2);
            Assert.Greater(r.A.StallCount + r.B.StallCount, 0, "had to wait");
            Assert.LessOrEqual(r.A.MaxRollbackDepthSeen, 8);
            Assert.LessOrEqual(r.B.MaxRollbackDepthSeen, 8);
        }

        [Test]
        public void HigherInputDelay_MeansFewerRollbacks()
        {
            var net = new NetConditions { LatencyTicks = 3, JitterTicks = 1 };
            var low = Play(net, 1800, new NetcodeSettings { InputDelayFrames = 1 });
            var high = Play(net, 1800, new NetcodeSettings { InputDelayFrames = 3 });
            AssertInSync(low, 1800, 1);
            AssertInSync(high, 1800, 3);
            Assert.Less(high.A.FramesResimulated, low.A.FramesResimulated);
        }

        [Test]
        public void RealMatchByCpuPlayers_WithLatencyJitterAndLoss_StaysInSync()
        {
            // دقيقتين لعب حقيقي (تمرير، ضربات، حارس، أضواء...) فوق 120 ms ذهاب وإياب وضياع 10%
            const int frames = 2 * OneMinute;
            var r = Play(new NetConditions { LatencyTicks = 4, JitterTicks = 3, LossPercent = 10 }, frames, cpu: true);
            AssertInSync(r, frames, 2);
            Assert.Greater(r.A.RollbackCount, 0);
        }

        [Test]
        public void Performance_RollbackOf8Frames_FitsInAFrameBudget()
        {
            // شرط docs/online-plan.md: إعادة حساب 8 إطارات < 2 ms
            var sim = new MatchSimulation(MatchConfig.CreateDefault(), MatchSeed);
            var rng = new DeterministicRandom(1);
            for (int t = 0; t < 300; t++) sim.Step(new FrameInput { Controller0 = RandomPlayerInput(ref rng) });
            var snapshot = sim.State.Clone();
            var inputs = new FrameInput[8];
            for (int i = 0; i < 8; i++) inputs[i] = new FrameInput { Controller0 = RandomPlayerInput(ref rng), Controller1 = RandomPlayerInput(ref rng) };

            const int rounds = 300;
            var sw = Stopwatch.StartNew();
            for (int round = 0; round < rounds; round++)
            {
                sim.Restore(snapshot);
                for (int i = 0; i < 8; i++) sim.Step(inputs[i]);
                sim.State.ComputeHash();
            }
            sw.Stop();
            double msPerRollback = sw.Elapsed.TotalMilliseconds / rounds;
            TestContext.Out.WriteLine($"Rollback of 8 frames: {msPerRollback:0.000} ms");
            Assert.Less(msPerRollback, 2.0);
        }
    }
}
