using Game.Presentation.View;
using Game.Presentation.View.Art;
using UnityEngine;

namespace Game.Presentation.Match
{
    /// <summary>
    /// خيارات التشغيل من رابط نسخة الويب (?arena=fire&amp;demo=1&amp;cam=arena) أو من سطر الأوامر (-arena fire).
    /// لين تجي قائمة الإعدادات: تختار الملعب والكاميرا، ووضع العرض (الكمبيوتر يلعب الجهتين) للصور في CI.
    /// </summary>
    public static class LaunchOptions
    {
        /// <summary>الملعب. الافتراضي في النموذج: ملعب النار (أول ملعب بطابع فريق، D-060).</summary>
        public static ArenaKind Arena => Get("arena") == "classic" ? ArenaKind.Classic : ArenaKind.Fire;

        public static bool Demo => Get("demo") == "1";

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
