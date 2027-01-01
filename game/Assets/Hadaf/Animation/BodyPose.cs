using UnityEngine;

namespace Hadaf.Animation
{
    /// A whole-body pose given as angles, laid over whatever the clips show. Angles in degrees, in the man's own frame, index 0 left and 1 right.
    public sealed class BodyPose
    {
        /// How much of the pose is shown: hips, trunk and legs; arms.
        public float Legs, Arms;
        /// Height of the lowest foot or knee above the ground, m.
        public float Lift;
        /// Instead of that, by weight `Hips`: the hips this high, m (head over heels no foot is lowest).
        public float Hips, HipsAt;
        /// Turn of the whole body about the hips (x forward over, y to the right, z on to the left side) and of the trunk above them.
        public Vector3 Turn, Bend;
        /// Thigh: forward, outward. Knee: bent by. Toe: pointed (1) or the foot flat on the floor (0).
        public readonly Vector2[] Thigh = new Vector2[2]; public readonly float[] Knee = new float[2]; public float Toe;
        /// Upper arm: forward, outward (90: level). Elbow: bent by. Roll: the forearm turned inward about the upper arm.
        public readonly Vector2[] Arm = new Vector2[2]; public readonly float[] Elbow = new float[2], Roll = new float[2];

        public void Legs2(float forward, float outward, float knee) { Thigh[0] = Thigh[1] = new Vector2(forward, outward); Knee[0] = Knee[1] = knee; }
        public void Arms2(float forward, float outward, float elbow, float roll) { for (int s = 0; s < 2; s++) Hand(s, forward, outward, elbow, roll); }
        public void Hand(int s, float forward, float outward, float elbow, float roll) { Arm[s] = new Vector2(forward, outward); Elbow[s] = elbow; Roll[s] = roll; }
        public void Leg(int s, float forward, float outward, float knee) { Thigh[s] = new Vector2(forward, outward); Knee[s] = knee; }
        /// Everything but the weights.
        public void Clear() { Lift = Toe = Hips = 0f; Turn = Bend = Vector3.zero; Legs2(0f, 4f, 4f); Arms2(0f, 10f, 15f, 0f); }
    }

    /// Limbs set by angle: the swing of a runner's arms, and BodyPose (celebrations).
    public sealed partial class CharacterAnimator
    {
        public readonly BodyPose Pose = new BodyPose();
        /// How far each arm is held out from the side for balance or to keep a man off, 0 to 1.
        public void SetWide(float left, float right) { _wideTo[0] = left; _wideTo[1] = right; }

        // Upper arm, forearm, hand; thigh, shin, foot: each bone's rotation relative to a frame that looks down the limb, taken in the bind pose.
        readonly Transform[] _limb = new Transform[12]; readonly Quaternion[] _bind = new Quaternion[12]; readonly Quaternion[] _footFlat = new Quaternion[2];
        readonly float[] _wide = new float[2], _wideTo = new float[2]; float _swing, _swingOn;

        void BindLimbs()
        {
            var bones = new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
                                HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };
            for (int i = 0; i < 12; i++) _limb[i] = _animator.GetBoneTransform(bones[i]);
            for (int s = 0; s < 2; s++)
            {
                // Arms are level in the bind pose, palms down: the outward side of a hanging arm is then on top.
                int a = s * 6; Vector3 arm = (_limb[a + 2].position - _limb[a].position).normalized; for (int k = 0; k < 3; k++) _bind[a + k] = Quaternion.Inverse(Quaternion.LookRotation(arm, transform.up)) * _limb[a + k].rotation;
                for (int k = 3; k < 5; k++) _bind[a + k] = Quaternion.Inverse(Quaternion.LookRotation(_limb[a + k + 1].position - _limb[a + k].position, transform.forward)) * _limb[a + k].rotation;
                _bind[a + 5] = Quaternion.Inverse(Quaternion.LookRotation(_limb[a + 5].position - _limb[a + 4].position, transform.forward)) * _limb[a + 5].rotation; _footFlat[s] = Quaternion.Inverse(transform.rotation) * _limb[a + 5].rotation;
            }
        }

        /// The frame of the trunk: up along the spine, forward out of the chest.
        Quaternion Trunk()
        {
            Vector3 up = _neck.position - _hips.position, right = _limb[6].position - _limb[0].position; return Quaternion.LookRotation(Vector3.Cross(right, up), up);
        }

        void SetArm(int s, Quaternion trunk, Vector2 dir, float elbow, float roll, float w)
        {
            if (w <= 0f) return; float o = s == 0 ? -1f : 1f; int a = s * 6;
            var q = Quaternion.AngleAxis(o * dir.y, Vector3.forward) * Quaternion.AngleAxis(-dir.x, Vector3.right); Vector3 down = q * Vector3.down;
            q = Quaternion.AngleAxis(o * roll, down) * q; Vector3 outward = q * (Vector3.right * o), fore = Mathf.Cos(elbow * Mathf.Deg2Rad) * down + Mathf.Sin(elbow * Mathf.Deg2Rad) * (q * Vector3.forward);
            Put(a, trunk * Quaternion.LookRotation(down, outward), w); var f = trunk * Quaternion.LookRotation(fore, outward); Put(a + 1, f, w); Put(a + 2, f, w);
        }

        void Put(int limb, Quaternion frame, float w) { var t = _limb[limb]; var to = frame * _bind[limb]; t.rotation = w >= 1f ? to : Quaternion.Slerp(t.rotation, to, w); }

        /// Arms that swing with the legs: each goes with the opposite thigh, elbows closed the more the faster he runs, hands from the hip to the chest and never across it.
        void Swing(float dt, float w)
        {
            for (int s = 0; s < 2; s++) _wide[s] = Mathf.Lerp(_wide[s], _wideTo[s], 1f - Mathf.Exp(-dt * 8f));
            float Lift(int s) { var d = transform.InverseTransformDirection(_limb[s * 6 + 4].position - _limb[s * 6 + 3].position); return Mathf.Atan2(d.z, -d.y) * Mathf.Rad2Deg; }
            float run = Mathf.InverseLerp(1.2f, 7.5f, Speed), ahead = _dirWeight[0] / Mathf.Max(1e-3f, _dirWeight[0] + _dirWeight[1] + _dirWeight[2] + _dirWeight[3]);
            _swing = Mathf.Lerp(_swing, Mathf.Clamp((Lift(1) - Lift(0)) / 70f, -1f, 1f), 1f - Mathf.Exp(-dt * 26f));      // 1: right thigh forward, so the left arm is
            _swingOn = Mathf.MoveTowards(_swingOn, Speed > 0.7f ? 1f : 0f, dt * 5f); float on = Mathf.SmoothStep(0f, 1f, _swingOn) * w;
            if (on <= 0f && _wide[0] + _wide[1] < 0.02f || w <= 0f) return; var trunk = Trunk();
            for (int s = 0; s < 2; s++)
            {
                float f = s == 0 ? _swing : -_swing, amp = Mathf.Lerp(20f, 52f, run) * Mathf.Lerp(0.45f, 1f, ahead), side = _wide[s], bias = Mathf.Lerp(0f, -14f, run);
                // Sideways and backward he keeps them low and apart, like a man on ice.
                float outward = Mathf.Lerp(Mathf.Lerp(26f, 11f + 5f * run, ahead) + 6f * Manner.z, 58f, side), elbow = Mathf.Lerp(Mathf.Lerp(58f, Mathf.Lerp(24f, 92f, Mathf.Sqrt(run)) + 16f * f * run + 12f * Manner.w * run, ahead), 38f, side);
                SetArm(s, trunk, new Vector2(Mathf.Lerp(bias + amp * f, -8f + amp * 0.25f * f, side), outward), elbow, Mathf.Lerp(8f + 8f * f * run, 0f, side), Mathf.Max(on, side * w));
            }
        }

        /// Full strides (left and right) a second, last frame, and how much longer than the clip's each one is.
        public float Cadence { get; private set; }
        public float Stride { get; private set; } = 1f;

        /// The fastest clip covers 4 m/s. Played faster to keep up with a sprint it looks like a film at double speed, so the legs keep
        /// a man's rhythm (about 1.9 strides a second running, 2.2 sprinting) and each stride gets longer instead.
        float Pace(float beat, float speed, float ahead, float dt)
        {
            float man = (1.15f + 0.125f * speed) * (1f + 0.06f * Manner.x), want = Mathf.Clamp(beat / man, 1f, Mathf.Lerp(1.25f, 1.7f, ahead));
            Stride = Mathf.Lerp(Stride, want, 1f - Mathf.Exp(-dt * 12f)); return Cadence = Mathf.Min(beat / Stride, man * Mathf.Lerp(1.3f, 1.12f, ahead));
        }

        /// Opens the thighs further along the way he goes, about where they hang on average; the lower foot never goes through the floor.
        void Lengthen(float w)
        {
            float more = (Stride - 1f) * w; if (more < 0.01f || Speed < 0.5f) return; var way = _velocity.normalized; var axis = Vector3.Cross(Vector3.up, way); bool ahead = _dir == 0; float ground = transform.position.y, least = 0f;
            for (int s = 0; s < 2; s++)
            {
                var thigh = _limb[s * 6 + 3]; var d = _limb[s * 6 + 4].position - thigh.position; float at = Mathf.Atan2(Vector3.Dot(d, way), -d.y) * Mathf.Rad2Deg, mid = ahead ? 14f : 0f;
                float to = Mathf.Clamp(mid + (at - mid) * (1f + more), Mathf.Min(at, ahead ? -40f : -32f), Mathf.Max(at, ahead ? 78f : 32f));
                thigh.rotation = Quaternion.AngleAxis(at - to, axis) * thigh.rotation;
            }
            for (int i = 0; i < 4; i++) least = Mathf.Min(least, _contactJoints[i].position.y - _contactRest[i] - ground);
            _hips.position -= Vector3.up * least;
        }

        void Puppet()
        {
            var p = Pose; if (p.Legs <= 0f && p.Arms <= 0f) return;
            if (p.Legs > 0f)
            {
                float w = Mathf.SmoothStep(0f, 1f, p.Legs); var man = transform.rotation; var body = man * Quaternion.Euler(p.Turn);
                // Trunk first straight, then turned and bent.
                var straight = Quaternion.FromToRotation(_neck.position - _hips.position, body * Vector3.up); _hips.rotation = Quaternion.Slerp(Quaternion.identity, straight, w) * _hips.rotation;
                var yaw = Quaternion.FromToRotation(Trunk() * Vector3.forward, body * Vector3.forward); _hips.rotation = Quaternion.Slerp(Quaternion.identity, yaw, w) * _hips.rotation;
                foreach (var s in _spine) s.rotation = Quaternion.Slerp(Quaternion.identity, body * Quaternion.Euler(p.Bend / _spine.Length) * Quaternion.Inverse(body), w) * s.rotation;
                float least = 9f, ground = transform.position.y;
                for (int s = 0; s < 2; s++)
                {
                    float o = s == 0 ? -1f : 1f; int a = s * 6 + 3; var q = Quaternion.AngleAxis(o * p.Thigh[s].y, Vector3.forward) * Quaternion.AngleAxis(-p.Thigh[s].x, Vector3.right); Vector3 thigh = q * Vector3.down, front = q * Vector3.forward, shin = Mathf.Cos(p.Knee[s] * Mathf.Deg2Rad) * thigh - Mathf.Sin(p.Knee[s] * Mathf.Deg2Rad) * front;
                    Put(a, body * Quaternion.LookRotation(thigh, front), w); var sf = body * Quaternion.LookRotation(shin, Vector3.Cross(shin, Vector3.Cross(front, shin))); if (Vector3.Dot(shin, front) < -0.99f) sf = body * Quaternion.LookRotation(shin, thigh); Put(a + 1, sf, w);
                    var pointed = sf * Quaternion.AngleAxis(48f, Vector3.right) * _bind[a + 2]; var flat = man * _footFlat[s]; _limb[a + 2].rotation = Quaternion.Slerp(_limb[a + 2].rotation, Quaternion.Slerp(flat, pointed, p.Toe), w);
                    for (int k = 0; k < 2; k++) least = Mathf.Min(least, _contactJoints[s + k * 2].position.y - _contactRest[s + k * 2] - ground); least = Mathf.Min(least, _limb[a + 1].position.y - 0.065f - ground);
                }
                // What is lowest of him stands on the floor, or as high above it as he has jumped.
                _hips.position += Vector3.up * (Mathf.Lerp(p.Lift - least, ground + p.HipsAt - _hips.position.y, p.Hips) * w);
            }
            else foreach (var s in _spine) s.rotation = Quaternion.Slerp(Quaternion.identity, transform.rotation * Quaternion.Euler(p.Bend / _spine.Length) * Quaternion.Inverse(transform.rotation), p.Arms) * s.rotation;
            if (p.Arms > 0f) { float w = Mathf.SmoothStep(0f, 1f, p.Arms); var trunk = Trunk(); for (int s = 0; s < 2; s++) SetArm(s, trunk, p.Arm[s], p.Elbow[s], p.Roll[s], w); }
        }
    }
}
