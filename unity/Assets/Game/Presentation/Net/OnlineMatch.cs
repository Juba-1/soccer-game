using System;
using Game.Presentation.Match;
using Game.Presentation.View.Art;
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
    ///   بين اللاعبين: 0x01 حزمة مدخلات (InputPacketCodec) · 0x02 تعارف [نسخة البروتوكول، بصمة الإعدادات 8 بايت، هوية النسخة 16،
    ///   اختيار اللوبي 9: العنصر، ترتيب 3، سكن 3، كم شخصية اختار، أعلام (1 = جاهز، 2 = ثبّت الجهة)]
    ///
    /// اللوبي (D-079): نفس الاتصال يفتح في قائمة اللوبي، والتعارف ينرسل من جديد كل ما تغير الاختيار (الخادم يمرر 0x02 بس،
    /// فما يحتاج أي تعديل فيه). لما الاثنين جاهزين، الاتصال نفسه ينتقل للمباراة (GameSession.PendingOnline).
    /// </summary>
    public sealed class OnlineMatch : IDisposable
    {
        public enum Phase { Connecting, Waiting, Playing, Failed }

        private const byte MsgStart = 0xF0, MsgPeerLeft = 0xF2, MsgRoomFull = 0xF3, MsgInput = 0x01, MsgHello = 0x02;
        private const byte ProtocolVersion = 2;

        private readonly MatchConfig _config;
        private readonly ulong _fingerprint;
        private readonly WebSocketLink _link;
        private readonly byte[] _buffer = new byte[4096];
        private readonly byte[] _out = new byte[System.Math.Max(InputPacketCodec.MaxSize + 16, 64)];

        public Phase Current { get; private set; } = Phase.Connecting;
        public string Error { get; private set; }
        public string Room { get; }
        public int LocalSlot { get; private set; }
        public RollbackSession Session { get; private set; }
        /// <summary>الخصم أكد إن عنده نفس نسخة اللعبة والإعدادات.</summary>
        public bool PeerVerified { get; private set; }

        // ── اللوبي ──
        /// <summary>في قائمة اللوبي: ما نحسب "الخصم وقف يرد" لين تبدأ المباراة (BeginMatch).</summary>
        public bool InLobby { get; private set; }
        /// <summary>الغرفة كانت مليانة (الدخول السريع يجرب الغرفة اللي بعدها).</summary>
        public bool RoomWasFull { get; private set; }
        public SquadPick PeerPick { get; private set; }
        public int PeerPicked { get; private set; }
        public bool PeerReady { get; private set; }
        public bool PeerSideLocked { get; private set; }
        private SquadPick _localPick = SquadPick.Default(TeamElement.Fire);
        private int _localPicked;
        private byte _localFlags;

        /// <summary>اللوبي: اختيار هالجهاز تغير؟ ينرسل للخصم (تعارف جديد).</summary>
        public void SetLobby(SquadPick pick, int picked, bool ready, bool sideLocked)
        {
            byte flags = (byte)((ready ? 1 : 0) | (sideLocked ? 2 : 0));
            if (pick.SameAs(_localPick) && picked == _localPicked && flags == _localFlags) return;
            _localPick = pick.Clone();
            _localPicked = picked;
            _localFlags = flags;
            if (Current == Phase.Playing) SendHello();
        }

        /// <summary>المباراة بدأت (المشهد الجديد تحمّل): من الحين نراقب إن الخصم يتقدم.</summary>
        public void BeginMatch()
        {
            InLobby = false;
            _lastAdvanceAt = Time.unscaledTime;
        }

        public OnlineMatch(MatchConfig config, string room, bool lobby) : this(config, room) { InLobby = lobby; }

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
            if (state == WebSocketLink.LinkState.Open && Current == Phase.Connecting) Current = Phase.Waiting;

            // نقرأ اللي وصل أول: الخادم يرسل "الخصم طلع" ثم يقفل، فلازم نشوف الرسالة قبل ما نقول "انقطع"
            while (Current != Phase.Failed && _link.TryReceive(_buffer, out int length))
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
                        _startedAt = Time.unscaledTime;
                        _lastAdvanceAt = Time.unscaledTime;
                        SendHello();
                        Debug.Log($"Online: started in room '{Room}' as controller {LocalSlot}");
                        break;
                    case MsgPeerLeft:
                        Fail("YOUR OPPONENT LEFT");
                        return;
                    case MsgRoomFull:
                        RoomWasFull = true;
                        Fail("THIS ROOM ALREADY HAS TWO PLAYERS");
                        return;
                    case MsgHello:
                        if (length < 10) break;
                        ulong fp = 0;
                        for (int i = 0; i < 8; i++) fp |= (ulong)_buffer[2 + i] << (8 * i);
                        if (_buffer[1] != ProtocolVersion || fp != _fingerprint || length < 10 + BuildIdLength
                            || !SameBuild(_buffer, 10)) { Fail("YOUR OPPONENT HAS A DIFFERENT GAME VERSION"); return; }
                        PeerVerified = true;
                        int lobbyAt = 10 + BuildIdLength;
                        if (length >= lobbyAt + SquadPick.WireLength)
                        {
                            var pick = SquadPick.Read(_buffer, lobbyAt);
                            if (pick != null) PeerPick = pick;
                            PeerPicked = Math.Min((int)_buffer[lobbyAt + 7], SquadPick.Size);
                            PeerReady = (_buffer[lobbyAt + 8] & 1) != 0;
                            PeerSideLocked = (_buffer[lobbyAt + 8] & 2) != 0;
                        }
                        break;
                    case MsgInput:
                        if (Session == null) break;
                        var packet = InputPacketCodec.Read(_buffer, 1, length - 1, _config.Teams.ControllerCount - 1);
                        if (packet == null || packet.Controller == LocalSlot) break;   // حزمة غريبة أو تدعي إنها يدنا: نرميها
                        Session.Receive(packet);
                        break;
                }
            }
            if (Current == Phase.Failed) return;
            if (state == WebSocketLink.LinkState.Closed)
            {
                Fail(Current == Phase.Playing ? "CONNECTION LOST" : "CAN'T REACH THE GAME SERVER");
                return;
            }
            if (Session != null && Session.DesyncFrame >= 0) { Fail("MATCH OUT OF SYNC"); return; }
            if (Current == Phase.Playing && !PeerVerified && Time.unscaledTime - _startedAt > 10f) { Fail("YOUR OPPONENT DIDN'T ANSWER"); return; }
            if (Current == Phase.Playing && !InLobby && Time.unscaledTime - _lastAdvanceAt > 12f) Fail("YOUR OPPONENT STOPPED RESPONDING");
        }

        private float _startedAt, _lastAdvanceAt;

        /// <summary>المشغل يبلغ إن المباراة تقدمت إطار (عشان نعرف لو الخصم وقف يرد).</summary>
        public void MarkAdvanced() => _lastAdvanceAt = Time.unscaledTime;

        /// <summary>ثواني من آخر تقدم (لو أكثر من نص ثانية: "ننتظر الخصم").</summary>
        public float StalledSeconds => Current == Phase.Playing && !InLobby ? Time.unscaledTime - _lastAdvanceAt : 0f;

        // هوية النسخة: نسخة اللعبة + بصمة الإعدادات ما تكفي (كود المحاكاة ممكن يختلف بنفس الإعدادات)
        private const int BuildIdLength = 16;
        private static byte[] _buildId;
        private static byte[] BuildId
        {
            get
            {
                if (_buildId != null) return _buildId;
                _buildId = new byte[BuildIdLength];
                string id = Application.version + "|" + Application.buildGUID;
                ulong h = 1469598103934665603UL;   // FNV-1a
                ulong h2 = 1099511628211UL;
                foreach (char ch in id) { h = (h ^ ch) * 1099511628211UL; h2 = (h2 ^ ch) * 1469598103934665603UL + 7; }
                for (int i = 0; i < 8; i++) { _buildId[i] = (byte)(h >> (8 * i)); _buildId[8 + i] = (byte)(h2 >> (8 * i)); }
                return _buildId;
            }
        }

        private static bool SameBuild(byte[] data, int offset)
        {
            var mine = BuildId;
            for (int i = 0; i < BuildIdLength; i++) if (data[offset + i] != mine[i]) return false;
            return true;
        }

        /// <summary>يرسل الحزم اللي جهزتها الجلسة. ينادى بعد خطوات المحاكاة.</summary>
        public void Flush()
        {
            if (Session == null || Current != Phase.Playing) return;
            foreach (var packet in Session.Outbox)
            {
                _out[0] = MsgInput;
                int n = InputPacketCodec.Write(packet, _out, 1);
                _link.Send(_out, n + 1);
            }
            Session.Outbox.Clear();
        }

        private void SendHello()
        {
            _out[0] = MsgHello;
            _out[1] = ProtocolVersion;
            for (int i = 0; i < 8; i++) _out[2 + i] = (byte)(_fingerprint >> (8 * i));
            Array.Copy(BuildId, 0, _out, 10, BuildIdLength);
            int at = 10 + BuildIdLength;
            _localPick.Write(_out, at);
            _out[at + 7] = (byte)_localPicked;
            _out[at + 8] = _localFlags;
            _link.Send(_out, at + SquadPick.WireLength);
        }

        private void Fail(string message)
        {
            if (Current == Phase.Failed) return;
            Current = Phase.Failed;
            Error = message;
            Debug.Log($"Online: {message}");
            _link.Dispose();   // الخادم يبلغ الخصم إننا طلعنا، بدل ما يجلس ينتظر
        }

        public void Dispose() => _link.Dispose();
    }
}
