using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Hadaf.Street
{
    /// Shirts and shorts that hang and swing: the hem of each is a ring of weights on threads, with springs between neighbours, moved by gravity, the wind of his own running and the
    /// thighs that push against it. Each weight is a bone, and the cloth above follows it less and less up to the waist: shadows, reflections and near and far shapes all agree.
    /// Presentation only; nothing goes back to the match.
    public sealed class StreetCloth
    {
        const int Shirt = 12, Leg = 7, All = Shirt + 2 * Leg; const float Hem = 0.845f, Waist = 1.10f, Cuff = 0.615f, Crotch = 0.80f;
        /// What is the same for all men in one body: the mesh with its new weights, and where the hems lie in the man's own space.
        sealed class Cut { public Mesh Mesh; public readonly Vector3[] Rest = new Vector3[All]; }
        static readonly Dictionary<Mesh, Cut> Cuts = new Dictionary<Mesh, Cut>();

        readonly Transform _root, _hips; readonly Transform[] _thigh = new Transform[2], _knee = new Transform[2], _bone = new Transform[All], _of = new Transform[All];
        readonly Vector3[] _rest = new Vector3[All], _pin = new Vector3[All], _at = new Vector3[All], _was = new Vector3[All], _held = new Vector3[All], _out = new Vector3[All]; readonly Quaternion[] _turn = new Quaternion[All]; readonly float[] _long = new float[All], _side = new float[All], _keep = new float[All * 2]; bool _set; readonly float[] _lift = new float[2]; readonly Vector3 _up;
        /// The furthest a hem has been from where it hangs at rest, for checks.
        public static float Most;

        public static void Forget() { foreach (var c in Cuts.Values) if (c.Mesh) Object.Destroy(c.Mesh); Cuts.Clear(); }
        static int Part(int j) => j < Shirt ? 0 : j < Shirt + Leg ? 1 : 2;
        static int Next(int j) => j < Shirt ? (j + 1) % Shirt : j < Shirt + Leg ? Shirt + (j - Shirt + 1) % Leg : Shirt + Leg + (j - Shirt - Leg + 1) % Leg;

        /// body: the new body, already on the man's bones, he himself in the pose he was made in.
        public StreetCloth(Transform man, SkinnedMeshRenderer body)
        {
            _root = man; var bones = body.bones; Transform Named(string n) => bones.First(b => b.name.EndsWith(n)); _hips = Named("Hips"); for (int s = 0; s < 2; s++) { _thigh[s] = Named(s == 0 ? "LeftUpLeg" : "RightUpLeg"); _knee[s] = Named(s == 0 ? "LeftLeg" : "RightLeg"); }
            var source = body.sharedMesh; if (!Cuts.TryGetValue(source, out var cut) || !cut.Mesh) Cuts[source] = cut = Make(source, bones);
            for (int j = 0; j < All; j++)
            {
                int part = Part(j); var of = _of[j] = part == 0 ? _hips : _thigh[part - 1]; var b = _bone[j] = new GameObject("Cloth " + j).transform; b.SetParent(man, false); b.localPosition = cut.Rest[j]; b.localRotation = Quaternion.identity; var m = Middle(part); var away = new Vector3(cut.Rest[j].x - m.x, 0f, cut.Rest[j].z - m.z).normalized; _out[j] = of.InverseTransformDirection(man.TransformDirection(away));
                Vector3 c = part == 0 ? new Vector3(0f, Waist, 0f) : man.InverseTransformPoint(of.position), pin = cut.Rest[j]; pin.y = part == 0 ? Waist - 0.02f : Crotch; if (part > 0) { pin.x = Mathf.Lerp(pin.x, c.x, 0.15f); }
                _rest[j] = of.InverseTransformPoint(b.position + man.TransformDirection(away) * (part == 0 ? 0.007f : 0.002f));      // the shirt a little off the shorts
                _pin[j] = of.InverseTransformPoint(man.TransformPoint(pin)); _turn[j] = Quaternion.Inverse(of.rotation) * b.rotation; _long[j] = Vector3.Distance(b.position, man.TransformPoint(pin));
            }
            _up = Quaternion.Inverse(_hips.rotation) * man.up;
            for (int j = 0; j < All; j++) { _side[j] = Vector3.Distance(_bone[j].position, _bone[Next(j)].position); for (int s = 0; s < 2; s++) _keep[j * 2 + s] = Mathf.Min(0.112f, Away(_bone[j].position, s, out _) - 0.004f); }
            body.sharedMesh = cut.Mesh; body.bones = bones.Concat(_bone).ToArray(); body.quality = SkinQuality.Auto;
        }

        /// How far a point is from the line of the thigh, and which way.
        float Away(Vector3 p, int s, out Vector3 way) { Vector3 a = _thigh[s].position, d = _knee[s].position - a; way = p - (a + d * Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude)); return way.magnitude; }

        Cut Make(Mesh source, Transform[] bones)
        {
            var cut = new Cut { Mesh = Object.Instantiate(source) }; cut.Mesh.name = source.name + " with cloth"; var v = source.vertices; var uv = source.uv; var bind = source.bindposes.ToList(); int n = v.Length, hips = System.Array.IndexOf(bones, _hips), legs = System.Array.IndexOf(bones, _thigh[0]);
            // The mesh was made in the pose he now stands in: any bone takes it to his own space.
            var home = _root.worldToLocalMatrix * _hips.localToWorldMatrix * bind[hips]; var at = new Vector3[n]; var kind = new int[n]; var seam = new Dictionary<Vector3Int, int>();
            Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 20000f);
            for (int i = 0; i < n; i++)
            {
                var p = at[i] = home.MultiplyPoint3x4(v[i]); var q = uv[i]; bool front = q.x < 0.525f && q.y < 0.355f, limb = q.y > 0.675f;
                kind[i] = limb || Mathf.Abs(p.x) > 0.30f ? 0 : front && p.y > 0.82f && !(q.y > 0.325f && q.x > 0.265f) ? 1 : p.y < 0.88f && p.y > 0.595f ? p.x > 0f == _thigh[0].position.x > _hips.position.x ? 2 : 3 : 0;
                // Where shirt and shorts are sewn together nothing moves.
                var key = Key(p); seam[key] = seam.TryGetValue(key, out int k) && k != kind[i] ? 0 : kind[i];
            }
            for (int i = 0; i < n; i++) kind[i] = seam[Key(at[i])];
            // The hems, a weight for every so many degrees.
            for (int j = 0; j < All; j++)
            {
                int part = Part(j), count = part == 0 ? Shirt : Leg, first = part == 0 ? 0 : Shirt + (part - 1) * Leg; float a = (j - first) * 360f / count; Vector3 c = Middle(part), sum = Vector3.zero; float all = 0f;
                for (int i = 0; i < n; i++) if (kind[i] == part + 1 && Mathf.Abs(at[i].y - (part == 0 ? Hem : Cuff)) < 0.022f) { float w = Mathf.Max(0f, 1f - Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(at[i].x - c.x, at[i].z - c.z) * Mathf.Rad2Deg, a)) * count / 360f); sum += at[i] * w; all += w; }
                var way = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, Mathf.Cos(a * Mathf.Deg2Rad)); var rest = all > 0.01f ? sum / all : c + way * 0.1f; cut.Rest[j] = new Vector3(rest.x, part == 0 ? Hem : Cuff, rest.z);
                bind.Add(Matrix4x4.Translate(-cut.Rest[j]) * home);
            }
            var per = source.GetBonesPerVertex(); var old = source.GetAllBoneWeights(); var count2 = new Unity.Collections.NativeArray<byte>(n, Unity.Collections.Allocator.Temp); var weights = new List<BoneWeight1>(n * 5); int read = 0; var mine = new List<BoneWeight1>(8);
            for (int i = 0; i < n; i++)
            {
                mine.Clear(); float share = 0f; if (kind[i] > 0) { share = kind[i] == 1 ? Mathf.InverseLerp(Waist, Hem + 0.05f, at[i].y) : Mathf.InverseLerp(Crotch, Cuff + 0.01f, at[i].y); share = share * share * (3f - 2f * share); if (share < 0.02f) share = 0f; }
                for (int k = 0; k < per[i]; k++) { var w = old[read++]; w.weight *= 1f - share; if (w.weight > 0.004f) mine.Add(w); }
                if (share > 0f)
                {
                    int part = kind[i] - 1, count = part == 0 ? Shirt : Leg, first = part == 0 ? 0 : Shirt + (part - 1) * Leg; var c = Middle(part); float a = Mathf.Repeat(Mathf.Atan2(at[i].x - c.x, at[i].z - c.z) * Mathf.Rad2Deg / 360f * count, count); int j = (int)a % count; a -= (int)a;
                    if (a < 0.996f) mine.Add(new BoneWeight1 { boneIndex = bones.Length + first + j, weight = share * (1f - a) }); if (a > 0.004f) mine.Add(new BoneWeight1 { boneIndex = bones.Length + first + (j + 1) % count, weight = share * a });
                }
                float total = 0f; foreach (var w in mine) total += w.weight; mine.Sort((x, y) => y.weight.CompareTo(x.weight)); count2[i] = (byte)mine.Count; foreach (var w in mine) weights.Add(new BoneWeight1 { boneIndex = w.boneIndex, weight = w.weight / total });
            }
            var flat = new Unity.Collections.NativeArray<BoneWeight1>(weights.ToArray(), Unity.Collections.Allocator.Temp); cut.Mesh.boneWeights = null; cut.Mesh.bindposes = bind.ToArray(); cut.Mesh.SetBoneWeights(count2, flat); count2.Dispose(); flat.Dispose();
            Debug.Log($"HADAF_CLOTH {source.name}: {n} points, shirt {kind.Count(k => k == 1)}, shorts {kind.Count(k => k > 1)}, shapes {cut.Mesh.lodCount}"); return cut;
        }

        Vector3 Middle(int part) { if (part == 0) return new Vector3(0f, 0f, -0.01f); var p = _root.InverseTransformPoint((_thigh[part - 1].position + _knee[part - 1].position) * 0.5f); return new Vector3(p.x, 0f, p.z); }

        /// After the pose is set. dt 0: the hems stay as they hang.
        public void Step(float dt, Vector3 wind)
        {
            int parts = dt > 0f ? Mathf.Clamp(Mathf.CeilToInt(dt * 100f), 1, 4) : 0; if (_set && (_hips.TransformPoint(_held[0]) - _at[0]).sqrMagnitude > 0.8f * 0.8f) _set = false;
            if (!_set) { for (int j = 0; j < All; j++) _at[j] = _was[j] = _of[j].TransformPoint(_rest[j]); _set = true; }
            else if (parts == 0) for (int j = 0; j < All; j++) _at[j] = _was[j] = _of[j].TransformPoint(_held[j]);
            // A thigh that is lifted fills the shirt: the hem lies on the shorts, not in them.
            for (int s = 0; s < 2; s++) _lift[s] = Mathf.InverseLerp(0.92f, 0.55f, Vector3.Dot((_thigh[s].position - _knee[s].position).normalized, _hips.rotation * _up));
            float h = parts > 0 ? dt / parts : 0f, drag = 1f - Mathf.Exp(-h * 5.5f), shape = 1f - Mathf.Exp(-h * 9f);
            for (int k = 0; k < parts; k++)
            {
                for (int j = 0; j < All; j++)
                {
                    // Air takes it back, gravity down, and the way it is cut home.
                    var v = (_at[j] - _was[j]) / h; v += (wind - v) * drag; v.y -= 7f * h; _was[j] = _at[j]; _at[j] += v * h; _at[j] += (_of[j].TransformPoint(_rest[j]) - _at[j]) * shape;
                }
                for (int turn = 0; turn < 2; turn++) for (int j = 0; j < All; j++)
                    {
                        int next = Next(j); var d = _at[next] - _at[j]; float l = d.magnitude, want = Mathf.Clamp(l, _side[j] * 0.80f, _side[j] * 1.12f); if (l > 1e-4f && l != want) { d *= (l - want) / l * 0.5f; _at[j] += d; _at[next] -= d; }
                        // The thread it hangs on does not stretch; and it never goes into a thigh.
                        var pin = _of[j].TransformPoint(_pin[j]); d = _at[j] - pin; l = d.magnitude; want = Mathf.Clamp(l, _long[j] * 0.86f, _long[j] * 1.03f); if (l > 1e-4f) _at[j] = pin + d * (want / l);
                        for (int s = 0; s < 2; s++) { if (Part(j) == 2 - s) continue; float away = Away(_at[j], s, out var way), keep = Part(j) == 0 ? Mathf.Lerp(_keep[j * 2 + s], 0.150f, _lift[s]) : _keep[j * 2 + s] * 0.86f; if (away < keep && away > 1e-4f) _at[j] += way * ((keep - away) / away); }
                        // Nor into the man: the shorts are right under the shirt, the skin a little further under the shorts.
                        var o = _of[j].TransformDirection(_out[j]); float deep = Vector3.Dot(_at[j] - _of[j].TransformPoint(_rest[j]), o), least = Part(j) == 0 ? 0f : -0.018f; if (deep < least) _at[j] += o * (least - deep);
                    }
            }
            for (int j = 0; j < All; j++)
            {
                var home = _of[j].TransformPoint(_rest[j]); var off = _at[j] - home; float far = off.magnitude; if (far > 0.24f) { off *= 0.24f / far; _at[j] = home + off; } if (far > Most) Most = Mathf.Min(far, 0.24f);
                _held[j] = _of[j].InverseTransformPoint(_at[j]); var pin = _of[j].TransformPoint(_pin[j]); _bone[j].SetPositionAndRotation(_at[j], Quaternion.FromToRotation(home - pin, _at[j] - pin) * _of[j].rotation * _turn[j]);
            }
        }
    }
}
