using Game.Simulation.Core;
using UnityEngine;

namespace Game.Presentation.View
{
    /// <summary>
    /// التحويل الوحيد بين إحداثيات المحاكاة وإحداثيات Unity. ممنوع أي تحويل ثاني في مكان ثاني.
    /// المحاكاة: X طول الملعب، Y عرضه، Height ارتفاع.  Unity: x = X، y = Height، z = Y.
    /// </summary>
    public static class WorldSpace
    {
        public static Vector3 ToWorld(FixedVector2 ground, Fixed height) =>
            new Vector3(ground.X.ToFloat(), height.ToFloat(), ground.Y.ToFloat());

        public static Vector3 ToWorld(FixedVector2 ground) => ToWorld(ground, Fixed.Zero);

        public static Vector3 Direction(FixedVector2 dir) => new Vector3(dir.X.ToFloat(), 0f, dir.Y.ToFloat());
    }
}
