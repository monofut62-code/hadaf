using System.Collections.Generic;
using Hadaf.Platform;
using Hadaf.Sim.Street;
using UnityEngine;

namespace Hadaf.Street
{
    /// What the cup has given him and is kept on this computer: the stars who joined, how many cups, the ball he plays with, and the cup he is in the middle of.
    public static class StreetPrizes
    {
        /// Pictures, demos and tests win things too, but nothing of theirs is kept. (-stars 0..31, -cups N: from there.)
        static readonly bool _keep = !(CommandLine.Current.Has("day") || CommandLine.Current.Has("stars") || CommandLine.Current.Has("cups") || CommandLine.Current.Has("demo") || CommandLine.Current.Has("padtest") || CommandLine.Current.Has("ui") || CommandLine.Current.Has("bench") || CommandLine.Current.Has("shots"));
        static readonly Dictionary<string, int> _n = new Dictionary<string, int>();
        static int Get(string key) { if (!_n.TryGetValue(key, out int v)) _n[key] = v = _keep ? PlayerPrefs.GetInt("street." + key, 0) : (int)CommandLine.Current.Get(key, 0f); return v; }
        static void Set(string key, int v) { _n[key] = v; if (_keep) { PlayerPrefs.SetInt("street." + key, v); PlayerPrefs.Save(); } }

        /// A bit for each neighbourhood whose star has joined us.
        public static int Stars { get => Get("stars") & 31; set => Set("stars", value); }
        public static int Cups { get => Get("cups"); set => Set("cups", value); }

        /// The balls: the first is everybody's, each cup won brings another.
        public static readonly Color[] Paint = { new Color(1.2f, 1.2f, 1.2f), new Color(1.7f, 1.12f, 0.22f), new Color(1.8f, 0.42f, 0.12f), new Color(0.22f, 1.35f, 1.05f), new Color(1.6f, 0.45f, 1.15f), new Color(0.75f, 0.55f, 1.9f) };
        /// The last one is not the cup's: it comes with this many days' challenges done.
        public const int DaysForBall = 5;
        static bool Has(int ball) => ball == Paint.Length - 1 ? Days >= DaysForBall : ball <= Cups;
        public static int Balls { get { int n = 0; for (int i = 0; i < Paint.Length; i++) if (Has(i)) n++; return n; } }
        public static int Ball { get { int b = Mathf.Clamp(Get("ball"), 0, Paint.Length - 1); return Has(b) ? b : 0; } set => Set("ball", value); }
        public static int NextBall(int turn) { int b = Ball; do b = (b + turn + Paint.Length) % Paint.Length; while (!Has(b)); return b; }

        // ------------------------------------------------------------------ the day's challenge
        /// Today, as this computer has it, in days since 2026 began. (-day N: that one.)
        public static int Today => (int)CommandLine.Current.Get("day", (float)(System.DateTime.Today - new System.DateTime(2026, 1, 1)).TotalDays);
        /// How many days' challenges were done in all, and how many of them one day after another up to now.
        public static int Days => Get("days");
        public static bool DayDone => Get("day.last") == Today + 1;
        public static int Streak { get { int last = Get("day.last") - 1; return last == Today || last == Today - 1 ? Get("day.streak") : 0; } }
        /// False when it was done already.
        public static bool DayWon() { if (DayDone) return false; int run = Streak + 1; Set("day.streak", run); Set("day.last", Today + 1); Set("days", Days + 1); return true; }

        static StreetCup _cup; static bool _read;
        public static StreetCup Cup { get { if (!_read) { _read = true; _cup = _keep ? StreetCup.Load(PlayerPrefs.GetString("street.cup", "")) : null; } return _cup; } }
        public static void Put(StreetCup c) { _read = true; _cup = c; if (_keep) { PlayerPrefs.SetString("street.cup", c.Save()); PlayerPrefs.Save(); } }

        // ------------------------------------------------------------------ the cup itself
        // Radius and height, cm, from the foot up and back down the inside of the bowl.
        static readonly float[] Line = { 0, 0, 9, 0, 9.5f, 1, 9.5f, 5, 8.6f, 6, 5, 7, 2.6f, 9.5f, 2, 13, 2.2f, 16, 3.6f, 17.5f, 3.6f, 19, 2.4f, 20.5f, 3.5f, 23, 7.5f, 26, 10.6f, 31, 12, 38, 12.6f, 45, 13.6f, 47, 13.2f, 47.6f, 12, 46, 11.2f, 38, 9.6f, 32, 6, 28, 0, 26.5f };
        /// A cup turned from a line, with two handles bent from a rod: 48 cm, standing on its foot.
        public static GameObject Trophy(Material like, Transform parent)
        {
            var v = new List<Vector3>(); var t = new List<int>(); const int Round = 32; int rings = Line.Length / 2;
            for (int i = 0; i < rings; i++) for (int k = 0; k <= Round; k++) { float a = k * 2f * Mathf.PI / Round; v.Add(new Vector3(Mathf.Cos(a) * Line[i * 2], Line[i * 2 + 1], Mathf.Sin(a) * Line[i * 2]) * 0.01f); }
            void Skin(int from, int rows, int cols) { for (int i = 0; i + 1 < rows; i++) for (int k = 0; k < cols; k++) { int a = from + i * (cols + 1) + k, b = a + cols + 1; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); } }
            Skin(0, rings, Round);
            foreach (float side in new[] { 1f, -1f })
            {
                const int Steps = 18, Thick = 8; int from = v.Count;
                for (int i = 0; i <= Steps; i++)
                {
                    float u = i / (float)Steps, a = Mathf.Lerp(-1.25f, 1.45f, u); var c = new Vector3(11f + 7.5f * Mathf.Cos(a), 35.5f + 7.5f * Mathf.Sin(a), 0f); var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    for (int k = 0; k <= Thick; k++) { float b = k * 2f * Mathf.PI / Thick; var p = c + (outward * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b)) * 1.05f; v.Add(new Vector3(p.x * side, p.y, p.z * side) * 0.01f); }
                }
                Skin(from, Steps + 1, Thick);
            }
            var mesh = new Mesh { name = "Cup" }; mesh.SetVertices(v); mesh.SetUVs(0, v.ConvertAll(p => new Vector2(0.5f, 0.5f))); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            var o = new GameObject("Cup"); o.transform.SetParent(parent, false); o.AddComponent<MeshFilter>().sharedMesh = mesh; var m = new Material(like); m.SetColor("_BaseColor", new Color(2.6f, 1.6f, 0.34f, 0.92f)); m.SetTexture("_BumpMap", null); m.SetTexture("_BaseMap", Texture2D.whiteTexture); m.SetFloat("_Skin", 0f); m.SetFloat("_Grain", 0f); m.SetFloat("_Rim", 1.6f); o.AddComponent<MeshRenderer>().sharedMaterial = m; o.SetActive(false); return o;
        }
    }
}
