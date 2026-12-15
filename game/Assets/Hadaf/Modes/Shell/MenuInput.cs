using System.Collections.Generic;
using Hadaf.InputBridge;
using Hadaf.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadaf.Modes
{
    /// Turns the keyboard, a standard gamepad and a generic controller (through its PadMapping) into NavCommands.
    /// Poll runs every frame, also while no menu is open, so a button already held when a menu opens is not a press.
    /// A held direction repeats. Keyboard: arrows or WASD, Enter or Space, Esc or Backspace, Q and E for pages.
    /// Pads: stick or D-pad, bottom button, right button, shoulders (generic pad: L1 and R2, the ones its setup maps).
    public sealed class MenuInput
    {
        const float FirstRepeat = 0.4f, NextRepeat = 0.12f, StickOn = 0.6f, StickOff = 0.4f;
        const int Commands = 8;

        public InputDevice PadDevice;
        public PadMapping Pad;
        /// The device used last; the button hints follow it.
        public InputKind Kind { get; private set; } = InputKind.Keyboard;
        public readonly List<NavCommand> Pressed = new List<NavCommand>();
        /// Start (pads only): opens the game from the title and closes the pause menu.
        public bool Start { get; private set; }
        /// Any key or button at all, for the title screen.
        public bool Any { get; private set; }

        readonly bool[] _kb = new bool[Commands], _pad = new bool[Commands], _was = new bool[Commands];
        readonly float[] _next = new float[Commands];
        bool _startWas, _anyWas;
        Vector2Int _stickDir;

        public void Poll(float now)
        {
            Pressed.Clear();
            for (int i = 0; i < Commands; i++) _kb[i] = _pad[i] = false;
            bool start = false, any = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                _kb[(int)NavCommand.Up] = kb.upArrowKey.isPressed || kb.wKey.isPressed;
                _kb[(int)NavCommand.Down] = kb.downArrowKey.isPressed || kb.sKey.isPressed;
                _kb[(int)NavCommand.Left] = kb.leftArrowKey.isPressed || kb.aKey.isPressed;
                _kb[(int)NavCommand.Right] = kb.rightArrowKey.isPressed || kb.dKey.isPressed;
                _kb[(int)NavCommand.Submit] = kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed;
                _kb[(int)NavCommand.Cancel] = kb.escapeKey.isPressed || kb.backspaceKey.isPressed;
                _kb[(int)NavCommand.PrevTab] = kb.qKey.isPressed;
                _kb[(int)NavCommand.NextTab] = kb.eKey.isPressed;
                any |= kb.anyKey.isPressed;
            }

            Vector2 stick = Vector2.zero;
            var gp = Gamepad.current;
            if (gp != null)
            {
                stick += gp.leftStick.ReadValue() + gp.dpad.ReadValue();
                _pad[(int)NavCommand.Submit] |= gp.buttonSouth.isPressed;
                _pad[(int)NavCommand.Cancel] |= gp.buttonEast.isPressed;
                _pad[(int)NavCommand.PrevTab] |= gp.leftShoulder.isPressed;
                _pad[(int)NavCommand.NextTab] |= gp.rightShoulder.isPressed;
                start |= gp.startButton.isPressed;
                any |= gp.buttonNorth.isPressed || gp.buttonWest.isPressed;
            }
            if (Pad != null && PadDevice != null && PadDevice.added)
            {
                stick += Pad.Move(PadDevice);
                _pad[(int)NavCommand.Submit] |= PadMapping.Down(PadDevice, Pad.pass);
                _pad[(int)NavCommand.Cancel] |= PadMapping.Down(PadDevice, Pad.lob);
                _pad[(int)NavCommand.PrevTab] |= PadMapping.Down(PadDevice, Pad.swap);
                _pad[(int)NavCommand.NextTab] |= PadMapping.Down(PadDevice, Pad.sprint);
                start |= PadMapping.Down(PadDevice, Pad.pause);
                any |= PadMapping.Down(PadDevice, Pad.shoot) || PadMapping.Down(PadDevice, Pad.through);
            }
            // One direction at a time (the stronger axis), with a gap between on and off so a worn stick does not flicker.
            float strong = Mathf.Max(Mathf.Abs(stick.x), Mathf.Abs(stick.y));
            if (strong < StickOff) _stickDir = Vector2Int.zero;
            else if (strong > StickOn) _stickDir = Mathf.Abs(stick.x) > Mathf.Abs(stick.y) ? new Vector2Int(stick.x > 0f ? 1 : -1, 0) : new Vector2Int(0, stick.y > 0f ? 1 : -1);
            _pad[(int)NavCommand.Up] = _stickDir.y > 0; _pad[(int)NavCommand.Down] = _stickDir.y < 0;
            _pad[(int)NavCommand.Left] = _stickDir.x < 0; _pad[(int)NavCommand.Right] = _stickDir.x > 0;

            for (int i = 0; i < Commands; i++)
            {
                bool down = _kb[i] || _pad[i];
                any |= down;
                if (down && !_was[i])
                {
                    Pressed.Add((NavCommand)i); _next[i] = now + FirstRepeat;
                    Kind = _pad[i] ? InputKind.Pad : InputKind.Keyboard;
                }
                else if (down && i <= (int)NavCommand.Right && now >= _next[i]) { Pressed.Add((NavCommand)i); _next[i] = now + NextRepeat; }
                _was[i] = down;
            }
            any |= start;
            Start = start && !_startWas; _startWas = start;
            Any = any && !_anyWas; _anyWas = any;
            if (Start) Kind = InputKind.Pad;
        }
    }
}
