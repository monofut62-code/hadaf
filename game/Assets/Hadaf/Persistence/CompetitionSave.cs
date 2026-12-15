using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Data;
using Hadaf.Sim.Training;

namespace Hadaf.Persistence
{
    /// A tournament or league as a document: how it was set up and the results so far. The draw, the rounds and the tables
    /// follow from those, so they are worked out again and can never disagree with the results.
    public sealed class CompetitionSave
    {
        public static readonly SaveFormat Format = new SaveFormat("hadaf.competition");

        public Contest Contest;
        // how the player's own matches are played
        public int HalfSeconds = 300, Difficulty = 3;
        public string Lighting = "day", Camera = "broadcast";

        public string ToJson()
        {
            var c = Contest; var sb = new StringBuilder("{");
            void Text(string k, string v) => sb.Append('"').Append(k).Append("\":\"").Append(v).Append("\",");
            void Plain(string k, string v) => sb.Append('"').Append(k).Append("\":").Append(v).Append(',');
            string N(int n) => n.ToString(CultureInfo.InvariantCulture);
            if (c is Tournament t) { Text("kind", "tournament"); Text("format", t.Format.ToString()); }
            else { var l = (League)c; Text("kind", "league"); Plain("twice", l.Twice ? "true" : "false"); Plain("win", N(l.WinPoints)); }
            Text("human", c.Human); Text("seed", c.Seed.ToString(CultureInfo.InvariantCulture));      // as text: a JSON number loses digits of it
            Plain("clubs", "[" + string.Join(",", c.Entry.Select(x => "\"" + x + "\"")) + "]");
            Plain("half", N(HalfSeconds)); Plain("level", N(Difficulty)); Text("lighting", Lighting); Text("camera", Camera);
            // One entry for each match in order: goals, penalties, and 1 after extra time; null while it is to be played.
            sb.Append("\"results\":[").Append(string.Join(",", c.Fixtures.Select(f => !f.Played ? "null"
                : $"[{N(f.Score.Home)},{N(f.Score.Away)},{N(f.Score.HomePenalties)},{N(f.Score.AwayPenalties)},{(f.Score.ExtraTime ? 1 : 0)}]")));
            return sb.Append("]}").ToString();
        }

        /// Throws when the document does not describe a competition that can exist with the clubs of this game.
        public static CompetitionSave FromJson(string json, Func<string, bool> clubExists)
        {
            var o = MiniJson.Parse(json) as Dictionary<string, object> ?? throw new FormatException("not a competition");
            T Get<T>(string k) => o.TryGetValue(k, out var v) && v is T t ? t : throw new FormatException("no " + k);
            int Int(object v) => v is double d && d >= 0 && d < 100000 && d == Math.Floor(d) ? (int)d : throw new FormatException("a number is wrong");
            var clubs = Get<List<object>>("clubs").Select(x => x as string).ToList();
            var strange = clubs.FirstOrDefault(x => x == null || !clubExists(x));
            if (clubs.Contains(null) || strange != null) throw new FormatException("unknown club " + strange);
            string human = Get<string>("human"); ulong seed = ulong.Parse(Get<string>("seed"), CultureInfo.InvariantCulture);
            Contest c;
            if (Get<string>("kind") == "tournament") c = new Tournament((TournamentFormat)Enum.Parse(typeof(TournamentFormat), Get<string>("format")), clubs, human, seed);
            else c = new League(clubs, human, seed, Get<bool>("twice"), Int(Get<object>("win")));
            var results = Get<List<object>>("results");
            // Round by round, which is not the order of the list in a group stage. The knockout rounds join it as they are drawn.
            for (int round = 0; round < c.Rounds; round++)
                for (int i = 0; i < results.Count && i < c.Fixtures.Count; i++)
                {
                    if (c.Fixtures[i].Round != round || results[i] == null) continue;
                    var r = (results[i] as List<object> ?? throw new FormatException("a result is wrong")).Select(Int).ToArray();
                    if (r.Length != 5) throw new FormatException("a result is wrong");
                    c.Record(c.Fixtures[i], new MatchScore { Home = r[0], Away = r[1], HomePenalties = r[2], AwayPenalties = r[3], ExtraTime = r[4] == 1 });
                }
            if (results.Count > c.Fixtures.Count) throw new FormatException("more results than matches");
            return new CompetitionSave { Contest = c, HalfSeconds = Math.Max(15, Int(Get<object>("half"))), Difficulty = Math.Max(1, Math.Min(5, Int(Get<object>("level")))), Lighting = Get<string>("lighting"), Camera = Get<string>("camera") };
        }
    }

    /// The best score of each drill at each level.
    public static class TrainingSave
    {
        public static readonly SaveFormat Format = new SaveFormat("hadaf.training");

        public static string ToJson(IEnumerable<KeyValuePair<(DrillKind kind, int level), int>> best) =>
            "{" + string.Join(",", best.OrderBy(b => b.Key).Select(b => FormattableString.Invariant($"\"{b.Key.kind}:{b.Key.level}\":{b.Value}"))) + "}";

        /// Entries that make no sense are left out.
        public static Dictionary<(DrillKind kind, int level), int> FromJson(string json)
        {
            var best = new Dictionary<(DrillKind, int), int>();
            if (MiniJson.Parse(json) is Dictionary<string, object> o)
                foreach (var e in o)
                {
                    var k = e.Key.Split(':');
                    if (k.Length == 2 && Enum.TryParse(k[0], out DrillKind kind) && Enum.IsDefined(typeof(DrillKind), kind) && int.TryParse(k[1], NumberStyles.None, CultureInfo.InvariantCulture, out int level) && level >= 1 && level <= 5
                        && e.Value is double n && n >= 0 && n < 100000) best[(kind, level)] = (int)n;
                }
            return best;
        }
    }
}
