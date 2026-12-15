using UnityEngine;

namespace Hadaf.CameraRig
{
    /// M4 match cameras. Reads presentation state only (the ball and player transforms); never the simulation.
    ///   Broadcast  the main TV view: high on the near side under the roof, pans along the pitch (the M2 view,
    ///              now with look-ahead on the ball's travel and damped motion)
    ///   Tele       the wide view: higher, from in front of the roof edge, most of the pitch in frame
    ///   Dynamic    low and close, follows the ball up and down the pitch
    ///   EndToEnd   behind the play, looking toward the goal the focus team attacks
    ///   Pro        behind the controlled player, looking where his team attacks
    ///   GoalLine   replays only: just behind the net (in front of the boards), looking back at the ball
    ///   Penalty    the shootout: behind the taker and a little to his right, the whole goal in frame (does not follow the ball)
    /// Motion is damped in real (unscaled) time, so the cameras keep working in pause, slow motion and replays.
    [RequireComponent(typeof(Camera))]
    public sealed class BroadcastCamera : MonoBehaviour
    {
        public enum CamMode { Broadcast, Tele, Dynamic, EndToEnd, Pro, GoalLine, Penalty }
        /// The modes the player can cycle through (GoalLine is for replays, Penalty for shootouts).
        public static readonly CamMode[] Selectable = { CamMode.Broadcast, CamMode.Tele, CamMode.Dynamic, CamMode.EndToEnd, CamMode.Pro };

        public Transform Target;                 // the ball
        public Transform Focus;                  // the controlled player (Pro), falls back to the ball
        public float AttackDir = 1f;             // +1: the focus team attacks toward +X
        public float GoalX = 52.5f;              // GoalLine: the goal to stand behind (its x)
        public CamMode Mode = CamMode.Broadcast;
        public float FieldOfView = 32f;          // Broadcast's field of view (the others have their own)
        public float HalfLength = 52.5f, HalfWidth = 34f;

        Camera _cam;
        Vector3 _pos, _posVel, _look, _lookVel, _ballVel, _lastBall;
        float _fov, _fovVel;
        bool _init;

        void Awake()
        {
            _cam = GetComponent<Camera>();
            _cam.fieldOfView = FieldOfView; _cam.farClipPlane = 600f; _cam.nearClipPlane = 0.3f;
        }

        /// Jump straight to the current mode's view on the next frame (a cut, not a move).
        public void Cut() => _init = false;

        public void SetMode(CamMode m) { if (m != Mode) { Mode = m; Cut(); } }

        public CamMode Next()
        {
            int i = System.Array.IndexOf(Selectable, Mode);
            SetMode(Selectable[(i + 1 + Selectable.Length) % Selectable.Length]);
            return Mode;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            var ball = Target ? Target.position : Vector3.zero;
            if (_init && dt > 1e-5f)
            {
                var v = (ball - _lastBall) / dt; v.y = 0f;
                if (v.magnitude > 60f) v = Vector3.zero;                 // a teleport (restart, replay jump), not travel
                _ballVel = Vector3.Lerp(_ballVel, v, 1f - Mathf.Exp(-3f * dt));
            }
            else if (!_init) _ballVel = Vector3.zero;
            _lastBall = ball;
            var ahead = ball + Vector3.ClampMagnitude(_ballVel * 0.4f, 8f);
            ahead.y = 0f;

            Vector3 pos, look; float fov, smooth;
            switch (Mode)
            {
                case CamMode.Tele:
                {
                    float x = Mathf.Clamp(ahead.x, -16f, 16f);
                    pos = new Vector3(x, 33f, -HalfWidth - 22f); look = new Vector3(x * 1.1f, 0f, 4f);
                    fov = 54f; smooth = 0.7f; break;
                }
                case CamMode.Dynamic:
                {
                    float x = Mathf.Clamp(ahead.x, -HalfLength + 2f, HalfLength - 2f);
                    pos = new Vector3(x, 11f, Mathf.Clamp(ahead.z - 24f, -HalfWidth - 10f, 6f)); look = new Vector3(ahead.x, 0.5f, ahead.z + 3f);
                    fov = 42f; smooth = 0.35f; break;
                }
                case CamMode.EndToEnd:
                {
                    float d = Mathf.Sign(AttackDir);
                    float x = Mathf.Clamp(ahead.x - d * 30f, -HalfLength - 11f, HalfLength + 11f);
                    pos = new Vector3(x, 16f, ahead.z * 0.6f); look = new Vector3(ahead.x + d * 14f, 0f, ahead.z * 0.85f);
                    fov = 46f; smooth = 0.4f; break;
                }
                case CamMode.Pro:
                {
                    float d = Mathf.Sign(AttackDir);
                    var f = Focus ? Focus.position : ball; f.y = 0f;
                    pos = new Vector3(f.x - d * 10f, 5f, f.z * 0.9f); look = new Vector3(f.x + d * 12f, 0.5f, f.z);
                    fov = 50f; smooth = 0.25f; break;
                }
                case CamMode.GoalLine:
                {
                    float s = Mathf.Sign(GoalX);
                    pos = new Vector3(GoalX + s * 2.9f, 3.2f, Mathf.Clamp(ball.z * 0.3f, -6f, 6f)); look = ball;   // just behind the net, in front of the boards
                    fov = 40f; smooth = 0.15f; break;
                }
                case CamMode.Penalty:
                {
                    float s = Mathf.Sign(GoalX);
                    pos = new Vector3(GoalX - s * 23.5f, 3.6f, -1.3f * s); look = new Vector3(GoalX - s * 4f, 0.75f, -0.15f * s);
                    fov = 25f; smooth = 0.2f; break;
                }
                default:
                {
                    float x = Mathf.Clamp(ahead.x, -30f, 30f);
                    pos = new Vector3(x, 24f, -62f); look = new Vector3(x * 1.05f, 0f, ahead.z * 0.25f);
                    fov = FieldOfView; smooth = 0.45f; break;
                }
            }
            if (!_init) { _pos = pos; _look = look; _fov = fov; _posVel = _lookVel = Vector3.zero; _fovVel = 0f; _init = true; }
            else
            {
                _pos = Vector3.SmoothDamp(_pos, pos, ref _posVel, smooth, Mathf.Infinity, dt);
                _look = Vector3.SmoothDamp(_look, look, ref _lookVel, smooth * 0.7f, Mathf.Infinity, dt);
                _fov = Mathf.SmoothDamp(_fov, fov, ref _fovVel, 0.5f, Mathf.Infinity, dt);
            }
            transform.position = _pos;
            transform.LookAt(_look);
            _cam.fieldOfView = _fov;
        }
    }
}
