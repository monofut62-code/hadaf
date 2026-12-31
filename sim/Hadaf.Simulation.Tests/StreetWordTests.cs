using System.Threading.Tasks;
using Hadaf.Sim.Street;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    [TestFixture] public class StreetWordTests
    {
        [Test] public void A_bold_word_does_not_decide_a_match()
        {
            const int N = 80; var won = new int[StreetRivals.Count, 2];
            Parallel.For(0, StreetRivals.Count * 2 * N, i =>
            {
                int c = i / (2 * N), bold = i / N % 2, g = i % N; var m = new StreetMatch((ulong)(3000 + g), new StreetTuning { StartHaiba = StreetRivals.Start(c, bold == 1) }, true); StreetRivals.Dress(m, StreetRivals.With(StreetRivals.Story + c, StreetMen.First));
                var h = new OrdinaryPerson(g); while (m.Phase != StreetPhase.Over) m.Step(h.Play(m), default); if (m.Winner == 0) System.Threading.Interlocked.Increment(ref won[c, bold]);
            });
            int calm = 0, loud = 0; for (int c = 0; c < StreetRivals.Count; c++) { TestContext.WriteLine($"haiba word, chapter {c + 1}: calm {won[c, 0]}, bold {won[c, 1]} of {N}"); calm += won[c, 0]; loud += won[c, 1]; }
            TestContext.WriteLine($"haiba word, all: calm {calm}, bold {loud} of {N * StreetRivals.Count}"); Assert.That(loud - calm, Is.InRange(-40, 40));
        }
    }
}
