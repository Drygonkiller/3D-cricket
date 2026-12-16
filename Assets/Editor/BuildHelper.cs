#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RealGroundCricket.Editor
{
    /// <summary>
    /// Editor-only build helper for the first Android APK.
    /// The project has no hand-made scene: EnsureMainScene creates an empty
    /// Assets/Scenes/Main.unity (SceneBootstrapper builds everything at runtime
    /// via RuntimeInitializeOnLoadMethod), adds it to the Build Settings, sets the
    /// Android Player Settings, and builds the APK.
    /// Run from the command line (batchmode) or the menu:
    /// Real Ground Cricket > Build Android APK.
    /// </summary>
    public static class BuildHelper
    {
        private const string SCENE_PATH = "Assets/Scenes/Main.unity";
        private const string APK_PATH = "Builds/Android/RealGroundCricket.apk";
        private const string APP_ID = "com.praveen.realgroundcricket";

        [MenuItem("Real Ground Cricket/Build Android APK")]
        public static void BuildAndroidApk()
        {
            EnsureMainScene();

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, APP_ID);
            PlayerSettings.productName = "Real Ground Cricket 3D";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { SCENE_PATH },
                locationPathName = APK_PATH,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[BuildHelper] APK built: " + APK_PATH +
                          " (" + (summary.totalSize / 1048576.0).ToString("0.0") + " MB)");
            }
            else
            {
                Debug.LogError("[BuildHelper] APK build FAILED: " + summary.result +
                               " - see the Editor log for errors.");
                throw new System.Exception("Android APK build failed: " + summary.result);
            }
        }

        /// <summary>Creates an empty Main.unity and adds it to the Build Settings.</summary>
        public static void EnsureMainScene()
        {
            string fullPath = Path.Combine(Application.dataPath, "../" + SCENE_PATH);
            fullPath = Path.GetFullPath(fullPath);

            if (!File.Exists(fullPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), SCENE_PATH);
                Debug.Log("[BuildHelper] Created empty scene: " + SCENE_PATH);
            }

            var scenes = EditorBuildSettings.scenes;
            bool listed = false;
            foreach (EditorBuildSettingsScene s in scenes)
            {
                if (s.path == SCENE_PATH && s.enabled) { listed = true; break; }
            }

            if (!listed)
            {
                var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(scenes);
                list.Add(new EditorBuildSettingsScene(SCENE_PATH, true));
                EditorBuildSettings.scenes = list.ToArray();
                Debug.Log("[BuildHelper] Added scene to Build Settings: " + SCENE_PATH);
            }
        }
    }
}
#endif
