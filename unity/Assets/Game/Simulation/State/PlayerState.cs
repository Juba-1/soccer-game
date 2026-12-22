using Game.Simulation.Core;

namespace Game.Simulation.State
{
    /// <summary>وش يسوي اللاعب الحين. أي قيمة غير None = ما يقدر يتحرك.</summary>
    public enum PlayerAction : byte
    {
        None = 0,
        /// <summary>يجهز تمريرة (أرضية لو أفلت، عالية لو مسك).</summary>
        PassWindup = 1,
        /// <summary>يجهز تسديدة أو يشحنها.</summary>
        ShotWindup = 2,
        /// <summary>رجوع بعد ما طلعت الكرة.</summary>
        Recovery = 3,
        /// <summary>ضربة جسدية (بدون كرة).</summary>
        Hit = 4,
        /// <summary>زحلقة لسرقة الكرة.</summary>
        Slide = 5,
        /// <summary>قفزة مع الكرة تتفادى الزحلقة.</summary>
        Deke = 6,
        /// <summary>لفّة مع الكرة تحمي من الضربة.</summary>
        Protect = 7,
        /// <summary>تفادي ضربة قادمة (بدون كرة).</summary>
        Dodge = 8,
        /// <summary>طايح بعد ضربة.</summary>
        KnockedDown = 9,
        /// <summary>حارس يطير للكرة.</summary>
        GkDive = 10,
        /// <summary>تسديدة الضوء: يقفز ويضرب الكرة بحركة بطيئة.</summary>
        SpotlightWindup = 11,
    }

    /// <summary>حالة لاعب واحد. بيانات فقط، بدون منطق (المنطق في Systems).</summary>
    public struct PlayerState
    {
        public int Team;
        public bool IsGoalkeeper;
        public FixedVector2 Position;
        public FixedVector2 Velocity;
        /// <summary>اتجاه وجه اللاعب، طوله 1 دائماً.</summary>
        public FixedVector2 Facing;

        public PlayerAction Action;
        /// <summary>خطوة بداية الفعل الحالي (خطوة ضغطة الزر).</summary>
        public int ActionStartTick;
        /// <summary>آخر خطوة رجوع؛ بعدها يرجع حر.</summary>
        public int RecoveryEndTick;
        /// <summary>ما يقدر يلتقط الكرة قبل هذي الخطوة (بعد ما يركلها).</summary>
        public int PickupLockUntilTick;
        /// <summary>مقوّى هذي الخطوة (زر القوة ممسوك والعداد فيه نقاط).</summary>
        public bool Powered;
        /// <summary>الفعل الحالي أصاب أو طاش خلاص (الضربة ما تصيب مرتين).</summary>
        public bool ActionResolved;
        /// <summary>رجوع إضافي على الفعل الحالي (عقاب التفادي، أو اختصار الزحلقة الناجحة).</summary>
        public int ActionRecoveryOverride;
        /// <summary>درع الحارس (لغير الحراس صفر).</summary>
        public Fixed Armor;
        /// <summary>الخطوة اللي حس فيها الحارس بتسديدة جاية، أو Never.</summary>
        public int GkAlertTick;
        /// <summary>لمسة أولى محجوزة (Pass أو Shoot) تنفذ أول ما توصله الكرة، أو None.</summary>
        public Game.Simulation.Input.InputButtons QueuedKick;
        /// <summary>محمي من الضرب لين هذي الخطوة (بعد ما يقوم من طيحة، D-072).</summary>
        public int GuardUntilTick;

        public void AddToHash(ref StateHasher hasher)
        {
            hasher.Add(Team);
            hasher.Add(IsGoalkeeper);
            hasher.Add(Position);
            hasher.Add(Velocity);
            hasher.Add(Facing);
            hasher.Add((int)Action);
            hasher.Add(ActionStartTick);
            hasher.Add(RecoveryEndTick);
            hasher.Add(PickupLockUntilTick);
            hasher.Add((int)QueuedKick);
            hasher.Add(ActionResolved);
            hasher.Add(Powered);
            hasher.Add(Armor);
            hasher.Add(GkAlertTick);
            hasher.Add(ActionRecoveryOverride);
            hasher.Add(GuardUntilTick);
        }
    }
}
