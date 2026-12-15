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
        /// What the next match scene uses when the flags are absent (set from the match request; empty = unchanged look).
        public static string DefaultLighting = "", DefaultQuality = "";
        /// Render scale in per cent (0: the preset's own).
        static int _scale; static LookSettings _live; static GameObject _volume;
        public static float RenderScaleNow => _clone ? _clone.renderScale : 1f;

        /// The player's choice for the next match, and for the one on the screen.
        public static void Choose(string quality, int renderScale)
        {
            bool same = quality == Quality && renderScale == _scale;
            DefaultQuality = quality; _scale = renderScale;
            if (!_live || same) return;
            Quality = quality; ApplyQuality(quality);
        }
        static RenderPipelineAsset _project; static UniversalRenderPipelineAsset _clone;

        void Awake()
        {
            _live = this;
            var args = Environment.GetCommandLineArgs();
            string Arg(string k) { for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-" + k) return args[i + 1].ToLowerInvariant(); return ""; }
            Lighting = Arg("lighting"); Quality = Arg("quality");
            if (Lighting == "") Lighting = DefaultLighting;
            if (Quality == "") Quality = DefaultQuality;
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
            if (sun) RenderSettings.sun = sun;   // stays URP's main (shadow) light when floodlights are added
            if (cam) cam.clearFlags = CameraClearFlags.SolidColor;   // the preset's sky colour, not the default skybox
            switch (preset)
            {
                case "evening":   // low warm sun, long shadows, warm sky
                    if (sun) { sun.transform.rotation = Quaternion.Euler(16f, -60f, 0f); sun.color = new Color(1f, 0.72f, 0.48f); sun.intensity = 0.95f; }
                    // Dusk: the floodlights are on. The low sun puts most of the pitch in the stands' shadow, so the
                    // floodlights (no shadows: there are many of them, their shadows are faint) light it from above.
                    Floodlight("Floodlights", Quaternion.Euler(62f, 10f, 0f), new Color(0.94f, 0.96f, 1f), 0.85f);
                    RenderSettings.ambientSkyColor = new Color(0.55f, 0.48f, 0.55f);
                    RenderSettings.ambientEquatorColor = new Color(0.48f, 0.36f, 0.30f);
                    RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.12f);
                    if (cam) cam.backgroundColor = new Color(0.42f, 0.30f, 0.32f);
                    break;
                case "night":     // floodlights: a high, cool white key light over the pitch, dark sky
                    if (sun) { sun.transform.rotation = Quaternion.Euler(68f, 20f, 0f); sun.color = new Color(0.93f, 0.96f, 1f); sun.intensity = 1.15f; }
                    // The key light stands for the floodlights on one side; this fill is the opposite side's banks.
                    Floodlight("FloodlightsFill", Quaternion.Euler(55f, 200f, 0f), new Color(0.93f, 0.96f, 1f), 0.4f);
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

        /// An extra directional light without shadows (URP additional light, per pixel).
        static void Floodlight(string name, Quaternion rotation, Color colour, float intensity)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.type = LightType.Directional; l.shadows = LightShadows.None;
            l.transform.rotation = rotation; l.color = colour; l.intensity = intensity;
        }

        static void ApplyQuality(string preset)
        {
            // Always from the project's asset: a second match must not clone the first match's clone.
            if (!_project) _project = QualitySettings.renderPipeline ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
            var src = _project as UniversalRenderPipelineAsset;
            if (!src) return;
            var old = _clone;
            var urp = _clone = Instantiate(src);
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
            if (_scale > 0) urp.renderScale = _scale / 100f;
            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;
            if (old) Destroy(old);

            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                var d = cam.GetUniversalAdditionalCameraData();
                d.renderPostProcessing = post; d.antialiasing = aa;
            }
            if (_volume) Destroy(_volume);
            if (!post) return;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = profile.Add<Tonemapping>(true); tm.mode.Override(preset == "high" ? TonemappingMode.ACES : TonemappingMode.Neutral);
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(preset == "high" ? 0.35f : 0.2f); bloom.threshold.Override(1.1f);
            var ca = profile.Add<ColorAdjustments>(true); ca.saturation.Override(-6f); ca.contrast.Override(8f);
            _volume = new GameObject("LookVolume"); var vol = _volume.AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile;
        }
    }
}
