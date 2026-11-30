using System;
using Game.Simulation.Core;

namespace Game.Simulation.Input
{
    /// <summary>
    /// أزرار يد التحكم. كل زر بت واحد، فالمدخلات صغيرة وسهلة الإرسال في الأونلاين.
    /// إضافة زر جديد = بت جديد في الآخر. ممنوع تغيير ترتيب الموجود (يكسر الإعادات القديمة).
    /// </summary>
    [Flags]
    public enum InputButtons : ushort
    {
        None = 0,
        Pass = 1 << 0,
        Shoot = 1 << 1,
        Deke = 1 << 2,
        Protect = 1 << 3,
        Turbo = 1 << 4,
        Power = 1 << 5,
        Switch = 1 << 6,
    }

    /// <summary>
    /// مدخلات يد تحكم واحدة في خطوة واحدة. هذا الشي الوحيد اللي يدخل المحاكاة من برا:
    /// اللاعب، والأونلاين، والذكاء الاصطناعي، والإعادات، كلهم يتكلمون بنفس اللغة.
    /// </summary>
    [Serializable]
    public struct PlayerInput : IEquatable<PlayerInput>
    {
        /// <summary>أقصى قيمة لمحور العصا.</summary>
        public const int AxisMax = 127;

        /// <summary>العصا على X (طول الملعب) من -127 إلى 127.</summary>
        public sbyte MoveX;
        /// <summary>العصا على Y (عرض الملعب) من -127 إلى 127.</summary>
        public sbyte MoveY;
        /// <summary>العصا اليمنى على X (التبديل اليدوي للاعب باتجاهها).</summary>
        public sbyte SwitchX;
        /// <summary>العصا اليمنى على Y.</summary>
        public sbyte SwitchY;
        public InputButtons Buttons;

        public PlayerInput(sbyte moveX, sbyte moveY, InputButtons buttons)
            : this(moveX, moveY, 0, 0, buttons) { }

        public PlayerInput(sbyte moveX, sbyte moveY, sbyte switchX, sbyte switchY, InputButtons buttons)
        {
            MoveX = moveX;
            MoveY = moveY;
            SwitchX = switchX;
            SwitchY = switchY;
            Buttons = buttons;
        }

        public static readonly PlayerInput Neutral = default;

        public bool IsHeld(InputButtons button) => (Buttons & button) != 0;

        public bool HasMove => MoveX != 0 || MoveY != 0;

        /// <summary>اتجاه العصا كمتجه طوله من 0 إلى 1 (العصا القطرية ما تعطي سرعة أكبر).</summary>
        public FixedVector2 MoveVector
        {
            get
            {
                var v = new FixedVector2(Fixed.FromRatio(MoveX, AxisMax), Fixed.FromRatio(MoveY, AxisMax));
                return v.ClampMagnitude(Fixed.One);
            }
        }

        public bool Equals(PlayerInput other) =>
            MoveX == other.MoveX && MoveY == other.MoveY &&
            SwitchX == other.SwitchX && SwitchY == other.SwitchY && Buttons == other.Buttons;
        public override bool Equals(object obj) => obj is PlayerInput other && Equals(other);
        public override int GetHashCode() =>
            ((MoveX & 0xFF) | ((MoveY & 0xFF) << 8) | ((int)Buttons << 16)) ^ (((SwitchX & 0xFF) << 4) | ((SwitchY & 0xFF) << 20));
    }
}
