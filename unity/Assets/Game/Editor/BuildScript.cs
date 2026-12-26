using System;
using System.IO;
using Game.Presentation.Match;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// سكربت البناء اللي يشغله GitHub Actions.
    /// يجهز المشهد الرئيسي لو ناقص، ثم يبني للمنصة المطلوبة.
    /// </summary>
    public static class BuildScript
    {
        private const string MainScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Game/Ensure Main Scene")]
        public static void EnsureMainScene()
        {
            if (File.Exists(MainScenePath)) { RegisterScene(); return; }

            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.AddComponent<Camera>();
            cameraGo.tag = "MainCamera";

            // كل شي ثاني (الملعب، اللاعبين، الإضاءة) يبنيه MatchRunner وقت التشغيل
            new GameObject("MatchRunner").AddComponent<MatchRunner>();

            EditorSceneManager.SaveScene(scene, MainScenePath);
            RegisterScene();
        }

        private static void RegisterScene()
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScenePath, true) };
        }

        /// <summary>تستدعيه GameCI عن طريق buildMethod.</summary>
        public static void Build()
        {
            EnsureMainScene();
            UseInputSystemPackage();

            var target = EditorUserBuildSettings.activeBuildTarget;
            if (target == BuildTarget.StandaloneWindows64)
            {
                // Isolate this edition's local preferences from older builds.
                PlayerSettings.productName = "Volcano Arena";
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;
                PlayerSettings.resizableWindow = true;
            }
            // الشخصيات تقرأ قنوات إضافية (UV3 للطقم، والنورمال الناعم في الـtangent للخط، D-071): ما نخلي Unity يشيلها
            PlayerSettings.stripUnusedMeshComponents = false;
            string path = GetArg("-customBuildPath") ?? Path.Combine("Builds", target.ToString(), "Game");

            if (target == BuildTarget.WebGL)
            {
                // GitHub Pages وأغلب الاستضافات البسيطة ما ترسل ترويسات الضغط، فنطفيه
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                PlayerSettings.WebGL.decompressionFallback = false;
            }

            var options = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = path,
                target = target,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"Build result: {report.summary.result}, size {report.summary.totalSize} bytes, errors {report.summary.totalErrors}");
            if (report.summary.result != BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
            if (target == BuildTarget.WebGL) LimitMobilePixelRatio(path);
        }

        /// <summary>
        /// صفحة الويب على الجوال: نرسم بدقة أقصاها 1.5× بدل 3× (شاشات الجوال)، فرق ما يبين والرسم أخف بكثير.
        /// القالب الافتراضي من Unity فيه السطر معلق، فنفعّله في الصفحة الناتجة.
        /// </summary>
        private static void LimitMobilePixelRatio(string buildPath)
        {
            string index = Path.Combine(buildPath, "index.html");
            if (!File.Exists(index)) { Debug.LogWarning($"LimitMobilePixelRatio: {index} not found"); return; }
            string html = File.ReadAllText(index);
            const string from = "// config.devicePixelRatio = 1;";
            const string to = "config.devicePixelRatio = Math.min(window.devicePixelRatio, 1.5);";
            if (html.Contains(from)) html = html.Replace(from, to);
            else Debug.LogWarning("LimitMobilePixelRatio: template line not found.");
            // Keep native scroll, text selection and callout gestures off the play surface.
            // Use the visible viewport after the address bar moves or the phone rotates.
            const string gameStyle = @"<style>
html,body{overscroll-behavior:none;background:#090d19}
#unity-canvas{touch-action:none;-webkit-touch-callout:none;-webkit-user-select:none;user-select:none;outline:0}
@media (pointer:coarse){
  body{overflow:hidden;margin:0}
  #unity-container,#unity-canvas{position:fixed!important;inset:0!important;transform:none!important;width:100%!important;height:100%!important;height:100dvh!important}
  #unity-footer{display:none}
}
</style>
<script>
// Chrome's stack switching (JSPI) breaks this engine version's touch handler: every tap throws a SuspendError.
// Without these two the engine uses its older path, the one Safari uses. Remove once Unity fixes it.
try { delete WebAssembly.promising; delete WebAssembly.Suspending; } catch (e) { console.warn(e); }
</script>";
            html = html.Replace("</head>", gameStyle + "</head>");
            File.WriteAllText(index, html);
            Debug.Log("Mobile viewport and touch surface configured.");
        }

        /// <summary>
        /// اللعبة تقرأ الأيادي والكيبورد بحزمة Input System فقط.
        /// الإعداد محفوظ في ProjectSettings.asset (ما نرفعه لأن Unity يولده)، فنثبته هنا قبل كل بناء.
        /// القيم: 0 = النظام القديم، 1 = Input System، 2 = الاثنين.
        /// </summary>
        private static void UseInputSystemPackage()
        {
            const int InputSystemOnly = 1;
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings == null || settings.Length == 0)
            {
                Debug.LogError("BuildScript: ProjectSettings.asset not found; cannot set input handler.");
                EditorApplication.Exit(1);
                return;
            }
            var so = new SerializedObject(settings[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null)
            {
                Debug.LogError("BuildScript: 'activeInputHandler' property not found.");
                EditorApplication.Exit(1);
                return;
            }
            prop.intValue = InputSystemOnly;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("BuildScript: active input handler = Input System package.");
        }

        private static string GetArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name) return args[i + 1];
            }
            return null;
        }
    }
}
