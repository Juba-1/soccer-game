using UnityEngine;

namespace Game.Presentation.Match
{
    /// <summary>
    /// قوة الجهاز بشكل مبسط. الجوال (أو ?low=1) ياخذ نسخة أخف من المؤثرات:
    /// توهج بمستويات أقل، وجمر أقل في الجو. اللعب نفسه ما يتغير.
    /// </summary>
    public static class DeviceTier
    {
        public static readonly bool Low = Application.isMobilePlatform || LaunchOptions.Low;

        /// <summary>يقلل عدد أو معدل لو الجهاز ضعيف.</summary>
        public static float Scale(float value, float lowFactor = 0.4f) => Low ? value * lowFactor : value;
    }
}
