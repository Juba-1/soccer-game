using System;
using System.IO;
using Game.Presentation;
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
            var cam = cameraGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.32f, 0.16f);
            cameraGo.tag = "MainCamera";

            new GameObject("Bootstrap").AddComponent<Bootstrap>();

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

            var target = EditorUserBuildSettings.activeBuildTarget;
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
