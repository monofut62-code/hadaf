using System;
using System.Diagnostics;
using System.Linq;
using Hadaf.Sim.AI;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// Per-tick cost distribution of a full AI match (explicit diagnostic for the M3 cost budget).
    public class AiCostProbe
    {
        [Test, Explicit] public void TickCostDistribution()
        {
            var cfg = TestUtil.LoadConfig();
            var sim = new MatchSimulation(cfg, 7); sim.Unbind(0);
            int n = 2 * sim.HalfTicks;
            var t = new double[n]; var d = new double[n];
            var sw = new Stopwatch(); var frame = new InputFrame();
            int rt = 0; double rcost = 0; long alloc0 = 0;
            for (int k = 0; k < n && sim.Period != Period.FullTime; k++)
            {
                bool rp = sim.RestartPending; if (k == 600) alloc0 = GC.GetAllocatedBytesForCurrentThread();
                sw.Restart(); sim.Step(frame); sw.Stop(); t[k] = sw.Elapsed.TotalMilliseconds * 1000; if (rp && k > 0) { rt++; rcost += t[k]; }
            }
            TestContext.Out.WriteLine($"allocated after warm-up: {(GC.GetAllocatedBytesForCurrentThread() - alloc0) / 1024.0:0} KB over {n - 600} ticks; gen0 collections {GC.CollectionCount(0)}");
            var s = t.Where(x => x > 0).OrderBy(x => x).ToArray();
            TestContext.Out.WriteLine($"ticks {s.Length} avg {s.Average():0.0} p50 {s[s.Length/2]:0.0} p99 {s[(int)(s.Length*0.99)]:0.0} p999 {s[(int)(s.Length*0.999)]:0.0} max {s[^1]:0.0} us");
            var top = t.Select((x, i) => (x, i)).OrderByDescending(p => p.x).Take(12);
            foreach (var p in top) TestContext.Out.WriteLine($"tick {p.i} {p.x:0} us");
            int every = Enumerable.Range(0, n).Count(i => t[i] > 4 * s[s.Length / 2]);
            TestContext.Out.WriteLine($"ticks above 4x median: {every}; restart ticks {rt}, avg {rcost / Math.Max(1, rt):0.0} us");
            // Pass-evaluation sweep alone (what BestAction does for each teammate), at sampled carrier states.
            var sim3 = new MatchSimulation(cfg, 7); double sweep = 0; int sweeps = 0;
            for (int k = 0; k < 20000; k++)
            {
                sim3.Step(frame);
                int c = sim3.Possessor; if (c < 0 || k % 3 != 0) continue; if (sweeps == 0 && sweep == 0) { sweep = -1; continue; }
                sw.Restart();
                for (int j = 0; j < 22; j++)
                {
                    if (j == c || sim3.Players[j].Side != sim3.Players[c].Side) continue;
                    var q = sim3.Players[j].Pos.Flat;
                    FootballBrain.PassSuccess(sim3, c, j, q, 15f, false);
                    FootballBrain.PassSuccess(sim3, c, j, q + new Hadaf.Sim.Vec3(6, 0, 0), 17f, false);
                    FootballBrain.PassSuccess(sim3, c, j, q + new Hadaf.Sim.Vec3(10, 0, 0), 17f, false);
                    FootballBrain.PassSuccess(sim3, c, j, q, 18f, true);
                }
                sw.Stop(); sweep += sw.Elapsed.TotalMilliseconds * 1000; sweeps++;
            }
            TestContext.Out.WriteLine($"pass sweep (40 PassSuccess): {(sweep + 1) / sweeps:0.0} us avg over {sweeps}");
        }
    }
}
