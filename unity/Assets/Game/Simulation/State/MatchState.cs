using System;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;

namespace Game.Simulation.State
{
    /// <summary>
    /// كل حالة المباراة في لحظة واحدة. القاعدة الذهبية:
    /// أي شي يأثر على المستقبل لازم يكون هنا، ولازم يدخل في CopyFrom وComputeHash.
    /// لو أضفت حقل ونسيته في واحد منهم، اختبارات rollback والحتمية بتكشفه.
    /// </summary>
    public sealed class MatchState
    {
        public int Tick;
        public DeterministicRandom Rng;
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

        /// <summary>قيمة "ما صار" لأي توقيت.</summary>
        public const int Never = int.MinValue;
        /// <summary>عدد الأزرار المتتبعة (أول بتات InputButtons).</summary>
        public const int ButtonCount = 7;

        private MatchState() { }

        /// <summary>مباراة جديدة بتشكيلة البداية والكرة في النص.</summary>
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
                ControlledPlayer = new int[teams.ControllerCount],
                HeldButtons = new InputButtons[teams.ControllerCount],
                PressTick = NewTickArray(teams.ControllerCount * ButtonCount),
                HoldStartTick = NewTickArray(teams.ControllerCount * ButtonCount),
                ReleaseTick = NewTickArray(teams.ControllerCount * ButtonCount),
            };

            for (int team = 0; team < teams.TeamCount; team++)
            {
                // الفريق 0 يهاجم +X، والفريق 1 يهاجم -X
                Fixed side = team == 0 ? Fixed.One : -Fixed.One;
                for (int slot = 0; slot < teams.PlayersPerTeam; slot++)
                {
                    var f = teams.KickoffFormation[slot];
                    state.Players[PlayerIndex(config, team, slot)] = new PlayerState
                    {
                        Team = team,
                        IsGoalkeeper = slot == 0,
                        Position = new FixedVector2(f.X * config.Pitch.HalfLength * side, f.Y * config.Pitch.HalfWidth * side),
                        Velocity = FixedVector2.Zero,
                        Facing = new FixedVector2(side, Fixed.Zero),
                        Action = PlayerAction.None,
                        ActionStartTick = Never,
                        RecoveryEndTick = Never,
                        PickupLockUntilTick = Never,
                    };
                }
            }

            // كل يد تبدأ على أول لاعب ميدان في فريقها
            for (int c = 0; c < teams.ControllerCount; c++)
                state.ControlledPlayer[c] = PlayerIndex(config, ControllerTeam(config, c), 1);

            state.Ball = new BallState
            {
                Position = FixedVector2.Zero,
                Velocity = FixedVector2.Zero,
                Height = Fixed.Zero,
                VerticalVelocity = Fixed.Zero,
                CarrierIndex = BallState.NoCarrier,
            };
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
                ControlledPlayer = new int[ControlledPlayer.Length],
                HeldButtons = new InputButtons[HeldButtons.Length],
                PressTick = new int[PressTick.Length],
                HoldStartTick = new int[HoldStartTick.Length],
                ReleaseTick = new int[ReleaseTick.Length],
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
            Array.Copy(other.Players, Players, Players.Length);
            Ball = other.Ball;
            Array.Copy(other.ControlledPlayer, ControlledPlayer, ControlledPlayer.Length);
            Array.Copy(other.HeldButtons, HeldButtons, HeldButtons.Length);
            Array.Copy(other.PressTick, PressTick, PressTick.Length);
            Array.Copy(other.HoldStartTick, HoldStartTick, HoldStartTick.Length);
            Array.Copy(other.ReleaseTick, ReleaseTick, ReleaseTick.Length);
        }

        /// <summary>بصمة الحالة. نفس البصمة = نفس المباراة بالضبط (للاختبارات وكشف عدم التزامن في الأونلاين).</summary>
        public ulong ComputeHash()
        {
            var h = new StateHasher();
            h.Add(Tick);
            h.Add(Rng.State);
            h.Add(Players.Length);
            for (int i = 0; i < Players.Length; i++) Players[i].AddToHash(ref h);
            Ball.AddToHash(ref h);
            h.Add(ControlledPlayer.Length);
            for (int i = 0; i < ControlledPlayer.Length; i++) h.Add(ControlledPlayer[i]);
            for (int i = 0; i < HeldButtons.Length; i++) h.Add((int)HeldButtons[i]);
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
