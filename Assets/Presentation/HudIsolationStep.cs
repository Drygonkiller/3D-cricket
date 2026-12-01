using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RealGroundCricket.Presentation
{
    // Referenced only by the scratch APK; never added to the cricket scene.
    public sealed class HudIsolationStep : MonoBehaviour
    {
        public UniversalRenderPipelineAsset productionPipeline;
        public float productionRenderScale;
        public Canvas canvas;
        public int step;
        private static readonly string[] names =
        {
            "baseline_tmp", "production_canvas", "production_camera", "production_render_scale",
            "default_tmp_material", "production_legacy_label"
        };
        private void Awake()
        {
            productionPipeline.renderScale = step < 3 ? 1 : productionRenderScale;
            if (step > 0)
                canvas.scaleFactor = Mathf.Min(Screen.safeArea.width/960,Screen.safeArea.height/540);
            Debug.Log($"RGC_TEXT_ISOLATION step={step+1} setup={names[step]} camera_count=1 stack_count=0 post_processing=False aa=None render_scale={productionPipeline.renderScale}");
        }

        private void Update()
        {
            if (step >= names.Length-1) return;
            for (int i = 0; i < Input.touchCount; i++)
            {
                if (Input.GetTouch(i).phase != TouchPhase.Ended) continue;
                SceneManager.LoadScene(step+1);
                return;
            }
        }
    }
}
