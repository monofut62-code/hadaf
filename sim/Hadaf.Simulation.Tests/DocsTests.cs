using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RxMatch = System.Text.RegularExpressions.Match;

namespace Hadaf.Sim.Tests
{
    /// "A document that no longer matches the code is a bug" (Master Prompt §6).
    /// These tests keep the core documents structurally valid and tied to the code and data.
    public class DocsTests
    {
        static string Docs => Path.Combine(TestUtil.RepoRoot, "docs");
        static string ReadDoc(string name) => File.ReadAllText(Path.Combine(Docs, name));

        static readonly string[] CoreDocs =
        {
            "gdd.md", "animation-bible.md", "tdd.md", "physics-spec.md", "ai-architecture.md", "testing-strategy.md",
            "localisation-guide.md", "asset-pipeline.md", "art-bible.md", "ui-design-system.md",
            "audio-design.md", "release-checklist.md", "performance-budget.md", "roadmap.md",
            "risk-register.md", "asset-licence-log.md", "backlog.md",
        };

        [Test] public void CoreDocsHaveVersionLineAndReviewDate()
        {
            var rx = new Regex(@"^Version \d+\.\d+ · Last reviewed \d{4}-\d{2}-\d{2}$", RegexOptions.Multiline);
            foreach (var d in CoreDocs)
            {
                Assert.IsTrue(File.Exists(Path.Combine(Docs, d)), $"missing docs/{d}");
                string head = string.Join("\n", File.ReadLines(Path.Combine(Docs, d)).Take(6));
                Assert.IsTrue(rx.IsMatch(head), $"docs/{d} has no 'Version x.y · Last reviewed YYYY-MM-DD' line near the top");
            }
        }

        [Test] public void RelativeLinksResolve()
        {
            var rx = new Regex(@"\]\(([^)\s]+)\)");
            var broken = new List<string>();
            foreach (var file in Directory.GetFiles(Docs, "*.md", SearchOption.AllDirectories))
                foreach (RxMatch m in rx.Matches(File.ReadAllText(file)))
                {
                    string target = m.Groups[1].Value;
                    if (target.StartsWith("http") || target.StartsWith("mailto:") || target.StartsWith("#")) continue;
                    target = target.Split('#')[0];
                    string full = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file), target));
                    if (!File.Exists(full) && !Directory.Exists(full)) broken.Add($"{Path.GetRelativePath(TestUtil.RepoRoot, file)} -> {m.Groups[1].Value}");
                }
            Assert.IsEmpty(broken, "broken relative links:\n" + string.Join("\n", broken));
        }

        static void Flatten(JsonElement e, string prefix, Dictionary<string, JsonElement> into)
        {
            if (e.ValueKind == JsonValueKind.Object)
                foreach (var p in e.EnumerateObject()) Flatten(p.Value, prefix + "." + p.Name, into);
            else into[prefix] = e;
        }

        static Dictionary<string, JsonElement> ConfigLeaves(string file, string prefix)
        {
            var d = new Dictionary<string, JsonElement>();
            Flatten(JsonDocument.Parse(TestUtil.ReadConfig(file)).RootElement, prefix, d);
            return d;
        }

        [Test] public void PhysicsSpecConstantsMatchData()
        {
            var data = new Dictionary<string, JsonElement>();
            foreach (var (f, p) in new[] { ("ball.json", "ball"), ("surfaces.json", "surfaces"), ("clocks.json", "clocks"), ("rules.json", "rules") })
                foreach (var kv in ConfigLeaves(f, p)) data[kv.Key] = kv.Value;

            string spec = ReadDoc("physics-spec.md");
            // Forms: "| `key` | value |" and "`key` = value"
            var rx = new Regex(@"`((?:ball|surfaces|clocks|rules)\.[\w.]+)`\s*(?:\|\s*|=\s*)(-?\d+(?:\.\d+)?)");
            var documented = new HashSet<string>();
            var errors = new List<string>();
            foreach (RxMatch m in rx.Matches(spec))
            {
                string key = m.Groups[1].Value;
                documented.Add(key);
                if (!data.TryGetValue(key, out var v)) { errors.Add($"{key}: not in data files"); continue; }
                double docVal = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                if (System.Math.Abs(v.GetDouble() - docVal) > 1e-9) errors.Add($"{key}: spec {docVal}, data {v.GetDouble()}");
            }
            foreach (var key in data.Keys.Where(k => !k.StartsWith("rules.")))
                if (!documented.Contains(key)) errors.Add($"{key}: in data but not documented in physics-spec.md");
            Assert.IsEmpty(errors, string.Join("\n", errors));
            Assert.Greater(documented.Count, 30);
        }

        [Test] public void TddListsEveryAssemblyAndEvent()
        {
            string tdd = ReadDoc("tdd.md");
            var missing = new List<string>();
            foreach (var dir in new[] { "packages", Path.Combine("game", "Assets", "Hadaf") })
                foreach (var f in Directory.GetFiles(Path.Combine(TestUtil.RepoRoot, dir), "*.asmdef", SearchOption.AllDirectories))
                {
                    string name = JsonDocument.Parse(File.ReadAllText(f)).RootElement.GetProperty("name").GetString();
                    if (!tdd.Contains("`" + name + "`")) missing.Add("assembly " + name);
                }
            string events = File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "packages", "com.hadaf.simulation", "Runtime", "Events", "MatchEvents.cs"));
            foreach (RxMatch m in Regex.Matches(events, @"public readonly struct (\w+)\s*:\s*IMatchEvent"))
                if (!tdd.Contains("`" + m.Groups[1].Value + "`")) missing.Add("event " + m.Groups[1].Value);
            Assert.IsEmpty(missing, "not documented in tdd.md: " + string.Join(", ", missing));
        }

        [Test] public void ReferenceIndexMatchesTheLibraryOnDisk()
        {
            // Read-only check of ressorses/images (never modified): every catalogued path exists,
            // and every image on disk has an entry.
            string images = Path.Combine(TestUtil.RepoRoot, "ressorses", "images");
            string index = ReadDoc("reference-index.md");
            var listed = Regex.Matches(index, @"^\| [A-G]\d \| `([^`]+)` \*\(was", RegexOptions.Multiline)
                              .Cast<RxMatch>().Select(m => m.Groups[1].Value).ToList();
            var missing = listed.Where(f => !File.Exists(Path.Combine(images, f))).ToList();
            Assert.IsEmpty(missing, "index lists files not on disk: " + string.Join(", ", missing));
            var onDisk = Directory.GetFiles(images, "*", SearchOption.AllDirectories)
                                  .Select(f => Path.GetRelativePath(images, f).Replace(Path.DirectorySeparatorChar, '/')).ToList();
            var unlisted = onDisk.Where(f => !listed.Contains(f)).ToList();
            Assert.IsEmpty(unlisted, "images without an index entry: " + string.Join(", ", unlisted));
        }

        [Test] public void GddIfabEditionMatchesRulesData()
        {
            string edition = JsonDocument.Parse(TestUtil.ReadConfig("rules.json")).RootElement.GetProperty("ifabEdition").GetString();
            StringAssert.Contains($"Laws of the Game edition: `{edition}`", ReadDoc("gdd.md"));
        }

        [Test] public void GddHasScopeLevelsForExpensiveSystems()
        {
            string gdd = ReadDoc("gdd.md");
            int start = gdd.IndexOf("| System | Foundation (first playable) | Production (release quality) | Stretch (later) |");
            Assert.GreaterOrEqual(start, 0, "scope-level table missing");
            var rows = gdd.Substring(start).Split('\n').Skip(2).TakeWhile(l => l.StartsWith("|")).ToList();
            foreach (var sys in new[] { "Ball physics", "Locomotion and animation", "Goalkeeper AI", "Crowds", "Commentary", "Career" })
                Assert.IsTrue(rows.Any(r => r.StartsWith("| " + sys + " |") && r.Count(c => c == '|') == 5), $"scope levels missing for {sys}");
        }
    }
}
