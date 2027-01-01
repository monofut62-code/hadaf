using UnityEngine;

namespace Hadaf.Animation
{
    /// Foot locking for a humanoid, applied after the pose is evaluated (LateUpdate at runtime, or directly in tests).
    /// A foot that comes down near the ground is pinned where it landed; a two-bone IK on thigh-shin-foot keeps it
    /// there until the foot lifts, the leg would over-stretch, or the pin drifts too far from the animated foot.
    /// The pinned point is the foot's contact point: the ankle or the toes, whichever is lower relative to its rest
    /// height (heel strike vs forefoot strike). When contact rolls from one to the other, the current correction
    /// carries over, so the switch makes no jump.
    /// Presentation only: reads transforms, writes bone rotations; never touches the simulation or the character's root.
    public sealed class FootLock
    {
        public sealed class Settings
        {
            /// Lock when the ankle is lower than its rest height plus this (metres above the character's ground).
            public float LockAbove = 0.035f;
            /// Lock only when the contact point moves slower than this over the ground (m/s): a foot still swinging
            /// forward is not pinned early.
            public float LockSpeed = 2.5f;
            /// Release when the animated ankle rises above its rest height plus this.
            public float ReleaseAbove = 0.06f;
            /// The pin may lag the animated contact point by at most this (m); beyond it the pin is dragged along
            /// (a slow, continuous slide of the excess only, instead of a release that snaps the foot back).
            /// Defaults chosen on the CharacterLab grid of 2026-12-14 (drift 0.08-0.25, speed 1.2-2.5; docs/m4-characterlab.md).
            public float MaxDrift = 0.25f;
            /// Blend times (s). No blend-in: the pin starts exactly at the contact point, so locking makes no jump.
            public float BlendIn = 0f, BlendOut = 0.10f;
            /// Never straighten the leg beyond this fraction of thigh + shin.
            public float MaxReach = 0.995f;
            /// A foot let go keeps what it was moved by and loses it over BlendOut, instead of being held back at the old place while the body runs on (the street match).
            public bool LetGo = false;
            /// With LetGo, a foot that has to travel over the floor is carried this far above it (m) instead of being dragged.
            public float Carry = 0.04f;
        }

        sealed class Leg
        {
            public Transform Upper, Lower, Foot, Toes;
            public float LenUpper, LenLower, RestAnkle, RestToes;
            public bool Locked; public Vector3 Pin; public float Weight; public bool PinOnToes;
            public Vector3 PrevAnkle, PrevToes; public bool HasPrev;
            public Vector3 LastCorrection, Kept, Was; public float Up; public float LastMiss;
        }

        readonly Leg[] _legs = new Leg[2];
        readonly Transform _root;
        public readonly Settings Config;

        public FootLock(Animator animator, Settings settings = null)
        {
            Config = settings ?? new Settings();
            _root = animator.transform;
            _legs[0] = MakeLeg(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes);
            _legs[1] = MakeLeg(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes);
        }

        Leg MakeLeg(Animator a, HumanBodyBones u, HumanBodyBones l, HumanBodyBones f, HumanBodyBones toes)
        {
            var leg = new Leg { Upper = a.GetBoneTransform(u), Lower = a.GetBoneTransform(l), Foot = a.GetBoneTransform(f), Toes = a.GetBoneTransform(toes) };
            if (!leg.Toes) leg.Toes = leg.Foot;
            leg.LenUpper = Vector3.Distance(leg.Upper.position, leg.Lower.position);
            leg.LenLower = Vector3.Distance(leg.Lower.position, leg.Foot.position);
            leg.RestAnkle = leg.Foot.position.y - _root.position.y;   // built in the rest pose
            leg.RestToes = leg.Toes.position.y - _root.position.y;
            return leg;
        }

        public bool IsLocked(int leg) => _legs[leg].Locked;
        /// Since construction: releases (the foot lifted) and frames where the pin was dragged (drift limit).
        public int ReleasesLift { get; private set; }
        public int ReleasesDrift { get; private set; }
        public float LockWeight(int leg) => _legs[leg].Weight;
        /// How far the IK moved the ankle away from the animated pose on the last step (m).
        public float Correction(int leg) => _legs[leg].LastCorrection.magnitude;

        /// Distance left between the ankle and its IK target on the last step (out of reach), m.
        public float Unreached(int leg) => _legs[leg].LastMiss;

        public void Reset()
        {
            foreach (var l in _legs) { l.Locked = false; l.Weight = 0; l.LastCorrection = Vector3.zero; l.HasPrev = false; l.Up = 0f; }
        }

        /// Call once per frame after the animation has posed the skeleton. rate = the gait's playback rate
        /// (feet move that much faster than in the clip, so the lock speed threshold scales with it).
        public void Step(float dt, float rate = 1f)
        {
            float lockSpeed = Config.LockSpeed * Mathf.Max(1f, rate);
            float ground = _root.position.y;
            foreach (var leg in _legs)
            {
                Vector3 animated = leg.Foot.position, toes = leg.Toes.position;
                float hAnkle = animated.y - ground - leg.RestAnkle, hToes = toes.y - ground - leg.RestToes;
                bool onToes = hToes < hAnkle;
                float h = Mathf.Min(hAnkle, hToes);
                Vector3 contact = onToes ? toes : animated;
                float speed = leg.HasPrev && dt > 0 ? Flat(contact - (onToes ? leg.PrevToes : leg.PrevAnkle)) / dt : 0f;
                leg.PrevAnkle = animated; leg.PrevToes = toes; leg.HasPrev = true;
                if (!leg.Locked && h < Config.LockAbove && speed < lockSpeed && leg.Weight <= 0f)
                {
                    leg.Locked = true; leg.Pin = contact; leg.PinOnToes = onToes;
                }
                else if (leg.Locked)
                {
                    if (onToes != leg.PinOnToes)
                    {   // contact rolled heel <-> toes: keep the same correction on the new contact point
                        Vector3 oldContact = leg.PinOnToes ? toes : animated;
                        leg.Pin = contact + (leg.Pin - oldContact); leg.PinOnToes = onToes;
                    }
                    if (h > Config.ReleaseAbove) { leg.Locked = false; ReleasesLift++; }
                    else
                    {
                        Vector3 lag = leg.Pin - contact; lag.y = 0;
                        if (lag.magnitude > Config.MaxDrift && Config.LetGo) { leg.Locked = false; ReleasesDrift++; }
                        else if (lag.magnitude > Config.MaxDrift) { leg.Pin = contact + lag.normalized * Config.MaxDrift; ReleasesDrift++; }
                    }
                }
                float blend = leg.Locked ? Config.BlendIn : Config.BlendOut;
                leg.Weight = blend <= 0f ? (leg.Locked ? 1f : 0f) : Mathf.MoveTowards(leg.Weight, leg.Locked ? 1f : 0f, dt / blend);
                leg.LastCorrection = Vector3.zero; leg.LastMiss = 0;
                if (leg.Weight <= 0f && !Config.LetGo) continue;
                // pin only the ground plane (heights follow the animation); move the ankle by the contact's offset
                Vector3 offset = leg.Pin - contact; offset.y = 0; if (leg.Locked) leg.Kept = offset; else if (Config.LetGo) offset = leg.Kept;
                var target = animated + offset * leg.Weight;
                if (Config.LetGo)
                {
                    float over = dt > 0f ? Flat(target - leg.Was) / dt : 0f; leg.Was = target; if (over > 20f) over = 0f;
                    leg.Up = Mathf.MoveTowards(leg.Up, leg.Locked ? 0f : Mathf.Max(0f, Config.Carry * Mathf.InverseLerp(0.6f, 2f, over) - Mathf.Max(0f, h)), dt * (leg.Locked ? 0.9f : 2.4f));
                    if (leg.Weight <= 0f && leg.Up <= 0f) continue; target.y += leg.Up;
                }
                Solve(leg, target);
                leg.LastCorrection = leg.Foot.position - animated;
                leg.LastMiss = (leg.Foot.position - target).magnitude;
            }
        }

        /// The ankle of one foot to a place, the knee bending as it does; the foot keeps its turn.
        public void Place(int leg, Vector3 ankle) => Solve(_legs[leg], ankle);

        /// A foot that stands at `ankle` stays there as if it had landed there, until the gait lifts it.
        public void Hold(int leg, Vector3 ankle) { var l = _legs[leg]; l.Locked = true; l.PinOnToes = false; l.Pin = ankle; l.Weight = 1f; l.HasPrev = false; }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }

        /// Lifts the hips by up to `up` (m) and sets each foot `apart` further out, the feet staying on their own height and turned as they were:
        /// the knees open. Never so high that the lower foot would leave the ground.
        public void Stand(Transform hips, float up, float apart)
        {
            Vector3 f0 = _legs[0].Foot.position, f1 = _legs[1].Foot.position; var low = f0.y < f1.y ? _legs[0] : _legs[1]; Vector3 side = _root.right * apart, d = low.Upper.position - low.Foot.position;
            float reach = (low.LenUpper + low.LenLower) * 0.985f, flat = new Vector2(d.x, d.z).magnitude + Mathf.Abs(apart); up = Mathf.Min(up, Mathf.Sqrt(Mathf.Max(0f, reach * reach - flat * flat)) - d.y);
            hips.position += Vector3.up * up; Solve(_legs[0], f0 - side); Solve(_legs[1], f1 + side);
        }

        /// Analytic two-bone IK: rotates thigh and shin so the ankle reaches the target, keeping the knee in the
        /// plane it already bends in, and the foot's world rotation as animated.
        void Solve(Leg leg, Vector3 target)
        {
            Quaternion footRot = leg.Foot.rotation;
            Vector3 a = leg.Upper.position, b = leg.Lower.position, c = leg.Foot.position;
            float lab = leg.LenUpper, lcb = leg.LenLower;
            float lat = Mathf.Clamp((target - a).magnitude, 0.01f, (lab + lcb) * Config.MaxReach);

            float acab0 = Angle(c - a, b - a), babc0 = Angle(a - b, c - b), acat0 = Angle(c - a, target - a);
            float acab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
            float babc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f));

            Vector3 axis0 = Vector3.Cross(c - a, b - a);
            if (axis0.sqrMagnitude < 1e-10f) axis0 = Vector3.Cross(c - a, _root.forward);   // straight leg: bend forward
            axis0.Normalize();
            Vector3 axis1 = Vector3.Cross(c - a, target - a);
            Quaternion r2 = axis1.sqrMagnitude < 1e-12f ? Quaternion.identity : Quaternion.AngleAxis(acat0 * Mathf.Rad2Deg, axis1.normalized);
            Quaternion r0 = Quaternion.AngleAxis((acab1 - acab0) * Mathf.Rad2Deg, axis0);
            Quaternion r1 = Quaternion.AngleAxis((babc1 - babc0) * Mathf.Rad2Deg, axis0);

            leg.Lower.rotation = r1 * leg.Lower.rotation;
            leg.Upper.rotation = r2 * r0 * leg.Upper.rotation;
            leg.Foot.rotation = footRot;
        }

        static float Angle(Vector3 u, Vector3 v) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(u.normalized, v.normalized), -1f, 1f));
    }
}
