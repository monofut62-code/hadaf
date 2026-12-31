using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Hadaf.Sim.Street;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// What each of ours is good at, and the choice of four.
    [TestFixture] public class StreetMenTests
    {
        [Test] public void A_line_up_never_has_a_man_twice_and_goes_through_the_level_whole()
        {
            var r = new System.Random(1); int line = StreetMen.First;
            for (int i = 0; i < 500; i++)
            {
                int slot = r.Next(4), man = r.Next(12); if (r.Next(5) == 0) line ^= StreetMen.Keeper; line = StreetMen.Put(line, slot, man); Assert.True(StreetMen.Good(line)); Assert.AreEqual(man, StreetMen.At(line, slot));
                foreach (int level in new[] { 0, 2, StreetRivals.Story + 4, StreetRivals.Growing(1, 4), StreetRivals.Growing(2, 0) & ~64 })
                {
                    var a = new StreetMatch(1); StreetRivals.Dress(a, level); var b = new StreetMatch(1); StreetRivals.Dress(b, StreetRivals.With(level, line)); Assert.AreEqual(a.Ai[1], b.Ai[1]);
                    for (int s = 0; s < 4; s++) Assert.AreEqual(StreetMen.GiftOf(StreetMen.At(line, s)), b.Players[1 + s].Gift); Assert.AreEqual((line & StreetMen.Keeper) != 0, b.Players[0].Gift.Reach > 0f);
                    for (int p = 5; p < 10; p++) Assert.AreEqual(a.Players[p].Gift, b.Players[p].Gift, "the others are what they were");
                    Assert.AreEqual(StreetRivals.Tune(new StreetTuning(), level).Grow, StreetRivals.Tune(new StreetTuning(), StreetRivals.With(level, line)).Grow);
                }
            }
            Assert.False(StreetMen.Good(0));
        }

        [Test] public void The_levels_and_the_story_keep_their_order_with_the_men_in_them()
        {
            // The three quick levels, then the five of the story: the first four of ours against each.
            const int N = 40; var codes = new[] { 0, 1, 2, 10, 11, 12, 13, 14 }; var won = new int[codes.Length];
            Parallel.For(0, codes.Length, c =>
            {
                for (int g = 0; g < N; g++) { var m = new StreetMatch((ulong)(3000 + g), new StreetTuning { StartHaiba = codes[c] >= 10 ? StreetRivals.Start(codes[c] - 10) : 0f }, true); StreetRivals.Dress(m, StreetRivals.With(codes[c], StreetMen.First)); var h = new OrdinaryPerson(g); while (m.Phase != StreetPhase.Over) m.Step(h.Play(m), default); if (m.Winner == 0) won[c]++; }
            });
            TestContext.WriteLine($"haiba won of {N}: easy {won[0]}, normal {won[1]}, hard {won[2]}; story {string.Join(" ", won.Skip(3))}");
            Assert.That(won[0], Is.GreaterThanOrEqualTo(28)); Assert.That(won[1], Is.InRange(15, 32)); Assert.That(won[2], Is.InRange(6, 26)); for (int c = 3; c + 2 < codes.Length; c++) Assert.That(won[c + 2], Is.LessThan(won[c] + 1), "story " + (c - 2));
        }

        [Test] public void Two_people_against_each_other_have_the_same_men()
        {
            var m = new StreetMatch(1, null, true, true); StreetMen.Dress(m, StreetMen.Pack(7, 5, 0, 4), true); for (int p = 0; p < 5; p++) Assert.AreEqual(m.Players[p].Gift, m.Players[5 + p].Gift);
        }

        [Test] public void Every_line_up_is_a_fair_one_and_none_is_the_only_one()
        {
            // Over 240 matches each (2026-12-31) an ordinary person won from 54 (dribblers+shooters) to 72 (markers+shooters) of 100 at normal, 62 with all alike; 60 here stray further. The first four; two of a kind twice over; and the first four stood on their heads.
            var lines = new Dictionary<string, int> { ["first"] = StreetMen.First, ["markers+dribblers"] = StreetMen.Pack(0, 1, 5, 4), ["markers+runners"] = StreetMen.Pack(0, 2, 6, 4), ["markers+shooters"] = StreetMen.Pack(0, 4, 3, 7), ["dribblers+runners"] = StreetMen.Pack(1, 5, 2, 6), ["dribblers+shooters"] = StreetMen.Pack(1, 5, 3, 7), ["runners+shooters"] = StreetMen.Pack(2, 6, 3, 7), ["upside down"] = StreetMen.Pack(3, 2, 1, 0) };
            const int N = 60; var names = lines.Keys.ToArray(); var won = new int[names.Length + 1]; var line = new string[names.Length + 1];
            Parallel.For(0, names.Length + 1, l =>
            {
                int us = 0, them = 0, shots = 0, beaten = 0, tackles = 0;
                for (int g = 0; g < N; g++)
                {
                    var m = new StreetMatch((ulong)(7000 + g), null, true); StreetRivals.Dress(m, l == names.Length ? 1 : StreetRivals.With(1, lines[names[l]])); var h = new OrdinaryPerson(g); while (m.Phase != StreetPhase.Over) m.Step(h.Play(m), default);
                    us += m.Score[0]; them += m.Score[1]; if (m.Winner == 0) won[l]++; foreach (var e in m.Events) if (e.Side == 0) { if (e.Type == StreetEventType.Shot) shots++; else if (e.Type == StreetEventType.Beaten || e.Type == StreetEventType.Nutmeg) beaten++; else if (e.Type == StreetEventType.TackleWon) tackles++; }
                }
                line[l] = $"haiba {(l == names.Length ? "all alike" : names[l])}: won {won[l]}/{N}, goals {us / (double)N:0.0}-{them / (double)N:0.0}, shots {shots / N}, men beaten {beaten / (double)N:0.0}, tackles won {tackles / (double)N:0.0}";
            });
            foreach (var l in line) TestContext.WriteLine(l);
            for (int l = 0; l < names.Length; l++) Assert.That(won[l], Is.InRange(26, 51), names[l]);
        }
    }
}
