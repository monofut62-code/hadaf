using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hadaf.Presentation
{
    /// M4 lighting and quality presets. Presentation only: never touches the simulation.
    ///   -lighting day|evening|night   sun, ambient and sky colour
    ///   -quality  low|medium|high      render scale, shadows, anti-aliasing, post-processing
    /// Without the flags nothing changes (the graybox look and the benchmark baseline stay as they were).
    /// The URP asset is cloned before it is changed, so the project's asset is never modified.
    [DefaultExecutionOrder(-500)]
    public sealed class LookSettings : MonoBehaviour
    {
        public static string Lighting { get; private set; } = "";
        public static string Quality { get; private set; } = "";

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string k) { for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-" + k) return args[i + 1].ToLowerInvariant(); return ""; }
            Lighting = Arg("lighting"); Quality = Arg("quality");
            if (Lighting != "") ApplyLighting(Lighting);
            if (Quality != "") ApplyQuality(Quality);
            if (Lighting != "" || Quality != "") Debug.Log($"HADAF_LOOK lighting={(Lighting == "" ? "default" : Lighting)} quality={(Quality == "" ? "default" : Quality)}");
        }

        static void ApplyLighting(string preset)
        {
            Light sun = null;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { sun = l; break; }
            var cam = Camera.main ? Camera.main : FindFirstObjectByType<Camera>();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            if (cam) cam.clearFlags = CameraClearFlags.SolidColor;   // the preset's sky colour, not the default skybox
            switch (preset)
            {
                case "evening":   // low warm sun, long shadows, warm sky
                    if (sun) { sun.transform.rotation = Quaternion.Euler(16f, -60f, 0f); sun.color = new Color(1f, 0.72f, 0.48f); sun.intensity = 1.05f; }
                    RenderSettings.ambientSkyColor = new Color(0.55f, 0.48f, 0.55f);
                    RenderSettings.ambientEquatorColor = new Color(0.48f, 0.36f, 0.30f);
                    RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.12f);
                    if (cam) cam.backgroundColor = new Color(0.42f, 0.30f, 0.32f);
                    break;
                case "night":     // floodlights: a high, cool white key light over the pitch, dark sky
                    if (sun) { sun.transform.rotation = Quaternion.Euler(68f, 20f, 0f); sun.color = new Color(0.93f, 0.96f, 1f); sun.intensity = 1.15f; }
                    RenderSettings.ambientSkyColor = new Color(0.16f, 0.19f, 0.26f);
                    RenderSettings.ambientEquatorColor = new Color(0.14f, 0.15f, 0.17f);
                    RenderSettings.ambientGroundColor = new Color(0.07f, 0.08f, 0.07f);
                    if (cam) cam.backgroundColor = new Color(0.02f, 0.03f, 0.06f);
                    break;
                default:          // day: the M2 graybox values
                    if (sun) { sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f); sun.color = Color.white; sun.intensity = 1.2f; }
                    RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
                    RenderSettings.ambientEquatorColor = new Color(0.4f, 0.42f, 0.45f);
                    RenderSettings.ambientGroundColor = new Color(0.2f, 0.22f, 0.2f);
                    if (cam) cam.backgroundColor = new Color(0.45f, 0.58f, 0.75f);
                    break;
            }
        }

        static void ApplyQuality(string preset)
        {
            var src = (QualitySettings.renderPipeline ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
            if (!src) return;
            var urp = Instantiate(src);
            bool post; AntialiasingMode aa;
            switch (preset)
            {
                case "low":
                    urp.renderScale = 0.75f; urp.shadowDistance = 50f; urp.shadowCascadeCount = 1; urp.msaaSampleCount = 1;
                    post = false; aa = AntialiasingMode.None; break;
                case "high":
                    urp.renderScale = 1f; urp.shadowDistance = 120f; urp.shadowCascadeCount = 4; urp.msaaSampleCount = 4;
                    post = true; aa = AntialiasingMode.None; break;
                default:          // medium
                    urp.renderScale = 1f; urp.shadowDistance = 80f; urp.shadowCascadeCount = 2; urp.msaaSampleCount = 1;
                    post = true; aa = AntialiasingMode.FastApproximateAntialiasing; break;
            }
            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;

            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                var d = cam.GetUniversalAdditionalCameraData();
                d.renderPostProcessing = post; d.antialiasing = aa;
            }
            if (!post) return;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = profile.Add<Tonemapping>(true); tm.mode.Override(preset == "high" ? TonemappingMode.ACES : TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(preset == "high" ? 0.35f : 0.2f); bloom.threshold.Override(1.1f);
            var ca = profile.Add<ColorAdjustments>(true); ca.saturation.Override(-6f); ca.contrast.Override(8f);
            var vol = new GameObject("LookVolume").AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile;
        }
    }
}
