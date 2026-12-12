using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Hadaf.Sim.AI;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// AI Architecture §8: headless AI-vs-AI matches from seeds, per-match statistics as JSON in docs/metrics/ai/,
    /// medians checked against §6. The full run (50 × 90 minutes) is explicit; tools/ci/run-ai-harness.ps1 runs it.
    /// Environment overrides: HADAF_AI_MATCHES (default 50), HADAF_AI_HALF_SECONDS (default 2700),
    /// HADAF_AI_LEVEL (both teams, default 3), HADAF_AI_OUT (file stem, default "latest").
    public class AiHarness
    {
        public sealed class Result { public ulong Seed; public MatchStatsCollector Stats; public double UsPerTick, AiUsPerTick; }

        public static Result PlayOne(ulong seed, int halfSeconds, int levelHome, int levelAway, Action<FootballBrain> setup = null)
        {
            var cfg = TestUtil.LoadConfig();
            cfg.Clock.MatchHalfSeconds = halfSeconds;
            var sim = new MatchSimulation(cfg, seed);
            sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            brain.Teams[0].Difficulty = Difficulty.Of(levelHome);
            brain.Teams[1].Difficulty = Difficulty.Of(levelAway);
            setup?.Invoke(brain);
            sim.Events.KeepJournal = false;
            var st = new MatchStatsCollector(sim);
            var empty = new InputFrame();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sim.Period != Period.FullTime && sim.Tick < 2 * sim.HalfTicks + 10) { sim.Step(empty); st.Observe(); }
            sw.Stop();
            return new Result { Seed = seed, Stats = st, UsPerTick = sw.Elapsed.TotalMilliseconds * 1000.0 / sim.Tick };
        }

        static int Env(string k, int d) => int.TryParse(Environment.GetEnvironmentVariable(k), out int v) ? v : d;

        public static double Median(IEnumerable<double> xs)
        {
            var a = xs.OrderBy(x => x).ToArray();
            if (a.Length == 0) return 0;
            return a.Length % 2 == 1 ? a[a.Length / 2] : (a[a.Length / 2 - 1] + a[a.Length / 2]) * 0.5;
        }

        public struct Range { public string Name; public double Lo, Hi, Value; public bool Pass => Value >= Lo && Value <= Hi; }

        public static Range[] Check(IList<Result> rs) => new[]
        {
            new Range { Name = "Goals", Lo = 2.0, Hi = 3.4, Value = Median(rs.Select(r => (double)r.Stats.Goals)) },
            new Range { Name = "Shots", Lo = 18, Hi = 30, Value = Median(rs.Select(r => (double)r.Stats.Shots)) },
            new Range { Name = "Possession split (stronger side)", Lo = 0.50, Hi = 0.65, Value = Median(rs.Select(r => (double)r.Stats.StrongerPossession)) },
            new Range { Name = "Pass completion", Lo = 0.75, Hi = 0.88, Value = Median(rs.Select(r => (double)r.Stats.PassCompletion)) },
            new Range { Name = "Fouls", Lo = 16, Hi = 30, Value = Median(rs.Select(r => (double)r.Stats.Fouls)) },
            new Range { Name = "Player idle > 3 s in open play (total)", Lo = 0, Hi = 0, Value = rs.Sum(r => r.Stats.IdleOccurrences + r.Stats.IdleKeeper) },
        };

        [Test, Explicit("50 × 90-minute matches; run by tools/ci/run-ai-harness.ps1")]
        public void AcceptanceRun()
        {
            int n = Env("HADAF_AI_MATCHES", 50), half = Env("HADAF_AI_HALF_SECONDS", 2700), level = Env("HADAF_AI_LEVEL", 3);
            string stem = Environment.GetEnvironmentVariable("HADAF_AI_OUT") ?? "latest";
            _ = TestUtil.RepoRoot;                               // resolve once: TestContext is not available on worker threads
            var results = new Result[n];
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Parallel.For(0, n, k => results[k] = PlayOne((ulong)(k + 1), half, level, level));
            sw.Stop();
            var checks = Check(results);
            var c = CultureInfo.InvariantCulture;
            string dir = Path.Combine(TestUtil.RepoRoot, "docs", "metrics", "ai");
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir, stem + ".jsonl"), results.Select(r => r.Stats.ToJson(r.Seed, half, r.UsPerTick)));
            var md = new StringBuilder();
            md.AppendLine("# AI-vs-AI acceptance run").AppendLine();
            md.AppendLine(string.Format(c, "{0:yyyy-MM-dd HH:mm} · {1} matches × 2 × {2} s · difficulty {3} vs {3} · seeds 1–{1} · wall time {4:0} s",
                DateTime.Now, n, half, level, sw.Elapsed.TotalSeconds)).AppendLine();
            md.AppendLine("| Statistic | Median | Range | Result |").AppendLine("|---|---|---|---|");
            foreach (var ch in checks)
                md.AppendLine(string.Format(c, "| {0} | {1:0.###} | {2:0.##}–{3:0.##} | {4} |", ch.Name, ch.Value, ch.Lo, ch.Hi, ch.Pass ? "PASS" : "FAIL"));
            md.AppendLine().AppendLine("Other medians (not ranged):").AppendLine();
            string M(Func<MatchStatsCollector, double> f) => Median(results.Select(r => f(r.Stats))).ToString("0.##", c);
            md.AppendLine($"- offsides {M(s => s.Offsides)}, yellow cards {M(s => s.Yellows)}, red cards {M(s => s.Reds)} (total {results.Sum(r => r.Stats.Reds)}), advantages {M(s => s.Advantages)}, corners {M(s => s.Corners)}");
            md.AppendLine($"- passes {M(s => s.Passes)}, tackles {M(s => s.Tackles)}, saves {M(s => s.ShotsOnTarget)}, fouls the referee did not see {M(s => s.MissedFouls)}");
            md.AppendLine(string.Format(c, "- longest idle stretch over all matches {0:0.0} s; simulation incl. AI {1:0.0} µs per tick (median, parallel run)",
                results.Max(r => r.Stats.MaxIdleSeconds), Median(results.Select(r => r.UsPerTick))));
            md.AppendLine().AppendLine($"Per-match JSON: `docs/metrics/ai/{stem}.jsonl`.");
            File.WriteAllText(Path.Combine(dir, stem + ".md"), md.ToString());
            TestContext.WriteLine(md.ToString());
            foreach (var ch in checks) Assert.IsTrue(ch.Pass, $"{ch.Name}: median {ch.Value:0.###} outside {ch.Lo}–{ch.Hi}");
        }

        /// Difficulty matters: level 5 against level 1 over 20 full matches (seeds 1-20). The stronger side scores
        /// more in total and wins more often (possession is reported, not asserted: in M3 it barely moves). Explicit (about 20 s); its numbers go into the M3 report.
        [Test, Explicit("acceptance")]
        public void HigherLevelBeatsLowerLevel()
        {
            string root = TestUtil.RepoRoot;
            const int n = 20;
            var results = new Result[n];
            System.Threading.Tasks.Parallel.For(0, n, k => results[k] = PlayOne((ulong)(k + 1), 2700, 5, 1));
            int strongGoals = 0, weakGoals = 0, wins = 0, losses = 0; double poss = 0;
            foreach (var r in results)
            {
                strongGoals += r.Stats.HomeGoals; weakGoals += r.Stats.AwayGoals;
                if (r.Stats.HomeGoals > r.Stats.AwayGoals) wins++; else if (r.Stats.HomeGoals < r.Stats.AwayGoals) losses++;
                poss += r.Stats.HomePossession;
            }
            poss /= n;
            TestContext.WriteLine($"level 5 vs level 1, {n} matches: goals {strongGoals}-{weakGoals}, won {wins}, drew {n - wins - losses}, lost {losses}, possession {poss:0.000}");
            Assert.Greater(strongGoals, weakGoals);
            Assert.Greater(wins, losses);
        }
    }
}
