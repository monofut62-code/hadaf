using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hadaf.InputBridge;
using Hadaf.Platform;
using Hadaf.Presentation;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Training;
using Hadaf.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Hadaf.Modes
{
    /// -shelltest <dir>: the whole loop in the real player, title to kick-off to result and back, once with each of
    /// keyboard, standard gamepad, generic controller (after its setup in the menu) and mouse. All input goes through
    /// the Input System (the mouse through the UI panel). Writes report.txt, one picture per screen in both languages,
    /// the layout audit of each (also at 150 % text), and first.hadafreplay for the headless replay check.
    /// Use -halfseconds to keep the matches short. -part pens: only the penalty shootout, with a picture every few ticks of the first kicks; -part training: only the drills, with a picture every second.
    [DefaultExecutionOrder(-50)]
    public sealed class ShellTest : MonoBehaviour
    {
        enum Dev { Keyboard, Gamepad, Generic }
        enum Btn { None, Up, Down, Left, Right, Submit, Cancel, Pause }

        GameFlow _flow;
        MenuHost _menu;
        Keyboard _kb; Gamepad _gp; HadafTestPad _pad;
        KeyboardState _kbState; GamepadState _gpState; HadafTestPadState _padState;
        string _dir, _padFile;
        readonly StringBuilder _log = new StringBuilder();
        int _fails;
        IEnumerator<int> _script;
        string _part;
        readonly List<long> _memory = new List<long>();

        void Start()
        {
            var cl = CommandLine.Current;
            if (!cl.Has("shelltest")) { enabled = false; return; }
            _dir = cl.Get("shelltest", "shelltest");
            Directory.CreateDirectory(_dir);
            _flow = GetComponent<GameFlow>(); _menu = GetComponent<MenuHost>();
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var d in InputSystem.devices.ToList())
                if (d is Joystick || d is Gamepad) InputSystem.DisableDevice(d);        // real controllers stay out of the test
            InputSystem.RegisterLayout<HadafTestPad>();
            _kb = InputSystem.AddDevice<Keyboard>("HadafTestKeyboard"); _kb.MakeCurrent();
            _gp = InputSystem.AddDevice<Gamepad>("HadafTestGamepad"); _gp.MakeCurrent();
            _pad = InputSystem.AddDevice<HadafTestPad>();
            _padFile = PadMapping.FileFor(_pad);
            if (File.Exists(_padFile)) File.Delete(_padFile);                           // the test pad's own file only
            _part = cl.Get("part", "");
            _script = _part == "pens" ? Only(Pens()) : _part == "training" ? Only(Training()) : Scenario();
        }

        void Update()
        {
            QualitySettings.vSyncCount = 0;
            bool more;
            try { more = _script.MoveNext(); }
            catch (Exception e) { Debug.LogException(e); Check("no exception", false, e.Message); more = false; }
            if (!more) { Finish(); enabled = false; return; }
            InputSystem.QueueStateEvent(_kb, _kbState); InputSystem.QueueStateEvent(_gp, _gpState); InputSystem.QueueStateEvent(_pad, _padState);
            InputSystem.Update();
            if (Playing) { _flow.Match.InstantReplays = false; _flow.Match.ForcedTicks = _script.Current; }
        }

        bool Playing => _flow.At == GameFlow.Stage.Playing && _flow.Match && !_flow.Match.Paused;

        void Check(string name, bool ok, string detail = "")
        {
            if (!ok) _fails++;
            string line = $"{(ok ? "PASS" : "FAIL")} {name}{(detail == "" ? "" : ": " + detail)}";
            _log.AppendLine(line);
            Debug.Log("HADAF_SHELLTEST " + line);
        }

        // ---- input: every yielded number is the simulation ticks to run in that frame when a match is being played
        void Set(Dev d, Btn b)
        {
            _kbState = new KeyboardState(); _gpState = new GamepadState(); _padState = default;
            if (b == Btn.None) return;
            if (d == Dev.Keyboard)
                _kbState = new KeyboardState(b == Btn.Up ? Key.UpArrow : b == Btn.Down ? Key.DownArrow : b == Btn.Left ? Key.LeftArrow : b == Btn.Right ? Key.RightArrow : b == Btn.Submit ? Key.Enter : Key.Escape);
            else if (d == Dev.Gamepad)
                _gpState = new GamepadState().WithButton(b == Btn.Up ? GamepadButton.DpadUp : b == Btn.Down ? GamepadButton.DpadDown : b == Btn.Left ? GamepadButton.DpadLeft : b == Btn.Right ? GamepadButton.DpadRight
                    : b == Btn.Submit ? GamepadButton.South : b == Btn.Cancel ? GamepadButton.East : GamepadButton.Start);
            else        // wired like PadFunctionalTest: Y inverted, bottom = 3, right = 2, Start = 10
                _padState = b == Btn.Up ? Pad(y: -1f) : b == Btn.Down ? Pad(y: 1f) : b == Btn.Left ? Pad(x: -1f) : b == Btn.Right ? Pad(x: 1f) : Pad(button: b == Btn.Submit ? 3 : b == Btn.Cancel ? 2 : 10);
        }

        /// Every drill from the Training tile to its result and back, played on the gamepad the way a plain player would.
        IEnumerable<int> Training()
        {
            _menu.SetLocale("en"); for (int i = 0; i < 3; i++) yield return 1;
            foreach (var f in Click<UiTile>("menu.training")) yield return f;
            Check("Training: the tile opens the drills", _menu.Current is TrainingScreen && _menu.Root.Query<UiTile>().ToList().Count == 4);
            foreach (var f in Inspect("training_menu")) yield return f;
            foreach (var kind in TrainingText.Kinds)
            {
                string who = "Training " + kind;
                foreach (var f in Click<UiTile>(TrainingText.Name(kind))) yield return f;
                foreach (var f in Until(() => Playing, 60f)) yield return f;
                var m = _flow.Match; var d = m ? m.Drill : null;
                Check(who + ": it starts", Playing && d != null && d.Kind == kind);
                if (d == null) yield break;
                for (int i = 0; i < 5; i++) yield return 1;
                if (m.Setup != null) { foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f; Check(who + ": Esc skips the pad setup and nothing more", m.Setup == null && Playing); }      // run alone, the unknown pad asks for its setup first
                _gp.MakeCurrent();
                bool paused = false, both = false; var seen = new HashSet<DrillCall>(); int guard = 0, shots = 0;
                void Shot(string n) => ScreenCapture.CaptureScreenshot(Path.Combine(_dir, n + ".png"));
                while (!d.Over && guard++ < 60 * 200)
                {
                    if (!paused && m.Sim.Tick > 90)
                    {
                        paused = true; _gpState = new GamepadState(); yield return 1;
                        foreach (var f in PauseWith(Dev.Keyboard)) yield return f;
                        if (kind == DrillKind.Passing) foreach (var f in Inspect("training_pause")) yield return f;
                        foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
                        foreach (var f in Resumed(who)) yield return f;
                        _gp.MakeCurrent();
                    }
                    if (_part == "training" && m.Sim.Tick % 60 < 1 && shots++ < 40) { Shot($"seq_{kind}_{m.Sim.Tick:00000}"); yield return 0; }
                    if (d.CallTick >= 0 && m.Sim.Tick - d.CallTick == 6 && seen.Add(d.Call)) { Shot($"play_training_{kind}_{d.Call}"); yield return 0; }
                    if (!both && m.Sim.Tick > 400 && !m.Sim.BallDead) { both = true; m.Hud.SetLanguage("ar"); yield return 0; yield return 0; Shot($"play_training_{kind}_ar"); yield return 0; yield return 0; m.Hud.SetLanguage("en"); }
                    _gpState = TrainingPad(d); yield return 1;
                }
                _gpState = new GamepadState();
                foreach (var f in Until(() => _flow.At == GameFlow.Stage.Results, 20f)) yield return f;
                Check(who + ": the result is the drill's", _flow.At == GameFlow.Stage.Results && _menu.Current is TrainingResultScreen && _flow.LastDrill == d && _flow.BestAt(kind, _flow.Setup.Difficulty) == d.Score, $"{d.Score} points, {d.Medal}");
                Check(who + ": playing it earns points", d.Score > 0, string.Join(" ", ((DrillCall[])Enum.GetValues(typeof(DrillCall))).Where(c => d.Count[(int)c] > 0).Select(c => $"{c}={d.Count[(int)c]}")));
                File.Copy(m.RecordingPath, Path.Combine(_dir, kind.ToString().ToLowerInvariant() + ".hadafreplay"), true);
                foreach (var f in Inspect("training_result_" + kind)) yield return f;
                foreach (var f in Click<UiButton>("training.others")) yield return f;
                foreach (var f in Until(() => _menu.Current is TrainingScreen && FindFirstObjectByType<MatchDirector>() == null, 20f)) yield return f;
                for (int i = 0; i < 5; i++) yield return 1;
                Check(who + ": back at the drills", _menu.Current is TrainingScreen && _flow.At == GameFlow.Stage.Menu);
            }
            foreach (var f in Inspect("training_menu_played")) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            Check("Training: back to the main menu", _menu.Current is MainMenuScreen);
        }

        bool _padPressed;
        GamepadState TrainingPad(TrainingDrill d)
        {
            var s = d.Sim; int me = s.ControlledBy(0); var st = new GamepadState();
            if (me < 0 || s.BallDead) { _padPressed = false; return st; }
            var p = s.Players[me].Pos; var ball = s.Ball.Pos; bool mine = s.Possessor == me;
            void Stick(Hadaf.Sim.Vec3 v) { var n = v.Flat.Length > 1e-3f ? v.Flat.Normalized : Hadaf.Sim.Vec3.Zero; st.leftStick = new Vector2(n.X, n.Z); }
            void Button(GamepadButton b) { if (!_padPressed) st = st.WithButton(b); _padPressed = !_padPressed; }      // a press, then a release
            switch (d.Kind)
            {
                case DrillKind.Passing:
                    if (!mine) { _padPressed = false; break; }
                    int to = d.Target;
                    var near = (s.Players[17].Pos - p).Flat; var lane = (s.Players[to].Pos - p).Flat;
                    float cos = (near.X * lane.X + near.Z * lane.Z) / Mathf.Max(0.01f, near.Length * lane.Length);
                    if (cos > 0.9f)
                    {
                        if (near.Length > 3.5f) break;
                        to = Enumerable.Range(5, 6).Where(i => i != me).OrderBy(i => { var w = (s.Players[i].Pos - p).Flat.Normalized; return w.X * near.X + w.Z * near.Z; }).First();
                    }
                    Stick(s.Players[to].Pos - p); Button(GamepadButton.South); break;
                case DrillKind.Shooting:
                    var goal = new Hadaf.Sim.Vec3(s.HalfLength, 0f, 0f);
                    if (!mine) { Stick(ball - p); _padPressed = false; }
                    else if ((goal - p).Flat.Length > 18f) Stick(goal - p);
                    else { st.leftStick = new Vector2(0.2f, s.Players[11].Pos.Z > 0f ? -0.9f : 0.9f); Button(GamepadButton.West); }
                    break;
                case DrillKind.Dribbling:
                    // A little turn at each touch: a ball at a runner's feet does not go round a sharp corner.
                    var run = (ball - p).Flat;
                    if (!mine || run.Length > 1.5f) { Stick(run + s.Ball.Vel.Flat * 0.3f); break; }
                    var way = (d.Gates[Mathf.Min(d.NextGate, d.Gates.Count - 1)].Pos - ball).Flat; var roll = s.Ball.Vel.Flat.Length > 0.5f ? s.Ball.Vel.Flat : run;
                    float from = Mathf.Atan2(roll.Z, roll.X), turn = Mathf.DeltaAngle(from * Mathf.Rad2Deg, Mathf.Atan2(way.Z, way.X) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    float head = from + Mathf.Clamp(turn, -0.5f, 0.5f);
                    st.leftStick = new Vector2(Mathf.Cos(head), Mathf.Sin(head));
                    break;
                default:
                    if (s.Possessor >= 0 && s.Players[s.Possessor].Side == TeamSide.Home) break;
                    float far = (ball - p).Flat.Length; var own = new Hadaf.Sim.Vec3(-s.HalfLength, 0f, 0f);
                    if (far < 1.3f) { Stick(ball - p); if (s.Tick % 40 < 2) Button(GamepadButton.South); else _padPressed = false; }
                    else Stick(ball + (own - ball).Flat.Normalized * Mathf.Min(1.2f, far * 0.3f) - p);
                    if (far > 5f) st.rightTrigger = 1f;
                    break;
            }
            return st;
        }

        static HadafTestPadState Pad(float x = 0f, float y = 0f, int button = 0, float z = 0f) =>
            new HadafTestPadState { stick = new Vector2(x, y), buttons = (ushort)(button > 0 ? 1 << (button - 1) : 0), z = z };

        IEnumerable<int> Press(Dev d, Btn b, int hold = 3)
        {
            Set(d, b);
            for (int i = 0; i < hold; i++) yield return 1;
            Set(d, Btn.None);
            for (int i = 0; i < 3; i++) yield return 1;
        }

        IEnumerable<int> Until(Func<bool> done, float seconds, int ticks = 1)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return ticks;
        }

        IEnumerable<int> Wait(float seconds) => Until(() => false, seconds);

        IEnumerable<int> Click<T>(string key) where T : UiControl
        {
            string text = _menu.Context().Loc.Get(key);
            var c = _menu.Root.Query<T>().Where(x => x.Query<Label>().ToList().Any(l => l.text == text)).Last();
            if (c == null) { Check("click " + key, false, "control not found"); yield break; }
            var at = c.worldBound.center;
            using (var e = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = at })) _menu.Root.panel.visualTree.SendEvent(e);
            yield return 1;
            using (var e = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = 0, mousePosition = at })) _menu.Root.panel.visualTree.SendEvent(e);
            using (var e = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, button = 0, mousePosition = at })) _menu.Root.panel.visualTree.SendEvent(e);
            for (int i = 0; i < 4; i++) yield return 1;
        }

        // ---- pictures and layout
        IEnumerable<int> Inspect(string screen)
        {
            string before = _menu.Locale;
            foreach (var locale in new[] { "en", "ar" })
                foreach (var scale in new[] { 1f, 1.5f })
                {
                    _menu.SetLocale(locale); _menu.SetTextScale(scale);
                    foreach (var f in Wait(0.3f)) yield return f;             // layout and the focus transition
                    var faults = UiAudit.Check(_menu.Root);
                    string name = $"{screen}_{locale}{(scale > 1f ? "_text150" : "")}";
                    Check("layout " + name, faults.Count == 0, faults.Count == 0 ? "" : string.Join(" | ", faults));
                    ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
                    yield return 1; yield return 1; yield return 1;
                }
            _menu.SetTextScale(1f); _menu.SetLocale(before);
            yield return 1; yield return 1;
        }

        static MatchResult AiMatch()
        {
            var rq = new MatchRequest();
            for (ulong seed = 1; ; seed++)                      // the first seed where both teams score, or the tenth
            {
                var cfg = ConfigSource.LoadSim();
                cfg.Clock.MatchHalfSeconds = 600;
                var sim = new MatchSimulation(cfg, seed, "dry", rq.LoadTeams());
                sim.Unbind(0);
                var r = new MatchReport(sim);
                while (sim.Period != Period.FullTime) { sim.Step(new InputFrame()); r.Observe(); }
                if ((r.Home.Goals > 0 && r.Away.Goals > 0) || seed == 10) return new MatchResult { Request = rq, Teams = sim.Teams, Report = r, Seed = seed };
            }
        }

        // ---- checks used by every device
        IEnumerable<int> KickOffTo(string who)
        {
            foreach (var f in Until(() => Playing, 60f)) yield return f;
            Check(who + ": kick-off from the menu", Playing, $"load {_flow.LastLoadSeconds:0.0} s");
            Check(who + ": loads in 15 s or less", _flow.LastLoadSeconds <= 15f, $"{_flow.LastLoadSeconds:0.0} s");
            _memory.Add(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576);
            if (!Playing) yield break;
            for (int i = 0; i < 20; i++) yield return 1;
            Check(who + ": the menu button does not also play the ball", NoActions(20), "");
            Check(who + ": menu hidden, HUD shown", !_menu.Visible);
            for (int i = 0; i < 60; i++) yield return 8;
        }

        bool NoActions(int ticks)
        {
            var c = _flow.Match.Recording.Commands;
            return c.Skip(Math.Max(0, c.Count - ticks)).All(x => (x.Held & ~ActionButtons.Sprint) == ActionButtons.None);
        }

        IEnumerable<int> PauseWith(Dev d)
        {
            foreach (var f in Press(d, Btn.Pause)) yield return f;
            int t = _flow.Match.Sim.Tick;
            for (int i = 0; i < 20; i++) yield return 5;
            Check($"{d}: pause opens and stops play", _flow.At == GameFlow.Stage.Paused && _menu.Current is PauseScreen && _flow.Match.Sim.Tick == t, $"stage {_flow.At}");
        }

        IEnumerable<int> Resumed(string who)
        {
            int t = _flow.Match.Sim.Tick;
            for (int i = 0; i < 20; i++) yield return 1;
            Check(who + ": resume continues play", Playing && _flow.Match.Sim.Tick > t + 10, $"stage {_flow.At}, {_flow.Match.Sim.Tick - t} ticks");
            Check(who + ": the resume button does not also play the ball", NoActions(20));
        }

        IEnumerable<int> ToFullTime(string who)
        {
            foreach (var f in Until(() => _flow.At == GameFlow.Stage.Results, 120f, 8)) yield return f;
            var s = _flow.Match.Sim; var r = _flow.LastResult;
            Check(who + ": results after full time", _flow.At == GameFlow.Stage.Results && s.Period == Period.FullTime);
            Check(who + ": the result is the match's", r != null && r.Report.Home.Goals == s.HomeGoals && r.Report.Away.Goals == s.AwayGoals && r.Report.Goals.Count == s.HomeGoals + s.AwayGoals && File.Exists(r.RecordingPath),
                  r == null ? "none" : $"{r.Report.Home.Goals}-{r.Report.Away.Goals}, shots {r.Report.Home.Shots}-{r.Report.Away.Shots}, possession {r.Report.HomePossession} %");
        }

        IEnumerable<int> AtMenu(string who)
        {
            foreach (var f in Until(() => _flow.At == GameFlow.Stage.Menu && FindFirstObjectByType<MatchDirector>() == null, 20f)) yield return f;
            for (int i = 0; i < 5; i++) yield return 1;
            Check(who + ": back at the main menu", _flow.At == GameFlow.Stage.Menu && _menu.Current is MainMenuScreen && FindFirstObjectByType<MatchDirector>() == null, $"stage {_flow.At}");
            Check(who + ": one flow object", FindObjectsByType<GameFlow>(FindObjectsSortMode.None).Length == 1);
        }

        IEnumerable<int> AtCup(string who)
        {
            foreach (var f in Until(() => _flow.At == GameFlow.Stage.Menu && FindFirstObjectByType<MatchDirector>() == null, 20f)) yield return f;
            for (int i = 0; i < 5; i++) yield return 1;
            Check(who + ": back at the tournament", _menu.Current is TournamentScreen, $"stage {_flow.At}");
        }

        /// A tournament from the main menu to the champion, then the screens of the large formats with made-up scores.
        IEnumerable<int> Cup()
        {
            _menu.SetLocale("en"); for (int i = 0; i < 3; i++) yield return 1;
            foreach (var f in Click<UiTile>("menu.tournament")) yield return f;
            var setup = _menu.Current as TournamentSetupScreen;
            Check("Cup: the tile opens the setup", setup != null);
            if (setup == null) yield break;
            foreach (var f in Inspect("cup_setup")) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Right)) yield return f;
            Check("Cup: the format changes", setup.Format == TournamentFormat.GroupsThenCup && setup.Clubs == 8);
            foreach (var f in Press(Dev.Keyboard, Btn.Left)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Down)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Left)) yield return f;
            Check("Cup: four clubs", setup.Format == TournamentFormat.Cup && setup.Clubs == 4, $"{setup.Format} {setup.Clubs}");
            foreach (var f in Click<UiButton>("cup.draw")) yield return f;
            Check("Cup: the draw opens the tournament", _menu.Current is TournamentScreen && _flow.Cup != null && _flow.Cup.C.Mine != null);
            if (_flow.Cup == null) yield break;
            var t = _flow.Cup.C;
            foreach (var f in Inspect("cup_draw")) yield return f;
            bool left = false;
            for (int guard = 0; guard < 6 && !t.Over; guard++)
            {
                int round = t.Round; var mine = t.Mine;
                foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;      // play the match, or the round without the human
                if (mine != null)
                {
                    string who = $"Cup round {round + 1}";
                    foreach (var f in KickOffTo(who)) yield return f;
                    var d = _flow.Match; var db = ClubMatch.Db;
                    Check(who + ": the drawn match", d.Sim.ExtraTime && d.Sim.Teams.HomeClubKey == db.Find(mine.Home).NameKey && d.Sim.Teams.AwayClubKey == db.Find(mine.Away).NameKey
                          && (new MatchDirectorState(d).Human == TeamSide.Home) == (mine.Home == t.Human), $"{mine.Home} {mine.Away}");
                    if (!left)
                    {
                        left = true;
                        foreach (var f in PauseWith(Dev.Keyboard)) yield return f;
                        foreach (var f in Click<UiButton>("pause.leave")) yield return f;
                        foreach (var f in Click<UiButton>("pause.leave")) yield return f;
                        foreach (var f in AtCup("Cup: leaving a match")) yield return f;
                        Check("Cup: the match left is still to be played", t.Mine == mine && !mine.Played);
                        continue;
                    }
                    foreach (var f in Until(() => _flow.Match.Sim.PlayedExtraTime || _flow.At == GameFlow.Stage.Results, 120f, 8)) yield return f;
                    if (_flow.At == GameFlow.Stage.Playing) { for (int i = 0; i < 20; i++) yield return 4; ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "play_extra_time.png")); yield return 1; yield return 1; }
                    foreach (var f in Until(() => _flow.Match.Sim.Period == Period.Shootout && _flow.Match.Sim.KickStage == KickStage.Flight || _flow.At == GameFlow.Stage.Results, 120f, 8)) yield return f;
                    if (_flow.At == GameFlow.Stage.Playing) { ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "play_cup_shootout.png")); yield return 0; yield return 0; }
                    foreach (var f in ToFullTime(who)) yield return f;
                    var s = _flow.LastResult.Score; var sim = _flow.Match.Sim;
                    Check(who + ": the score counts", mine.Played && mine.Score.Home == sim.HomeGoals && mine.Score.Away == sim.AwayGoals && mine.Winner != null && s.ExtraTime == sim.PlayedExtraTime && s.Shootout == (s.Home == s.Away)
                          && (sim.Penalties != null) == s.Shootout && (!s.Shootout || s.HomePenalties == sim.Penalties.Goals(TeamSide.Home) && s.AwayPenalties == sim.Penalties.Goals(TeamSide.Away)),
                          $"{s.Home}-{s.Away}{(s.ExtraTime ? " after extra time" : "")}{(s.Shootout ? $", penalties {s.HomePenalties}-{s.AwayPenalties}" : "")}");
                    File.Copy(_flow.LastResult.RecordingPath, Path.Combine(_dir, "cup.hadafreplay"), true);
                    foreach (var f in Wait(0.3f)) yield return f;
                    ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"cup_result_{round + 1}.png")); yield return 1; yield return 1;
                    foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
                    foreach (var f in AtCup(who)) yield return f;
                }
                if (_flow.Cup.Busy && round == 0) { ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "cup_busy.png")); yield return 1; yield return 1; }
                foreach (var f in Until(() => !_flow.Cup.Busy, 90f)) yield return f;
                for (int i = 0; i < 4; i++) yield return 1;
                Check($"Cup: round {round + 1} is complete", t.Round == round + 1, $"round {t.Round}");
            }
            Check("Cup: there is a champion", t.Over && t.Champion != null, t.Champion);
            foreach (var f in Inspect("cup_over")) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            Check("Cup: back to the main menu", _menu.Current is MainMenuScreen);

            // The other matches of a full group round, played for real while the screen stays live.
            var set = new MatchRequest(); const string us = "azmira_sporting";
            CompetitionRun Draw(TournamentFormat form, int n, ulong seed) => new CompetitionRun(new Tournament(form, CompetitionRun.Entry(us, n, seed), us, seed), set);
            var big = Draw(TournamentFormat.GroupsThenCup, 16, 5);
            var rng = new Hadaf.Sim.DetRng(9);
            void Score(Fixture f)
            {
                var s = new MatchScore { Home = rng.Range(0, 4), Away = rng.Range(0, 4) };
                if (f.Knockout && s.Home == s.Away) { s.ExtraTime = true; s.HomePenalties = 4 + rng.Range(0, 2) * 2; s.AwayPenalties = 5; }
                big.C.Record(f, s);
            }
            Score(big.C.Mine);
            big.PlayRound();
            float t0 = Time.realtimeSinceStartup, worst = 0f; int frames = 0;
            while ((!big.Poll() || big.Busy) && Time.realtimeSinceStartup < t0 + 120f) { yield return 1; frames++; if (frames > 2) worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
            float took = Time.realtimeSinceStartup - t0;
            Check("Cup: seven other matches played in the background", big.C.Round == 1, $"{took:0.0} s, {frames / took:0} fps, longest frame {worst * 1000f:0} ms");

            void Open(CompetitionRun r, int tab) { _menu.Show(new MainMenuScreen(_flow)); var s = _flow.ScreenOf(r); _menu.Open(s); if (tab >= 0) s.Show(tab); }
            void Round(CompetitionRun r) { foreach (var f in r.C.InRound(r.C.Round).Where(x => !x.Played).ToList()) Score(f); }
            Round(big);
            Open(big, -1);
            foreach (var f in Inspect("cup_tables")) yield return f;
            yield return 1; yield return 1;
            _menu.Nav.Send(NavCommand.NextTab); yield return 1; yield return 1;
            foreach (var f in Inspect("cup_matches")) yield return f;
            Round(big); Round(big);
            Open(big, -1);
            foreach (var f in Inspect("cup_bracket")) yield return f;
            big = Draw(TournamentFormat.GroupsThenCup, 8, 6);
            for (int i = 0; i < 3; i++) Round(big);
            Open(big, 0);
            foreach (var f in Inspect("cup_tables8")) yield return f;
            big = Draw(TournamentFormat.Cup, 16, 7);
            while (!big.C.Over) Round(big);
            Open(big, -1);
            foreach (var f in Inspect("cup16")) yield return f;
            // ---- league: from the setup through a match simulated for the human to the next round, then the large one
            _menu.Show(new MainMenuScreen(_flow)); yield return 1; yield return 1;
            foreach (var f in Click<UiTile>("menu.league")) yield return f;
            var ls = _menu.Current as LeagueSetupScreen;
            Check("League: the tile opens the setup", ls != null);
            if (ls == null) yield break;
            foreach (var f in Inspect("league_setup")) yield return f;
            for (int i = 0; i < 3; i++) foreach (var f in Press(Dev.Keyboard, Btn.Left)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Down)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Right)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Down)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Right)) yield return f;
            Check("League: size, legs and points change", ls.Clubs == 4 && ls.Twice && ls.WinPoints == 2, $"{ls.Clubs} {ls.Twice} {ls.WinPoints}");
            foreach (var f in Press(Dev.Gamepad, Btn.Pause)) yield return f;          // Start begins it
            Check("League: it starts", _menu.Current is LeagueScreen && _flow.League != null && _flow.League.C.Rounds == 6 && _flow.Cup != null);
            if (_flow.League == null) yield break;
            var lg = _flow.League; var my = lg.C.Mine;
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            foreach (var f in KickOffTo("League")) yield return f;
            Check("League: no extra time", !_flow.Match.Sim.ExtraTime);
            foreach (var f in ToFullTime("League")) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            foreach (var f in Until(() => _flow.At == GameFlow.Stage.Menu && FindFirstObjectByType<MatchDirector>() == null, 20f)) yield return f;
            foreach (var f in Until(() => !lg.Busy, 90f)) yield return f;
            for (int i = 0; i < 4; i++) yield return 1;
            Check("League: back at the league, round 2", _menu.Current is LeagueScreen && my.Played && lg.C.Round == 1 && ((League)lg.C).Table().Sum(r => r.Played) == 4);
            foreach (var f in Press(Dev.Keyboard, Btn.Right)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            Check("League: simulating asks first", _menu.Nav.Depth == 2);
            foreach (var f in Press(Dev.Keyboard, Btn.Right)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            Check("League: the round is being played", lg.Busy);
            foreach (var f in Until(() => !lg.Busy, 90f)) yield return f;
            for (int i = 0; i < 4; i++) yield return 1;
            Check("League: round 3", lg.C.Round == 2, $"round {lg.C.Round}");
            CompetitionRun Season(int n, bool twice) => new CompetitionRun(new League(CompetitionRun.Entry(us, n, 4), us, 4, twice), set);
            big = Season(20, true);
            while (big.C.Round < 11) Round(big);
            Open(big, 0);
            foreach (var f in Inspect("league_table20")) yield return f;
            yield return 1; yield return 1;
            _menu.Nav.Send(NavCommand.NextTab); yield return 1; yield return 1;
            foreach (var f in Inspect("league_matches20")) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Up)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Left)) yield return f;
            foreach (var f in Wait(0.3f)) yield return f;
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "league_round_before.png")); yield return 1; yield return 1;
            big = Season(10, false);
            while (!big.C.Over) Round(big);
            Open(big, -1);
            foreach (var f in Inspect("league_over")) yield return f;

            var shoot = AiMatch();
            shoot.Score = new MatchScore { Home = shoot.Report.Home.Goals, Away = shoot.Report.Home.Goals, ExtraTime = true, HomePenalties = 4, AwayPenalties = 5 };
            while (shoot.Report.Away.Goals < shoot.Report.Home.Goals) shoot.Report.Away.Goals++;
            while (shoot.Report.Home.Goals < shoot.Report.Away.Goals) shoot.Report.Home.Goals++;
            _menu.Show(new ResultsScreen(_flow, shoot));
            foreach (var f in Inspect("results_penalties")) yield return f;
            _menu.Show(new MainMenuScreen(_flow));
            yield return 1; yield return 1;
        }

        IEnumerator<int> Only(IEnumerable<int> part)
        {
            for (int i = 0; i < 5; i++) yield return 1;
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;        // the pad setup
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            foreach (var f in part) yield return f;
        }

        /// The Penalty Shootout mode from its tile to the result: as taker the aim must go where the stick points, as keeper he must dive that way.
        IEnumerable<int> Pens()
        {
            _menu.SetLocale("en"); for (int i = 0; i < 3; i++) yield return 1;
            foreach (var f in Click<UiTile>("menu.penalties")) yield return f;
            Check("Penalties: the tile opens the teams", _menu.Current is TeamSelectScreen);
            foreach (var f in Click<UiButton>("setup.title")) yield return f;
            Check("Penalties: match settings without halves and camera", _menu.Current is MatchSetupScreen && _menu.Root.Query<UiOption>().ToList().Count == 3);
            foreach (var f in Inspect("pens_setup")) yield return f;
            foreach (var f in Click<UiButton>("team.play")) yield return f;
            foreach (var f in Until(() => Playing, 60f)) yield return f;
            Check("Penalties: it starts", Playing && _flow.Match.Sim.ShootoutOnly && _flow.Match.Sim.Period == Period.Shootout);
            if (!Playing) yield break;
            var d = _flow.Match; var s = d.Sim; var side = _flow.Setup.Side;
            var saves = new HashSet<string>(); bool paused = false; int took = 0, kept = 0, badAim = 0, badDive = 0;
            void Shot(string n) => ScreenCapture.CaptureScreenshot(Path.Combine(_dir, n + ".png"));
            while (s.Period == Period.Shootout && s.Penalties.Kicks.Count < 40)
            {
                int kick = s.Penalties.Kicks.Count; bool mine = s.Kicking == side; string who = mine ? "taker" : "keeper";
                bool seen = mine ? took == 0 : kept == 0;
                Check($"Penalties kick {kick + 1}: the human is the {who}", s.ControlledBy(0) == (mine ? s.Taker : s.KickKeeper));
                for (int i = 0; i < 30; i++) yield return 1;
                if (!paused)
                {
                    paused = true;
                    foreach (var f in PauseWith(Dev.Keyboard)) yield return f;
                    foreach (var f in Inspect("pens_pause")) yield return f;
                    foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
                    foreach (var f in Resumed("Penalties")) yield return f;
                }
                var key = kick % 4 < 2 ? Key.D : Key.A; int way = key == Key.D ? -1 : 1;          // the screen's right is -Z
                if (mine)
                {
                    _kbState = kick % 3 == 0 ? new KeyboardState(key, Key.W, Key.Space) : new KeyboardState(key, Key.Space);
                    float until = Time.realtimeSinceStartup + 0.5f;
                    while (Time.realtimeSinceStartup < until) yield return 0;
                    if (seen) { Shot("play_pens_aim"); yield return 0; yield return 0; }
                    _kbState = new KeyboardState(key); yield return 1; yield return 1;
                    took++;
                }
                else kept++;
                int frame = 0;
                while (s.Penalties.Kicks.Count == kick && frame < 1500)
                {
                    if (!mine && s.KickStage == KickStage.Flight) _kbState = new KeyboardState(key);
                    if (s.KickStage > KickStage.Ready)
                    {
                        if (seen && _part == "pens" && s.Tick % 6 == 0) { Shot($"seq_{who}_{s.Tick:00000}"); yield return 0; }
                        if (seen && _part != "pens" && s.Tick == s.StrikeTick + 18) { Shot("play_pens_" + who); yield return 0; }
                    }
                    frame++; yield return 1;
                }
                if (!s.KickScored && s.LastTouchPlayer == s.KickKeeper)
                {
                    string how = s.KeeperHolding >= 0 ? "catch" : "parry";
                    if (saves.Add(how)) foreach (int wait in _part == "pens" ? new[] { 2, 8, 12, 20, 30 } : new[] { 10 }) { for (int k = 0; k < wait; k++) yield return 1; Shot($"play_pens_{how}{(_part == "pens" ? "_" + s.Tick : "")}"); yield return 0; }
                }
                _kbState = new KeyboardState();
                if (mine && s.KickAim.Z * way < 1f) badAim++;
                if (!mine && s.DiveSide != way) badDive++;
                if (seen && _part == "pens") for (int i = 0; i < 8; i++) { for (int k = 0; k < 8; k++) yield return 1; Shot($"seq_{who}_{s.Tick:00000}"); yield return 0; }
                if (kick == 3) { foreach (var l in new[] { "ar", "en" }) { d.Hud.SetLanguage(l); yield return 0; yield return 0; Shot("play_pens_" + l); yield return 0; yield return 0; } }
                foreach (var f in Until(() => s.KickStage != KickStage.Decided, 10f, 4)) yield return f;
            }
            Check("Penalties: every kick goes where the stick points", badAim == 0 && took >= 3, $"{took} kicks, {badAim} wrong");
            Check("Penalties: every dive goes where the stick points", badDive == 0 && kept >= 3, $"{kept} dives, {badDive} wrong");
            foreach (var f in Until(() => _flow.At == GameFlow.Stage.Results, 20f)) yield return f;
            var r = _flow.LastResult;
            Check("Penalties: the result is the shootout's", _flow.At == GameFlow.Stage.Results && r.Request.Shootout && r.Score.Shootout && r.Penalties.Over && r.Report.Home.Shots + r.Report.Away.Shots == 0, $"{r.Score.HomePenalties}-{r.Score.AwayPenalties}");
            File.Copy(r.RecordingPath, Path.Combine(_dir, "pens.hadafreplay"), true);
            foreach (var f in Inspect("pens_result")) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            foreach (var f in AtMenu("Penalties")) yield return f;
            foreach (var f in Wait(0.3f)) yield return f;
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "main_after_pens.png")); yield return 1; yield return 1;
        }

        IEnumerator<int> Scenario()
        {
            for (int i = 0; i < 5; i++) yield return 1;
            // A new generic controller: its setup opens in the menu.
            Check("generic: setup opens for a new controller", _menu.SettingUpPad);
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "pad_setup_en.png")); yield return 1; yield return 1;
            foreach (var s in new[] { Pad(y: -1f), Pad(x: 1f), Pad(button: 3), Pad(button: 4), Pad(button: 2), Pad(button: 1), Pad(z: 1f), Pad(button: 5), Pad(button: 10), Pad(button: 9) })
            {
                _padState = s; for (int i = 0; i < 3; i++) yield return 1;
                _padState = default; for (int i = 0; i < 3; i++) yield return 1;
            }
            Check("generic: setup finished and saved", !_menu.SettingUpPad && _menu.Input.Pad != null && File.Exists(_padFile));
            Check("title is first", _flow.At == GameFlow.Stage.Title);
            foreach (var f in Inspect("title")) yield return f;

            // ---- keyboard: the full loop
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            Check("Keyboard: title to main menu", _flow.At == GameFlow.Stage.Menu);
            var first = _menu.Nav.Focused;
            foreach (var f in Press(Dev.Keyboard, Btn.Right)) yield return f;
            Check("Keyboard: focus moves", _menu.Nav.Focused != null && _menu.Nav.Focused != first);
            foreach (var f in Press(Dev.Keyboard, Btn.Left)) yield return f;
            Check("Keyboard: and back", _menu.Nav.Focused == first);
            foreach (var f in Inspect("main")) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            Check("Keyboard: Esc asks before quitting", _menu.Nav.Depth == 2);
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            Check("Keyboard: Esc again stays in the game", _menu.Nav.Depth == 1 && _flow.At == GameFlow.Stage.Menu);

            // ---- choosing the teams
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            Check("Keyboard: kick-off opens the team screen", _menu.Current is TeamSelectScreen);
            var pick = _flow.Clubs;
            foreach (var f in Press(Dev.Keyboard, Btn.Down)) yield return f;          // from Start, wraps to the first row
            foreach (var f in Press(Dev.Keyboard, Btn.Right)) yield return f;
            Check("Keyboard: right goes to the next home club", pick.Home == ClubMatch.Db.Clubs[2] && pick.Away == ClubMatch.Db.Clubs[1], pick.ToString());
            foreach (var f in Press(Dev.Keyboard, Btn.Down)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Right)) yield return f;
            Check("Keyboard: the home kit changes", pick.HomeKit == 1, pick.ToString());
            foreach (var f in Press(Dev.Keyboard, Btn.Down)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Right)) yield return f;
            Check("Keyboard: the away club changes", pick.Away == ClubMatch.Db.Clubs[3], pick.ToString());
            foreach (var f in Inspect("teams")) yield return f;
            // Every club once on each side, in both languages with large text: the layout must hold every name.
            var clubs = ClubMatch.Db.Clubs; var bad = new List<string>();
            _menu.SetTextScale(1.5f);
            foreach (var locale in new[] { "ar", "en" })
            {
                _menu.SetLocale(locale);
                for (int i = 0; i < clubs.Count; i++)
                {
                    pick.SetHome(clubs[i]); pick.SetAway(clubs[(i + 5) % clubs.Count]);
                    _menu.Redraw();
                    for (int k = 0; k < 12; k++) yield return 1;
                    bad.AddRange(UiAudit.Check(_menu.Root).Select(x => $"{locale} {clubs[i].Id}: {x}"));
                    if (locale == "en") { ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"club_{i:00}.png")); yield return 1; yield return 1; }
                }
            }
            _menu.SetTextScale(1f);
            Check("team screen holds every club", bad.Count == 0, string.Join(" | ", bad));
            pick.SetHome(ClubMatch.Db.Find("azmira_sporting")); pick.SetAway(ClubMatch.Db.Find("montevar_city"));
            string chosen = pick.ToString();
            yield return 1; yield return 1;                                          // a press in the frame of a redraw is ignored
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            Check("Keyboard: back to the main menu", _menu.Current is MainMenuScreen);
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            Check("Keyboard: the choice is kept", pick.ToString() == chosen);
            // ---- match settings: every row one step on (the half length and difficulty from their defaults)
            foreach (var f in Press(Dev.Keyboard, Btn.Up)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            Check("Keyboard: match settings open", _menu.Current is MatchSetupScreen);
            for (int i = 0; i < 5; i++)
            {
                foreach (var f in Press(Dev.Keyboard, Btn.Right)) yield return f;
                foreach (var f in Press(Dev.Keyboard, Btn.Down)) yield return f;
            }
            var set = _flow.Setup;
            Check("Keyboard: every setting changes", set.Side == TeamSide.Away && set.HalfSeconds == 360 && set.Difficulty == 4 && set.Lighting == "evening" && set.Camera == "tele",
                  $"{set.Side} {set.HalfSeconds} s level {set.Difficulty} {set.Lighting} {set.Camera}");
            foreach (var f in Inspect("setup")) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            Check("Keyboard: back to the teams", _menu.Current is TeamSelectScreen);
            foreach (var f in Wait(0.3f)) yield return f;
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "teams_away_en.png")); yield return 1; yield return 1;
            foreach (var f in Press(Dev.Keyboard, Btn.Down)) yield return f;          // from Match settings to Start
            Set(Dev.Keyboard, Btn.Submit); yield return 1; yield return 1;
            Set(Dev.Keyboard, Btn.None);
            Check("loading screen", _menu.Current is LoadingScreen);
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "loading_en.png"));
            foreach (var f in KickOffTo("Keyboard")) yield return f;
            Check("the match has the chosen clubs and kits", _flow.Match.Recording.Teams == chosen && _flow.Match.Sim.Teams.HomeClubKey == pick.Home.NameKey && _flow.Match.Sim.Teams.AwayClubKey == pick.Away.NameKey, _flow.Match.Recording.Teams);
            {
                var d = _flow.Match; var cfg = new MatchDirectorState(d);
                Check("the match has the chosen settings", cfg.Human == TeamSide.Away && d.Recording.Side == TeamSide.Away && d.Recording.Difficulty == 4 && LookSettings.Lighting == "evening" && cfg.Camera == "Tele" && d.Request.HalfSeconds == 360, cfg.ToString());
            }
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "play_en.png")); yield return 1; yield return 1;
            foreach (var f in PauseWith(Dev.Keyboard)) yield return f;
            foreach (var f in Inspect("pause")) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;        // Esc opened it and closes it
            foreach (var f in Resumed("Keyboard (Esc)")) yield return f;
            foreach (var f in PauseWith(Dev.Keyboard)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            foreach (var f in Resumed("Keyboard (Enter)")) yield return f;
            foreach (var f in ToFullTime("Keyboard")) yield return f;
            if (_flow.LastResult != null) File.Copy(_flow.LastResult.RecordingPath, Path.Combine(_dir, "first.hadafreplay"), true);
            foreach (var f in Inspect("results")) yield return f;
            // The short matches above may end without a goal: the same screen with a full AI match that has some,
            // then with seven scorers a side, the longest case the layout must hold.
            var busy = AiMatch();
            Check("results fixture has goals for both teams", busy.Report.Home.Goals > 0 && busy.Report.Away.Goals > 0, $"{busy.Report.Home.Goals}-{busy.Report.Away.Goals}");
            _menu.Show(new ResultsScreen(_flow, busy));
            foreach (var f in Inspect("results_goals")) yield return f;
            for (int i = 0; busy.Report.Goals.Count < 14; i++)
                busy.Report.Goals.Add(new MatchReport.Goal(i % 2 == 0 ? TeamSide.Home : TeamSide.Away, (i % 2 == 0 ? 4 : 15) + i / 2, i == 3, 60 + 2 * i));
            _menu.Show(new ResultsScreen(_flow, busy));
            foreach (var f in Inspect("results_many")) yield return f;
            _menu.Show(new PauseScreen(_flow, busy.Teams, busy.Report));
            foreach (var f in Inspect("pause_many")) yield return f;
            _menu.Show(new ResultsScreen(_flow, _flow.LastResult));
            yield return 1; yield return 1;
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            foreach (var f in AtMenu("Keyboard")) yield return f;
            foreach (var f in Inspect("main_after_match")) yield return f;

            // ---- standard gamepad, in Arabic: leave a match half-way
            _menu.SetLocale("ar"); for (int i = 0; i < 3; i++) yield return 1;
            var kept = _flow.LastResult;
            set.Side = TeamSide.Home; set.Lighting = "night"; set.Camera = "dynamic";
            foreach (var f in Press(Dev.Gamepad, Btn.Submit)) yield return f;
            foreach (var f in Press(Dev.Gamepad, Btn.Down)) yield return f;
            foreach (var f in Press(Dev.Gamepad, Btn.Left)) yield return f;           // mirrored: left is forward
            Check("Gamepad: left goes forward in Arabic", pick.Home == clubs[9], pick.ToString());
            foreach (var f in Press(Dev.Gamepad, Btn.Pause)) yield return f;          // Start begins the match from any row
            foreach (var f in KickOffTo("Gamepad")) yield return f;
            Check("Gamepad: home side, night, dynamic camera", new MatchDirectorState(_flow.Match).Human == TeamSide.Home && LookSettings.Lighting == "night" && new MatchDirectorState(_flow.Match).Camera == "Dynamic");
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "play_night_ar.png")); yield return 1; yield return 1;
            Check("Gamepad: hints follow the device", _menu.Input.Kind == InputKind.Pad);
            Check("Gamepad: the match is in the menu's language", _flow.Match.Hud.Locale == "ar");
            foreach (var f in PauseWith(Dev.Gamepad)) yield return f;
            foreach (var f in Press(Dev.Gamepad, Btn.Pause)) yield return f;          // Start closes it too
            foreach (var f in Resumed("Gamepad (Start)")) yield return f;
            foreach (var f in PauseWith(Dev.Gamepad)) yield return f;
            foreach (var f in Press(Dev.Gamepad, Btn.Up)) yield return f;             // wraps to the last item: leave
            foreach (var f in Press(Dev.Gamepad, Btn.Submit)) yield return f;
            Check("Gamepad: leaving asks first", _menu.Nav.Depth == 2 && _flow.At == GameFlow.Stage.Paused);
            foreach (var f in Wait(0.3f)) yield return f;
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "pause_leave_ar.png")); yield return 1; yield return 1;
            foreach (var f in Press(Dev.Gamepad, Btn.Left)) yield return f;           // mirrored: "yes" is on the left
            foreach (var f in Press(Dev.Gamepad, Btn.Submit)) yield return f;
            foreach (var f in AtMenu("Gamepad")) yield return f;
            Check("Gamepad: an abandoned match gives no result", _flow.LastResult == kept);

            // ---- generic controller: restart, then finish
            _menu.SetLocale("en"); for (int i = 0; i < 3; i++) yield return 1;
            foreach (var f in Press(Dev.Generic, Btn.Submit)) yield return f;
            foreach (var f in Press(Dev.Generic, Btn.Submit)) yield return f;
            foreach (var f in KickOffTo("Generic")) yield return f;
            foreach (var f in PauseWith(Dev.Generic)) yield return f;
            foreach (var f in Press(Dev.Generic, Btn.Submit)) yield return f;
            foreach (var f in Resumed("Generic")) yield return f;
            foreach (var f in PauseWith(Dev.Generic)) yield return f;
            ulong seed = _flow.Match.Seed;
            foreach (var f in Press(Dev.Generic, Btn.Down)) yield return f;
            foreach (var f in Press(Dev.Generic, Btn.Submit)) yield return f;
            foreach (var f in Press(Dev.Generic, Btn.Right)) yield return f;
            foreach (var f in Press(Dev.Generic, Btn.Submit)) yield return f;
            foreach (var f in KickOffTo("Generic restart")) yield return f;
            Check("Generic: restart is a new match", _flow.Match && _flow.Match.Seed != seed);
            foreach (var f in ToFullTime("Generic")) yield return f;
            foreach (var f in Press(Dev.Generic, Btn.Cancel)) yield return f;
            foreach (var f in AtMenu("Generic")) yield return f;

            // ---- mouse
            foreach (var f in Click<UiButton>("settings.language.toggle")) yield return f;
            Check("Mouse: language button", _menu.Locale == "ar");
            foreach (var f in Click<UiTile>("menu.kickoff")) yield return f;
            int kit = pick.HomeKit;
            foreach (var f in Click<UiOption>("team.home_kit")) yield return f;
            Check("Mouse: a click changes the kit", pick.HomeKit == (kit + 1) % 3, pick.ToString());
            foreach (var f in Click<UiButton>("team.play")) yield return f;
            foreach (var f in KickOffTo("Mouse")) yield return f;
            foreach (var f in PauseWith(Dev.Keyboard)) yield return f;
            foreach (var f in Click<UiButton>("pause.resume")) yield return f;
            foreach (var f in Resumed("Mouse")) yield return f;
            foreach (var f in PauseWith(Dev.Keyboard)) yield return f;
            foreach (var f in Click<UiButton>("pause.leave")) yield return f;
            Check("Mouse: leaving asks first", _menu.Nav.Depth == 2);
            foreach (var f in Click<UiButton>("pause.leave")) yield return f;         // the dialog's own button (the last one drawn)
            foreach (var f in AtMenu("Mouse")) yield return f;

            foreach (var f in Pens()) yield return f;
            foreach (var f in Training()) yield return f;
            foreach (var f in Cup()) yield return f;

            long a = _memory.Count > 1 ? _memory[1] : 0, b = _memory.Count > 0 ? _memory[_memory.Count - 1] : 0;
            Check("memory does not grow from match to match", b <= a * 1.1f, string.Join(", ", _memory) + " MB at each kick-off");
        }

        /// What the running match really uses, read from the simulation and the camera, not from the request.
        readonly struct MatchDirectorState
        {
            public readonly TeamSide? Human; public readonly string Camera;
            public MatchDirectorState(MatchDirector d)
            {
                int c = d.Sim.ControlledBy(0);
                Human = c < 0 ? (TeamSide?)null : d.Sim.Players[c].Side;
                Camera = d.BroadcastCamera.Mode.ToString();
            }
            public override string ToString() => $"human {Human}, camera {Camera}, lighting {LookSettings.Lighting}";
        }

        void Finish()
        {
            _log.AppendLine($"size={Screen.width}x{Screen.height}");
            _log.AppendLine(_fails == 0 ? "RESULT PASS" : $"RESULT FAIL ({_fails})");
            File.WriteAllText(Path.Combine(_dir, "report.txt"), _log.ToString());
            if (File.Exists(_padFile)) File.Delete(_padFile);
            Application.Quit(_fails == 0 ? 0 : 5);
        }
    }
}
