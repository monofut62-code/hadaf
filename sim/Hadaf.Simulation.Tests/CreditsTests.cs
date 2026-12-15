using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// The credits screen says what the licence log says it must (roadmap M5 criterion 7, backlog B-024).
    public class CreditsTests
    {
        static List<JsonElement> Credits => JsonDocument.Parse(File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "data", "credits", "credits.json"))).RootElement.GetProperty("credits").EnumerateArray().ToList();
        static string Of(JsonElement e, string k) => e.GetProperty(k).GetString();

        /// The rows of the log: asset, source, licence, date, notice, where used.
        static List<string[]> Log => File.ReadAllLines(Path.Combine(TestUtil.RepoRoot, "docs", "asset-licence-log.md"))
            .Where(l => l.StartsWith("| ") && !l.StartsWith("| Asset |")).Select(l => l.Trim('|', ' ').Split(" | ")).ToList();

        /// Our own work, what stayed in the engine trials and what is not used need no credit. Everything else does.
        static bool Ours(string[] row) => row[2].StartsWith("Original") || row[5].StartsWith("**Not used.**") || row[5] == "Spike" || row[5] == "Godot and Unity spikes";

        [Test] public void EveryThirdPartyAssetInTheLogIsCredited()
        {
            Assert.That(Log.Count, Is.GreaterThan(10)); Assert.That(Log.All(r => r.Length == 6), "a row of the log does not have six columns");
            var missing = Log.Where(r => !Ours(r) && Credits.Count(c => r[0].StartsWith(Of(c, "log"))) != 1).Select(r => r[0]);
            Assert.IsEmpty(missing, "in the log, not in data/credits/credits.json");
        }

        [Test] public void EveryCreditIsInTheLog() =>
            Assert.IsEmpty(Credits.Where(c => Log.Count(r => !Ours(r) && r[0].StartsWith(Of(c, "log"))) != 1).Select(c => Of(c, "title")), "credited, but not in the licence log as used");

        [Test] public void EveryNoticeRequiredByTheLogIsComplete()
        {
            var required = Log.Where(r => r[4].Contains("**Credit required:**")).ToList();
            Assert.That(required.Count, Is.GreaterThanOrEqualTo(2));
            foreach (var r in required)
            {
                var c = Credits.Single(x => r[0].StartsWith(Of(x, "log")));
                StringAssert.Contains(Of(c, "title"), r[4]); StringAssert.Contains(Of(c, "author"), r[4]); StringAssert.Contains(Of(c, "licence"), r[4]);
                StringAssert.Contains(Of(c, "url"), r[2], "the licence's address");
                Assert.AreEqual(r[4].Contains("modified"), c.GetProperty("changed").GetBoolean(), Of(c, "title") + ": changes must be named");
            }
        }

        [Test] public void EveryEntryHasItsTextInBothLanguages([Values("en", "ar")] string locale)
        {
            string table = File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "data", "loc", locale + ".json"));
            foreach (var c in Credits) StringAssert.Contains($"\"credits.{Of(c, "id")}\":", table);
        }

        [Test] public void AnEntryWithoutALicenceNameIsOnlyTheUsersOwnFiles() =>
            Assert.AreEqual(new[] { "drums" }, Credits.Where(c => Of(c, "licence") == "").Select(c => Of(c, "id")).ToArray());
    }
}
