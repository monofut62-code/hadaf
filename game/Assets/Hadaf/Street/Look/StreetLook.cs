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
        readonly Camera _eye, _under; readonly RenderTexture _picture; readonly List<Object> _own = new List<Object>(); Cubemap _sky; Vector4 _fog; readonly ColorAdjustments _grade; readonly WhiteBalance _white; readonly ShadowsMidtonesHighlights _tones; readonly Vignette _edge; public readonly Bloom Bloom; public readonly MotionBlur Blur; public const float Shutter = 0.12f; float _meter, _power, _windows; public float Bulbs => _windows > 1.5f ? 2f : _windows < 0.5f ? 0.6f : 1.2f; readonly Vector4[] _at = new Vector4[3], _way = new Vector4[3], _colour = new Vector4[3]; Light[] _lamps = new Light[0]; Color _hazeTint = Color.white;
        static readonly int Wet = Shader.PropertyToID("_HaibaWet"), Fog = Shader.PropertyToID("_HaibaFog"), At = Shader.PropertyToID("_HaibaBeamAt"), Way = Shader.PropertyToID("_HaibaBeamWay"), Colour = Shader.PropertyToID("_HaibaBeamColour");

        /// False: no second picture; the ground keeps its puddles, with only the soft sky in them.
        public Camera Under => _under;
        public bool Reflecting { get => _reflecting; set { _reflecting = value; Shader.SetGlobalVector(Wet, new Vector4(_wet.x, value ? _wet.y : 0f, _wet.z)); } }
        bool _reflecting = true; Vector4 _wet;
        public void All(bool on, ScriptableRendererFeature occlusion) { Reflecting = on; HaibaFogFeature.On = on; if (occlusion) occlusion.SetActive(on); }

        public StreetLook(Material bake, Camera eye)
        {
            _eye = eye; string[] names = { "_HaibaPlaster", "_HaibaConcrete", "_HaibaCloth", "_HaibaClouds", "_HaibaBrick", "_HaibaBrickPaint", "_HaibaTiles", "_HaibaTilesPaint", "_HaibaMetal", "_HaibaMetalPaint", "_HaibaTrim", "_HaibaTrimPaint" };
            for (int i = 0; i < names.Length; i++)
            {
                const int n = 1024; var t = new RenderTexture(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = names[i], useMipMap = true, autoGenerateMips = false, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                t.Create(); var c = new CommandBuffer(); c.SetRenderTarget(t); c.SetViewport(new Rect(0f, 0f, n, n)); c.DrawProcedural(Matrix4x4.identity, bake, i, MeshTopology.Triangles, 3); c.GenerateMips(t); Graphics.ExecuteCommandBuffer(c); c.Release(); Shader.SetGlobalTexture(names[i], t); _own.Add(t);
            }
            // The film curve (ACES, in LookSettings) takes light away: the roof is exposed for it.
            var profile = ScriptableObject.CreateInstance<VolumeProfile>(); _grade = profile.Add<ColorAdjustments>(); _grade.postExposure.overrideState = true; _white = profile.Add<WhiteBalance>(true); _tones = profile.Add<ShadowsMidtonesHighlights>(true); _edge = profile.Add<Vignette>(true); Bloom = profile.Add<Bloom>(true); Bloom.threshold.Override(1.05f); Bloom.scatter.Override(0.72f); Bloom.clamp.Override(24f); Bloom.highQualityFiltering.Override(false); Blur = profile.Add<MotionBlur>(true); Blur.mode.Override(MotionBlurMode.CameraAndObjects); Blur.quality.Override(MotionBlurQuality.Low); Blur.intensity.Override(Shutter); Blur.clamp.Override(0.005f); _own.Add(profile); var v = new GameObject("Exposure").AddComponent<Volume>(); v.transform.SetParent(eye.transform.parent, false); v.isGlobal = true; v.priority = 1f; v.sharedProfile = profile;
            _picture = new RenderTexture(Mathf.Max(480, Screen.width * 2 / 5), Mathf.Max(270, Screen.height * 2 / 5), 24, RenderTextureFormat.DefaultHDR) { name = "Mirror", useMipMap = true, autoGenerateMips = true, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear }; _picture.Create(); _own.Add(_picture); Shader.SetGlobalTexture("_HaibaMirror", _picture);
            _under = new GameObject("Mirror camera").AddComponent<Camera>(); _under.transform.SetParent(eye.transform.parent, false); _under.depth = eye.depth - 1f; _under.targetTexture = _picture; _under.cullingMask = ~(1 << NotMirrored); _under.clearFlags = CameraClearFlags.SolidColor; _under.backgroundColor = Color.black; _under.allowMSAA = false;
            var d = _under.GetUniversalAdditionalCameraData(); d.SetRenderer(1); d.renderShadows = false; d.renderPostProcessing = false; d.antialiasing = AntialiasingMode.None; d.requiresColorOption = d.requiresDepthOption = CameraOverrideOption.Off;
        }

        /// 0 sunset, 1 night, 2 midday; `lamps`: whose beams show in the haze.
        public void Light(int kind, params Light[] lamps)
        {
            _lamps = lamps; Grade(kind); _wet = kind == 1 ? new Vector4(0.70f, 1f, 0.9f) : kind == 2 ? new Vector4(0.55f, 0.9f, 1f) : new Vector4(0.75f, 1f, 1f); Reflecting = _reflecting;
            _fog = kind == 1 ? new Vector4(0.026f, 0.12f, 0.50f, 60f) : kind == 2 ? new Vector4(0.010f, 0.22f, 0.4f, 60f) : new Vector4(0.030f, 0.24f, 0.55f, 60f); Shader.SetGlobalVector(Fog, _fog); Sky(kind);
        }

        /// Each hour its own film: gold light over violet shadow at sunset, warm lamps in blue dark at night, clean and clear at midday.
        void Grade(int kind)
        {
            void Set(float exposure, float contrast, float saturation, float warm, float tint, Vector4 low, Vector4 mid, Vector4 high, float edge, float bloom, Color glow, float meter, float windows)
            {
                _grade.postExposure.Override(exposure); _grade.contrast.Override(contrast); _grade.saturation.Override(saturation); _white.temperature.Override(warm); _white.tint.Override(tint); _tones.shadows.Override(low); _tones.midtones.Override(mid); _tones.highlights.Override(high); _edge.intensity.Override(edge); _edge.smoothness.Override(0.45f); Bloom.intensity.Override(bloom); Bloom.tint.Override(glow); _power = meter; _windows = windows;
            }
            if (kind == 1) Set(0.98f, 9f, -8f, 0f, 2f, new Vector4(0.90f, 0.97f, 1.12f, 0.01f), new Vector4(1.01f, 1f, 1f, 0f), new Vector4(1.08f, 1.02f, 0.90f, 0f), 0.26f, 0.85f, new Color(1f, 0.93f, 0.84f), 1f, 2.0f);
            else if (kind == 2) Set(0.55f, 5f, 11f, 3f, 0f, new Vector4(0.96f, 1f, 1.06f, 0f), new Vector4(1f, 1f, 1f, 0f), new Vector4(1.03f, 1.01f, 0.96f, 0f), 0.14f, 0.30f, Color.white, 0.40f, 0.10f);
            else Set(0.88f, 5f, 8f, 6f, 4f, new Vector4(0.98f, 0.93f, 1.16f, 0.03f), new Vector4(1.02f, 1f, 0.99f, 0f), new Vector4(1.10f, 1.00f, 0.84f, 0f), 0.22f, 0.60f, new Color(1f, 0.88f, 0.72f), 0.7f, 1.0f);
        }

        /// The haiba meter in lights along the walls: -1 all theirs, 1 all ours. Lit: a side has set it alight.
        public void Meter(float haiba, float lit, float half, Color us, Color them, float dt)
        {
            _meter = Mathf.Lerp(_meter, haiba, 1f - Mathf.Exp(-dt * 5f)); Shader.SetGlobalVector("_HaibaMeter", new Vector4(_meter * half, lit, _power, _windows)); Shader.SetGlobalColor("_HaibaUs", us.linear); Shader.SetGlobalColor("_HaibaThem", them.linear);
        }

        /// A small soft picture of the sky and the roofs, from the three ambient colours and the sun.
        void Sky(int kind)
        {
            // Each softer level is worked out from the same sky, not from the one before: those are made side by side and their edges showed as lines on smooth skin.
            const int N = 128, M = 6; if (!_sky) { _sky = new Cubemap(N, TextureFormat.RGBAHalf, M) { name = "Soft sky", filterMode = FilterMode.Trilinear }; _own.Add(_sky); } Color top = RenderSettings.ambientSkyColor, mid = RenderSettings.ambientEquatorColor, low = RenderSettings.ambientGroundColor, sun = RenderSettings.sun ? RenderSettings.sun.color * RenderSettings.sun.intensity : Color.black; var to = RenderSettings.sun ? -RenderSettings.sun.transform.forward : Vector3.up; var moon = new Vector3(0f, 0.5f, 0.86f);
            for (int m = 0; m < M; m++)
            {
                int n = N >> m; var px = new Color[n * n]; float w = 0.03f + 0.14f * m, blur = 0.006f * m * m, sharp = 1f / (1f / 24f + blur), moonSharp = 1f / (1f / 40f + blur); Color glow = sun * (0.35f * sharp / 24f), shine = new Color(0.9f, 0.88f, 0.8f) * (1.2f * moonSharp / 40f);
                for (int f = 0; f < 6; f++)
                {
                    for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                        {
                            float u = (x + 0.5f) / n * 2f - 1f, v = 1f - (y + 0.5f) / n * 2f; var d = (f == 0 ? new Vector3(1f, v, -u) : f == 1 ? new Vector3(-1f, v, u) : f == 2 ? new Vector3(u, 1f, -v) : f == 3 ? new Vector3(u, -1f, v) : f == 4 ? new Vector3(u, v, 1f) : new Vector3(-u, v, -1f)).normalized;
                            float h = Mathf.Sqrt(Mathf.Abs(d.y)), side = Mathf.SmoothStep(0f, 1f, 0.5f + 0.5f * d.y / w); var c = Color.Lerp(Color.Lerp(mid * 0.8f, low, h), Color.Lerp(mid * 1.15f, top, h), side);
                            c += glow * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, to)), sharp); if (kind == 1) c += shine * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, moon)), moonSharp); px[y * n + x] = c;
                        }
                    _sky.SetPixels(px, (CubemapFace)f, m);
                }
            }
            _sky.Apply(false); RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = _sky; RenderSettings.reflectionIntensity = 0.8f;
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
                var w = l.transform.forward; _at[i] = l.transform.position; _way[i] = new Vector4(w.x, w.y, w.z, Mathf.Cos(l.spotAngle * 0.5f * Mathf.Deg2Rad)); _colour[i] = l.color.linear * (l.intensity * (i == 2 ? 0.14f : 1.05f));
            }
            Shader.SetGlobalVectorArray(At, _at); Shader.SetGlobalVectorArray(Way, _way); Shader.SetGlobalVectorArray(Colour, _colour);
            // The same place under the floor, looking up as much as the eye looks down: its picture is the reflection, upside down. What is below the floor is cut away.
            var p = _eye.transform.position; var f = _eye.transform.forward; _under.enabled = Reflecting && p.y > 0.2f; if (!_under.enabled) return; _under.transform.SetPositionAndRotation(new Vector3(p.x, -p.y, p.z), Quaternion.LookRotation(new Vector3(f.x, -f.y, f.z)));
            _under.fieldOfView = _eye.fieldOfView; _under.nearClipPlane = _eye.nearClipPlane; _under.farClipPlane = _eye.farClipPlane; _under.aspect = _eye.aspect; _under.ResetProjectionMatrix();
            var m = _under.worldToCameraMatrix; Vector3 at = m.MultiplyPoint(new Vector3(0f, 0.01f, 0f)), up = m.MultiplyVector(Vector3.up).normalized; _under.projectionMatrix = _under.CalculateObliqueMatrix(new Vector4(up.x, up.y, up.z, -Vector3.Dot(at, up)));
        }
    }
}
