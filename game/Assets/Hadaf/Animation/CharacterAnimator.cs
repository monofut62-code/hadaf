using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Hadaf.Animation
{
    /// Locomotion for one character in the match, driven only by the velocity the view gives it each frame
    /// (read from the simulation; nothing is written back). One PlayableGraph per character:
    ///  - forward clips (idle .. sprint) blended by speed against each clip's ground speed on this model,
    ///    so the feet move at the speed the body moves; above the fastest clip the playback rate rises (capped);
    ///  - backward and strafe clips chosen by the direction of travel relative to the facing, cross-faded;
    ///  - all moving clips share one normalised gait phase;
    ///  - root motion discarded; FootLock pins planted feet after the pose is evaluated.
    /// Time is game time: the view calls Advance(dt) with the simulation time that passed since the last frame
    /// (the graph is evaluated manually), so the gait matches the body at any simulation speed (replays, autoplay).
    [RequireComponent(typeof(Animator))]
    public sealed partial class CharacterAnimator : MonoBehaviour
    {
        const float MoveThreshold = 0.15f;   // m/s: below this the character stands
        const float DirectionFade = 0.20f;   // s: cross-fade between forward/backward/strafe

        CharacterSet _set;
        Animator _animator;
        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        AnimationClipPlayable[] _clips;
        CharacterSet.Clip[] _all;            // Forward..., Backward, StrafeLeft, StrafeRight
        float[] _dirWeight = new float[4];   // forward, backward, left, right (smoothed)
        float _phase, _idleTime;
        Vector3 _velocity;
        FootLock _footLock;
        Transform[] _contactJoints;          // left ankle, right ankle, left toes, right toes
        float[] _contactRest;                // their heights above the root in the bind pose

        public bool UseFootLock = true;
        /// Last frame's speed and playback rate (for checks and overlays).
        public float Speed { get; private set; }
        public float Rate { get; private set; }

        public void Init(CharacterSet set)
        {
            _set = set;
            _animator = GetComponent<Animator>();
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _footLock = new FootLock(_animator);           // built in the bind pose: rest ankle and toe heights
            _contactJoints = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes }
                .Select(b => _animator.GetBoneTransform(b)).ToArray();
            _contactRest = _contactJoints.Select(j => j.position.y - transform.position.y).ToArray();

            int nf = set.Forward.Length;
            _all = new CharacterSet.Clip[nf + 3];
            for (int i = 0; i < nf; i++) _all[i] = set.Forward[i];
            _all[nf] = set.Backward; _all[nf + 1] = set.StrafeLeft; _all[nf + 2] = set.StrafeRight;

            _graph = PlayableGraph.Create("Hadaf.Character." + name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _output = AnimationPlayableOutput.Create(_graph, "Pose", _animator);
            _mixer = AnimationMixerPlayable.Create(_graph, _all.Length);
            _output.SetSourcePlayable(_mixer);
            _clips = new AnimationClipPlayable[_all.Length];
            for (int i = 0; i < _all.Length; i++)
            {
                _clips[i] = AnimationClipPlayable.Create(_graph, _all[i].Motion);
                _clips[i].SetSpeed(0);                     // times are set by hand (shared gait phase)
                _clips[i].SetApplyFootIK(false);
                _graph.Connect(_clips[i], 0, _mixer, i);
            }
            Bones(); BindLimbs(); _headFront = Quaternion.Inverse(_head.rotation) * transform.rotation;      // the bind pose looks straight ahead
            _dirWeight[0] = 1f;
            _phase = Random.value; if (Fluid) _idleTime = _phase * 7f;                         // presentation only: players do not step in unison
            _graph.Play();
        }

        /// Contact point of a foot (0 left, 1 right): the ankle or the toes, whichever is lower relative to its
        /// bind-pose height. height = metres above that rest height; toes = which joint.
        public Vector3 ContactPoint(int foot, out float height, out bool toes)
        {
            float ground = transform.position.y;
            float ha = _contactJoints[foot].position.y - ground - _contactRest[foot];
            float ht = _contactJoints[foot + 2].position.y - ground - _contactRest[foot + 2];
            toes = ht < ha; height = toes ? ht : ha;
            return _contactJoints[toes ? foot + 2 : foot].position;
        }

        /// The foot lock (null before Init).
        public FootLock Lock => _footLock;

        /// World position of a foot's ankle (toes = false) or toes joint.
        public Vector3 Joint(int foot, bool toes) => _contactJoints[toes ? foot + 2 : foot].position;

        /// True when the fastest clip is being played faster than MaxRate would allow for this speed.
        public bool RateCapped { get; private set; }

        // ---- one-shot actions (M5 P7): a clip at a time given by the view, cross-faded over the locomotion
        /// Seconds to blend an action in and out; the street match uses a shorter one, its kicks being nearly immediate.
        public float ActionFade = 0.12f;
        /// Seconds to come back to the locomotion (below zero: the same as ActionFade), and to pass from one action into the next (0: at once).
        public float ActionFadeOut = -1f, ActionSwap = 0f;
        AnimationPlayableOutput _output; AnimationMixerPlayable _top; AnimationClipPlayable _actionNode, _oldNode; float _swap = 1f;
        AnimationClip _action; float _actionWeight; bool _actionOn;

        /// Shows `clip` at `seconds` (wrapped when it loops, held at its end when not); null goes back to the locomotion.
        public void SetAction(AnimationClip clip, float seconds = 0f)
        {
            _actionOn = clip;
            if (!clip) return;
            if (!_top.IsValid())
            {
                _top = AnimationMixerPlayable.Create(_graph, 3);
                _graph.Connect(_mixer, 0, _top, 0);
                _output.SetSourcePlayable(_top);
            }
            if (_action != clip)
            {
                if (_oldNode.IsValid()) { _graph.Disconnect(_top, 2); _oldNode.Destroy(); }
                if (_actionNode.IsValid())
                {
                    _graph.Disconnect(_top, 1);
                    if (ActionSwap > 0f && _actionWeight > 0f) { _oldNode = _actionNode; _graph.Connect(_oldNode, 0, _top, 2); _swap = 0f; } else { _actionNode.Destroy(); _swap = 1f; }
                }
                _actionNode = AnimationClipPlayable.Create(_graph, clip);
                _actionNode.SetSpeed(0); _actionNode.SetApplyFootIK(false);
                _graph.Connect(_actionNode, 0, _top, 1);
                if (_action && !_action.isLooping && ActionSwap <= 0f) _actionWeight = 1f;       // from one action straight into the next
                _action = clip;
            }
            _actionNode.SetTime(clip.isLooping ? Mathf.Repeat(seconds, clip.length) : Mathf.Clamp(seconds, 0f, clip.length - 1e-3f));
        }

        /// Ends any action at once (the character has been put somewhere else).
        public void CutAction() { _actionOn = false; _actionWeight = 0f; }

        /// The point between the hands, where a held ball is.
        public Vector3 Hands => (_animator.GetBoneTransform(HumanBodyBones.LeftHand).position + _animator.GetBoneTransform(HumanBodyBones.RightHand).position) * 0.5f;

        // ---- arms that reach for something: a two-bone solution over the finished pose
        readonly Vector3[] _reachAt = new Vector3[2]; readonly float[] _reach = new float[2];
        /// Sends a hand (0 left, 1 right) to a point in the world, by `weight`; 0 leaves it to the clip. Holds until set again.
        public void SetReach(int hand, Vector3 at, float weight) { _reachAt[hand] = at; _reach[hand] = weight; }
        public Vector3 Hand(int hand) => _animator.GetBoneTransform(hand == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position;
        public Vector3 Shoulder(int hand) => _animator.GetBoneTransform(hand == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position;

        void Reach(int i, HumanBodyBones u, HumanBodyBones l, HumanBodyBones h)
        {
            if (_reach[i] <= 0.001f) return;
            Transform upper = _animator.GetBoneTransform(u), lower = _animator.GetBoneTransform(l), hand = _animator.GetBoneTransform(h);
            Vector3 a = upper.position, b = lower.position, c = hand.position, to = Vector3.Lerp(c, _reachAt[i], _reach[i]);
            float l1 = Vector3.Distance(a, b), l2 = Vector3.Distance(b, c), d = Mathf.Clamp(Vector3.Distance(a, to), Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.995f);
            var axis = Vector3.Cross(b - a, c - b); if (axis.sqrMagnitude < 1e-8f) axis = transform.up;
            float now = Vector3.Angle(a - b, c - b), want = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f)) * Mathf.Rad2Deg;
            lower.rotation = Quaternion.AngleAxis(now - want, axis.normalized) * lower.rotation;
            upper.rotation = Quaternion.FromToRotation(hand.position - a, to - a) * upper.rotation;
        }

        // ---- the foot that meets the ball
        readonly Vector3[] _stepAt = new Vector3[2]; readonly float[] _step = new float[2];
        /// Puts the front of a foot (0 left, 1 right) at a point, by weight; the knee keeps the way it points.
        public void SetStep(int foot, Vector3 at, float weight) { _stepAt[foot] = at; _step[foot] = weight; }
        public Vector3 Toe(int foot) => _contactJoints[foot + 2].position;

        void Stride2(int s)
        {
            if (_step[s] <= 0.001f || !_limb[s * 6 + 3]) return; Transform upper = _limb[s * 6 + 3], lower = _limb[s * 6 + 4], foot = _limb[s * 6 + 5]; var flat = foot.rotation;
            Vector3 a = upper.position, b = lower.position, c = foot.position, to = c + (_stepAt[s] - Toe(s)) * _step[s]; to.y = Mathf.Max(to.y, transform.position.y + 0.07f);
            float l1 = Vector3.Distance(a, b), l2 = Vector3.Distance(b, c), d = Mathf.Clamp(Vector3.Distance(a, to), Mathf.Abs(l1 - l2) + 0.05f, (l1 + l2) * 0.995f); var axis = Vector3.Cross(b - a, c - b); if (axis.sqrMagnitude < 1e-5f || Vector3.Dot(axis, transform.right) < 0f) axis = transform.right;
            float now = Vector3.Angle(a - b, c - b), want = Mathf.Acos(Mathf.Clamp((l1 * l1 + l2 * l2 - d * d) / (2f * l1 * l2), -1f, 1f)) * Mathf.Rad2Deg;
            lower.rotation = Quaternion.AngleAxis(now - want, axis.normalized) * lower.rotation; upper.rotation = Quaternion.FromToRotation(foot.position - a, to - a) * upper.rotation; foot.rotation = flat;
        }

        // ---- the street match's fuller movement; the classic match leaves it off
        /// Legs that follow the way he goes while the chest stays where he faces, eased speeds, and eyes on something (SetLook).
        public bool Fluid;
        float[] _w, _r; Vector3 _eased, _lookAt; float _twist, _twistTo, _look, _lookWant, _lookYaw, _lookPitch; int _dir; Quaternion _headFront = Quaternion.identity;
        Transform _hips, _neck, _head; Transform[] _spine;

        /// Where he looks, by `weight` (0: wherever the clip looks).
        public void SetLook(Vector3 at, float weight) { _lookAt = at; _lookWant = weight; }

        /// Which clip carries him (0 forward, 1 backward, 2 left, 3 right) for a way `deg` off his front, and how far the hips turn to make up the rest.
        /// The one in use keeps some margin, so he does not flicker between two.
        int Heading(float deg)
        {
            float a = Mathf.Abs(deg), near = _dir == 0 ? 68f : 52f, far = _dir == 1 ? 112f : 128f;
            _dir = a < near ? 0 : a > far ? 1 : deg < 0f ? 2 : 3;
            float middle = _dir == 0 ? 0f : _dir == 1 ? 180f : deg < 0f ? -90f : 90f;
            _twistTo = Mathf.Clamp(Mathf.DeltaAngle(middle, deg), -60f, 60f); return _dir;
        }

        void Bones()
        {
            _hips = _animator.GetBoneTransform(HumanBodyBones.Hips); _neck = _animator.GetBoneTransform(HumanBodyBones.Neck); _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            _spine = new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest }.Select(b => _animator.GetBoneTransform(b)).Where(b => b).ToArray();
            _arm = new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm }.Select(b => _animator.GetBoneTransform(b)).ToArray(); _seed = Random.value * 9f;
        }

        void Twist(float deg)
        {
            if (!_hips) Bones(); if (Mathf.Abs(deg) < 0.5f) return; var up = transform.up;
            _hips.rotation = Quaternion.AngleAxis(deg, up) * _hips.rotation;
            foreach (var s in _spine) s.rotation = Quaternion.AngleAxis(-deg * 0.92f / _spine.Length, up) * s.rotation;
        }

        /// The clips were made by an actor who runs bent double. He carries himself like a footballer: back nearly straight, hips high, knees open;
        /// standing, he waits on his toes, feet apart and forearms up, his weight going from one foot to the other.
        float _bent, _ready;
        void Posture(float dt, float w)
        {
            Vector3 side = transform.right, body = _neck.position - _hips.position; float now = Mathf.Atan2(Vector3.Dot(body, transform.forward), body.y) * Mathf.Rad2Deg, run = Mathf.Clamp01(Speed / 7f);
            _ready = Mathf.MoveTowards(_ready, Speed < 0.6f ? 1f : 0f, dt * 5f); float want = Mathf.Lerp(3f, 13f, run) + 5f * _ready; _bent = Mathf.Lerp(_bent, Mathf.Clamp(now - want, -8f, 26f), 1f - Mathf.Exp(-dt * 7f)); if (w <= 0f) return;
            for (int i = 0; i < _spine.Length; i++) _spine[i].rotation = Quaternion.AngleAxis(-_bent * w * (i == 0 ? 0.6f : 0.4f / (_spine.Length - 1)), side) * _spine[i].rotation;
            float r = Mathf.SmoothStep(0f, 1f, _ready) * w, t = _idleTime + _seed;
            _hips.position += side * (Mathf.Sin(t * 1.9f) * 0.03f * r);
            _footLock.Stand(_hips, Mathf.Lerp(0.055f, -0.012f + 0.008f * Mathf.Sin(t * 7.6f), _ready) * w, 0.04f * r);
            for (int s = 0; s < 2 && r > 0f; s++)
            {
                Transform up = _arm[s * 2], fore = _arm[s * 2 + 1]; float o = s == 0 ? 1f : -1f;
                up.rotation = Quaternion.AngleAxis(-o * 9f * r, transform.forward) * up.rotation; var d = fore.GetChild(0).position - fore.position;
                fore.rotation = Quaternion.AngleAxis((38f + 7f * Mathf.Sin(t * 1.9f + o)) * r, Vector3.Cross(d, transform.forward).normalized) * fore.rotation;
            }
        }
        Transform[] _arm; float _seed;

        /// On the floor (a slide, a fall): whatever is lowest of him touches it, whatever the clip says.
        public bool Low; float _low;
        void Settle(float dt)
        {
            _low = Mathf.MoveTowards(_low, Low ? 1f : 0f, dt * 8f); if (_low <= 0f) return; float ground = transform.position.y, least = _hips.position.y - 0.11f - ground;
            for (int i = 0; i < 4; i++) least = Mathf.Min(least, _contactJoints[i].position.y - _contactRest[i] - ground);
            least = Mathf.Min(least, Mathf.Min(Hand(0).y, Hand(1).y) - 0.03f - ground); if (least > 0f) _hips.position += Vector3.down * (least * _low);
        }

        void Look(float dt)
        {
            _look = Mathf.MoveTowards(_look, _lookWant, dt * 4f); if (_look <= 0f || !_head) return;
            var to = Quaternion.Inverse(transform.rotation) * (_lookAt - _head.position); float flat = new Vector2(to.x, to.z).magnitude; if (flat < 0.2f) flat = 0.2f;
            // Behind him he does not wring his neck: he looks as far round as he can, on the side he is already on.
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; if (Mathf.Abs(yaw) > 150f) yaw = Mathf.Abs(yaw) * (_lookYaw < 0f ? -1f : 1f);
            float ease = 1f - Mathf.Exp(-dt * 10f); _lookYaw = Mathf.Lerp(_lookYaw, Mathf.Clamp(yaw, -72f, 72f), ease); _lookPitch = Mathf.Lerp(_lookPitch, Mathf.Clamp(-Mathf.Atan2(to.y, flat) * Mathf.Rad2Deg, -35f, 32f), ease);
            var want = transform.rotation * Quaternion.Euler(_lookPitch, _lookYaw, 0f); var now = _head.rotation * _headFront; var all = want * Quaternion.Inverse(now);
            _neck.rotation = Quaternion.Slerp(Quaternion.identity, all, 0.4f * _look) * _neck.rotation;
            all = want * Quaternion.Inverse(_head.rotation * _headFront); _head.rotation = Quaternion.Slerp(Quaternion.identity, all, 0.9f * _look) * _head.rotation;
        }

        /// World-space velocity of the character this frame (m/s).
        public void SetVelocity(Vector3 v) { v.y = 0; _velocity = v; }

        /// Advances the gait by dt seconds of game time, poses the skeleton and applies the foot lock.
        public void Advance(float dt)
        {
            if (!_graph.IsValid()) return;
            if (Fluid) _velocity = _eased = Vector3.Lerp(_eased, _velocity, 1f - Mathf.Exp(-dt * 16f));
            float speed = _velocity.magnitude;
            Speed = speed;
            int nf = _set.Forward.Length;

            // direction of travel relative to the facing
            int dir = 0;
            if (speed > MoveThreshold)
            {
                Vector3 local = transform.InverseTransformDirection(_velocity / speed);
                if (Fluid) dir = Heading(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg);
                else if (local.z < -0.5f) dir = 1;
                else if (Mathf.Abs(local.x) > 0.7f) dir = local.x < 0 ? 2 : 3;
            }
            if (Fluid) { if (speed <= MoveThreshold) _twistTo = 0f; _twist = Mathf.Lerp(_twist, _twistTo, 1f - Mathf.Exp(-dt * 9f)); }
            float fade = dt / DirectionFade;
            for (int d = 0; d < 4; d++) _dirWeight[d] = Mathf.MoveTowards(_dirWeight[d], d == dir ? 1f : 0f, fade);
            float sum = _dirWeight[0] + _dirWeight[1] + _dirWeight[2] + _dirWeight[3];

            var w = _w ??= new float[_all.Length]; var rate = _r ??= new float[_all.Length];
            System.Array.Clear(w, 0, w.Length); System.Array.Clear(rate, 0, rate.Length);
            // forward set: pick the two clips around the speed, at rate 1, or the fastest clip sped up
            int k = 0; float t = 0f, fwdRate = 1f;
            var f = _set.Forward;
            if (speed <= MoveThreshold) { k = 0; t = 0f; }
            else if (speed >= f[nf - 1].GroundSpeed) { k = nf - 2; t = 1f; fwdRate = Mathf.Min(speed / f[nf - 1].GroundSpeed, _set.MaxRate); }
            else
            {
                while (k < nf - 2 && speed > f[k + 1].GroundSpeed) k++;
                t = Mathf.InverseLerp(f[k].GroundSpeed, f[k + 1].GroundSpeed, speed);
            }
            RateCapped = speed > f[nf - 1].GroundSpeed * _set.MaxRate;
            float wf = _dirWeight[0] / sum;
            w[k] += wf * (1f - t); w[k + 1] += wf * t;
            rate[k] = rate[k + 1] = fwdRate;
            for (int d = 1; d < 4; d++)
            {
                int i = nf + d - 1;
                w[i] = _dirWeight[d] / sum;
                rate[i] = _all[i].GroundSpeed > 0 ? Mathf.Clamp(speed / _all[i].GroundSpeed, 0.5f, _set.MaxRate) : 1f;
            }

            // shared gait phase: advance by the weighted cycle rate of the moving clips
            float cycle = 0f, wMove = 0f;
            for (int i = 1; i < _all.Length; i++)
                if (w[i] > 0f) { cycle += w[i] * rate[i] / _all[i].Motion.length; wMove += w[i]; }
            float beat = wMove > 0f ? cycle / wMove : 0f; if (Fluid) beat = Pace(beat, speed, wf, dt);
            _phase = Mathf.Repeat(_phase + dt * beat, 1f);
            _idleTime += dt;
            Rate = wMove > 0f ? (rate[k + 1] * w[k + 1] + rate[k] * w[k]) / Mathf.Max(w[k] + w[k + 1], 1e-4f) : 0f;

            for (int i = 0; i < _all.Length; i++)
            {
                _mixer.SetInputWeight(i, w[i]);
                float len = _all[i].Motion.length;
                _clips[i].SetTime(i == 0 ? Mathf.Repeat(_idleTime, len) : _phase * len);
            }
            if (_top.IsValid())
            {
                _actionWeight = Mathf.MoveTowards(_actionWeight, _actionOn ? 1f : 0f, dt / (_actionOn || ActionFadeOut < 0f ? ActionFade : ActionFadeOut));
                if (_swap < 1f) _swap = Mathf.MoveTowards(_swap, 1f, dt / ActionSwap);
                _top.SetInputWeight(0, 1f - _actionWeight); _top.SetInputWeight(1, _actionWeight * _swap); _top.SetInputWeight(2, _actionWeight * (1f - _swap));
            }
            _graph.Evaluate(0f);
            if (Fluid) { Posture(dt, 1f - _actionWeight); Lengthen(1f - _actionWeight); Twist(_twist * (1f - _actionWeight)); Swing(dt, 1f - _actionWeight); Puppet(); Look(dt); Settle(dt); }
            Reach(0, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand); Reach(1, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand); Stride2(0); Stride2(1);
            if (!UseFootLock || _footLock == null) return;
            if (_actionWeight > 0f || Pose.Legs > 0f) _footLock.Reset(); else _footLock.Step(dt, Rate);
        }

        void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
