using Game.Presentation.View;
using Game.Presentation.View.Art;
using UnityEngine;

namespace Game.Presentation.Match
{
    /// <summary>
    /// خيارات التشغيل من رابط نسخة الويب (?arena=fire&amp;demo=1&amp;cam=arena&amp;play=1&amp;touch=1) أو من سطر الأوامر (-arena fire).
    /// تتجاوز إعدادات القائمة (GameSession). للصور في CI وللتجربة السريعة.
    /// </summary>
    public static class LaunchOptions
    {
        /// <summary>ملعب محدد من الرابط يتجاوز الإعدادات، أو null.</summary>
        public static ArenaKind? ArenaOverride => Get("arena") switch
        {
            "classic" => ArenaKind.Classic,
            "fire" => ArenaKind.Fire,
            _ => (ArenaKind?)null,
        };

        /// <summary>وضع العرض: الكمبيوتر يلعب الجهتين، بدون قائمة (للصور في CI).</summary>
        public static bool Demo => Get("demo") == "1";

        /// <summary>يدخل المباراة مباشرة بدون القائمة.</summary>
        public static bool Play => Get("play") == "1";

        /// <summary>يجبر أزرار اللمس تطلع (للتجربة على الكمبيوتر).</summary>
        public static bool ForceTouch => Get("touch") == "1";

        /// <summary>يجبر نسخة المؤثرات الخفيفة (مثل الجوال).</summary>
        public static bool Low => Get("low") == "1";

        /// <summary>وضع كاميرا محدد يتجاوز المحفوظ، أو null.</summary>
        public static int? CameraOverride => Get("cam") switch
        {
            "arena" => (int)CameraMode.Arena,
            "competitive" => (int)CameraMode.Competitive,
            "classic" => (int)CameraMode.Classic,
            "cinematic" => (int)CameraMode.Cinematic,
            _ => (int?)null,
        };

        private static string Get(string key)
        {
            string url = Application.absoluteURL;
            int q = string.IsNullOrEmpty(url) ? -1 : url.IndexOf('?');
            if (q >= 0)
            {
                foreach (var pair in url.Substring(q + 1).Split('&'))
                {
                    int eq = pair.IndexOf('=');
                    string k = eq >= 0 ? pair.Substring(0, eq) : pair;
                    if (k == key) return eq >= 0 ? pair.Substring(eq + 1).ToLowerInvariant() : "1";
                }
            }
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-" + key) return args[i + 1].ToLowerInvariant();
            return null;
        }
    }
}
