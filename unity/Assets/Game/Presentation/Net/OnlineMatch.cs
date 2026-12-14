using System;
using Game.Simulation.Config;
using Game.Simulation.Netcode;
using UnityEngine;

namespace Game.Presentation.Net
{
    /// <summary>
    /// مباراة أونلاين 1 ضد 1 عبر خادم ترحيل صغير (tools/netserver): الطرفين يدخلون نفس الغرفة،
    /// الخادم يعطي كل واحد رقم يده (0 أو 1) وبذرة المباراة، وبعدها يمرر الحزم بينهم بس.
    /// المحاكاة كلها عند الطرفين (RollbackSession)، والخادم ما يعرف شي عن اللعب.
    ///
    /// الرسايل (أول بايت):
    ///   من الخادم: 0xF0 بداية [يد، بذرة 8 بايت] · 0xF2 الخصم طلع · 0xF3 الغرفة مليانة
    ///   بين اللاعبين: 0x01 حزمة مدخلات (InputPacketCodec) · 0x02 تعارف [نسخة البروتوكول، بصمة الإعدادات 8 بايت]
    /// </summary>
    public sealed class OnlineMatch : IDisposable
    {
        public enum Phase { Connecting, Waiting, Playing, Failed }

        private const byte MsgStart = 0xF0, MsgPeerLeft = 0xF2, MsgRoomFull = 0xF3, MsgInput = 0x01, MsgHello = 0x02;
        private const byte ProtocolVersion = 1;

        private readonly MatchConfig _config;
        private readonly ulong _fingerprint;
        private readonly WebSocketLink _link;
        private readonly byte[] _buffer = new byte[4096];
        private readonly byte[] _out = new byte[InputPacketCodec.MaxSize + 16];

        public Phase Current { get; private set; } = Phase.Connecting;
        public string Error { get; private set; }
        public string Room { get; }
        public int LocalSlot { get; private set; }
        public RollbackSession Session { get; private set; }
        /// <summary>الخصم أكد إن عنده نفس نسخة اللعبة والإعدادات.</summary>
        public bool PeerVerified { get; private set; }

        public OnlineMatch(MatchConfig config, string room)
        {
            _config = config;
            _fingerprint = ConfigFingerprint.Compute(config);
            Room = room;
            _link = new WebSocketLink("/ws?room=" + Uri.EscapeDataString(room));
        }

        /// <summary>يقرأ كل اللي وصل. ينادى كل إطار قبل خطوات المحاكاة.</summary>
        public void Poll()
        {
            if (Current == Phase.Failed) return;
            var state = _link.State;
            if (state == WebSocketLink.LinkState.Closed)
            {
                Fail(Current == Phase.Playing ? "CONNECTION LOST" : "CAN'T REACH THE GAME SERVER");
                return;
            }
            if (state == WebSocketLink.LinkState.Open && Current == Phase.Connecting) Current = Phase.Waiting;

            while (_link.TryReceive(_buffer, out int length))
            {
                if (length < 1) continue;
                switch (_buffer[0])
                {
                    case MsgStart:
                        if (length < 10 || Session != null) break;
                        LocalSlot = _buffer[1];
                        if (LocalSlot >= _config.Teams.ControllerCount) { Fail("BAD START MESSAGE"); return; }
                        ulong seed = 0;
                        for (int i = 0; i < 8; i++) seed |= (ulong)_buffer[2 + i] << (8 * i);
                        Session = new RollbackSession(_config, seed, new NetcodeSettings(), LocalSlot);
                        Current = Phase.Playing;
                        SendHello();
                        Debug.Log($"Online: started in room '{Room}' as controller {LocalSlot}");
                        break;
                    case MsgPeerLeft:
                        Fail("YOUR OPPONENT LEFT");
                        return;
                    case MsgRoomFull:
                        Fail("THIS ROOM ALREADY HAS TWO PLAYERS");
                        return;
                    case MsgHello:
                        if (length < 10) break;
                        ulong fp = 0;
                        for (int i = 0; i < 8; i++) fp |= (ulong)_buffer[2 + i] << (8 * i);
                        if (_buffer[1] != ProtocolVersion || fp != _fingerprint) { Fail("YOUR OPPONENT HAS A DIFFERENT GAME VERSION"); return; }
                        PeerVerified = true;
                        break;
                    case MsgInput:
                        if (Session == null) break;
                        var body = new byte[length - 1];
                        Array.Copy(_buffer, 1, body, 0, body.Length);
                        var packet = InputPacketCodec.Read(body, body.Length, _config.Teams.ControllerCount - 1);
                        if (packet == null || packet.Controller == LocalSlot) break;   // حزمة غريبة أو تدعي إنها يدنا: نرميها
                        Session.Receive(packet);
                        break;
                }
            }
            if (Session != null && Session.DesyncFrame >= 0) Fail("MATCH OUT OF SYNC");
        }

        /// <summary>يرسل الحزم اللي جهزتها الجلسة. ينادى بعد خطوات المحاكاة.</summary>
        public void Flush()
        {
            if (Session == null || Current != Phase.Playing) return;
            foreach (var packet in Session.Outbox)
            {
                _out[0] = MsgInput;
                byte[] encoded = InputPacketCodec.Encode(packet);
                Array.Copy(encoded, 0, _out, 1, encoded.Length);
                _link.Send(_out, encoded.Length + 1);
            }
            Session.Outbox.Clear();
        }

        private void SendHello()
        {
            _out[0] = MsgHello;
            _out[1] = ProtocolVersion;
            for (int i = 0; i < 8; i++) _out[2 + i] = (byte)(_fingerprint >> (8 * i));
            _link.Send(_out, 10);
        }

        private void Fail(string message)
        {
            if (Current == Phase.Failed) return;
            Current = Phase.Failed;
            Error = message;
            Debug.Log($"Online: {message}");
        }

        public void Dispose() => _link.Dispose();
    }
}
