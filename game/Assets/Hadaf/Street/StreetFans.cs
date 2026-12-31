using System.Collections.Generic;
using Hadaf.Platform;
using Hadaf.Sim.Street;
using UnityEngine;

namespace Hadaf.Street
{
    /// How many of the neighbours come for us: 0 almost nobody, 50 as at first, 100 the whole roof. Each finished match moves it, by the result first and by how it was played second.
    public static class StreetFans
    {
        public const string Kept = "street.fans"; const int First = 50;
        /// Pictures, demos and tests judge too, but nothing of theirs is kept. (-fans 0..100 starts from there.)
        static readonly bool _keep = !(CommandLine.Current.Has("fans") || CommandLine.Current.Has("demo") || CommandLine.Current.Has("padtest") || CommandLine.Current.Has("ui") || CommandLine.Current.Has("bench"));
        static int _now = -1;
        public static int Now
        {
            get { if (_now < 0) _now = Mathf.Clamp(_keep ? PlayerPrefs.GetInt(Kept, First) : (int)CommandLine.Current.Get("fans", First), 0, 100); return _now; }
            private set { _now = Mathf.Clamp(value, 0, 100); if (_keep) { PlayerPrefs.SetInt(Kept, _now); PlayerPrefs.Save(); } }
        }

        /// What a match does to it. Won by one +10, by four +22, lost the same downwards, a draw 0; the play adds or takes up to 8. So no win costs people and no defeat brings any.
        public static int Worth(int us, int them, int winner, float play)
        {
            int side = winner == 0 ? 1 : winner == 1 ? -1 : 0; return Mathf.RoundToInt(side * (6 + 4 * Mathf.Clamp(Mathf.Abs(us - them), 1, 4)) + Mathf.Clamp(play, -8f, 8f));
        }

        /// How it was played, against how they played: shots, men beaten, nutmegs.
        public static float Play(IReadOnlyList<StreetEvent> events)
        {
            float sum = 0f; foreach (var e in events) sum += (e.Side == 0 ? 1f : -1f) * (e.Type == StreetEventType.Shot ? 0.7f : e.Type == StreetEventType.Beaten ? 0.5f : e.Type == StreetEventType.Nutmeg ? 1.2f : 0f); return sum;
        }

        /// What a match moves on top when a bold word was said before it: up when it is won, down when it is lost.
        public const int Boast = 6;
        public static void Judge(StreetMatch m, bool bold = false) { int was = Now; float play = Play(m.Events); Now = was + Worth(m.Score[0], m.Score[1], m.Winner, play) + (!bold ? 0 : m.Winner == 0 ? Boast : m.Winner == 1 ? -Boast : 0); Debug.Log($"HADAF_FANS {m.Score[0]}-{m.Score[1]} play={play:0.0} {was} -> {Now}"); }

        /// Two people play each other: the roof is nobody's.
        public static bool Even;
        /// How loud a side's people are, 1 as at first.
        public static float Loud(int side) { float f = Even ? 0.5f : Now / 100f; return side == 0 ? Mathf.Lerp(0.35f, 1.3f, f) : Mathf.Lerp(1.25f, 0.6f, f); }
    }
}
