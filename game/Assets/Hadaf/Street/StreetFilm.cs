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

        public void Frame(StreetMatch m, StreetView v)
        {
            if (_front) { var k = StreetView.U(m.Players[5].Pos); k.y = 0.85f; _cam.transform.position = k + new Vector3(-5.6f, 1.0f, -2.4f); _cam.transform.LookAt(k); _cam.fieldOfView = 38f; }
            var b = v.Ball.position; var aim = _who >= 0 && _n < _until ? Vector3.Lerp(StreetView.U(m.Players[_who].Pos), b, 0.35f) : b; aim.y = 0.8f; _at = Vector3.Lerp(_at, aim, 0.25f);
            if (!_front) { _cam.transform.position = _at + new Vector3(0f, 2.2f, -8.5f); _cam.transform.LookAt(_at); } _cam.Render(); RenderTexture.active = _rt; _ring[_n % Keep].ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null; _n++;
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
