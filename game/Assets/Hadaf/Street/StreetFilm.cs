using System.Collections.Generic;
using System.IO;
using Hadaf.Sim.Street;
using UnityEngine;

namespace Hadaf.Street
{
    /// For checking movement by eye (-film, with -shots DIR): a second camera close to whoever acts, one picture per tick kept for a moment,
    /// and a strip of fifteen saved round each event, four ticks apart: the act before, at and after the instant that matters.
    public sealed class StreetFilm : MonoBehaviour
    {
        const int W = 400, H = 300, Keep = 96, Tiles = 15, Before = 5, Each = 4;
        /// Ticks between two pictures of a strip; -close: 2, for the dodges.
        readonly int Step = Hadaf.Platform.CommandLine.Current.Has("close") ? 2 : 4; public string Dir; Camera _cam; RenderTexture _rt; readonly Texture2D[] _ring = new Texture2D[Keep]; int _n; Vector3 _at; int _who = -1, _until;
        readonly List<(int at, string name)> _due = new List<(int, string)>(); readonly Dictionary<string, int> _count = new Dictionary<string, int>();

        void Awake()
        {
            _cam = new GameObject("FilmCam").AddComponent<Camera>(); _cam.fieldOfView = 26f; _cam.nearClipPlane = 0.1f; _cam.enabled = false; _rt = new RenderTexture(W, H, 24) { antiAliasing = 2 }; _cam.targetTexture = _rt;
            for (int i = 0; i < Keep; i++) _ring[i] = new Texture2D(W, H, TextureFormat.RGB24, false);
        }

        public void On(StreetEvent e)
        {
            string s = e.Type.ToString(); if (e.Type == StreetEventType.SkillStart) s += (StreetTrick)e.Value; if (e.Type != StreetEventType.Save && e.Type != StreetEventType.Catch && e.Type != StreetEventType.Block && e.Type != StreetEventType.TackleWon && e.Type != StreetEventType.TackleMissed && e.Type != StreetEventType.Shot && e.Type != StreetEventType.SkillStart && e.Type != StreetEventType.Goal && !(e.Type == StreetEventType.Kick && e.Player % 5 == 0)) return;
            if (e.Type == StreetEventType.Block && e.Value < 9f) return;
            _count.TryGetValue(s, out int n); if (n >= Each || _n < 30 || _due.Count > 0) return; _count[s] = n + 1; _due.Add((_n, s + n)); _who = e.Player; _until = _n + 40;
        }

        // -keeper: one shot after another at the far keeper, each to its own part of the goal, then men who come at him alone; a strip of each, seen from in front of him.
        static readonly (float y, float z, string name)[] Shots = { (0.25f, 1.45f, "low_l"), (0.25f, -1.45f, "low_r"), (1.0f, 1.5f, "mid_l"), (1.0f, -1.5f, "mid_r"), (1.9f, 1.45f, "top_l"), (1.9f, -1.45f, "top_r"), (0.3f, 0.15f, "feet"), (1.2f, 0.1f, "chest"), (2.0f, 0f, "over"), (1.1f, 0.75f, "near"), (0f, 0f, "alone1"), (0f, 0f, "alone2"), (0f, 0f, "alone3") };
        int _next = 40, _shot; bool _front;
        public void Drill(StreetMatch m)
        {
            if (m.Tick < _next || _shot >= Shots.Length || m.Phase != StreetPhase.Play) return; _next = m.Tick + 125; var s = Shots[_shot++]; _front = true; _due.Clear();
            for (int i = 0; i < StreetMatch.Count; i++) { var p = m.Players[i]; p.Act = StreetAct.None; p.Vel = default; p.Pos = new Hadaf.Sim.Vec3(-12f + i % 5, 0f, (i % 5 - 2) * 3f); }
            var k = m.Players[5]; k.Pos = new Hadaf.Sim.Vec3(15.4f, 0f, 0f); k.Heading = Mathf.PI; m.Players[0].Pos = new Hadaf.Sim.Vec3(-16f, 0f, 0f); bool run = s.name.StartsWith("alone"); var man = m.Players[4]; man.Pos = new Hadaf.Sim.Vec3(run ? 7f : 7.6f, 0f, run ? _shot % 3 - 1 : 0f); man.Heading = 0f;
            if (run) { m.Loose(4, man.Pos + new Hadaf.Sim.Vec3(0.6f, 0.11f, 0f), new Hadaf.Sim.Vec3(3f, 0f, 0f), false); }
            else { const float t = 0.40f; var from = new Hadaf.Sim.Vec3(8f, 0.11f, 0f); m.Loose(4, from, new Hadaf.Sim.Vec3(9.4f / t, (s.y - 0.11f) / t + 4.9f * t, s.z / t), true); }
            _due.Add((_n + (run ? 50 : 14), "k_" + s.name)); _who = 5; _until = _n + 120;
        }

        // -walk: one man alone goes a fixed way with the speeds and the grip the match gives him: off, stop, back, across, round, at a jog, sideways. A strip of each, and numbers.
        // -walk 5: the keeper on his line, his eyes on a ball in front of him: he waits, shuffles slowly and fast to both sides, stops, comes out, goes back.
        static readonly bool Goalie = Hadaf.Platform.CommandLine.Current.Get("walk", 0f) == 5f;
        static readonly (float s, float way, float speed, string name)[] Way = Goalie ? new (float, float, float, string)[] { (0.6f, 0f, 0f, null), (1.0f, 0f, 0f, "still"), (0.9f, 90f, 1.6f, "slow"), (0.9f, 0f, 0f, "stop"), (0.8f, 270f, 3.4f, "fast"), (0.8f, 90f, 3.4f, "back"), (0.9f, 0f, 0f, "stop2"), (0.7f, 180f, 3f, "out"), (0.9f, 0f, 2.5f, "home"), (0.8f, 0f, 0f, "end") } : new (float, float, float, string)[] { (1f, 0f, 0f, null), (1.0f, 0f, 8.6f, "off"), (0.9f, 0f, 0f, "stop"), (0.7f, 180f, 6.2f, null), (0.8f, 0f, 6.2f, "back"), (0.7f, 90f, 6.2f, "across"), (0.8f, 180f, 8.6f, null), (1.5f, 0f, 6.2f, "round"), (1.2f, 0f, 2.6f, "jog"), (1.0f, 0f, 0f, null), (1.0f, 90f, 2.2f, "sideways"), (1.0f, 0f, 0f, "still") };
        int _leg = -1, _round, _steps; float _stepMax; float _legEnds; bool _walk; static readonly int Walker = Goalie ? 5 : 4; Hadaf.Sim.Vec3 _wp, _wv; float _wh; readonly Dictionary<string, (float slip, int n, int air, float pop, float low, float lean)> _sum = new Dictionary<string, (float, int, int, float, float, float)>();
        static readonly HumanBodyBones[] Watched = { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg };
        readonly Quaternion[] _was = new Quaternion[Watched.Length]; readonly Vector3[] _foot = new Vector3[2]; readonly bool[] _toe = new bool[2], _down = new bool[2];
        public void Walk(StreetMatch m)
        {
            _walk = true; const float dt = 1f / StreetMatch.Hz; _legEnds -= dt; if (_legEnds <= 0f) { if (++_leg >= Way.Length) { _round++; foreach (var k in _sum) Debug.Log($"HADAF_WALK {k.Key}: feet on the floor slide {k.Value.slip * 100f / _round:0} cm each time, both in the air {100f * k.Value.air / Mathf.Max(1, k.Value.n):0}%, fastest joint {k.Value.pop:0} deg a frame, hips lowest {k.Value.low:0.00} m, trunk leans up to {k.Value.lean:0} deg"); Debug.Log($"HADAF_WALK pictures {_steps}, longest {_stepMax:0.0} ticks, rounds {_round}"); _leg = 0; if (_round >= 4) { Application.Quit(); _leg = Way.Length - 1; } } _legEnds = Way[_leg].s; if (Way[_leg].name != null && _round == 0) _due.Add((_n, "walk_" + Way[_leg].name)); }
            var w = Way[_leg]; if (_leg == 0) { _wp = Goalie ? new Hadaf.Sim.Vec3(15.4f, 0f, 0f) : new Hadaf.Sim.Vec3(-5f, 0f, -1f); _wv = default; _wh = Goalie ? Mathf.PI : 0f; }
            float way = w.way + (w.name == "round" ? (w.s - _legEnds) * 230f : 0f); var want = new Hadaf.Sim.Vec3(Mathf.Cos(way * Mathf.Deg2Rad), 0f, Mathf.Sin(way * Mathf.Deg2Rad)) * w.speed; var dv = want - _wv; float max = (Hadaf.Sim.Vec3.Dot(want, _wv) < 0f || w.speed == 0f ? m.T.Brake : m.T.Accel) * 0.65f * dt; if (dv.Length > max) dv = dv / dv.Length * max; _wv += dv; _wp += _wv * dt;
            var ball = Goalie ? new Hadaf.Sim.Vec3(6f, 0.11f, 0f) : new Hadaf.Sim.Vec3(6f, 0.11f, 3f); var look = Goalie || w.name == "sideways" || w.speed == 0f ? ball - _wp : want; float to = Mathf.Atan2(look.Z, look.X); _wh += Mathf.Clamp(Mathf.DeltaAngle(_wh * Mathf.Rad2Deg, to * Mathf.Rad2Deg) * Mathf.Deg2Rad, -m.T.TurnRate * dt, m.T.TurnRate * dt);
            for (int i = 0; i < StreetMatch.Count; i++) { var p = m.Players[i]; p.Act = StreetAct.None; p.Vel = default; p.Pos = new Hadaf.Sim.Vec3(-16f + i, 0f, 8.2f); }
            var me = m.Players[Walker]; me.Pos = _wp; me.Vel = _wv; me.Heading = _wh; m.Loose(-1, ball, default, false);
        }

        void Judge(StreetView v)
        {
            float each = v.Passed * StreetMatch.Hz; if (each < 0.05f) return; _steps++; _stepMax = Mathf.Max(_stepMax, each);
            if (_leg < 0 || Way[_leg].name == null) { _down[0] = _down[1] = false; }
            var a = v.Head(Walker).GetComponentInParent<Hadaf.Animation.CharacterAnimator>(); var an = a.GetComponent<Animator>(); string key = _leg < 0 ? null : Way[_leg].name; float pop = 0f;
            for (int i = 0; i < Watched.Length; i++) { var q = Quaternion.Inverse(a.transform.rotation) * an.GetBoneTransform(Watched[i]).rotation; float d = Quaternion.Angle(q, _was[i]) / Mathf.Max(1f, each); if (d > 40f && key != null) Debug.Log($"HADAF_POP {key} {Watched[i]} {d:0} at {Way[_leg].s - _legEnds:0.00}"); pop = Mathf.Max(pop, d); _was[i] = q; }
            _sum.TryGetValue(key ?? "", out var s); if (s.low == 0f) s.low = 9f;
            for (int f = 0; f < 2; f++) { var at = a.ContactPoint(f, out float h, out bool toes); bool down = h < 0.02f; if (down && _down[f] && toes == _toe[f]) { var d = at - _foot[f]; d.y = 0f; s.slip += d.magnitude; } _foot[f] = at; _toe[f] = toes; _down[f] = down; }
            s.n++; if (!_down[0] && !_down[1]) s.air++;
            Vector3 hips = an.GetBoneTransform(HumanBodyBones.Hips).position, trunk = an.GetBoneTransform(HumanBodyBones.Neck).position - hips; s.pop = Mathf.Max(s.pop, pop); s.low = Mathf.Min(s.low, hips.y); s.lean = Mathf.Max(s.lean, Vector3.Angle(trunk, Vector3.up)); if (key != null) _sum[key] = s;
        }

        public void Frame(StreetMatch m, StreetView v)
        {
            if (_walk) { Judge(v); if (_round > 0 && _due.Count == 0) return; var k = v.Head(Walker).position; k.y = 0.95f; _at = k; _cam.transform.position = k + (Goalie ? new Vector3(-4.9f, 0.5f, -2.2f) : new Vector3(1.6f, 0.5f, -5.2f)); _cam.transform.LookAt(k); _cam.fieldOfView = 27f; }
            if (_front) { var k = StreetView.U(m.Players[5].Pos); k.y = 0.85f; _cam.transform.position = k + new Vector3(-5.6f, 1.0f, -2.4f); _cam.transform.LookAt(k); _cam.fieldOfView = 38f; }
            var b = v.Ball.position; var aim = _who >= 0 && _n < _until ? Vector3.Lerp(StreetView.U(m.Players[_who].Pos), b, 0.35f) : b; aim.y = 0.8f; _at = Vector3.Lerp(_at, aim, 0.25f);
            if (!_front && !_walk) { _cam.transform.position = _at + new Vector3(0f, 2.2f, -8.5f); _cam.transform.LookAt(_at); } _cam.Render(); RenderTexture.active = _rt; _ring[_n % Keep].ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null; _n++;
            for (int i = _due.Count - 1; i >= 0; i--) if (_n > _due[i].at + (Tiles - Before) * Step) { Save(_due[i]); _due.RemoveAt(i); }
        }

        void Save((int at, string name) d)
        {
            const int C = 5; var t = new Texture2D(W * C, H * (Tiles / C), TextureFormat.RGB24, false);
            for (int i = 0; i < Tiles; i++) t.SetPixels32(W * (i % C), H * (Tiles / C - 1 - i / C), W, H, _ring[(d.at + (i - Before) * Step + Keep) % Keep].GetPixels32());
            File.WriteAllBytes(Path.Combine(Dir, "film_" + d.name + ".png"), t.EncodeToPNG()); Destroy(t);
        }
    }
}
