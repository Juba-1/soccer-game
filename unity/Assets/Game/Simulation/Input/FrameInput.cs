using System;

namespace Game.Simulation.Input
{
    /// <summary>
    /// مدخلات كل أيادي التحكم في خطوة واحدة. struct بدون مصفوفات، فالنسخ رخيص
    /// والتسجيل للإعادات والإرسال في الأونلاين بسيط.
    /// </summary>
    [Serializable]
    public struct FrameInput : IEquatable<FrameInput>
    {
        /// <summary>أقصى عدد أيادي في مباراة واحدة (2 ضد 2 محلياً).</summary>
        public const int MaxControllers = 4;

        public PlayerInput Controller0;
        public PlayerInput Controller1;
        public PlayerInput Controller2;
        public PlayerInput Controller3;

        public PlayerInput this[int controller]
        {
            get
            {
                switch (controller)
                {
                    case 0: return Controller0;
                    case 1: return Controller1;
                    case 2: return Controller2;
                    case 3: return Controller3;
                    default: throw new ArgumentOutOfRangeException(nameof(controller));
                }
            }
            set
            {
                switch (controller)
                {
                    case 0: Controller0 = value; break;
                    case 1: Controller1 = value; break;
                    case 2: Controller2 = value; break;
                    case 3: Controller3 = value; break;
                    default: throw new ArgumentOutOfRangeException(nameof(controller));
                }
            }
        }

        public bool Equals(FrameInput other) =>
            Controller0.Equals(other.Controller0) && Controller1.Equals(other.Controller1) &&
            Controller2.Equals(other.Controller2) && Controller3.Equals(other.Controller3);

        public override bool Equals(object obj) => obj is FrameInput other && Equals(other);

        public override int GetHashCode() =>
            Controller0.GetHashCode() ^ (Controller1.GetHashCode() * 31) ^
            (Controller2.GetHashCode() * 961) ^ (Controller3.GetHashCode() * 29791);
    }
}
