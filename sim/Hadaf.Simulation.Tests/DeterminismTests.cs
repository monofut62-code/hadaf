using System.Collections.Generic;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    public class DeterminismTests
    {
        const int TenMinutes = 60 * 60 * 10;   // gameplay ticks at 60 Hz

        static List<InputFrame> Script(int ticks, ulong seed) => ScriptedBot.Record(TestUtil.LoadConfig(), 1234, seed, ticks);

        static (ulong[] hashes, MatchSimulation sim) Run(ulong seed, List<InputFrame> input, bool withObservers)
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), seed);
            var observed = new List<IMatchEvent>();
            if (withObservers)
            {
                // Presentation-like consumers: read events and state, never write.
                sim.Events.Subscribe<GoalScored>(e => observed.Add(e));
                sim.Events.Subscribe<BallOutOfPlay>(e => observed.Add(e));
                sim.Events.Subscribe<ShotTaken>(e => { observed.Add(e); var _ = sim.Ball.Pos; });
                sim.Events.Subscribe<WoodworkHit>(e => observed.Add(e));
            }
            var hashes = new ulong[input.Count / 600];
            for (int i = 0; i < input.Count; i++)
            {
                sim.Step(input[i]);
                if ((i + 1) % 600 == 0) hashes[(i + 1) / 600 - 1] = sim.StateHash();
            }
            return (hashes, sim);
        }

        [Test] public void SameSeedSameInputsSameMatchFor10Minutes()
        {
            var input = Script(TenMinutes, 5);
            var a = Run(1234, input, false);
            var b = Run(1234, input, false);
            CollectionAssert.AreEqual(a.hashes, b.hashes);
            TestContext.WriteLine($"events: shots {a.sim.Events.Count<ShotTaken>()}, out {a.sim.Events.Count<BallOutOfPlay>()}, " +
                                  $"goals {a.sim.HomeGoals}-{a.sim.AwayGoals}, woodwork {a.sim.Events.Count<WoodworkHit>()}");
            Assert.Greater(a.sim.Events.Count<ShotTaken>(), 0, "script must exercise kicks");
        }

        [Test] public void ObserversDoNotChangeTheMatch()
        {
            var input = Script(TenMinutes, 6);
            var plain = Run(77, input, false);
            var observed = Run(77, input, true);
            CollectionAssert.AreEqual(plain.hashes, observed.hashes);
        }

        [Test] public void DifferentSeedDiverges()
        {
            var input = Script(1200, 6);
            Assert.AreNotEqual(Run(1, input, false).hashes[1], Run(2, input, false).hashes[1]);
        }

        /// Cross-runtime check: the hash after 1 minute of scripted play must equal the golden value
        /// in data/tests/golden-hash-coreclr.txt (per-runtime golden values, ADR-003).
        [Test] public void GoldenHashMatchesFile()
        {
            var cfg = TestUtil.LoadConfig();
            ulong h = ScriptedBot.Replay(cfg, 2026, ScriptedBot.Record(cfg, 2026, 9, 3600));
            string golden = System.IO.File.ReadAllText(System.IO.Path.Combine(TestUtil.RepoRoot, "data", "tests", "golden-hash-coreclr.txt")).Trim();
            TestContext.WriteLine($"hash {h:x16}, golden {golden}");
            Assert.AreEqual(golden, h.ToString("x16"));
        }

        [Test] public void RngIsPlatformIndependentPcg32()
        {
            // Reference values of PCG32 (seed 42, stream 54) from the published pcg32-demo.
            var r = new DetRng(42, 54);
            Assert.AreEqual(0xa15c02b7u, r.NextUInt());
            Assert.AreEqual(0x7b47f409u, r.NextUInt());
            Assert.AreEqual(0xba1d3330u, r.NextUInt());
        }
    }
}
