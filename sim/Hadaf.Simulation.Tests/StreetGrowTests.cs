using System;
using System.Linq;
using System.Threading.Tasks;
using Hadaf.Sim;
using Hadaf.Sim.Street;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    public class StreetGrowTests
    {
        static StreetTuning Small() => new StreetTuning { Grow = true };

        [Test] public void It_starts_one_against_one_and_ends_five_against_five()
        {
            var m = new StreetMatch(4, Small()); Assert.AreEqual(4, m.Men.Length); int most = 4, guard = 0;
            while (m.Phase != StreetPhase.Over && guard++ < 60000) { m.Step(default, default); Assert.GreaterOrEqual(m.Men.Length, most, "nobody leaves"); most = m.Men.Length; Assert.IsTrue(m.Men.All(p => !p.Off && Math.Abs(p.Pos.Z) <= m.HalfWidth + 0.5f && Math.Abs(p.Pos.X) <= m.HalfLength + 1.5f), "on the court"); Assert.IsTrue(m.Owner < 0 || !m.Players[m.Owner].Off); Assert.IsTrue(m.PassTo < 0 || !m.Players[m.PassTo].Off); }
            Assert.AreEqual(10, most); Assert.AreEqual(6, m.Events.Count(e => e.Type == StreetEventType.Joins));
        }

        [Test] public void Many_of_them_by_anyones_hands_end_and_are_the_same_when_played_again()
        {
            var goals = new int[24]; var early = new int[24];
            Parallel.For(0, 24, g =>
            {
                ulong Run() { var m = new StreetMatch((ulong)(500 + g), Small(), true); StreetRivals.Dress(m, StreetRivals.Growing(g % 3, g % 5)); var h = new OrdinaryPerson(g); var r = new DetRng((ulong)g); int guard = 0; var x = StateHasher.Create(); while (m.Phase != StreetPhase.Over) { Assert.Less(guard++, 60000); m.Step(g % 2 == 0 ? h.Play(m) : StreetInput.From(r.Range(-1f, 1f), r.Range(-1f, 1f), (StreetButtons)r.Range(0, 128)), default); Assert.IsFalse(m.Players[m.Controlled[0]].Off); if (guard % 60 == 0) x.Add(m.StateHash()); } goals[g] = m.Score[0] + m.Score[1]; var j = m.Events.Where(e => e.Type == StreetEventType.Joins).ToArray(); early[g] = Enumerable.Range(0, 3).Count(k => j.First(e => e.Side == 0 && j.Count(f => f.Side == 0 && f.Tick < e.Tick) == k).Tick != j.First(e => e.Side == 1 && j.Count(f => f.Side == 1 && f.Tick < e.Tick) == k).Tick); return x.Value; }
                Assert.AreEqual(Run(), Run());
            });
            TestContext.WriteLine($"goals a match {goals.Average():0.0}, comings on where one side was sooner {early.Sum()} of 72"); Assert.Greater(early.Sum(), 10); Assert.That(goals.Average(), Is.InRange(1.0, 14.0));
        }
    }
}
