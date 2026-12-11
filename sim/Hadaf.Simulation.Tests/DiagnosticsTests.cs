using System.Collections.Generic;
using System.Linq;
using Hadaf.Sim.Ball;
using Hadaf.Sim.Diagnostics;
using Hadaf.Sim.Events;
using Hadaf.Sim.Match;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// Debug tooling (M1 criterion 8): the engine-free parts of the three overlays.
    public class DiagnosticsTests
    {
        [Test] public void PredictionMatchesTheRealFreePathExactly()
        {
            var cfg = TestUtil.LoadConfig();
            var ball = new BallModel(cfg);
            ball.Kick(TestUtil.Launch(24f, 18f, 4f), new Vec3(0f, 9f, 0f), new DetRng(7, 1));
            var predicted = new List<Vec3>();
            var contacts = new List<Vec3>();
            int n = new BallPredictor(cfg).Predict(ball, 3f, predicted, contacts);
            Assert.Greater(n, 100);
            Assert.Greater(contacts.Count, 0, "a 3 s lofted shot should bounce at least once");
            for (int i = 1; i < n; i++)
            {
                ball.Step(cfg.Clock.BallDt);
                Assert.AreEqual(predicted[i].X, ball.Pos.X, 0f, $"x at step {i}");
                Assert.AreEqual(predicted[i].Y, ball.Pos.Y, 0f, $"y at step {i}");
                Assert.AreEqual(predicted[i].Z, ball.Pos.Z, 0f, $"z at step {i}");
            }
        }

        [Test] public void PredictionNeverChangesTheMatch()
        {
            var cfg = TestUtil.LoadConfig();
            var bot = new ScriptedBot(9);
            var a = new MatchSimulation(cfg, 2026);
            var b = new MatchSimulation(cfg, 2026);
            var predictor = new BallPredictor(cfg);
            var pts = new List<Vec3>();
            for (int t = 0; t < 1800; t++)
            {
                var f = bot.Next(a);
                predictor.Predict(a.Ball, 2f, pts);                  // a is observed every tick, b never
                a.Step(f); b.Step(f);
            }
            Assert.AreEqual(b.StateHash(), a.StateHash());
        }

        [Test] public void EventLogKeepsTheLastLinesInOrder()
        {
            var bus = new EventBus();
            var log = new EventLog(3, 60);
            for (int i = 0; i < 5; i++) bus.Publish(new WoodworkHit(i * 60, Vec3.Zero, 10f + i));
            bus.Publish(new GoalScored(600, TeamSide.Away, 17, false));
            log.Pull(bus); log.Pull(bus);                             // second pull adds nothing
            Assert.AreEqual(6, log.TotalSeen);
            var lines = log.Lines.ToList();
            Assert.AreEqual(3, lines.Count);
            StringAssert.StartsWith("00:04.00  Woodwork 14.0", lines[1]);
            Assert.AreEqual("00:10.00  GOAL     Away #17", lines[2]);
        }

        [Test] public void EveryEventTypeHasItsOwnDescription()
        {
            // A new event type added to the simulation must get a readable line, not the type-name fallback.
            var types = typeof(IMatchEvent).Assembly.GetTypes().Where(t => t.IsValueType && typeof(IMatchEvent).IsAssignableFrom(t)).ToList();
            Assert.GreaterOrEqual(types.Count, 12);
            foreach (var t in types)
            {
                var e = (IMatchEvent)System.Activator.CreateInstance(t);
                StringAssert.DoesNotContain(t.Name, EventLog.Describe(e, 60), t.Name + " falls back to its type name");
            }
        }

        [Test] public void FrameTimeHistoryStatistics()
        {
            var h = new FrameTimeHistory(4);
            foreach (var ms in new[] { 100f, 10f, 20f, 30f, 60f }) h.Add(ms);   // 100 drops out
            Assert.AreEqual(4, h.Count);
            Assert.AreEqual(10f, h[0]); Assert.AreEqual(60f, h[3]);
            Assert.AreEqual(30f, h.Average(), 1e-5f);
            Assert.AreEqual(60f, h.Max());
            Assert.AreEqual(30f, h.Percentile(75f));
            Assert.AreEqual(60f, h.Percentile(99f));
            Assert.AreEqual(1, h.Hitches());
        }
    }
}
