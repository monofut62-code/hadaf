using System.Collections;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Hadaf.Sim.Street;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace Hadaf.Street
{
    /// A plain USB pad as Windows shows one: a stick, a hat and twelve numbered buttons.
    [StructLayout(LayoutKind.Explicit, Size = 16)]
    public struct StreetTestPadState : IInputStateTypeInfo
    {
        public FourCC format => new FourCC('H', 'S', 'P', 'D');
        [InputControl(name = "stick", layout = "Stick")] [FieldOffset(0)] public Vector2 stick;
        [InputControl(name = "trigger", layout = "Button", bit = 0)] [InputControl(name = "button2", layout = "Button", bit = 1)] [InputControl(name = "button3", layout = "Button", bit = 2)] [InputControl(name = "button4", layout = "Button", bit = 3)]
        [InputControl(name = "button5", layout = "Button", bit = 4)] [InputControl(name = "button6", layout = "Button", bit = 5)] [InputControl(name = "button7", layout = "Button", bit = 6)] [InputControl(name = "button8", layout = "Button", bit = 7)]
        [InputControl(name = "button9", layout = "Button", bit = 8)] [InputControl(name = "button10", layout = "Button", bit = 9)] [InputControl(name = "button11", layout = "Button", bit = 10)] [InputControl(name = "button12", layout = "Button", bit = 11)]
        [FieldOffset(8)] public ushort buttons;
    }
    [InputControlLayout(stateType = typeof(StreetTestPadState))] public class StreetTestPad : Joystick { }

    /// -padtest FILE: a made-up USB pad goes through the menus, plays, changes a button and turns its stick round, by real input events. Leaves the player's own choices alone:
    /// they are kept by make, and what this one saved is removed at the end.
    public sealed class StreetPadTest : MonoBehaviour
    {
        public StreetGame Game; public string Report; StreetTestPad _pad; Vector2 _stick; int _down, _fails; string _log = "";

        void Check(string what, bool ok) { _log += (ok ? "PASS " : "FAIL ") + what + "\n"; if (!ok) _fails++; }
        void Send() { ushort b = 0; for (int i = 1; i <= 12; i++) if ((_down & 1 << i) != 0) b |= (ushort)(1 << i - 1); InputSystem.QueueStateEvent(_pad, new StreetTestPadState { stick = _stick, buttons = b }); }
        IEnumerator For(float s) { for (float t = 0f; t < s; t += Time.unscaledDeltaTime) { Send(); yield return null; } }
        IEnumerator Press(int button, float s = 0.08f) { _down |= 1 << button; yield return For(s); _down &= ~(1 << button); yield return For(0.12f); }
        IEnumerator Push(float x, float y) { _stick = new Vector2(x, y); yield return For(0.08f); _stick = Vector2.zero; yield return For(0.12f); }

        IEnumerator Start()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; InputSystem.RegisterLayout<StreetTestPad>(); _pad = InputSystem.AddDevice<StreetTestPad>("StreetTestPad"); yield return For(0.5f); var h = Game.Hands; int Count(StreetMatch m, StreetEventType t) => m.Events.Count(e => e.Type == t && e.Side == 0);
            yield return Press(9); /* another pad may be plugged in: a button says this is the one now */ yield return Push(0f, -1f); Check("stick down moves the menu", Game.Row == 1); Check("the pad is in use, and named in the prompts", h.Pad == _pad && h.OnPad && h.Name("pass") == "3"); yield return Push(0f, 1f); Check("stick up moves it back", Game.Row == 0);
            yield return Press(3); Check("button 3 starts the match", Game.Where == "Play"); yield return For(1f); _down = 1 << 8; yield return For(0.3f); ScreenCapture.CaptureScreenshot(Report + ".early.png"); yield return For(0.3f); _down = 0; yield return For(0.1f);
            foreach (var (name, x, y) in new[] { ("right", 1f, 0f), ("left", -1f, 0f), ("up", 0f, 1f), ("down", 0f, -1f) })
            {
                // Someone may knock him about: three tries.
                bool ok = false; for (int i = 0; i < 3 && !ok; i++) { _stick = new Vector2(x, y); yield return For(0.35f); var v = Game.Match.Players[Game.Match.Controlled[0]].Vel; ok = v.X * x + v.Z * y > 1.5f; } Check("stick " + name + " runs that way", ok); _stick = Vector2.zero;
            }
            _down = 1 << 6; _stick = Vector2.left; float best = 0f; for (int i = 0; i < 90; i++) { Send(); yield return null; best = Mathf.Max(best, Game.Match.Players[Game.Match.Controlled[0]].Vel.Length); } Check($"button 6 sprints ({best:0.0} m/s)", best > Game.Match.T.Run + 0.3f); _down = 0; _stick = Vector2.zero;
            yield return Until(3, () => Game.Pressed & StreetButtons.Pass); Check("button 3 passes", _seen); yield return Until(4, () => Game.Pressed & StreetButtons.Shoot); Check("button 4 shoots", _seen); yield return Until(1, () => Game.Pressed & StreetButtons.Lob); Check("button 1 lifts it", _seen); yield return Until(2, () => Game.Pressed & StreetButtons.Skill); Check("button 2 dodges or tackles", _seen); yield return Until(7, () => Game.Pressed & StreetButtons.Switch); Check("button 7 switches", _seen); yield return Until(8, () => Game.Pressed & StreetButtons.Ignite); Check("button 8 lights the haiba", _seen);
            if (Game.Where == "Replay") yield return Press(3); yield return For(0.2f);
            // A button still held from the panel before does not deafen the others.
            yield return Press(10); if (Game.Where != "Pause") { yield return For(0.5f); yield return Press(10); } _down = 1 << 1; yield return For(0.1f); _down |= 1 << 10; yield return For(0.1f); _down &= ~(1 << 10); yield return For(0.15f); Check("start goes on playing from the pause", Game.Where == "Play"); _down |= 1 << 3; _seen = false; for (int i = 0; i < 12; i++) { Send(); yield return null; _seen |= (Game.Heard & StreetButtons.Pass) != 0 && (Game.Heard & StreetButtons.Lob) == 0; } Check("with one held since the pause, another still works", _seen); _down = 0; yield return For(0.3f); if (Game.Where == "Replay") yield return Press(3);
            yield return Press(10); if (Game.Where == "Replay") { yield return For(0.5f); yield return Press(10); } Check("button 10 pauses", Game.Where == "Pause");
            yield return Push(0f, -1f); yield return Push(0f, -1f); yield return Press(3); Check("the buttons page opens", Game.Where == "Controls");
            for (int i = 0; i < 5; i++) yield return Push(0f, -1f); yield return Push(Game.Hud.Locale == "ar" ? -1f : 1f, 0f); yield return Press(3); Check("a new button is asked for", h.Asking == "shoot" && h.AskingPad); yield return Press(5); Check("shoot is on 5 now", h.Asking == null && h.PadName("shoot") == "5"); yield return For(0.2f);
            yield return Press(3); yield return Press(3); Check("taking pass's button swaps the two", h.PadName("shoot") == "3" && h.PadName("pass") == "5"); yield return For(0.2f);
            // A pad whose stick is wired sideways: up is its right, right is its down.
            for (int i = 0; i < 5; i++) yield return Push(0f, 1f); yield return Press(5); Check("the stick's way up is asked for", h.Asking == "up"); yield return Push(1f, 0f); yield return Push(1f, 0f); Check("the same way twice is not taken", h.Asking == "right"); yield return Push(0f, -1f); Check("both ways are known", h.Asking == null);
            _stick = new Vector2(1f, 0f); yield return For(0.1f); Check("pushed its own way it now goes up", h.Stick().y > 0.9f && Mathf.Abs(h.Stick().x) < 0.1f); _stick = Vector2.zero; yield return For(0.1f);
            h.Reset(); Check("the original buttons come back", h.PadName("shoot") == "4" && h.PadName("pass") == "3"); PlayerPrefs.Save();
            // How the marks of the common pad look, on the page and in the help.
            h.AsPrinted = true; yield return For(0.3f); ScreenCapture.CaptureScreenshot(Report + ".marks.png"); yield return For(0.5f); h.AsPrinted = false;
            yield return Press(2); Check("circle's button goes back to the pause", Game.Where == "Pause"); yield return Press(10); yield return For(0.3f); Check("and start to the match", Game.Where == "Play" || Game.Where == "Replay"); if (Game.Where == "Replay") yield return Press(3);
            InputSystem.RemoveDevice(_pad); yield return null; yield return null; yield return null; Check("unplugged: the keyboard goes on, or the other pad", h.Pad != _pad); Check("unplugged while playing: the match waits", Game.Where == "Pause");
            File.WriteAllText(Report, _log + (_fails == 0 ? "ALL PASS\n" : _fails + " FAILED\n")); Application.Quit();
        }
        bool _seen;
        IEnumerator Until(int button, System.Func<StreetButtons> what) { _seen = false; _down = 1 << button; for (int i = 0; i < 20 && !_seen; i++) { Send(); yield return null; _seen = what() != 0; } _down = 0; yield return For(0.15f); if (Game.Where == "Replay") { yield return For(0.4f); yield return Press(3); } }
    }
}
