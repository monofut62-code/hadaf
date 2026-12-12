using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Hadaf.InputBridge
{
    /// One button or axis of a generic controller, found by PadSetup.
    [Serializable]
    public sealed class PadBinding
    {
        public string path;     // relative to the device, e.g. "button3" or "z"
        public float rest;      // axis value at rest (buttons: 0)
        public float sign;      // 0 = button (isPressed); +1/-1 = axis direction that counts as pressed
    }

    /// Mapping for a generic (DirectInput/HID) controller that the Input System only knows as a Joystick with
    /// numbered buttons (found 2026-12-12: the user's USB pad VID_0810 PID_0001). Movement is one 2-D control
    /// (stick or hat) with the measured "up" and "right" directions, so swapped or inverted axes work.
    /// Saved per product name under persistent data/input/.
    [Serializable]
    public sealed class PadMapping
    {
        public string product;
        public string move;                  // path of a Vector2Control (stick or hat)
        public Vector2 up, right;            // raw direction of that control when pushed up / right
        public PadBinding pass, shoot, lob, through, sprint, swap, pause, restart;

        public static readonly string[] ButtonSteps = { "pass", "shoot", "lob", "through", "sprint", "swap", "pause", "restart" };

        public PadBinding Get(string step)
        {
            switch (step)
            {
                case "pass": return pass; case "shoot": return shoot; case "lob": return lob; case "through": return through;
                case "sprint": return sprint; case "swap": return swap; case "pause": return pause; default: return restart;
            }
        }

        public void Set(string step, PadBinding b)
        {
            switch (step)
            {
                case "pass": pass = b; break; case "shoot": shoot = b; break; case "lob": lob = b; break; case "through": through = b; break;
                case "sprint": sprint = b; break; case "swap": swap = b; break; case "pause": pause = b; break; default: restart = b; break;
            }
        }

        public bool Complete => !string.IsNullOrEmpty(move) && ButtonSteps.All(s => Get(s) != null && !string.IsNullOrEmpty(Get(s).path));

        public static string ProductOf(InputDevice d) => string.IsNullOrEmpty(d.description.product) ? d.layout : d.description.product;

        public static string FileFor(InputDevice d)
        {
            var sb = new StringBuilder();
            foreach (char c in ProductOf(d)) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            return Path.Combine(Application.persistentDataPath, "input", "pad-" + sb + ".json");
        }

        public static PadMapping Load(InputDevice d)
        {
            string f = FileFor(d);
            if (!File.Exists(f)) return null;
            try { var m = JsonUtility.FromJson<PadMapping>(File.ReadAllText(f)); return m != null && m.Complete ? m : null; }
            catch (Exception e) { Debug.LogWarning("HADAF_PAD unreadable mapping " + f + ": " + e.Message); return null; }
        }

        public string Save(InputDevice d)
        {
            string f = FileFor(d);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllText(f, JsonUtility.ToJson(this, true));
            return f;
        }

        public static bool Down(InputDevice d, PadBinding b)
        {
            if (d == null || b == null || string.IsNullOrEmpty(b.path)) return false;
            var c = d.TryGetChildControl(b.path);
            if (b.sign == 0f) return c is ButtonControl bc && bc.isPressed;
            return c is InputControl<float> f && (f.ReadValue() - b.rest) * b.sign > 0.5f;
        }

        /// Stick in pitch space (x = right, y = up), length at most 1.
        public Vector2 Move(InputDevice d)
        {
            if (d == null || !(d.TryGetChildControl(move) is Vector2Control v)) return Vector2.zero;
            var raw = v.ReadValue();
            var s = new Vector2(Vector2.Dot(raw, right), Vector2.Dot(raw, up));
            return s.magnitude > 1f ? s.normalized : s;
        }

        /// Controls a setup step may bind: buttons and lone axes that are not part of a stick or hat.
        public static List<InputControl> ButtonCandidates(InputDevice d) =>
            d.allControls.Where(c => c is InputControl<float> && !c.synthetic && !c.noisy && !(c is Vector2Control) && !UnderVector2(c)).ToList();

        public static List<Vector2Control> MoveCandidates(InputDevice d) => d.allControls.OfType<Vector2Control>().ToList();

        static bool UnderVector2(InputControl c)
        {
            for (var p = c.parent; p != null && !(p is InputDevice); p = p.parent) if (p is Vector2Control) return true;
            return false;
        }

        public static string RelativePath(InputDevice d, InputControl c) => c.path.Substring(d.path.Length + 1);
    }

    /// Step-by-step controller setup: push up, push right, then press each action button once.
    /// Each step waits until everything is released before it accepts the next input.
    public sealed class PadSetup
    {
        public static readonly string[] Steps = { "up", "right", "pass", "shoot", "lob", "through", "sprint", "swap", "pause", "restart" };

        public readonly InputDevice Device;
        public readonly PadMapping Result;
        public int Step { get; private set; }
        public bool Done => Step >= Steps.Length;
        public string Current => Done ? null : Steps[Step];

        readonly List<InputControl> _buttons;
        readonly float[] _rest;
        readonly List<Vector2Control> _moves;
        readonly HashSet<string> _bound = new HashSet<string>();
        bool _waitRelease = true;

        public PadSetup(InputDevice d)
        {
            Device = d;
            Result = new PadMapping { product = PadMapping.ProductOf(d) };
            _buttons = PadMapping.ButtonCandidates(d);
            _moves = PadMapping.MoveCandidates(d);
            _rest = _buttons.Select(c => c is ButtonControl ? 0f : ((InputControl<float>)c).ReadValue()).ToArray();
            Debug.Log($"HADAF_PAD setup device='{Result.product}' layout={d.layout} interface={d.description.interfaceName} " +
                      $"buttons=[{string.Join(",", _buttons.Select(c => PadMapping.RelativePath(d, c)))}] moves=[{string.Join(",", _moves.Select(c => PadMapping.RelativePath(d, c)))}]");
        }

        bool Active(int i, out float delta)
        {
            var c = _buttons[i];
            delta = ((InputControl<float>)c).ReadValue() - _rest[i];
            return c is ButtonControl b ? b.isPressed : Math.Abs(delta) > 0.6f;
        }

        /// Call once per frame. Returns true when this call finished a step.
        public bool Poll()
        {
            if (Done) return false;
            bool any = false;
            int hit = -1; float hitDelta = 0f;
            for (int i = 0; i < _buttons.Count; i++)
                if (Active(i, out float dv)) { any = true; if (hit < 0 && !_bound.Contains(_buttons[i].path)) { hit = i; hitDelta = dv; } }
            Vector2Control mv = null; Vector2 mval = Vector2.zero;
            foreach (var m in _moves)
            {
                var v = m.ReadValue();
                if (v.magnitude > 0.3f) any = true;
                if (v.magnitude > 0.6f && v.magnitude > mval.magnitude) { mv = m; mval = v; }
            }
            if (_waitRelease) { if (!any) _waitRelease = false; return false; }

            string step = Steps[Step];
            if (step == "up" || step == "right")
            {
                if (mv == null) return false;
                string path = PadMapping.RelativePath(Device, mv);
                if (step == "right" && path != Result.move) return false;     // right must be on the same stick as up
                Result.move = path;
                var dir = mval.normalized;
                if (step == "up") Result.up = dir; else Result.right = dir;
                Debug.Log($"HADAF_PAD {step} -> {path} ({dir.x:0.00},{dir.y:0.00})");
            }
            else
            {
                if (hit < 0) return false;
                var c = _buttons[hit];
                var b = new PadBinding { path = PadMapping.RelativePath(Device, c), rest = c is ButtonControl ? 0f : _rest[hit], sign = c is ButtonControl ? 0f : Math.Sign(hitDelta) };
                Result.Set(step, b);
                _bound.Add(c.path);
                Debug.Log($"HADAF_PAD {step} -> {b.path} sign={b.sign} rest={b.rest:0.00}");
            }
            Step++;
            _waitRelease = true;
            return true;
        }
    }
}
