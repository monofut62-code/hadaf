using System.Collections.Generic;
using Hadaf.Sim.Street;

namespace Hadaf.Street
{
    /// Who says what in the story, in what mood. The words are in the tables: street.scene.<key>.
    public static class StreetScenes
    {
        public enum Mood { Calm, Proud, Angry, Sad, Glad }
        public struct Line { public int Who; public Mood Mood; public string Key; }
        /// Nobody on the court: the wall is seen.
        public const int Nobody = -1;
        static int Star(int chapter) => StreetMatch.PerSide + StreetRivals.Star[chapter];
        static Line L(int who, Mood mood, string key) => new Line { Who = who, Mood = mood, Key = "street.scene." + key };

        /// How the story begins, once, before the first of them.
        public static readonly Line[] Start = { L(Nobody, Mood.Calm, "start.0"), L(0, Mood.Sad, "start.1"), L(2, Mood.Angry, "start.2"), L(0, Mood.Proud, "start.3") };

        /// Who of ours answers them (0 the keeper), chapter by chapter.
        static readonly int[] Ours = { 2, 3, 1, 4, 0 };
        static readonly Mood[] First = { Mood.Glad, Mood.Glad, Mood.Angry, Mood.Proud, Mood.Calm }, Answer = { Mood.Angry, Mood.Proud, Mood.Sad, Mood.Proud, Mood.Angry };
        public static Line[] Before(int chapter) { int them = Star(chapter); var a = new List<Line> { L(them, First[chapter], $"before.{chapter}.0"), L(Ours[chapter], Answer[chapter], $"before.{chapter}.1") }; if (chapter == StreetRivals.Count - 1) a.Add(L(them, Mood.Sad, $"before.{chapter}.2")); return a.ToArray(); }

        /// His question; the player answers it with a bold word or a calm one.
        public static Line Question(int chapter) => L(Star(chapter), Mood.Proud, "ask." + chapter);
        public static string Choice(int chapter, bool bold) => $"street.scene.{(bold ? "bold" : "calm")}.{chapter}";
        public static Line[] Reply(int chapter, bool bold) => new[] { L(Star(chapter), bold ? Mood.Angry : Mood.Calm, bold ? "reply.bold" : "reply.calm") };

        /// loud: how the last man speaks, by what we said on the way (StreetStory.Loud).
        public static Line[] After(int chapter, bool loud)
        {
            int them = Star(chapter); if (chapter < StreetRivals.Count - 1) return new[] { L(them, chapter == 3 ? Mood.Calm : Mood.Glad, $"after.{chapter}.0"), L(Ours[chapter], chapter == 3 ? Mood.Sad : Mood.Glad, $"after.{chapter}.1") };
            string end = loud ? "end.loud." : "end.quiet."; return new[] { L(them, Mood.Sad, end + 0), L(them, Mood.Calm, end + 1), L(0, Mood.Glad, end + 2) };
        }
        public static Line[] Lost(bool bold) => new[] { L(1, Mood.Sad, bold ? "lost.bold" : "lost.calm") };
        /// In the last half minute, by the score.
        public static Line Late(StreetMatch m) => L(1, Mood.Calm, "late." + (m.Score[0] > m.Score[1] ? "ahead" : m.Score[0] == m.Score[1] ? "level" : "behind"));

        /// The face for it; `talk` 0..1 is how much he is speaking just now.
        public static StreetFace.Look Look(Mood mood, float talk)
        {
            var l = new StreetFace.Look { Jaw = 0.42f * talk, Teeth = 0.6f * talk };
            switch (mood) { case Mood.Proud: l.Smile = 0.25f; l.Up = 0.3f; l.Narrow = 0.15f; break; case Mood.Angry: l.Angry = 0.85f; l.Narrow = 0.2f; break; case Mood.Sad: l.Sad = 0.8f; l.Narrow = 0.15f; break; case Mood.Glad: l.Smile = 0.8f; l.Up = 0.35f; break; }
            return l;
        }
    }
}
