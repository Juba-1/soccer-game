using Game.Presentation.View;
using Game.Presentation.View.Art;
using Game.Simulation.AI;
using UnityEngine;

namespace Game.Presentation.Match
{
    /// <summary>
    /// إعدادات اللاعب بين المباريات (تنحفظ في PlayerPrefs) ووضع التشغيل الحالي (قائمة أو مباراة).
    /// إعادة تحميل المشهد تبدأ مباراة جديدة بهالإعدادات، فما فيه حالة مخفية تنتقل بين المباريات.
    /// </summary>
    public static class GameSession
    {
        public enum Mode : byte { Menu = 0, Match = 1 }

        private const string DifficultyKey = "settings.difficulty";
        private const string ArenaKey = "settings.arena";
        private const string CameraKey = "camera.mode.v2";
        private const string ShakeKey = "camera.shake";
        private const string HalfKey = "settings.half.seconds";

        public static readonly int[] HalfOptions = { 60, 120, 180 };

        /// <summary>أول تشغيل: القائمة (إلا لو الرابط طلب غير كذا). يتغير لما يضغط "العب".</summary>
        public static Mode Current = LaunchOptions.Demo || LaunchOptions.Play ? Mode.Match : Mode.Menu;

        public static CpuLevel Difficulty
        {
            get => (CpuLevel)Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, (int)CpuLevel.Normal), 0, 2);
            set => PlayerPrefs.SetInt(DifficultyKey, (int)value);
        }

        public static ArenaKind Arena
        {
            get => LaunchOptions.ArenaOverride ?? (ArenaKind)Mathf.Clamp(PlayerPrefs.GetInt(ArenaKey, (int)ArenaKind.Fire), 0, 1);
            set => PlayerPrefs.SetInt(ArenaKey, (int)value);
        }

        public static CameraMode CameraView
        {
            get => CameraProfile.Sanitize(LaunchOptions.CameraOverride ?? PlayerPrefs.GetInt(CameraKey, (int)CameraMode.Arena));
            set => PlayerPrefs.SetInt(CameraKey, (int)value);
        }

        public static bool Shake
        {
            get => PlayerPrefs.GetFloat(ShakeKey, 1f) > 0.5f;
            set => PlayerPrefs.SetFloat(ShakeKey, value ? 1f : 0f);
        }

        public static int HalfSeconds
        {
            get
            {
                int s = PlayerPrefs.GetInt(HalfKey, 120);
                return System.Array.IndexOf(HalfOptions, s) >= 0 ? s : 120;
            }
            set => PlayerPrefs.SetInt(HalfKey, value);
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
