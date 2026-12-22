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
    public sealed class CharacterAnimator : MonoBehaviour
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
            _dirWeight[0] = 1f;
            _phase = Random.value;                         // presentation only: players do not step in unison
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
        AnimationPlayableOutput _output; AnimationMixerPlayable _top; AnimationClipPlayable _actionNode;
        AnimationClip _action; float _actionWeight; bool _actionOn;

        /// Shows `clip` at `seconds` (wrapped when it loops, held at its end when not); null goes back to the locomotion.
        public void SetAction(AnimationClip clip, float seconds = 0f)
        {
            _actionOn = clip;
            if (!clip) return;
            if (!_top.IsValid())
            {
                _top = AnimationMixerPlayable.Create(_graph, 2);
                _graph.Connect(_mixer, 0, _top, 0);
                _output.SetSourcePlayable(_top);
            }
            if (_action != clip)
            {
                if (_actionNode.IsValid()) { _graph.Disconnect(_top, 1); _actionNode.Destroy(); }
                _actionNode = AnimationClipPlayable.Create(_graph, clip);
                _actionNode.SetSpeed(0); _actionNode.SetApplyFootIK(false);
                _graph.Connect(_actionNode, 0, _top, 1);
                if (_action && !_action.isLooping) _actionWeight = 1f;       // from one action straight into the next
                _action = clip;
            }
            _actionNode.SetTime(clip.isLooping ? Mathf.Repeat(seconds, clip.length) : Mathf.Clamp(seconds, 0f, clip.length - 1e-3f));
        }

        /// Ends any action at once (the character has been put somewhere else).
        public void CutAction() { _actionOn = false; _actionWeight = 0f; }

        /// The point between the hands, where a held ball is.
        public Vector3 Hands => (_animator.GetBoneTransform(HumanBodyBones.LeftHand).position + _animator.GetBoneTransform(HumanBodyBones.RightHand).position) * 0.5f;

        /// World-space velocity of the character this frame (m/s).
        public void SetVelocity(Vector3 v) { v.y = 0; _velocity = v; }

        /// Advances the gait by dt seconds of game time, poses the skeleton and applies the foot lock.
        public void Advance(float dt)
        {
            if (!_graph.IsValid()) return;
            float speed = _velocity.magnitude;
            Speed = speed;
            int nf = _set.Forward.Length;

            // direction of travel relative to the facing
            int dir = 0;
            if (speed > MoveThreshold)
            {
                Vector3 local = transform.InverseTransformDirection(_velocity / speed);
                if (local.z < -0.5f) dir = 1;
                else if (Mathf.Abs(local.x) > 0.7f) dir = local.x < 0 ? 2 : 3;
            }
            float fade = dt / DirectionFade;
            for (int d = 0; d < 4; d++) _dirWeight[d] = Mathf.MoveTowards(_dirWeight[d], d == dir ? 1f : 0f, fade);
            float sum = _dirWeight[0] + _dirWeight[1] + _dirWeight[2] + _dirWeight[3];

            var w = new float[_all.Length];
            var rate = new float[_all.Length];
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
            if (wMove > 0f) _phase = Mathf.Repeat(_phase + dt * cycle / wMove, 1f);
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
                _actionWeight = Mathf.MoveTowards(_actionWeight, _actionOn ? 1f : 0f, dt / ActionFade);
                _top.SetInputWeight(0, 1f - _actionWeight); _top.SetInputWeight(1, _actionWeight);
            }
            _graph.Evaluate(0f);
            if (!UseFootLock || _footLock == null) return;
            if (_actionWeight > 0f) _footLock.Reset(); else _footLock.Step(dt, Rate);
        }

        void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
