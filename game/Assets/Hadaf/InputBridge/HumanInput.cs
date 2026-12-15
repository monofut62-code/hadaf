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
    /// The controls can be changed (InputBinds); these are the original ones.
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
        public void MuteUntilReleased() { _muted = true; _latched = ActionButtons.None; _shootStart = _pendingPower = -1f; _sprintOn = _charging = false; }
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

        static bool Pressed(UnityEngine.InputSystem.Controls.ButtonControl b) => b != null && b.wasPressedThisFrame;

        ActionButtons HeldNow(out bool shootDown)
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            ActionButtons h = ActionButtons.None;
            shootDown = false;
            if (kb != null)
            {
                bool On(string action) => kb[InputBinds.Keys[action]].isPressed;
                if (On("sprint")) h |= ActionButtons.Sprint;
                if (On("pass")) h |= ActionButtons.Pass;
                if (On("lob")) h |= ActionButtons.LobPass;
                if (On("through")) h |= ActionButtons.ThroughPass;
                if (On("tackle")) h |= ActionButtons.Tackle;
                if (On("slide")) h |= ActionButtons.SlideTackle;
                if (On("swap")) h |= ActionButtons.Switch;
                shootDown |= On("shoot");
            }
            if (gp != null)
            {
                bool On(string action) => gp[InputBinds.Pad[action]].isPressed;
                if (On("sprint")) h |= ActionButtons.Sprint;
                if (On("swap")) h |= ActionButtons.Switch;
                if (Attacking)
                {
                    if (On("pass")) h |= ActionButtons.Pass;
                    if (On("lob")) h |= ActionButtons.LobPass;
                    if (On("through")) h |= ActionButtons.ThroughPass;
                    shootDown |= On("shoot");
                }
                else
                {
                    if (On("pass")) h |= ActionButtons.Tackle;
                    if (On("shoot")) h |= ActionButtons.SlideTackle;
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

        // Hold-to-toggle (accessibility): one press starts the sprint and another, or letting the stick go, ends it; one press
        // starts a shot's power and the next one shoots.
        bool _sprintWas, _sprintOn, _shootWas, _charging; float _hadBall;

        ActionButtons WithSprint(ActionButtons h) => !InputBinds.SprintToggle ? h : _sprintOn ? h | ActionButtons.Sprint : h & ~ActionButtons.Sprint;

        /// Every frame: latch presses and track the shot charge.
        public void Poll(float time)
        {
            var now = HeldNow(out bool shootDown);
            bool sprint = (now & ActionButtons.Sprint) != 0;
            if (sprint && !_sprintWas) _sprintOn = !_sprintOn;
            if (Stick() == Vector2.zero) _sprintOn = false;
            _sprintWas = sprint;
            if (InputBinds.ShotToggle)
            {
                if (shootDown && !_shootWas) _charging = !_charging;
                _shootWas = shootDown;
                if (Attacking) _hadBall = time;
                else if (_charging && time - _hadBall > 0.4f) { _charging = false; _shootStart = -1f; }      // the ball is lost: no shot comes of it
                shootDown = _charging;
            }
            _latched |= now & ~ActionButtons.Sprint;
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
                if (kb[InputBinds.Keys["right"]].isPressed || kb.rightArrowKey.isPressed) v.x += 1f;
                if (kb[InputBinds.Keys["left"]].isPressed || kb.leftArrowKey.isPressed) v.x -= 1f;
                if (kb[InputBinds.Keys["up"]].isPressed || kb.upArrowKey.isPressed) v.y += 1f;
                if (kb[InputBinds.Keys["down"]].isPressed || kb.downArrowKey.isPressed) v.y -= 1f;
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
            var held = WithSprint(HeldNow(out _)) | _latched;
            _latched = ActionButtons.None;
            float power = 0.5f;
            if (_pendingPower >= 0f) { held |= ActionButtons.Shoot; power = _pendingPower; _pendingPower = -1f; }
            var s = Stick();
            return PlayerCommand.FromStick(controller, s.x, s.y, held, power);
        }

        public bool PausePressed()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            return (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && Pressed(gp[InputBinds.Pad["pause"]])) || _padPauseEdge;
        }

        public static bool CameraPressed()
        {
            var kb = Keyboard.current; var gp = Gamepad.current;
            return (kb != null && Pressed(kb[InputBinds.Keys["camera"]])) || (gp != null && Pressed(gp[InputBinds.Pad["camera"]]));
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
