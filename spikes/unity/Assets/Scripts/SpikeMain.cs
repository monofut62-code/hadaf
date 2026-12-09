using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Spike
{
    /// Phase 2 Unity spike scene, built from code to match the Godot spike:
    /// pitch, goals, stands + 20k crowd cards, 22 players, custom ball, broadcast camera, benchmark.
    /// Args: -bench <s>  -scale <0.67>  -crowd <n>  -out <path>  -shot <path>
    public class SpikeMain : MonoBehaviour
    {
        const float PitchL = 105f, PitchW = 68f, BallDt = 1f / 120f;
        static readonly Vector3 ContactOffset = new Vector3(0.10f, 0.11f, 0.25f); // Unity is left-handed: right foot at +x? see note in Start
        const float ContactTime = 16f / 30f, KickLen = 1f;

        class Player
        {
            public Transform T; public Animation Anim; public string Run, Idle, Kick;
            public float Speed, Heading, KickT = -1f; public Vector3 Desired, KickDir;
        }

        readonly Dictionary<string, string> args = new Dictionary<string, string>();
        readonly BallSim ball = new BallSim();
        readonly List<Player> players = new List<Player>();
        readonly List<Vector3> botTargets = new List<Vector3>();
        readonly List<float> frameMs = new List<float>(), gpuMs = new List<float>(), simUs = new List<float>(), contactCm = new List<float>();
        System.Random rng = new System.Random(12345);
        Transform ballView; Camera cam;
        float t, warmup = 3f, accum;
        int kicks, ticks; bool shotDone; float botDist, maxAt;
        Mesh quad; Material[] crowdMats; Matrix4x4[][] crowdBatches;
        Vector3 ballPrev, ballCur;

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Awake()
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length; i++)
                if (a[i].StartsWith("-") && i + 1 < a.Length && !a[i + 1].StartsWith("-")) args[a[i].TrimStart('-')] = a[i + 1];
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.fixedDeltaTime = 1f / 60f;
            float s = float.Parse(Get("scale", "1"), CultureInfo.InvariantCulture);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.renderScale = s;
                urp.upscalingFilter = s < 0.999f ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto;
                urp.shadowDistance = 120f;
            }
        }

        string Get(string k, string d) => args.TryGetValue(k, out var v) ? v : d;

        void Start()
        {
            BuildEnv(); BuildPitch(); BuildGoals(); BuildStands(int.Parse(Get("crowd", "20000"))); BuildPlayers();
            ball.Reset(new Vector3(0, BallSim.R, 0), 99);
            var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(b.GetComponent<Collider>());
            b.transform.localScale = Vector3.one * BallSim.R * 2f;
            b.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Mat_Ball");
            ballView = b.transform;
            ballPrev = ballCur = ball.Pos;
            cam = new GameObject("Camera").AddComponent<Camera>();
            cam.fieldOfView = 32f; cam.farClipPlane = 600f;
            cam.transform.position = new Vector3(0, 24, -62);
            cam.transform.LookAt(Vector3.zero);
        }

        void BuildEnv()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50, -35, 0);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.42f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.22f, 0.2f);
        }

        void BuildPitch()
        {
            const int W = 2048, H = 1388; // 115 x 78 m
            float ppm = W / 115f;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            var px = new Color32[W * H];
            Color32 a = new Color32(41, 102, 36, 255), b = new Color32(48, 117, 41, 255), line = new Color32(235, 235, 235, 255);
            float lw = 0.12f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float mx = x / ppm - 57.5f, mz = y / ppm - 39f;
                    bool stripe = ((int)Mathf.Floor((mx + 52.5f) / 5.25f) & 1) == 1;
                    px[y * W + x] = (stripe ? b : a);
                    if (OnLine(mx, mz, lw)) px[y * W + x] = line;
                }
            tex.SetPixels32(px); tex.Apply(true);
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Destroy(go.GetComponent<Collider>());
            go.transform.localScale = new Vector3(11.5f, 1f, 7.8f); // plane is 10 x 10 m
            var mat = new Material(Resources.Load<Material>("Mat_Pitch"));
            mat.SetTexture("_BaseMap", tex);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        static float RectSd(float x, float z, float cx, float cz, float hx, float hz)
        {
            float dx = Mathf.Abs(x - cx) - hx, dz = Mathf.Abs(z - cz) - hz;
            float outside = new Vector2(Mathf.Max(dx, 0), Mathf.Max(dz, 0)).magnitude;
            return outside + Mathf.Min(Mathf.Max(dx, dz), 0f);
        }

        static bool OnLine(float x, float z, float w)
        {
            float h = w * 0.5f;
            if (Mathf.Abs(RectSd(x, z, 0, 0, 52.5f, 34f)) < h) return true;
            if (Mathf.Abs(x) < h && Mathf.Abs(z) <= 34f) return true;
            float r = Mathf.Sqrt(x * x + z * z);
            if (Mathf.Abs(r - 9.15f) < h || r < 0.16f) return true;
            for (int s = -1; s <= 1; s += 2)
            {
                if (Mathf.Abs(RectSd(x, z, s * (52.5f - 8.25f), 0, 8.25f, 20.16f)) < h) return true;
                if (Mathf.Abs(RectSd(x, z, s * (52.5f - 2.75f), 0, 2.75f, 9.16f)) < h) return true;
                float sx = x - s * 41.5f, rs = Mathf.Sqrt(sx * sx + z * z);
                if (rs < 0.12f) return true;
                if (Mathf.Abs(rs - 9.15f) < h && Mathf.Abs(x) < 52.5f - 16.5f) return true;
            }
            return false;
        }

        void Cyl(float r, float h, Vector3 pos, Vector3 euler)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(c.GetComponent<Collider>());
            c.transform.localScale = new Vector3(r * 2, h * 0.5f, r * 2);
            c.transform.position = pos; c.transform.eulerAngles = euler;
            c.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Mat_Ball");
        }

        void BuildGoals()
        {
            foreach (var sx in new[] { -1f, 1f })
            {
                float x = sx * PitchL * 0.5f;
                Cyl(0.06f, 2.44f, new Vector3(x, 1.22f, -3.66f), Vector3.zero);
                Cyl(0.06f, 2.44f, new Vector3(x, 1.22f, 3.66f), Vector3.zero);
                Cyl(0.06f, 7.44f, new Vector3(x, 2.44f, 0), new Vector3(90, 0, 0));
            }
        }

        void BuildStands(int crowd)
        {
            var standMat = Resources.Load<Material>("Mat_Stand");
            var sides = new (Vector3 c, float yaw, float len)[] {
                (new Vector3(0, 0, -(PitchW * 0.5f + 8)), 0f, PitchL + 10),
                (new Vector3(0, 0, PitchW * 0.5f + 8), 180f, PitchL + 10),
                (new Vector3(-(PitchL * 0.5f + 8), 0, 0), 90f, PitchW + 10),
                (new Vector3(PitchL * 0.5f + 8, 0, 0), -90f, PitchW + 10) };
            foreach (var sd in sides)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(box.GetComponent<Collider>());
                var rot = Quaternion.Euler(0, sd.yaw, 0);
                Vector3 outDir = rot * new Vector3(0, 0, -1);
                box.transform.rotation = rot;
                box.transform.localScale = new Vector3(sd.len, 12f, 18f);
                box.transform.position = sd.c + outDir * 9f + new Vector3(0, 2f, 0);
                box.GetComponent<Renderer>().sharedMaterial = standMat;
            }
            quad = Resources.Load<Mesh>("QuadMesh");
            if (quad == null) { var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad); quad = tmp.GetComponent<MeshFilter>().sharedMesh; Destroy(tmp); }
            crowdMats = Enumerable.Range(0, 4).Select(i => Resources.Load<Material>("Mat_Crowd" + i)).ToArray();
            var perMat = new List<Matrix4x4>[4];
            for (int i = 0; i < 4; i++) perMat[i] = new List<Matrix4x4>();
            for (int i = 0; i < crowd; i++)
            {
                var sd = sides[i % 4];
                var rot = Quaternion.Euler(0, sd.yaw, 0);
                Vector3 outDir = rot * new Vector3(0, 0, -1), right = rot * Vector3.right;
                int row = rng.Next(0, 31);
                Vector3 p = sd.c + right * (Rand(-0.5f, 0.5f) * sd.len) + outDir * (row * 0.6f) + new Vector3(0, 2.5f + row * 0.38f, 0);
                perMat[rng.Next(0, 4)].Add(Matrix4x4.TRS(p, rot * Quaternion.Euler(0, 180, 0), new Vector3(0.45f, 0.8f, 1f)));
            }
            crowdBatches = perMat.Select(l => l.ToArray()).ToArray();
        }

        void BuildPlayers()
        {
            var prefab = Resources.Load<GameObject>("character");
            var matA = Resources.Load<Material>("Mat_TeamA"); var matB = Resources.Load<Material>("Mat_TeamB");
            for (int i = 0; i < 22; i++)
            {
                var go = Instantiate(prefab);
                bool home = i < 11;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = home ? matA : matB;
                var anim = go.GetComponentInChildren<Animation>();
                var p = new Player { T = go.transform, Anim = anim };
                foreach (AnimationState st in anim)
                {
                    if (st.name.EndsWith("run")) { p.Run = st.name; st.wrapMode = WrapMode.Loop; }
                    else if (st.name.EndsWith("idle")) { p.Idle = st.name; st.wrapMode = WrapMode.Loop; }
                    else if (st.name.EndsWith("kick")) { p.Kick = st.name; st.wrapMode = WrapMode.Once; }
                }
                int col = i % 11;
                p.T.position = new Vector3((home ? -1 : 1) * (8f + (col % 4) * 10f), 0, -24f + col * 4.8f);
                p.Heading = Rand(0, Mathf.PI * 2);
                anim.Play(p.Idle);
                players.Add(p); botTargets.Add(p.T.position);
            }
            players[0].T.position = new Vector3(-6, 0, 3);
        }

        // Character faces +Z in Unity after the FBX conversion (-Z forward in Blender export axis setting).
        Vector3 Fwd(float h) => new Vector3(Mathf.Sin(h), 0, Mathf.Cos(h));
        Vector3 Off(float h) => Quaternion.Euler(0, h * Mathf.Rad2Deg, 0) * ContactOffset;

        void StepPlayer(Player p, float dt)
        {
            if (p.KickT >= 0f)
            {
                float before = p.KickT; p.KickT += dt;
                if (before < ContactTime && p.KickT >= ContactTime)
                {
                    Vector3 foot = p.T.position + Off(p.Heading);
                    float err = Vector3.Distance(foot, ball.Pos);
                    kicks++; contactCm.Add(err * 100f);
                    if (err < 0.6f)
                    {
                        Vector3 d = p.KickDir; d.y = 0; d.Normalize();
                        float e = 14f * Mathf.Deg2Rad;
                        ball.Kick((d * Mathf.Cos(e) + Vector3.up * Mathf.Sin(e)) * 24f, Vector3.up * Rand(-9f, 9f));
                    }
                }
                if (p.KickT >= KickLen) { p.KickT = -1f; p.Anim.CrossFade(p.Idle, 0.2f); }
                return;
            }
            const float top = 8.5f, accel = 6f;
            bool want = p.Desired.magnitude > 0.1f;
            p.Speed = Mathf.MoveTowards(p.Speed, want ? top * Mathf.Min(p.Desired.magnitude, 1f) : 0f, accel * dt);
            if (want)
            {
                float target = Mathf.Atan2(p.Desired.x, p.Desired.z);
                float rate = Mathf.Lerp(720f, 200f, p.Speed / top) * Mathf.Deg2Rad;
                float diff = Mathf.DeltaAngle(p.Heading * Mathf.Rad2Deg, target * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                p.Heading += Mathf.Clamp(diff, -rate * dt, rate * dt);
                p.Speed *= 1f - Mathf.Clamp01(Mathf.Abs(diff) / Mathf.PI) * 0.6f * dt * 4f;
            }
            p.T.position += Fwd(p.Heading) * p.Speed * dt;
            p.T.rotation = Quaternion.Euler(0, p.Heading * Mathf.Rad2Deg, 0);
            if (p.Speed > 0.5f) { if (!p.Anim.IsPlaying(p.Run)) p.Anim.CrossFade(p.Run, 0.15f); p.Anim[p.Run].speed = Mathf.Clamp(p.Speed / 6f, 0.6f, 1.6f); }
            else if (!p.Anim.IsPlaying(p.Idle)) p.Anim.CrossFade(p.Idle, 0.2f);
        }

        void FixedUpdate()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            float dt = Time.fixedDeltaTime;
            var me = players[0];
            Vector3 goal = Vector3.right;
            if (me.KickT < 0f)
            {
                float h = Mathf.Atan2(goal.x, goal.z);
                Vector3 off = Off(h); off.y = 0;
                Vector3 target = new Vector3(ball.Pos.x, 0, ball.Pos.z) - off;
                Vector3 to = target - me.T.position; to.y = 0;
                bool still = ball.Vel.magnitude < 0.2f && ball.Pos.y < BallSim.R + 0.01f;
                if (still && to.magnitude < 0.12f)
                {
                    me.T.position = target; me.Heading = h; me.T.rotation = Quaternion.Euler(0, h * Mathf.Rad2Deg, 0);
                    me.KickDir = goal; me.KickT = 0f; me.Speed = 0f; me.Anim.Play(me.Kick);
                }
                else me.Desired = to.normalized * Mathf.Clamp(to.magnitude / 3f, 0.15f, 1f);
            }
            for (int i = 1; i < players.Count; i++)
            {
                var p = players[i];
                if (Vector3.Distance(p.T.position, botTargets[i]) < 2f) botTargets[i] = new Vector3(Rand(-45, 45), 0, Rand(-30, 30));
                p.Desired = (botTargets[i] - p.T.position).normalized;
            }
            var before = players[1].T.position;
            foreach (var p in players) StepPlayer(p, dt);
            botDist += Vector3.Distance(before, players[1].T.position); ticks++;
            ballPrev = ball.Pos;
            ball.Step(BallDt); ball.Step(BallDt);
            bool outP = Mathf.Abs(ball.Pos.x) > PitchL * 0.5f + 3f || Mathf.Abs(ball.Pos.z) > PitchW * 0.5f + 3f;
            if (outP || (ball.Vel.magnitude < 0.05f && Mathf.Abs(ball.Pos.x) > 30f))
            {
                ball.Reset(new Vector3(Rand(-25, 10), BallSim.R, Rand(-20, 20)), rng.Next());
                ballPrev = ball.Pos;
            }
            ballCur = ball.Pos;
            simUs.Add((float)(sw.Elapsed.TotalMilliseconds * 1000.0));
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            // render interpolation between fixed ticks
            float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            ballView.position = Vector3.Lerp(ballPrev, ballCur, alpha);
            for (int m = 0; m < 4; m++)
            {
                var all = crowdBatches[m];
                var rp = new RenderParams(crowdMats[m]);
                for (int s = 0; s < all.Length; s += 1023)
                {
                    int n = Mathf.Min(1023, all.Length - s);
                    Graphics.RenderMeshInstanced(rp, quad, 0, all, n, s);
                }
            }
            Vector3 target = new Vector3(Mathf.Clamp(ball.Pos.x, -40, 40), 0, ball.Pos.z * 0.3f);
            cam.transform.position = Vector3.Lerp(cam.transform.position, new Vector3(target.x * 0.85f, 24, -62), 1f - Mathf.Exp(-2f * dt));
            cam.transform.LookAt(Vector3.Lerp(target, new Vector3(target.x, 0, 0), 0.5f));
            FrameTimingManager.CaptureFrameTimings();
            var ft = new FrameTiming[1];
            float gpu = FrameTimingManager.GetLatestTimings(1, ft) > 0 ? (float)ft[0].gpuFrameTime : 0f;
            if (t - dt > warmup) { if (frameMs.Count == 0 || dt * 1000f > frameMs.Max()) maxAt = t; frameMs.Add(dt * 1000f); gpuMs.Add(gpu); }
            if (args.ContainsKey("shot") && t > 4f && !shotDone) { shotDone = true; ScreenCapture.CaptureScreenshot(args["shot"]); }
            if (args.ContainsKey("bench") && t > warmup + float.Parse(args["bench"], CultureInfo.InvariantCulture)) { WriteBench(); Application.Quit(); }
        }

        static float Pct(List<float> l, float p) { if (l.Count == 0) return 0; var a = l.OrderBy(x => x).ToList(); return a[Mathf.Clamp((int)(p * (a.Count - 1)), 0, a.Count - 1)]; }
        static float Mean(List<float> l) => l.Count == 0 ? 0 : l.Average();

        void WriteBench()
        {
            var inv = CultureInfo.InvariantCulture;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float avg = Mean(frameMs);
            var kv = new List<(string, string)> {
                ("engine", "\"Unity " + Application.unityVersion + "\""),
                ("renderer", "\"URP " + SystemInfo.graphicsDeviceType + "\""),
                ("adapter", "\"" + SystemInfo.graphicsDeviceName + "\""),
                ("scale_3d", (urp != null ? urp.renderScale : 1f).ToString(inv)),
                ("window", "\"" + Screen.width + "x" + Screen.height + "\""),
                ("crowd_cards", Get("crowd", "20000")), ("players", players.Count.ToString()),
                ("frames", frameMs.Count.ToString()),
                ("avg_fps", (1000f / avg).ToString(inv)), ("avg_frame_ms", avg.ToString(inv)),
                ("p99_frame_ms", Pct(frameMs, 0.99f).ToString(inv)), ("one_percent_low_fps", (1000f / Pct(frameMs, 0.99f)).ToString(inv)),
                ("max_frame_ms", Pct(frameMs, 1f).ToString(inv)), ("hitches_over_50ms", frameMs.Count(x => x > 50f).ToString()),
                ("avg_gpu_ms", Mean(gpuMs).ToString(inv)), ("p99_gpu_ms", Pct(gpuMs, 0.99f).ToString(inv)),
                ("avg_sim_us_per_tick", Mean(simUs).ToString(inv)), ("p99_sim_us_per_tick", Pct(simUs, 0.99f).ToString(inv)),
                ("mono_heap_mb", (UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576f).ToString(inv)),
                ("allocated_mem_mb", (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576f).ToString(inv)),
                ("gfx_driver_mem_mb", (UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576f).ToString(inv)),
                ("kicks", kicks.ToString()), ("max_frame_index", frameMs.IndexOf(frameMs.Max()).ToString()), ("max_frame_at_s", maxAt.ToString(inv)),
                ("bot_distance_m", botDist.ToString(inv)), ("fixed_ticks", ticks.ToString()),
                ("p1_speed", players[1].Speed.ToString(inv)), ("p1_pos", "\"" + players[1].T.position + "\""),
                ("contact_error_cm_median", Pct(contactCm, 0.5f).ToString(inv)), ("contact_error_cm_p95", Pct(contactCm, 0.95f).ToString(inv)),
            };
            string json = "{" + string.Join(", ", kv.Select(x => "\"" + x.Item1 + "\": " + x.Item2)) + "}";
            Debug.Log("BENCH " + json);
            if (args.ContainsKey("out")) File.WriteAllText(args["out"], json, Encoding.UTF8);
        }
    }
}
