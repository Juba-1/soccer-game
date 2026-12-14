using System;
using System.Collections.Generic;
using Game.Simulation.Config;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Simulation.Netcode
{
    /// <summary>
    /// جلسة أونلاين بتقنية Rollback (D-027، docs/online-plan.md). كل جهاز يشغل وحدة.
    ///
    /// كل إطار:
    /// 1. مدخلات اللاعب المحلي تنحجز لإطار (الحالي + تأخير المدخلات) وتنرسل.
    /// 2. لو وصلت مدخلات حقيقية للخصم تختلف عن اللي توقعناها لإطار فات: نرجع للقطة ذاك الإطار
    ///    ونعيد الحساب لين الحين بالمدخلات الصحيحة.
    /// 3. نحسب الإطار الحالي: مدخلات الخصم الحقيقية لو وصلت، وإلا نتوقع = آخر مدخلات وصلت منه.
    /// 4. لو صرنا متقدمين على الخصم أكثر من MaxRollbackFrames، نوقف (ننتظر) بدل ما نتوقع أكثر.
    ///
    /// النتيجة: كل الأجهزة توصل لنفس الحالة بالبت، والزر يستجيب فوراً بدون انتظار الشبكة.
    /// النقل (Steam وغيره) برا هذا الكلاس: يعطيه الحزم اللي وصلت وياخذ منه الحزم اللي تنرسل.
    /// </summary>
    public sealed class RollbackSession
    {
        private readonly MatchSimulation _sim;
        private readonly NetcodeSettings _settings;
        private readonly bool[] _isLocal;
        private readonly int _controllerCount;

        // مدخلات كل إطار: المؤكدة والمستخدمة فعلاً في الحساب
        private readonly List<FrameInput> _confirmedInputs = new List<FrameInput>();
        private readonly List<int> _confirmedMask = new List<int>();
        private readonly List<FrameInput> _usedInputs = new List<FrameInput>();
        private readonly int[] _contiguousConfirmed; // لكل يد: كل الإطارات قبل هذا الرقم مؤكدة

        private readonly MatchState[] _snapshots;
        private readonly int[] _snapshotFrame;
        private int _rollbackFrom = int.MaxValue;

        // بصمة الحالة في بداية كل إطار (تنكتب من جديد لو انعاد حساب الإطار)
        private readonly List<ulong> _hashAtFrame = new List<ulong>();
        private readonly List<InputPacket> _outbox = new List<InputPacket>();
        private int _remoteFrame; // آخر إطار قال الخصم إنه وصله
        private int _remoteAdvantage; // كم الخصم شايف نفسه متقدم علينا
        private readonly int[] _advantageSamples; // فرق التقدم (حقنا - حقه) لآخر الإطارات، للتنعيم
        private int _advantageSampleCount;
        private int _remoteCheckFrame;  // آخر نقطة فحص وصلت من الخصم ولسا ما قارناها
        private ulong _remoteCheckHash;
        private readonly int[] _remoteAck; // لكل يد محلية: آخر إطار أكد الخصم وصوله

        public int RollbackCount { get; private set; }
        public int MaxRollbackDepthSeen { get; private set; }
        public int StallCount { get; private set; }
        public int FramesResimulated { get; private set; }
        /// <summary>أول إطار اختلفت فيه بصمتنا عن الخصم (عدم تزامن أو تلاعب)، أو -1.</summary>
        public int DesyncFrame { get; private set; } = -1;

        public RollbackSession(MatchConfig config, ulong seed, NetcodeSettings settings, params int[] localControllers)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _sim = new MatchSimulation(config, seed);
            _controllerCount = config.Teams.ControllerCount;
            _isLocal = new bool[_controllerCount];
            foreach (int c in localControllers) _isLocal[c] = true;
            _contiguousConfirmed = new int[_controllerCount];
            _remoteAck = new int[_controllerCount];
            for (int c = 0; c < _controllerCount; c++) _remoteAck[c] = -1;

            _advantageSamples = new int[settings.TimeSyncWindow];

            int ring = settings.MaxRollbackFrames + 2;
            _snapshots = new MatchState[ring];
            _snapshotFrame = new int[ring];
            for (int i = 0; i < ring; i++) { _snapshots[i] = _sim.State.Clone(); _snapshotFrame[i] = -1; }

            // الإطارات الأولى (قبل ما يوصل أول زر بعد التأخير) محايدة ومؤكدة للكل
            for (int f = 0; f < settings.InputDelayFrames; f++)
                for (int c = 0; c < _controllerCount; c++) Confirm(f, c, PlayerInput.Neutral);
        }

        public MatchState State => _sim.State;
        public MatchConfig Config => _sim.Config;
        public int Frame => _sim.Tick;

        /// <summary>وصلت مدخلات تخالف التوقع والرجوع لها ينفذ مع الإطار الجاي.</summary>
        public bool HasPendingRollback => _rollbackFrom != int.MaxValue;

        /// <summary>كم إطار متقدمين على الخصم (موجب = لازم نبطئ شوي عشان العدالة والرجوع الأقل).</summary>
        public int FrameAdvantage => Frame - _remoteFrame;

        /// <summary>
        /// مزامنة الوقت (مثل GGPO): لو ساعتنا أسرع من الخصم، نصير دائماً قدامه ونرجع أكثر وننتظر أكثر.
        /// العلاج: الطرف المتقدم يوقف إطار أو اثنين (المشغل ما ينادي AdvanceFrame). نص الفرق بين تقدمنا وتقدمه،
        /// متوسط على آخر TimeSyncWindow إطار عشان التذبذب ما يحركه.
        /// بعد كل نصيحة بالانتظار، النافذة تبدأ من جديد (الانتظار نفسه يغير الفرق، فلازم نقيسه من أول).
        /// </summary>
        public int TakeRecommendedWait()
        {
            if (_advantageSampleCount < _advantageSamples.Length) return 0;
            int sum = 0;
            for (int i = 0; i < _advantageSamples.Length; i++) sum += _advantageSamples[i];
            int wait = sum / _advantageSamples.Length / 2;
            if (wait < _settings.TimeSyncMinWait) return 0;
            _advantageSampleCount = 0;
            return Math.Min(wait, _settings.TimeSyncMaxWait);
        }

        /// <summary>آخر إطار كل مدخلاته مؤكدة (الحالة لين قبله نهائية ومتطابقة عند الكل).</summary>
        public int ConfirmedFrame
        {
            get
            {
                int min = int.MaxValue;
                for (int c = 0; c < _controllerCount; c++) min = Math.Min(min, _contiguousConfirmed[c]);
                return min;
            }
        }

        /// <summary>
        /// بصمة الحالة النهائية في بداية إطار معين: متوفرة لما كل المدخلات قبله تتأكد وتنحسب.
        /// الطرفين يتبادلونها لكشف عدم التزامن (أو التلاعب).
        /// </summary>
        public bool TryGetFinalHash(int frame, out ulong hash)
        {
            hash = 0;
            if (frame <= 0 || frame > ConfirmedFrame || frame > Frame || _rollbackFrom < frame || frame >= _hashAtFrame.Count) return false;
            hash = _hashAtFrame[frame];
            return true;
        }

        /// <summary>الحزم الجاهزة للإرسال. الناقل ياخذها ويفضيها.</summary>
        public List<InputPacket> Outbox => _outbox;

        /// <summary>
        /// يتقدم إطار واحد بمدخلات اللاعب المحلي. يرجع false لو لازم ينتظر الخصم (متقدم أكثر من اللازم)؛
        /// وقتها نفس المدخلات تنعاد المحاولة فيها الإطار الجاي.
        /// </summary>
        public bool AdvanceFrame(in FrameInput localInput)
        {
            int frame = Frame;
            if (frame - ConfirmedFrame >= _settings.MaxRollbackFrames)
            {
                StallCount++;
                QueueSends(); // نعيد إرسال اللي ما تأكد، عشان الخصم يلحق
                return false;
            }

            int target = frame + _settings.InputDelayFrames;
            for (int c = 0; c < _controllerCount; c++)
                if (_isLocal[c]) Confirm(target, c, localInput[c]);
            QueueSends();

            ApplyRollback();
            SimulateFrame(frame);
            _advantageSamples[_advantageSampleCount % _advantageSamples.Length] = FrameAdvantage - _remoteAdvantage;
            _advantageSampleCount++;
            CheckSync();
            return true;
        }

        /// <summary>حزمة وصلت من الشبكة.</summary>
        public void Receive(InputPacket packet)
        {
            if (!Plausible(packet)) { RejectedPackets++; return; }
            if (packet.SenderFrame > _remoteFrame)
            {
                _remoteFrame = packet.SenderFrame;
                _remoteAdvantage = packet.SenderAdvantage;
            }
            if (packet.CheckFrame > _remoteCheckFrame)
            {
                _remoteCheckFrame = packet.CheckFrame;
                _remoteCheckHash = packet.CheckHash;
            }
            for (int c = 0; c < _controllerCount; c++)
                if (_isLocal[c] && packet.AckFrame > _remoteAck[c]) _remoteAck[c] = packet.AckFrame;
            if (_isLocal[packet.Controller]) return;

            for (int k = 0; k < packet.Inputs.Length; k++)
            {
                int f = packet.StartFrame + k;
                if (IsConfirmed(f, packet.Controller)) continue;
                Confirm(f, packet.Controller, packet.Inputs[k]);
                // إطار حسبناه بتوقع غلط؟ نرجع له
                if (f < Frame && !_usedInputs[f][packet.Controller].Equals(packet.Inputs[k]) && f < _rollbackFrom)
                    _rollbackFrom = f;
            }
        }

        /// <summary>حزم رفضناها لأنها مستحيلة (أرقام إطارات بعيدة جداً، يد غلط). الخصم ما يقدر يكون أبعد من كذا.</summary>
        public int RejectedPackets { get; private set; }

        /// <summary>
        /// الخصم ما يقدر يسبقنا بأكثر من MaxRollbackFrames (يوقف وينتظرنا)، فأي إطار أبعد بكثير غلط أو تلاعب.
        /// بدون هذا الفحص: حزمة وحدة بـStartFrame ضخم تحجز ذاكرة بالجيجات وتطيح الصفحة.
        /// </summary>
        private bool Plausible(InputPacket packet)
        {
            if (packet == null || packet.Inputs == null) return false;
            if (packet.Controller < 0 || packet.Controller >= _controllerCount) return false;
            long horizon = (long)Frame + _settings.MaxRollbackFrames + 2L * _settings.InputDelayFrames + _settings.MaxInputsPerPacket + 60;
            if (packet.StartFrame < 0 || (long)packet.StartFrame + packet.Inputs.Length > horizon) return false;
            if (packet.SenderFrame > horizon || packet.CheckFrame > horizon || packet.AckFrame > horizon) return false;
            return true;
        }

        /// <summary>نقطة فحص الخصم صارت نهائية عندنا بعد؟ نقارن البصمة.</summary>
        private void CheckSync()
        {
            if (_remoteCheckFrame <= 0 || DesyncFrame >= 0) return;
            if (!TryGetFinalHash(_remoteCheckFrame, out ulong mine)) return;
            if (mine != _remoteCheckHash) DesyncFrame = _remoteCheckFrame;
            _remoteCheckFrame = 0;
        }

        private void ApplyRollback()
        {
            if (_rollbackFrom >= Frame) { _rollbackFrom = int.MaxValue; return; }
            int from = _rollbackFrom;
            int to = Frame;
            _rollbackFrom = int.MaxValue;

            int slot = from % _snapshots.Length;
            if (_snapshotFrame[slot] != from)
                throw new InvalidOperationException($"Rollback to frame {from} but no snapshot (deeper than MaxRollbackFrames).");
            _sim.Restore(_snapshots[slot]);

            RollbackCount++;
            MaxRollbackDepthSeen = Math.Max(MaxRollbackDepthSeen, to - from);
            for (int f = from; f < to; f++)
            {
                SimulateFrame(f);
                FramesResimulated++;
            }
        }

        private void SimulateFrame(int frame)
        {
            int slot = frame % _snapshots.Length;
            _snapshots[slot].CopyFrom(_sim.State);
            _snapshotFrame[slot] = frame;

            var input = BuildInput(frame);
            SetUsed(frame, input);
            _sim.Step(input);
            while (_hashAtFrame.Count <= frame + 1) _hashAtFrame.Add(0);
            _hashAtFrame[frame + 1] = _sim.State.ComputeHash();
        }

        /// <summary>المؤكد لو موجود، وإلا التوقع: آخر مدخلات مؤكدة لنفس اليد.</summary>
        private FrameInput BuildInput(int frame)
        {
            var input = new FrameInput();
            for (int c = 0; c < _controllerCount; c++)
                input[c] = IsConfirmed(frame, c) ? _confirmedInputs[frame][c] : PredictedInput(frame, c);
            return input;
        }

        private PlayerInput PredictedInput(int frame, int c)
        {
            // آخر إطار مؤكد قبل هذا لنفس اليد
            int last = Math.Min(frame, _contiguousConfirmed[c]) - 1;
            return last >= 0 ? _confirmedInputs[last][c] : PlayerInput.Neutral;
        }

        private void Confirm(int frame, int c, PlayerInput value)
        {
            EnsureCapacity(frame);
            var fi = _confirmedInputs[frame];
            fi[c] = value;
            _confirmedInputs[frame] = fi;
            _confirmedMask[frame] |= 1 << c;
            while (_contiguousConfirmed[c] < _confirmedMask.Count && (_confirmedMask[_contiguousConfirmed[c]] & (1 << c)) != 0)
                _contiguousConfirmed[c]++;
        }

        private bool IsConfirmed(int frame, int c) => frame < _confirmedMask.Count && (_confirmedMask[frame] & (1 << c)) != 0;

        private void SetUsed(int frame, in FrameInput input)
        {
            EnsureCapacity(frame);
            _usedInputs[frame] = input;
        }

        private void EnsureCapacity(int frame)
        {
            while (_confirmedInputs.Count <= frame)
            {
                _confirmedInputs.Add(new FrameInput());
                _confirmedMask.Add(0);
                _usedInputs.Add(new FrameInput());
            }
        }

        /// <summary>لكل يد محلية: حزمة فيها كل الإطارات اللي الخصم ما أكد وصولها (تعويض الضياع).</summary>
        private void QueueSends()
        {
            int ack = ConfirmedFrameFromRemote();
            int check = ConfirmedFrame / _settings.SyncCheckInterval * _settings.SyncCheckInterval;
            ulong checkHash = 0;
            if (check <= 0 || !TryGetFinalHash(check, out checkHash)) check = 0;
            for (int c = 0; c < _controllerCount; c++)
            {
                if (!_isLocal[c]) continue;
                int start = _remoteAck[c] + 1;
                int end = _contiguousConfirmed[c]; // حصري
                if (end <= start) continue;
                int count = Math.Min(end - start, _settings.MaxInputsPerPacket);
                start = end - count;
                var inputs = new PlayerInput[count];
                for (int k = 0; k < count; k++) inputs[k] = _confirmedInputs[start + k][c];
                _outbox.Add(new InputPacket
                {
                    Controller = c, StartFrame = start, Inputs = inputs, SenderFrame = Frame, AckFrame = ack,
                    SenderAdvantage = FrameAdvantage, CheckFrame = check, CheckHash = checkHash,
                });
            }
        }

        /// <summary>أقل إطار متصل وصلنا من كل أيادي الخصم (نرسله كتأكيد عشان يوقف يعيد إرسال القديم).</summary>
        private int ConfirmedFrameFromRemote()
        {
            int min = int.MaxValue;
            for (int c = 0; c < _controllerCount; c++)
                if (!_isLocal[c]) min = Math.Min(min, _contiguousConfirmed[c] - 1);
            return min == int.MaxValue ? -1 : min;
        }
    }

    /// <summary>إعدادات الأونلاين. في المصنف والبطولات تكون موحدة للكل (D-014).</summary>
    public sealed class NetcodeSettings
    {
        /// <summary>تأخير ثابت لكل المدخلات (أونلاين وأوفلاين، D-027).</summary>
        public int InputDelayFrames = 2;
        /// <summary>أقصى عدد إطارات نتوقع قدام الخصم قبل ما ننتظره.</summary>
        public int MaxRollbackFrames = 8;
        /// <summary>أقصى إطارات في حزمة وحدة (لو الخصم ما أكد كثير).</summary>
        public int MaxInputsPerPacket = 32;
        /// <summary>كل كم إطار نتبادل بصمة الحالة لكشف عدم التزامن (60 = كل ثانية).</summary>
        public int SyncCheckInterval = 60;
        /// <summary>مزامنة الوقت: عدد الإطارات اللي نحسب عليها متوسط الفرق، وأقل وأكثر انتظار ينصح فيه.</summary>
        public int TimeSyncWindow = 40;
        public int TimeSyncMinWait = 1;
        public int TimeSyncMaxWait = 3;
    }
}
