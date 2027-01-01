using System.Collections.Generic;
using Hadaf.Sim.Street;
using UnityEngine;

namespace Hadaf.Street
{
    /// A living face on a head that was made with a still one. The jaw, the corners of the mouth and the brows are moved by shapes worked out here from where each
    /// point of the head lies (the jaw's share, the mouth and the eyes are told by tools/people/looks.py); the lids, the teeth and the inside of the mouth are painted by HaibaPlayer.shader, which is told the same place in a second set of coordinates.
    public sealed class StreetFace
    {
        /// How far the jaw drops at most, in metres (HaibaPlayer.shader is given it).
        public const float Drop = 0.027f;
        const float MouthY = 1.6322f, EyeX = 0.0318f;
        static readonly int Face = Shader.PropertyToID("_Face"), Tone = Shader.PropertyToID("_Tone");

        /// Jaw 0..1, smile 0..1, brows raised, brows drawn down (anger), brows and corners of grief, teeth 0..1, lids narrowed.
        public struct Look { public float Jaw, Smile, Up, Angry, Sad, Teeth, Narrow; }

        readonly SkinnedMeshRenderer _head; readonly MaterialPropertyBlock _block = new MaterialPropertyBlock(); readonly Color _tone; readonly int _who; Look _now; float _next, _blink = 1f, _cross, _shout, _call; public int Near { get; private set; }
        public Look Forced; public bool Force;

        public StreetFace(SkinnedMeshRenderer head, Transform root, int who, StreetSquad.Man man, bool capped = false)
        {
            _head = head; _who = who; _tone = man.Skin; _next = 0.7f + who * 0.37f; var mesh = Object.Instantiate(head.sharedMesh); mesh.name = "Face " + who; var v = mesh.vertices; int n = v.Length; var bones = head.bones; var bind = mesh.bindposes; var w = mesh.boneWeights; var normals = mesh.normals; var told = mesh.uv; var kind = new Color[n]; var along = new Vector4[n]; var at = new List<Vector3>(n);
            Vector3[] jaw = new Vector3[n], smile = new Vector3[n], up = new Vector3[n], angry = new Vector3[n], sad = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var m = root.worldToLocalMatrix * bones[w[i].boneIndex0].localToWorldMatrix * bind[w[i].boneIndex0]; Vector3 p = m.MultiplyPoint3x4(v[i]); at.Add(p); var back = m.inverse; v[i] = back.MultiplyPoint3x4(Set(man.Shaped(capped ? Under(p) : p))); normals[i] = back.MultiplyVector(StreetSquad.Turned(p, m.MultiplyVector(normals[i]).normalized, man)).normalized; float x = Mathf.Abs(p.x), s = Mathf.Sign(p.x), front = Mathf.InverseLerp(0.035f, 0.065f, p.z);
                Vector3 To(float dx, float dy, float dz) => back.MultiplyVector(new Vector3(dx * s, dy, dz));
                float what = Mathf.Floor(told[i].x), j = told[i].y; kind[i] = new Color((told[i].x - what) / 0.9f, what == 1f ? 1f : 0f, what == 2f ? 1f : 0f, j); var t = Vector3.Cross(Vector3.up, normals[i]).normalized; along[i] = new Vector4(t.x, t.y, t.z, -1f); jaw[i] = To(0f, -Drop * j, -0.005f * j);
                float corner = Bump(x, p.y, 0.026f, MouthY, 0.015f) * front, cheek = Bump(x, p.y, 0.043f, 1.657f, 0.017f) * front; smile[i] = To(0.0055f * corner, 0.0060f * corner + 0.0035f * cheek, 0.0035f * cheek - 0.002f * corner);
                float inner = Bump(x, p.y, 0.013f, 1.716f, 0.012f) * front, outer = Bump(x, p.y, 0.047f, 1.717f, 0.013f) * front, whole = Mathf.Exp(-Sq((p.y - 1.719f) / 0.012f)) * Mathf.InverseLerp(0.066f, 0.050f, x) * front;
                up[i] = To(0f, 0.0065f * whole, 0f); angry[i] = To(-0.0025f * inner, -0.0065f * inner + 0.0015f * outer, 0.0025f * inner); sad[i] = To(-0.001f * inner, 0.0060f * inner - 0.0030f * outer - 0.0050f * corner, 0f);
                if (front > 0.5f && x < 0.03f && Mathf.Abs(p.y - MouthY) < 0.015f) Near++;
            }
            mesh.vertices = v; mesh.normals = normals; mesh.tangents = along; mesh.colors = kind; mesh.SetUVs(1, at); int k = 0; foreach (var d in new[] { jaw, smile, up, angry, sad }) mesh.AddBlendShapeFrame("f" + k++, 100f, d, null, null); mesh.UploadMeshData(false); head.sharedMesh = mesh;
        }

        /// The crown of the new head drawn in under a cap of hair made for the older ones, so that no skull shows through it.
        static Vector3 Under(Vector3 p) { var c = new Vector3(0f, 1.700f, -0.020f); return c + (p - c) * (1f - 0.045f * Mathf.SmoothStep(0f, 1f, (p.y - 1.745f) / 0.025f) * Mathf.SmoothStep(0f, 1f, (0.075f - p.z) / 0.035f)); }

        /// The head sits lower on the neck than the skeleton has it: the bones were made for a longer one.
        static Vector3 Set(Vector3 p) { p.y -= 0.020f * Mathf.SmoothStep(0f, 1f, (p.y - 1.490f) / 0.075f); return p; }

        /// The hair goes with the head under it.
        public static void Hair(SkinnedMeshRenderer hair, Transform root, StreetSquad.Man man)
        {
            var mesh = Object.Instantiate(hair.sharedMesh); var v = mesh.vertices; var bones = hair.bones; var bind = mesh.bindposes; var w = mesh.boneWeights; var at = new List<Vector3>(v.Length);
            for (int i = 0; i < v.Length; i++) { var m = root.worldToLocalMatrix * bones[w[i].boneIndex0].localToWorldMatrix * bind[w[i].boneIndex0]; var p = m.MultiplyPoint3x4(v[i]); at.Add(p); v[i] = m.inverse.MultiplyPoint3x4(Set(man.Shaped(p))); }
            mesh.vertices = v; mesh.SetUVs(1, at); mesh.UploadMeshData(false); hair.sharedMesh = mesh;
        }

        static float Sq(float a) => a * a;
        static float Bump(float x, float y, float cx, float cy, float r) => Mathf.Exp(-(Sq(x - cx) + Sq(y - cy)) / (r * r));
        public void Cross(float seconds) => _cross = Mathf.Max(_cross, seconds);
        public void Shout(float seconds) => _shout = Mathf.Max(_shout, seconds);

        /// What he feels: `kind` is the piece of the party he is in (-1: none).
        Look Feel(StreetMatch m, StreetPlayer p, int kind, float t, float dt)
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(t * 9f + _who * 1.7f) * Mathf.Sin(t * 3.1f + _who); _cross -= dt; _shout -= dt;
            if (kind >= StreetParty.Sad)
            {
                // The first moment is anger for some, then it sinks in.
                if (t < 1.3f && (p.Id + m.Party) % 2 == 0) return new Look { Jaw = 0.35f + 0.45f * wave, Angry = 1f, Teeth = 1f, Narrow = 0.25f }; return new Look { Jaw = 0.10f, Sad = 1f, Narrow = 0.25f };
            }
            if (kind == 1) return new Look { Smile = 0.25f, Angry = 0.55f, Narrow = 0.30f };                                    // not a word
            if (kind == 5) return new Look { Smile = 1f, Jaw = 0.12f, Teeth = 1f, Up = 0.9f };                                  // I cannot hear you
            if (kind >= 0) return new Look { Jaw = 0.35f + 0.65f * wave, Smile = 0.75f, Up = 0.35f + 0.4f * wave, Teeth = 1f, Narrow = 0.30f };
            if (_shout > 0f) return new Look { Jaw = 0.55f + 0.35f * wave, Up = 0.4f, Teeth = 0.8f };
            if (p.Act == StreetAct.Shoot || p.Act == StreetAct.Tackle || p.Act == StreetAct.Dive || p.Act == StreetAct.Save) return new Look { Jaw = 0.16f, Smile = 0.35f, Angry = 0.9f, Teeth = 1f, Narrow = 0.40f };   // teeth together
            if (p.Act == StreetAct.Stumble) return new Look { Jaw = 0.4f, Sad = 0.8f, Teeth = 0.6f, Narrow = 0.6f };
            if (_cross > 0f) return new Look { Jaw = 0.20f + 0.45f * wave, Angry = 1f, Teeth = 1f, Narrow = 0.20f };
            float run = Mathf.InverseLerp(3.5f, 7.5f, p.Vel.Length); return new Look { Jaw = run * (0.14f + 0.12f * Mathf.Sin(Time.time * 7f + _who)), Angry = 0.35f * run, Sad = 0.15f * run, Teeth = 0.3f };
        }

        public void Frame(StreetMatch m, StreetPlayer p, int kind, float t, float dt)
        {
            if (m.Phase == StreetPhase.Play && p.Keeper && (_call -= dt) <= 0f) { _call = Random.Range(5f, 11f); Shout(0.8f); }     // the keeper orders his men about
            var to = Force ? Forced : Feel(m, p, kind, t, dt); float k = 1f - Mathf.Exp(-dt * 13f);
            _now.Jaw = Mathf.Lerp(_now.Jaw, to.Jaw, k); _now.Smile = Mathf.Lerp(_now.Smile, to.Smile, k); _now.Up = Mathf.Lerp(_now.Up, to.Up, k); _now.Angry = Mathf.Lerp(_now.Angry, to.Angry, k); _now.Sad = Mathf.Lerp(_now.Sad, to.Sad, k); _now.Teeth = Mathf.Lerp(_now.Teeth, to.Teeth, k); _now.Narrow = Mathf.Lerp(_now.Narrow, to.Narrow, k);
            if ((_next -= dt) <= 0f) { _next = Random.value < 0.15f ? 0.28f : Random.Range(1.8f, 5.5f); _blink = 0f; } _blink = Mathf.Min(1f, _blink + dt / 0.17f); float lid = Mathf.Max(_now.Narrow, Mathf.Clamp01(1.5f * Mathf.Sin(Mathf.PI * _blink)));
            _head.SetBlendShapeWeight(0, 100f * _now.Jaw); _head.SetBlendShapeWeight(1, 100f * _now.Smile); _head.SetBlendShapeWeight(2, 100f * _now.Up); _head.SetBlendShapeWeight(3, 100f * _now.Angry); _head.SetBlendShapeWeight(4, 100f * _now.Sad);
            _block.SetVector(Face, new Vector4(lid, Drop * Mathf.Clamp01(_now.Jaw), _now.Smile - 0.8f * _now.Sad, _now.Teeth)); _block.SetColor(Tone, _tone); _head.SetPropertyBlock(_block);
        }
    }
}
