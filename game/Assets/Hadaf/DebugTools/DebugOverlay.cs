using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Hadaf.Platform;
using Hadaf.Presentation;
using Hadaf.Sim;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Match;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace Hadaf.DebugTools
{
    /// First-pass debug overlays (Roadmap M1 criterion 8). All three only read the simulation.
    ///   F1  frame-time graph (last 300 frames, 16.7 / 33.3 / 50 ms guides, avg, p99, max, hitches)
    ///   F2  ball trajectory prediction (free path if nobody touches it; contact points marked)
    ///   F3  event log (last 12 match events)
    /// Off by default so the benchmark is unaffected. Command line:
    ///   -overlays                 turn all three on
    ///   -overlayshot <png>        capture once when the ball is in flight and the log has events,
    ///                             and write <png>.txt with what each overlay showed and its cost
    public sealed class DebugOverlay : MonoBehaviour
    {
        public BenchmarkHarness Harness;
        public MatchView View;
        public PanelSettings PanelSettings;
        public Font Font;
        public Material LineMaterial;

        public bool ShowGraph, ShowPrediction, ShowLog;

        const int GraphFrames = 300, LogLines = 12, MaxMarkers = 8;
        const float PredictSeconds = 3f;
        // B-015: the prediction and the text are refreshed every few frames, not every frame (a new strike, seen as a
        // jump in ball velocity, refreshes the prediction at once).
        const int PredictEvery = 6, TextEvery = 10;
        const float StrikeJump = 1.5f;
        int _frame, _logSeen = -1;
        Vec3 _predictedVel;
        Vector3[] _linePts = new Vector3[512];

        readonly FrameTimeHistory _frames = new FrameTimeHistory(GraphFrames);
        readonly List<Vec3> _points = new List<Vec3>(), _contacts = new List<Vec3>();
        readonly Stopwatch _cost = new Stopwatch();
        BallPredictor _predictor;
        EventLog _log;
        MatchSimulation _sim;
        LineRenderer _line;
        readonly List<Transform> _markers = new List<Transform>();
        VisualElement _graphBox, _graph, _logBox;
        Label _graphStats, _logText;
        CommandLine _cl;
        bool _shotDone;
        double _costMsTotal; int _costFrames;

        void Start()
        {
            _cl = CommandLine.Current;
            if (_cl.Has("overlays")) ShowGraph = ShowPrediction = ShowLog = true;
            BuildUi();
            BuildPredictionVisuals();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) ShowGraph = !ShowGraph;
            if (Input.GetKeyDown(KeyCode.F2)) ShowPrediction = !ShowPrediction;
            if (Input.GetKeyDown(KeyCode.F3)) ShowLog = !ShowLog;
        }

        void LateUpdate()
        {
            _cost.Restart();
            if (_sim == null && Harness && Harness.Sim != null)
            {
                _sim = Harness.Sim;
                _predictor = new BallPredictor(_sim.Config);
                _log = new EventLog(LogLines, _sim.Config.Clock.GameplayHz);
            }
            _frames.Add(Time.unscaledDeltaTime * 1000f);

            _graphBox.style.display = ShowGraph ? DisplayStyle.Flex : DisplayStyle.None;
            if (ShowGraph)
            {
                _graph.MarkDirtyRepaint();
                if (_frame % TextEvery == 0) _graphStats.text = Inv($"frame ms  avg {_frames.Average():0.00}  p99 {_frames.Percentile(99f):0.00}  max {_frames.Max():0.0}  hitches>50ms {_frames.Hitches()}  ({_frames.Count} frames)");
            }

            if (_sim != null)
            {
                _log.Pull(_sim.Events);                                   // keep pulling so the log is current when shown
                _logBox.style.display = ShowLog ? DisplayStyle.Flex : DisplayStyle.None;
                if (ShowLog && _log.TotalSeen != _logSeen) { _logSeen = _log.TotalSeen; _logText.text = _log.Count == 0 ? "(no events yet)" : string.Join("\n", _log.Lines); }
                UpdatePrediction();
            }
            _frame++;
            _cost.Stop();
            if (ShowGraph || ShowPrediction || ShowLog) { _costMsTotal += _cost.Elapsed.TotalMilliseconds; _costFrames++; }

            if (!_shotDone && _cl.Has("overlayshot") && _sim != null && _sim.Ball.Pos.Y > 1f && _log.TotalSeen >= 2 && _frames.Count >= GraphFrames)
            {
                _shotDone = true;
                string png = _cl.Get("overlayshot", "overlays.png");
                ScreenCapture.CaptureScreenshot(png);
                File.WriteAllText(png + ".txt", Report());
            }
        }

        void UpdatePrediction()
        {
            bool show = ShowPrediction && _sim.Ball.Vel.Length > 0.5f;
            _line.enabled = show;
            int contacts = 0;
            bool fresh = show && (_frame % PredictEvery == 0 || _points.Count == 0 || (_sim.Ball.Vel - _predictedVel).Length > StrikeJump);
            if (!show) { _points.Clear(); _contacts.Clear(); }
            if (fresh)
            {
                _predictedVel = _sim.Ball.Vel;
                _predictor.Predict(_sim.Ball, PredictSeconds, _points, _contacts);
                if (_linePts.Length < _points.Count) _linePts = new Vector3[_points.Count];
                for (int i = 0; i < _points.Count; i++) _linePts[i] = MatchView.ToUnity(_points[i]);
                _line.positionCount = _points.Count;
                _line.SetPositions(_linePts);   // one call; SetPositions copies positionCount points
                for (int i = 0; i < Mathf.Min(_contacts.Count, MaxMarkers); i++) _markers[i].position = MatchView.ToUnity(_contacts[i]);
            }
            if (show) contacts = Mathf.Min(_contacts.Count, MaxMarkers);
            for (int i = 0; i < MaxMarkers; i++) _markers[i].gameObject.SetActive(i < contacts);
        }

        string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine(Inv($"tick={_sim.Tick} ball_pos={Fmt(_sim.Ball.Pos)} ball_speed={_sim.Ball.Vel.Length:0.0} m/s"));
            sb.AppendLine(Inv($"graph: shown={ShowGraph} frames={_frames.Count} avg_ms={_frames.Average():0.00} p99_ms={_frames.Percentile(99f):0.00} max_ms={_frames.Max():0.0} hitches={_frames.Hitches()}"));
            sb.AppendLine(Inv($"prediction: shown={ShowPrediction} points={_points.Count} horizon_s={System.Math.Max(0, _points.Count - 1) * _sim.Config.Clock.BallDt:0.00} contacts={_contacts.Count}") +
                          (_contacts.Count > 0 ? " first_contact=" + Fmt(_contacts[0]) : "") + (_points.Count > 0 ? " end=" + Fmt(_points[_points.Count - 1]) : ""));
            sb.AppendLine(Inv($"event_log: shown={ShowLog} total_seen={_log.TotalSeen} lines={_log.Count}"));
            foreach (var l in _log.Lines) sb.AppendLine("  " + l);
            sb.AppendLine(Inv($"overlay_cost_ms_avg={(_costFrames > 0 ? _costMsTotal / _costFrames : 0):0.000} over {_costFrames} frames (CPU, main thread, excluding UI Toolkit render)"));
            return sb.ToString();
        }

        static string Fmt(Vec3 v) => Inv($"({v.X:0.00}, {v.Y:0.00}, {v.Z:0.00})");
        static string Inv(System.FormattableString f) => System.FormattableString.Invariant(f);   // 6.53, not the PC locale's 6,53

        void BuildPredictionVisuals()
        {
            var go = new GameObject("BallPrediction");
            go.transform.SetParent(transform, false);
            _line = go.AddComponent<LineRenderer>();
            _line.sharedMaterial = LineMaterial;
            _line.widthMultiplier = 0.12f;
            _line.numCapVertices = 2;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            _line.enabled = false;
            for (int i = 0; i < MaxMarkers; i++)
            {
                var m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(m.GetComponent<Collider>());
                m.name = "PredictedContact" + i;
                m.transform.SetParent(go.transform, false);
                m.transform.localScale = Vector3.one * 0.6f;
                var r = m.GetComponent<MeshRenderer>();
                r.sharedMaterial = LineMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                m.SetActive(false);
                _markers.Add(m.transform);
            }
        }

        void BuildUi()
        {
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = PanelSettings;
            if (!PanelSettings) Debug.LogError("HADAF_DEBUG overlay has no PanelSettings: graph and log will not draw");
            var root = doc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            if (Font) root.style.unityFontDefinition = FontDefinition.FromFont(Font);
            root.AddToClassList("no-mirror");                              // debug text is always LTR English

            _graphBox = Panel(root, 24, 24, 640);
            _graphStats = new Label(); _graphStats.style.fontSize = 16; _graphStats.style.color = Color.white; _graphBox.Add(_graphStats);
            _graph = new VisualElement(); _graph.style.height = 140; _graph.style.marginTop = 6;
            _graph.generateVisualContent += DrawGraph;
            _graphBox.Add(_graph);

            _logBox = Panel(root, 24, 230, 640);
            var title = new Label("Event log (F3)"); title.style.fontSize = 16; title.style.color = new Color(0.66f, 0.71f, 0.76f); _logBox.Add(title);
            _logText = new Label(); _logText.style.fontSize = 16; _logText.style.color = Color.white; _logText.style.whiteSpace = WhiteSpace.Normal;
            _logBox.Add(_logText);
        }

        static VisualElement Panel(VisualElement root, float left, float top, float width)
        {
            var p = new VisualElement { pickingMode = PickingMode.Ignore };
            p.style.position = Position.Absolute; p.style.left = left; p.style.top = top; p.style.width = width;
            p.style.backgroundColor = new Color(0.06f, 0.11f, 0.18f, 0.82f);
            p.style.paddingLeft = 10; p.style.paddingRight = 10; p.style.paddingTop = 8; p.style.paddingBottom = 8;
            p.style.display = DisplayStyle.None;
            root.Add(p);
            return p;
        }

        void DrawGraph(MeshGenerationContext ctx)
        {
            var r = _graph.contentRect;
            if (r.width <= 0f || _frames.Count == 0) return;
            const float scaleMs = 50f;                                     // top of the graph = 50 ms (hitch line)
            var p = ctx.painter2D;
            p.lineWidth = 1f;
            foreach (var (ms, col) in new[] { (16.67f, new Color(0.17f, 0.84f, 0.48f, 0.7f)), (33.33f, new Color(1f, 0.7f, 0.25f, 0.7f)), (50f, new Color(1f, 0.3f, 0.3f, 0.8f)) })
            {
                float y = r.height * (1f - ms / scaleMs);
                p.strokeColor = col; p.BeginPath(); p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(r.width, y)); p.Stroke();
            }
            float bw = r.width / _frames.Capacity;
            int start = _frames.Capacity - _frames.Count;
            for (int i = 0; i < _frames.Count; i++)
            {
                float ms = _frames[i];
                float h = Mathf.Min(ms / scaleMs, 1f) * r.height;
                p.fillColor = ms > 50f ? new Color(1f, 0.3f, 0.3f) : ms > 33.33f ? new Color(1f, 0.7f, 0.25f) : new Color(0.85f, 0.9f, 0.95f);
                float x = (start + i) * bw;
                p.BeginPath();
                p.MoveTo(new Vector2(x, r.height)); p.LineTo(new Vector2(x + bw, r.height));
                p.LineTo(new Vector2(x + bw, r.height - h)); p.LineTo(new Vector2(x, r.height - h));
                p.ClosePath(); p.Fill();
            }
        }
    }
}
