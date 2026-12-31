using System.Collections.Generic;
using System.Linq;
using Hadaf.InputBridge;
using Hadaf.Sim.Street;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Hadaf.Street
{
    /// The keys and the pad's buttons, all of them the player's to choose. Any pad will do: an Xbox or PlayStation one that Windows knows, or a plain
    /// USB one with numbered buttons; each make keeps its own choices. Kept in PlayerPrefs under street.key.* and street.pad.<make>.*
    public sealed class StreetControls
    {
        public static readonly string[] Ways = { "up", "down", "left", "right" }, Actions = { "pass", "shoot", "lob", "skill", "sprint", "switch", "ignite", "pause" };
        static readonly StreetButtons[] Bits = { StreetButtons.Pass, StreetButtons.Shoot, StreetButtons.Lob, StreetButtons.Skill, StreetButtons.Sprint, StreetButtons.Switch, StreetButtons.Ignite, 0 };
        static readonly Dictionary<string, Key> KeysAtFirst = new Dictionary<string, Key>
        {
            ["up"] = Key.W, ["down"] = Key.S, ["left"] = Key.A, ["right"] = Key.D, ["pass"] = Key.J, ["shoot"] = Key.Space, ["lob"] = Key.K, ["skill"] = Key.L, ["sprint"] = Key.LeftShift, ["switch"] = Key.Q, ["ignite"] = Key.E, ["pause"] = Key.P,
        };
        // Numbered buttons as the common USB pads have them: 1 to 4 round the right thumb from the top, 5 and 6 the lower shoulders, 7 and 8 the upper ones, 10 start.
        static readonly string[] Known = { "buttonSouth", "buttonWest", "buttonNorth", "buttonEast", "rightTrigger", "leftShoulder", "rightShoulder", "start" }, Numbered = { "button3", "button4", "trigger", "button2", "button6", "button7", "button8", "button10" };

        readonly Dictionary<string, Key> _keys = new Dictionary<string, Key>(); readonly Dictionary<string, PadBinding> _pad = new Dictionary<string, PadBinding>(); string _move; Vector2 _up = Vector2.up, _right = Vector2.right;
        readonly bool[] _was = new bool[16], _is = new bool[16]; Vector2 _navWas, _nav; float _repeat;
        /// The pad in use, or null; whether it, and not the keyboard, was touched last (for the prompts).
        public InputDevice Pad { get; private set; } public bool OnPad { get; private set; }
        /// The pad in use was pulled out this frame.
        public bool Lost { get; private set; }

        // Of two people on one computer: one has the keyboard and no pad, or one pad and no keyboard.
        readonly bool _keysToo = true, _padToo = true; StreetControls _other;
        /// Keeps the pad it has although another one is touched: while two play, each has his own.
        public bool Still; bool _new;
        public static bool Pads(InputDevice d) => IsPad(d);
        /// pad null: the keyboard alone. If his pad is pulled out he takes up the next one that is not the other's.
        public StreetControls(InputDevice pad, StreetControls other) : this() { _keysToo = pad == null; _padToo = pad != null; _other = other; if (other != null) other._other = this; Still = _new = true; if (pad != null) { Use(pad); OnPad = true; } }

        public StreetControls() { foreach (var k in KeysAtFirst) _keys[k.Key] = System.Enum.TryParse(PlayerPrefs.GetString("street.key." + k.Key, ""), out Key x) && x != Key.None ? x : k.Value; }

        // ------------------------------------------------------------------ the pad
        static bool IsPad(InputDevice d) => d is Gamepad || d is Joystick;
        string Slot(string what) => "street.pad." + PadMapping.ProductOf(Pad) + "." + what;

        void Use(InputDevice d)
        {
            Pad = d; _pad.Clear(); _move = null; _right = Vector2.right; if (d == null) return;
            // Unity has already turned a plain USB stick the right way up (HID.cs, "invert"): pushed up it is +1, as on every other pad.
            _up = Vector2.up;
            for (int i = 0; i < Actions.Length; i++)
            {
                var b = JsonUtility.FromJson<PadBinding>(PlayerPrefs.GetString(Slot(Actions[i]), "{}")); if (string.IsNullOrEmpty(b?.path)) b = new PadBinding { path = d is Gamepad ? Known[i] : Numbered[i] };
                if (b.path == "trigger" && d.TryGetChildControl("trigger") == null) b.path = "button1";
                _pad[Actions[i]] = b;
            }
            var m = JsonUtility.FromJson<PadMapping>(PlayerPrefs.GetString(Slot("way"), PlayerPrefs.GetString(Slot("stick"), "{}")));
            // Kept by parts 9 and 10, which took up for down: a stick that is only upside down is not believed. Turned round on purpose since then, it is under "way".
            bool old = !PlayerPrefs.HasKey(Slot("way")) && m != null && m.move == "stick" && m.up.y < -0.7f && m.right.x > 0.7f;
            if (!old && m != null && !string.IsNullOrEmpty(m.move) && PadMapping.AxesIndependent(m.up, m.right)) { _move = m.move; _up = m.up; _right = m.right; }
            Debug.Log($"HADAF_PAD using '{PadMapping.ProductOf(d)}' layout={d.layout} controls=[{string.Join(" ", d.allControls.Where(c => c is InputControl<float> && !c.synthetic).Select(c => PadMapping.RelativePath(d, c) + "=" + ((InputControl<float>)c).ReadValue().ToString("0.00")))}]");
        }

        static bool Busy(InputDevice d)
        {
            if (!d.wasUpdatedThisFrame) return false; foreach (var c in d.allControls) if (c is ButtonControl b && !c.synthetic && b.isPressed) return true; return false;
        }

        /// Once a frame, before anything is asked.
        public void Begin(float dt)
        {
            Lost = false; bool taken = false; if (Pad != null && !Pad.added) { Use(null); Lost = true; }
            foreach (var d in InputSystem.devices) if (_padToo && IsPad(d) && d != Pad && (Pad == null || !Still && Busy(d)) && (_other == null || _other.Pad != d)) { Use(d); taken = true; break; }
            System.Array.Copy(_is, _was, _is.Length); for (int i = 0; i < Actions.Length; i++) _is[i] = Pressed(Actions[i]) || PadMapping.Down(Pad, Of(Actions[i]));
            for (int i = 0; i < Ways.Length; i++) _is[Actions.Length + i] = Pressed(Ways[i]);
            // Another pad is taken up while something on it is held: only what was pressed this very frame is new.
            if (taken) for (int i = 0; i < Actions.Length; i++) if (Of(Actions[i]) is PadBinding b && Pad.TryGetChildControl(b.path) is ButtonControl c && c.isPressed && !c.wasPressedThisFrame) _was[i] = true;
            if (_new) { System.Array.Copy(_is, _was, _is.Length); _new = false; }      // held since before he sat down: the start that ended the pause does not begin another
            var s = PadStick(); if (s.magnitude > 0.5f || Pad != null && Actions.Any(a => PadMapping.Down(Pad, Of(a)))) OnPad = true; else if (_keysToo && Keyboard.current != null && Keyboard.current.anyKey.isPressed) OnPad = false;
            _navWas = _nav; _nav = Stick(); _nav = Mathf.Abs(_nav.x) > Mathf.Abs(_nav.y) ? new Vector2(Mathf.Abs(_nav.x) > 0.5f ? Mathf.Sign(_nav.x) : 0f, 0f) : new Vector2(0f, Mathf.Abs(_nav.y) > 0.5f ? Mathf.Sign(_nav.y) : 0f);
            _repeat = _nav == _navWas ? _repeat - dt : 0.38f;
        }

        PadBinding Of(string a) => _pad.TryGetValue(a, out var b) ? b : null;
        bool Pressed(string a) => _keysToo && Keyboard.current != null && Keyboard.current[_keys[a]].isPressed;
        bool Raw(Key k) => _keysToo && Keyboard.current != null && Keyboard.current[k].isPressed;
        public static bool Tapped(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame;

        Vector2 PadStick()
        {
            if (Pad == null) return Vector2.zero; if (Pad is Gamepad g && _move == null) { var d = g.dpad.ReadValue(); return d.sqrMagnitude > 0.1f ? d : Dead(g.leftStick.ReadValue()); }
            var c = (_move != null ? Pad.TryGetChildControl(_move) : Pad.TryGetChildControl("stick")) as Vector2Control; var v = Vector2.zero;
            if (c != null) { var raw = c.ReadValue(); v = Dead(new Vector2(Vector2.Dot(raw, _right), Vector2.Dot(raw, _up))); }
            if (v == Vector2.zero && _move != "hat" && Pad.TryGetChildControl("hat") is Vector2Control h) v = h.ReadValue();
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }
        // Cheap sticks do not rest quite in the middle, nor reach quite the edge.
        static Vector2 Dead(Vector2 v) { float l = v.magnitude; return l < 0.22f ? Vector2.zero : v / l * Mathf.Clamp01((l - 0.22f) / 0.66f); }

        public Vector2 Stick()
        {
            var v = PadStick(); if (v != Vector2.zero) return v; bool K(string a, Key arrow) => Pressed(a) || Raw(arrow);
            v = new Vector2((K("right", Key.RightArrow) ? 1 : 0) - (K("left", Key.LeftArrow) ? 1 : 0), (K("up", Key.UpArrow) ? 1 : 0) - (K("down", Key.DownArrow) ? 1 : 0)); return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        public StreetButtons Buttons() { var b = StreetButtons.None; for (int i = 0; i < Bits.Length; i++) if (_is[i]) b |= Bits[i]; return b; }
        bool Down(string a) { int i = System.Array.IndexOf(Actions, a); return _is[i] && !_was[i]; }

        // ------------------------------------------------------------------ menus
        /// A step in the menu: up or down in y, left or right in x; repeats while held.
        public Vector2Int Nav() { if (_nav == Vector2.zero || _nav == _navWas && _repeat > 0f) return Vector2Int.zero; if (_nav == _navWas) _repeat = 0.11f; return new Vector2Int((int)_nav.x, (int)_nav.y); }
        /// Enter, the pass button, or a pad's start.
        public bool Ok => _keysToo && (Tapped(Key.Enter) || Tapped(Key.NumpadEnter)) || Down("pass") || Down("pause");
        public bool Back => Tapped(Key.Escape) || (Down("skill") || Down("shoot")) && !Ok;
        public bool Pause => _keysToo && Tapped(Key.Escape) || Down("pause") || Lost;
        /// Start, and nothing else: in the pause it goes on playing.
        public bool Resume => Down("pause");
        public bool AnyAction => Ok || Down("shoot") || Down("skill") || Down("lob") || _keysToo && Tapped(Key.Escape);

        // ------------------------------------------------------------------ names
        /// With an Arabic layout on, the key is called by its Latin letter: that one is printed on every keyboard here.
        public string KeyName(string a) { string n = InputBinds.KeyName(_keys[a]); return n.Length == 1 && n[0] > 0x2FF ? _keys[a].ToString() : n; }
        /// "" when there is no pad; a numbered button is just its number.
        public string PadName(string a)
        {
            var b = Of(a); if (b == null) return ""; string p = b.path;
            // The common twelve-button copy of a PlayStation pad: called by what is printed on it.
            if (PadProduct == "USB Gamepad" || AsPrinted) { int i = System.Array.IndexOf(Printed, p); if (i >= 0) return Marks[i]; }
            switch (p) { case "buttonSouth": return "A"; case "buttonEast": return "B"; case "buttonWest": return "X"; case "buttonNorth": return "Y"; case "leftShoulder": return "LB"; case "rightShoulder": return "RB"; case "leftTrigger": return "LT"; case "rightTrigger": return "RT"; case "start": return "Start"; case "select": return "Select"; case "trigger": return "1"; }
            return p.StartsWith("button") ? p.Substring(6) : p.ToUpperInvariant() + (b.sign > 0f ? "+" : b.sign < 0f ? "-" : "");
        }
        /// For a picture of the page only: call the test's pad by those marks too.
        public bool AsPrinted;
        static readonly string[] Printed = { "trigger", "button2", "button3", "button4", "button5", "button6", "button7", "button8", "button9", "button10" }, Marks = { "<size=160%>△</size>", "<size=160%>○</size>", "✕", "<size=160%>□</size>", "L2", "R2", "L1", "R1", "Select", "Start" };
        /// What to press now for an action, on whichever the player is using.
        public string Name(string a) => !_keysToo ? PadName(a) : OnPad && PadName(a) != "" ? PadName(a) : KeyName(a);
        public string PadProduct => Pad == null ? "" : PadMapping.ProductOf(Pad).Trim();

        // ------------------------------------------------------------------ choosing
        /// What is being waited for: an action's name, "up" or "right" of a pad's stick, or null.
        public string Asking { get; private set; } public bool AskingPad { get; private set; } bool _wait; List<InputControl> _cand; float[] _rest; string _stickPath; Vector2 _stickUp;

        public void Ask(string a, bool pad)
        {
            if (pad && Pad == null) return; Asking = a; AskingPad = pad; _wait = true; if (!pad) return;
            _cand = PadMapping.ButtonCandidates(Pad); _rest = new float[_cand.Count];
        }
        public void StopAsking() => Asking = null;

        static readonly HashSet<Key> Never = new HashSet<Key> { Key.None, Key.Escape, Key.Enter, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.LeftMeta, Key.RightMeta, Key.F9, Key.F10 };

        /// Once a frame while asking. What was held when the question came is let go first.
        public void Listen()
        {
            if (Asking == null) return; if (Tapped(Key.Escape) || AskingPad && (Pad == null || !Pad.added)) { Asking = null; return; }
            if (!AskingPad)
            {
                var kb = Keyboard.current; if (kb == null) return; if (_wait) { if (!kb.anyKey.isPressed && !(Pad != null && Busy(Pad))) _wait = false; return; }
                foreach (var k in kb.allKeys) if (k != null && k.wasPressedThisFrame && !Never.Contains(k.keyCode)) { SetKey(Asking, k.keyCode); Asking = null; return; }
                return;
            }
            var moves = PadMapping.MoveCandidates(Pad);
            if (_wait)
            {
                if (moves.Any(m => m.ReadValue().magnitude > 0.4f) || _cand.Any(c => c is ButtonControl b && b.isPressed)) return;
                for (int i = 0; i < _cand.Count; i++) _rest[i] = _cand[i] is ButtonControl ? 0f : ((InputControl<float>)_cand[i]).ReadValue(); _wait = false; return;
            }
            if (Asking == "up" || Asking == "right")
            {
                var m = moves.OrderByDescending(x => x.ReadValue().magnitude).FirstOrDefault(); if (m == null || m.ReadValue().magnitude < 0.6f) return; var v = m.ReadValue().normalized; string path = PadMapping.RelativePath(Pad, m); _wait = true;
                if (Asking == "up") { _stickPath = path; _stickUp = v; Asking = "right"; return; }
                if (path != _stickPath || !PadMapping.AxesIndependent(_stickUp, v)) return;      // not across the first: asked again
                _move = path; _up = _stickUp; _right = v; PlayerPrefs.SetString(Slot("way"), JsonUtility.ToJson(new PadMapping { move = _move, up = _up, right = _right })); PlayerPrefs.Save(); Asking = null; return;
            }
            for (int i = 0; i < _cand.Count; i++)
            {
                float v = ((InputControl<float>)_cand[i]).ReadValue() - _rest[i]; bool button = _cand[i] is ButtonControl; if (button ? !((ButtonControl)_cand[i]).isPressed : Mathf.Abs(v) < 0.6f) continue;
                SetPad(Asking, new PadBinding { path = PadMapping.RelativePath(Pad, _cand[i]), rest = _rest[i], sign = button ? 0f : Mathf.Sign(v) }); Asking = null; return;
            }
        }

        /// The action that had it takes over what this one had: no control does two things, none is left without.
        void SetKey(string a, Key k)
        {
            foreach (var o in _keys.Keys.ToList()) if (o != a && _keys[o] == k) { _keys[o] = _keys[a]; PlayerPrefs.SetString("street.key." + o, _keys[o].ToString()); }
            _keys[a] = k; PlayerPrefs.SetString("street.key." + a, k.ToString()); PlayerPrefs.Save();
        }
        void SetPad(string a, PadBinding b)
        {
            foreach (var o in Actions) if (o != a && _pad[o].path == b.path && _pad[o].sign == b.sign) { _pad[o] = _pad[a]; PlayerPrefs.SetString(Slot(o), JsonUtility.ToJson(_pad[o])); }
            _pad[a] = b; PlayerPrefs.SetString(Slot(a), JsonUtility.ToJson(b)); PlayerPrefs.Save();
        }

        public void Reset()
        {
            foreach (var k in KeysAtFirst) { _keys[k.Key] = k.Value; PlayerPrefs.DeleteKey("street.key." + k.Key); }
            if (Pad != null) { foreach (var a in Actions) PlayerPrefs.DeleteKey(Slot(a)); PlayerPrefs.DeleteKey(Slot("stick")); PlayerPrefs.DeleteKey(Slot("way")); Use(Pad); } PlayerPrefs.Save();
        }
    }
}
