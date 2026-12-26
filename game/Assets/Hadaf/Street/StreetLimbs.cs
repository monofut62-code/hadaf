using Hadaf.Animation;
using UnityEngine;

namespace Hadaf.Street
{
    /// Arms and legs of two men close together do not go through each other: after the poses are set, every limb that is inside the other man's body is turned at its
    /// shoulder or hip until it is out, half each when limb meets limb. Presentation only; nothing goes back to the match.
    public sealed class StreetLimbs
    {
        const int N = Sim.Street.StreetMatch.Count, Parts = 10; const float Near = 1.45f;
        /// 0 trunk, 1 head; then left and right: upper arm, forearm, thigh, shin.
        static readonly float[] Thick = { 0.135f, 0.095f, 0.050f, 0.050f, 0.040f, 0.040f, 0.075f, 0.075f, 0.052f, 0.052f };
        static readonly HumanBodyBones[] From = { HumanBodyBones.Hips, HumanBodyBones.Neck, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg },
            To = { HumanBodyBones.Neck, HumanBodyBones.Head, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
        readonly Transform[,] _a = new Transform[N, Parts], _b = new Transform[N, Parts]; readonly Vector3[,] _p = new Vector3[N, Parts], _q = new Vector3[N, Parts];
        readonly Quaternion[,] _turn = new Quaternion[N, 4]; readonly Vector3[,] _push = new Vector3[N, 4], _at = new Vector3[N, 4]; readonly float[,] _deep = new float[N, 4]; readonly bool[] _busy = new bool[N];
        /// For checks: the deepest a limb was in the other man before and after, summed over the frames in which two were close, and how many those were.
        public double Before, After; public int Frames, Bad, Worse;

        public StreetLimbs(CharacterAnimator[] men)
        {
            for (int i = 0; i < N; i++) { var an = men[i].GetComponent<Animator>(); for (int k = 0; k < Parts; k++) { _a[i, k] = an.GetBoneTransform(From[k]); _b[i, k] = an.GetBoneTransform(To[k]); } for (int l = 0; l < 4; l++) _turn[i, l] = Quaternion.identity; }
        }

        void Read(int i) { for (int k = 0; k < Parts; k++) { _p[i, k] = _a[i, k].position; _q[i, k] = _b[i, k].position; } }
        /// Which of the four limbs a part belongs to (0 1 arms, 2 3 legs), or -1.
        static int LimbOf(int part) => part < 2 ? -1 : part < 6 ? part & 1 : 2 + (part & 1);

        static void Closest(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2; float a = Mathf.Max(1e-6f, d1.sqrMagnitude), e = Mathf.Max(1e-6f, d2.sqrMagnitude), f = Vector3.Dot(d2, r), c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2), den = a * e - b * b;
            float s = den > 1e-6f ? Mathf.Clamp01((b * f - c * e) / den) : 0f, t = (b * s + f) / e; if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); } else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); } c1 = p1 + d1 * s; c2 = p2 + d2 * t;
        }

        void Need(int i, int limb, Vector3 at, Vector3 push) { if (limb < 0) return; float d = push.magnitude; if (d <= _deep[i, limb]) return; _deep[i, limb] = d; _push[i, limb] = push; _at[i, limb] = at; }

        float Pair(int i, int j, bool gather)
        {
            float worst = 0f; var apart = _p[i, 0] - _p[j, 0]; apart.y = 0f; apart = apart.sqrMagnitude > 1e-6f ? apart.normalized : Vector3.right;
            for (int k = 0; k < Parts; k++) for (int l = 0; l < Parts; l++)
                {
                    int A = LimbOf(k), B = LimbOf(l); if (A < 0 && B < 0) continue; float gap = Thick[k] + Thick[l]; Closest(_p[i, k], _q[i, k], _p[j, l], _q[j, l], out var x, out var y); var d = x - y; float len = d.magnitude; if (len >= gap) continue;
                    worst = Mathf.Max(worst, gap - len); if (!gather) continue;
                    // Out the short way, but never deeper into the man: always with some of the way back to one's own side.
                    var n = ((len > 1e-3f ? d / len : apart) + apart * 0.5f).normalized; float share = A < 0 ? 0f : B < 0 ? 1f : 0.5f; Need(i, A, x, n * ((gap - len + 0.006f) * share * 1.25f)); Need(j, B, y, -n * ((gap - len + 0.006f) * (1f - share) * 1.25f));
                }
            return worst;
        }

        public void Part(Transform[] men, float dt)
        {
            System.Array.Clear(_busy, 0, N); for (int i = 0; i < N; i++) for (int j = i + 1; j < N; j++) if ((men[i].position - men[j].position).sqrMagnitude < Near * Near) _busy[i] = _busy[j] = true;
            // What the limbs alone could not mend a moment ago: both stand a little further apart than the match has them.
            for (int i = 0; i < N; i++) { _shift[i] *= dt > 0f ? Mathf.Exp(-dt * 5f) : 1f; if (_shift[i].sqrMagnitude > 1e-7f) _a[i, 0].position += _shift[i]; if (_busy[i]) Read(i); }
            float before = 0f, after = 0f; bool any = false; var want = _want; for (int i = 0; i < N; i++) for (int l = 0; l < 4; l++) want[i, l] = Quaternion.identity;
            for (int pass = 0; pass < 6; pass++)
            {
                System.Array.Clear(_deep, 0, _deep.Length);
                for (int i = 0; i < N; i++) for (int j = i + 1; j < N; j++) if (_busy[i] && _busy[j] && (men[i].position - men[j].position).sqrMagnitude < Near * Near) { any = true; float w = Pair(i, j, true); if (pass == 0) before = Mathf.Max(before, w); }
                for (int i = 0; i < N; i++) if (_busy[i]) for (int l = 0; l < 4; l++) if (_deep[i, l] > 0f)
                        {
                            // Turned about its root so that the place that was inside comes out; an arm may go far, a leg only so far that he still runs.
                            int up = l < 2 ? 2 + l : 4 + l; var root = _p[i, up]; var arm = _at[i, l] - root; if (arm.sqrMagnitude < 0.0036f) arm = _q[i, up] - root; var r = Quaternion.FromToRotation(arm, arm + _push[i, l]);
                            var all = Quaternion.RotateTowards(Quaternion.identity, r * want[i, l], l < 2 ? 80f : 36f); var step = all * Quaternion.Inverse(want[i, l]); want[i, l] = all;
                            for (int k = up; k <= up + 2; k += 2) { _p[i, k] = root + step * (_p[i, k] - root); _q[i, k] = root + step * (_q[i, k] - root); }
                        }
            }
            float ease = dt <= 0f ? 0f : 1f - Mathf.Exp(-dt * 45f);
            for (int i = 0; i < N; i++) for (int l = 0; l < 4; l++)
                {
                    _turn[i, l] = Quaternion.Slerp(_turn[i, l], want[i, l], ease); if (Quaternion.Angle(_turn[i, l], Quaternion.identity) < 0.05f) continue; var t = _a[i, l < 2 ? 2 + l : 4 + l]; var tip = _b[i, l < 2 ? 4 + l : 6 + l]; var flat = tip.rotation; t.rotation = _turn[i, l] * t.rotation; if (l >= 2) tip.rotation = flat;    // the foot stays as it was to the ground
                }
            if (!any || dt <= 0f) return; for (int i = 0; i < N; i++) if (_busy[i]) Read(i);
            for (int i = 0; i < N; i++) for (int j = i + 1; j < N; j++) if (_busy[i] && _busy[j] && (men[i].position - men[j].position).sqrMagnitude < Near * Near)
                    {
                        float left = Pair(i, j, false); after = Mathf.Max(after, left); if (left < 0.01f) continue; var away = men[i].position - men[j].position; away.y = 0f; away = away.normalized * (left * Mathf.Min(1f, dt * 14f));
                        _shift[i] = Vector3.ClampMagnitude(_shift[i] + away, 0.10f); _shift[j] = Vector3.ClampMagnitude(_shift[j] - away, 0.10f);
                    }
            Frames++; Before += before; After += after; if (before > 0.04f) Bad++; if (after > 0.04f) Worse++;
        }
        readonly Vector3[] _shift = new Vector3[N]; readonly Quaternion[,] _want = new Quaternion[N, 4];
        public string Report => $"limbs: {Frames} frames with two close, deepest inside {100 * Before / Mathf.Max(1, Frames):0.0} cm before, {100 * After / Mathf.Max(1, Frames):0.0} after; over 4 cm in {Bad} before, {Worse} after";
    }
}
