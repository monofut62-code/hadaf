using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Hadaf.InputBridge;
using Hadaf.Platform;
using Hadaf.Sim;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace Hadaf.Modes
{
    /// State of the virtual generic controller: a stick, twelve numbered buttons and one analog axis,
    /// like a generic HID pad (the first button is the Joystick's "trigger").
    [StructLayout(LayoutKind.Explicit, Size = 16)]
    public struct HadafTestPadState : IInputStateTypeInfo
    {
        public FourCC format => new FourCC('H', 'T', 'P', 'D');

        [InputControl(name = "stick", layout = "Stick", usage = "Primary2DMotion")]
        [FieldOffset(0)] public Vector2 stick;

        [InputControl(name = "trigger", layout = "Button", bit = 0, usage = "PrimaryTrigger")]
        [InputControl(name = "button2", layout = "Button", bit = 1)]
        [InputControl(name = "button3", layout = "Button", bit = 2)]
        [InputControl(name = "button4", layout = "Button", bit = 3)]
        [InputControl(name = "button5", layout = "Button", bit = 4)]
        [InputControl(name = "button6", layout = "Button", bit = 5)]
        [InputControl(name = "button7", layout = "Button", bit = 6)]
        [InputControl(name = "button8", layout = "Button", bit = 7)]
        [InputControl(name = "button9", layout = "Button", bit = 8)]
        [InputControl(name = "button10", layout = "Button", bit = 9)]
        [InputControl(name = "button11", layout = "Button", bit = 10)]
        [InputControl(name = "button12", layout = "Button", bit = 11)]
        [FieldOffset(8)] public ushort buttons;

        [InputControl(name = "z", layout = "Axis")]
        [FieldOffset(12)] public float z;
    }

    [InputControlLayout(stateType = typeof(HadafTestPadState))]
    public class HadafTestPad : Joystick { }

    /// -padtest <report>: the generic-controller path in the player (added 2026-12-12 for the user's USB pad).
    /// A virtual controller wired awkwardly (inverted Y, buttons out of order, sprint on an analog axis) is
    /// detected, the setup screen maps it through real input events, the mapping is saved, and then the
    /// controller moves the player, passes, shoots, tackles, sprints, switches, pauses and starts a new match.
    [DefaultExecutionOrder(-50)]
    public sealed class PadFunctionalTest : MonoBehaviour
    {
        public MatchDirector Director;

        HadafTestPad _pad;
        Keyboard _kb;
        string _report;
        readonly StringBuilder _log = new StringBuilder();
        int _fails;
        IEnumerator<HadafTestPadState> _script;

        void Start()
        {
            var cl = CommandLine.Current;
            if (!cl.Has("padtest")) { enabled = false; return; }
            _report = cl.Get("padtest", "padtest.txt");
            Director.InstantReplays = false;   // driven tick by tick: a goal replay would stall the script
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var d in InputSystem.devices.ToList())
                if (d is Joystick || d is Gamepad) InputSystem.DisableDevice(d);        // real controllers stay out of the test
            InputSystem.RegisterLayout<HadafTestPad>();
            _pad = InputSystem.AddDevice<HadafTestPad>();
            _kb = InputSystem.AddDevice<Keyboard>("HadafTestKeyboard");
            _kb.MakeCurrent();
            // The test's own file only. It starts as a faulty mapping (up parallel to right, like the user's first
            // setup), which must be rejected so the setup opens again.
            string f = PadMapping.FileFor(_pad);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllText(f, JsonUtility.ToJson(new PadMapping { product = "HadafTestPad", move = "stick", up = new Vector2(-1f, 0f), right = Vector2.right,
                pass = B("button3"), shoot = B("button4"), lob = B("button2"), through = B("trigger"), sprint = B("button6"), swap = B("button5"), pause = B("button10"), restart = B("button9") }));
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            _script = Scenario();
        }

        void Update()
        {
            if (Director.Sim == null) return;
            QualitySettings.vSyncCount = 0;
            if (!_script.MoveNext()) { Finish(); enabled = false; return; }
            InputSystem.QueueStateEvent(_pad, _script.Current);
            InputSystem.QueueStateEvent(_kb, new KeyboardState());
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
            Debug.Log("HADAF_PADTEST " + line);
        }

        static PadBinding B(string path) => new PadBinding { path = path };

        static HadafTestPadState St(float x = 0f, float y = 0f, int button = 0, float z = 0f) =>
            new HadafTestPadState { stick = new Vector2(x, y), buttons = (ushort)(button > 0 ? 1 << (button - 1) : 0), z = z };

        static readonly HadafTestPadState None = default;

        IEnumerable<HadafTestPadState> Hold(HadafTestPadState s, int frames)
        {
            for (int i = 0; i < frames; i++) yield return s;
            for (int i = 0; i < 3; i++) yield return None;
        }

        void BallAtFeet(int id)
        {
            var p = S.Players[id];
            S.Ball.Place(p.Pos.Flat + MatchSimulation.Dir(p.Heading) * 0.4f + new Vec3(0f, S.Ball.Radius, 0f));
        }

        PlayerCommand LastCommand => Director.Recording.Commands[Director.Recording.Ticks - 1];

        IEnumerator<HadafTestPadState> Scenario()
        {
            yield return None; yield return None;
            Check("setup opens when the saved mapping is faulty", Director.Setup != null, $"setup step {Director.Setup?.Current}");

            // Wiring: stick Y inverted; pass = button3, shoot = button4, lofted = button2, through = trigger (button 1),
            // sprint = axis z, switch = button5, pause = button10, new match = button9.
            foreach (var s in Hold(St(0f, -1f), 3)) yield return s;           // up
            foreach (var s in Hold(St(0f, 1f), 3)) yield return s;            // "right" pushed down instead: must be rejected
            Check("right parallel to up is rejected", Director.Setup != null && Director.Setup.Current == "right" && Director.Setup.WrongDirection, $"step {Director.Setup?.Current}, wrong {Director.Setup?.WrongDirection}");
            foreach (var s in Hold(St(1f, 0f), 3)) yield return s;            // right
            foreach (var b in new[] { 3, 4, 2, 1 }) foreach (var s in Hold(St(button: b), 3)) yield return s;
            foreach (var s in Hold(St(z: 1f), 3)) yield return s;             // sprint on an axis
            foreach (var b in new[] { 5, 10, 9 }) foreach (var s in Hold(St(button: b), 3)) yield return s;

            var m = Director.Input.Pad;
            Check("setup saved and in use", Director.Setup == null && m != null && File.Exists(PadMapping.FileFor(_pad)), PadMapping.FileFor(_pad));
            bool exact = m != null && m.move == "stick" && Vector2.Distance(m.up, new Vector2(0f, -1f)) < 0.01f && Vector2.Distance(m.right, Vector2.right) < 0.01f
                && m.pass.path == "button3" && m.shoot.path == "button4" && m.lob.path == "button2" && m.through.path == "trigger"
                && m.sprint.path == "z" && m.sprint.sign > 0f && m.swap.path == "button5" && m.pause.path == "button10" && m.restart.path == "button9";
            Check("mapping matches the wiring", exact, m == null ? "none" :
                $"move={m.move} up={m.up} right={m.right} pass={m.pass.path} shoot={m.shoot.path} lob={m.lob.path} through={m.through.path} sprint={m.sprint.path}({m.sprint.sign}) swap={m.swap.path} pause={m.pause.path} new={m.restart.path}");
            if (m == null) yield break;

            S.AutoSwitch = false;
            int id = Me;
            S.Players[id].Pos = new Vec3(-30f, 0f, -20f); S.Players[id].Vel = Vec3.Zero;
            S.Ball.Place(new Vec3(-30f, S.Ball.Radius, 25f));
            yield return None;

            // Movement through the inverted axis: raw (0,-1) is "up" = +Z on the pitch.
            yield return St(0f, -1f);
            Check("stick up moves up the pitch", S.Players[id].Vel.Z > 0f, $"vz={S.Players[id].Vel.Z:0.000} after one tick");
            for (int i = 0; i < 20; i++) yield return None;
            yield return St(1f, 0f);
            Check("stick right moves right", S.Players[id].Vel.X > 0f, $"vx={S.Players[id].Vel.X:0.000}");
            yield return St(1f, 0f, z: 1f);
            Check("sprint on the analog axis", (LastCommand.Held & ActionButtons.Sprint) != 0, $"held={LastCommand.Held}");
            for (int i = 0; i < 20; i++) yield return None;

            // Pass.
            BallAtFeet(id); yield return None;                                // possession, so the pad is in attack mode
            int passes = S.Events.Count<PassAttempted>();
            BallAtFeet(id); yield return St(button: 3);
            var pass = S.Events.Journal.OfType<PassAttempted>().LastOrDefault();
            Check("pass (bottom button)", S.Events.Count<PassAttempted>() == passes + 1 && pass.PasserId == id, $"passer {pass.PasserId}");
            for (int i = 0; i < 40; i++) yield return None;

            // Shot: hold, keep the ball at the feet, release.
            id = Me; int sgn = S.AttackSign(TeamSide.Home);
            S.Players[id].Pos = new Vec3(sgn * (S.HalfLength - 16f), 0f, 0f); S.Players[id].Vel = Vec3.Zero; S.Players[id].Heading = sgn > 0 ? 0f : Mathf.PI;
            BallAtFeet(id); yield return None;
            int shots = S.Events.Count<ShotTaken>();
            for (int i = 0; i < 20; i++) { BallAtFeet(id); yield return St(button: 4); }
            BallAtFeet(id); yield return None;
            var shot = S.Events.Journal.OfType<ShotTaken>().LastOrDefault();
            Check("shot (left button, hold and release)", S.Events.Count<ShotTaken>() == shots + 1 && shot.ShooterId == id, $"shooter {shot.ShooterId}, speed {shot.Velocity.Length:0.0} m/s");
            for (int i = 0; i < 60; i++) yield return None;

            // Tackle: the bottom button without the ball.
            id = Me; int opp = 18; var at = new Vec3(0f, 0f, 20f);
            S.Players[opp].Pos = at; S.Players[opp].Vel = Vec3.Zero; S.Players[opp].Heading = Mathf.PI;
            S.Ball.Place(at + new Vec3(-0.45f, S.Ball.Radius, 0f));
            S.Players[id].Pos = at + new Vec3(-1.3f, 0f, 0f); S.Players[id].Vel = Vec3.Zero; S.Players[id].Heading = 0f;
            yield return None;
            S.Players[id].Pos = S.Players[opp].Pos + new Vec3(-1.3f, 0f, 0f); S.Players[id].Vel = Vec3.Zero; S.Players[id].Heading = 0f;
            int tackles = S.Events.Count<TackleAttempted>();
            yield return St(button: 3);
            var tk = S.Events.Journal.OfType<TackleAttempted>().LastOrDefault();
            Check("tackle (bottom button without the ball)", S.Events.Count<TackleAttempted>() > tackles && tk.TacklerId == id, $"carrier {S.Possessor}, tackler {tk.TacklerId}, won {tk.WonBall}");
            for (int i = 0; i < 40; i++) yield return None;

            // Switch.
            int before = Me;
            for (int i = 0; i < 30; i++) yield return None;
            yield return St(button: 5);
            Check("switch (left shoulder)", Me != before && Me >= 0, $"{before} -> {Me}");
            yield return None;

            // Pause, then new match from the pause screen.
            yield return St(button: 10);
            int frozen = S.Tick;
            for (int i = 0; i < 10; i++) yield return None;
            Check("pause (Start)", Director.Paused && S.Tick == frozen, $"paused {Director.Paused}, ticks while paused {S.Tick - frozen}");
            var oldSim = S;
            yield return St(button: 9);
            Check("new match (Select) from pause", S != oldSim && !Director.Paused && S.Tick <= 1, $"new sim {S != oldSim}, tick {S.Tick}");
            for (int i = 0; i < 5; i++) yield return None;
        }

        void Finish()
        {
            _log.AppendLine(_fails == 0 ? "RESULT PASS" : $"RESULT FAIL ({_fails})");
            File.WriteAllText(_report, _log.ToString());
            string f = PadMapping.FileFor(_pad);
            if (File.Exists(f)) File.Delete(f);
            Debug.Log("HADAF_PADTEST done: " + _report);
            Application.Quit(_fails == 0 ? 0 : 5);
        }
    }
}
