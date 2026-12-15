using System;
using System.Collections.Generic;
using System.IO;
using Hadaf.Localisation;
using Hadaf.Persistence;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Training;
using UnityEngine;

namespace Hadaf.Modes
{
    /// The player's progress on the disk: the tournament, the league and the best training scores, a file each, beside the
    /// settings. Saved by GameFlow whenever one of them changes; nobody has to ask for it.
    public static class GameSaves
    {
        public const string Cup = "tournament", League = "league", Training = "training", Settings = "settings";

        /// What the main menu has to tell the player about his saves: the text and the save it is about.
        static readonly List<(string key, string what)> _notices = new List<(string, string)>();
        public static void Notice(string key, string what) { if (!_notices.Contains((key, what))) _notices.Add((key, what)); }
        public static List<(string key, string what)> TakeNotices() { var n = new List<(string, string)>(_notices); _notices.Clear(); return n; }
        public static string Text(Localiser loc, (string key, string what) n) => loc.Format(n.key, ("what", loc.Get("menu." + n.what)));

        public static string FileOf(string what) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(GameOptions.FilePath)), what + ".json");

        static void Save(string what, SaveFormat format, string body)
        {
            try { format.Save(FileOf(what), body); Debug.Log("HADAF_SAVE " + what); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning($"HADAF_SAVE {what} not saved: {e.Message}"); Notice("save.failed", what); }
        }

        /// Null without a save that can be used; the player is told when there was one.
        static T Load<T>(string what, SaveFormat format, Func<string, T> read) where T : class
        {
            var d = format.Load(FileOf(what));
            T got = null;
            if (d.Body != null)
                try { got = read(d.Body); } catch (Exception e) { d.Error = e.Message; }
            if (d.Error != null) { Debug.LogWarning($"HADAF_SAVE {what}: {d.Error}"); Notice(got != null ? "save.restored" : "save.lost", what); }
            return got;
        }

        static string NameOf(CompetitionRun run) => run.C is Tournament ? Cup : League;

        public static string Json(CompetitionRun run) => new CompetitionSave
        {
            Contest = run.C, HalfSeconds = run.Settings.HalfSeconds, Difficulty = run.Settings.Difficulty, Lighting = run.Settings.Lighting, Camera = run.Settings.Camera,
        }.ToJson();

        public static void Save(CompetitionRun run) => Save(NameOf(run), CompetitionSave.Format, Json(run));

        public static CompetitionRun LoadRun(string what) => Load(what, CompetitionSave.Format, body =>
        {
            var s = CompetitionSave.FromJson(body, id => ClubMatch.Db.Clubs.Exists(c => c.Id == id));
            if ((s.Contest is Tournament) != (what == Cup)) throw new FormatException("the other kind of competition");
            var rq = new MatchRequest { HalfSeconds = s.HalfSeconds, Difficulty = s.Difficulty };
            if (Array.IndexOf(MatchSetupScreen.Times, s.Lighting) >= 0) rq.Lighting = s.Lighting;
            if (Array.IndexOf(MatchSetupScreen.Cameras, s.Camera) >= 0) rq.Camera = s.Camera;
            return new CompetitionRun(s.Contest, rq);
        });

        public static void Save(Dictionary<(DrillKind kind, int level), int> best) => Save(Training, TrainingSave.Format, TrainingSave.ToJson(best));
        public static Dictionary<(DrillKind kind, int level), int> LoadTraining() => Load(Training, TrainingSave.Format, TrainingSave.FromJson) ?? new Dictionary<(DrillKind kind, int level), int>();
    }
}
