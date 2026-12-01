using System.Linq;
using System.Reflection;
using RealGroundCricket.Presentation;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RealGroundCricket.Editor
{
    public sealed class BroadcastSceneValidation : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report != null && scene.path == "Assets/Stadium/RealGround.unity") Validate(scene);
        }

        internal static void Validate(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var controllers = roots.SelectMany(root => root.GetComponentsInChildren<Broadcast>(true)).ToArray();
            var canvases = roots.SelectMany(root => root.GetComponentsInChildren<Canvas>(true)).ToArray();
            var cameras = roots.SelectMany(root => root.GetComponentsInChildren<Camera>(true)).ToArray();
            var inputSystems = roots.SelectMany(root => root.GetComponentsInChildren<EventSystem>(true)).ToArray();
            if (controllers.Length != 1 || canvases.Length != 1 || cameras.Length != 1 || inputSystems.Length != 1)
                throw new BuildFailedException($"Cricket scene requires one Broadcast, HUD canvas, camera and EventSystem. Found {controllers.Length}, {canvases.Length}, {cameras.Length}, {inputSystems.Length}.");

            var canvas = canvases[0];
            if (controllers[0].hudCanvas != canvas || canvas.renderMode != RenderMode.ScreenSpaceCamera ||
                canvas.worldCamera != cameras[0] || controllers[0].television != cameras[0] || canvas.transform.childCount != 0 ||
                !canvas.TryGetComponent<GraphicRaycaster>(out _))
                throw new BuildFailedException("The scene must have one empty camera-space HUD wired to the broadcast camera and controller.");

            var projectTypes = typeof(Broadcast).Assembly.GetTypes().Where(typeof(MonoBehaviour).IsAssignableFrom);
            var sceneTypes = roots.SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .Where(behaviour => behaviour != null).Select(behaviour => behaviour.GetType());
            const BindingFlags methods = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var legacy = projectTypes.Concat(sceneTypes).Distinct()
                .FirstOrDefault(type => type.GetMethods(methods).Any(method => method.Name == "OnGUI" && method.GetParameters().Length == 0));
            if (legacy != null) throw new BuildFailedException("Legacy OnGUI drawing is present on " + legacy.FullName);
            Debug.Log("RGC_HUD_VALIDATION broadcasts=1 canvases=1 cameras=1 input_systems=1 ongui=0");
        }
    }
}
