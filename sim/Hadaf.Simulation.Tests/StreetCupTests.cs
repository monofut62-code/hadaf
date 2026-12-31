using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hadaf.Sim.Street;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    [TestFixture] public class StreetCupTests
    {
        [Test] public void Every_cup_goes_to_its_end_and_is_the_same_after_being_put_away()
        {
            var won = new int[6]; int lucky = 0, again = 0;
            for (int g = 0; g < 3000; g++)
            {
                var r = new System.Random(g); int met = r.Next(32); var c = new StreetCup((ulong)g, met); int first = c.Ours.Other(0); if (met != 31) Assert.AreEqual(0, met & 1 << first - 1, "first someone not beaten yet");
                Assert.AreEqual(15, c.Ties(0).Sum(t => t.A + t.B)); int played = 0; bool lost = false;
                while (c.Ours != null)
                {
                    var back = StreetCup.Load(c.Save()); Assert.AreEqual(c.Save(), back.Save()); int a = r.Next(5), b = r.Next(5); if (a == b) a++; int round = c.Round, foe = c.Ours.Other(0); c.Report(a, b); back.Report(a, b); Assert.AreEqual(c.Save(), back.Save(), "goes on alike"); played++;
                    Assert.True(c.Ties(round).All(t => t.Played && t.GA != t.GB)); if (a > b) Assert.True(c.Champion == 0 || c.Ours != null); if (a < b && c.Ours != null) { Assert.AreEqual(0, round); Assert.AreEqual(0, c.Lucky); lucky++; if (c.Ours.Other(0) == foe) again++; }
                }
                Assert.That(played, Is.InRange(1, 3)); Assert.AreEqual(3, c.Round); won[c.Champion]++; Assert.AreEqual(4, c.Ties(1).SelectMany(t => new[] { t.A, t.B }).Distinct().Count()); Assert.AreEqual(c.Champion, StreetCup.Load(c.Save()).Champion);
            }
            TestContext.WriteLine($"haiba cups won, us (a coin) and the five: {string.Join(" ", won)}; through though beaten {lucky}"); Assert.AreEqual(0, again); Assert.Greater(lucky, 50); Assert.Greater(won[5], won[1]);
            foreach (var bad in new[] { null, "", "1", "1;x;0;-1", "1;5;0;-1;0,0,9,1,1", "2;5;0;-1" }) Assert.Null(StreetCup.Load(bad));
        }

        [Test] public void A_star_never_plays_against_his_own()
        {
            var r = new System.Random(2); int line = StreetMen.First; for (int i = 0; i < 3000; i++)
            {
                line = StreetMen.Put(line, r.Next(4), r.Next(12)); if (r.Next(3) == 0) line ^= StreetMen.Keeper;
                for (int c = -1; c < 5; c++) { int l = StreetMen.Against(line, c); Assert.True(StreetMen.Good(l)); for (int s = 0; s < 4; s++) { int man = StreetMen.At(l, s); if (man >= 8) Assert.AreNotEqual(c, StreetMen.From(man)); if (c != StreetMen.From(StreetMen.At(line, s))) Assert.AreEqual(StreetMen.At(line, s), man); } if (c == 3) Assert.Less(l, StreetMen.Keeper); }
            }
            Assert.False(StreetMen.Good(StreetMen.Pack(8, 1, 2, 3), 0)); Assert.True(StreetMen.Good(StreetMen.Pack(8, 1, 2, 3), 1)); Assert.False(StreetMen.Good(StreetMen.First | StreetMen.Keeper, 7)); int n = 0; for (int man = StreetMen.Next(0, 1, 2); man != 0; man = StreetMen.Next(man, 1, 2)) n++; Assert.AreEqual(8, n);
        }

        [TestCase(0)] [TestCase(1)] public void The_cup_can_be_won_and_lost(int chosen)
        {
            // The ordinary person at easy and at normal, with our first four and then with every star.
            const int N = 60; int plain = 0, stars = 0; Parallel.For(0, 2 * N, i =>
            {
                int g = i % N; bool all = i >= N; var c = new StreetCup((ulong)(40 + g), all ? 31 : 0); int line = all ? StreetMen.Pack(10, 9, 11, 8) | StreetMen.Keeper : StreetMen.First;
                while (c.Ours != null)
                {
                    int foe = c.Ours.Other(0) - 1; var m = new StreetMatch((ulong)(g * 7 + c.Round), null, true); StreetRivals.Dress(m, StreetRivals.With(StreetRivals.Growing(StreetCup.Level(chosen, c.Round), foe) & ~64, StreetMen.Against(line, foe))); var h = new OrdinaryPerson(g);
                    while (m.Phase != StreetPhase.Over) m.Step(h.Play(m), default); if (m.Winner == 0) c.Report(1, 0); else c.Report(0, 1 + g % 3);
                }
                if (c.Champion == 0) { if (all) Interlocked.Increment(ref stars); else Interlocked.Increment(ref plain); }
            });
            TestContext.WriteLine($"haiba cups won of {N} at {(chosen == 0 ? "easy" : "normal")}: with ours {plain}, with every star {stars}"); Assert.That(plain, Is.InRange(chosen == 0 ? 15 : 3, 50)); Assert.That(stars, Is.InRange(plain - 6, 56));
        }
    }
}
