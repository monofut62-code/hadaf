using System;
using System.Linq;
using System.Threading.Tasks;
using Hadaf.Sim;
using Hadaf.Sim.Street;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// Two people on one computer: against each other, or side by side against the computer.
    [TestFixture] public class StreetTwoTests
    {
        [Test] public void Two_against_each_other_have_the_same_chances()
        {
            const int N = 60; var won = new int[3]; var goals = new int[2]; var shots = new int[2]; object gate = new object();
            Parallel.For(0, N, g =>
            {
                var m = new StreetMatch((ulong)(3000 + g), null, true, true); var a = new OrdinaryPerson(g); var b = new OrdinaryPerson(g + 777, 1); int guard = 0;
                while (m.Phase != StreetPhase.Over) { Assert.Less(guard++, 60000); m.Step(a.Play(m), b.Play(m)); Assert.AreEqual(0, m.Players[m.Controlled[0]].Side); Assert.AreEqual(1, m.Players[m.Controlled[1]].Side); }
                lock (gate) { won[m.Winner]++; for (int s = 0; s < 2; s++) { goals[s] += m.Score[s]; shots[s] += m.Events.Count(e => e.Type == StreetEventType.Shot && e.Side == s); } }
            });
            TestContext.Out.WriteLine($"TWO against: won {won[0]}-{won[1]}, drawn {won[2]}, goals {goals[0] / (double)N:0.0}-{goals[1] / (double)N:0.0}, shots {shots[0] / N}-{shots[1] / N}");
            Assert.That(won[0], Is.InRange(18, 42)); Assert.That(goals[0] / (double)goals[1], Is.InRange(0.75, 1.33));
        }

        [Test] public void Two_together_never_hold_the_same_man_and_both_get_the_ball()
        {
            const int N = 24; var won = 0; var touched = new int[2]; int changes = 0, seconds = 0, us = 0, them = 0; object gate = new object();
            Parallel.For(0, N, g =>
            {
                var m = new StreetMatch((ulong)(5000 + g), null, true, true, true); m.Ai[1] = StreetSkill.Normal; var a = new OrdinaryPerson(g); var b = new OrdinaryPerson(g + 777, 1); int guard = 0; var had = new int[2]; int c0 = m.Controlled[0], c1 = m.Controlled[1], ch = 0;
                while (m.Phase != StreetPhase.Over)
                {
                    Assert.Less(guard++, 60000); m.Step(a.Play(m), b.Play(m)); Assert.AreNotEqual(m.Controlled[0], m.Controlled[1]); Assert.IsTrue(m.Players[m.Controlled[0]].Side == 0 && m.Players[m.Controlled[1]].Side == 0);
                    if (m.Phase == StreetPhase.Play && m.PhaseTicks > 1 && m.Owner >= 0 && m.Owner < 5) { int h = m.HandOf(m.Players[m.Owner]); if (h >= 0) had[h]++; }
                    if (m.Controlled[0] != c0) ch++; if (m.Controlled[1] != c1) ch++; c0 = m.Controlled[0]; c1 = m.Controlled[1];
                }
                lock (gate) { if (m.Winner == 0) won++; touched[0] += had[0]; touched[1] += had[1]; changes += ch; seconds += m.Tick / 60; us += m.Score[0]; them += m.Score[1]; }
            });
            TestContext.Out.WriteLine($"TWO together: won {won}/{N}, goals {us / (double)N:0.0}-{them / (double)N:0.0}, on the ball {touched[0] / 60 / N} s and {touched[1] / 60 / N} s a match, a hand changes its man every {2.0 * seconds / changes:0.0} s");
            Assert.That(touched[0] / (double)touched[1], Is.InRange(0.5, 2.0), "neither is left out");
        }

        [Test] public void What_one_presses_does_not_move_the_other([Values(false, true)] bool together)
        {
            // Off the ball, in play: only the second pair of hands pushes; the first one's man stays where he is.
            var m = new StreetMatch(11, null, true, true, together); int still = 0, ran = 0, n = 0; for (; n < 600; n++) { int a = m.Controlled[0], b = m.Controlled[1]; m.Step(default, StreetInput.From(0f, n / 40 % 2 == 0 ? 1f : -1f, StreetButtons.None)); if (m.Phase != StreetPhase.Play || m.PassTo >= 0 || m.Controlled[0] != a || m.Controlled[1] != b) continue; if (m.Players[a].Act == StreetAct.None && m.Players[a].Vel.Length < 2.5f) still++; if (Math.Abs(m.Players[b].Vel.Z) > 2.5f) ran++; }
            Assert.Greater(ran, 150, "the second is steered"); Assert.Greater(still, 150, "the first is not");
        }

        [Test] public void Played_again_two_give_the_same_match([Values(false, true)] bool together, [Values(false, true)] bool grow)
        {
            if (together && grow) Assert.Ignore("nobody to share at the start of a growing match");
            ulong Run() { var m = new StreetMatch(21, new StreetTuning { Grow = grow }, true, true, together); var r = new DetRng(9); var x = StateHasher.Create(); int guard = 0; StreetInput I() => StreetInput.From(r.Range(-1f, 1f), r.Range(-1f, 1f), (StreetButtons)r.Range(0, 128)); while (m.Phase != StreetPhase.Over) { Assert.Less(guard++, 60000); m.Step(I(), I()); Assert.IsFalse(m.Players[m.Controlled[0]].Off || m.Players[m.Controlled[1]].Off); if (guard % 60 == 0) x.Add(m.StateHash()); } return x.Value; }
            Assert.AreEqual(Run(), Run());
        }
    }
}
