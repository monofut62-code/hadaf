using System.Linq;
using System.Threading.Tasks;
using Hadaf.Sim.Street;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    [TestFixture] public class StreetDailyTests
    {
        [Test] public void Every_task_comes_once_in_nine_days_and_never_twice_running()
        {
            for (int d = 0; d < 400; d++) { Assert.AreNotEqual(StreetDaily.Of(d).Task, StreetDaily.Of(d + 1).Task); Assert.AreEqual(9, Enumerable.Range(d, 9).Select(i => StreetDaily.Of(i).Task).Distinct().Count()); Assert.That(StreetDaily.Of(d).Rival, Is.InRange(0, 4)); }
        }

        [Test] public void Each_can_be_done_and_none_does_itself()
        {
            // The first two rounds of nine: an ordinary person at easy, normal and hard, over other seeds than the day's own.
            const int N = 40; var done = new int[18, 3]; Parallel.For(0, 18 * 3 * N, i =>
            {
                int d = i / (3 * N), level = i / N % 3, g = i % N; var c = StreetDaily.Of(d); var m = new StreetMatch((ulong)(g + 500), new StreetTuning { MatchSeconds = c.Seconds, StartHaiba = c.Haiba }, true); StreetRivals.Dress(m, StreetRivals.With(StreetRivals.Growing(level, c.Rival) & ~64, StreetMen.First)); c.Begin(m);
                var h = new OrdinaryPerson(g); while (!c.Over(m)) m.Step(h.Play(m), default); if (c.Done(m)) System.Threading.Interlocked.Increment(ref done[d, level]);
            });
            for (int d = 0; d < 18; d++) TestContext.WriteLine($"haiba {StreetDaily.Of(d).Task} {StreetDaily.Of(d).Need} in {StreetDaily.Of(d).Seconds}: {done[d, 0]} {done[d, 1]} {done[d, 2]} of {N}");
            for (int d = 0; d < 18; d++) { Assert.That(done[d, 1], Is.InRange(4, 36), StreetDaily.Of(d).Task + " " + d); Assert.Greater(done[d, 2], 1, "hard " + d); }
        }
    }
}
