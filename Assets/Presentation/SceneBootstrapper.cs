using UnityEngine;
using RealGroundCricket.MatchLogic;
using RealGroundCricket.Presentation;

namespace RealGroundCricket.Scene
{
    /// <summary>
    /// Procedurally builds the entire 3D cricket scene from an empty GameObject.
    /// Attach this component to an empty GameObject in an empty scene and press Play.
    ///
    /// Creates:
    ///  - Main Camera (behind the batter, looking down the pitch)
    ///  - Directional Light + ambient light
    ///  - Ground plane (outfield)
    ///  - Pitch strip
    ///  - Stumps + bails at both ends
    ///  - CricketBall
    ///  - Batter placeholder (capsule + bat)
    ///  - Bowler placeholder (capsule)
    ///  - MatchLogic GameObject with Bowling, Batting, MatchController
    ///
    /// Idempotent: if the scene was already built, BuildScene() destroys and recreates
    /// the previous build so it never duplicates objects.
    ///
    /// All positions are in metres, matching real cricket geometry:
    ///  - Pitch length 20.12 m, width 3.05 m
    ///  - Stumps 0.71 m tall, spaced 0.11 m apart
    ///  - Ball radius 0.036 m (about 7.2 cm diameter)
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SceneBootstrapper : MonoBehaviour
    {
        private const float PITCH_LENGTH = 20.12f;
        private const float PITCH_WIDTH = 3.05f;
        private const float PITCH_HALF_LENGTH = PITCH_LENGTH * 0.5f;
        private const float BALL_RADIUS = 0.036f;
        private const float STUMP_HEIGHT = 0.71f;
        private const float STUMP_DIAMETER = 0.04f;
        private const float STUMP_SPACING = 0.11f;

        private const float BATTER_END_Z = -PITCH_HALF_LENGTH;
        private const float BOWLER_END_Z = PITCH_HALF_LENGTH;

        private static readonly Color GRASS_COLOR = new Color(0.30f, 0.55f, 0.22f, 1f);
        private static readonly Color PITCH_COLOR = new Color(0.78f, 0.68f, 0.47f, 1f);
        private static readonly Color STUMP_COLOR = new Color(0.96f, 0.92f, 0.78f, 1f);
        private static readonly Color BAIL_COLOR = new Color(0.95f, 0.88f, 0.65f, 1f);
        private static readonly Color BALL_COLOR = new Color(0.80f, 0.12f, 0.10f, 1f);
        private static readonly Color BAT_COLOR = new Color(0.88f, 0.78f, 0.50f, 1f);
        private static readonly Color BATTER_COLOR = new Color(0.96f, 0.96f, 0.96f, 1f);
        private static readonly Color BOWLER_COLOR = new Color(0.20f, 0.30f, 0.85f, 1f);
        private static readonly Color SKY_COLOR = new Color(0.55f, 0.72f, 0.95f, 1f);

        [Header("Build Options")]
        [Tooltip("Build the scene automatically on Start().")]
        [SerializeField] private bool buildOnStart = true;

        [Tooltip("Skip building if a scene built by this script already exists.")]
        [SerializeField] private bool skipIfAlreadyBuilt = true;

        private const string ROOT_NAME = "CricketScene";
        private const string LOGIC_NAME = "MatchLogic";
        private const string BALL_NAME = "CricketBall";

        /// <summary>
        /// Auto-start: if the project has no SceneBootstrapper in the scene (the build
        /// uses an empty Main.unity), create one before the scene loads so the whole
        /// stadium, match logic, ball, input and HUD build themselves at runtime.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoStart()
        {
            if (FindFirstObjectByType<SceneBootstrapper>() != null) return;
            new GameObject("SceneBootstrapper").AddComponent<SceneBootstrapper>();
        }

        private void Start()
        {
            if (!buildOnStart) return;
            if (skipIfAlreadyBuilt && GameObject.Find(ROOT_NAME) != null) return;
            BuildScene();
        }

        /// <summary>Destroys any previous build and creates the full scene fresh.</summary>
        [ContextMenu("Rebuild Scene")]
        public void BuildScene()
        {
            GameObject existingRoot = GameObject.Find(ROOT_NAME);
            if (existingRoot != null) DestroySafe(existingRoot);

            GameObject existingLogic = GameObject.Find(LOGIC_NAME);
            if (existingLogic != null) DestroySafe(existingLogic);

            SetupCamera();
            SetupLight();

            GameObject root = new GameObject(ROOT_NAME);

            SetupGround(root);
            SetupPitch(root);
            SetupStumps(root, BATTER_END_Z, "Stumps_Batting");
            SetupStumps(root, BOWLER_END_Z, "Stumps_Bowling");
            SetupBall(root);
            SetupBatter(root);
            SetupBowler(root);

            MatchController match = SetupMatchLogic();

            // No menu/toss yet (Section 1 comes in a later step): start the first innings
            // at once. Without this the match stays in NotStarted and nothing ever happens.
            match.StartMatch();

            Debug.Log("[SceneBootstrapper] Cricket scene built successfully.");
        }

        private void DestroySafe(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private void SetupCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject camGO = new GameObject("Main Camera");
                camGO.tag = "MainCamera";
                cam = camGO.AddComponent<Camera>();
                camGO.AddComponent<AudioListener>();
            }

            cam.transform.position = new Vector3(0f, 2.4f, BATTER_END_Z - 2.5f);
            cam.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SKY_COLOR;
        }

        private void SetupLight()
        {
            Light mainLight = FindFirstObjectByType<Light>();
            if (mainLight == null || mainLight.type != LightType.Directional)
            {
                GameObject lightGO = new GameObject("Directional Light");
                mainLight = lightGO.AddComponent<Light>();
                mainLight.type = LightType.Directional;
            }

            mainLight.color = new Color(1f, 0.97f, 0.90f, 1f);
            mainLight.intensity = 1.3f;
            mainLight.shadows = LightShadows.Soft;
            mainLight.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.60f, 0.70f, 1f);
        }

        private void SetupGround(GameObject root)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(root.transform, false);
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(30f, 1f, 30f);
            ApplyMaterial(ground, CreateMaterial("GroundMat", GRASS_COLOR, 0.05f, 0f));
        }

        private void SetupPitch(GameObject root)
        {
            GameObject pitch = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pitch.name = "Pitch";
            pitch.transform.SetParent(root.transform, false);
            pitch.transform.position = new Vector3(0f, 0.005f, 0f);
            pitch.transform.localScale = new Vector3(PITCH_WIDTH, 0.01f, PITCH_LENGTH);
            ApplyMaterial(pitch, CreateMaterial("PitchMat", PITCH_COLOR, 0.05f, 0f));
        }

        private void SetupStumps(GameObject root, float z, string parentName)
        {
            GameObject stumpsRoot = new GameObject(parentName);
            stumpsRoot.transform.SetParent(root.transform, false);
            stumpsRoot.transform.position = new Vector3(0f, 0f, z);

            Material stumpMat = CreateMaterial(parentName + "_StumpMat", STUMP_COLOR, 0.2f, 0f);
            Material bailMat = CreateMaterial(parentName + "_BailMat", BAIL_COLOR, 0.3f, 0f);

            for (int i = -1; i <= 1; i++)
            {
                GameObject stump = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stump.name = "Stump_" + (i + 1);
                stump.transform.SetParent(stumpsRoot.transform, false);
                stump.transform.localPosition = new Vector3(i * STUMP_SPACING, STUMP_HEIGHT * 0.5f, 0f);
                stump.transform.localScale = new Vector3(STUMP_DIAMETER, STUMP_HEIGHT * 0.5f, STUMP_DIAMETER);
                ApplyMaterial(stump, stumpMat);
            }

            for (int i = 0; i < 2; i++)
            {
                GameObject bail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bail.name = "Bail_" + i;
                bail.transform.SetParent(stumpsRoot.transform, false);
                bail.transform.localPosition = new Vector3(
                    (i == 0 ? -1f : 1f) * STUMP_SPACING * 0.5f,
                    STUMP_HEIGHT + 0.005f,
                    0f);
                bail.transform.localScale = new Vector3(STUMP_SPACING * 0.9f, 0.012f, 0.012f);
                ApplyMaterial(bail, bailMat);
            }
        }

        private void SetupBall(GameObject root)
        {
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = BALL_NAME;
            ball.transform.SetParent(root.transform, false);
            ball.transform.position = new Vector3(0f, 1.9f, BOWLER_END_Z);
            ball.transform.localScale = Vector3.one * (BALL_RADIUS * 2f);
            ApplyMaterial(ball, CreateMaterial("BallMat", BALL_COLOR, 0.6f, 0f));

            Rigidbody rb = ball.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.None;

            // Attach the ball flight controller so deliveries and shots move the ball.
            ball.AddComponent<BallController>();
        }

        private void SetupBatter(GameObject root)
        {
            GameObject batter = new GameObject("Batter");
            batter.transform.SetParent(root.transform, false);
            batter.transform.position = new Vector3(-0.30f, 0f, BATTER_END_Z + 0.55f);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(batter.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.42f, 0.9f, 0.42f);
            ApplyMaterial(body, CreateMaterial("BatterMat", BATTER_COLOR, 0.3f, 0f));

            GameObject bat = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bat.name = "Bat";
            bat.transform.SetParent(batter.transform, false);
            bat.transform.localPosition = new Vector3(0.35f, 0.85f, 0.15f);
            bat.transform.localRotation = Quaternion.Euler(15f, 0f, 20f);
            bat.transform.localScale = new Vector3(0.11f, 0.85f, 0.035f);
            ApplyMaterial(bat, CreateMaterial("BatMat", BAT_COLOR, 0.3f, 0f));
        }

        private void SetupBowler(GameObject root)
        {
            GameObject bowler = new GameObject("Bowler");
            bowler.transform.SetParent(root.transform, false);
            bowler.transform.position = new Vector3(0.35f, 0f, BOWLER_END_Z + 3f);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(bowler.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.42f, 0.9f, 0.42f);
            ApplyMaterial(body, CreateMaterial("BowlerMat", BOWLER_COLOR, 0.3f, 0f));
        }

        private MatchController SetupMatchLogic()
        {
            GameObject logicGO = new GameObject(LOGIC_NAME);

            logicGO.AddComponent<Bowling>();
            logicGO.AddComponent<Batting>();
            MatchController match = logicGO.AddComponent<MatchController>();

            // Touch/mouse controls (tap = release/defend, swipe = shot).
            logicGO.AddComponent<SwipeInput>();

            // On-screen score bug, grade popup and match messages.
            logicGO.AddComponent<Hud>();

            return match;
        }

        private static Material CreateMaterial(string name, Color color, float smoothness = 0.3f, float metallic = 0f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            Material mat = new Material(shader);
            mat.name = name;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

            return mat;
        }

        private static void ApplyMaterial(GameObject go, Material mat)
        {
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }
    }
}
