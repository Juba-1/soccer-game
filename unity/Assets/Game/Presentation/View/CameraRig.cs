using UnityEngine;

namespace Game.Presentation.View
{
    /// <summary>
    /// الكاميرا التنافسية الافتراضية (قرار D-007): عالية وواسعة وهادئة، تتبع الكرة على طول الملعب بنعومة.
    /// الوضعين الثانيين (كلاسيكي وسينمائي) يجون في خطوة الكاميرا من خطة النموذج الأولي.
    /// الكاميرا عرض فقط: ما تأثر على المحاكاة أبداً.
    /// </summary>
    public sealed class CameraRig
    {
        // أرقام عرض (مو لعب)، تنضبط بالتجربة
        // محسوبة عشان عرض الملعب كامل (36 م) يبين، مع هامش، على شاشة 16:9
        private const float Height = 40f;
        private const float BackDistance = 36f;
        private const float LookAtZ = -3f;     // تنظر أقرب شوي عشان الجدار القريب ما ينقص
        private const float FieldOfView = 40f;
        private const float FollowSharpness = 4f;   // أعلى = تلحق الكرة أسرع
        private const float FollowRangeFactor = 0.55f; // كم تتحرك من نصف طول الملعب

        private readonly Camera _camera;
        private readonly float _maxFollowX;
        private float _x;

        public CameraRig(Camera camera, float pitchHalfLength)
        {
            _camera = camera;
            _maxFollowX = pitchHalfLength * FollowRangeFactor;
            _camera.fieldOfView = FieldOfView;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.07f, 0.08f, 0.12f);
            Place();
        }

        /// <summary>يُستدعى كل إطار عرض. يستخدم الوقت الحقيقي، وهذا مسموح لأنه عرض فقط.</summary>
        public void Follow(Vector3 target, float deltaTime)
        {
            float goal = Mathf.Clamp(target.x, -_maxFollowX, _maxFollowX);
            _x = Mathf.Lerp(_x, goal, 1f - Mathf.Exp(-FollowSharpness * deltaTime));
            Place();
        }

        private void Place()
        {
            var t = _camera.transform;
            t.position = new Vector3(_x, Height, -BackDistance);
            t.LookAt(new Vector3(_x, 0f, LookAtZ));
        }
    }
}
