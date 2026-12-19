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
        public enum Mode : byte { Menu = 0, Match = 1, Online = 2 }

        private const string DifficultyKey = "settings.difficulty";
        private const string ArenaKey = "settings.arena";
        private const string CameraKey = "camera.mode.v2";
        private const string ShakeKey = "camera.shake";
        private const string SoundKey = "match.sound";
        private const string HalfKey = "settings.half.seconds";

        public static readonly int[] HalfOptions = { 60, 120, 180 };

        /// <summary>أول تشغيل: القائمة (إلا لو الرابط طلب غير كذا). يتغير لما يضغط "العب".</summary>
        public static Mode Current = LaunchOptions.Online ? Mode.Online
            : LaunchOptions.Demo || LaunchOptions.Play ? Mode.Match : Mode.Menu;

        /// <summary>غرفة الأونلاين: اللي في الرابط، أو "play" (أول اثنين يدخلون يلعبون مع بعض).</summary>
        public static string Room => CleanRoom(LaunchOptions.Room);

        /// <summary>مدة الشوط في الأونلاين ثابتة (لازم الطرفين نفس الإعدادات بالضبط).</summary>
        public const int OnlineHalfSeconds = 120;

        private static string CleanRoom(string room)
        {
            if (string.IsNullOrEmpty(room)) return "play";
            var sb = new System.Text.StringBuilder();
            foreach (char ch in room.ToLowerInvariant())
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '-') { sb.Append(ch); if (sb.Length >= 24) break; }
            return sb.Length > 0 ? sb.ToString() : "play";
        }

        // القيم محفوظة في الذاكرة (القراءة كل إطار ما تكلف شي)، والتغيير ينكتب في PlayerPrefs على طول.
        // خيار الرابط (?arena= ?cam=) يحدد البداية بس، وبعدها اللاعب يقدر يغيرها من القائمة.
        private static CpuLevel _difficulty = (CpuLevel)Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey, (int)CpuLevel.Normal), 0, 2);
        private static ArenaKind _arena = LaunchOptions.ArenaOverride ?? (ArenaKind)Mathf.Clamp(PlayerPrefs.GetInt(ArenaKey, (int)ArenaKind.Fire), 0, 1);
        private static CameraMode _camera = CameraProfile.Sanitize(LaunchOptions.CameraOverride ?? PlayerPrefs.GetInt(CameraKey, (int)CameraMode.Arena));
        private static bool _shake = PlayerPrefs.GetFloat(ShakeKey, 1f) > 0.5f;
        private static bool _sound = PlayerPrefs.GetInt(SoundKey, 1) != 0;
        public static bool Sound
        {
            get => _sound;
            set { _sound = value; PlayerPrefs.SetInt(SoundKey, value ? 1 : 0); }
        }

        public static bool Spectating { get; set; }
        private static int _half = ValidHalf(PlayerPrefs.GetInt(HalfKey, 120));

        public static CpuLevel Difficulty
        {
            get => _difficulty;
            set { _difficulty = value; PlayerPrefs.SetInt(DifficultyKey, (int)value); }
        }

        public static ArenaKind Arena
        {
            get => _arena;
            set { _arena = value; PlayerPrefs.SetInt(ArenaKey, (int)value); }
        }

        public static CameraMode CameraView
        {
            get => _camera;
            set { _camera = value; PlayerPrefs.SetInt(CameraKey, (int)value); }
        }

        public static bool Shake
        {
            get => _shake;
            set { _shake = value; PlayerPrefs.SetFloat(ShakeKey, value ? 1f : 0f); }
        }

        public static int HalfSeconds
        {
            get => _half;
            set { _half = ValidHalf(value); PlayerPrefs.SetInt(HalfKey, _half); }
        }

        private static int ValidHalf(int s) => System.Array.IndexOf(HalfOptions, s) >= 0 ? s : 120;

        /// <summary>على الويب PlayerPrefs ما تنكتب على القرص (IndexedDB) إلا بـSave.</summary>
        public static void Save() => PlayerPrefs.Save();
    }
}
