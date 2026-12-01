using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using RealGroundCricket.Presentation;

namespace RealGroundCricket.Editor
{
    public static class AndroidBuild
    {
        private const string Art = "Assets/Ground/";
        private const string Output = "Assets/Stadium";
        private const string SceneFile = Output + "/RealGround.unity";
        private const string Fbx = Art + "RealGround.fbx";

        [MenuItem("Cricket/Build Android APK")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Unity Android Build Support is required.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Open Unity with -buildTarget Android.");
            Generate();
            PlayerSettings.productName = "Real Ground Cricket 3D";
            PlayerSettings.companyName = "Drygonkiller";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.drygonkiller.realgroundcricket3d");
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] {GraphicsDeviceType.OpenGLES3});
            EditorUserBuildSettings.buildAppBundle = false;
            Directory.CreateDirectory("Builds");
            bool profiling = Environment.GetCommandLineArgs().Contains("-profileDevice");
            string path = "Builds/RealGroundCricket3D" + (profiling ? "-profile" : "") + ".apk";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { SceneFile }, locationPathName = path, target = BuildTarget.Android,
                options = BuildOptions.CompressWithLz4HC | (profiling ? BuildOptions.Development : BuildOptions.None),
            });
            if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException(report.summary.result.ToString());
            Debug.Log($"RGC_APK file={path} bytes={new FileInfo(path).Length}");
        }

        [MenuItem("Cricket/Generate Stadium and Bake Lighting")]
        public static void Generate()
        {
            if (!File.Exists(Fbx)) throw new BuildFailedException("Generate the stadium with Tools/Blender/build_ground.py first.");
            if (!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder("Assets","Stadium");
            SetupPipeline();
            AssetDatabase.ImportAsset(Fbx, ImportAssetOptions.ForceSynchronousImport);
            var model = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            if (!model.generateSecondaryUV || model.materialImportMode != ModelImporterMaterialImportMode.None || model.importAnimation)
            {
                model.generateSecondaryUV = true; model.materialImportMode = ModelImporterMaterialImportMode.None;
                model.importAnimation = false; model.importCameras = false; model.importLights = false;
                model.SaveAndReimport();
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var stadium = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
            stadium.name = "Real Ground Stadium | 1 unit = 1 metre";
            PrefabUtility.UnpackPrefabInstance(stadium,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            Renderer score = null;
            long triangleCount = 0;
            foreach (var renderer in stadium.GetComponentsInChildren<MeshRenderer>())
            {
                string name = renderer.gameObject.name;
                if (name == "Big_Screen") score = renderer;
                renderer.sharedMaterials = new[] { ResolveMaterial(name) };
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                for (int i = 0; i < mesh.subMeshCount; i++) triangleCount += mesh.GetIndexCount(i) / 3;
                bool crowd = name.StartsWith("Crowd_",StringComparison.Ordinal);
                if (crowd || name == "Big_Screen")
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                }
                else
                {
                    // The stumps share the chalk mesh. All other static shadows come from the bake.
                    renderer.shadowCastingMode = name.EndsWith("_Chalk",StringComparison.Ordinal) ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
                }
            }
            if (score == null || triangleCount > 60000) throw new BuildFailedException("Stadium geometry or score screen invalid.");
            Debug.Log($"RGC_GEOMETRY stadium_imported_triangles={triangleCount}");

            var day = new GameObject("Day sun",typeof(Light)).GetComponent<Light>();
            day.type = LightType.Directional; day.color = new Color(1,.965f,.872f); day.intensity = 1.28f;
            day.transform.rotation = Quaternion.Euler(48,-29,0); day.shadows = LightShadows.Soft;
            day.lightmapBakeType = LightmapBakeType.Mixed; RenderSettings.sun = day;
            RenderSettings.skybox = MaterialAsset("Sky",Shader.Find("Real Ground/Day Sky"),Color.white);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.58f,.69f,.78f);
            RenderSettings.ambientEquatorColor = new Color(.42f,.49f,.53f);
            RenderSettings.ambientGroundColor = new Color(.32f,.34f,.27f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.66f,.76f,.80f); RenderSettings.fogStartDistance = 89; RenderSettings.fogEndDistance = 176;

            var camera = new GameObject("Broadcast camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera"; camera.transform.position = Broadcast.MenuEye;
            camera.transform.LookAt(Vector3.zero); camera.nearClipPlane = .18f; camera.farClipPlane = 213;
            camera.fieldOfView = Broadcast.MenuFieldOfView;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = false; camera.allowMSAA = false;
            var controller = new GameObject("Cricket Broadcast",typeof(Broadcast)).GetComponent<Broadcast>();
            controller.television = camera; controller.bigScreen = score; controller.litShader = Shader.Find("Universal Render Pipeline/Lit");
            controller.unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            controller.playerModel = LoadPlayer(out float height);
            controller.playerHeight = height;
            controller.mixamoBases = new[] { FindClip("Idle"), FindClip("Run"), FindClip("Celebrate") };
            var hud = new GameObject("Broadcast HUD",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster)).GetComponent<Canvas>();
            hud.renderMode = RenderMode.ScreenSpaceCamera;
            hud.worldCamera = camera;
            hud.planeDistance = .5f;
            hud.pixelPerfect = true;
            controller.hudCanvas = hud;
            var input = new GameObject("Broadcast UI input",typeof(EventSystem),typeof(StandaloneInputModule)).GetComponent<EventSystem>();
            input.sendNavigationEvents = false;
            BroadcastSceneValidation.Validate(scene);

            Lightmapping.lightingSettings = LightingAsset();
            EditorSceneManager.SaveScene(scene,SceneFile);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SceneFile,true) };
            if (!Lightmapping.Bake()) throw new BuildFailedException("The stadium lightmap bake failed.");
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        private static LightingSettings LightingAsset()
        {
            string path = Output + "/Day.lighting";
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (!settings) { settings = new LightingSettings(); AssetDatabase.CreateAsset(settings,path); }
            settings.bakedGI = true; settings.realtimeGI = false; settings.mixedBakeMode = MixedLightingMode.Subtractive;
            settings.lightmapResolution = 4; settings.lightmapMaxSize = 1024;
            EditorUtility.SetDirty(settings);
            return settings;
        }

        internal static UniversalRenderPipelineAsset SetupPipeline()
        {
            string rendererPath = Output + "/Renderer.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (!renderer) { renderer = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(renderer,rendererPath); }
            string pipelinePath = Output + "/MobileForward.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (!pipeline)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline,pipelinePath);
            }
            pipeline.renderScale = .82f; pipeline.supportsHDR = false; pipeline.msaaSampleCount = 1;
            pipeline.shadowDistance = 58; pipeline.shadowCascadeCount = 1;
            var serialized = new SerializedObject(pipeline);
            serialized.FindProperty("m_MainLightShadowmapResolution").intValue = 1024;
            serialized.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
            serialized.FindProperty("m_SoftShadowsSupported").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = null;
            return pipeline;
        }

        private static Material ResolveMaterial(string name)
        {
            string suffix = name.Substring(name.LastIndexOf('_') + 1);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            switch (suffix)
            {
                case "MownGrass": return MaterialAsset(suffix,lit,Color.white,"Outfield2048");
                case "WornPitch": return MaterialAsset(suffix,lit,Color.white,"Pitch1024x256");
                case "Advertising": return MaterialAsset(suffix,Shader.Find("Universal Render Pipeline/Unlit"),Color.white,"AdvertisingAtlas");
                case "Crowd": return MaterialAsset(suffix,Shader.Find("Real Ground/Crowd Impostors"),Color.white,"CrowdAtlas");
                case "Screen": return MaterialAsset(suffix,Shader.Find("Universal Render Pipeline/Unlit"),Color.white);
                case "Rope": return MaterialAsset(suffix,lit,new Color(.91f,.86f,.64f));
                case "PracticeSquare": return MaterialAsset(suffix,lit,new Color(.56f,.49f,.30f));
                case "Concrete": return MaterialAsset(suffix,lit,new Color(.45f,.51f,.55f));
                case "Chalk": return MaterialAsset(suffix,lit,new Color(.91f,.89f,.82f));
                case "Steel": return MaterialAsset(suffix,lit,new Color(.09f,.14f,.18f));
                case "Roof": return MaterialAsset(suffix,lit,new Color(.20f,.31f,.35f));
                case "Trees": return MaterialAsset(suffix,lit,new Color(.11f,.24f,.17f));
                default: return MaterialAsset(suffix,lit,new Color(.31f,.40f,.45f));
            }
        }

        private static Material MaterialAsset(string name,Shader shader,Color color,string map = null)
        {
            string path = $"{Output}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material,path); }
            material.shader = shader;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",.13f);
            if (map != null)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + map + ".png");
                if (!texture) throw new BuildFailedException("Missing stadium texture " + map);
                material.SetTexture("_BaseMap",texture);
            }
            if (name == "Advertising" || name == "Screen")
                if (material.HasProperty("_Cull")) material.SetFloat("_Cull",(float)CullMode.Off);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject LoadPlayer(out float height)
        {
            const string path = "Assets/Players/CricketPlayer.fbx";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
                throw new BuildFailedException("Missing procedural player FBX. Run Tools/Blender/build_player.py.");
            bool scaleChanged = !importer.useFileScale || !Mathf.Approximately(importer.globalScale,1);
            if (scaleChanged)
            {
                importer.useFileScale = true;
                importer.globalScale = 1;
                importer.SaveAndReimport();
            }
            var currentAvatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            var imported = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var bones = imported.GetComponentsInChildren<Transform>(true)
                .ToDictionary(bone => bone.name.Replace(" ", ""), StringComparer.Ordinal);
            foreach (string side in new[] { "Left", "Right" })
            {
                Transform upper = bones[side + "UpperLeg"], lower = bones[side + "LowerLeg"], foot = bones[side + "Foot"];
                if (upper.parent != bones["Hips"] || lower.parent != upper || foot.parent != lower)
                    throw new BuildFailedException(side + " leg must be parented Hips / Upper Leg / Lower Leg / Foot.");
                var shoulder = bones[side + "UpperArm"].position;
                var elbow = bones[side + "LowerArm"].position;
                if (Mathf.Abs(elbow.y - shoulder.y) > .05f || Mathf.Abs(elbow.x - shoulder.x) < .20f)
                    throw new BuildFailedException(side + " arm is not in the expected T-pose.");
            }
            var mapping = HumanTrait.BoneName.Where(name => bones.ContainsKey(name.Replace(" ", "")))
                .Select(name => new HumanBone
                {
                    humanName = name, boneName = bones[name.Replace(" ", "")].name,
                    limit = new HumanLimit { useDefaultValues = true }
                }).ToArray();
            if (mapping.Length < 15)
                throw new BuildFailedException($"Cricket avatar only maps {mapping.Length} humanoid bones.");
            var existing = importer.humanDescription.human;
            bool mappingChanged = existing == null || existing.Length != mapping.Length || mapping.Any(goal =>
                !existing.Any(have => have.humanName == goal.humanName && have.boneName == goal.boneName));
            if (importer.animationType != ModelImporterAnimationType.Human || importer.optimizeGameObjects ||
                importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.importAnimation || scaleChanged ||
                mappingChanged || !currentAvatar || !currentAvatar.isValid || !currentAvatar.isHuman)
            {
                var transforms = imported.GetComponentsInChildren<Transform>(true);
                var description = importer.humanDescription;
                description.human = mapping;
                description.skeleton = transforms.Select(bone => new SkeletonBone
                {
                    name = bone.name, position = bone.localPosition, rotation = bone.localRotation, scale = bone.localScale
                }).ToArray();
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.humanDescription = description;
                importer.optimizeGameObjects = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = false;
                importer.SaveAndReimport();
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var parts = skins.ToDictionary(skin => skin.gameObject.name, skin =>
                Enumerable.Range(0, skin.sharedMesh.subMeshCount).Sum(i => (long)skin.sharedMesh.GetIndexCount(i) / 3));
            if (!parts.TryGetValue("Athlete", out var body) || !parts.TryGetValue("Fielder Cap", out var cap) ||
                !parts.TryGetValue("Batting Gear", out var kit))
                throw new BuildFailedException("The player FBX is missing a skinned body, cap or batting gear.");
            if (body + Math.Max(cap,kit) > 6000)
                throw new BuildFailedException("Imported player exceeds 6000 triangles.");
            var athlete = Array.Find(skins, skin => skin.gameObject.name == "Athlete");
            Bounds bounds = ModelSpaceBounds(athlete,model.transform.position);
            height = bounds.size.y;
            if (!(height >= 1.70f && height <= 1.95f && Mathf.Abs(bounds.min.y) <= .10f &&
                Mathf.Abs(bounds.center.x) <= .20f && Mathf.Abs(bounds.center.z) <= .20f))
                throw new BuildFailedException($"The imported athlete must be about 1.8 m tall with its origin at its feet. Bounds {bounds}.");
            Debug.Log(FormattableString.Invariant($"RGC_PLAYER_BOUNDS height_m={height:F3} feet_y_m={bounds.min.y:F3} file_scale={importer.fileScale:R}"));
            var animator = model.GetComponent<Animator>();
            bool valid = animator && animator.avatar && animator.avatar.isValid && animator.avatar.isHuman;
            Debug.Log($"RGC_PLAYER_GEOMETRY fielder_triangles={body+cap} batter_triangles={body+kit} humanoid_valid={valid} mapped_bones={mapping.Length}");
            if (!valid) throw new BuildFailedException("The shared batter and bowler require a valid humanoid avatar. Inspect the imported Rig configuration.");
            return model;
        }

        private static Bounds ModelSpaceBounds(SkinnedMeshRenderer skin,Vector3 origin)
        {
            var mesh = skin.sharedMesh.bounds;
            var bounds = new Bounds(skin.transform.TransformPoint(mesh.center) - origin,Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = mesh.center + Vector3.Scale(mesh.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1,(i & 2) == 0 ? -1 : 1,(i & 4) == 0 ? -1 : 1));
                bounds.Encapsulate(skin.transform.TransformPoint(corner) - origin);
            }
            return bounds;
        }

        private static AnimationClip FindClip(string name)
        {
            string path = "Assets/MixamoLocal/" + name + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return null;
            if (importer.animationType != ModelImporterAnimationType.Human)
            { importer.animationType = ModelImporterAnimationType.Human; importer.SaveAndReimport(); }
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(clip => !clip.name.StartsWith("__preview__",StringComparison.Ordinal));
        }
    }
}
