using System.Linq;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M5 P2: the per-team statistics on the pause and results screens.
    public class MatchReportTests
    {
        static (MatchSimulation sim, MatchReport report, MatchStatsCollector stats, ulong hash) Play(ulong seed, bool listen)
        {
            var cfg = TestUtil.LoadConfig();
            cfg.Clock.MatchHalfSeconds = 600;
            var sim = new MatchSimulation(cfg, seed);
            sim.Unbind(0);
            var r = listen ? new MatchReport(sim) : null;
            var st = listen ? new MatchStatsCollector(sim) : null;
            var none = new InputFrame();
            while (sim.Period != Period.FullTime) { sim.Step(none); r?.Observe(); st?.Observe(); }
            return (sim, r, st, sim.StateHash());
        }

        [TestCase(3UL)]
        [TestCase(8UL)]
        [TestCase(21UL)]
        public void TeamsAddUpToTheMatch(ulong seed)
        {
            var (sim, r, st, hash) = Play(seed, true);
            Assert.That((r.Home.Goals, r.Away.Goals), Is.EqualTo((sim.HomeGoals, sim.AwayGoals)));
            Assert.That(r.Goals.Count, Is.EqualTo(sim.HomeGoals + sim.AwayGoals));
            Assert.That(r.Home.Passes + r.Away.Passes, Is.EqualTo(st.Passes));
            Assert.That(r.Home.PassesCompleted + r.Away.PassesCompleted, Is.EqualTo(st.PassesCompleted));
            Assert.That(r.Home.Corners + r.Away.Corners, Is.EqualTo(st.Corners));
            Assert.That(r.Home.Fouls + r.Away.Fouls, Is.EqualTo(st.Fouls));
            Assert.That(r.Home.Offsides + r.Away.Offsides, Is.EqualTo(st.Offsides));
            Assert.That((r.Home.Yellows + r.Away.Yellows, r.Home.Reds + r.Away.Reds), Is.EqualTo((st.Yellows, st.Reds)));
            Assert.That((r.Home.PossessionTicks, r.Away.PossessionTicks), Is.EqualTo((st.PossessionTicks[0], st.PossessionTicks[1])));
            Assert.That(r.Home.Shots + r.Away.Shots, Is.GreaterThanOrEqualTo(st.Shots));
            foreach (var side in new[] { TeamSide.Home, TeamSide.Away })
            {
                var t = r.Of(side); var other = r.Of(side == TeamSide.Home ? TeamSide.Away : TeamSide.Home);
                int scored = r.Goals.Count(g => g.Side == side && !g.OwnGoal);
                Assert.That(t.OnTarget, Is.LessThanOrEqualTo(t.Shots));
                Assert.That(t.OnTarget, Is.GreaterThanOrEqualTo(scored));
                Assert.That(other.Saves, Is.LessThanOrEqualTo(t.OnTarget));
                Assert.That(t.PassAccuracy, Is.InRange(0, 100));
            }
            Assert.That(r.Goals.Select(g => g.Minute), Is.Ordered.And.All.InRange(1, 90));
            TestContext.Out.WriteLine($"seed {seed}: {r.Home.Goals}-{r.Away.Goals}, shots {r.Home.Shots}/{r.Away.Shots} (collector {st.Shots}), on target {r.Home.OnTarget}/{r.Away.OnTarget}, saves {r.Home.Saves}/{r.Away.Saves}");
            Assert.That(hash, Is.EqualTo(Play(seed, false).hash), "listening must not change the match");
        }
    }
}
