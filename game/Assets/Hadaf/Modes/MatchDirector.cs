using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Text;
using Hadaf.Audio;
using Hadaf.CameraRig;
using Hadaf.InputBridge;
using Hadaf.Platform;
using Hadaf.Presentation;
using Hadaf.Sim;
using Hadaf.Sim.AI;
using Hadaf.Sim.Data;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using Hadaf.Sim.Training;
using Hadaf.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadaf.Modes
{
    /// The playable graybox match (M2 P8): one human (controller 0, Home) against the placeholder team.
    /// Fixed 60 Hz simulation ticks with interpolated rendering; pause and new match; every match is
    /// recorded (seed + one command per tick + the state hash after every tick) and can be replayed.
    /// Command line:
    ///   -seed n           match seed (default: from the clock; always written to the recording)
    ///   -drill kind       a training drill: passing, shooting, dribbling or defending
    ///   -halfseconds n    graybox half length (default from data/config/clocks.json)
    ///   -replay file      play a recording instead of live input
    ///   -verify           with -replay: run as fast as possible, compare the hash at every tick, log, quit
    ///   -teams code       two clubs and their kits, home:away:kit:kit (for example port_selmira:velmora:0:2)
    ///   -record file      where to write the recording (default: persistent data path/replays)
    ///   -shootout         nothing but a penalty shootout
    ///   -lang ar          HUD language
    ///   -camera name      first camera: broadcast, tele, dynamic, endtoend, pro (C / right stick cycles in play)
    ///   -noreplays        no instant goal replays (they are also off in -verify, batch mode and the input-driven tests)
    ///   -audio off        no sound (also off in batch mode); -audiorecord file: write the mix to a WAV (level checks)
    public sealed class MatchDirector : MonoBehaviour
    {
        public MatchView View;
        public BroadcastCamera BroadcastCamera;
        public MatchHud Hud;

        public MatchSimulation Sim { get; private set; }
        public bool Paused { get; private set; }
        /// Ticks to run per rendered frame at most (1 for play; the functional test and verification raise it).
        public int MaxTicksPerFrame = 4;
        /// Called before each simulation tick with the tick about to run (the functional test drives input here).
        public Action<int> BeforeTick;
        /// Set by tests to make the next frame ignore real time and run exactly this many ticks.
        public int ForcedTicks = -1;

        SimConfig _cfg;
        MatchTeams _teams;
        readonly HumanInput _input = new HumanInput();
        CommandLine _cl;
        ulong _seed;
        int _difficulty = 3;                               // AI level 1-5 (-difficulty N; menus come in M5)
        float _acc;
        Replay _record, _replay;
        int _replayMismatches = -1;
        bool _saved;
        string _bannerKey; float _bannerUntil;

        /// The match the menus asked for; null when the player was started straight into a match by a flag.
        /// With a request, pausing, restarting and full time belong to the menus (GameFlow).
        public MatchRequest Request { get; private set; }
        public bool MenuOwned => Request != null;
        /// Set while the human wants the pause menu (MenuOwned only); GameFlow answers with Resume or by leaving.
        public event Action PauseOpened;
        public MatchReport Report { get; private set; }
        public ulong Seed => _seed;
        /// True while a goal replay is running or about to.
        public bool ReplayPending => _rpGoalTick >= 0;
        int _resumeFrame = -1;

        /// Closes the pause menu. The key that closed it is ignored by the match.
        public void Resume() { Paused = false; _resumeFrame = Time.frameCount; _acc = 0f; _input.MuteUntilReleased(); }

        public Replay Recording => _record;
        /// Where the last recording was written (null until saved).
        public string RecordingPath { get; private set; }
        public HumanInput Input => _input;
        /// Instant goal replays (M4). Tests that drive the match frame by frame turn them off.
        public bool InstantReplays = true;
        /// The replay being shown (0: none, 1: first pass, 2: second pass).
        public int ReplayPass => _rpPass;

        /// Generic-controller setup in progress (null when none). Play is paused while it runs.
        public PadSetup Setup { get; private set; }
        /// Tests that drive input themselves turn this off, so a real controller plugged in cannot start a setup.
        public bool WatchPads = true;
        readonly HashSet<int> _seenPads = new HashSet<int>();

        /// New generic controllers: use the saved mapping, or start the setup when there is none.
        void WatchForPads()
        {
            foreach (var d in InputSystem.devices)
            {
                if (!(d is Joystick) || !d.added || !d.enabled || _seenPads.Contains(d.deviceId)) continue;
                _seenPads.Add(d.deviceId);
                var m = PadMapping.Load(d);
                Debug.Log($"HADAF_PAD found '{PadMapping.ProductOf(d)}' layout={d.layout} mapping={(m != null ? PadMapping.FileFor(d) : "none")}");
                if (m != null) { _input.Pad = m; _input.PadDevice = d; }
                else if (Setup == null) StartSetup(d);
            }
        }

        public void StartSetup(InputDevice d)
        {
            if (d == null) return;
            Setup = new PadSetup(d);
        }

        /// Runs the setup for this frame. Returns true while it is open (the match does not tick).
        bool RunSetup()
        {
            if (Setup == null) return false;
            if (HumanInput.CancelPressed()) { Debug.Log("HADAF_PAD setup cancelled"); Setup = null; if (Hud) Hud.SetPadPrompt(null, 0, 0); return true; }      // this frame is used up: the same Esc must not also open the pause menu
            Setup.Poll();
            if (Setup.Done)
            {
                string f = Setup.Result.Save(Setup.Device);
                _input.Pad = Setup.Result; _input.PadDevice = Setup.Device;
                Debug.Log("HADAF_PAD setup saved " + f);
                Setup = null;
                if (Hud) Hud.SetPadPrompt(null, 0, 0);
                Banner("hud.pad.ready", 2.5f);
                return false;
            }
            if (Hud) Hud.SetPadPrompt(Setup.WrongDirection ? "right_again" : Setup.Current, Setup.Step + 1, PadSetup.Steps.Length);
            return true;
        }

        void Start()
        {
            _cl = CommandLine.Current;
            _cfg = ConfigSource.LoadSim();
            Request = _cl.Has("replay") ? null : GameFlow.Request;
            if (MenuOwned) { _cfg.Clock.MatchHalfSeconds = Request.HalfSeconds; _difficulty = Request.Difficulty; _side = Request.Side; _extraTime = _pens = Request.Fixture != null && Request.Fixture.Knockout; _pensOnly = Request.Shootout; _drill = Request.Drill; }
            if (_cl.Has("shootout")) _pensOnly = true;
            if (_cl.Has("drill")) _drill = (DrillKind)Enum.Parse(typeof(DrillKind), _cl.Get("drill", "passing"), true);
            if (_cl.Has("halfseconds")) _cfg.Clock.MatchHalfSeconds = (int)_cl.Get("halfseconds", (float)_cfg.Clock.MatchHalfSeconds);
            if (_cl.Has("difficulty")) _difficulty = Math.Max(1, Math.Min(5, (int)_cl.Get("difficulty", 3f)));
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = -1;
            NameKeys();
            if (_cl.Has("replay"))
            {
                _replay = Replay.Load(_cl.Get("replay", ""));
                _cfg.Clock.MatchHalfSeconds = _replay.HalfSeconds;
                _difficulty = _replay.Difficulty; _side = _replay.Side; _extraTime = _replay.ExtraTime; _pens = _replay.Shootout; _pensOnly = _replay.ShootoutOnly; _drill = _replay.Drill;
                LoadTeams(_replay.Teams);
                _replayMismatches = 0;
                if (_cl.Has("verify")) { MaxTicksPerFrame = 100000; QualitySettings.vSyncCount = 0; }
                NewMatch(_replay.Seed);
            }
            else if (MenuOwned) { LoadTeams(Request.Teams); NewMatch(Request.Seed != 0 ? Request.Seed : (ulong)DateTime.UtcNow.Ticks); Paused = true; }   // GameFlow starts it when the loading screen goes
            else { LoadTeams(_cl.Get("teams", "graybox")); NewMatch(_cl.Has("seed") ? _cl.Get("seed", 1UL) : (ulong)DateTime.UtcNow.Ticks); }
            if (_cl.Has("noreplays") || _cl.Has("verify") || Application.isBatchMode) InstantReplays = false;
            if (BroadcastCamera && (_cl.Has("camera") || MenuOwned))
            {
                string want = _cl.Get("camera", MenuOwned ? Request.Camera : "broadcast").ToLowerInvariant();
                foreach (var m in BroadcastCamera.Selectable) if (m.ToString().ToLowerInvariant() == want) BroadcastCamera.SetMode(m);
            }
        }

        TeamSide _side = TeamSide.Home;                    // the human's team
        bool _extraTime;                                   // a knockout match
        Vec3 _aimShown;
        bool _pens, _pensOnly;                             // a shootout when it stays level; nothing but the shootout
        DrillKind? _drill; int _drillStart;                // training, and the attempt on screen
        /// The drill being played, or null in a match.
        public TrainingDrill Drill { get; private set; }
        string _teamsCode = "graybox"; Formation[] _formations;

        /// "graybox", or two clubs and their kits (ClubMatch): line-ups, formations and kit colours.
        void LoadTeams(string code)
        {
            _teamsCode = code;
            var m = ClubMatch.Parse(code);
            _teams = m == null ? MatchTeams.FromJson(ConfigSource.Read("teams/graybox.json")) : m.LineUps();
            _formations = m == null ? null : new[] { ClubMatch.Db.FormationOf(m.Home), ClubMatch.Db.FormationOf(m.Away) };
            MatchView.SetKits(m?.Kits());
        }

        // ---- instant goal replays (presentation only: the simulation waits, nothing is recorded meanwhile)
        int _rpGoalTick = -1, _rpPass, _rpFrom, _rpTo; float _rpWait, _rpSpeed; double _rpPos;
        BroadcastCamera.CamMode _rpCamBefore;

        void OnGoal()
        {
            if (!InstantReplays || Drill != null) return;
            _rpGoalTick = Sim.Tick; _rpWait = 2.0f;                      // let the live celebration run first
        }

        void StartPass(int pass)
        {
            _rpPass = pass;
            int g = _rpGoalTick;
            if (pass == 1) { _rpFrom = g - 5 * 60; _rpTo = g + 60; _rpSpeed = 1f; }          // the move, real speed
            else { _rpFrom = g - 150; _rpTo = g + 45; _rpSpeed = 0.45f; }                   // the finish, slow motion
            _rpFrom = Math.Max(_rpFrom, View.ReplayOldest); _rpTo = Math.Min(_rpTo, View.ReplayNewest);
            _rpPos = _rpFrom;
            View.ReplayCapture(_rpFrom); View.ReplayCapture(_rpFrom); _lastFed = _rpFrom;
            if (BroadcastCamera)
            {
                if (pass == 1) BroadcastCamera.SetMode(MenuOwned && GameOptions.Data.ReduceMotion ? BroadcastCamera.CamMode.Broadcast : BroadcastCamera.CamMode.Dynamic);
                else { BroadcastCamera.GoalX = Mathf.Sign(View.BufferedBall(Math.Min(g, _rpTo)).x) * Sim.Config.Rules.PitchLength * 0.5f; BroadcastCamera.SetMode(BroadcastCamera.CamMode.GoalLine); }
                BroadcastCamera.Cut();
            }
            Debug.Log($"HADAF_INSTANT_REPLAY pass={pass} from={_rpFrom} to={_rpTo} goal={g} speed={_rpSpeed}");
        }

        void EndInstantReplay()
        {
            _rpPass = 0; _rpGoalTick = -1;
            View.EndReplay();
            if (BroadcastCamera) { BroadcastCamera.SetMode(_rpCamBefore); BroadcastCamera.Cut(); }
        }

        /// Runs the replay state for this frame; true while a replay is on screen (the simulation then waits).
        bool RunInstantReplay(float dt, bool skip)
        {
            if (_rpPass == 0)
            {
                if (_rpGoalTick < 0) return false;
                _rpWait -= dt;
                if (_rpWait > 0f) return false;
                if (View.ReplayNewest - View.ReplayOldest < 60) { _rpGoalTick = -1; return false; }
                _rpCamBefore = BroadcastCamera ? BroadcastCamera.Mode : default;
                StartPass(1);
            }
            if (skip) { EndInstantReplay(); return false; }
            _rpPos += dt * Sim.Config.Clock.GameplayHz * _rpSpeed;
            int shown = (int)Math.Floor(_rpPos);
            while (_lastFed < shown && _lastFed < _rpTo) View.ReplayCapture(++_lastFed);
            if (_rpPos >= _rpTo)
            {
                if (_rpPass == 1) StartPass(2);
                else { EndInstantReplay(); return false; }
            }
            View.Render(Mathf.Clamp01((float)(_rpPos - Math.Floor(_rpPos))));
            return true;
        }
        int _lastFed;
        MatchAudio _audio;

        public void NewMatch(ulong seed)
        {
            SaveRecording();
            _seed = seed;
            View.Clear();
            Sim = new MatchSimulation(_cfg, seed, "dry", _teams) { ExtraTime = _extraTime, ShootoutIfLevel = _pens };
            if (Sim.Brain is FootballBrain brain) brain.Teams[0].Difficulty = brain.Teams[1].Difficulty = Difficulty.Of(_difficulty);
            if (_formations != null && Sim.Brain is FootballBrain b) for (int t = 0; t < 2; t++) b.Teams[t].Formation = _formations[t];
            if (_side == TeamSide.Away) Sim.SetControl(0, Sim.NearestToBall(TeamSide.Away, -1));      // the simulation starts with Home
            Debug.Log($"HADAF_MATCH teams={_teamsCode} side={_side} seed={seed} half={_cfg.Clock.MatchHalfSeconds} difficulty={_difficulty}");
            Sim.Events.Subscribe<GoalScored>(e => { if (Drill == null) Banner("hud.goal", 2.5f); OnGoal(); });
            Sim.Events.Subscribe<PeriodChanged>(e => { if (e.Period == (byte)Period.ExtraFirst) Banner("hud.extra_time", 3f); if (e.Period == (byte)Period.Shootout) Banner("hud.shootout", 2.5f); });
            Sim.Events.Subscribe<PenaltyTaken>(e => Banner(e.Scored ? "hud.goal" : Sim.LastTouchPlayer == Sim.KickKeeper ? "hud.saved" : "hud.missed", 2f));
            // Referee decisions (M3): cards, offside and advantage.
            Sim.Events.Subscribe<FoulCommitted>(e =>
            {
                if (Drill != null) return;                                 // the drill's own call says it
                if (e.Card == CardColour.Yellow) Banner("hud.card.yellow", 2.5f);
                else if (e.Card == CardColour.SecondYellow || e.Card == CardColour.Red) Banner("hud.card.red", 3f);
            });
            Sim.Events.Subscribe<OffsideCalled>(e => { if (Drill == null) Banner("hud.offside", 2.5f); });
            Sim.Events.Subscribe<AdvantagePlayed>(e => Banner("hud.advantage", 1.5f));
            // Shirt names: the players' fictional names from the English table (printed in Latin capitals).
            var shirtNames = Hadaf.Localisation.StringTable.FromJson(ConfigSource.Read("loc/en.json"));
            View.ShirtName = i => shirtNames.Strings.TryGetValue(Sim.Teams.Players[i].NameKey ?? "", out var n) ? n : null;
            Report = new MatchReport(Sim);
            if (_pensOnly) Sim.StartShootout();
            Drill = _drill.HasValue ? new TrainingDrill(Sim, _drill.Value, seed) : null;
            if (Drill != null) MatchView.EmptyStands = true;
            _drillStart = 1;
            View.Bind(Sim);
            if (_audio == null && !MatchAudio.Disabled())
            {
                _audio = gameObject.AddComponent<MatchAudio>();
                _audio.NoCrowd = Drill != null;
                _audio.Bind(Sim, BroadcastCamera ? BroadcastCamera.GetComponent<Camera>() : null);
                if (_cl != null && _cl.Has("audiorecord"))
                {
                    var listener = FindAnyObjectByType<AudioListener>();
                    if (listener) listener.gameObject.AddComponent<AudioCapture>().Path = _cl.Get("audiorecord", "");
                }
            }
            else if (_audio) _audio.Bind(Sim, null);
            if (BroadcastCamera) BroadcastCamera.Target = View.Ball;
            if (Hud) Hud.SetTeams(_teams.HomeClubKey, _teams.AwayClubKey);
            _record = new Replay { Seed = seed, HalfSeconds = _cfg.Clock.MatchHalfSeconds, Teams = _teamsCode, Difficulty = _difficulty, Side = _side, ExtraTime = _extraTime, Shootout = _pens, ShootoutOnly = _pensOnly, Drill = _drill };
            _saved = false; _acc = 0f; Paused = false;
            _rpPass = 0; _rpGoalTick = -1;
        }

        void Banner(string key, float seconds)
        {
            // A card stays up over an advantage signalled for the same foul (the caution follows at the next stoppage).
            if (key == "hud.advantage" && _bannerKey != null && _bannerKey.StartsWith("hud.card") && Time.unscaledTime < _bannerUntil) return;
            _bannerKey = key; _bannerUntil = Time.unscaledTime + seconds;
            if (key.StartsWith("hud.card") || key == "hud.offside" || key == "hud.advantage") Debug.Log($"HADAF_REF tick={Sim.Tick} banner={key}");   // evidence for the player checks
        }

        void Update()
        {
            if (Sim == null) return;
            float now = Time.unscaledTime;
            if (_audio) { _audio.Paused = Paused; _audio.InReplay = _rpPass != 0; }
            if (_replay == null)
            {
                if (WatchPads && !(MenuOwned && Paused))
                {
                    WatchForPads();
                    if (Setup == null && HumanInput.SetupPressed())
                        StartSetup(_input.PadDevice ?? InputSystem.devices.FirstOrDefault(d => d is Joystick && d.added));
                }
                if (RunSetup())
                {
                    ForcedTicks = -1; _acc = 0f;
                    View.Render(1f);
                    UpdateHud(now);
                    return;
                }
                _input.BeginFrame();
                if (_rpPass != 0)
                {
                    bool skip = _input.PausePressed() || (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame);
                    if (RunInstantReplay(Time.unscaledDeltaTime, skip)) { UpdateHud(now); return; }
                }
                CameraKeys();
                if (MenuOwned)
                {
                    if (!Paused && Time.frameCount != _resumeFrame && Sim.Period != Period.FullTime && _input.PausePressed()) { Paused = true; PauseOpened?.Invoke(); }
                }
                else
                {
                    if (_input.PausePressed() && Sim.Period != Period.FullTime) Paused = !Paused;
                    if ((Paused || Sim.Period == Period.FullTime) && _input.RestartPressed()) NewMatch((ulong)DateTime.UtcNow.Ticks);
                }
                if (HumanInput.LanguagePressed() && Hud && !(MenuOwned && Paused)) Hud.ToggleLanguage();
                int c0 = Sim.ControlledBy(0);
                _input.Attacking = c0 >= 0 && (Sim.Possessor >= 0 && Sim.Players[Sim.Possessor].Side == Sim.Players[c0].Side
                                               || Sim.KeeperHolding >= 0 && Sim.Players[Sim.KeeperHolding].Side == Sim.Players[c0].Side);
                if (Sim.Period == Period.Shootout) _input.Attacking = c0 == Sim.Taker;
                if (!(MenuOwned && Paused)) _input.Poll(now);
            }

            if (_replay != null) CameraKeys();
            if (!Paused && RunInstantReplay(Mathf.Min(Time.unscaledDeltaTime, 0.25f), false)) { UpdateHud(now); FocusCamera(); return; }

            int ticks;
            if (ForcedTicks >= 0) { ticks = ForcedTicks; ForcedTicks = -1; _acc = 0f; }
            else if (Paused) ticks = 0;
            else
            {
                float dt = Sim.Config.Clock.GameplayDt;
                _acc += Mathf.Min(Time.unscaledDeltaTime, 0.25f);
                ticks = (int)(_acc / dt);
                _acc -= ticks * dt;
                ticks = Math.Min(ticks, MaxTicksPerFrame);
                if (_replay != null && _cl.Has("verify")) ticks = MaxTicksPerFrame;
            }
            for (int k = 0; k < ticks && Sim.Period != Period.FullTime; k++) TickOnce();
            if (Sim.Period == Period.FullTime) { SaveRecording(); if (_replay != null) FinishReplay(); }

            View.Render(Paused ? 1f : _acc / Sim.Config.Clock.GameplayDt);
            int me = Sim.ControlledBy(0);
            View.SetMarker(Sim.Penalties != null && me == Sim.Taker ? -1 : me);      // the taker has his aim on the goal instead
            bool aiming = _replay == null && Sim.Period == Period.Shootout && Sim.KickStage <= KickStage.RunUp && Sim.ControlledBy(0) == Sim.Taker;
            if (aiming) { var st = _input.Stick(); if (Sim.KickStage == KickStage.Ready || st.magnitude > 0.3f) _aimShown = new Vec3(st.y, 0f, -st.x); }
            View.SetAim(aiming ? Sim.AimAt(_aimShown) : (Vec3?)null);
            if (Drill != null) View.SetDrill(Drill.Gates, Drill.NextGate, Drill.Over ? -1 : Drill.Target);
            FocusCamera();
            UpdateHud(now);
        }

        /// C (keyboard) or the right stick button: next camera.
        void CameraKeys()
        {
            if (!BroadcastCamera || Sim.Period == Period.Shootout) return;
            if (HumanInput.CameraPressed())
            {
                var m = BroadcastCamera.Next();
                Banner("hud.camera." + m.ToString().ToLowerInvariant(), 1.5f);
            }
        }

        /// Tells the camera who the focus player is and which way his team attacks.
        void FocusCamera()
        {
            if (!BroadcastCamera) return;
            int c = Sim.ControlledBy(0);
            if (c < 0) c = Sim.Possessor;
            BroadcastCamera.Focus = c >= 0 ? View.PlayerTransform(c) : null;
            if (Sim.Penalties == null) BroadcastCamera.AttackDir = Sim.AttackSign(_side);
            else { BroadcastCamera.GoalX = Sim.HalfLength; BroadcastCamera.SetMode(BroadcastCamera.CamMode.Penalty); }
        }

        void TickOnce()
        {
            int next = Sim.Tick + 1;
            PlayerCommand cmd;
            if (_replay != null)
            {
                if (next > _replay.Ticks) { FinishReplay(); return; }
                cmd = _replay.Commands[next - 1];
            }
            else
            {
                BeforeTick?.Invoke(next);
                cmd = _input.Next(0);
                if (Sim.Period == Period.Shootout) cmd = Turned(cmd);
            }
            Sim.Step(new InputFrame { Tick = next, Commands = new[] { cmd } });
            Drill?.AfterStep();
            ulong h = Sim.StateHash();
            if (_replay != null) { if (h != _replay.Hashes[next - 1]) { if (_replayMismatches == 0) Debug.LogError($"HADAF_REPLAY first mismatch at tick {next}"); _replayMismatches++; } }
            else _record.Add(cmd, h);
            Report.Observe();
            View.Capture();
            if (Drill != null && Drill.Starts != _drillStart) { _drillStart = Drill.Starts; View.Capture(); if (BroadcastCamera) BroadcastCamera.Cut(); }     // a new attempt: everyone is elsewhere at once
        }

        /// Behind the taker the screen's right is -Z and its top is towards the goal (+X).
        static PlayerCommand Turned(PlayerCommand c) { var x = c.MoveX; c.MoveX = c.MoveZ; c.MoveZ = (sbyte)-x; return c; }

        bool _replayDone;
        void FinishReplay()
        {
            if (_replayDone) return;
            _replayDone = true;
            bool ok = _replayMismatches == 0 && Sim.Tick == _replay.Ticks;
            Debug.Log($"HADAF_REPLAY ticks={Sim.Tick} expected={_replay.Ticks} mismatches={_replayMismatches} final={Sim.StateHash():x16} result={(ok ? "MATCH" : "DIFFER")}");
            if (_cl.Has("verify")) Application.Quit(ok ? 0 : 3);
            var cap = FindAnyObjectByType<AudioCapture>();
            if (cap) cap.SaveIn(4f);            // keep the final whistle in the recording
        }

        void UpdateHud(float now)
        {
            if (!Hud) return;
            if (Drill != null) { UpdateDrillHud(now); return; }
            var pk = Sim.Penalties;
            if (pk != null && Sim.ShootoutOnly) Hud.SetScore(pk.Goals(TeamSide.Home), pk.Goals(TeamSide.Away));       // nothing else to count
            else Hud.SetScore(Sim.HomeGoals, Sim.AwayGoals);
            if (pk != null) Hud.SetKicks(pk.Of(TeamSide.Home).ToList(), pk.Of(TeamSide.Away).ToList(), pk.Over || Sim.KickStage == KickStage.Decided ? -1 : (int)Sim.Kicking);
            else Hud.SetKicks(null, null, -1);
            Hud.SetHint(Sim.Period != Period.Shootout ? "hud.controls" : Sim.ControlledBy(0) == Sim.Taker ? "hud.controls.taker" : "hud.controls.keeper");
            int elapsed = Sim.Period == Period.FullTime ? 2 * Sim.HalfTicks : ((int)Sim.Period - 1) * Sim.HalfTicks + Sim.PeriodTick;
            // From the menus the clock counts football minutes (45 a half) whatever the half length.
            int seconds = MenuOwned || Sim.PlayedExtraTime ? Sim.ClockSeconds : elapsed / Sim.Config.Clock.GameplayHz;
            Hud.SetClock((int)Sim.Period, seconds);
            string banner = null;
            if (Sim.Period == Period.FullTime) banner = "hud.full_time";
            else if (_rpPass != 0) banner = "hud.replay";
            else if (_bannerKey != null && now < _bannerUntil) banner = _bannerKey;
            else if (Sim.RestartPending && Sim.Period != Period.Shootout) banner = RestartKey(Sim.LastRestart.Type);
            Hud.SetBanner(banner);
            Hud.SetPaused(Paused && !MenuOwned);
            Hud.SetCharge(_input.Charge(now));
        }

        /// The hint line names the keys as they are set now.
        public void NameKeys() { if (Hud) Hud.SetKeys(InputBinds.Names(), InputBinds.ShotToggle); }

        void UpdateDrillHud(float now)
        {
            var d = Drill;
            Hud.SetDrill(TrainingText.Name(d.Kind), d.Score, d.Attempt, d.Attempts, Mathf.CeilToInt(d.SecondsLeft));
            Hud.SetHint(TrainingText.Name(d.Kind) + ".how");
            // A pass or a gate flashes by; what ends an attempt stays until the next one.
            float since = (Sim.Tick - d.CallTick) * Sim.Config.Clock.GameplayDt;
            if (d.Over) Hud.SetBanner("training.over");
            else if (d.CallTick >= 0 && since < (Sim.BallDead ? 1.3f : 0.8f)) Hud.SetBanner(TrainingText.Call(d.Call), d.CallPoints);
            else Hud.SetBanner(_bannerKey != null && now < _bannerUntil ? _bannerKey : null);
            Hud.SetPaused(Paused && !MenuOwned);
            Hud.SetCharge(_input.Charge(now));
        }

        static string RestartKey(Restart r)
        {
            switch (r)
            {
                case Restart.KickOff: return "hud.restart.kick_off";
                case Restart.ThrowIn: return "hud.restart.throw_in";
                case Restart.GoalKick: return "hud.restart.goal_kick";
                case Restart.CornerKick: return "hud.restart.corner";
                case Restart.Penalty: return "hud.restart.penalty";
                case Restart.FreeKickIndirect: return "hud.restart.indirect_free_kick";
                default: return "hud.restart.free_kick";
            }
        }

        /// Writes the recording of the current match (once). Returns the path, or null when there is nothing to save.
        public string SaveRecording()
        {
            if (_saved || _record == null || _record.Ticks == 0 || _replay != null) return null;
            _saved = true;
            string path = _cl != null && _cl.Has("record") ? _cl.Get("record", "")
                : Path.Combine(Application.persistentDataPath, "replays", $"match-{DateTime.Now:yyyyMMdd-HHmmss}-{_seed}.hadafreplay");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            _record.Save(path);
            RecordingPath = path;
            Debug.Log($"HADAF_RECORD path={path} ticks={_record.Ticks} final={_record.Hashes[_record.Ticks - 1]:x16}");
            return path;
        }

        void OnApplicationQuit() => SaveRecording();
    }

    /// A recorded match: seed, half length, AI difficulty, one controller-0 command per tick and the state hash after it.
    /// Format 1 files (M2) have no difficulty and load as level 3; their hashes predate the M3 AI and no longer match.
    public sealed class Replay
    {
        public ulong Seed; public int HalfSeconds; public string Teams = "graybox"; public int Difficulty = 3; public TeamSide Side = TeamSide.Home; public bool ExtraTime, Shootout, ShootoutOnly; public DrillKind? Drill;
        public readonly List<PlayerCommand> Commands = new List<PlayerCommand>();
        public readonly List<ulong> Hashes = new List<ulong>();
        public int Ticks => Commands.Count;

        public void Add(PlayerCommand c, ulong hash) { Commands.Add(c); Hashes.Add(hash); }

        public void Save(string path)
        {
            var sb = new StringBuilder(Ticks * 32);
            sb.Append("HADAFREPLAY 2 seed=").Append(Seed).Append(" half=").Append(HalfSeconds).Append(" teams=").Append(Teams).Append(" difficulty=").Append(Difficulty).Append(Side == TeamSide.Away ? " side=away" : "").Append(ExtraTime ? " extra=1" : "").Append(ShootoutOnly ? " shootout=only" : Shootout ? " shootout=1" : "").Append(Drill.HasValue ? " drill=" + Drill.Value.ToString().ToLowerInvariant() : "").Append(" ticks=").Append(Ticks).Append('\n');
            for (int i = 0; i < Ticks; i++)
            {
                var c = Commands[i];
                sb.Append(c.MoveX).Append(' ').Append(c.MoveZ).Append(' ').Append((int)c.Held).Append(' ').Append(c.Power).Append(' ').Append(Hashes[i].ToString("x16")).Append('\n');
            }
            File.WriteAllText(path, sb.ToString());
        }

        public static Replay Load(string path)
        {
            var lines = File.ReadAllLines(path);
            if (lines.Length == 0 || !(lines[0].StartsWith("HADAFREPLAY 1 ") || lines[0].StartsWith("HADAFREPLAY 2 "))) throw new FormatException("not a Hadaf replay: " + path);
            var r = new Replay();
            foreach (var part in lines[0].Split(' '))
            {
                if (part.StartsWith("seed=")) r.Seed = ulong.Parse(part.Substring(5), CultureInfo.InvariantCulture);
                else if (part.StartsWith("half=")) r.HalfSeconds = int.Parse(part.Substring(5), CultureInfo.InvariantCulture);
                else if (part.StartsWith("teams=")) r.Teams = part.Substring(6);
                else if (part == "extra=1") r.ExtraTime = true;
                else if (part == "shootout=1") r.Shootout = true;
                else if (part == "shootout=only") r.ShootoutOnly = true;
                else if (part.StartsWith("drill=")) r.Drill = (DrillKind)Enum.Parse(typeof(DrillKind), part.Substring(6), true);
                else if (part == "side=away") r.Side = TeamSide.Away;
                else if (part.StartsWith("difficulty=")) r.Difficulty = int.Parse(part.Substring(11), CultureInfo.InvariantCulture);
            }
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                var f = lines[i].Split(' ');
                var c = new PlayerCommand { Controller = 0, MoveX = sbyte.Parse(f[0], CultureInfo.InvariantCulture), MoveZ = sbyte.Parse(f[1], CultureInfo.InvariantCulture),
                                            Held = (ActionButtons)int.Parse(f[2], CultureInfo.InvariantCulture), Power = byte.Parse(f[3], CultureInfo.InvariantCulture) };
                r.Add(c, ulong.Parse(f[4], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            }
            return r;
        }
    }
}
