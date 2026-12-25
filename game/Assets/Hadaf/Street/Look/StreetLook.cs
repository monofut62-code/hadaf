using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hadaf.Street
{
    /// What the rooftop's shaders share: the maps drawn from noise at the start, the camera under the court that gives the wet ground its reflections, the haze and
    /// its beams, and the soft sky every surface mirrors a little.
    public sealed class StreetLook
    {
        /// Things the wet ground must not show: the ground itself, what is under it, the marks on it.
        public const int NotMirrored = 9;
        readonly Camera _eye, _under; readonly RenderTexture _picture; readonly List<Object> _own = new List<Object>(); Cubemap _sky; Vector4 _fog; readonly ColorAdjustments _grade; readonly Vector4[] _at = new Vector4[3], _way = new Vector4[3], _colour = new Vector4[3]; Light[] _lamps = new Light[0]; Color _hazeTint = Color.white;
        static readonly int Wet = Shader.PropertyToID("_HaibaWet"), Fog = Shader.PropertyToID("_HaibaFog"), At = Shader.PropertyToID("_HaibaBeamAt"), Way = Shader.PropertyToID("_HaibaBeamWay"), Colour = Shader.PropertyToID("_HaibaBeamColour");

        /// False: no second picture; the ground keeps its puddles, with only the soft sky in them.
        public bool Reflecting { get => _reflecting; set { _reflecting = value; Shader.SetGlobalVector(Wet, new Vector4(_wet.x, value ? _wet.y : 0f, _wet.z)); } }
        bool _reflecting = true; Vector4 _wet;
        public void All(bool on, ScriptableRendererFeature occlusion) { Reflecting = on; HaibaFogFeature.On = on; if (occlusion) occlusion.SetActive(on); }

        public StreetLook(Material bake, Camera eye)
        {
            _eye = eye; string[] names = { "_HaibaPlaster", "_HaibaConcrete", "_HaibaCloth", "_HaibaClouds" };
            for (int i = 0; i < names.Length; i++)
            {
                const int n = 1024; var t = new RenderTexture(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = names[i], useMipMap = true, autoGenerateMips = false, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                t.Create(); var c = new CommandBuffer(); c.SetRenderTarget(t); c.SetViewport(new Rect(0f, 0f, n, n)); c.DrawProcedural(Matrix4x4.identity, bake, i, MeshTopology.Triangles, 3); c.GenerateMips(t); Graphics.ExecuteCommandBuffer(c); c.Release(); Shader.SetGlobalTexture(names[i], t); _own.Add(t);
            }
            // The film curve (ACES, in LookSettings) takes light away: the roof is exposed for it.
            var profile = ScriptableObject.CreateInstance<VolumeProfile>(); _grade = profile.Add<ColorAdjustments>(); _grade.postExposure.overrideState = true; _grade.saturation.Override(9f); _grade.contrast.Override(4f); _own.Add(profile); var v = new GameObject("Exposure").AddComponent<Volume>(); v.transform.SetParent(eye.transform.parent, false); v.isGlobal = true; v.priority = 1f; v.sharedProfile = profile;
            _picture = new RenderTexture(Mathf.Max(480, Screen.width / 2), Mathf.Max(270, Screen.height / 2), 24, RenderTextureFormat.DefaultHDR) { name = "Mirror", useMipMap = true, autoGenerateMips = true, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear }; _picture.Create(); _own.Add(_picture); Shader.SetGlobalTexture("_HaibaMirror", _picture);
            _under = new GameObject("Mirror camera").AddComponent<Camera>(); _under.transform.SetParent(eye.transform.parent, false); _under.depth = eye.depth - 1f; _under.targetTexture = _picture; _under.cullingMask = ~(1 << NotMirrored); _under.clearFlags = CameraClearFlags.SolidColor; _under.backgroundColor = Color.black; _under.allowMSAA = false;
            var d = _under.GetUniversalAdditionalCameraData(); d.SetRenderer(1); d.renderShadows = false; d.renderPostProcessing = false; d.antialiasing = AntialiasingMode.None; d.requiresColorOption = d.requiresDepthOption = CameraOverrideOption.Off;
        }

        /// 0 sunset, 1 night, 2 midday; `lamps`: whose beams show in the haze.
        public void Light(int kind, params Light[] lamps)
        {
            _lamps = lamps; _grade.postExposure.value = kind == 1 ? 1.0f : kind == 2 ? 0.45f : 0.65f; _wet = kind == 1 ? new Vector4(0.70f, 1f, 0.9f) : kind == 2 ? new Vector4(0.55f, 0.9f, 1f) : new Vector4(0.75f, 1f, 1f); Reflecting = _reflecting;
            _fog = kind == 1 ? new Vector4(0.024f, 0.15f, 0.45f, 60f) : kind == 2 ? new Vector4(0.010f, 0.22f, 0.4f, 60f) : new Vector4(0.030f, 0.24f, 0.55f, 60f); Shader.SetGlobalVector(Fog, _fog); Sky(kind);
        }

        /// A small soft picture of the sky and the roofs, from the three ambient colours and the sun.
        void Sky(int kind)
        {
            const int N = 32; if (!_sky) { _sky = new Cubemap(N, TextureFormat.RGBAHalf, true) { name = "Soft sky", filterMode = FilterMode.Trilinear }; _own.Add(_sky); } var px = new Color[N * N]; Color top = RenderSettings.ambientSkyColor, mid = RenderSettings.ambientEquatorColor, low = RenderSettings.ambientGroundColor, sun = RenderSettings.sun ? RenderSettings.sun.color * RenderSettings.sun.intensity : Color.black; var to = RenderSettings.sun ? -RenderSettings.sun.transform.forward : Vector3.up;
            for (int f = 0; f < 6; f++)
            {
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N * 2f - 1f, v = 1f - (y + 0.5f) / N * 2f; var d = (f == 0 ? new Vector3(1f, v, -u) : f == 1 ? new Vector3(-1f, v, u) : f == 2 ? new Vector3(u, 1f, -v) : f == 3 ? new Vector3(u, -1f, v) : f == 4 ? new Vector3(u, v, 1f) : new Vector3(-u, v, -1f)).normalized;
                        var c = d.y > 0f ? Color.Lerp(mid * 1.15f, top, Mathf.Sqrt(d.y)) : Color.Lerp(mid * 0.8f, low, Mathf.Sqrt(-d.y)); c += sun * (0.35f * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, to)), 24f)); if (kind == 1) c += new Color(0.9f, 0.88f, 0.8f) * (1.2f * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, new Vector3(0f, 0.5f, 0.86f))), 40f)); px[y * N + x] = c;
                    }
                _sky.SetPixels(px, (CubemapFace)f);
            }
            _sky.Apply(true); RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = _sky; RenderSettings.reflectionIntensity = 0.8f;
        }

        /// The baked maps and the mirror's picture as files, to look at them.
        public void Save(string dir)
        {
            foreach (var o in _own) if (o is RenderTexture t) for (int mip = 0; mip < 4; mip += 3)
                    {
                        var to = new RenderTexture(t.width >> mip, t.height >> mip, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.CopyTexture(t, 0, mip, Small(t, mip, out var same), 0, 0); Graphics.Blit(same, to); RenderTexture.active = to; var p = new Texture2D(to.width, to.height, TextureFormat.RGBA32, false); p.ReadPixels(new Rect(0, 0, to.width, to.height), 0, 0); RenderTexture.active = null;
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"map{t.name}_{mip}.png"), p.EncodeToPNG()); Object.Destroy(p); to.Release(); same.Release();
                    }
        }
        static RenderTexture Small(RenderTexture t, int mip, out RenderTexture same) { var d = t.descriptor; d.width >>= mip; d.height >>= mip; d.useMipMap = false; d.autoGenerateMips = false; d.mipCount = 1; d.depthBufferBits = 0; d.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None; same = new RenderTexture(d); same.Create(); return same; }

        /// After the camera has been put where it looks from.
        public void Frame(Light spot)
        {
            for (int i = 0; i < 3; i++)
            {
                var l = i < _lamps.Length ? _lamps[i] : i == 2 ? spot : null; bool on = l && l.isActiveAndEnabled && l.intensity > 0.5f; if (!on) { _colour[i] = Vector4.zero; _way[i] = new Vector4(0f, -1f, 0f, 0.9f); continue; }
                var w = l.transform.forward; _at[i] = l.transform.position; _way[i] = new Vector4(w.x, w.y, w.z, Mathf.Cos(l.spotAngle * 0.5f * Mathf.Deg2Rad)); _colour[i] = l.color.linear * (l.intensity * (i == 2 ? 0.10f : 0.60f));
            }
            Shader.SetGlobalVectorArray(At, _at); Shader.SetGlobalVectorArray(Way, _way); Shader.SetGlobalVectorArray(Colour, _colour);
            // The same place under the floor, looking up as much as the eye looks down: its picture is the reflection, upside down. What is below the floor is cut away.
            var p = _eye.transform.position; var f = _eye.transform.forward; _under.enabled = Reflecting && p.y > 0.2f; if (!_under.enabled) return; _under.transform.SetPositionAndRotation(new Vector3(p.x, -p.y, p.z), Quaternion.LookRotation(new Vector3(f.x, -f.y, f.z)));
            _under.fieldOfView = _eye.fieldOfView; _under.nearClipPlane = _eye.nearClipPlane; _under.farClipPlane = _eye.farClipPlane; _under.aspect = _eye.aspect; _under.ResetProjectionMatrix();
            var m = _under.worldToCameraMatrix; Vector3 at = m.MultiplyPoint(new Vector3(0f, 0.01f, 0f)), up = m.MultiplyVector(Vector3.up).normalized; _under.projectionMatrix = _under.CalculateObliqueMatrix(new Vector4(up.x, up.y, up.z, -Vector3.Dot(at, up)));
        }
    }
}
