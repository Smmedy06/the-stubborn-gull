using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StubbornGull.EditorTools
{
    /// <summary>
    /// One-click project setup and builds. Menu: The Stubborn Gull > ...
    /// Also callable from the command line with -executeMethod.
    /// </summary>
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/StubbornGull.unity";

        [MenuItem("The Stubborn Gull/Rebuild Game Scene")]
        public static void CreateScene()
        {
            AssetDatabase.ImportAsset("Assets/Resources/Pirate", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.36f, 0.67f, 0.86f);
            camGo.transform.position = new Vector3(0, -40, -10);
            camGo.AddComponent<AudioListener>();

            new GameObject("Bootstrap (builds the game at Play)").AddComponent<Bootstrap>();

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.productName = "The Stubborn Gull";
            PlayerSettings.companyName = "EC-334 Group";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            SetVisualStudioAsEditor();
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] Scene created at " + ScenePath);
        }

        /// <summary>Points Unity's script editor at Visual Studio, if it is installed.</summary>
        public static void SetVisualStudioAsEditor()
        {
            string[] candidates =
            {
                @"C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE\devenv.exe",
                @"C:\Program Files\Microsoft Visual Studio\2022\Community\Common7\IDE\devenv.exe",
            };
            foreach (var path in candidates)
            {
                if (!File.Exists(path)) continue;
                EditorPrefs.SetString("kScriptsDefaultApp", path);
                Debug.Log("[ProjectSetup] External script editor set to " + path);
                return;
            }
            Debug.Log("[ProjectSetup] Visual Studio not found; script editor unchanged.");
        }

        [MenuItem("The Stubborn Gull/Build for Windows")]
        public static void BuildWindows()
        {
            if (!File.Exists(ScenePath)) CreateScene();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Windows"));
            Directory.CreateDirectory(outDir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(outDir, "TheStubbornGull.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log("[ProjectSetup] Build result: " + report.summary.result + " -> " + outDir +
                      " (" + report.summary.totalErrors + " errors)");
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        /// <summary>
        /// The separate demo build: same game plus the Autopilot captain (scripting define AUTOPILOT).
        /// Goes to Builds/Autopilot and never touches the normal build in Builds/Windows.
        /// </summary>
        [MenuItem("The Stubborn Gull/Build Autopilot Demo (separate)")]
        public static void BuildAutopilot()
        {
            if (!File.Exists(ScenePath)) CreateScene();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Autopilot"));
            Directory.CreateDirectory(outDir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(outDir, "TheStubbornGull-Autopilot.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { "AUTOPILOT" },
            });
            Debug.Log("[ProjectSetup] Autopilot build result: " + report.summary.result + " -> " + outDir +
                      " (" + report.summary.totalErrors + " errors)");
            if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        /// <summary>Command line: create the scene, then build.</summary>
        public static void SetupAndBuild()
        {
            CreateScene();
            BuildWindows();
        }
    }
}
