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
using Hadaf.Localisation;
using Hadaf.Persistence;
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
            _script = _part == "pens" ? Only(Pens()) : _part == "training" ? Only(Training()) : _part == "settings" ? Only(SettingsPart()) : _part == "restart" ? Only(RestartPart()) : _part == "menus" ? Only(MenuSpeed()) : _part == "credits" ? Only(Credits()) : _part == "saves" ? Only(SavesPart()) : _part == "saves2" ? Only(SavesSecond()) : _part == "saves3" ? Only(SavesThird()) : Scenario();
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

        // ---- settings

        /// Puts the focus on the row or tab with this name, as the mouse would.
        IEnumerable<int> Over(string key)
        {
            string text = _menu.Context().Loc.Get(key);
            var c = _menu.Root.Query<UiControl>().Where(x => x.Query<Label>().ToList().Any(l => l.text == text)).Last();
            Check("row " + key, c != null); if (c == null) yield break;
            using (var e = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = c.worldBound.center })) _menu.Root.panel.visualTree.SendEvent(e);
            yield return 1; yield return 1;
        }

        IEnumerable<int> Adjust(string key, Btn way, int times = 1)
        {
            foreach (var f in Over(key)) yield return f;
            for (int i = 0; i < times; i++) foreach (var f in Press(Dev.Keyboard, way)) yield return f;
        }

        IEnumerable<int> Hold(KeyboardState s, int frames = 3)
        {
            _kbState = s; for (int i = 0; i < frames; i++) yield return 1;
            _kbState = new KeyboardState(); for (int i = 0; i < 3; i++) yield return 1;
        }

        IEnumerable<int> Hold(GamepadState s, int frames = 3)
        {
            _gpState = s; for (int i = 0; i < frames; i++) yield return 1;
            _gpState = new GamepadState(); for (int i = 0; i < 3; i++) yield return 1;
        }

        /// Opens a row of the controls page on the keyboard and answers with a press.
        IEnumerable<int> Rebind(string key, KeyboardState? kb, GamepadState? gp, string picture = null)
        {
            foreach (var f in Over(key)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            Check(key + ": it waits for a press", _menu.Choosing);
            if (picture != null) { ScreenCapture.CaptureScreenshot(Path.Combine(_dir, picture + ".png")); yield return 1; yield return 1; yield return 1; }
            if (kb.HasValue) foreach (var f in Hold(kb.Value)) yield return f;
            if (gp.HasValue) foreach (var f in Hold(gp.Value)) yield return f;
            Check(key + ": and takes it", !_menu.Choosing);
        }

        bool Did(ActionButtons b, int fromCommand) => _flow.Match.Recording.Commands.Skip(fromCommand).Any(c => (c.Held & b) != 0);
        int Commands => _flow.Match.Recording.Commands.Count;

        /// Changes every page through the screen itself, uses the new controls in a match, and leaves the settings for the second start.
        IEnumerable<int> SettingsPart()
        {
            _menu.SetLocale("en"); for (int i = 0; i < 3; i++) yield return 1;
            var d = GameOptions.Data;
            Check("Settings: the test has its own file", GameOptions.FilePath.StartsWith(_dir, StringComparison.Ordinal) && !File.Exists(GameOptions.FilePath), Path.GetFileName(GameOptions.FilePath));
            foreach (var f in Click<UiTile>("menu.settings")) yield return f;
            var screen = _menu.Current as SettingsScreen;
            Check("Settings: the tile opens them", screen != null); if (screen == null) yield break;
            for (int p = 0; p < SettingsScreen.Pages.Length; p++)
            {
                foreach (var f in Click<UiTab>("settings.tab." + SettingsScreen.Pages[p])) yield return f;
                Check("Settings: the tab opens " + SettingsScreen.Pages[p], screen.Page == p);
                foreach (var f in Inspect("settings_" + SettingsScreen.Pages[p])) yield return f;
            }
            foreach (var f in Hold(new GamepadState().WithButton(GamepadButton.LeftShoulder))) yield return f;
            Check("Settings: the shoulder button steps through the pages", screen.Page == SettingsScreen.Pages.Length - 2);
            foreach (var f in Click<UiTab>("settings.tab.graphics")) yield return f;

            // graphics
            foreach (var f in Adjust("settings.preset", Btn.Left)) yield return f;
            Check("Graphics: the low preset brings its render scale", d.Quality == "low" && d.RenderScale == 75, $"{d.Quality} {d.RenderScale}");
            foreach (var f in Adjust("settings.render_scale", Btn.Left)) yield return f;
            Check("Graphics: the render scale on its own", d.Quality == "low" && d.RenderScale == 60, $"{d.Quality} {d.RenderScale}");
            // audio
            foreach (var f in Click<UiTab>("settings.tab.audio")) yield return f;
            foreach (var f in Adjust("settings.volume.master", Btn.Left, 4)) yield return f;
            foreach (var f in Adjust("settings.volume.crowd", Btn.Left, 10)) yield return f;
            foreach (var f in Adjust("settings.volume.effects", Btn.Left, 2)) yield return f;
            Check("Audio: the volumes are in effect", Mathf.Approximately(AudioListener.volume, 0.8f) && Mathf.Approximately(Hadaf.Audio.MatchAudio.CrowdVolume, 0.5f) && Mathf.Approximately(Hadaf.Audio.MatchAudio.EffectsVolume, 0.9f),
                  $"{AudioListener.volume} {Hadaf.Audio.MatchAudio.CrowdVolume} {Hadaf.Audio.MatchAudio.EffectsVolume}");
            // keyboard
            foreach (var f in Click<UiTab>("settings.tab.keyboard")) yield return f;
            foreach (var f in Rebind("settings.key.pass", new KeyboardState(Key.P), null, "settings_keyboard_waiting")) yield return f;
            Check("Keyboard: pass is P", d.Keys["pass"] == "P");
            foreach (var f in Rebind("settings.key.lob", new KeyboardState(Key.L), null)) yield return f;
            Check("Keyboard: a key in use changes places", d.Keys["lob"] == "L" && d.Keys["through"] == "K");
            foreach (var f in Rebind("settings.key.shoot", new KeyboardState(Key.Escape), null)) yield return f;
            Check("Keyboard: Esc keeps the old key and the screen", d.Keys["shoot"] == "Space" && _menu.Current == screen);
            foreach (var f in Over("settings.key.tackle")) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Submit)) yield return f;
            foreach (var f in Hold(new KeyboardState(Key.F5))) yield return f;
            Check("Keyboard: a reserved key is not taken", _menu.Choosing && d.Keys["tackle"] == "H");
            foreach (var f in Until(() => !_menu.Choosing, 8f)) yield return f;
            Check("Keyboard: it gives up after five seconds", !_menu.Choosing && d.Keys["tackle"] == "H");
            foreach (var f in Inspect("settings_keyboard_changed")) yield return f;
            // controller
            foreach (var f in Click<UiTab>("settings.tab.controller")) yield return f;
            foreach (var f in Rebind("settings.pad.swap", null, new GamepadState().WithButton(GamepadButton.RightShoulder))) yield return f;
            foreach (var f in Rebind("settings.pad.pause", null, new GamepadState().WithButton(GamepadButton.Select))) yield return f;
            foreach (var f in Rebind("settings.pad.pass", null, new GamepadState().WithButton(GamepadButton.East))) yield return f;
            Check("Controller: the new buttons", d.Pad["swap"] == "RightShoulder" && d.Pad["pause"] == "Select" && d.Pad["pass"] == "East" && d.Pad["lob"] == "South" && _menu.Current == screen);
            foreach (var f in Inspect("settings_controller_changed")) yield return f;
            // accessibility
            foreach (var f in Click<UiTab>("settings.tab.access")) yield return f;
            foreach (var f in Adjust("settings.text", Btn.Right, 3)) yield return f;
            Check("Accessibility: text at 150 %", d.TextPercent == 150 && Mathf.Approximately(_menu.TextScale, 1.5f));
            foreach (var f in Adjust("settings.colour_blind", Btn.Right)) yield return f;
            Check("Accessibility: the palette changes", d.ColourBlind && _menu.Context().Colours == UiPalette.ColourBlind);
            foreach (var f in Adjust("settings.reduce_motion", Btn.Right)) yield return f;
            Check("Accessibility: reduce motion", d.ReduceMotion && _menu.Context().ReduceMotion);
            foreach (var f in Adjust("settings.sprint_mode", Btn.Right)) yield return f;
            foreach (var f in Adjust("settings.shot_mode", Btn.Right)) yield return f;
            Check("Accessibility: press instead of hold", InputBinds.SprintToggle && InputBinds.ShotToggle);
            foreach (var f in Wait(0.3f)) yield return f;
            var faults = UiAudit.Check(_menu.Root); Check("layout settings_access_changed", faults.Count == 0, string.Join(" | ", faults));
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "settings_access_changed.png")); yield return 1; yield return 1; yield return 1;
            // language
            foreach (var f in Click<UiTab>("settings.tab.language")) yield return f;
            foreach (var f in Adjust("settings.language", Btn.Right)) yield return f;
            Check("Language: the screen is Arabic at once", _menu.Locale == "ar" && d.Language == "ar");
            foreach (var f in Adjust("settings.numerals", Btn.Left)) yield return f;        // left is onward in Arabic
            Check("Language: Western digits", d.Digits == "western" && _menu.Context().Loc.Numerals == Numerals.Western);
            foreach (var f in Wait(0.6f)) yield return f;
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "settings_language_changed.png")); yield return 1; yield return 1; yield return 1;
            Check("Settings: saved by themselves", File.Exists(GameOptions.FilePath) && GameSettings.Load(GameOptions.FilePath, out var err).ToJson() == d.ToJson() && err == null);

            // ---- a match with them
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            Check("Settings: Esc goes back", _menu.Current is MainMenuScreen);
            _flow.StartMatch(new MatchRequest());
            foreach (var f in Until(() => Playing, 60f)) yield return f;
            var m = _flow.Match; Check("Match: it starts", Playing); if (!Playing) yield break;
            for (int i = 0; i < 5; i++) yield return 1;
            if (m.Setup != null) foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            Check("Match: the picture settings are in effect", Mathf.Approximately(Hadaf.Presentation.LookSettings.RenderScaleNow, 0.6f) && Hadaf.Presentation.LookSettings.Quality == "low", $"{Hadaf.Presentation.LookSettings.Quality} {Hadaf.Presentation.LookSettings.RenderScaleNow}");
            for (int i = 0; i < 20; i++) yield return 1;
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "hud_changed_ar.png")); yield return 0; yield return 0; yield return 0;
            m.Hud.SetLanguage("en"); yield return 0; yield return 0;
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "hud_changed_en.png")); yield return 0; yield return 0; yield return 0;
            int n = Commands; foreach (var f in Hold(new KeyboardState(Key.J))) yield return f;
            Check("Keyboard: the old key does nothing", !Did(~ActionButtons.None, n));
            n = Commands; foreach (var f in Hold(new KeyboardState(Key.P))) yield return f;
            Check("Keyboard: the new key passes", Did(ActionButtons.Pass, n) && !Did(~ActionButtons.Pass, n));
            _gp.MakeCurrent();
            n = Commands; foreach (var f in Hold(new GamepadState().WithButton(GamepadButton.LeftShoulder))) yield return f;
            Check("Gamepad: the old button does nothing", !Did(~ActionButtons.None, n));
            n = Commands; foreach (var f in Hold(new GamepadState().WithButton(GamepadButton.RightShoulder))) yield return f;
            Check("Gamepad: the new button switches player", Did(ActionButtons.Switch, n) && !Did(~ActionButtons.Switch, n));
            // one press starts the sprint, another ends it
            _kbState = new KeyboardState(Key.D); yield return 1; yield return 1;
            _kbState = new KeyboardState(Key.D, Key.LeftShift); yield return 1; yield return 1;
            _kbState = new KeyboardState(Key.D); yield return 1; yield return 1;
            n = Commands; for (int i = 0; i < 10; i++) yield return 1;
            Check("Sprint: it lasts after the press", m.Recording.Commands.Skip(n).Count() > 5 && m.Recording.Commands.Skip(n).All(c => (c.Held & ActionButtons.Sprint) != 0));
            _kbState = new KeyboardState(Key.D, Key.LeftShift); yield return 1; yield return 1;
            _kbState = new KeyboardState(Key.D); yield return 1; yield return 1;
            n = Commands; for (int i = 0; i < 10; i++) yield return 1;
            Check("Sprint: the next press ends it", !Did(ActionButtons.Sprint, n));
            _kbState = new KeyboardState();
            // a shot in two presses
            foreach (var f in Until(() => m.Input.Attacking && !m.Sim.BallDead, 60f, 2)) yield return f;
            n = Commands; foreach (var f in Hold(new KeyboardState(Key.Space), 2)) yield return f;
            bool early = Did(ActionButtons.Shoot, n), charging = m.Input.Charge(Time.unscaledTime) >= 0f;
            foreach (var f in Hold(new KeyboardState(Key.Space), 2)) yield return f;
            Check("Shot: the first press starts the power, the second shoots", !early && charging && Did(ActionButtons.Shoot, n), $"early {early}, charging {charging}");

            // ---- from the pause menu
            _menu.SetLocale("en");
            n = m.Sim.Tick; foreach (var f in Hold(new GamepadState().WithButton(GamepadButton.Start))) yield return f;
            Check("Gamepad: the old pause button does nothing", Playing);
            foreach (var f in Hold(new GamepadState().WithButton(GamepadButton.Select))) yield return f;
            Check("Gamepad: the new one pauses", _flow.At == GameFlow.Stage.Paused && _menu.Current is PauseScreen);
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "pause_changed.png")); yield return 1; yield return 1; yield return 1;
            foreach (var f in Click<UiButton>("menu.settings")) yield return f;
            Check("Pause: the settings open over the match", _menu.Current is SettingsScreen s2 && s2.OverMatch);
            foreach (var f in Adjust("settings.preset", Btn.Right, 2)) yield return f;
            Check("Pause: the picture changes at once", Hadaf.Presentation.LookSettings.Quality == "high" && Mathf.Approximately(Hadaf.Presentation.LookSettings.RenderScaleNow, 1f), $"{Hadaf.Presentation.LookSettings.Quality} {Hadaf.Presentation.LookSettings.RenderScaleNow}");
            foreach (var f in Inspect("settings_over_match")) yield return f;
            foreach (var f in Click<UiTab>("settings.tab.keyboard")) yield return f;
            foreach (var f in Rebind("settings.key.pass", new KeyboardState(Key.Digit1), null)) yield return f;
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            Check("Pause: Esc goes back to the pause menu", _menu.Current is PauseScreen && _flow.At == GameFlow.Stage.Paused);
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            foreach (var f in Resumed("Settings")) yield return f;
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "hud_rebound.png")); yield return 0; yield return 0; yield return 0;
            n = Commands; foreach (var f in Hold(new KeyboardState(Key.Digit1))) yield return f;
            Check("Keyboard: a key chosen in the pause menu works at once", Did(ActionButtons.Pass, n));
            foreach (var f in PauseWith(Dev.Keyboard)) yield return f;
            _flow.QuitToMenu();
            foreach (var f in Until(() => _flow.At == GameFlow.Stage.Menu && FindFirstObjectByType<MatchDirector>() == null, 20f)) yield return f;
            for (int i = 0; i < 5; i++) yield return 1;

            // ---- reset one page, then a window of its own for the second start
            foreach (var f in Click<UiTile>("menu.settings")) yield return f;
            foreach (var f in Click<UiTab>("settings.tab.audio")) yield return f;
            foreach (var f in Click<UiButton>("settings.reset")) yield return f;
            Check("Reset: it asks first", _menu.Nav.Depth == 2 && d.Master == 80);
            foreach (var f in Click<UiButton>("ui.reset")) yield return f;
            Check("Reset: this page only", _menu.Nav.Depth == 1 && d.Master == 100 && d.Crowd == 100 && d.Effects == 100 && d.TextPercent == 150 && d.Keys["pass"] == "Digit1", $"{d.Master} {d.TextPercent} {d.Keys["pass"]}");
            foreach (var f in Adjust("settings.volume.crowd", Btn.Left, 6)) yield return f;
            d.Width = 1280; d.Height = 720; d.Windowed = true; d.Language = "ar"; GameOptions.DisplayChanged();
            foreach (var f in Wait(1.5f)) yield return f;
            Check("Window: the chosen size", Screen.width == 1280 && Screen.height == 720 && !Screen.fullScreen, $"{Screen.width}x{Screen.height} {Screen.fullScreenMode}");
            File.WriteAllText(Path.Combine(_dir, "expected.json"), d.ToJson());
        }

        /// The second start, without any flag for language or size: everything must be as it was left.
        IEnumerable<int> RestartPart()
        {
            var d = GameOptions.Data;
            foreach (var f in Wait(1.5f)) yield return f;
            Check("Restart: every setting is back", d.ToJson() == File.ReadAllText(Path.Combine(_dir, "expected.json")), d.ToJson());
            Check("Restart: the language", _menu.Locale == "ar");
            Check("Restart: the text and the palette", Mathf.Approximately(_menu.TextScale, 1.5f) && _menu.Context().Colours == UiPalette.ColourBlind && _menu.Context().ReduceMotion);
            Check("Restart: the volumes", Mathf.Approximately(AudioListener.volume, 1f) && Mathf.Approximately(Hadaf.Audio.MatchAudio.CrowdVolume, 0.7f));
            Check("Restart: the controls", InputBinds.Keys["pass"] == Key.Digit1 && InputBinds.Keys["lob"] == Key.L && InputBinds.Pad["swap"] == GamepadButton.RightShoulder && InputBinds.SprintToggle && InputBinds.ShotToggle);
            Check("Restart: the window", Screen.width == 1280 && Screen.height == 720 && !Screen.fullScreen, $"{Screen.width}x{Screen.height} {Screen.fullScreenMode}");
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "restart_main.png")); yield return 1; yield return 1; yield return 1;
        }

        // ---- saves: three starts of the game (run-shell.ps1 -Part saves)

        string Expected(string name) => File.ReadAllText(Path.Combine(_dir, name));
        void Expect(string name, string text) => File.WriteAllText(Path.Combine(_dir, name), text);
        static string SavedBody(string file, Hadaf.Persistence.SaveFormat format) => format.Load(file).Body;

        /// First start: one round of a cup simulated, one league match played to the end and the game closed while the others
        /// of the round are still being worked out, and a drill.
        IEnumerable<int> SavesPart()
        {
            _menu.SetLocale("en"); for (int i = 0; i < 3; i++) yield return 1;
            const string us = "azmira_sporting";
            Check("Saves: nothing is there at first", _flow.Cup == null && _flow.League == null && !File.Exists(GameSaves.FileOf(GameSaves.Cup)));

            foreach (var f in Click<UiTile>("menu.training")) yield return f;
            foreach (var f in Click<UiTile>(TrainingText.Name(DrillKind.Passing))) yield return f;
            foreach (var f in Until(() => Playing, 60f)) yield return f;
            var d = _flow.Match.Drill;
            for (int i = 0; i < 5; i++) yield return 1;
            if (_flow.Match.Setup != null) foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            _gp.MakeCurrent();
            while (!d.Over && _flow.At == GameFlow.Stage.Playing) { _gpState = TrainingPad(d); yield return 1; }
            _gpState = new GamepadState();
            foreach (var f in Until(() => _flow.At == GameFlow.Stage.Results, 20f)) yield return f;
            Check("Saves: a drill's score is saved at its end", d.Score > 0 && SavedBody(GameSaves.FileOf(GameSaves.Training), Hadaf.Persistence.TrainingSave.Format) == $"{{\"Passing:3\":{d.Score}}}", d.Score.ToString());
            _flow.QuitToMenu();
            foreach (var f in Until(() => _flow.At == GameFlow.Stage.Menu && FindFirstObjectByType<MatchDirector>() == null, 20f)) yield return f;
            for (int i = 0; i < 5; i++) yield return 1;

            var set = new MatchRequest { HalfSeconds = 120, Difficulty = 4, Lighting = "evening", Camera = "tele" };
            _flow.StartCompetition(new CompetitionRun(new Tournament(TournamentFormat.Cup, CompetitionRun.Entry(us, 8, 5), us, 5), set));
            string cupFile = GameSaves.FileOf(GameSaves.Cup), leagueFile = GameSaves.FileOf(GameSaves.League);
            Check("Saves: the draw is saved at once", SavedBody(cupFile, Hadaf.Persistence.CompetitionSave.Format) == GameSaves.Json(_flow.Cup));
            _flow.Cup.PlayRound();
            foreach (var f in Until(() => !_flow.Cup.Busy, 90f)) yield return f;
            Check("Saves: and the round when it is over", _flow.Cup.C.Round == 1 && SavedBody(cupFile, Hadaf.Persistence.CompetitionSave.Format) == GameSaves.Json(_flow.Cup), $"round {_flow.Cup.C.Round}");

            _flow.StartCompetition(new CompetitionRun(new League(CompetitionRun.Entry(us, 12, 6), us, 6), set));
            var mine = _flow.League.C.Mine;
            _flow.StartMatch(_flow.League.Next());
            foreach (var f in KickOffTo("Saves: league match")) yield return f;
            if (_flow.Match.Setup != null) foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;      // the generic test pad, not set up in this part
            foreach (var f in ToFullTime("Saves: league match")) yield return f;
            Expect("cup1.json", GameSaves.Json(_flow.Cup)); Expect("training.txt", d.Score.ToString());
            string body = SavedBody(leagueFile, Hadaf.Persistence.CompetitionSave.Format);
            var read = Hadaf.Persistence.CompetitionSave.FromJson(body, _ => true).Contest;
            Check("Saves: the player's match is saved before the others of its round are done", mine.Played && _flow.League.Busy && read.Fixtures.Count(x => x.Played) == 1 && read.Fixtures.Single(x => x.Played).Has(us));
            Expect("league1.json", body);
        }

        /// Second start: everything as it was left; the tournament goes on from there.
        IEnumerable<int> SavesSecond()
        {
            for (int i = 0; i < 5; i++) yield return 1;
            Check("Saves 2: the tournament is back", _flow.Cup != null && GameSaves.Json(_flow.Cup) == Expected("cup1.json"));
            Check("Saves 2: the league is back, with the round half played", _flow.League != null && GameSaves.Json(_flow.League) == Expected("league1.json") && _flow.League.C.Mine == null && _flow.League.C.Others.Count == 5);
            Check("Saves 2: the training score is back", _flow.BestAt(DrillKind.Passing, 3).ToString() == Expected("training.txt"));
            if (_flow.Cup == null || _flow.League == null) yield break;
            foreach (var f in Inspect("saves_main")) yield return f;
            foreach (var f in Click<UiTile>("menu.league")) yield return f;
            Check("Saves 2: the league's tile goes on with it", _menu.Current is LeagueScreen);
            foreach (var f in Click<UiButton>("cup.play_round")) yield return f;
            foreach (var f in Until(() => !_flow.League.Busy, 90f)) yield return f;
            for (int i = 0; i < 4; i++) yield return 1;
            Check("Saves 2: the rest of the round can be played", _flow.League.C.Round == 1 && _flow.League.C.Mine != null);
            var rq = _flow.League.Next();
            Check("Saves 2: its matches are played as they were set", rq.HalfSeconds == 120 && rq.Difficulty == 4 && rq.Lighting == "evening" && rq.Camera == "tele", $"{rq.HalfSeconds} s level {rq.Difficulty} {rq.Lighting} {rq.Camera}");
            foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;
            foreach (var f in Click<UiTile>("menu.tournament")) yield return f;
            Check("Saves 2: the tournament's tile goes on with it", _menu.Current is TournamentScreen);
            _flow.Cup.PlayRound();
            foreach (var f in Until(() => !_flow.Cup.Busy, 90f)) yield return f;
            Check("Saves 2: the next round is saved", _flow.Cup.C.Round == 2 && SavedBody(GameSaves.FileOf(GameSaves.Cup), Hadaf.Persistence.CompetitionSave.Format) == GameSaves.Json(_flow.Cup));
        }

        /// Third start: the script cut the tournament's file short and spoilt both files of the league.
        IEnumerable<int> SavesThird()
        {
            for (int i = 0; i < 5; i++) yield return 1;
            Check("Saves 3: the tournament is the save before", _flow.Cup != null && GameSaves.Json(_flow.Cup) == Expected("cup1.json"));
            Check("Saves 3: the league could not be read", _flow.League == null);
            Check("Saves 3: the training score is untouched", _flow.BestAt(DrillKind.Passing, 3).ToString() == Expected("training.txt"));
            var L = _menu.Context().Loc; var shown = _menu.Root.Query<Label>().ToList().Select(l => l.text).ToList();
            Check("Saves 3: the main menu says both", shown.Contains(GameSaves.Text(L, ("save.restored", GameSaves.Cup))) && shown.Contains(GameSaves.Text(L, ("save.lost", GameSaves.League))));
            foreach (var f in Inspect("saves_notice")) yield return f;
            foreach (var f in Click<UiTile>("menu.league")) yield return f;
            Check("Saves 3: a new league can be started", _menu.Current is LeagueSetupScreen);
        }

        // ---- credits

        IEnumerable<int> Credits()
        {
            _menu.SetLocale("en"); for (int i = 0; i < 3; i++) yield return 1;
            foreach (var f in Click<UiButton>("credits.title")) yield return f;
            Check("Credits: open from the main menu", _menu.Current is CreditsScreen);
            foreach (var f in Inspect("credits")) yield return f;
            var cards = _menu.Root.Query<UiCard>().ToList(); var all = CreditsScreen.All;
            string seen = string.Join("\n", _menu.Root.Query<Label>().ToList().Select(l => l.text));
            Check("Credits: every entry with its author and licence", cards.Count == all.Count + 1 && all.All(e => seen.Contains(e.Title) && seen.Contains(e.Author) && seen.Contains(e.Licence) && seen.Contains(e.Url)), $"{cards.Count} cards");
            bool shown = true;
            for (int i = 0; i < all.Count + 1; i++)
            {
                for (int k = 0; k < 6; k++) yield return 1;
                var view = _menu.Root.Q<ScrollView>(); cards = _menu.Root.Query<UiCard>().ToList();          // built again when the device changes
                Rect c = cards[i].worldBound, v = view.worldBound;
                shown &= _menu.Nav.Focused == cards[i] && c.yMin >= v.yMin - 1f && c.yMax <= v.yMax + 1f;
                if (i < cards.Count - 1) foreach (var f in Press(Dev.Gamepad, Btn.Down)) yield return f;
            }
            Check("Credits: the pad scrolls to every entry", shown);
            foreach (var f in Wait(0.3f)) yield return f;
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "credits_end.png")); yield return 1; yield return 1;
            var files = Directory.Exists(CreditsScreen.NoticesFolder) ? Directory.GetFiles(CreditsScreen.NoticesFolder).Select(Path.GetFileName).ToList() : new List<string>();
            Check("Credits: the licence texts are in the game's folder", files.Count >= 5, string.Join(", ", files));
            foreach (var f in Press(Dev.Gamepad, Btn.Cancel)) yield return f;
            Check("Credits: back to the main menu", _menu.Current is MainMenuScreen);
        }

        // ---- speed of the menus (run-shell.ps1 -Part menus): real time, no frame cap, the focus moving all the while

        IEnumerable<int> MenuSpeed()
        {
            var frames = new List<float>(); var mem = new List<long>();
            // The match is drawn behind the pause menu, so there the budget of the match counts (Performance Budget 2).
            IEnumerable<int> Measure(string name, float lowest = 60f)
            {
                foreach (var f in Wait(1.5f)) yield return f;                        // fonts and shaders of a new screen
                frames.Clear();
                float t0 = Time.realtimeSinceStartup, press = 0f; int n = 0;
                while (Time.realtimeSinceStartup - t0 < 6f)
                {
                    if (Time.realtimeSinceStartup - t0 > press) { press += 0.25f; Set(Dev.Keyboard, n++ % 2 == 0 ? (n % 4 == 1 ? Btn.Down : Btn.Up) : Btn.None); }
                    yield return 1;
                    frames.Add(Time.unscaledDeltaTime * 1000f);
                }
                Set(Dev.Keyboard, Btn.None); yield return 1;
                var s = frames.OrderBy(x => x).ToList(); int tail = Math.Max(1, s.Count / 100);
                float avg = 1000f / s.Average(), low = 1000f / s.Skip(s.Count - tail).Average();
                Check($"Speed {name}: 60 fps on average, {lowest:0} in the slowest 1 %", avg >= 60f && low >= lowest, $"average {avg:0} fps, 1% low {low:0} fps, worst frame {s[s.Count - 1]:0.0} ms");
            }
            long Mb() { GC.Collect(); return UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576; }

            _menu.SetLocale("ar"); _flow.ToMainMenu();
            foreach (var f in Measure("main menu")) yield return f;
            const string us = "azmira_sporting"; var set = new MatchRequest();
            var cup = new CompetitionRun(new Tournament(TournamentFormat.GroupsThenCup, CompetitionRun.Entry(us, 16, 5), us, 5), set);
            var league = new CompetitionRun(new League(CompetitionRun.Entry(us, 20, 6), us, 6), set);
            var screens = new (string name, Func<MenuScreen> make)[]
            {
                ("teams", () => new TeamSelectScreen(_flow)), ("match settings", () => new MatchSetupScreen(_flow)), ("tournament", () => _flow.ScreenOf(cup)), ("league", () => _flow.ScreenOf(league)),
                ("training", () => new TrainingScreen(_flow)), ("settings", () => new SettingsScreen(false)), ("credits", () => new CreditsScreen()),
            };
            foreach (var s in screens)
            {
                _menu.Open(s.make());
                foreach (var f in Measure(s.name)) yield return f;
                _menu.Back();
            }
            cup.PlayRound(); _menu.Open(_flow.ScreenOf(cup));
            foreach (var f in Measure("tournament while a round is played")) yield return f;
            Check("Speed: the round was still being played", cup.Busy);
            foreach (var f in Until(() => { cup.Poll(); return !cup.Busy; }, 120f)) yield return f;
            _menu.Back();

            // Every screen again and again: nothing may be left behind.
            for (int round = 0; round < 60; round++)
            {
                foreach (var s in screens) { _menu.Open(s.make()); yield return 1; yield return 1; _menu.Back(); yield return 1; }
                if (round % 10 == 9) mem.Add(Mb());
            }
            Check("Memory: 420 screens opened and closed", mem[mem.Count - 1] <= mem[0] + 8, string.Join(", ", mem) + " MB every 70");

            var loads = new List<float>(); mem.Clear();
            for (int i = 0; i < 5; i++)
            {
                _flow.StartNext(false);
                foreach (var f in Until(() => Playing, 60f)) yield return f;
                if (!Playing) { Check("Load: the match starts", false); yield break; }
                loads.Add(_flow.LastLoadSeconds);
                for (int k = 0; k < 60; k++) yield return 2;
                if (_flow.Match.Setup != null) foreach (var f in Press(Dev.Keyboard, Btn.Cancel)) yield return f;      // the generic test pad, not set up in this part
                foreach (var f in PauseWith(Dev.Keyboard)) yield return f;
                if (i == 0) foreach (var f in Measure("pause over the match", 50f)) yield return f;
                _flow.QuitToMenu();
                foreach (var f in Until(() => _flow.At == GameFlow.Stage.Menu && FindFirstObjectByType<MatchDirector>() == null, 20f)) yield return f;
                foreach (var f in Wait(1f)) yield return f;
                mem.Add(Mb());
            }
            Check("Load: menu to kick-off in 15 s or less, five times", loads.Max() <= 15f, string.Join(", ", loads.Select(x => x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))) + " s");
            Check("Memory: the same after every match", mem[4] <= mem[1] * 1.05f, string.Join(", ", mem) + " MB in the menu");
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
            _menu.SetTextScale(0f); _menu.SetLocale(before);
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

            foreach (var f in Credits()) yield return f;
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
            File.WriteAllText(Path.Combine(_dir, _part == "restart" || _part == "saves2" || _part == "saves3" ? $"report_{_part}.txt" : "report.txt"), _log.ToString());
            if (File.Exists(_padFile)) File.Delete(_padFile);
            Application.Quit(_fails == 0 ? 0 : 5);
        }
    }
}
