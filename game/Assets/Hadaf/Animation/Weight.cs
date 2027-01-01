using UnityEngine;

namespace Hadaf.Animation
{
    /// A man has weight (the street match only, see Fluid): his trunk comes after his feet when he sets off and goes on when he stops, his knees give when he brakes or turns,
    /// his shoulders turn with his stride and towards what he looks at, and standing he brings his feet under him by steps instead of sliding or hanging on one leg.
    public sealed partial class CharacterAnimator
    {
        /// How this man differs from the next, each -1 to 1: quick or long steps, upright or bent, arms close or wide, elbows open or shut.
        public Vector4 Manner;
        /// What is shown by SetAction is a way of standing or shuffling, not an act: his feet keep to the floor and his body has its weight as when he runs (a keeper on his line).
        public bool Stance; float _stance; bool _calm;      // _calm: in a stance, or going from one into his run

        Vector3 _before, _acc; Vector2 _sway, _swayV; float _sink, _sinkV, _round, _roundV, _chest;

        /// Pulled by a spring to `to`, past it and back: `beats` a second, `calm` 1 for no overshoot.
        static void Spring(ref float x, ref float v, float to, float beats, float calm, float dt)
        {
            float w = beats * 6.2832f; for (float left = Mathf.Min(dt, 0.1f); left > 1e-5f; left -= 1f / 120f) { float h = Mathf.Min(left, 1f / 120f); v += ((to - x) * w * w - 2f * calm * w * v) * h; x += v * h; }
        }

        /// A knock from somebody: the trunk gives, twists and comes back.
        public void Knock(Vector3 way, float speed)
        {
            way.y = 0f; if (way.sqrMagnitude < 1e-4f) return; var d = transform.InverseTransformDirection(way.normalized) * Mathf.Min(speed, 9f); _swayV += new Vector2(d.z, d.x) * 22f; _roundV += (d.x > 0f ? 1f : -1f) * Mathf.Min(speed, 9f) * 16f; _sinkV += 0.10f * Mathf.Min(speed, 9f);
        }

        /// What the body feels: read from how his speed changes, before the pose is made.
        void Feel(float dt)
        {
            if (dt <= 0f) return; var a = (_velocity - _before) / dt; _before = _velocity; if (a.sqrMagnitude > 90f * 90f) a = Vector3.zero;      // put somewhere else
            _acc = Vector3.Lerp(_acc, a, 1f - Mathf.Exp(-dt * 16f)); float drive = 0f, across = _acc.magnitude; if (Speed > 0.8f) { var way = _velocity.normalized; drive = Vector3.Dot(_acc, way); across = (_acc - way * drive).magnitude; }
            var flat = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); var mine = Quaternion.Inverse(flat) * _acc; float brake = Mathf.Max(0f, -drive);
            Spring(ref _sway.x, ref _swayV.x, Mathf.Clamp(mine.z * 0.42f, -11f, 9f), 2.3f, 0.5f, dt); Spring(ref _sway.y, ref _swayV.y, Mathf.Clamp(mine.x * 0.25f, -7f, 7f), 2.3f, 0.5f, dt);
            Spring(ref _sink, ref _sinkV, Mathf.Min(0.12f, brake * 0.0055f + across * 0.0036f + Mathf.Max(0f, drive) * 0.0015f), 3f, 0.7f, dt); Spring(ref _round, ref _roundV, 0f, 2.3f, 0.5f, dt);
            _sway.x = Mathf.Clamp(_sway.x, -24f, 24f); _sway.y = Mathf.Clamp(_sway.y, -22f, 22f); _round = Mathf.Clamp(_round, -30f, 30f); _sink = Mathf.Clamp(_sink, -0.02f, 0.16f);
        }

        /// The trunk over the hips; before the arms are hung on it.
        void Heave(float dt, float w)
        {
            float run = Mathf.InverseLerp(1.2f, 7.5f, Speed); _chest = Mathf.Lerp(_chest, _lookYaw * _look * Mathf.Lerp(0.42f, 0.16f, run), 1f - Mathf.Exp(-dt * 7f)); if (w <= 0f) return;
            float yaw = _chest + _round + _swing * Mathf.Lerp(3f, 9f, run) * _swingOn; var up = transform.up;
            foreach (var s in _spine) s.rotation = Quaternion.AngleAxis(yaw * w / _spine.Length, up) * Quaternion.AngleAxis((_sway.x - 3f * Manner.y) * w / _spine.Length, transform.right) * Quaternion.AngleAxis(-_sway.y * w / _spine.Length, transform.forward) * s.rotation;
            if (Mathf.Abs(_sink) > 0.002f) _footLock.Stand(_hips, -_sink * w, 0f);
        }

        float _drop;
        /// How far a foot's sole is above the floor: of its ankle and its toes, the lower.
        float Above(int s) => Mathf.Min(_contactJoints[s].position.y - _contactRest[s], _contactJoints[s + 2].position.y - _contactRest[s + 2]) - transform.position.y;
        /// The keeper's clips hold him a few centimetres over the floor: in a stance he is let down until the lower foot is on it.
        void Ground(float dt)
        {
            if (!_calm && _drop == 0f) return; _drop = Mathf.MoveTowards(_drop, _calm ? Mathf.Clamp(Mathf.Min(Above(0), Above(1)), -0.03f, 0.12f) * (Stance ? 1f : _actionWeight) : 0f, dt * 0.6f); _hips.position += Vector3.down * _drop;
        }

        // ---- standing
        sealed class Sole { public Vector3 At; public float Yaw, T = 1f, Yaw0; public Vector3 From; }
        readonly Sole[] _sole = { new Sole(), new Sole() }; bool _planted;

        /// Standing, each foot stays where it is on the floor until the body has gone or turned too far from it; then it is lifted and put down where it belongs, one at a time.
        void Plant(float dt, float w)
        {
            bool still = Speed < 0.5f && w > 0.99f && Pose.Legs <= 0f; float face = transform.eulerAngles.y;
            if (still && !_planted)
            {
                // The feet are taken over where the last picture had them; one that is in the air comes down first.
                for (int s = 0; s < 2; s++) { var k = _sole[s]; k.At = k.From = _last[s]; k.Yaw = k.Yaw0 = _lastYaw[s]; var gap = _contactJoints[s].position - k.At; gap.y = 0f; if (gap.sqrMagnitude > 0.2f) { k.At = k.From = _contactJoints[s].position; k.Yaw = k.Yaw0 = face; }      // up from the floor: where the clip has them
                    k.T = k.At.y - _contactJoints[s].position.y > 0.02f ? 0f : 1f; }
                if (_sole[0].T < 1f && _sole[1].T < 1f) _sole[_sole[0].At.y < _sole[1].At.y ? 1 : 0].T = 0.35f;
            }
            if (!still && _planted) { _planted = false; if (w > 0.99f && Pose.Legs <= 0f) for (int s = 0; s < 2; s++) if (_sole[s].T >= 1f) _footLock.Hold(s, _sole[s].At); }      // he sets off from where he stands
            _planted = still; if (!still) return;
            for (int s = 0; s < 2; s++)
            {
                var k = _sole[s]; var foot = _contactJoints[s]; Vector3 want = foot.position; if (Stance) want.y -= Mathf.Clamp(Above(s), -0.03f, 0.08f); float off = new Vector2(want.x - k.At.x, want.z - k.At.z).magnitude, round = Mathf.Abs(Mathf.DeltaAngle(k.Yaw, face));
                if (k.T >= 1f && _sole[1 - s].T >= 0.75f && (off > 0.085f || round > 28f)) { k.T = 0f; k.From = k.At; k.Yaw0 = k.Yaw; }
                if (k.T < 1f)
                {
                    k.T = Mathf.Min(1f, k.T + dt / 0.24f); float e = Mathf.SmoothStep(0f, 1f, k.T / 0.85f); k.At = Vector3.Lerp(k.From, want, e); k.Yaw = Mathf.LerpAngle(k.Yaw0, face, e);
                    k.At.y += 0.06f * Mathf.Pow(Mathf.Sin(Mathf.Min(k.T, 0.999f) * Mathf.PI), 0.6f);
                }
                else k.At.y = want.y;      // the heel comes up and down as he waits
                var rot = Quaternion.AngleAxis(Mathf.DeltaAngle(face, k.Yaw), Vector3.up) * foot.rotation; _footLock.Place(s, k.At); foot.rotation = rot;
            }
        }
        readonly Vector3[] _last = new Vector3[2]; readonly float[] _lastYaw = new float[2];
        void Remember() { for (int s = 0; s < 2; s++) { _last[s] = _contactJoints[s].position; _lastYaw[s] = transform.eulerAngles.y; } }
    }
}
