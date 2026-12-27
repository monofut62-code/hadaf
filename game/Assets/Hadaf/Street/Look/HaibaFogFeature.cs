using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Hadaf.Street
{
    /// Adds the haze (HaibaFog.shader) to the picture before the transparent things: worked out at a quarter of the size, laid over at full size.
    public sealed class HaibaFogFeature : ScriptableRendererFeature
    {
        public Material Haze; Pass _pass;
        /// Off: the haze costs nothing (the lighter picture, and the camera under the court).
        public static bool On = true;
        public override void Create() => _pass = new Pass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (!On || !Haze || data.cameraData.cameraType != CameraType.Game) return; _pass.Haze = Haze; _pass.ConfigureInput(ScriptableRenderPassInput.Depth); renderer.EnqueuePass(_pass);
        }

        sealed class Pass : ScriptableRenderPass
        {
            public Material Haze; static readonly int Tex = Shader.PropertyToID("_HaibaFogTex"), Far = Shader.PropertyToID("_HaibaFogFar"), Size = Shader.PropertyToID("_HaibaFogSize"); sealed class Data { public Material Haze; public TextureHandle Fog, Far; public Vector4 Size; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>(); var cam = frame.Get<UniversalCameraData>(); if (!res.cameraDepthTexture.IsValid()) return; var d = cam.cameraTargetDescriptor; int w = Mathf.Max(1, d.width / 4), h = Mathf.Max(1, d.height / 4);
                var fog = graph.CreateTexture(new TextureDesc(w, h) { name = "Haze", format = GraphicsFormat.R16G16B16A16_SFloat, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }); var far = graph.CreateTexture(new TextureDesc(w, h) { name = "Haze, how far", format = GraphicsFormat.R16_SFloat, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }); var size = new Vector4(w, h, 1f / w, 1f / h);
                using (var b = graph.AddRasterRenderPass<Data>("Haze, walked", out var a))
                {
                    a.Haze = Haze; b.UseTexture(res.cameraDepthTexture); if (res.mainShadowsTexture.IsValid()) b.UseTexture(res.mainShadowsTexture); b.UseAllGlobalTextures(true); b.SetRenderAttachment(fog, 0, AccessFlags.Write); b.SetRenderAttachment(far, 1, AccessFlags.Write);
                    b.SetRenderFunc(static (Data x, RasterGraphContext c) => c.cmd.DrawProcedural(Matrix4x4.identity, x.Haze, 0, MeshTopology.Triangles, 3));
                }
                using (var b = graph.AddRasterRenderPass<Data>("Haze, laid over", out var a))
                {
                    a.Haze = Haze; a.Fog = fog; a.Far = far; a.Size = size; b.UseTexture(fog); b.UseTexture(far); b.UseTexture(res.cameraDepthTexture); b.AllowGlobalStateModification(true); b.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite);
                    b.SetRenderFunc(static (Data x, RasterGraphContext c) => { c.cmd.SetGlobalTexture(Tex, x.Fog); c.cmd.SetGlobalTexture(Far, x.Far); c.cmd.SetGlobalVector(Size, x.Size); c.cmd.DrawProcedural(Matrix4x4.identity, x.Haze, 1, MeshTopology.Triangles, 3); });
                }
            }
        }
    }
}
