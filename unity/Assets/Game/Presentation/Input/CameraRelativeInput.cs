using Game.Simulation.Input;
using UnityEngine;

namespace Game.Presentation.Input
{
    /// <summary>
    /// العصا بالنسبة للشاشة، مو للملعب: "لفوق" = بعيد عن الكاميرا دائماً، حتى في الكاميرا القطرية.
    /// يتحول هنا قبل ما يدخل المحاكاة، فالمحاكاة (والخصم في الأونلاين) تستلم اتجاه الملعب مباشرة،
    /// وكل لاعب يختار كاميرته بدون ما يأثر على الثاني.
    /// </summary>
    public static class CameraRelativeInput
    {
        public static PlayerInput Rotate(PlayerInput input, float cameraYawDegrees)
        {
            if (Mathf.Abs(cameraYawDegrees) < 0.5f) return input;
            float yaw = cameraYawDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(yaw), sin = Mathf.Sin(yaw);
            Rotate(input.MoveX, input.MoveY, cos, sin, out sbyte mx, out sbyte my);
            Rotate(input.SwitchX, input.SwitchY, cos, sin, out sbyte sx, out sbyte sy);
            return new PlayerInput(mx, my, sx, sy, input.Buttons);
        }

        // الشاشة: يمين = (cos, -sin) على الملعب، فوق = (sin, cos) (اتجاه نظر الكاميرا على الأرض)
        private static void Rotate(sbyte x, sbyte y, float cos, float sin, out sbyte rx, out sbyte ry)
        {
            float wx = x * cos + y * sin;
            float wy = -x * sin + y * cos;
            rx = (sbyte)Mathf.Clamp(Mathf.RoundToInt(wx), -PlayerInput.AxisMax, PlayerInput.AxisMax);
            ry = (sbyte)Mathf.Clamp(Mathf.RoundToInt(wy), -PlayerInput.AxisMax, PlayerInput.AxisMax);
        }
    }
}
