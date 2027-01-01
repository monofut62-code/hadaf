using System.Collections;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Hadaf.Sim.Street;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.HID;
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

        void Check(string what, bool ok) { _log += (ok ? "PASS " : "FAIL ") + what + "\n"; Debug.Log($"HADAF_CHECK {Time.realtimeSinceStartup:0.0} {(ok ? "pass" : "FAIL")} {what} [{Game.Where} {Game.Row}]"); if (!ok) _fails++; }
        void Send() { ushort b = 0; for (int i = 1; i <= 12; i++) if ((_down & 1 << i) != 0) b |= (ushort)(1 << i - 1); InputSystem.QueueStateEvent(_pad, new StreetTestPadState { stick = _stick, buttons = b }); Send2(); }
        /// The other person's: a second pad of the same make, and the keyboard.
        StreetTestPad _pad2; Vector2 _stick2; int _down2; Key[] _keys; Keyboard _board;
        void Send2() { if (_pad2 != null) { ushort b = 0; for (int i = 1; i <= 12; i++) if ((_down2 & 1 << i) != 0) b |= (ushort)(1 << i - 1); InputSystem.QueueStateEvent(_pad2, new StreetTestPadState { stick = _stick2, buttons = b }); } if (_board != null) InputSystem.QueueStateEvent(_board, new KeyboardState(_keys ?? new Key[0])); }
        IEnumerator For(float s) { for (float t = 0f; t < s; t += Time.unscaledDeltaTime) { Send(); yield return null; } }
        IEnumerator Press(int button, float s = 0.08f) { _down |= 1 << button; yield return For(s); _down &= ~(1 << button); yield return For(0.12f); }

        /// The common twelve-button USB pad (0810:0001), by its own description, fed the very reports its chip sends: stick and cross, eight ways each, read as the player of this computer has set it.
        IEnumerator Real(StreetControls h)
        {
            var chip = new HID.HIDDeviceDescriptorBuilder(HID.GenericDesktop.Joystick).StartReport(HID.HIDReportType.Input); foreach (var g in new[] { HID.GenericDesktop.Z, HID.GenericDesktop.Rz, HID.GenericDesktop.X, HID.GenericDesktop.Y }) chip = chip.AddElement(g, 8).WithLogicalMinMax(0, 255).WithPhysicalMinMax(0, 255);
            chip = chip.AddElement(HID.GenericDesktop.HatSwitch, 4).WithLogicalMinMax(0, 7).WithPhysicalMinMax(0, 315); for (int i = 1; i <= 12; i++) chip = chip.AddElement(HID.UsagePage.Button, i, 1).WithLogicalMinMax(0, 1); var known = chip.Finish(); known.elements[4].flags |= HID.HIDElementFlags.NullState; known.vendorId = 0x0810; known.productId = 1; known.inputReportSize = 8;
            var twin = InputSystem.AddDevice(new InputDeviceDescription { interfaceName = "HID", product = " USB Gamepad          ", capabilities = known.ToJson() }); var no = new byte[] { 1, 128, 128, 128, 128, 0x0F, 0, 0 };
            void Report(byte[] b) { var p = StateEvent.From(twin, out var e); for (int i = 0; i < b.Length; i++) p[24 + i] = b[i]; InputSystem.QueueEvent(e); p.Dispose(); }
            byte[] With(int at, byte v, int at2 = 0, byte v2 = 1) { var b = (byte[])no.Clone(); b[at] = v; b[at2] = v2; return b; }
            for (int i = 0; i < 4; i++) { Report(With(6, 0x10)); yield return null; } for (int i = 0; i < 4; i++) { Report(no); yield return null; } Check("the real make of pad is taken up by a button", h.Pad == twin && h.Stick() == Vector2.zero);
            for (int k = 0; k < 8; k++)
            {
                float a = k * 45f * Mathf.Deg2Rad; var way = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); string n = new[] { "up", "up right", "right", "down right", "down", "down left", "left", "up left" }[k]; byte Axis(float v) => (byte)(v > 0.3f ? 255 : v < -0.3f ? 0 : 128);
                foreach (bool cross in new[] { false, true })
                {
                    var b = cross ? With(5, (byte)k) : With(3, Axis(way.x), 4, Axis(-way.y)); int late = -1; for (int i = 0; i < 6; i++) { Report(b); yield return null; if (late < 0 && Vector2.Angle(h.Stick(), way) < 3f && h.Stick().magnitude > 0.95f) late = i; }
                    Check($"real pad, {(cross ? "cross" : "stick")} {n}: {h.Stick():0.00}, after {late} frames", late >= 0 && late <= 1 && Vector2.Angle(h.Stick(), way) < 3f); for (int i = 0; i < 3; i++) { Report(no); yield return null; }
                }
            }
            InputSystem.RemoveDevice(twin); yield return null; yield return null;
        }
        /// -padtest FILE -story -seconds 33: only the word in the last half minute.
        /// -padtest FILE -story -seconds 4: one lost and one won match of the first chapter, by the pad; then what was kept of the story before is put back.
        IEnumerator Story()
        {
            int before = PlayerPrefs.GetInt(StreetStory.Kept, -1), words = PlayerPrefs.GetInt(StreetStory.Words, -1); PlayerPrefs.SetInt(StreetStory.Kept, 0); PlayerPrefs.DeleteKey(StreetStory.Words);
            IEnumerator Through(int lines) { for (int i = 0; i < lines; i++) { for (float t = 0f; t < 0.35f; t += Mathf.Min(Time.unscaledDeltaTime, 0.1f)) { Send(); yield return null; } yield return Press(3); } }   // a long frame (a neighbourhood is built) counts as the game counts it
            IEnumerator Match(int us, int them) { for (float t = 0f; t < 25f && Game.Where != "Result"; t += Time.unscaledDeltaTime) { if (Game.Where == "Replay") yield return Press(3); if (Game.Where == "Scene") { Check("a word after the defeat", us < them); yield return For(0.4f); ScreenCapture.CaptureScreenshot(Report + ".word.png"); yield return For(0.4f); yield return Press(3); continue; } Game.Match.Score[0] = us; Game.Match.Score[1] = them; yield return null; } yield return For(0.4f); }
            yield return Press(9); yield return Push(0f, -1f); yield return Press(3); Check("the wall opens on the first of them", Game.Where == "Story" && Game.Row == 0);
            yield return Push(0f, -1f); yield return Press(3); Check("the second is still closed", Game.Where == "Story"); yield return Push(0f, 1f); yield return Press(3); Check("the story begins", Game.Where == "Scene" && Game.Chapter == 0); yield return Through(6); Check("his question", Game.Where == "Ask"); yield return For(0.4f); ScreenCapture.CaptureScreenshot(Report + ".ask.png"); yield return For(0.4f); yield return Press(2); Check("back to the wall from it", Game.Where == "Story");
            yield return Press(3); yield return For(0.35f); yield return Press(2); Check("the back button leaves out what is said", Game.Where == "Ask"); yield return Press(3); Check("a bold word is answered", Game.Where == "Scene" && Game.Bold); yield return Through(1); Check("the page before the match", Game.Where == "Talk"); Check($"a bold word: haiba ours at the start, {Game.Match.Haiba:0.00}", Mathf.Abs(Game.Match.Haiba - 0.2f) < 0.01f);
            yield return Press(3); Check("and plays", Game.Where == "Play");
            if (Game.Match.T.MatchSeconds > 30)
            {
                for (float t = 0f; t < 20f && !Game.Hud.Said; t += Time.unscaledDeltaTime) yield return null; Check("a word in the last half minute", Game.Hud.Said && Game.Where == "Play"); yield return For(1.6f); ScreenCapture.CaptureScreenshot(Report + ".late.png"); yield return For(4f); Check("and it goes", !Game.Hud.Said || Game.Where != "Play");
                if (before < 0) PlayerPrefs.DeleteKey(StreetStory.Kept); else PlayerPrefs.SetInt(StreetStory.Kept, before); if (words >= 0) PlayerPrefs.SetInt(StreetStory.Words, words); PlayerPrefs.Save(); File.WriteAllText(Report, _log + (_fails == 0 ? "ALL PASS\n" : _fails + " FAILED\n")); Application.Quit(); yield break;
            }
            yield return Match(0, 3); Check("lost: no name", Game.Where == "Result" && Game.Names == 0); int fans = StreetFans.Now; var stand = Game.View.Roof.Crowd; int ours = stand.Us, theirs = stand.Them; Check($"lost 0-3: fewer follow us, {fans}", fans < 50); ScreenCapture.CaptureScreenshot(Report + ".lost.png"); yield return For(0.4f);
            yield return Press(3); Check("again, the same chapter", Game.Where == "Play" && Game.Chapter == 0); Check($"the next match: ours {ours} to {stand.Us}, theirs {theirs} to {stand.Them}", stand.Us < ours && stand.Them > theirs); yield return Match(5, 0); Check("won: a name", Game.Where == "Result" && Game.Names == 1); Check($"won 5-0: more follow us, {StreetFans.Now}", StreetFans.Now > fans); ScreenCapture.CaptureScreenshot(Report + ".won.png"); yield return For(0.4f);
            yield return Press(3); Check("they speak after it", Game.Where == "Scene"); yield return Through(2); Check("what is said after it", Game.Where == "Talk"); ScreenCapture.CaptureScreenshot(Report + ".after.png"); yield return For(0.4f); yield return Press(3); Check("back at the wall, on the next", Game.Where == "Story" && Game.Row == 1); yield return For(0.5f); ScreenCapture.CaptureScreenshot(Report + ".wall.png"); yield return For(0.4f);
            for (int i = 0; i < 4; i++) yield return Push(0f, -1f); yield return Press(3); Check("starting again asks first", Game.Names == 1); yield return Press(3); Check("then wipes it", Game.Names == 0 && Game.Where == "Story");
            yield return Press(2); Check("back to the title, out of the story", Game.Where == "Title" && Game.Chapter < 0);
            if (before < 0) PlayerPrefs.DeleteKey(StreetStory.Kept); else PlayerPrefs.SetInt(StreetStory.Kept, before); if (words < 0) PlayerPrefs.DeleteKey(StreetStory.Words); else PlayerPrefs.SetInt(StreetStory.Words, words); PlayerPrefs.Save(); File.WriteAllText(Report, _log + (_fails == 0 ? "ALL PASS\n" : _fails + " FAILED\n")); Application.Quit();
        }
        /// -padtest FILE -two -seconds 14: two pads against each other, then a pad and the keyboard together, all by real input events.
        IEnumerator Two()
        {
            _pad2 = InputSystem.AddDevice<StreetTestPad>("StreetTestPad2"); yield return For(0.3f); yield return Press(9);
            for (int i = 0; i < 5; i++) yield return Push(0f, -1f); yield return Press(3); Check("the page of two opens", Game.Where == "Two"); Vel v;
            IEnumerator Give(int who, InputDevice d) { while (Game.Row != 3 + who) yield return Push(0f, Game.Row < 3 + who ? -1f : 1f); for (int i = 0; i < 8 && Game.OwnOf(who) != d; i++) yield return Push(1f, 0f); }
            IEnumerator Start(int row) { while (Game.Row != row) yield return Push(0f, 1f); yield return Press(3); yield return For(1.0f); }
            yield return Give(0, _pad); yield return Give(1, _pad2); Check("each has his own pad", Game.OwnOf(0) == _pad && Game.OwnOf(1) == _pad2); yield return For(0.2f); ScreenCapture.CaptureScreenshot(Report + ".page.png"); yield return For(0.4f);
            bool kept = true; for (int i = 0; i < 5; i++) { yield return Push(1f, 0f); kept &= Game.OwnOf(0) == _pad && Game.OwnOf(1) != _pad; } Check("choosing leaves the other's pad alone", kept); yield return Give(1, _pad2);
            yield return Start(0); var m = Game.Match; Check("against each other: a person on each side", Game.Where == "Play" && m.Human(0) && m.Human(1) && !m.Together); ScreenCapture.CaptureScreenshot(Report + ".versus.png");
            bool apart = false; for (int i = 0; i < 4 && !apart; i++) { _stick = new Vector2(0f, 1f); _stick2 = new Vector2(0f, -1f); yield return For(0.35f); v = new Vel(m); apart = v.A.Z > 1.5f && v.B.Z < -1.5f; } Check("one runs up while the other runs down", apart);
            apart = false; for (int i = 0; i < 4 && !apart; i++) { _stick = new Vector2(-1f, 0f); _stick2 = new Vector2(1f, 0f); yield return For(0.35f); v = new Vel(m); apart = v.A.X < -1.5f && v.B.X > 1.5f; } Check("one left, the other right", apart); _stick = _stick2 = Vector2.zero;
            _down2 = 1 << 6; bool his = false, mine = false; for (int i = 0; i < 12; i++) { Send(); yield return null; his |= (Game.HandsOf(1).Buttons() & StreetButtons.Sprint) != 0; mine |= Game.HandsOf(0).Buttons() != 0; } Check("a button of the second is his alone", his && !mine); _down2 = 0; yield return For(0.1f);
            if (Game.Where == "Replay") { yield return For(0.4f); yield return Press(3); }
            _down2 = 1 << 10; yield return For(0.08f); _down2 = 0; yield return For(0.15f); Check("the second can pause", Game.Where == "Pause"); yield return Press(10); yield return For(0.2f); Check("the first goes on", Game.Where == "Play" && Game.Match == m);
            yield return End(1, 3); Check("the second wins", Game.Where == "Result" && m.Winner == 1); ScreenCapture.CaptureScreenshot(Report + ".won.png"); yield return For(0.4f);
            yield return Push(0f, -1f); yield return Press(3); Check("home, one person again", Game.Where == "Title"); for (int i = 0; i < 5; i++) yield return Push(0f, -1f); yield return Press(3);
            _board = Keyboard.current ?? InputSystem.AddDevice<Keyboard>(); yield return Give(0, _pad); yield return Give(1, null); Check("a pad and the keyboard", Game.OwnOf(0) == _pad && Game.OwnOf(1) == null);
            yield return Start(2); m = Game.Match; Check("together: two people on one side", Game.Where == "Play" && m.Together && m.Human(0) && !m.Human(1) && m.Controlled[0] != m.Controlled[1]); ScreenCapture.CaptureScreenshot(Report + ".together.png");
            apart = false; for (int i = 0; i < 4 && !apart; i++) { _stick = new Vector2(0f, 1f); _keys = new[] { Key.DownArrow }; yield return For(0.35f); v = new Vel(m); apart = v.A.Z > 1.5f && v.B.Z < -1.5f; } Check("the pad's man runs up, the keyboard's down", apart); _stick = Vector2.zero; _keys = null; yield return For(0.1f);
            if (Game.Where == "Replay") { yield return For(0.4f); yield return Press(3); }
            InputSystem.RemoveDevice(_pad2); _pad2 = null; yield return For(0.2f); Check("a pad nobody holds is pulled out: play goes on", Game.Where == "Play"); yield return End(2, 0); Check("won together", Game.Where == "Result" && m.Winner == 0); ScreenCapture.CaptureScreenshot(Report + ".both.png"); yield return For(0.4f);
            yield return Press(3); yield return For(0.5f); Check("again, still together", Game.Where == "Play" && Game.Match != m && Game.Match.Together); InputSystem.RemoveDevice(_pad); _pad = null; for (int i = 0; i < 6; i++) { Send2(); yield return null; } Check("his pad pulled out: the match waits", Game.Where == "Pause");
            File.WriteAllText(Report, _log + (_fails == 0 ? "ALL PASS\n" : _fails + " FAILED\n")); Application.Quit();
        }
        struct Vel { public Hadaf.Sim.Vec3 A, B; public Vel(StreetMatch m) { A = m.Players[m.Controlled[0]].Vel; B = m.Players[m.Controlled[1]].Vel; } }
        IEnumerator End(int us, int them) { for (float t = 0f; t < 40f && Game.Where != "Result"; t += Time.unscaledDeltaTime) { if (Game.Where == "Replay") yield return Press(3); Game.Match.Score[0] = us; Game.Match.Score[1] = them; yield return null; } yield return For(0.4f); }

        /// -daily -day 0 -seconds 6: the day's challenge (two goals) not done, then done, by the pad; done again it counts no more.
        IEnumerator Daily()
        {
            IEnumerator Shot(string n) { yield return For(0.3f); ScreenCapture.CaptureScreenshot(Report + "." + n + ".png"); yield return For(0.4f); } IEnumerator Page() { for (float t = 0f; t < 12f && Game.Where != "Result"; t += Time.unscaledDeltaTime) { if (Game.Where == "Replay") yield return Press(3); yield return null; } }
            yield return Press(9); for (int i = 0; i < 3; i++) yield return Push(0f, -1f); yield return Press(3); Check("the day's page opens", Game.Where == "Day"); yield return Shot("page"); yield return Press(3); yield return Press(3); Check("it plays, short", Game.Where == "Play" && Game.Daily.Need == 2);
            yield return For(1f); Game.Match.Score[0] = 1; yield return Shot("half"); Check("one is not enough", Game.Where == "Play"); while (Game.Where == "Play" && !Game.Match.Golden) { Game.Match.Score[0] = Game.Match.Score[1] = 1; yield return null; } yield return Page(); Check("time is up: not done", Game.Where == "Result" && StreetPrizes.Days == 0); yield return Shot("lost");
            for (int i = 1; i <= 2; i++) { yield return Press(3); yield return For(0.6f); Check("again", Game.Where == "Play" && Game.Match.Score[0] == 0); Game.Match.Score[0] = 2; yield return Page(); Check($"done, counted once ({i})", Game.Where == "Result" && StreetPrizes.Days == 1 && StreetPrizes.Streak == 1 && StreetPrizes.DayDone); if (i == 1) yield return Shot("won"); }
            yield return Push(0f, -1f); yield return Press(3); Check("home, and no challenge any more", Game.Where == "Title" && Game.Daily == null); yield return Shot("title"); File.WriteAllText(Report, _log + (_fails == 0 ? "ALL PASS\n" : _fails + " FAILED\n")); Application.Quit();
        }

        /// -cup -seconds 4: a cup won, by the pad, with what it brings; then one left in the middle.
        IEnumerator Cup()
        {
            IEnumerator Shot(string n) { yield return For(0.3f); ScreenCapture.CaptureScreenshot(Report + "." + n + ".png"); yield return For(0.4f); }
            yield return Press(9); for (int i = 0; i < 2; i++) yield return Push(0f, -1f); yield return Press(3); Check("the cup opens with a draw", Game.Where == "Cup" && StreetPrizes.Cup.Ours != null); yield return Shot("draw");
            for (int round = 0; round < 3; round++)
            {
                int foe = StreetPrizes.Cup.Ours.Other(0) - 1; yield return Press(3); Check("the line-up first", Game.Where == "Team"); yield return Press(3); Check($"round {round + 1} plays", Game.Where == "Play"); yield return End(3, round); if (round == 2) yield return Shot("won"); Check($"kept, and his star joins ({foe + 1})", Game.Where == "Result" && StreetPrizes.Cup.Round == round + 1 && (StreetPrizes.Stars & 1 << foe) != 0 && Game.News != "");
                yield return Press(3); Check("back at the cup", Game.Where == "Cup"); yield return Shot("round" + round);
            }
            Check("the cup is ours, and a ball with it", StreetPrizes.Cup.Champion == 0 && StreetPrizes.Cups == 1 && StreetPrizes.Balls == 2); yield return Press(3); Check("a new one is drawn", StreetPrizes.Cup.Round == 0 && Game.Where == "Cup" && (StreetPrizes.Stars & 1 << StreetPrizes.Cup.Ours.Other(0) - 1) == 0);
            yield return Press(3); int rows = 0; for (; rows < 12 && Game.Row != 1; rows++) yield return Push(0f, -1f); int seen = 0; int was = Game.LineUp; do { yield return Push(1f, 0f); seen++; } while (Game.LineUp != was && seen < 20); int men = 8; for (int m = 8; m < 12; m++) if (StreetMen.Joined(m, StreetPrizes.Stars)) men++; Check($"the stars are among those to choose from ({seen} of {men})", seen == men);
            // The first star to come by plays, and the last row but one changes the ball.
            for (int i = 0; i < 12 && StreetMen.At(Game.LineUp, 0) < 8; i++) yield return Push(1f, 0f); int star = StreetMen.At(Game.LineUp, 0); yield return Push(0f, 1f); yield return Push(0f, 1f); yield return Push(0f, 1f); yield return Push(1f, 0f); Check("another ball", StreetPrizes.Ball == 1); yield return Shot("team");
            while (Game.Row != 0) yield return Push(0f, 1f); yield return Press(3); Check($"he plays with a star ({star})", Game.Where == "Play" && Game.Match.Players[1].Gift.Equals(StreetMen.GiftOf(star))); yield return For(1.2f); yield return Shot("ball");
            if (Game.Where == "Replay") yield return Press(3); yield return Press(10); if (Game.Where != "Pause") yield return Press(10); yield return Push(0f, 1f); yield return Press(3); Check("leaving asks first", Game.Where == "Pause"); yield return Press(3); Check("then the match is lost", Game.Where == "Cup" && (StreetPrizes.Cup.Ours == null || StreetPrizes.Cup.Round == 1)); yield return Shot("left");
            yield return Press(2); Check("home", Game.Where == "Title" && Game.Row == 2); File.WriteAllText(Report, _log + (_fails == 0 ? "ALL PASS\n" : _fails + " FAILED\n")); Application.Quit();
        }

        /// -tricks: he has the ball with a man in front of him; the stick in four directions with the dodge button gives four dodges, a picture of each.
        IEnumerator Tricks()
        {
            yield return Press(9); yield return Press(3); yield return Press(3); yield return For(1f); var m = Game.Match; var V = new System.Func<float, float, Hadaf.Sim.Vec3>((x, z) => new Hadaf.Sim.Vec3(x, 0f, z));
            foreach (var (name, way, meant, z) in new[] { ("toward him", Vector2.right, StreetTrick.Through, 0f), ("beside him", new Vector2(0.707f, 0.707f), StreetTrick.Past, 0f), ("across", Vector2.up, StreetTrick.Side, 0f), ("away", Vector2.left, StreetTrick.Back, 0f) })
            {
                bool ok = false; for (int again = 0; again < 3 && !ok; again++)
                {
                    foreach (var p in m.Players) { if (p.Keeper) continue; p.Act = StreetAct.None; p.Vel = default; p.Pos = V(p.Side == 0 ? -10f - p.Id : 12f, (p.Id % 5 - 2.5f) * 3f); }
                    var me = m.Players[3]; me.Pos = V(0f, z); me.Heading = 0f; m.Loose(4, V(0.5f, z) + new Hadaf.Sim.Vec3(0f, 0.11f, 0f), default, false); for (int i = 0; i < 90 && m.Owner != 3; i++) yield return null; yield return For(0.65f);
                    m.Players[6].Pos = me.Pos + V(1.7f, 0f); m.Players[6].Vel = V(-1.5f, 0f); int from = m.Events.Count; _stick = way; _down = 1 << 2; yield return For(0.05f); _down = 0; yield return For(0.07f); if (!ok) ScreenCapture.CaptureScreenshot(Report + "." + meant + ".png");
                    yield return For(0.25f); _stick = Vector2.zero; ok = m.Events.Skip(from).Any(e => e.Type == StreetEventType.SkillStart && e.Player == 3 && (StreetTrick)e.Value == meant); yield return For(0.2f);
                }
                Check($"the stick {name}: {meant}", ok);
            }
            yield return For(1f);      // the last strip of -film is still being taken
            File.WriteAllText(Report, _log + (_fails == 0 ? "ALL PASS\n" : _fails + " FAILED\n")); Application.Quit();
        }

        IEnumerator Push(float x, float y) { _stick = new Vector2(x, y); yield return For(0.08f); _stick = Vector2.zero; yield return For(0.12f); }

        IEnumerator Start()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; InputSystem.RegisterLayout<StreetTestPad>(); _pad = InputSystem.AddDevice<StreetTestPad>("StreetTestPad"); yield return For(0.5f); var h = Game.Hands; if (Hadaf.Platform.CommandLine.Current.Has("story")) { yield return Story(); yield break; } if (Hadaf.Platform.CommandLine.Current.Has("daily")) { yield return Daily(); yield break; } if (Hadaf.Platform.CommandLine.Current.Has("cup")) { yield return Cup(); yield break; } if (Hadaf.Platform.CommandLine.Current.Has("tricks")) { yield return Tricks(); yield break; } if (Hadaf.Platform.CommandLine.Current.Has("two")) { yield return Two(); yield break; } yield return Real(h); int Count(StreetMatch m, StreetEventType t) => m.Events.Count(e => e.Type == t && e.Side == 0);
            yield return Press(9); /* another pad may be plugged in: a button says this is the one now */ yield return Push(0f, -1f); Check("stick down moves the menu", Game.Row == 1); Check("the pad is in use, and named in the prompts", h.Pad == _pad && h.OnPad && h.Name("pass") == "3"); yield return Push(0f, 1f); Check("stick up moves it back", Game.Row == 0);
            yield return Push(0f, -1f); yield return Press(3); Check("the story opens", Game.Where == "Story"); yield return Press(2); Check("and closes", Game.Where == "Title");
            for (int i = 0; i < 6; i++) yield return Push(0f, -1f); yield return Press(3); Check("the settings open", Game.Where == "Settings"); for (int i = 0; i < 5; i++) yield return Push(0f, -1f);
            { bool had = PlayerPrefs.HasKey("street.sound"); int loud = StreetSound.Loud; float less = (Game.Hud.Locale == "ar" ? 1f : -1f) * (loud > 0 ? 1f : -1f); yield return Push(less, 0f); Check("the sound goes one step", Mathf.Abs(StreetSound.Loud - loud) == 1); yield return Push(-less, 0f); Check("and back", StreetSound.Loud == loud); if (!had) PlayerPrefs.DeleteKey("street.sound"); }
            for (int i = 0; i < 2; i++) yield return Push(0f, -1f); yield return Press(3); Check("the buttons page opens from the settings", Game.Where == "Controls"); yield return Press(2); Check("and goes back to its row", Game.Where == "Settings" && Game.Row == 7); yield return Press(2); Check("the first page again, on the settings", Game.Where == "Title" && Game.Row == 6);
            {
                // A mouse over a row lights it, wherever the page stands.
                var mouse = InputSystem.AddDevice<Mouse>(); Vector2 at = Vector2.zero; for (int x = 40; x < UnityEngine.Screen.width && at == Vector2.zero; x += 40) for (int y = 0; y < UnityEngine.Screen.height; y += 6) if (Game.Hud.Under(new Vector2(x, y), out int r, out _) && r == 1) { at = new Vector2(x, UnityEngine.Screen.height - y); break; }
                for (int i = 0; i < 3; i++) { InputSystem.QueueStateEvent(mouse, new MouseState { position = at, delta = new Vector2(3f, 0f) }); yield return null; } Check($"the mouse lights the row under it {at}", at != Vector2.zero && Game.Row == 1);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at, delta = new Vector2(1f, 0f) }.WithButton(MouseButton.Left)); yield return null; yield return null; yield return For(0.4f); /* the dark comes down first */ Check("a click opens it", Game.Where == "Story"); InputSystem.RemoveDevice(mouse); yield return Press(2); Check("closed again", Game.Where == "Title" && Game.Row == 0);
            }
            yield return Press(3); Check("the line-up is chosen first", Game.Where == "Team" && Game.Row == 0); { int was = Game.LineUp; yield return Push(0f, -1f); bool good = true; for (int i = 0; i < 8; i++) { yield return Push(1f, 0f); good &= StreetMen.Good(Game.LineUp) && (i == 7) == (Game.LineUp == was); } Check("all eight come by, and then it is as it was", good); yield return Push(1f, 0f); }
            yield return Push(0f, 1f); int line = Game.LineUp; yield return Press(3); Check("button 3 starts the match", Game.Where == "Play"); bool right = true; for (int s = 0; s < 4; s++) right &= Game.Match.Players[1 + s].Gift.Equals(StreetMen.Gift(StreetMen.Of(StreetMen.At(line, s)))); Check("with the men he chose", right); yield return For(1f); _down = 1 << 8; yield return For(0.3f); ScreenCapture.CaptureScreenshot(Report + ".early.png"); yield return For(0.3f); _down = 0; yield return For(0.1f);
            foreach (var (name, x, y) in new[] { ("right", 1f, 0f), ("left", -1f, 0f), ("up", 0f, 1f), ("down", 0f, -1f), ("up right", 0.707f, 0.707f), ("down left", -0.707f, -0.707f), ("up left", -0.707f, 0.707f), ("down right", 0.707f, -0.707f) })
            {
                // Someone may knock him about: three tries.
                bool ok = false; for (int i = 0; i < 3 && !ok; i++) { _stick = new Vector2(x, y); yield return For(0.35f); var v = Game.Match.Players[Game.Match.Controlled[0]].Vel; ok = v.X * x + v.Z * y > 1.5f && Mathf.Abs(v.X * y - v.Z * x) < 0.45f * v.Length; } Check("stick " + name + " runs that way", ok); _stick = Vector2.zero;
            }
            _down = 1 << 6; _stick = Vector2.left; float best = 0f; /* with the ball in the hands of his keeper he only walks: not counted */ for (int i = 0, all = 0; i < 90 && all < 600; i += Game.Match.Held ? 0 : 1, all++) { Send(); yield return null; best = Mathf.Max(best, Game.Match.Players[Game.Match.Controlled[0]].Vel.Length); } Check($"button 6 sprints ({best:0.0} m/s)", best > Game.Match.T.Run + 0.3f); _down = 0; _stick = Vector2.zero;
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
