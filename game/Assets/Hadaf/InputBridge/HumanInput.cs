using Hadaf.Sim;
using Hadaf.Sim.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hadaf.InputBridge
{
    /// Turns keyboard and gamepad state into one quantised PlayerCommand per gameplay tick (M2 P8).
    /// Poll() runs every rendered frame; Next() runs once per simulation tick.
    /// - Presses between two ticks are latched, so a short tap is never lost at any frame rate.
    /// - Shoot charges while held and fires on release: the release tick carries the Shoot bit and the
    ///   charge as Power (the simulation fires actions on the press edge, B-014).
    /// - Directions are pitch space for the broadcast camera: screen right = +X, screen up = +Z.
    ///
    /// Keyboard: WASD/arrows move, Left Shift sprint, J pass, K lofted pass, L through ball, Space shoot (hold to
    /// charge), H standing tackle, N sliding tackle, Q switch player.
    /// Gamepad: left stick move, right trigger sprint, left shoulder switch; with the ball: A pass, B lofted pass,
    /// Y through ball, X shoot; without the ball: A tackle, X slide.
    /// Generic USB/HID controllers (Joystick with numbered buttons) use the same actions through a PadMapping
    /// made by the in-game setup (PadSetup).
    public sealed class HumanInput
    {
        public const float ChargeSeconds = 1.0f;
        public const float StickDeadZone = 0.15f;

        /// Gamepad context: true when the human's team has the ball.
        public bool Attacking;

        /// Generic controller and its mapping (null when none is set up).
        public InputDevice PadDevice;
        public PadMapping Pad;

        ActionButtons _latched;
        bool _muted;

        /// After a menu closes: the button that closed it must not also pass or shoot, so actions stay off
        /// until every action button has been released once. Movement is not affected.
        public void MuteUntilReleased() { _muted = true; _latched = ActionButtons.None; _shootStart = _pendingPower = -1f; }
        bool _padPausePrev, _padRestartPrev, _padPauseEdge, _padRestartEdge;

        bool PadReady => Pad != null && PadDevice != null && PadDevice.added;
        bool PadDown(PadBinding b) => PadReady && PadMapping.Down(PadDevice, b);

        /// Once per frame, before the pause/restart queries: edge detection for the generic controller.
        public void BeginFrame()
        {
            bool p = PadDown(Pad?.pause), r = PadDown(Pad?.restart);
            _padPauseEdge = p && !_padPausePrev; _padRestartEdge = r && !_padRestartPrev;
            _padPausePrev = p; _padRestartPrev = r;
        }
        float _shootStart = -1f, _pendingPower = -1f;

        static bool Down(UnityEngine.InputSystem.Controls.ButtonControl b) => b != null && b.isPressed;
        static bool Pressed(UnityEngine.InputSystem.Controls.ButtonControl b) => b != null && b.wasPressedThisFrame;

        ActionButtons HeldNow(out bool shootDown)
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            ActionButtons h = ActionButtons.None;
            shootDown = false;
            if (kb != null)
            {
                if (kb.leftShiftKey.isPressed) h |= ActionButtons.Sprint;
                if (kb.jKey.isPressed) h |= ActionButtons.Pass;
                if (kb.kKey.isPressed) h |= ActionButtons.LobPass;
                if (kb.lKey.isPressed) h |= ActionButtons.ThroughPass;
                if (kb.hKey.isPressed) h |= ActionButtons.Tackle;
                if (kb.nKey.isPressed) h |= ActionButtons.SlideTackle;
                if (kb.qKey.isPressed) h |= ActionButtons.Switch;
                shootDown |= kb.spaceKey.isPressed;
            }
            if (gp != null)
            {
                if (gp.rightTrigger.ReadValue() > 0.5f) h |= ActionButtons.Sprint;
                if (Down(gp.leftShoulder)) h |= ActionButtons.Switch;
                if (Attacking)
                {
                    if (Down(gp.buttonSouth)) h |= ActionButtons.Pass;
                    if (Down(gp.buttonEast)) h |= ActionButtons.LobPass;
                    if (Down(gp.buttonNorth)) h |= ActionButtons.ThroughPass;
                    shootDown |= Down(gp.buttonWest);
                }
                else
                {
                    if (Down(gp.buttonSouth)) h |= ActionButtons.Tackle;
                    if (Down(gp.buttonWest)) h |= ActionButtons.SlideTackle;
                }
            }
            if (PadReady)
            {
                if (PadDown(Pad.sprint)) h |= ActionButtons.Sprint;
                if (PadDown(Pad.swap)) h |= ActionButtons.Switch;
                if (Attacking)
                {
                    if (PadDown(Pad.pass)) h |= ActionButtons.Pass;
                    if (PadDown(Pad.lob)) h |= ActionButtons.LobPass;
                    if (PadDown(Pad.through)) h |= ActionButtons.ThroughPass;
                    shootDown |= PadDown(Pad.shoot);
                }
                else
                {
                    if (PadDown(Pad.pass)) h |= ActionButtons.Tackle;
                    if (PadDown(Pad.shoot)) h |= ActionButtons.SlideTackle;
                }
            }
            if (_muted)
            {
                if (h == ActionButtons.None && !shootDown) _muted = false;
                h = ActionButtons.None; shootDown = false;
            }
            return h;
        }

        /// Every frame: latch presses and track the shot charge.
        public void Poll(float time)
        {
            _latched |= HeldNow(out bool shootDown) & ~ActionButtons.Sprint;
            if (shootDown && _shootStart < 0f) _shootStart = time;
            if (!shootDown && _shootStart >= 0f) { _pendingPower = Mathf.Clamp01((time - _shootStart) / ChargeSeconds); _shootStart = -1f; }
        }

        /// Current charge 0..1 while Shoot is held (for the HUD), else -1.
        public float Charge(float time) => _shootStart < 0f ? -1f : Mathf.Clamp01((time - _shootStart) / ChargeSeconds);

        public Vector2 Stick()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            Vector2 v = Vector2.zero;
            if (kb != null)
            {
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1f;
            }
            if (gp != null)
            {
                var s = gp.leftStick.ReadValue();
                if (s.magnitude > StickDeadZone) v += s;
            }
            if (PadReady)
            {
                var s = Pad.Move(PadDevice);
                if (s.magnitude > StickDeadZone) v += s;
            }
            return v.magnitude > 1f ? v.normalized : v;
        }

        /// The command for the next tick; clears the latched presses.
        public PlayerCommand Next(byte controller)
        {
            var held = HeldNow(out _) | _latched;
            _latched = ActionButtons.None;
            float power = 0.5f;
            if (_pendingPower >= 0f) { held |= ActionButtons.Shoot; power = _pendingPower; _pendingPower = -1f; }
            var s = Stick();
            return PlayerCommand.FromStick(controller, s.x, s.y, held, power);
        }

        public bool PausePressed()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            return (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && Pressed(gp.startButton)) || _padPauseEdge;
        }

        public bool RestartPressed()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            return (kb != null && kb.rKey.wasPressedThisFrame) || (gp != null && Pressed(gp.selectButton)) || _padRestartEdge;
        }

        public static bool SetupPressed()
        {
            var kb = Keyboard.current;
            return kb != null && kb.f10Key.wasPressedThisFrame;
        }

        public static bool CancelPressed()
        {
            var kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
        }

        public static bool LanguagePressed()
        {
            var kb = Keyboard.current;
            return kb != null && kb.f9Key.wasPressedThisFrame;
        }
    }
}
