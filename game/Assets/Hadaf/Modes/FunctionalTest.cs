using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Hadaf.Platform;
using Hadaf.Sim;
using Hadaf.Sim.Events;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Hadaf.Modes
{
    /// Scripted-input tests that run inside the Windows player through the real input path
    /// (virtual keyboard -> Input System -> HumanInput -> MatchSimulation). M2 P8, exit criteria 1, 8 and 9.
    ///   -functest <report>  scenario checks: sprint to 95% in the attribute-defined time (+/-10%) with a
    ///                       next-tick response, pass, switch, shot, tackle, pause, goal. Uses state setup
    ///                       between steps, so its recording is not a replay test.
    ///   -autoplay <report>  a keyboard bot plays a whole match through key presses only (no state edits);
    ///                       the recording is the input for the replay check (-replay file -verify).
    /// One simulation tick per frame while a test runs; Input System events are processed manually, once
    /// per frame, before the match reads them.
    [DefaultExecutionOrder(-50)]
    public sealed class FunctionalTest : MonoBehaviour
    {
        public MatchDirector Director;

        Keyboard _kb;
        string _report;
        bool _auto;
        readonly StringBuilder _log = new StringBuilder();
        int _fails;
        IEnumerator<Key[]> _script;
        readonly DetRng _rng = new DetRng(31337);
        string _shot; bool _shotDone;

        void Start()
        {
            var cl = CommandLine.Current;
            if (!cl.Has("functest") && !cl.Has("autoplay")) { enabled = false; return; }
            _auto = cl.Has("autoplay");
            _report = cl.Get(_auto ? "autoplay" : "functest", "functest.txt");
            _shot = cl.Get("shot", null);   // -shot <png>: screenshot 10 s into the match (HUD check)
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            // Found 2026-12-12: started without window focus, the default background behaviour dropped every
            // scripted key (8 of 9 checks failed). The scripted tests must not depend on focus.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Director.WatchPads = false;   // a real controller plugged in must not open the setup during a scripted run
            Director.InstantReplays = false;   // the script drives the match tick by tick; a goal replay would stall it
            _kb = InputSystem.AddDevice<Keyboard>("HadafTestKeyboard");
            _kb.MakeCurrent();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            _script = _auto ? AutoPlay() : Scenario();
        }

        void Update()
        {
            if (Director.Sim == null) return;
            QualitySettings.vSyncCount = 0;                                     // MatchDirector.Start turns vSync on
            if (_shot != null && !_shotDone && S.Tick >= 600) { _shotDone = true; ScreenCapture.CaptureScreenshot(_shot); }
            if (!_script.MoveNext()) { Finish(); enabled = false; return; }
            InputSystem.QueueStateEvent(_kb, new KeyboardState(_script.Current ?? Array.Empty<Key>()));
            InputSystem.Update();
            if (!Director.Paused) Director.ForcedTicks = 1;
        }

        MatchSimulation S => Director.Sim;
        int Me => S.ControlledBy(0);

        void Check(string name, bool ok, string detail)
        {
            if (!ok) _fails++;
            string line = $"{(ok ? "PASS" : "FAIL")} {name}: {detail}";
            _log.AppendLine(line);
            Debug.Log("HADAF_FUNC " + line);
        }

        static Key[] K(params Key[] k) => k;

        void PlaceBallAtFeet(int id)
        {
            var p = S.Players[id];
            S.Ball.Place(p.Pos.Flat + MatchSimulation.Dir(p.Heading) * 0.4f + new Vec3(0f, S.Ball.Radius, 0f));
        }

        IEnumerator<Key[]> Scenario()
        {
            yield return K();                                                    // one idle tick after kick-off set-up
            S.AutoSwitch = false;   // the scenario moves the ball by hand; control changes only by Q or a pass

            // 1. Sprint: next-tick response, then 95% of top speed in the attribute-defined time ±10% (GDD §5.1).
            int id = Me;
            var attr = S.Attr(id);
            float vmax = LocomotionModel.TopSpeed(attr), defined = LocomotionModel.TimeTo95(attr);
            // Away from the ball, so the player runs free (not dribbling) and stays the nearest-controlled one.
            S.Players[id].Pos = new Vec3(-30f, 0f, -20f); S.Players[id].Vel = Vec3.Zero; S.Players[id].Heading = 0f;
            S.Ball.Place(new Vec3(-30f, S.Ball.Radius, 25f));
            yield return K(Key.D, Key.LeftShift);
            Check("next-tick response", S.Players[id].Vel.X > 0f, $"after 1 tick vx={S.Players[id].Vel.X:0.000} m/s");
            int n = 1;
            while (S.Players[id].Vel.Length < 0.95f * vmax && n < 600) { yield return K(Key.D, Key.LeftShift); n++; if (Me != id) break; }
            float t95 = n * S.Config.Clock.GameplayDt;
            Check("sprint to 95% (GDD 5.1)", Me == id && Math.Abs(t95 - defined) <= 0.10f * defined, $"measured {t95:0.000} s, defined {defined:0.000} s (+/-10%), player {id}");
            for (int i = 0; i < 20; i++) yield return K();

            // 2. Pass (J) from the ball at the feet.
            id = Me; PlaceBallAtFeet(id);
            int passes = S.Events.Count<PassAttempted>();
            yield return K(Key.J);
            var pass = S.Events.Journal.OfType<PassAttempted>().LastOrDefault();
            Check("pass (J)", S.Events.Count<PassAttempted>() == passes + 1 && pass.PasserId == id, $"passer {pass.PasserId}, receiver {pass.IntendedReceiverId}");
            for (int i = 0; i < 40; i++) yield return K();

            // 3. Manual switch (Q).
            int before = Me;
            for (int i = 0; i < 30; i++) yield return K();                        // past the switch hold time
            yield return K(Key.Q);
            Check("switch (Q)", Me != before && Me >= 0, $"{before} -> {Me}");
            yield return K();

            // 4. Shot (hold Space ~0.5 s, release) at the opponents' goal: ball at the feet on the release tick.
            id = Me;
            float hl = S.HalfLength; int sgn = S.AttackSign(TeamSide.Home);
            S.Players[id].Pos = new Vec3(sgn * (hl - 16f), 0f, 0f); S.Players[id].Vel = Vec3.Zero; S.Players[id].Heading = sgn > 0 ? 0f : 3.14159f;
            for (int i = 0; i < 30; i++) yield return K(Key.Space);
            S.Players[id].Pos = new Vec3(sgn * (hl - 16f), 0f, 0f); PlaceBallAtFeet(id);
            int shots = S.Events.Count<ShotTaken>();
            yield return K();                                                     // release: the next tick shoots
            var shot = S.Events.Journal.OfType<ShotTaken>().LastOrDefault();
            Check("shot (Space hold/release)", S.Events.Count<ShotTaken>() == shots + 1 && shot.ShooterId == id, $"shooter {shot.ShooterId}, speed {shot.Velocity.Length:0.0} m/s");
            for (int i = 0; i < 60; i++) yield return K();

            // 5. Standing tackle (H) on an opponent dribbling at the human.
            id = Me;
            int opp = 18;
            var at = new Vec3(0f, 0f, 20f);
            S.Players[opp].Pos = at; S.Players[opp].Vel = Vec3.Zero; S.Players[opp].Heading = 3.14159f;
            S.Ball.Place(at + new Vec3(-0.45f, S.Ball.Radius, 0f));
            S.Players[id].Pos = at + new Vec3(-1.3f, 0f, 0f); S.Players[id].Vel = Vec3.Zero; S.Players[id].Heading = 0f;
            yield return K();                                                     // the opponent takes possession
            S.Players[id].Pos = S.Players[opp].Pos + new Vec3(-1.3f, 0f, 0f); S.Players[id].Vel = Vec3.Zero; S.Players[id].Heading = 0f;
            int carrier = S.Possessor;
            int tackles = S.Events.Count<TackleAttempted>();
            yield return K(Key.H);
            var tk = S.Events.Journal.OfType<TackleAttempted>().LastOrDefault();
            Check("tackle (H)", S.Events.Count<TackleAttempted>() > tackles && tk.TacklerId == id, $"carrier {carrier}, tackler {tk.TacklerId}, won {tk.WonBall}");
            for (int i = 0; i < 30; i++) yield return K();

            // 6. Pause (Esc): no ticks while paused; Esc resumes.
            yield return K(Key.Escape);
            int frozen = S.Tick;
            for (int i = 0; i < 30; i++) yield return K();
            Check("pause (Esc)", Director.Paused && S.Tick == frozen, $"paused {Director.Paused}, ticks during 30 frames {S.Tick - frozen}");
            yield return K(Key.Escape);
            for (int i = 0; i < 5; i++) yield return K();
            Check("resume (Esc)", !Director.Paused && S.Tick > frozen, $"ticks after resume {S.Tick - frozen}");

            // 7. Goal: a quick shot from the penalty spot with the keeper off its line.
            id = Me;
            int homeGoals = S.HomeGoals;
            S.Players[id].Pos = new Vec3(sgn * (hl - 11.4f), 0f, 0f); S.Players[id].Vel = Vec3.Zero; S.Players[id].Heading = sgn > 0 ? 0f : 3.14159f;
            int gk = S.Keeper(TeamSide.Away);
            S.Players[gk].Pos = new Vec3(sgn * (hl - 1f), 0f, -3f);
            for (int i = 0; i < 6; i++) yield return K(Key.Space, Key.W);
            PlaceBallAtFeet(id);
            yield return K(Key.W);
            for (int i = 0; i < 90 && S.HomeGoals == homeGoals; i++) yield return K();
            Check("goal", S.HomeGoals == homeGoals + 1, $"home goals {homeGoals} -> {S.HomeGoals}, restart {S.LastRestart.Type} to {S.LastRestart.Team}");
        }

        /// Keyboard bot: chases the ball, dribbles at goal, passes, shoots when close, tackles, sometimes switches.
        IEnumerator<Key[]> AutoPlay()
        {
            var keys = new List<Key>();
            int shootHold = 0;
            while (S.Period != Period.FullTime)
            {
                keys.Clear();
                int id = Me;
                if (id < 0) { yield return K(); continue; }
                var me = S.Players[id];
                int sgn = S.AttackSign(TeamSide.Home);
                bool mine = S.Possessor == id;
                Vec3 target = mine ? new Vec3(sgn * S.HalfLength, 0f, 0f) : S.Ball.Pos.Flat + S.Ball.Vel.Flat * 0.3f;
                Vec3 d = (target - me.Pos).Flat;
                if (d.X > 0.4f) keys.Add(Key.D); else if (d.X < -0.4f) keys.Add(Key.A);
                if (d.Z > 0.4f) keys.Add(Key.W); else if (d.Z < -0.4f) keys.Add(Key.S);
                if (d.Length > 3f) keys.Add(Key.LeftShift);
                if (shootHold > 0) { shootHold--; if (shootHold > 0) keys.Add(Key.Space); }
                else if (mine && Math.Abs(sgn * S.HalfLength - me.Pos.X) < 25f && _rng.NextFloat() < 0.1f) { shootHold = 10 + (int)(_rng.NextFloat() * 40f); keys.Add(Key.Space); }
                else if (mine && _rng.NextFloat() < 0.02f) keys.Add(_rng.NextFloat() < 0.6f ? Key.J : _rng.NextFloat() < 0.5f ? Key.L : Key.K);
                else if (!mine && S.Possessor >= 0 && S.Players[S.Possessor].Side == TeamSide.Away && (S.Ball.Pos - me.Pos).Flat.Length < 1.4f && _rng.NextFloat() < 0.2f)
                    keys.Add(_rng.NextFloat() < 0.85f ? Key.H : Key.N);
                else if (_rng.NextFloat() < 0.004f) keys.Add(Key.Q);
                yield return keys.ToArray();
            }
        }

        void Finish()
        {
            Director.SaveRecording();
            string rec = Director.RecordingPath;
            var s = S;
            _log.AppendLine($"ticks={s.Tick} score={s.HomeGoals}-{s.AwayGoals} period={s.Period} passes={s.Events.Count<PassAttempted>()} shots={s.Events.Count<ShotTaken>()} tackles={s.Events.Count<TackleAttempted>()} fouls={s.Events.Count<FoulCommitted>()} restarts={s.Events.Count<BallOutOfPlay>()} recording={rec}");
            _log.AppendLine(_auto ? "RESULT AUTOPLAY_DONE" : (_fails == 0 ? "RESULT PASS" : $"RESULT FAIL ({_fails})"));
            File.WriteAllText(_report, _log.ToString());
            Debug.Log("HADAF_FUNC done: " + _report);
            Application.Quit(_fails == 0 ? 0 : 4);
        }
    }
}
