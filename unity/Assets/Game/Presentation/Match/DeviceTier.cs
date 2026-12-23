using UnityEngine;

namespace Game.Presentation.Match
{
    /// <summary>
    /// قوة الجهاز بشكل مبسط. الجوال (أو ?low=1) ياخذ نسخة أخف من المؤثرات:
    /// توهج بمستويات أقل، وجمر أقل في الجو. اللعب نفسه ما يتغير.
    /// </summary>
    public static class DeviceTier
    {
        public static readonly bool Low = Application.isMobilePlatform || LaunchOptions.Low || IsIPadOnWeb();

        /// <summary>
        /// الآيباد في سفاري يقول عن نفسه "ماك"، فـisMobilePlatform يطلع false.
        /// على الويب: نظام ماك + شاشة لمس = آيباد (أجهزة الماك ما فيها لمس).
        /// </summary>
        private static bool IsIPadOnWeb()
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer) return false;
            string os = SystemInfo.operatingSystem ?? "";
            return os.IndexOf("Mac", System.StringComparison.OrdinalIgnoreCase) >= 0
                && UnityEngine.InputSystem.Touchscreen.current != null;
        }

        /// <summary>يقلل عدد أو معدل لو الجهاز ضعيف.</summary>
        public static float Scale(float value, float lowFactor = 0.4f) => Low ? value * lowFactor : value;
    }
}
