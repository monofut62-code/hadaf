using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Hadaf.Street
{
    /// -bench (with -demo -free): takes one part of the picture away at a time, for two seconds each and by turns, and logs what a frame costs with and without it.
    public sealed class StreetBench : MonoBehaviour
    {
        public StreetLook Look; public Light Sun; public HaibaCrowd People; public UniversalRenderPipelineAsset Pipe; public ScriptableRendererFeature Occlusion;

        IEnumerator Start()
        {
            var parts = new[] { "all", "no mirror", "no haze", "no occlusion", "hard shadows", "no smoothing of edges", "no shadows", "none of them", "no bloom", "no small things", "no crowd" }; var sum = new double[parts.Length]; var n = new int[parts.Length]; int msaa = Pipe.msaaSampleCount; yield return new WaitForSecondsRealtime(2f);
            for (int round = 0; round < 3; round++) for (int i = 0; i < parts.Length; i++)
                {
                    bool none = i == 7; Look.Bloom.active = i != 8; HaibaMany.On = i != 9; People.enabled = i != 10; Look.Reflecting = i != 1 && !none; HaibaFogFeature.On = i != 2 && !none; if (Occlusion) Occlusion.SetActive(i != 3 && !none); Sun.shadows = i == 6 ? LightShadows.None : i == 4 || none ? LightShadows.Hard : LightShadows.Soft; Pipe.msaaSampleCount = i == 5 ? 1 : msaa;
                    for (int k = 0; k < 8; k++) yield return null; for (float t = 0f; t < 1.6f; t += Time.unscaledDeltaTime) { yield return null; sum[i] += Time.unscaledDeltaTime; n[i]++; }
                }
            string s = ""; for (int i = 0; i < parts.Length; i++) s += $"{parts[i]} {1000.0 * sum[i] / n[i]:0.00} ms; "; Debug.Log($"HADAF_BENCH {Screen.width}x{Screen.height} msaa {msaa} light {Shader.GetGlobalVector("_HaibaWet").x}: {s}"); if (Occlusion) Occlusion.SetActive(true); Application.Quit();
        }
    }
}
