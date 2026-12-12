using System.Diagnostics;
using System.IO;
using System.Text;
using Hadaf.Platform;
using Hadaf.Presentation;
using Hadaf.Sim;
using Hadaf.Sim.AI;
using Hadaf.Sim.Events;
using Hadaf.Sim.Match;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hadaf.DebugTools
{
    /// AI debug overlays (AI Architecture §7), for the match player. All of them only read the simulation.
    ///   F4  formation slots: a small disc at each player's current slot, in the team colour
    ///   F5  decisions: each team's phase and line, the duty of every player, and the last on-ball choice
    ///       (kind, receiver, estimated success, score)
    ///   F6  pitch-control heat map: Home share of control per 3 m cell (PitchControl), refreshed 5 times a second
    /// Off by default. Command line:
    ///   -aioverlays               turn all three on
    ///   -aioverlayshot <png>      once 15 s of play have passed and the ball is in play, capture the screen,
    ///                             write <png>.txt (what was shown and the overlay cost) and quit
    public sealed class AiOverlay : MonoBehaviour
    {
        public MatchView View;
        public Material HeatMaterial, HomeSlotMaterial, AwaySlotMaterial;
        public bool ShowSlots, ShowDecisions, ShowHeat;

        const float Cell = 3f;
        const int HeatEveryFrames = 12;

        MatchSimulation _sim;
        FootballBrain _brain;
        Transform[] _slots;
        GameObject _heat;
        Texture2D _tex;
        float[] _grid;
        Color32[] _pixels;
        int _cols, _rows, _frame;
        readonly Stopwatch _cost = new Stopwatch();
        double _costMs; int _costFrames;
        string _shot; bool _shotTaken; float _shotAt = -1f;

        void Start()
        {
            var cl = CommandLine.Current;
            if (cl.Has("aioverlays") || cl.Has("aioverlayshot")) ShowSlots = ShowDecisions = ShowHeat = true;
            if (cl.Has("aioverlayshot")) _shot = cl.Get("aioverlayshot", "");
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F4)) ShowSlots = !ShowSlots;
            if (Input.GetKeyDown(KeyCode.F5)) ShowDecisions = !ShowDecisions;
            if (Input.GetKeyDown(KeyCode.F6)) ShowHeat = !ShowHeat;
        }

        void LateUpdate()
        {
            if (!View || View.Simulation == null) return;
            if (View.Simulation != _sim) Bind(View.Simulation);
            if (_brain == null) return;
            _cost.Restart();

            for (int i = 0; i < 22; i++)
            {
                bool on = ShowSlots && !_sim.SentOff(i);
                if (_slots[i].gameObject.activeSelf != on) _slots[i].gameObject.SetActive(on);
                if (on) _slots[i].position = MatchView.ToUnity(_brain.Slot(_sim, i)) + Vector3.up * 0.03f;
            }

            if (_heat.activeSelf != ShowHeat) _heat.SetActive(ShowHeat);
            if (ShowHeat && (_frame++ % HeatEveryFrames == 0)) RefreshHeat();

            _cost.Stop();
            if (ShowSlots || ShowHeat) { _costMs += _cost.Elapsed.TotalMilliseconds; _costFrames++; }

            if (_shot != null && !_shotTaken)
            {
                if (_shotAt < 0f && _sim.Tick >= 15 * _sim.Config.Clock.GameplayHz && !_sim.RestartPending) _shotAt = Time.unscaledTime;
                if (_shotAt >= 0f && Time.unscaledTime - _shotAt > 0.5f) { _shotTaken = true; StartCoroutine(Capture()); }
            }
        }

        void Bind(MatchSimulation sim)
        {
            _sim = sim;
            _brain = sim.Brain as FootballBrain;
            if (_slots == null)
            {
                _slots = new Transform[22];
                for (int i = 0; i < 22; i++)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Destroy(go.GetComponent<Collider>());
                    go.name = "AiSlot" + i;
                    go.transform.SetParent(transform, false);
                    go.transform.localScale = new Vector3(0.9f, 0.02f, 0.9f);
                    go.GetComponent<Renderer>().sharedMaterial = i < 11 ? HomeSlotMaterial : AwaySlotMaterial;
                    go.SetActive(false);
                    _slots[i] = go.transform;
                }
            }
            if (_heat == null)
            {
                _cols = Mathf.CeilToInt(2f * sim.HalfLength / Cell); _rows = Mathf.CeilToInt(2f * sim.HalfWidth / Cell);
                _grid = new float[_cols * _rows]; _pixels = new Color32[_cols * _rows];
                _tex = new Texture2D(_cols, _rows, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                _heat = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(_heat.GetComponent<Collider>());
                _heat.name = "AiPitchControl";
                _heat.transform.SetParent(transform, false);
                _heat.transform.position = new Vector3(0f, 0.02f, 0f);
                _heat.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // quad faces up; texture u along +x, v along +z
                _heat.transform.localScale = new Vector3(2f * sim.HalfLength, 2f * sim.HalfWidth, 1f);
                var m = new Material(HeatMaterial);
                m.SetTexture("_BaseMap", _tex); m.mainTexture = _tex;
                _heat.GetComponent<Renderer>().sharedMaterial = m;
                _heat.SetActive(false);
            }
        }

        static readonly Color HomeC = new Color(0.17f, 0.84f, 0.48f), AwayC = new Color(1.0f, 0.70f, 0.25f);

        void RefreshHeat()
        {
            PitchControl.Compute(_sim, _cols, _rows, _grid);
            for (int k = 0; k < _grid.Length; k++)
            {
                float h = _grid[k];
                var c = Color.Lerp(AwayC, HomeC, h);
                c.a = 0.18f + 0.5f * Mathf.Abs(h - 0.5f);
                _pixels[k] = c;
            }
            _tex.SetPixels32(_pixels);
            _tex.Apply(false);
        }

        string DecisionText()
        {
            var sb = new StringBuilder(512);
            for (int t = 0; t < 2; t++)
            {
                var side = (TeamSide)t;
                var lc = _brain.LastChoice[t];
                sb.Append(side).Append(": ").Append(_brain.Phase(side)).Append(", line ").Append(_brain.DefensiveLine(side).ToString("0.0")).Append(" m")
                  .Append(", last choice ").Append(lc.Kind);
                if (lc.Kind != ActionKind.None && lc.Receiver >= 0) sb.Append(" to ").Append(lc.Receiver);
                sb.Append(", P ").Append(lc.P.ToString("0.00")).Append(", score ").Append(lc.Score.ToString("0.000")).Append('\n');
            }
            sb.Append("duties:");
            for (int i = 0; i < 22; i++) { if (i == 11) sb.Append("\n       "); sb.Append(' ').Append(i).Append('=').Append(Short(_brain.DutyOf(i))); }
            return sb.ToString();
        }

        static string Short(Duty d)
        {
            switch (d)
            {
                case Duty.Carrier: return "CAR"; case Duty.Receiver: return "REC"; case Duty.Chaser: return "CHA";
                case Duty.Presser: return "PRS"; case Duty.Cover: return "COV"; case Duty.Marker: return "MRK";
                case Duty.Runner: return "RUN"; case Duty.Keeper: return "GK"; case Duty.Restart: return "RST";
                default: return "shp";
            }
        }

        GUIStyle _style;

        void OnGUI()
        {
            if (!ShowDecisions || _brain == null) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 15, wordWrap = false };
            var text = DecisionText() + $"\noverlay cost {(_costFrames > 0 ? _costMs / _costFrames : 0):0.000} ms/frame  (F4 slots, F5 decisions, F6 pitch control)";
            GUI.Box(new Rect(24, Screen.height - 150, Mathf.Min(Screen.width - 48, 1180), 126), text, _style);
        }

        System.Collections.IEnumerator Capture()
        {
            yield return new WaitForEndOfFrame();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_shot)));
            ScreenCapture.CaptureScreenshot(_shot);
            double avg = _costFrames > 0 ? _costMs / _costFrames : 0;
            int home = 0;
            for (int k = 0; k < _grid.Length; k++) if (_grid[k] > 0.5f) home++;
            var txt = $"AI overlays at tick {_sim.Tick} (seed run, difficulty from the command line)\n" +
                      $"slots: 22 discs at FootballBrain.Slot\npitch control: {_cols} x {_rows} cells of {Cell} m, Home controls {home} of {_grid.Length}\n" +
                      $"decisions:\n{DecisionText()}\noverlay cost (slots + heat map, main thread): {avg:0.000} ms/frame over {_costFrames} frames\n";
            File.WriteAllText(_shot + ".txt", txt);
            Debug.Log($"HADAF_AIOVERLAY shot={_shot} cost_ms={avg:0.000}");
            yield return null; yield return null;
            Application.Quit(0);
        }
    }
}
