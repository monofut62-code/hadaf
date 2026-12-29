using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Hadaf.Street
{
    /// -bench (with -demo -free): takes one part of the picture away at a time, for two seconds each and by turns, and logs what a frame costs with and without it.
    public sealed class StreetBench : MonoBehaviour
    {
        public StreetLook Look; public Camera Eye; public Light Sun; public HaibaCrowd People; public UniversalRenderPipelineAsset Pipe; public ScriptableRendererFeature Occlusion;

        IEnumerator Start()
        {
            var parts = new[] { "all", "no mirror", "no haze", "no occlusion", "hard shadows", "no smoothing of edges", "no shadows", "none of them", "no motion blur", "no small things", "no crowd", "a tiny picture", "tiny, no crowd", "tiny, no players", "tiny, no shadows", "tiny, no film", "tiny, no mirror", "tiny, no small things", "tiny, nothing at all" };
            // -tiny: only the last eight, what costs the same at any size. -brief: only the whole and the whole without haze (15 s).
            bool tiny = Hadaf.Platform.CommandLine.Current.Has("tiny"); bool brief = Hadaf.Platform.CommandLine.Current.Has("brief"); int first = tiny ? 11 : 0, last = brief ? 3 : tiny ? parts.Length : 11, step = brief ? 2 : 1; var eye = Eye; var data = eye.GetUniversalAdditionalCameraData(); int seen = eye.cullingMask; float size = Pipe.renderScale; var men = FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude); var sum = new double[parts.Length]; var n = new int[parts.Length]; var chip = new double[parts.Length]; var took = new FrameTiming[1]; int msaa = Pipe.msaaSampleCount; yield return new WaitForSecondsRealtime(2f);
            for (int round = 0; round < 3; round++) for (int i = first; i < last; i += step)
                {
                    Pipe.renderScale = i >= 11 ? 0.2f : size; eye.cullingMask = i == 18 ? 0 : seen; data.renderPostProcessing = i != 15; foreach (var m in men) if (m) m.enabled = i != 13 && i != 18;
                    bool none = i == 7; Look.Blur.active = i != 8 && !none; HaibaMany.On = i != 9 && i != 17 && i != 18; People.enabled = i != 10 && i != 12 && i != 18; Look.Reflecting = i != 1 && i != 16 && i != 18 && !none; HaibaFogFeature.On = i != 2 && !none; if (Occlusion) Occlusion.SetActive(i != 3 && !none); Sun.shadows = i == 6 || i == 14 || i == 18 ? LightShadows.None : i == 4 || none ? LightShadows.Hard : LightShadows.Soft; Pipe.msaaSampleCount = i == 5 ? 1 : msaa;
                    for (int k = 0; k < 8; k++) yield return null; for (float t = 0f; t < 1.6f; t += Time.unscaledDeltaTime) { yield return null; sum[i] += Time.unscaledDeltaTime; n[i]++; FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, took) > 0) chip[i] += took[0].gpuFrameTime; }
                }
            string s = ""; for (int i = first; i < last; i += step) s += $"{parts[i]} {1000.0 * sum[i] / n[i]:0.00} ms (chip {chip[i] / n[i]:0.0}); "; Debug.Log($"HADAF_BENCH {Screen.width}x{Screen.height} msaa {msaa} light {Shader.GetGlobalVector("_HaibaWet").x}: {s}"); if (Occlusion) Occlusion.SetActive(true); Application.Quit();
        }
    }
}
