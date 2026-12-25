using Game.Presentation.View;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>كاميرا الأركيد (D-083): رأس اللاعب عند الكرة تحت لوحة النتيجة دائماً، والشخصيات كبيرة وفي نص الشاشة.</summary>
    public sealed class CameraFrameTests
    {
        [TestCase(16f / 9f)]
        [TestCase(19.5f / 9f)]
        [TestCase(4f / 3f)]
        public void ArenaCameraKeepsTheBallPlayerBelowTheScoreboard(float aspect)
        {
            var profile = CameraProfile.Arena;
            float tilt = profile.PitchDegrees * Mathf.Deg2Rad, half = profile.VerticalFov * 0.5f * Mathf.Deg2Rad;
            float distance = profile.VisibleLengthFraction * 30f / (Mathf.Tan(half) * aspect);
            var go = new GameObject("cam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.aspect = aspect;
                cam.fieldOfView = profile.VerticalFov;

                // أقصى مكان مسموح: الرأس بالضبط على حد الأمان
                float ahead = CameraRig.SafeDepthAhead(distance, tilt, half);
                CameraRig.PlaceCamera(Vector2.zero, distance, tilt, half, 0f, out var position, out var rotation);
                go.transform.SetPositionAndRotation(position, rotation);
                Vector3 head = cam.WorldToViewportPoint(new Vector3(0f, CameraRig.SafeHeadHeight, ahead));
                Assert.That(head.y, Is.EqualTo(CameraRig.SafeTop).Within(0.005f));

                // اللعب العادي: القدمين حول نص الشاشة، وحجم اللاعب محترم
                Vector3 feet = cam.WorldToViewportPoint(new Vector3(0f, 0f, -profile.FarBias));
                Vector3 top = cam.WorldToViewportPoint(new Vector3(0f, 1.9f, -profile.FarBias));
                Assert.That(feet.y, Is.InRange(0.3f, 0.6f));
                Assert.That(top.y, Is.LessThan(0.8f));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
