using System;
using System.Linq;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M2 P7 / exit criterion 7: headless AI-vs-AI matches on the Law 1 pitch with 22 players.
    public class AiMatchTests
    {
        public struct MatchStats
        {
            public int Home, Away, Shots, Passes, Tackles, Fouls, Saves, Restarts, RestartsTaken, LongestStallTicks, LongestRestartTicks, Ticks;
            public Period End;
            public double MsPerTick;
            public override string ToString() =>
                $"{Home}-{Away}  shots {Shots} passes {Passes} tackles {Tackles} fouls {Fouls} saves {Saves} restarts {Restarts} (taken {RestartsTaken}) longest stall {LongestStallTicks / 60f:0.0} s, longest restart {LongestRestartTicks / 60f:0.0} s, {MsPerTick * 1000:0} µs/tick";
        }

        /// Plays a whole graybox match with no human. A stall is time in open play with no touch of the ball by anyone
        /// (a held ball counts as touched). Restarts are measured apart, from the award to the kick: since M3 the AI
        /// takes its time over them on purpose (FootballBrain.RestartSeconds).
        public static MatchStats Play(ulong seed, MatchTeams teams = null)
        {
            var cfg = TestUtil.LoadConfig();
            var sim = new MatchSimulation(cfg, seed, "dry", teams);
            sim.Unbind(0);
            var st = new MatchStats();
            int lastTouch = 0, restartsTaken = 0, pendingSince = -1;
            bool pendingBefore = sim.RestartPending;
            sim.Events.Subscribe<BallTouched>(e => lastTouch = e.Tick);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime)
            {
                sim.Step(empty);
                if (sim.KeeperHolding >= 0) lastTouch = sim.Tick;
                if (pendingBefore && !sim.RestartPending) restartsTaken++;
                pendingBefore = sim.RestartPending;
                if (sim.RestartPending)
                {
                    if (pendingSince < 0) pendingSince = sim.Tick;
                    st.LongestRestartTicks = Math.Max(st.LongestRestartTicks, sim.Tick - pendingSince);
                    lastTouch = sim.Tick;
                }
                else pendingSince = -1;
                st.LongestStallTicks = Math.Max(st.LongestStallTicks, sim.Tick - lastTouch);
                if (sim.Tick > 2 * sim.HalfTicks + 10) break;
            }
            sw.Stop();
            st.Ticks = sim.Tick; st.End = sim.Period;
            st.MsPerTick = sw.Elapsed.TotalMilliseconds / sim.Tick;
            st.Home = sim.HomeGoals; st.Away = sim.AwayGoals;
            st.Shots = sim.Events.Count<ShotTaken>(); st.Passes = sim.Events.Count<PassAttempted>();
            st.Tackles = sim.Events.Count<TackleAttempted>(); st.Fouls = sim.Events.Count<FoulCommitted>();
            st.Saves = sim.Events.Count<SaveMade>();
            st.Restarts = sim.Events.Count<BallOutOfPlay>() + sim.Events.Count<GoalScored>() + st.Fouls;
            st.RestartsTaken = restartsTaken;
            return st;
        }

        [Test] public void TwentyAiMatchesFinishWithoutStallsWithGoalsAndRestarts()
        {
            int goals = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var st = Play(seed);
                TestContext.WriteLine($"match {seed,2}: {st}");
                Assert.AreEqual(Period.FullTime, st.End, $"match {seed} reached full time");
                Assert.Less(st.LongestStallTicks, 600, $"match {seed}: stall over 10 s");
                Assert.Less(st.LongestRestartTicks, 900, $"match {seed}: a restart took over 15 s");
                Assert.Greater(st.RestartsTaken, 0, $"match {seed}: restarts taken");
                Assert.Greater(st.Passes, 20, $"match {seed}: passing play");
                goals += st.Home + st.Away;
            }
            Assert.Greater(goals, 0, "goals are scored across the 20 matches");
        }
    }
}
