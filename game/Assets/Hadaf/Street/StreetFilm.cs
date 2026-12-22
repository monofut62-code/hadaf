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
        const int W = 400, H = 300, Keep = 96, Tiles = 15, Step = 4, Before = 5, Each = 4;
        public string Dir; Camera _cam; RenderTexture _rt; readonly Texture2D[] _ring = new Texture2D[Keep]; int _n; Vector3 _at; int _who = -1, _until;
        readonly List<(int at, string name)> _due = new List<(int, string)>(); readonly Dictionary<string, int> _count = new Dictionary<string, int>();

        void Awake()
        {
            _cam = new GameObject("FilmCam").AddComponent<Camera>(); _cam.fieldOfView = 26f; _cam.nearClipPlane = 0.1f; _cam.enabled = false; _rt = new RenderTexture(W, H, 24) { antiAliasing = 2 }; _cam.targetTexture = _rt;
            for (int i = 0; i < Keep; i++) _ring[i] = new Texture2D(W, H, TextureFormat.RGB24, false);
        }

        public void On(StreetEvent e)
        {
            string s = e.Type.ToString(); if (e.Type != StreetEventType.Save && e.Type != StreetEventType.Catch && e.Type != StreetEventType.Block && e.Type != StreetEventType.TackleWon && e.Type != StreetEventType.TackleMissed && e.Type != StreetEventType.Shot && e.Type != StreetEventType.SkillStart && e.Type != StreetEventType.Goal && !(e.Type == StreetEventType.Kick && e.Player % 5 == 0)) return;
            if (e.Type == StreetEventType.Block && e.Value < 9f) return;
            _count.TryGetValue(s, out int n); if (n >= Each || _n < 30 || _due.Count > 0) return; _count[s] = n + 1; _due.Add((_n, s + n)); _who = e.Player; _until = _n + 40;
        }

        public void Frame(StreetMatch m, StreetView v)
        {
            var b = v.Ball.position; var aim = _who >= 0 && _n < _until ? Vector3.Lerp(StreetView.U(m.Players[_who].Pos), b, 0.35f) : b; aim.y = 0.8f; _at = Vector3.Lerp(_at, aim, 0.25f);
            _cam.transform.position = _at + new Vector3(0f, 2.2f, -8.5f); _cam.transform.LookAt(_at); _cam.Render(); RenderTexture.active = _rt; _ring[_n % Keep].ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null; _n++;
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
