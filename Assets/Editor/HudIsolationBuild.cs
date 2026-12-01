using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RealGroundCricket.Editor
{
    // This entry point is run in a separate desktop scratch project.
    public static class HudIsolationBuild
    {
        public const string Apk = "Builds/CricketTextIsolation.apk";

        public static void Build()
        {
            if (!Array.Exists(Environment.GetCommandLineArgs(),arg => arg == "-rgcScratchProject"))
                throw new BuildFailedException("Run the HUD isolation build through the desktop -TextIsolation switch.");
            const string folder = "Assets/HudIsolation";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets","HudIsolation");
            if (!AssetDatabase.IsValidFolder("Assets/Stadium")) AssetDatabase.CreateFolder("Assets","Stadium");
            var pipeline = AndroidBuild.SetupPipeline();
            var settings = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMP_Text).Assembly);
            if (settings == null) throw new BuildFailedException("The scratch project could not locate TextMeshPro resources.");
            if (!Resources.Load<TMP_Settings>("TMP Settings"))
            {
                AssetDatabase.ImportPackage(Path.Combine(settings.resolvedPath,"Package Resources","TMP Essential Resources.unitypackage"),false);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (!font) throw new BuildFailedException("The scratch project could not import TMP Essential Resources.");

            var plain = new Material(font.material);
            plain.DisableKeyword("UNDERLAY_ON");
            plain.DisableKeyword("UNDERLAY_INNER");
            if (plain.HasProperty("_OutlineWidth")) plain.SetFloat("_OutlineWidth",0);
            AssetDatabase.CreateAsset(plain,folder+"/PlainTMP.mat");

            string[] paths = new string[6];
            for (int step = 0; step < paths.Length; step++)
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var camera = new GameObject("Isolation camera",typeof(Camera)).GetComponent<Camera>();
                camera.clearFlags = step < 2 ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
                camera.backgroundColor = new Color(.04f,.10f,.15f);
                var settingsForCamera = camera.GetUniversalAdditionalCameraData();
                // The validated production scene uses one base camera with no stack, post-processing or AA.
                settingsForCamera.renderPostProcessing = false;
                settingsForCamera.antialiasing = AntialiasingMode.None;
                camera.allowMSAA = false;
                camera.allowHDR = false;

                var canvas = new GameObject("Single isolation canvas",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
                canvas.renderMode = step == 0 ? RenderMode.ScreenSpaceOverlay : RenderMode.ScreenSpaceCamera;
                if (step > 0)
                {
                    canvas.worldCamera = camera;
                    canvas.planeDistance = .5f;
                    canvas.pixelPerfect = true;
                }

                var label = new GameObject("Single test label",typeof(RectTransform));
                var rect = (RectTransform)label.transform;
                rect.SetParent(canvas.transform,false);
                rect.anchorMin = new Vector2(.08f,.23f);
                rect.anchorMax = new Vector2(.92f,.77f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var controller = new GameObject("Isolation control",typeof(Presentation.HudIsolationStep)).GetComponent<Presentation.HudIsolationStep>();
                controller.productionPipeline = pipeline;
                controller.productionRenderScale = pipeline.renderScale;
                controller.canvas = canvas;
                controller.step = step;
                if (step == 5)
                {
                    var legacy = label.AddComponent<Text>();
                    legacy.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    legacy.fontStyle = FontStyle.Bold;
                    legacy.alignment = TextAnchor.MiddleCenter;
                    legacy.fontSize = 34;
                    legacy.text = "Real Ground Cricket 3D\nT5 selected / Practise swipe batting";
                    legacy.color = Color.white;
                    legacy.raycastTarget = false;
                }
                else
                {
                    var tmp = label.AddComponent<TextMeshProUGUI>();
                    tmp.font = font;
                    tmp.fontSharedMaterial = step == 4 ? font.material : plain;
                    tmp.fontSize = 34;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.text = "Real Ground Cricket 3D\nT5 selected / Practise swipe batting";
                    tmp.color = Color.white;
                    tmp.raycastTarget = false;
                }
                paths[step] = $"{folder}/Step{step+1}.unity";
                EditorSceneManager.SaveScene(scene,paths[step]);
            }
            AssetDatabase.SaveAssets();
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.drygonkiller.realgroundcricket3d.textprobe");
            PlayerSettings.productName = "Real Ground Text Isolation";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[] { GraphicsDeviceType.OpenGLES3 });
            Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(paths,Apk,BuildTarget.Android,BuildOptions.Development);
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("The HUD isolation APK build failed.");
        }
    }
}
