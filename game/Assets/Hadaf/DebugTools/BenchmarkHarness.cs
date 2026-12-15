using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Hadaf.Audio;
using Hadaf.Platform;
using Hadaf.Presentation;
using Hadaf.Sim.Data;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using UnityEngine;
using UnityEngine.Profiling;
using Debug = UnityEngine.Debug;

namespace Hadaf.DebugTools
{
    /// Drives a MatchSimulation with the scripted bot on a fixed seed, renders it with MatchView,
    /// and measures the frame (Testing Strategy §4). Command line:
    ///   -bench <seconds>   measure for this long after warm-up, write JSON, quit (0 = run forever)
    ///   -warmup <seconds>  excluded from the statistics (default 3)
    ///   -seed <n>          match seed (default 2026); bot seed is fixed at 9
    ///   -out <path>        JSON output path
    ///   -shot <path>       screenshot one second after warm-up
    public sealed class BenchmarkHarness : MonoBehaviour
    {
        public MatchView View;
        int _gcSeen;
        public CameraRig.BroadcastCamera BroadcastCamera;

        public MatchSimulation Sim { get; private set; }
        public float StepDt { get; private set; }

        CommandLine _cl;
        ScriptedBot _bot;
        readonly List<InputFrame> _log = new List<InputFrame>(1 << 16);
        ulong _seed;
        float _warm, _dur, _t, _acc, _readyAt, _setupMs;
        bool _shotDone, _done;
        int _skipFrames, _excluded;
        readonly List<float> _frameMs = new List<float>(), _gpuMs = new List<float>(), _cpuMainMs = new List<float>(),
                             _cpuRenderMs = new List<float>(), _simUs = new List<float>();
        readonly FrameTiming[] _ft = new FrameTiming[1];
        int _measuredTicks;
        TimeSpan _cpuAtStart; double _wallAtStart; long _wsAtStart, _privAtStart;
        readonly Stopwatch _tickWatch = new Stopwatch();

        void Start()
        {
            var sw = Stopwatch.StartNew();
            _cl = CommandLine.Current;
            _seed = _cl.Get("seed", 2026UL);
            _warm = _cl.Get("warmup", 3f);
            _dur = _cl.Get("bench", 0f);
            SimConfig cfg = ConfigSource.LoadSim();
            Sim = new MatchSimulation(cfg, _seed);
            StepDt = cfg.Clock.GameplayDt;
            _bot = new ScriptedBot(9);
            View.Bind(Sim);
            if (BroadcastCamera) BroadcastCamera.Target = View.Ball;
            // The match sound runs in the benchmark too (M4 budget includes audio); -audio off measures without it.
            if (!MatchAudio.Disabled()) gameObject.AddComponent<MatchAudio>().Bind(Sim, BroadcastCamera ? BroadcastCamera.GetComponent<Camera>() : null);
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            _setupMs = (float)sw.Elapsed.TotalMilliseconds;
            _readyAt = Time.realtimeSinceStartup;
        }

        void Update()
        {
            if (_done) return;
            float dt = Time.unscaledDeltaTime;
            _t += dt;
            _acc += Mathf.Min(dt, 0.25f);
            bool measuring = _t - dt > _warm;           // only frames that start after warm-up
            if (measuring && _cpuAtStart == TimeSpan.Zero) BeginWindow();

            while (_acc >= StepDt)
            {
                var f = _bot.Next(Sim);
                _log.Add(f);
                _tickWatch.Restart();
                Sim.Step(f);
                _tickWatch.Stop();
                if (measuring) { _simUs.Add((float)(_tickWatch.Elapsed.TotalMilliseconds * 1000.0)); _measuredTicks++; }
                View.Capture();
                _acc -= StepDt;
            }
            View.Render(_acc / StepDt);

            FrameTimingManager.CaptureFrameTimings();
            if (measuring && _skipFrames > 0) { _skipFrames--; _excluded++; }
            else if (measuring)
            {
                _frameMs.Add(dt * 1000f);
                // Hitch evidence: when it happened and whether a garbage collection ran in that frame.
                int gc = GC.CollectionCount(0);
                if (dt > 0.05f) Debug.Log($"HADAF_HITCH t={Time.realtimeSinceStartup - _readyAt:F2} ms={dt * 1000f:F1} gc={(gc != _gcSeen ? "yes" : "no")} tick={Sim.Tick}");
                _gcSeen = gc;
                if (FrameTimingManager.GetLatestTimings(1, _ft) > 0)
                {
                    // 2026-12-11: one GPU sample of ~1.2e12 ms appeared in a 30 s run (driver timer glitch).
                    // Implausible samples are dropped per series and counted in the JSON, never averaged.
                    AddTiming(_gpuMs, _ft[0].gpuFrameTime, 0);
                    AddTiming(_cpuMainMs, _ft[0].cpuMainThreadFrameTime, 1);
                    AddTiming(_cpuRenderMs, _ft[0].cpuRenderThreadFrameTime, 2);
                }
            }
            if (_cl.Has("shot") && !_shotDone && _t > _warm + 1f) { _shotDone = true; _skipFrames = 3; ScreenCapture.CaptureScreenshot(_cl.Get("shot", "shot.png")); }   // the capture's own cost is not the game's
            if (_dur > 0f && _t > _warm + _dur) { _done = true; Finish(); }
        }

        void BeginWindow()
        {
            _cpuAtStart = Process.GetCurrentProcess().TotalProcessorTime; _wallAtStart = Time.realtimeSinceStartupAsDouble;
            ProcessMemory(out _wsAtStart, out _privAtStart);
        }

        // Mono's Process.WorkingSet64 returns 0 in the Windows player; ask Windows directly.
        [StructLayout(LayoutKind.Sequential)]
        struct PROCESS_MEMORY_COUNTERS_EX
        {
            public uint cb, PageFaultCount;
            public UIntPtr PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage,
                           QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage, PrivateUsage;
        }
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")]
        static extern bool GetProcessMemoryInfo(IntPtr process, out PROCESS_MEMORY_COUNTERS_EX counters, uint size);

        static void ProcessMemory(out long workingSet, out long privateBytes)
        {
            workingSet = privateBytes = -1;
            if (Application.platform != RuntimePlatform.WindowsPlayer && Application.platform != RuntimePlatform.WindowsEditor) return;
            var c = new PROCESS_MEMORY_COUNTERS_EX { cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX>() };
            if (!GetProcessMemoryInfo(GetCurrentProcess(), out c, c.cb)) return;
            workingSet = (long)c.WorkingSetSize.ToUInt64(); privateBytes = (long)c.PrivateUsage.ToUInt64();
        }

        void Finish()
        {
            var p = Process.GetCurrentProcess();
            ProcessMemory(out long wsEnd, out long privEnd);
            double wall = Time.realtimeSinceStartupAsDouble - _wallAtStart;
            double cpuPct = (p.TotalProcessorTime - _cpuAtStart).TotalSeconds / wall / Environment.ProcessorCount * 100.0;

            // Determinism in the player: replay the logged inputs without any presentation.
            var replay = new MatchSimulation(Sim.Config, _seed);
            foreach (var f in _log) replay.Step(f);
            bool same = replay.StateHash() == Sim.StateHash();

            var inv = CultureInfo.InvariantCulture;
            string F(double v) => v.ToString("0.###", inv);
            string S(string v) => "\"" + v.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
            var kv = new List<(string, string)>
            {
                ("schema", "1"),
                ("date", S(DateTime.Now.ToString("yyyy-MM-dd HH:mm", inv))),
                ("engine", S("Unity " + Application.unityVersion)),
                ("scripting_backend", S(Application.platform + " " + (Type.GetType("Mono.Runtime") != null ? "Mono" : "IL2CPP"))),
                ("graphics_api", S(SystemInfo.graphicsDeviceType.ToString())),
                ("gpu", S(SystemInfo.graphicsDeviceName)),
                ("cpu", S(SystemInfo.processorType)),
                ("cpu_logical_cores", SystemInfo.processorCount.ToString(inv)),
                ("system_ram_mb", SystemInfo.systemMemorySize.ToString(inv)),
                ("resolution", S(Screen.width + "x" + Screen.height)),
                ("render_scale", F(QualitySettings.renderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp ? urp.renderScale : 1f)),
                ("render_pipeline", S(GraphicsSettings_Current())),
                ("quality_level", S(QualitySettings.names[QualitySettings.GetQualityLevel()])),
                ("audio", S(MatchAudio.Disabled() ? "off" : "on")),
                ("scene", S("graybox match: pitch, goal frames, 22 players, ball; scripted bot")),
                ("seed", _seed.ToString(inv)),
                ("warmup_s", F(_warm)),
                ("measured_s", F(wall)),
                ("frames", _frameMs.Count.ToString(inv)),
                ("frames_excluded_screenshot", _excluded.ToString(inv)),
                ("avg_fps", F(1000.0 / _frameMs.Average())),
                ("frame_ms_avg", F(_frameMs.Average())),
                ("frame_ms_p50", F(Pct(_frameMs, 0.50f))),
                ("frame_ms_p95", F(Pct(_frameMs, 0.95f))),
                ("frame_ms_p99", F(Pct(_frameMs, 0.99f))),
                ("frame_ms_max", F(_frameMs.Max())),
                ("one_percent_low_fps", F(1000.0 / Pct(_frameMs, 0.99f))),
                ("hitches_over_50ms", _frameMs.Count(x => x > 50f).ToString(inv)),
                ("cpu_main_ms_avg", F(Avg(_cpuMainMs))),
                ("cpu_main_ms_p99", F(Pct(_cpuMainMs, 0.99f))),
                ("cpu_render_ms_avg", F(Avg(_cpuRenderMs))),
                ("gpu_ms_avg", F(Avg(_gpuMs))),
                ("gpu_ms_p99", F(Pct(_gpuMs, 0.99f))),
                ("frame_timing_samples", _gpuMs.Count.ToString(inv)),
                ("frame_timing_invalid_samples", (_invalidTimings[0] + _invalidTimings[1] + _invalidTimings[2]).ToString(inv)),
                ("frame_timing_invalid_gpu_main_render", S($"{_invalidTimings[0]}/{_invalidTimings[1]}/{_invalidTimings[2]}")),
                ("frame_timing_zero_gpu_main_render", S($"{_zeroTimings[0]}/{_zeroTimings[1]}/{_zeroTimings[2]}")),
                ("process_cpu_percent", F(cpuPct)),
                ("sim_ticks", _measuredTicks.ToString(inv)),
                ("sim_us_per_tick_avg", F(Avg(_simUs))),
                ("sim_us_per_tick_p99", F(Pct(_simUs, 0.99f))),
                ("startup_to_ready_s", F(_readyAt)),
                ("scene_setup_ms", F(_setupMs)),
                ("working_set_mb_start", F(_wsAtStart / 1048576.0)),
                ("working_set_mb_end", F(wsEnd / 1048576.0)),
                ("private_mb_start", F(_privAtStart / 1048576.0)),
                ("private_mb_end", F(privEnd / 1048576.0)),
                ("unity_allocated_mb", F(Profiler.GetTotalAllocatedMemoryLong() / 1048576.0)),
                ("unity_reserved_mb", F(Profiler.GetTotalReservedMemoryLong() / 1048576.0)),
                ("managed_heap_mb", F(GC.GetTotalMemory(false) / 1048576.0)),
                ("total_ticks", Sim.Tick.ToString(inv)),
                ("state_hash", S(Sim.StateHash().ToString("x16"))),
                ("headless_replay_matches", same ? "true" : "false"),
            };
            string json = "{\n" + string.Join(",\n", kv.Select(x => "  \"" + x.Item1 + "\": " + x.Item2)) + "\n}\n";
            Debug.Log("HADAF_BENCH " + json);
            string outPath = _cl.Get("out", "");
            if (outPath.Length > 0) File.WriteAllText(outPath, json, new UTF8Encoding(false));
            Application.Quit(same ? 0 : 3);
        }

        static string GraphicsSettings_Current() => UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name : "none";

        // Per series (gpu, cpu main, cpu render): zero = no reading yet for that frame; invalid = NaN,
        // negative or over 1 s (a corrupt timer value). Both are excluded from the statistics and counted.
        readonly int[] _zeroTimings = new int[3], _invalidTimings = new int[3];
        void AddTiming(List<float> series, double ms, int k)
        {
            if (ms == 0.0) _zeroTimings[k]++;
            else if (double.IsNaN(ms) || ms < 0.0 || ms > 1000.0) _invalidTimings[k]++;
            else series.Add((float)ms);
        }

        static float Avg(List<float> v) => v.Count == 0 ? 0f : v.Average();
        static float Pct(List<float> v, float q)
        {
            if (v.Count == 0) return 0f;
            var s = v.OrderBy(x => x).ToList();
            return s[Mathf.Clamp(Mathf.CeilToInt(q * s.Count) - 1, 0, s.Count - 1)];
        }
    }
}
