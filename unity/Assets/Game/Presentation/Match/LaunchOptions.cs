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
            "ice" => ArenaKind.Ice,
            _ => (ArenaKind?)null,
        };

        /// <summary>وضع العرض: الكمبيوتر يلعب الجهتين، بدون قائمة (للصور في CI).</summary>
        public static bool Demo => Get("demo") == "1";

        /// <summary>يدخل المباراة مباشرة بدون القائمة.</summary>
        public static bool Play => Get("play") == "1";

        /// <summary>
        /// ?screen=title|main|difficulty|online|code|side|select|vs: يفتح شاشة من القائمة مباشرة (لقطات CI، D-079).
        /// ومع ?play=1: pause|fulltime تفتح قائمة الإيقاف أو نهاية المباراة.
        /// </summary>
        public static string Screen => Get("screen");

        /// <summary>أي خيار من الرابط (نص صغير)، أو null.</summary>
        public static string Value(string key) => Get(key);

        /// <summary>يجبر أزرار اللمس تطلع (للتجربة على الكمبيوتر).</summary>
        public static bool ForceTouch => Get("touch") == "1";

        /// <summary>يدخل الأونلاين مباشرة (?online=1)، في الغرفة ?room=اسم (أو "play").</summary>
        public static bool Online => Get("online") == "1";
        public static string Room => Get("room");

        /// <summary>الكمبيوتر يلعب بدالنا في الأونلاين (?bot=1): لتجربة CI بين صفحتين.</summary>
        public static bool Bot => Get("bot") == "1";

        /// <summary>يجبر نسخة المؤثرات الخفيفة (مثل الجوال).</summary>
        public static bool Low => Get("low") == "1";

        /// <summary>?fps=1: يعرض زمن الإطار في الزاوية.</summary>
        public static bool ShowFps => Get("fps") == "1";

        /// <summary>?fxkeys=1: F8 يجمد اللقطة ويشغل/يطفي كل مؤثرات الشكل (للمقارنة).</summary>
        public static bool FxKeys => Get("fxkeys") == "1";

        /// <summary>?fxdemo=iceshot أو fireshot (واختياري @ثواني بعد الركلة، مثل iceshot@0.6): لقطة مؤثرات مبرمجة تتجمد للتصوير (D-080).</summary>
        public static string FxDemo => Get("fxdemo");

        /// <summary>?showcase=idle أو kick أو run أو back: صف شخصيات علي الست قريب من الكاميرا للصور (D-081).</summary>
        public static string Showcase => Get("showcase");

        /// <summary>?fxoff=cel,rim,bloom,squash,anticipation,particles (أو all): مؤثرات مطفية لهذا التشغيل (مقارنة وقياس).</summary>
        public static VisualFx FxOff
        {
            get
            {
                var raw = Get("fxoff");
                if (string.IsNullOrEmpty(raw)) return VisualFx.None;
                VisualFx off = VisualFx.None;
                foreach (var part in raw.Split(','))
                    off |= part.Trim() switch
                    {
                        "cel" => VisualFx.Cel, "rim" => VisualFx.Rim, "bloom" => VisualFx.Bloom, "squash" => VisualFx.Squash,
                        "anticipation" => VisualFx.Anticipation, "particles" => VisualFx.Particles, "all" => VisualFx.All, _ => VisualFx.None,
                    };
                return off;
            }
        }

        /// <summary>وضع كاميرا محدد يتجاوز المحفوظ، أو null.</summary>
        public static int? CameraOverride => Get("cam") switch
        {
            "arena" => (int)CameraMode.Arena,
            "competitive" => (int)CameraMode.Competitive,
            "classic" => (int)CameraMode.Classic,
            "cinematic" => (int)CameraMode.Cinematic,
            _ => (int?)null,
        };

        private static System.Collections.Generic.Dictionary<string, string> _args;

        /// <summary>يقرا الرابط وسطر الأوامر مرة وحدة (قراءة الرابط من المتصفح تنسخ نص كل مرة).</summary>
        private static string Get(string key)
        {
            if (_args == null)
            {
                _args = new System.Collections.Generic.Dictionary<string, string>();
                string url = Application.absoluteURL;
                if (!string.IsNullOrEmpty(url))
                {
                    int hash = url.IndexOf('#');
                    if (hash >= 0) url = url.Substring(0, hash);
                    int q = url.IndexOf('?');
                    if (q >= 0)
                        foreach (var pair in url.Substring(q + 1).Split('&'))
                        {
                            if (pair.Length == 0) continue;
                            int eq = pair.IndexOf('=');
                            string k = System.Uri.UnescapeDataString(eq >= 0 ? pair.Substring(0, eq) : pair);
                            string v = eq >= 0 ? System.Uri.UnescapeDataString(pair.Substring(eq + 1)).ToLowerInvariant() : "1";
                            _args[k] = v == "true" ? "1" : v;
                        }
                }
                var cmd = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < cmd.Length - 1; i++)
                    if (cmd[i].StartsWith("-") && cmd[i].Length > 1) _args[cmd[i].Substring(1)] = cmd[i + 1].ToLowerInvariant();
            }
            return _args.TryGetValue(key, out var value) ? value : null;
        }
    }
}
