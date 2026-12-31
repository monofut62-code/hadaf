using System;

namespace Hadaf.Sim.Street
{
    public enum StreetTask : byte { Goals, Quick, Sweet, Beat, Nutmeg, Clean, Turn, Tackles, Lit }

    /// The day's challenge: one short task, the same for everybody who plays that day. It is over as soon as it is done, or when the time is.
    public sealed class StreetDaily
    {
        public const int Kinds = 9;
        public StreetTask Task; public int Day, Need, Seconds, Rival, Light; public ulong Seed; public float Haiba;

        /// day: days since any fixed one. Every task comes once in nine days; the rival and the hour go round at their own pace.
        public static StreetDaily Of(int day)
        {
            int d = Math.Max(0, day); var t = (StreetTask)(d * 4 % Kinds); bool more = d / Kinds % 2 == 1; var c = new StreetDaily { Day = d, Task = t, Rival = (d * 3 + d / 5) % StreetRivals.Count, Light = d % 3, Seed = (ulong)(d + 1) * 7919, Seconds = 90 };
            switch (t)
            {
                case StreetTask.Goals: c.Need = more ? 3 : 2; break;
                case StreetTask.Quick: c.Need = 1; c.Seconds = more ? 35 : 45; break;
                case StreetTask.Lit: c.Need = 1; c.Haiba = 0.7f; break;
                case StreetTask.Sweet: c.Need = more ? 3 : 2; break;
                case StreetTask.Beat: c.Need = more ? 3 : 2; break;
                case StreetTask.Tackles: c.Need = more ? 12 : 10; break;
                case StreetTask.Clean: c.Need = 1; c.Seconds = more ? 75 : 60; break;
                default: c.Need = 1; break;
            }
            return c;
        }

        /// Before the first tick: to turn a match one must first be behind.
        public void Begin(StreetMatch m) { if (Task == StreetTask.Turn) m.Score[1] = 1; }

        /// How much of it is done, out of Need.
        public int Count(StreetMatch m)
        {
            if (Task == StreetTask.Goals || Task == StreetTask.Quick) return Math.Min(Need, m.Score[0]); if (Task == StreetTask.Turn) return m.Score[0] > m.Score[1] ? 1 : 0; if (Task == StreetTask.Clean) return m.Score[1] == 0 && Late(m) ? 1 : 0;
            int n = 0; foreach (var e in m.Events) if (e.Side == 0 && Counts(e)) n++; return Math.Min(Need, n);
        }
        bool Counts(StreetEvent e)
        {
            switch (Task)
            {
                case StreetTask.Sweet: return e.Type == StreetEventType.Sweet;
                case StreetTask.Beat: return e.Type == StreetEventType.Beaten || e.Type == StreetEventType.Nutmeg;
                case StreetTask.Nutmeg: return e.Type == StreetEventType.Nutmeg;
                case StreetTask.Tackles: return e.Type == StreetEventType.TackleWon;
                case StreetTask.Lit: return e.Type == StreetEventType.Goal && e.Value > 1f;
                default: return false;
            }
        }
        static bool Late(StreetMatch m) => m.Golden || m.Phase == StreetPhase.Over;
        public bool Done(StreetMatch m) => Count(m) >= Need;
        public bool Over(StreetMatch m) => Done(m) || Late(m) || Task == StreetTask.Clean && m.Score[1] > 0;
    }
}
