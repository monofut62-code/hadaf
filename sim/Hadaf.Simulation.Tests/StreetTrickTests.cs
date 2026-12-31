using System;
using System.Linq;
using System.Threading.Tasks;
using Hadaf.Sim.Street;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// The four dodges and what stops each: two people face to face, everybody else as they fall.
    [TestFixture] public class StreetTrickTests
    {
        static readonly StreetInput None = default;
        enum Answer { Nothing, Stand, Foot, Slide, Wait }

        /// Side 0 has it with his marker `gap` metres in front of him; he dodges at `angle` from him. Null: this match does not get there.
        static (StreetMatch m, int me, int him)? FaceToFace(ulong seed, float gap, bool standing)
        {
            var m = new StreetMatch(seed, null, true, true); if (m.Owner != 4) return null; while (m.Phase == StreetPhase.KickOff) m.Step(None, None);
            for (int i = 0; i < 240; i++)
            {
                var p = m.Players[m.Controlled[0]]; var d = m.Players[m.Controlled[1]]; if (m.Owner != p.Id) return null; var to = (m.Ball.Pos - d.Pos).Flat; float l = Vec3.Distance(d.Pos, p.Pos);
                if (l < gap + 0.05f && (!standing || d.Vel.Length < 0.2f)) { if (standing) for (int k = 0; k < 10; k++) m.Step(None, None); return m.Owner == p.Id ? (m, p.Id, d.Id) : null; }
                m.Step(None, l < gap + 0.05f ? None : StreetInput.From(to.Normalized.X, to.Normalized.Z, 0));
            }
            return null;
        }

        /// How often this marker does not get it from him; what the others do is their affair.
        static double Keeps(float angle, Answer answer, StreetTrick meant)
        {
            int n = 0, kept = 0;
            Parallel.For(1, 161, seed =>
            {
                float gap = answer == Answer.Slide ? 2.5f : 1.3f; if (FaceToFace((ulong)seed, gap, true) is not { } f) return; var (m, me, him) = f;
                float way = (seed & 1) == 0 ? angle : -angle; var a = (m.Players[him].Pos - m.Players[me].Pos).Flat.Normalized; var dir = new Vec3(a.X * MathF.Cos(way) - a.Z * MathF.Sin(way), 0f, a.X * MathF.Sin(way) + a.Z * MathF.Cos(way));
                for (int i = 0; i < 46; i++)
                {
                    var b = StreetButtons.None; var go = Vec3.Zero; var d = m.Players[him]; var to = (m.Ball.Pos - d.Pos).Flat.Normalized;
                    if (answer == Answer.Foot && i >= 3 || answer == Answer.Slide && i >= 1) { b = i == (answer == Answer.Slide ? 1 : 3) ? StreetButtons.Skill : 0; go = to; }
                    if (answer == Answer.Wait) { go = to; if (i == 17) b = StreetButtons.Skill; }
                    m.Step(StreetInput.From(dir.X, dir.Z, i == 0 ? StreetButtons.Skill : 0), StreetInput.From(go.X, go.Z, b));
                    if (i == 3 && answer >= Answer.Foot && answer <= Answer.Slide && d.Kind != (answer == Answer.Slide ? 1 : 0)) return;          // too near or too far for the tackle meant
                    if (i == 0) Assert.AreEqual(meant, m.Players[me].Trick);
                }
                System.Threading.Interlocked.Increment(ref n); if (!m.Events.Any(e => e.Player == him && e.Tick > m.Tick - 46 && (e.Type == StreetEventType.TackleWon || e.Type == StreetEventType.Shut))) System.Threading.Interlocked.Increment(ref kept);
            });
            Assert.Greater(n, 20); return kept / (double)n;
        }

        [Test] public void Each_dodge_beats_something_and_something_stops_it()
        {
            var tricks = new[] { (StreetTrick.Through, 0f), (StreetTrick.Past, 0.8f), (StreetTrick.Side, 1.57f), (StreetTrick.Back, 3.1f) }; var keep = new double[4, 5];
            foreach (var (t, angle) in tricks)
            {
                foreach (Answer a in Enum.GetValues(typeof(Answer))) keep[(int)t, (int)a] = Keeps(angle, a, t);
                TestContext.WriteLine($"haiba {t}: keeps it against " + string.Join(", ", Enum.GetNames(typeof(Answer)).Select((a, i) => $"{a} {keep[(int)t, i]:0%}")));
            }
            double K(StreetTrick t, Answer a) => keep[(int)t, (int)a];
            Assert.Less(K(StreetTrick.Through, Answer.Stand), 0.35, "a man standing still shuts his legs"); Assert.Greater(K(StreetTrick.Through, Answer.Foot), 0.65);
            Assert.Greater(K(StreetTrick.Past, Answer.Foot), 0.65); Assert.Less(K(StreetTrick.Past, Answer.Wait), K(StreetTrick.Past, Answer.Foot) - 0.2, "patience");
            Assert.Greater(K(StreetTrick.Side, Answer.Foot), 0.65); Assert.Less(K(StreetTrick.Side, Answer.Slide), 0.45, "a slide takes the roll");
            Assert.Greater(K(StreetTrick.Back, Answer.Slide), 0.65); Assert.Less(K(StreetTrick.Back, Answer.Foot), 0.45, "a foot takes the drag back");
        }

        [Test] public void No_dodge_used_every_time_wins_by_itself_and_all_four_are_seen()
        {
            const int N = 40; var ways = new float?[] { null, 0f, 0.8f, 1.57f, 3.1f }; var won = new int[5]; var line = new string[5]; var theirs = new int[4];
            Parallel.For(0, 5, w =>
            {
                int us = 0, them = 0; var used = new int[2, 4]; var fooled = new int[2, 4]; int shut = 0, shutThem = 0;
                for (int g = 0; g < N; g++)
                {
                    var m = new StreetMatch((ulong)(300 + g), null, true); var h = new OrdinaryPerson(g) { Only = ways[w] }; while (m.Phase != StreetPhase.Over) m.Step(h.Play(m), default);
                    us += m.Score[0]; them += m.Score[1]; if (m.Winner == 0) won[w]++;
                    foreach (var e in m.Events) if (e.Type == StreetEventType.SkillStart) { used[e.Side, (int)e.Value]++; if (e.Side == 1) System.Threading.Interlocked.Increment(ref theirs[(int)e.Value]); } else if (e.Type == StreetEventType.Fooled) fooled[e.Side, (int)e.Value]++; else if (e.Type == StreetEventType.Shut) { if (e.Side == 1) shut++; else shutThem++; }
                }
                string U(int s) => string.Join(" ", Enumerable.Range(0, 4).Select(i => $"{(StreetTrick)i} {used[s, i] / (double)N:0.0}({fooled[s, i] / (double)N:0.0})"));
                line[w] = $"haiba only {ways[w]:0.0}: won {won[w]}/{N}, goals {us / (double)N:0.0}-{them / (double)N:0.0}, a match: us {U(0)}, them {U(1)}, shut on us {shut / (double)N:0.0}, on them {shutThem / (double)N:0.0}";
            });
            foreach (var l in line) TestContext.WriteLine(l);
            for (int w = 1; w < 5; w++) Assert.Less(won[w], 31, "one dodge over and over is not the way to win"); foreach (int t in theirs) Assert.Greater(t, 20, "the computer knows all four");
        }
    }
}
