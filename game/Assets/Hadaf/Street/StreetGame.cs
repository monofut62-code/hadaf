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
    ///   -ui DIR          saves a picture of every panel, then quits          -light 0..2      sunset, night, midday
    ///   -padtest FILE    a made-up USB pad goes through menus, play and choosing buttons (StreetPadTest)
    ///   -film            with -shots: strips of close pictures round the kicks, saves and tackles, one tick per frame
    public sealed class StreetGame : MonoBehaviour
    {
        public StreetView View; public StreetHud Hud; public StreetSound Sound; public Camera Cam;
        enum Screen { Title, Play, Pause, Result, Controls, Replay }
        Screen _screen; StreetMatch _m; int _seen, _level = 1; double _acc; float _speed = 1f, _slow, _punch, _shake, _lit, _zoom, _resultWait; Vector3 _focus; StreetButtons _latched; bool _demo, _mute;
        StreetFilm _film; string _shots; float _nextShot; int _shotNo; readonly List<float> _frames = new List<float>(); Color _sky, _eq, _gr; float _sun;

        void Awake()
        {
            _hands = new StreetControls(); LookSettings.DefaultQuality = "high"; Cam.gameObject.AddComponent<LookSettings>(); QualitySettings.vSyncCount = CommandLine.Current.Has("free") ? 0 : 1;
            // Everything that casts a shadow is within 48 m: two sharp cascades instead of four over 120 m.
            var a = CommandLine.Current; _demo = a.Has("demo"); _level = Mathf.Clamp((int)a.Get("level", PlayerPrefs.GetInt("street.level", 1)), 0, 2); _shots = a.Get("shots", null); _drill = a.Has("keeper"); if (string.IsNullOrEmpty(_shots)) _shots = null; else Directory.CreateDirectory(_shots);
            if (QualitySettings.renderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp) { urp.shadowDistance = 48f; urp.shadowCascadeCount = 2; urp.msaaSampleCount = 2; }
            _minutes = PlayerPrefs.GetInt("street.minutes", 1); _full = a.Get("graphics", PlayerPrefs.GetInt("street.graphics", 1)) > 0; _light = Mathf.Clamp((int)a.Get("light", PlayerPrefs.GetInt("street.light", 0)), 0, 2); _ui = a.Get("ui", null); if (string.IsNullOrEmpty(_ui)) _ui = null; else Directory.CreateDirectory(_ui); Hud.Press = _hands.Name; _maps = a.Has("maps"); _look = new StreetLook(View.Bake, Cam); NewMatch(); Light(); Graphics();
            _screen = _shots != null || a.Has("bench") ? Screen.Play : Screen.Title;
            if (_shots != null && a.Has("film")) { Time.captureDeltaTime = 1f / StreetMatch.Hz; QualitySettings.vSyncCount = 0; _film = gameObject.AddComponent<StreetFilm>(); _film.Dir = _shots; }
            if (a.Has("padtest")) { var t = gameObject.AddComponent<StreetPadTest>(); t.Game = this; t.Report = a.Get("padtest", "padtest.txt"); }
            if (a.Has("bench") && QualitySettings.renderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipe) { var b = gameObject.AddComponent<StreetBench>(); b.Look = _look; b.Sun = View.Roof.Sun; b.Pipe = pipe; b.Occlusion = View.Occlusion; }
            Debug.Log("HADAF_STREET ready");
        }

        StreetLook _look; bool _maps, _full = true;
        /// All of it, or without the second picture, the haze and the occlusion, for a computer that cannot keep up.
        void Graphics() { _look.All(_full, View.Occlusion); if (QualitySettings.renderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset u) u.msaaSampleCount = _full ? 2 : 1; }
        void Light() { View.Roof.Light(_light); _look.Light(_light, View.Roof.Floods.ToArray()); _sun = View.Roof.Sun.intensity; _sky = RenderSettings.ambientSkyColor; _eq = RenderSettings.ambientEquatorColor; _gr = RenderSettings.ambientGroundColor; }

        void NewMatch()
        {
            Keep();
            var a = CommandLine.Current; var t = new StreetTuning(); t.MatchSeconds = (int)a.Get("seconds", _minutes == 0 ? 120 : 180); t.StartHaiba = a.Get("haiba", 0f);
            ulong seed = a.Get("seed", (ulong)System.DateTime.Now.Ticks & 0xFFFFFF); _m = new StreetMatch(seed, t, !_demo); _seed = seed; _level0 = _level; _seen = 0; _acc = 0; _slow = 0f; _resultWait = 0f;
            _m.Ai[1] = _level == 0 ? StreetSkill.Easy : _level == 1 ? StreetSkill.Normal : StreetSkill.Hard; _past = new StreetMatch(seed, t, !_demo); _past.Ai[1] = _m.Ai[1]; _tape.Clear(); _seenPast = 0; View.Hot = false; View.Bind(_m); _focus = Vector3.zero;
        }

        // ------------------------------------------------------------------ hands
        StreetButtons _stale; StreetControls _hands; int _row, _col, _minutes = 1, _light; Screen _behind;

        StreetButtons Buttons()
        {
            var b = _hands.Buttons();
            // The button that closed a panel must not also pass or shoot: each one held then counts again once it has been let go.
            if (_mute) { _stale = b & ~StreetButtons.Sprint; _mute = false; } _stale &= b; return b & ~_stale;
        }

        // for the pad test
        public StreetControls Hands => _hands; public StreetMatch Match => _m; public string Where => _screen.ToString(); public int Row => _row; public StreetButtons Pressed => _hands.Buttons(); public StreetButtons Heard => _hands.Buttons() & ~_stale;

        void Open(Screen s) { _screen = s; _row = 0; _col = 0; }

        /// Moves the light over the rows by stick, key or mouse; true when the row is confirmed.
        bool Pick(int rows, out int turn)
        {
            var n = _hands.Nav(); turn = n.x; if (n.y != 0) _row = (_row - n.y + rows) % rows; bool ok = _hands.Ok; var mouse = Mouse.current;
            if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 0.5f || mouse.leftButton.wasPressedThisFrame))
            {
                var p = mouse.position.ReadValue(); if (Hud.Under(new Vector2(p.x, UnityEngine.Screen.height - p.y), out int r, out int c)) { _row = r; if (_screen == Screen.Controls && c >= 0) _col = c; if (mouse.leftButton.wasPressedThisFrame) ok = true; }
            }
            return ok;
        }

        void Title()
        {
            bool ok = Pick(8, out int turn); if (Hud.Locale == "ar") turn = -turn; if (ok && _row > 0 && _row < 5) turn = 1; string T(string k) => Hud.Text(k);
            if (turn != 0) switch (_row)
            {
                case 1: _level = (_level + turn + 3) % 3; PlayerPrefs.SetInt("street.level", _level); break;
                case 2: _minutes = 1 - _minutes; PlayerPrefs.SetInt("street.minutes", _minutes); break;
                case 3: _light = (_light + turn + 3) % 3; PlayerPrefs.SetInt("street.light", _light); Light(); break;
                case 4: _full = !_full; PlayerPrefs.SetInt("street.graphics", _full ? 1 : 0); Graphics(); break;
                case 6: Hud.ToggleLanguage(); break;
            }
            Hud.Menu(T("street.title"), T("street.motto"), Hud.Help(), _row, (T("street.menu.play"), null), (T("street.menu.level"), T("street.level." + _level)), (T("street.menu.time"), _minutes == 0 ? "2:00" : "3:00"), (T("street.menu.light"), T("street.light." + _light)), (T("street.menu.graphics"), T("street.graphics." + (_full ? 1 : 0))), (T("street.menu.controls"), null), (T("street.menu.language"), T("street.menu.language.name")), (T("street.menu.quit"), null));
            if (!ok) return; if (_row == 0) { NewMatch(); Go(); } else if (_row == 5) { _behind = Screen.Title; Open(Screen.Controls); } else if (_row == 6) Hud.ToggleLanguage(); else if (_row == 7) Application.Quit();
        }

        void Paused()
        {
            bool ok = Pick(4, out _); string T(string k) => Hud.Text(k); Hud.Menu(T("street.paused"), Hud.Score(_m), Hud.Help(), _row, (T("street.menu.resume"), null), (T("street.menu.new"), null), (T("street.menu.controls"), null), (T("street.menu.home"), null));
            if (_hands.Back || _hands.Resume) { Go(); return; } if (!ok) return; if (_row == 0) Go(); else if (_row == 1) { NewMatch(); Go(); } else if (_row == 2) { _behind = Screen.Pause; Open(Screen.Controls); } else Open(Screen.Title);
        }

        void Result()
        {
            // They go on celebrating behind it.
            _acc += Mathf.Min(Time.unscaledDeltaTime, 0.1f); const double tick = 1.0 / StreetMatch.Hz; while (_acc >= tick) { _acc -= tick; _m.Step(default, default); View.Capture(); }
            bool ok = Pick(2, out _); Hud.Menu(Hud.Outcome(_m), Hud.Score(_m), Hud.Stats(_m), _row, (Hud.Text("street.menu.again"), null), (Hud.Text("street.menu.home"), null));
            if (ok && _row == 0) { NewMatch(); Go(); } else if (ok || _hands.Back) Open(Screen.Title);
        }

        void Choose()
        {
            int ways = StreetControls.Ways.Length, n = ways + StreetControls.Actions.Length;
            if (_hands.Asking != null) { _hands.Listen(); _asked = true; }
            else if (_asked) { if (_hands.Buttons() == 0 && !_hands.Pause) _asked = false; }     // the button just chosen is not also a confirmation
            else
            {
                bool ok = Pick(n + 2, out int turn); if (turn != 0) _col = Hud.Locale == "ar" ? (turn < 0 ? 1 : 0) : (turn > 0 ? 1 : 0);
                if (_hands.Back || ok && _row == n + 1) { Open(_behind); return; }
                if (ok && _row == n) _hands.Reset(); else if (ok) _hands.Ask(_col == 1 && _row < ways ? "up" : _row < ways ? StreetControls.Ways[_row] : StreetControls.Actions[_row - ways], _col == 1);
            }
            Hud.Controls(_hands, _row, _col);
        }
        bool _asked;

        void Update()
        {
            float real = Mathf.Min(Time.unscaledDeltaTime, 0.1f); _hands.Begin(real); if (StreetControls.Tapped(Key.F9)) Hud.ToggleLanguage(); if (StreetControls.Tapped(Key.F10)) Application.Quit();
            switch (_screen)
            {
                case Screen.Title: Title(); break;
                case Screen.Play: if (_hands.Pause && _shots == null) Open(Screen.Pause); else Advance(real); break;
                case Screen.Replay: Again(real); break;
                case Screen.Pause: Paused(); break;
                case Screen.Controls: Choose(); break;
                case Screen.Result: Result(); break;
            }
            bool replay = _screen == Screen.Replay; Moments(real); View.Roof.Sway(replay ? real * 0.5f : real); View.Render((float)(_acc * StreetMatch.Hz), _demo || replay ? -1 : 0, Cam, _lit); if (replay) Film(real); else Shoot(real); _look.Frame(View.Spot); if (_maps && Time.frameCount == 400) { _look.Save(_shots); ScreenCapture.CaptureScreenshot(Path.Combine(_shots, "now.png")); } if (_film) _film.Frame(_m, View); Hud.Show(_m, _screen == Screen.Play, real, replay); Sound.Mix(_m, _screen == Screen.Play || replay, real);
            if (_ui != null) Tour(real);
        }

        // ------------------------------------------------------------------ the goal again
        // The match is a pure function of its seed and what was pressed: a second one, some seconds behind, is the replay.
        const int Lag = 240, From = 160; StreetMatch _past; readonly Queue<StreetInput> _tape = new Queue<StreetInput>(); int _seenPast, _left, _angle; float _t;

        void Remember(StreetInput i) { _all.Add(i); _tape.Enqueue(i); if (_tape.Count > Lag) _past.Step(_tape.Dequeue(), default); _seenPast = _past.Events.Count; }

        // The last match and the one before, as pressed, on this computer only (persistent data, last-match.haiba): played again in the simulation they show
        // what a button did when someone says it does nothing. Read by the test Every_press_of_a_kept_match.
        readonly List<StreetInput> _all = new List<StreetInput>(); ulong _seed;
        void Keep()
        {
            if (_all.Count > 300 && _shots == null && _ui == null && !_demo && (!CommandLine.Current.Has("padtest") || CommandLine.Current.Has("keep")))
                try
                {
                    string f = Path.Combine(Application.persistentDataPath, "last-match.haiba"), before = Path.Combine(Application.persistentDataPath, "match-before.haiba"); if (File.Exists(f)) File.Copy(f, before, true);
                    using (var w = new BinaryWriter(File.Create(f))) { w.Write(_seed); w.Write(_level0); w.Write(_m.T.MatchSeconds); w.Write(_m.T.StartHaiba); foreach (var i in _all) { w.Write(i.MoveX); w.Write(i.MoveZ); w.Write((int)i.Held); } }
                }
                catch (System.Exception e) { Debug.LogWarning("HADAF_KEEP " + e.Message); }
            _all.Clear();
        }
        int _level0; bool _lightHeld;
        void OnApplicationQuit() => Keep();

        void Replay() { _screen = Screen.Replay; _left = Lag - From + 34; _t = 0f; _acc = 0; _angle++; _mute = true; View.Bind(_past); View.Hot = false; }

        void Again(float real)
        {
            // At full pace up to the strike, then slowly, to see it go in.
            bool flying = _past.Owner < 0 && _past.Ball.Vel.Length > 15f; _speed = Mathf.MoveTowards(_speed, flying ? 0.34f : 0.85f, real * 4f); _acc += real * _speed; _t += real; const double tick = 1.0 / StreetMatch.Hz;
            while (_acc >= tick && _left > 0)
            {
                _acc -= tick; _left--; _past.Step(_tape.Dequeue(), default); View.Capture();
                for (; _seenPast < _past.Events.Count; _seenPast++) { var e = _past.Events[_seenPast]; if (e.Type == StreetEventType.Shot || e.Type == StreetEventType.Goal) Sound.On(e); if (e.Type == StreetEventType.Sweet) View.Hot = true; if (e.Type == StreetEventType.Goal) { View.Roof.Net(StreetView.U(e.Pos)); View.Sparks(StreetView.U(e.Pos), 40); Snap("replaygoal"); } if (e.Type == StreetEventType.Shot) Snap("replayshot"); }
            }
            if (_left > 0 && (_shots != null || _t < 0.3f || !_hands.AnyAction)) return;
            View.Bind(_m); View.Hot = false; _acc = 0; _speed = 1f; _screen = Screen.Play; _mute = true; _latched = 0; _focus = Vector3.zero;
        }

        /// Three places to see it from, by turns: low beside the play, from behind the net, and over the shoulder of the man.
        void Film(float dt)
        {
            float g = Mathf.Sign(_m.Ball.Pos.X == 0f ? 1f : _goalAt.x), hl = _m.HalfLength; var ball = View.Ball.position; Vector3 from, at; float fov;
            switch (_angle % 3)
            {
                case 0: at = Vector3.Lerp(ball, new Vector3(g * hl, 1f, 0f), 0.25f); from = new Vector3(Mathf.Lerp(ball.x, g * hl, 0.35f) - g * 2.5f, 1.35f, Mathf.Max(-_m.HalfWidth + 0.8f, ball.z - 6.5f)); fov = 46f; break;
                case 1: at = Vector3.Lerp(ball, new Vector3(g * (hl - 5f), 0.8f, 0f), 0.35f); from = new Vector3(g * (hl + 2.1f), 1.9f, Mathf.Clamp(-ball.z * 0.25f, -1.2f, 1.2f)); fov = 58f; break;
                default: at = Vector3.Lerp(ball, new Vector3(g * hl, 1f, 0f), 0.45f); from = ball + new Vector3(-g * 5.5f, 2.3f, ball.z > 0f ? -1.8f : 1.8f); from.z = Mathf.Clamp(from.z, -_m.HalfWidth + 0.5f, _m.HalfWidth - 0.5f); from.x = Mathf.Clamp(from.x, -hl + 0.5f, hl - 0.5f); from.y = 2.4f; fov = 50f; break;
            }
            at.y = Mathf.Max(0.7f, at.y); float k = _t < 0.05f ? 1f : 1f - Mathf.Exp(-dt * 5f); _from = Vector3.Lerp(_from, from, k); _to = Vector3.Lerp(_to, at, k); Cam.transform.SetPositionAndRotation(_from, Quaternion.LookRotation(_to - _from)); Cam.fieldOfView = fov; View.Clear(_from);
        }
        Vector3 _from, _to, _goalAt;

        // ------------------------------------------------------------------ -ui DIR: a picture of every panel, for checking
        string _ui; int _step; float _wait;
        void Tour(float dt)
        {
            if ((_wait -= dt) > 0f) return; _wait = 0.7f; string[] names = { "title_ar", "controls_ar", "ask_ar", "pause_ar", "night", "midday", "title_en", "controls_en" };
            if (_step > 0 && _step <= names.Length) ScreenCapture.CaptureScreenshot(Path.Combine(_ui, names[_step - 1] + ".png")); _uiNext = _step++; StartCoroutine(Turn());
        }
        int _uiNext;
        System.Collections.IEnumerator Turn()
        {
            yield return null; yield return null;
            switch (_uiNext)
            {
                case 0: if (Hud.Locale != "ar") Hud.ToggleLanguage(); Open(Screen.Title); break; case 1: _behind = Screen.Title; Open(Screen.Controls); _row = 5; _col = 1; break; case 2: _hands.Ask("shoot", _hands.Pad != null); break; case 3: _hands.StopAsking(); Open(Screen.Pause); break;
                case 4: _light = 1; Light(); Go(); break; case 5: _light = 2; Light(); break; case 6: _light = 0; Light(); Hud.ToggleLanguage(); Open(Screen.Title); break; case 7: Open(Screen.Controls); break; default: Hud.ToggleLanguage(); Application.Quit(); break;
            }
        }

        void Go() { _screen = Screen.Play; _mute = true; _latched = 0; }

        /// How fast a match is played. All of it together, so nothing between the sides changes; asked for by the user after part 11.
        const float Tempo = 0.9f;
        void Advance(float real)
        {
            _latched |= Buttons(); _slow = Mathf.Max(0f, _slow - real); _speed = Mathf.MoveTowards(_speed, _slow > 0f ? 0.3f : 1f, real * (_slow > 0f ? 30f : 7f));
            _acc += real * _speed * Tempo; const double tick = 1.0 / StreetMatch.Hz;
            while (_acc >= tick)
            {
                _acc -= tick; var s = _hands.Stick(); var now = StreetInput.From(s.x, s.y, _latched | Buttons()); if (_drill && _film) _film.Drill(_m); if ((now.Held & StreetButtons.Ignite) != 0 && !_lightHeld && _m.Phase == StreetPhase.Play && _m.ReadySide != 0 && _m.LitSide < 0) Hud.NotYet(); _lightHeld = (now.Held & StreetButtons.Ignite) != 0; _m.Step(now, default); Remember(now); _latched = 0; View.Capture();
                for (; _seen < _m.Events.Count; _seen++) On(_m.Events[_seen]);
                if (_m.Phase == StreetPhase.Goal && (_m.PhaseTicks == 30 || _m.PhaseTicks == 52 || _m.PhaseTicks == 75 || _m.PhaseTicks == 135)) Snap("party" + _m.Party); if (_m.Phase == StreetPhase.Over && (_m.PhaseTicks == 85 || _m.PhaseTicks == 170)) Snap("over");
                if (_m.Phase == StreetPhase.Goal && _m.PhaseTicks == From && _tape.Count >= Lag && !_film) { Replay(); return; }
            }
            if (_m.Phase == StreetPhase.Over && (_resultWait += real) > (_m.Winner > 1 ? 1.6f : 3.2f)) { Open(Screen.Result); if (_shots != null) Report(); }
            if (_shots != null) { if (_opened <= 0f) _opened = Time.realtimeSinceStartup; else _frames.Add(Time.unscaledDeltaTime); _nextShot -= real; if (_nextShot <= 0f) { _nextShot = 6f; Snap("time"); } }
        }

        void On(StreetEvent e)
        {
            Sound.On(e); if (_film) _film.On(e); var at = StreetView.U(e.Pos); bool us = e.Side == 0 || _demo; Color c = e.Side == 1 ? new Color(1f, 0.5f, 0.48f) : StreetView.Us;
            switch (e.Type)
            {
                case StreetEventType.Goal: Hud.Pop(e.Value > 1f ? "street.pop.double" : "street.pop.goal", c, 2.2f); _slow = 0.5f; _shake = 0.35f; _goalAt = at; View.Roof.Net(at); View.Sparks(at, 60); View.Paper(StreetView.U(_m.Players[e.Player >= 0 ? e.Player : 0].Pos) + Vector3.up * 4f, e.Side == 0 ? StreetView.Us : StreetView.Them, 160); View.Roof.Crowd?.Cheer(e.Side == 0 ? 2 : 3, 4f); Snap("goal"); break;
                case StreetEventType.Nutmeg: Hud.Flash(e.Side); Hud.Pop("street.pop.nutmeg", c, 1.2f); _slow = 0.18f; View.Sparks(at, 14); Snap("nutmeg"); break;
                case StreetEventType.Beaten: Hud.Flash(e.Side); if (us) Hud.Pop("street.pop.beaten", c, 0.8f); Snap("beaten"); break;
                case StreetEventType.WallPass: Hud.Flash(e.Side); if (us) Hud.Pop("street.pop.wall", c, 0.8f); Snap("wall"); break;
                case StreetEventType.OneTouch: Hud.Flash(e.Side); break;
                case StreetEventType.TackleWon: Hud.Flash(e.Side); View.Dust(at, 8); if (us && !_demo) Hud.Pop("street.pop.tackle", c, 0.6f); Snap("tackle"); break;
                case StreetEventType.Save: View.Rue(_shooter); _shooter = -1; _shake = 0.12f; if (e.Value > 15f) Hud.Pop("street.pop.save", c, 0.9f); Snap("save"); break;
                case StreetEventType.Sweet: View.Hot = true; View.Sparks(at, 26); _shake = 0.16f; _punch = 1f; if (us) Hud.Pop("street.pop.sweet", c, 0.8f); Snap("sweet"); break;
                case StreetEventType.Volley: Hud.Flash(e.Side); if (us) Hud.Pop("street.pop.volley", c, 0.9f); _slow = 0.16f; Snap("volley"); break;
                case StreetEventType.Lob: Snap("lob"); break;
                case StreetEventType.Shot: _shooter = e.Player; _shake = Mathf.Max(_shake, 0.06f); View.Dust(new Vector3(at.x, 0.05f, at.z), 5); Snap("shot"); break;
                case StreetEventType.Block: View.Hit(e.Player, StreetView.U(_m.Players[e.Player].Pos) - new Vector3(at.x, 0f, at.z), e.Value); View.Dust(at, e.Value > 10f ? 7 : 3); if (e.Value > 12f) _shake = Mathf.Max(_shake, 0.09f); if (e.Value > 9f) Snap("block"); break;
                case StreetEventType.Catch: Snap("catch"); break;
                case StreetEventType.Post: View.Rue(_shooter); _shooter = -1; _shake = 0.25f; View.Sparks(at, 12); break;
                case StreetEventType.WallBounce: if (Mathf.Abs(e.Pos.X) > _m.HalfLength - 0.5f) View.Rue(_shooter); _shooter = -1; if (e.Value > 7f) { _shake = Mathf.Max(_shake, 0.05f); View.Dust(at, 5); } break;
                case StreetEventType.Ignite: Hud.Pop("street.pop.ignite", c, 1.6f); _slow = 0.45f; _shake = 0.3f; View.Sparks(at, 80); View.Roof.Crowd?.Cheer(e.Side == 0 ? 2 : 3, 9f); Snap("ignite"); break;
                case StreetEventType.LastMinute: Hud.Pop("street.pop.minute", Color.white, 1.4f); break;
                case StreetEventType.GoldenGoal: Hud.Pop("street.pop.golden", Color.white, 2f); break;
            }
        }

        /// The roof goes dark round a spotlight while a side's haiba is lit.
        void Moments(float dt)
        {
            _lit = Mathf.MoveTowards(_lit, _m.LitSide >= 0 ? 1f : 0f, dt * 2.5f); float k = _lit; View.Roof.Sun.intensity = Mathf.Lerp(_sun, 0.62f, k);
            RenderSettings.ambientSkyColor = Color.Lerp(_sky, _sky * new Color(0.55f, 0.56f, 0.8f), k); RenderSettings.ambientEquatorColor = Color.Lerp(_eq, _eq * new Color(0.52f, 0.5f, 0.85f), k); RenderSettings.ambientGroundColor = Color.Lerp(_gr, new Color(0.17f, 0.15f, 0.24f), k);
            View.Roof.Bulbs.SetColor("_BaseColor", new Color(2.4f, 1.7f, 0.9f) * (1f + k * (1.2f + Mathf.Sin(Time.unscaledTime * 9f))));
        }

        // ------------------------------------------------------------------ eyes
        void Shoot(float dt)
        {
            // From the near side, a little above; it follows the ball and leans toward where the play is going.
            var ball = View.Ball.position; int star = _m.Phase == StreetPhase.Over ? _m.Hero : _m.Phase == StreetPhase.Goal ? _m.Scorer : -1; bool goal = star >= 0; var look = goal ? StreetView.U(_m.Players[star].Pos) : ball + Vector3.ClampMagnitude(new Vector3(_m.Ball.Vel.X, 0f, 0f) * 0.16f, 2.2f); look.y = 0f;
            _focus = Vector3.Lerp(_focus, look, 1f - Mathf.Exp(-dt * (goal ? 5f : 5.5f))); _zoom = Mathf.Lerp(_zoom, goal ? 1f : 0.35f * _lit, 1f - Mathf.Exp(-dt * 3f));
            float hl = _m.HalfLength, x = Mathf.Clamp(_focus.x, -hl + 6.8f, hl - 6.8f), z = _focus.z; if (_screen == Screen.Title) { x = Mathf.Sin(Time.unscaledTime * 0.15f) * 6f; z = 0f; }
            var at = new Vector3(x, 0.4f, _screen == Screen.Title ? -5.6f : z * 0.45f - 0.6f); var from = at + Vector3.Lerp(new Vector3(0f, 7.9f, -11.8f), new Vector3(0f, 4.6f, -8.2f), _zoom); _shake = Mathf.Max(0f, _shake - dt * 0.8f);
            // The party is seen from close by, at the height of a man.
            _party = Mathf.MoveTowards(_party, goal && _m.PhaseTicks > 14 ? 1f : 0f, goal ? dt * 1.5f : 1f); if (_party > 0f) { float k = Mathf.SmoothStep(0f, 1f, _party); var man = _focus + Vector3.up * 0.95f; at = Vector3.Lerp(at, man, k); from = Vector3.Lerp(from, man + new Vector3(Mathf.Sin(Time.unscaledTime * 0.5f) * 0.7f, 0.75f, -5.6f), k); }
            View.Clear(from, _party > 0.5f ? star : -1); from += (Vector3)(Random.insideUnitCircle * _shake * 0.5f); Cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from)); _punch = Mathf.Max(0f, _punch - dt * 2.5f); Cam.fieldOfView = 42f + 4f * _punch * _punch;
        }

        float _party, _opened; bool _drill; int _shooter = -1;

        // ------------------------------------------------------------------ pictures and numbers for checking
        readonly Dictionary<string, int> _taken = new Dictionary<string, int>();
        void Snap(string what)
        {
            if (_shots == null) return; _taken.TryGetValue(what, out int n); if (n >= (what == "time" ? 12 : what.StartsWith("party") ? 8 : 3)) return; _taken[what] = n + 1; StartCoroutine(Later(what, n));
        }
        System.Collections.IEnumerator Later(string what, int n) { yield return new WaitForSecondsRealtime(what == "goal" || what == "ignite" ? 0.5f : 0.05f); ScreenCapture.CaptureScreenshot(Path.Combine(_shots, $"{what}_{n}.png")); _shotNo++; }
        void Report()
        {
            string slow = ""; for (int i = 0; i < _frames.Count; i++) if (_frames[i] > 0.05f) slow += $" {i}:{_frames[i] * 1000f:0}";
            _frames.Sort(); float sum = 0f; foreach (var f in _frames) sum += f; float p99 = _frames[(int)(_frames.Count * 0.99f)];
            File.WriteAllText(Path.Combine(_shots, "report.txt"), $"score {_m.Score[0]}-{_m.Score[1]} frames {_frames.Count} mean_fps {_frames.Count / sum:0.0} p99_ms {p99 * 1000f:0.0} median_ms {_frames[_frames.Count / 2] * 1000f:0.0} worst_ms {_frames[_frames.Count - 1] * 1000f:0} opened_s {_opened:0.0} pictures {_shotNo} slow_frames{slow}\n"); Application.Quit();
        }
    }
}
