using System;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;

namespace Game.Simulation.State
{
    /// <summary>مرحلة المباراة. اللعب الحر بس في Playing؛ الباقي اللاعبين واقفين.</summary>
    public enum MatchPhase : byte
    {
        /// <summary>بداية من الوسط: الماسك يمرر (أو تمرر تلقائياً)، والباقي واقفين.</summary>
        Kickoff = 0,
        Playing = 1,
        /// <summary>احتفال بعد الهدف، الوقت واقف.</summary>
        GoalScored = 2,
        FullTime = 3,
    }

    /// <summary>
    /// كل حالة المباراة في لحظة واحدة. القاعدة الذهبية:
    /// أي شي يأثر على المستقبل لازم يكون هنا، ولازم يدخل في CopyFrom وComputeHash.
    /// لو أضفت حقل ونسيته في واحد منهم، اختبارات rollback والحتمية بتكشفه.
    /// </summary>
    public sealed class MatchState
    {
        public int Tick;
        public DeterministicRandom Rng;

        public MatchPhase Phase;
        /// <summary>الخطوة اللي بدأت فيها المرحلة الحالية.</summary>
        public int PhaseStartTick;
        /// <summary>رقم الفترة: 0 و1 الشوطين، 2 وفوق أشواط إضافية بهدف ذهبي.</summary>
        public int Period;
        /// <summary>خطوات اللعب الفعلي في الفترة الحالية (الوقت يوقف في الأهداف والبدايات).</summary>
        public int PeriodClockTicks;
        /// <summary>الفريق اللي يبدأ البداية الجاية.</summary>
        public int KickoffTeam;
        /// <summary>الأهداف لكل فريق.</summary>
        public int[] Score;
        /// <summary>المباراة متوقفة لحظة الاصطدام (Hit-stop) لين قبل هذي الخطوة.</summary>
        public int HitStopUntilTick;

        // النقاط والكومبو (لكل فريق). ScoringSystem يكتبها.
        /// <summary>عداد القوة (النقاط) لكل فريق، من 0 لين السقف.</summary>
        public Fixed[] Meter;
        /// <summary>عدد الأفعال في الكومبو الحالي.</summary>
        public int[] ComboCount;
        /// <summary>أنواع الأفعال المختلفة في الكومبو الحالي (بت لكل نوع).</summary>
        public int[] ComboKinds;
        /// <summary>خطوة آخر فعل في الكومبو.</summary>
        public int[] ComboLastTick;
        /// <summary>آخر نقاط انحسبت (للواجهة: "+80 مراوغة ×4").</summary>
        public int[] LastAwardTick, LastAwardPoints, LastAwardKind, LastAwardMultiplier;
        /// <summary>
        /// الضوء (GDD §7): وقت هجوم كل فريق في نص الخصم (بالخطوات) من آخر ضوء، والوقت اللي يطلع بعده الضوء الجاي.
        /// الحد 0 = لسا ما انسحب (يسحبه SpotlightSystem من المولد أول مرة).
        /// </summary>
        public int[] SpotlightProgress, SpotlightThreshold;
        /// <summary>الضوء والضربة القاتلة الشغالين.</summary>
        public SpecialsState Specials;
        public PlayerState[] Players;
        public BallState Ball;
        /// <summary>رقم اللاعب اللي تتحكم فيه كل يد.</summary>
        public int[] ControlledPlayer;

        // ذاكرة الأزرار لكل يد (InputTrackingSystem يكتبها، والأنظمة الثانية تقراها).
        // الفهرس: يد × ButtonCount + رقم الزر.
        /// <summary>الأزرار الممسوكة في آخر خطوة لكل يد.</summary>
        public InputButtons[] HeldButtons;
        /// <summary>خطوة آخر ضغطة محفوظة لم تُستهلك بعد (Input buffer)، أو Never.</summary>
        public int[] PressTick;
        /// <summary>خطوة بداية المسكة الحالية (للضغط المطوّل والشحن)، أو Never.</summary>
        public int[] HoldStartTick;
        /// <summary>خطوة آخر إفلات، أو Never.</summary>
        public int[] ReleaseTick;
        /// <summary>العصا اليمنى كانت مدفوعة في آخر خطوة (عشان الدفة الوحدة تبدل مرة وحدة).</summary>
        public bool[] SwitchStickEngaged;

        /// <summary>قيمة "ما صار" لأي توقيت.</summary>
        public const int Never = int.MinValue;
        /// <summary>عدد الأزرار المتتبعة (أول بتات InputButtons).</summary>
        public const int ButtonCount = 6;

        private MatchState() { }

        /// <summary>يحجز حالة مباراة جديدة. MatchSimulation يرتبها للبداية بعدها.</summary>
        public static MatchState Create(MatchConfig config, ulong seed)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            var teams = config.Teams;
            if (teams.ControllerCount < 1 || teams.ControllerCount > FrameInput.MaxControllers)
                throw new ArgumentException($"ControllerCount must be 1..{FrameInput.MaxControllers}");
            if (teams.KickoffFormation == null || teams.KickoffFormation.Length != teams.PlayersPerTeam)
                throw new ArgumentException("KickoffFormation must have one entry per player.");

            var state = new MatchState
            {
                Tick = 0,
                Rng = new DeterministicRandom(seed),
                Players = new PlayerState[config.TotalPlayers],
                Phase = MatchPhase.Kickoff,
                PhaseStartTick = 0,
                Period = 0,
                PeriodClockTicks = 0,
                KickoffTeam = 0,
                HitStopUntilTick = Never,
                Score = new int[teams.TeamCount],
                Meter = new Fixed[teams.TeamCount],
                ComboCount = new int[teams.TeamCount],
                ComboKinds = new int[teams.TeamCount],
                ComboLastTick = NewTickArray(teams.TeamCount),
                LastAwardTick = NewTickArray(teams.TeamCount),
                LastAwardPoints = new int[teams.TeamCount],
                LastAwardKind = new int[teams.TeamCount],
                LastAwardMultiplier = new int[teams.TeamCount],
                SpotlightProgress = new int[teams.TeamCount],
                SpotlightThreshold = new int[teams.TeamCount],
                Specials = SpecialsState.None,
                ControlledPlayer = new int[teams.ControllerCount],
                HeldButtons = new InputButtons[teams.ControllerCount],
                PressTick = NewTickArray(teams.ControllerCount * ButtonCount),
                HoldStartTick = NewTickArray(teams.ControllerCount * ButtonCount),
                ReleaseTick = NewTickArray(teams.ControllerCount * ButtonCount),
                SwitchStickEngaged = new bool[teams.ControllerCount],
            };

            // هوية اللاعبين بس. المواقع ومين ماسك الكرة يحددها MatchFlowSystem.ResetForKickoff
            // (مكان واحد لتشكيلة البداية).
            for (int team = 0; team < teams.TeamCount; team++)
            {
                for (int slot = 0; slot < teams.PlayersPerTeam; slot++)
                {
                    state.Players[PlayerIndex(config, team, slot)] = new PlayerState
                    {
                        Team = team,
                        IsGoalkeeper = slot == 0,
                        Armor = slot == 0 ? config.Goalkeeper.ArmorMax : Fixed.Zero,
                        GkAlertTick = Never,
                        Facing = new FixedVector2(Fixed.One, Fixed.Zero),
                        Action = PlayerAction.None,
                        ActionStartTick = Never,
                        RecoveryEndTick = Never,
                        PickupLockUntilTick = Never,
                    };
                }
            }
            state.Ball = new BallState { CarrierIndex = BallState.NoCarrier, IntendedReceiver = BallState.NoCarrier, LastKicker = BallState.NoCarrier };
            return state;
        }

        public static int PlayerIndex(MatchConfig config, int team, int slot) => team * config.Teams.PlayersPerTeam + slot;

        public static int ControllerTeam(MatchConfig config, int controller) => controller % config.Teams.TeamCount;

        public static int ButtonSlot(int controller, int button) => controller * ButtonCount + button;

        private static int[] NewTickArray(int length)
        {
            var a = new int[length];
            for (int i = 0; i < a.Length; i++) a[i] = Never;
            return a;
        }

        /// <summary>نسخة كاملة مستقلة (لحفظ لقطة rollback).</summary>
        public MatchState Clone()
        {
            var copy = new MatchState
            {
                Players = new PlayerState[Players.Length],
                Score = new int[Score.Length],
                Meter = new Fixed[Meter.Length],
                ComboCount = new int[ComboCount.Length],
                ComboKinds = new int[ComboKinds.Length],
                ComboLastTick = new int[ComboLastTick.Length],
                LastAwardTick = new int[LastAwardTick.Length],
                LastAwardPoints = new int[LastAwardPoints.Length],
                LastAwardKind = new int[LastAwardKind.Length],
                LastAwardMultiplier = new int[LastAwardMultiplier.Length],
                SpotlightProgress = new int[SpotlightProgress.Length],
                SpotlightThreshold = new int[SpotlightThreshold.Length],
                ControlledPlayer = new int[ControlledPlayer.Length],
                HeldButtons = new InputButtons[HeldButtons.Length],
                PressTick = new int[PressTick.Length],
                HoldStartTick = new int[HoldStartTick.Length],
                ReleaseTick = new int[ReleaseTick.Length],
                SwitchStickEngaged = new bool[SwitchStickEngaged.Length],
            };
            copy.CopyFrom(this);
            return copy;
        }

        /// <summary>ينسخ حالة ثانية فوق هذي بدون حجز ذاكرة جديدة (للرجوع السريع في rollback).</summary>
        public void CopyFrom(MatchState other)
        {
            if (other.Players.Length != Players.Length || other.ControlledPlayer.Length != ControlledPlayer.Length)
                throw new ArgumentException("States have different shapes.");
            Tick = other.Tick;
            Rng = other.Rng;
            Phase = other.Phase;
            PhaseStartTick = other.PhaseStartTick;
            Period = other.Period;
            PeriodClockTicks = other.PeriodClockTicks;
            KickoffTeam = other.KickoffTeam;
            HitStopUntilTick = other.HitStopUntilTick;
            Array.Copy(other.Score, Score, Score.Length);
            Array.Copy(other.Meter, Meter, Meter.Length);
            Array.Copy(other.ComboCount, ComboCount, ComboCount.Length);
            Array.Copy(other.ComboKinds, ComboKinds, ComboKinds.Length);
            Array.Copy(other.ComboLastTick, ComboLastTick, ComboLastTick.Length);
            Array.Copy(other.LastAwardTick, LastAwardTick, LastAwardTick.Length);
            Array.Copy(other.LastAwardPoints, LastAwardPoints, LastAwardPoints.Length);
            Array.Copy(other.LastAwardKind, LastAwardKind, LastAwardKind.Length);
            Array.Copy(other.LastAwardMultiplier, LastAwardMultiplier, LastAwardMultiplier.Length);
            Array.Copy(other.SpotlightProgress, SpotlightProgress, SpotlightProgress.Length);
            Array.Copy(other.SpotlightThreshold, SpotlightThreshold, SpotlightThreshold.Length);
            Specials = other.Specials;
            Array.Copy(other.Players, Players, Players.Length);
            Ball = other.Ball;
            Array.Copy(other.ControlledPlayer, ControlledPlayer, ControlledPlayer.Length);
            Array.Copy(other.HeldButtons, HeldButtons, HeldButtons.Length);
            Array.Copy(other.PressTick, PressTick, PressTick.Length);
            Array.Copy(other.HoldStartTick, HoldStartTick, HoldStartTick.Length);
            Array.Copy(other.ReleaseTick, ReleaseTick, ReleaseTick.Length);
            Array.Copy(other.SwitchStickEngaged, SwitchStickEngaged, SwitchStickEngaged.Length);
        }

        /// <summary>بصمة الحالة. نفس البصمة = نفس المباراة بالضبط (للاختبارات وكشف عدم التزامن في الأونلاين).</summary>
        public ulong ComputeHash()
        {
            var h = new StateHasher();
            h.Add(Tick);
            h.Add(Rng.State);
            h.Add((int)Phase);
            h.Add(PhaseStartTick);
            h.Add(Period);
            h.Add(PeriodClockTicks);
            h.Add(KickoffTeam);
            h.Add(HitStopUntilTick);
            for (int i = 0; i < Score.Length; i++)
            {
                h.Add(Score[i]);
                h.Add(Meter[i]);
                h.Add(ComboCount[i]);
                h.Add(ComboKinds[i]);
                h.Add(ComboLastTick[i]);
                h.Add(LastAwardTick[i]);
                h.Add(LastAwardPoints[i]);
                h.Add(LastAwardKind[i]);
                h.Add(LastAwardMultiplier[i]);
                h.Add(SpotlightProgress[i]);
                h.Add(SpotlightThreshold[i]);
            }
            Specials.AddToHash(ref h);
            h.Add(Players.Length);
            for (int i = 0; i < Players.Length; i++) Players[i].AddToHash(ref h);
            Ball.AddToHash(ref h);
            h.Add(ControlledPlayer.Length);
            for (int i = 0; i < ControlledPlayer.Length; i++) h.Add(ControlledPlayer[i]);
            for (int i = 0; i < HeldButtons.Length; i++) h.Add((int)HeldButtons[i]);
            for (int i = 0; i < SwitchStickEngaged.Length; i++) h.Add(SwitchStickEngaged[i]);
            for (int i = 0; i < PressTick.Length; i++)
            {
                h.Add(PressTick[i]);
                h.Add(HoldStartTick[i]);
                h.Add(ReleaseTick[i]);
            }
            return h.Value;
        }
    }
}
