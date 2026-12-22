using System.Collections.Generic;
using System.IO;
using Hadaf.Platform;
using Hadaf.Presentation;
using Hadaf.Sim.Street;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadaf.Street
{
    /// Runs the rooftop match: input, a fixed 60 Hz simulation, camera, and the moments (slow motion, lights) round it.
    ///   -demo            both sides played by the AI            -seed N    -level 0..2    -seconds N (match length)
    ///   -haiba X         the meter starts at X (-1..1), to check the lit moments
    ///   -shots DIR       starts at once and saves pictures at every event worth seeing and every few seconds, then a report; quits at the end
    ///   -film            with -shots: strips of close pictures round the kicks, saves and tackles, one tick per frame
    public sealed class StreetGame : MonoBehaviour
    {
        public StreetView View; public StreetHud Hud; public StreetSound Sound; public Camera Cam;
        enum Screen { Title, Play, Pause, Result }
        Screen _screen; StreetMatch _m; int _seen, _level = 1; double _acc; float _speed = 1f, _slow, _shake, _lit, _zoom, _resultWait; Vector3 _focus; StreetButtons _latched; bool _demo, _mute;
        StreetFilm _film; string _shots; float _nextShot; int _shotNo; readonly List<float> _frames = new List<float>(); Color _sky, _eq, _gr; float _sun;

        void Awake()
        {
            LookSettings.DefaultQuality = "high"; Cam.gameObject.AddComponent<LookSettings>(); QualitySettings.vSyncCount = 1;
            // Everything that casts a shadow is within 60 m: two sharp cascades instead of four over 120 m.
            if (QualitySettings.renderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp) { urp.shadowDistance = 60f; urp.shadowCascadeCount = 2; }
            var a = CommandLine.Current; _demo = a.Has("demo"); _level = Mathf.Clamp((int)a.Get("level", PlayerPrefs.GetInt("street.level", 1)), 0, 2); _shots = a.Get("shots", null); if (string.IsNullOrEmpty(_shots)) _shots = null; else Directory.CreateDirectory(_shots);
            NewMatch(); _sun = View.Roof.Sun.intensity; _sky = RenderSettings.ambientSkyColor; _eq = RenderSettings.ambientEquatorColor; _gr = RenderSettings.ambientGroundColor;
            _screen = _shots != null ? Screen.Play : Screen.Title;
            if (_shots != null && a.Has("film")) { Time.captureDeltaTime = 1f / StreetMatch.Hz; QualitySettings.vSyncCount = 0; _film = gameObject.AddComponent<StreetFilm>(); _film.Dir = _shots; }
            Debug.Log("HADAF_STREET ready");
        }

        void NewMatch()
        {
            var a = CommandLine.Current; var t = new StreetTuning(); t.MatchSeconds = (int)a.Get("seconds", t.MatchSeconds); t.StartHaiba = a.Get("haiba", 0f);
            ulong seed = a.Get("seed", (ulong)System.DateTime.Now.Ticks & 0xFFFFFF); _m = new StreetMatch(seed, t, !_demo); _seen = 0; _acc = 0; _slow = 0f; _resultWait = 0f;
            _m.Ai[1] = _level == 0 ? StreetSkill.Easy : _level == 1 ? StreetSkill.Normal : StreetSkill.Hard; View.Bind(_m); _focus = Vector3.zero;
        }

        // ------------------------------------------------------------------ hands
        static bool Down(params Key[] k) { var kb = Keyboard.current; if (kb == null) return false; foreach (var x in k) if (kb[x].wasPressedThisFrame) return true; return false; }
        static bool Held(params Key[] k) { var kb = Keyboard.current; if (kb == null) return false; foreach (var x in k) if (kb[x].isPressed) return true; return false; }

        Vector2 Stick()
        {
            var v = new Vector2((Held(Key.D, Key.RightArrow) ? 1 : 0) - (Held(Key.A, Key.LeftArrow) ? 1 : 0), (Held(Key.W, Key.UpArrow) ? 1 : 0) - (Held(Key.S, Key.DownArrow) ? 1 : 0)); if (v.sqrMagnitude > 1f) v.Normalize();
            var g = Gamepad.current; if (g != null) { var s = g.leftStick.ReadValue(); if (s.magnitude > 0.18f) v = s; else if (g.dpad.ReadValue().sqrMagnitude > 0.1f) v = g.dpad.ReadValue(); }
            return v;
        }

        StreetButtons Buttons()
        {
            var b = StreetButtons.None; var g = Gamepad.current;
            if (Held(Key.J) || g != null && g.buttonSouth.isPressed) b |= StreetButtons.Pass;
            if (Held(Key.Space, Key.K) || g != null && g.buttonWest.isPressed) b |= StreetButtons.Shoot;
            if (Held(Key.L) || g != null && g.buttonEast.isPressed) b |= StreetButtons.Skill;
            if (Held(Key.LeftShift, Key.RightShift) || g != null && g.rightTrigger.isPressed) b |= StreetButtons.Sprint;
            if (Held(Key.Q) || g != null && g.leftShoulder.isPressed) b |= StreetButtons.Switch;
            if (Held(Key.E) || g != null && g.buttonNorth.isPressed) b |= StreetButtons.Ignite;
            // The button that closed a panel must not also pass or shoot.
            if (_mute) { if ((b & ~StreetButtons.Sprint) == 0) _mute = false; else b &= StreetButtons.Sprint; }
            return b;
        }

        void Update()
        {
            float real = Mathf.Min(Time.unscaledDeltaTime, 0.1f); var pad = Gamepad.current;
            bool ok = Down(Key.Enter, Key.NumpadEnter) || pad != null && pad.buttonSouth.wasPressedThisFrame, back = Down(Key.Escape) || pad != null && pad.startButton.wasPressedThisFrame;
            if (Down(Key.F9)) Hud.ToggleLanguage(); if (Down(Key.F10)) Application.Quit();
            switch (_screen)
            {
                case Screen.Title:
                    if (Down(Key.LeftArrow, Key.A) || pad != null && pad.dpad.left.wasPressedThisFrame) _level = Mathf.Max(0, _level - 1); if (Down(Key.RightArrow, Key.D) || pad != null && pad.dpad.right.wasPressedThisFrame) _level = Mathf.Min(2, _level + 1);
                    Hud.Title(_level); if (ok) { PlayerPrefs.SetInt("street.level", _level); NewMatch(); Go(); } break;
                case Screen.Play: if (back && _shots == null) { _screen = Screen.Pause; } else Advance(real); break;
                case Screen.Pause: Hud.Paused(); if (back || ok) Go(); else if (Down(Key.R)) { NewMatch(); Go(); } break;
                case Screen.Result: Hud.Result(_m); if (ok) { NewMatch(); Go(); } else if (back) _screen = Screen.Title; break;
            }
            Moments(real); View.Render((float)(_acc * StreetMatch.Hz), _demo ? -1 : 0, Cam, _lit); Shoot(real); if (_film) _film.Frame(_m, View); Hud.Show(_m, _screen == Screen.Play, real); Sound.Mix(_m, _screen == Screen.Play, real);
        }

        void Go() { _screen = Screen.Play; _mute = true; _latched = 0; }

        void Advance(float real)
        {
            _latched |= Buttons(); _slow = Mathf.Max(0f, _slow - real); _speed = Mathf.MoveTowards(_speed, _slow > 0f ? 0.25f : 1f, real * (_slow > 0f ? 30f : 5f));
            _acc += real * _speed; const double tick = 1.0 / StreetMatch.Hz;
            while (_acc >= tick)
            {
                _acc -= tick; var s = Stick(); _m.Step(StreetInput.From(s.x, s.y, _latched | Buttons()), default); _latched = 0; View.Capture();
                for (; _seen < _m.Events.Count; _seen++) On(_m.Events[_seen]);
            }
            if (_m.Phase == StreetPhase.Over && (_resultWait += real) > 1.6f) { _screen = Screen.Result; if (_shots != null) Report(); }
            if (_shots != null) { _frames.Add(Time.unscaledDeltaTime); _nextShot -= real; if (_nextShot <= 0f) { _nextShot = 6f; Snap("time"); } }
        }

        void On(StreetEvent e)
        {
            Sound.On(e); if (_film) _film.On(e); var at = StreetView.U(e.Pos); bool us = e.Side == 0 || _demo; Color c = e.Side == 1 ? new Color(1f, 0.5f, 0.48f) : StreetView.Us;
            switch (e.Type)
            {
                case StreetEventType.Goal: Hud.Pop(e.Value > 1f ? "street.pop.double" : "street.pop.goal", c, 2.2f); _slow = 0.7f; _shake = 0.35f; View.Sparks(at, 60); View.Roof.Crowd?.Cheer(e.Side == 0 ? 2 : 3, 4f); Snap("goal"); break;
                case StreetEventType.Nutmeg: Hud.Flash(e.Side); Hud.Pop("street.pop.nutmeg", c, 1.2f); _slow = 0.18f; View.Sparks(at, 14); Snap("nutmeg"); break;
                case StreetEventType.Beaten: Hud.Flash(e.Side); if (us) Hud.Pop("street.pop.beaten", c, 0.8f); Snap("beaten"); break;
                case StreetEventType.WallPass: Hud.Flash(e.Side); if (us) Hud.Pop("street.pop.wall", c, 0.8f); Snap("wall"); break;
                case StreetEventType.OneTouch: Hud.Flash(e.Side); break;
                case StreetEventType.TackleWon: Hud.Flash(e.Side); View.Dust(at, 8); if (us && !_demo) Hud.Pop("street.pop.tackle", c, 0.6f); Snap("tackle"); break;
                case StreetEventType.Save: _shake = 0.12f; if (e.Value > 15f) Hud.Pop("street.pop.save", c, 0.9f); Snap("save"); break;
                case StreetEventType.Shot: _shake = Mathf.Max(_shake, 0.06f); View.Dust(new Vector3(at.x, 0.05f, at.z), 5); Snap("shot"); break;
                case StreetEventType.Block: View.Hit(e.Player, StreetView.U(_m.Players[e.Player].Pos) - new Vector3(at.x, 0f, at.z), e.Value); View.Dust(at, e.Value > 10f ? 7 : 3); if (e.Value > 12f) _shake = Mathf.Max(_shake, 0.09f); if (e.Value > 9f) Snap("block"); break;
                case StreetEventType.Catch: Snap("catch"); break;
                case StreetEventType.Post: _shake = 0.25f; View.Sparks(at, 12); break;
                case StreetEventType.WallBounce: if (e.Value > 7f) { _shake = Mathf.Max(_shake, 0.05f); View.Dust(at, 5); } break;
                case StreetEventType.Ignite: Hud.Pop("street.pop.ignite", c, 1.6f); _slow = 0.45f; _shake = 0.3f; View.Sparks(at, 80); View.Roof.Crowd?.Cheer(e.Side == 0 ? 2 : 3, 9f); Snap("ignite"); break;
                case StreetEventType.LastMinute: Hud.Pop("street.pop.minute", Color.white, 1.4f); break;
                case StreetEventType.GoldenGoal: Hud.Pop("street.pop.golden", Color.white, 2f); break;
            }
        }

        /// The roof goes dark round a spotlight while a side's haiba is lit.
        void Moments(float dt)
        {
            _lit = Mathf.MoveTowards(_lit, _m.LitSide >= 0 ? 1f : 0f, dt * 2.5f); float k = _lit; View.Roof.Sun.intensity = Mathf.Lerp(_sun, 0.62f, k);
            RenderSettings.ambientSkyColor = Color.Lerp(_sky, new Color(0.36f, 0.36f, 0.62f), k); RenderSettings.ambientEquatorColor = Color.Lerp(_eq, new Color(0.34f, 0.28f, 0.44f), k); RenderSettings.ambientGroundColor = Color.Lerp(_gr, new Color(0.17f, 0.15f, 0.24f), k);
            View.Roof.Bulbs.SetColor("_BaseColor", new Color(2.4f, 1.7f, 0.9f) * (1f + k * (1.2f + Mathf.Sin(Time.unscaledTime * 9f))));
        }

        // ------------------------------------------------------------------ eyes
        void Shoot(float dt)
        {
            // From the near side, a little above; it follows the ball and leans toward where the play is going.
            var ball = View.Ball.position; bool goal = _m.Phase == StreetPhase.Goal && _m.Scorer >= 0; var look = goal ? StreetView.U(_m.Players[_m.Scorer].Pos) : ball + Vector3.ClampMagnitude(new Vector3(_m.Ball.Vel.X, 0f, 0f) * 0.16f, 2.2f); look.y = 0f;
            _focus = Vector3.Lerp(_focus, look, 1f - Mathf.Exp(-dt * (goal ? 2.5f : 4.5f))); _zoom = Mathf.Lerp(_zoom, goal ? 1f : 0.35f * _lit, 1f - Mathf.Exp(-dt * 3f));
            float hl = _m.HalfLength, x = Mathf.Clamp(_focus.x, -hl + 7.5f, hl - 7.5f), z = _focus.z; if (_screen == Screen.Title) { x = Mathf.Sin(Time.unscaledTime * 0.15f) * 6f; z = 0f; }
            var at = new Vector3(x, 0.4f, z * 0.45f - 0.6f); var from = at + Vector3.Lerp(new Vector3(0f, 8.6f, -12.6f), new Vector3(0f, 6f, -9.5f), _zoom); _shake = Mathf.Max(0f, _shake - dt * 0.8f);
            from += (Vector3)(Random.insideUnitCircle * _shake * 0.5f); Cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from)); Cam.fieldOfView = 44f;
        }

        // ------------------------------------------------------------------ pictures and numbers for checking
        readonly Dictionary<string, int> _taken = new Dictionary<string, int>();
        void Snap(string what)
        {
            if (_shots == null) return; _taken.TryGetValue(what, out int n); if (n >= (what == "time" ? 12 : 3)) return; _taken[what] = n + 1; StartCoroutine(Later(what, n));
        }
        System.Collections.IEnumerator Later(string what, int n) { yield return new WaitForSecondsRealtime(what == "goal" || what == "ignite" ? 0.5f : 0.05f); ScreenCapture.CaptureScreenshot(Path.Combine(_shots, $"{what}_{n}.png")); _shotNo++; }
        void Report()
        {
            _frames.Sort(); float sum = 0f; foreach (var f in _frames) sum += f; float p99 = _frames[(int)(_frames.Count * 0.99f)];
            File.WriteAllText(Path.Combine(_shots, "report.txt"), $"score {_m.Score[0]}-{_m.Score[1]} frames {_frames.Count} mean_fps {_frames.Count / sum:0.0} p99_ms {p99 * 1000f:0.0} pictures {_shotNo}\n"); Application.Quit();
        }
    }
}
