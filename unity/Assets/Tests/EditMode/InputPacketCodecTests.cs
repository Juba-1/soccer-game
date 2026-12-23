using Game.Simulation.Input;
using Game.Simulation.Netcode;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// صيغة الحزمة على الشبكة: نفس البايتات ترجع نفس الحزمة، وأي بايتات غريبة من الطرف الثاني تنرفض.
    /// (مباريات RollbackTests كلها تمر بالبايتات كمان.)
    /// </summary>
    public class InputPacketCodecTests
    {
        private static InputPacket Sample() => new InputPacket
        {
            Controller = 1, StartFrame = 123456, SenderFrame = 123460, AckFrame = -1, SenderAdvantage = -3,
            CheckFrame = 120, CheckHash = 0xF00DCAFE12345678UL,
            Inputs = new[]
            {
                new PlayerInput(127, -127, 5, -6, InputButtons.Shoot | InputButtons.Turbo),
                new PlayerInput(0, 0, InputButtons.None),
                new PlayerInput(-40, 90, 0, 0, InputButtons.Pass | InputButtons.Power | InputButtons.Deke | InputButtons.Protect),
            },
        };

        [Test]
        public void RoundTripKeepsEveryField()
        {
            var a = Sample();
            byte[] wire = InputPacketCodec.Encode(a);
            Assert.AreEqual(29 + 3 * 6, wire.Length);
            var b = InputPacketCodec.Read(wire, wire.Length, 3);
            Assert.IsNotNull(b);
            Assert.AreEqual(a.Controller, b.Controller);
            Assert.AreEqual(a.StartFrame, b.StartFrame);
            Assert.AreEqual(a.SenderFrame, b.SenderFrame);
            Assert.AreEqual(a.AckFrame, b.AckFrame);
            Assert.AreEqual(a.SenderAdvantage, b.SenderAdvantage);
            Assert.AreEqual(a.CheckFrame, b.CheckFrame);
            Assert.AreEqual(a.CheckHash, b.CheckHash);
            Assert.AreEqual(a.Inputs.Length, b.Inputs.Length);
            for (int i = 0; i < a.Inputs.Length; i++) Assert.AreEqual(a.Inputs[i], b.Inputs[i]);
        }

        [Test]
        public void BytesAreFixedLittleEndian()
        {
            byte[] wire = InputPacketCodec.Encode(Sample());
            Assert.AreEqual(InputPacketCodec.Version, wire[0]);
            Assert.AreEqual(1, wire[1]);
            Assert.AreEqual(0x40, wire[2]); Assert.AreEqual(0xE2, wire[3]); Assert.AreEqual(0x01, wire[4]); Assert.AreEqual(0, wire[5]); // 123456
        }

        [Test]
        public void RejectsBadPackets()
        {
            byte[] wire = InputPacketCodec.Encode(Sample());
            Assert.IsNull(InputPacketCodec.Read(wire, wire.Length - 1, 3), "truncated");
            Assert.IsNull(InputPacketCodec.Read(wire, 5, 3), "too short");
            Assert.IsNull(InputPacketCodec.Read(wire, wire.Length, 0), "controller above max");

            var v = (byte[])wire.Clone(); v[0] = 99;
            Assert.IsNull(InputPacketCodec.Read(v, v.Length, 3), "unknown version");

            var axis = (byte[])wire.Clone(); axis[29] = 0x80;   // -128 على المحور
            Assert.IsNull(InputPacketCodec.Read(axis, axis.Length, 3), "axis -128");

            var buttons = (byte[])wire.Clone(); buttons[29 + 5] = 0x80;   // بت أزرار غير معروف
            Assert.IsNull(InputPacketCodec.Read(buttons, buttons.Length, 3), "unknown button bit");

            var count = (byte[])wire.Clone(); count[6] = 200;
            Assert.IsNull(InputPacketCodec.Read(count, count.Length, 3), "count too big");

            var neg = (byte[])wire.Clone(); neg[5] = 0x80;   // StartFrame سالب
            Assert.IsNull(InputPacketCodec.Read(neg, neg.Length, 3), "negative frame");
        }

        [Test]
        public void SessionRejectsImpossibleFrames()
        {
            var config = Game.Simulation.Config.MatchConfig.CreateDefault();
            var session = new RollbackSession(config, 7, new NetcodeSettings(), 0);
            var far = new InputPacket { Controller = 1, StartFrame = 100000000, Inputs = new PlayerInput[3] };
            session.Receive(far);
            var badController = new InputPacket { Controller = 9, StartFrame = 0, Inputs = new PlayerInput[1] };
            session.Receive(badController);
            var hugeCheck = new InputPacket { Controller = 1, StartFrame = 0, Inputs = new PlayerInput[1], CheckFrame = int.MaxValue };
            session.Receive(hugeCheck);
            Assert.AreEqual(3, session.RejectedPackets);
            var ok = new InputPacket { Controller = 1, StartFrame = 2, Inputs = new PlayerInput[3], SenderFrame = 1 };
            session.Receive(ok);
            Assert.AreEqual(3, session.RejectedPackets);
            Assert.IsTrue(session.AdvanceFrame(new FrameInput()));
        }

        [Test]
        public void EmptyPacketWorks()
        {
            var p = new InputPacket { Controller = 0, Inputs = new PlayerInput[0], AckFrame = 5 };
            byte[] wire = InputPacketCodec.Encode(p);
            var back = InputPacketCodec.Read(wire, wire.Length, 3);
            Assert.IsNotNull(back);
            Assert.AreEqual(0, back.Inputs.Length);
            Assert.AreEqual(5, back.AckFrame);
        }
    }
}
