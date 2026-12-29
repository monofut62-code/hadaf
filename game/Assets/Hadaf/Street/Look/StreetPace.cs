using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hadaf.Street
{
    /// Keeps the match at the screen's own pace: when frames begin to be missed (another program wants the graphics chip too) edges are first smoothed the cheap way,
    /// then the picture is drawn a little smaller, without the dark of corners, and stretched; when it has gone well for a while it is tried larger again. The menus and the score are always drawn at full size.
    public sealed class StreetPace
    {
        static readonly float[] Scale = { 1f, 1f, 0.85f, 0.72f, 0.64f }; static readonly string[] Name = { "full", "cheap edges", "85%", "72%", "64% and no haze or mirror" }; const float Window = 1.25f;
        float _time, _patience = 14f, _good, _rest = 2.5f; int _frames, _missed, _level, _seen; readonly double[] _spent = new double[5], _gpu = new double[5], _main = new double[5], _draw = new double[5]; readonly int[] _n = new int[5], _late = new int[5]; readonly FrameTiming[] _t = new FrameTiming[1];
        public bool On = true; bool _smooth = true;
        /// The camera of the match.
        public Camera Eye;
        /// The soft dark of corners: the first thing to go when the picture has to be made smaller.
        public ScriptableRendererFeature Occlusion; public StreetLook Look;
        /// 0 the full size, 4 the smallest.
        public int Level => _level;
        public string Report { get { double all = 0; foreach (double t in _spent) all += t; string s = "pace:"; for (int i = 0; i < 5; i++) s += $" {Name[i]} {100 * _spent[i] / System.Math.Max(0.01, all):0}% of the time,"; return s + $" changed {_seen} times{Cost()}"; } }
        string Cost() { string s = ""; for (int i = 0; i < 5; i++) if (_n[i] > 30) s += $"\n  {Name[i]}: {_n[i] / _spent[i]:0.0} fps, late {100f * _late[i] / _n[i]:0}%, graphics {_gpu[i] / _n[i]:0.0} ms, main {_main[i] / _n[i]:0.0}, render thread {_draw[i] / _n[i]:0.0}"; return s; }

        /// Every frame drawn while playing. A frame is missed when it stays on the screen for more than one turn and a half of it.
        public void Frame(float dt)
        {
            if (dt <= 0f || dt > 0.25f) return; FrameTimingManager.CaptureFrameTimings(); _spent[_level] += dt; _n[_level]++; if (dt > 0.024f) _late[_level]++; if (FrameTimingManager.GetLatestTimings(1, _t) > 0) { _gpu[_level] += _t[0].gpuFrameTime; _main[_level] += _t[0].cpuMainThreadFrameTime - _t[0].cpuMainThreadPresentWaitTime; _draw[_level] += _t[0].cpuRenderThreadFrameTime; }
            if (Look != null) Look.Blur.intensity.value = StreetLook.Shutter * Mathf.Min(1f, 0.0167f / dt);      // as long a shutter however long the frame
            if (!On) return;
            if (_rest > 0f) { _rest -= dt; return; }
            float turn = Mathf.Max(1f / 60f, 1f / (float)System.Math.Max(30.0, UnityEngine.Screen.currentResolution.refreshRateRatio.value)); _frames++; _time += dt; if (dt > turn * 1.45f) _missed++; if (_time < Window) return;
            float share = _missed / (float)_frames; _time = 0f; _frames = _missed = 0;
            if (share > 0.07f) { if (_good < 6f && _level > 0) _patience = Mathf.Min(120f, _patience * 2f); _good = 0f; if (_level < Scale.Length - 1) Set(_level + (share > 0.35f && _level < Scale.Length - 2 ? 2 : 1)); }
            else { _good += Window; if (_level > 0 && share < 0.02f && _good > _patience) { _good = 0f; Set(_level - 1); } }
        }

        /// Close to a face the dark of corners draws its own grain and stripes on the skin: there it is left out.
        public void Near(float metres) { bool near = metres < (_near ? 1.9f : 1.6f); if (near == _near) return; _near = near; Apply(); } bool _near;
        void Set(int level) { _level = level; _rest = 0.5f; _seen++; Apply(); }
        public void Full(int from = 0) { _level = from; Apply(); }
        /// The simple picture never smooths edges the dear way.
        public void Smooth(bool on) { _smooth = on; Apply(); }
        void Apply()
        {
            if (Eye) Eye.GetUniversalAdditionalCameraData().antialiasing = _smooth && _level > 0 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
            HaibaFogFeature.On = _smooth && _level < 4; if (Look != null) { Look.Reflecting = _smooth && _level < 4; Look.Blur.active = _smooth && _level < 1; }
            if (Occlusion) Occlusion.SetActive(_smooth && _level < 2 && !_near);
            if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset u || (u = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset)) { u.renderScale = Scale[_level]; u.msaaSampleCount = _smooth && _level == 0 ? 2 : 1; }
        }
    }
}
