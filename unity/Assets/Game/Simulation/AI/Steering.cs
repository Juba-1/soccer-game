using Game.Simulation.Core;
using Game.Simulation.Input;

namespace Game.Simulation.AI
{
    /// <summary>
    /// تحويل "أبي أروح هنا" لعصا تحكم، مثل ما يسوي إنسان. أي لاعب آلي (حارس، زميل، كمبيوتر)
    /// يتحرك عن طريقها، فما فيه أي حركة ما يقدر عليها اللاعب البشري (D-010).
    /// </summary>
    public static class Steering
    {
        /// <summary>
        /// عصا باتجاه الهدف. توقف داخل stopRadius، وتخف تدريجياً داخل slowRadius عشان ما يتعدى المكان.
        /// </summary>
        public static PlayerInput Seek(FixedVector2 from, FixedVector2 target, Fixed stopRadius, Fixed slowRadius, InputButtons buttons)
        {
            FixedVector2 delta = target - from;
            Fixed dist = delta.Magnitude;
            if (dist <= stopRadius) return new PlayerInput(0, 0, buttons);
            Fixed strength = Fixed.Min(Fixed.One, dist / slowRadius);
            FixedVector2 stick = delta / dist * strength;
            return new PlayerInput(ToAxis(stick.X), ToAxis(stick.Y), buttons);
        }

        public static sbyte ToAxis(Fixed v)
        {
            int a = (v * PlayerInput.AxisMax).FloorToInt();
            return (sbyte)(a > PlayerInput.AxisMax ? PlayerInput.AxisMax : a < -PlayerInput.AxisMax ? -PlayerInput.AxisMax : a);
        }
    }
}
