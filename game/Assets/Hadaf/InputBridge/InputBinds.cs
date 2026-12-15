using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Hadaf.InputBridge
{
    /// The controls of the keyboard and of a standard gamepad (M5 P9). The names are those of the settings file.
    /// Not here, because they never change: the arrow keys (they always move too), Esc, the F keys and the left stick.
    /// A generic controller has its own setup instead (PadSetup).
    public static class InputBinds
    {
        public static readonly Dictionary<string, Key> Keys = new Dictionary<string, Key>
        {
            ["up"] = Key.W, ["down"] = Key.S, ["left"] = Key.A, ["right"] = Key.D, ["sprint"] = Key.LeftShift, ["pass"] = Key.J, ["lob"] = Key.K, ["through"] = Key.L,
            ["shoot"] = Key.Space, ["tackle"] = Key.H, ["slide"] = Key.N, ["swap"] = Key.Q, ["camera"] = Key.C,
        };
        public static readonly Dictionary<string, GamepadButton> Pad = new Dictionary<string, GamepadButton>
        {
            ["pass"] = GamepadButton.South, ["shoot"] = GamepadButton.West, ["lob"] = GamepadButton.East, ["through"] = GamepadButton.North, ["sprint"] = GamepadButton.RightTrigger,
            ["swap"] = GamepadButton.LeftShoulder, ["camera"] = GamepadButton.RightStick, ["pause"] = GamepadButton.Start,
        };
        /// One press starts and another ends what otherwise needs a button held.
        public static bool SprintToggle, ShotToggle;

        /// A name this version does not know leaves the control as it was.
        public static void Set(string action, string control, bool pad)
        {
            if (pad) { if (Enum.TryParse(control, out GamepadButton b) && Pad.ContainsKey(action)) Pad[action] = b; }
            else if (Enum.TryParse(control, out Key k) && Keys.ContainsKey(action)) Keys[action] = k;
        }

        // ---- choosing a control

        static readonly HashSet<Key> Reserved = new HashSet<Key>
        {
            Key.None, Key.Escape, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.LeftMeta, Key.RightMeta, Key.ContextMenu, Key.PrintScreen,
            Key.CapsLock, Key.NumLock, Key.ScrollLock, Key.Pause,
            Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8, Key.F9, Key.F10, Key.F11, Key.F12,
        };
        static readonly GamepadButton[] Choice =
        {
            GamepadButton.South, GamepadButton.East, GamepadButton.West, GamepadButton.North, GamepadButton.LeftShoulder, GamepadButton.RightShoulder,
            GamepadButton.LeftTrigger, GamepadButton.RightTrigger, GamepadButton.LeftStick, GamepadButton.RightStick, GamepadButton.Start, GamepadButton.Select,
        };
        /// GamepadButton has several names for one button (A, Cross, South); these are the ones saved.
        static readonly string[] ChoiceNames = { "South", "East", "West", "North", "LeftShoulder", "RightShoulder", "LeftTrigger", "RightTrigger", "LeftStick", "RightStick", "Start", "Select" };

        public static bool AnyDown(bool pad)
        {
            if (!pad) return Keyboard.current != null && Keyboard.current.anyKey.isPressed;
            var gp = Gamepad.current;
            return gp != null && Choice.Any(b => gp[b].isPressed);
        }

        /// The control pressed in this frame that an action may have, or null.
        public static string Pressed(bool pad)
        {
            if (pad)
            {
                var gp = Gamepad.current;
                if (gp != null) for (int i = 0; i < Choice.Length; i++) if (gp[Choice[i]].wasPressedThisFrame) return ChoiceNames[i];
                return null;
            }
            var kb = Keyboard.current;
            if (kb != null) foreach (var k in kb.allKeys) if (k != null && k.wasPressedThisFrame && !Reserved.Contains(k.keyCode)) return k.keyCode.ToString();
            return null;
        }

        // ---- names to show

        /// The character printed on the key, by the keyboard's own layout, or the key's name.
        public static string KeyName(Key k)
        {
            var kb = Keyboard.current;
            string shown = kb != null && k != Key.None && k != Key.Space ? kb[k].displayName : null;
            if (!string.IsNullOrEmpty(shown) && shown.Length == 1 && !char.IsWhiteSpace(shown[0])) return shown.ToUpperInvariant();
            string name = k.ToString();
            if (name.StartsWith("Digit", StringComparison.Ordinal)) return name.Substring(5);
            if (name.StartsWith("Numpad", StringComparison.Ordinal)) return "Num " + name.Substring(6);
            if (k == Key.LeftShift) return "Shift";
            var sb = new StringBuilder();
            foreach (char c in name) { if (char.IsUpper(c) && sb.Length > 0) sb.Append(' '); sb.Append(c); }
            return sb.ToString();
        }

        /// Null for the four face buttons: they are shown by their place (UiGlyph), which is right for every make.
        public static string PadName(string control)
        {
            switch (control)
            {
                case "LeftShoulder": return "L1"; case "RightShoulder": return "R1"; case "LeftTrigger": return "L2"; case "RightTrigger": return "R2";
                case "LeftStick": return "L3"; case "RightStick": return "R3"; case "Start": case "Select": return control; default: return null;
            }
        }

        /// What the hint lines of the match call each action's key; "move" is the four movement keys together.
        public static (string, object)[] Names()
        {
            var move = new[] { "up", "left", "down", "right" }.Select(a => KeyName(Keys[a])).ToArray();
            var list = Keys.Where(k => k.Key.Length > 0).Select(k => (k.Key, (object)KeyName(k.Value))).ToList();
            list.Add(("move", string.Join(move.All(m => m.Length == 1) ? "" : "/", move)));
            return list.ToArray();
        }
    }
}
