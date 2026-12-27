using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hadaf.Sim.Street;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// A match as a person pressed it (StreetGame.Keep writes it) played again: what each press did. For when someone says a button does nothing.
    [TestFixture] public class StreetKeptMatch
    {
        static readonly StreetButtons[] Asked = { StreetButtons.Pass, StreetButtons.Shoot, StreetButtons.Lob, StreetButtons.Skill, StreetButtons.Switch, StreetButtons.Ignite };

        /// button and situation -> presses, and those after which nothing of his happened
        public static void Read(StreetMatch m, IReadOnlyList<StreetInput> tape, SortedDictionary<string, (int all, int none)> into)
        {
            var open = new List<(string key, int until, int who, StreetAct act, int kicks, bool lit)>(); StreetButtons was = 0;
            int Kicks() => m.Events.Count(e => e.Side == 0 && (e.Type == StreetEventType.Kick || e.Type == StreetEventType.Shot || e.Type == StreetEventType.Lob));
            foreach (var i in tape)
            {
                if (m.Phase == StreetPhase.Over) break; int o = m.Owner, me = m.Controlled[0]; bool ours = o >= 0 ? o < 5 : m.PassTo >= 0 && m.PassTo < 5;
                string where = m.Phase != StreetPhase.Play ? "not in play" : ours ? o == me ? m.Held ? "in the keeper's hands" : "with the ball" : "a mate's or on its way" : o >= 0 ? "theirs" : "loose";
                foreach (var b in Asked) if ((i.Held & b) != 0 && (was & b) == 0) open.Add(($"{b,-7} {where}", m.Tick + 45, me, m.Players[me].Act, Kicks(), m.LitSide == 0));
                was = i.Held; var from = m.Players[me].Pos; m.Step(i, default); int k = Kicks();
                for (int n = open.Count - 1; n >= 0; n--)
                {
                    var q = open[n]; var p = m.Players[q.who]; bool did = k > q.kicks || p.Act != q.act && p.Act != StreetAct.None && p.Act != StreetAct.Stumble || m.Controlled[0] != q.who && q.key.StartsWith("Switch") || !q.lit && m.LitSide == 0 && q.key.StartsWith("Ignite") || m.Phase == StreetPhase.KickOff;
                    if (!did && m.Tick < q.until) continue; into.TryGetValue(q.key, out var c); into[q.key] = (c.all + 1, c.none + (did ? 0 : 1)); open.RemoveAt(n);
                }
            }
        }

        [Test, Explicit("reads HAIBA_MATCH, a file last-match.haiba")] public void Every_press_of_a_kept_match()
        {
            string f = Environment.GetEnvironmentVariable("HAIBA_MATCH"); if (string.IsNullOrEmpty(f)) Assert.Ignore("HAIBA_MATCH is not set");
            using var r = new BinaryReader(File.OpenRead(f)); ulong seed = r.ReadUInt64(); int level = r.ReadInt32(); var t = new StreetTuning { MatchSeconds = r.ReadInt32(), StartHaiba = r.ReadSingle() }; StreetRivals.Tune(t, level); var tape = new List<StreetInput>();
            while (r.BaseStream.Position < r.BaseStream.Length) tape.Add(new StreetInput { MoveX = r.ReadSByte(), MoveZ = r.ReadSByte(), Held = (StreetButtons)r.ReadInt32() });
            // HAIBA_SEEDS: hands taken from the pad alone, without their match, are tried on that many.
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HAIBA_SEEDS"), out int n) ? n : 1; var all = new SortedDictionary<string, (int all, int none)>();
            for (int s = 0; s < seeds; s++) { var m = new StreetMatch(seed + (ulong)s, t, true); StreetRivals.Dress(m, level); Read(m, tape, all); if (seeds == 1) TestContext.WriteLine($"score {m.Score[0]}-{m.Score[1]}, {m.Phase} at {m.Tick / 60} s"); }
            foreach (var l in all) TestContext.WriteLine($"PRESS {l.Key,-32} {l.Value.all,5}, nothing came of {100 * l.Value.none / l.Value.all}%");
        }

        /// Beware: .NET rounds differently from the game's Mono, so after a while this is another match than the one played. Haiba.exe -again FILE is the faithful one.
        static (StreetMatch m, List<StreetInput> tape) Open()
        {
            string f = Environment.GetEnvironmentVariable("HAIBA_MATCH"); if (string.IsNullOrEmpty(f)) Assert.Ignore("HAIBA_MATCH is not set");
            using var r = new BinaryReader(File.OpenRead(f)); ulong seed = r.ReadUInt64(); int level = r.ReadInt32(); var t = new StreetTuning { MatchSeconds = r.ReadInt32(), StartHaiba = r.ReadSingle() }; StreetRivals.Tune(t, level); var tape = new List<StreetInput>();
            while (r.BaseStream.Position < r.BaseStream.Length) tape.Add(new StreetInput { MoveX = r.ReadSByte(), MoveZ = r.ReadSByte(), Held = (StreetButtons)r.ReadInt32() });
            var m = new StreetMatch(seed, t, true); StreetRivals.Dress(m, level); return (m, tape);
        }

        /// Is his stick the right way up? Without the ball a person runs to it, so his push and the way to the ball agree, across the court as much as along it.
        [Test, Explicit("reads HAIBA_MATCH, a file last-match.haiba")] public void Is_the_stick_the_right_way_up()
        {
            var (m, tape) = Open(); int xy = 0, xn = 0, zy = 0, zn = 0;
            foreach (var i in tape)
            {
                if (m.Phase == StreetPhase.Over) break; m.Step(i, default); if (m.Phase != StreetPhase.Play || m.Owner >= 0 && m.Owner < 5) continue; var d = m.Ball.Pos - m.Players[m.Controlled[0]].Pos; var s = i.Move;
                if (MathF.Abs(d.X) > 1.5f && MathF.Abs(s.X) > 0.5f) { if (d.X * s.X > 0f) xy++; else xn++; } if (MathF.Abs(d.Z) > 1.5f && MathF.Abs(s.Z) > 0.5f) { if (d.Z * s.Z > 0f) zy++; else zn++; }
            }
            TestContext.WriteLine($"MOVE without the ball he pushes toward it: along the court {100 * xy / Math.Max(1, xy + xn)}% of {xy + xn} ticks, across it {100 * zy / Math.Max(1, zy + zn)}% of {zy + zn}");
        }

        /// Where the stick points against where the man under it really goes, by what is happening to him.
        [Test, Explicit("reads HAIBA_MATCH, a file last-match.haiba")] public void Does_he_go_where_the_stick_points()
        {
            var (m, tape) = Open(); var by = new SortedDictionary<string, (int n, double off, int wrong, int still, int face)>(); int changes = 0, own = 0, moving = 0; int was = -1; var turn = new List<int>(); float aim = 99f; int since = 0; bool open = false;
            foreach (var i in tape)
            {
                if (m.Phase == StreetPhase.Over) break; int asked = (i.Held & StreetButtons.Switch) != 0 ? 1 : 0; m.Step(i, default); if (m.Phase != StreetPhase.Play) { was = -1; open = false; continue; }
                int c = m.Controlled[0]; var p = m.Players[c]; var s = i.Move;
                if (was >= 0 && c != was) { if (s.LengthSq > 0.1f) { changes++; if (asked == 0 && m.Owner / 5 != 0) { own++; float D(int w) => Vec3.Distance(m.Players[w].Pos, m.Ball.Pos.Flat); TestContext.WriteLine($"MOVE changed {was}>{c} owner {m.Owner} from {D(was):0.0} m to {D(c):0.0} m"); } } open = false; aim = 99f; } was = c; if (s.LengthSq < 0.1f) { aim = 99f; open = false; continue; } moving++;
                float a = MathF.Atan2(s.Z, s.X), v = MathF.Atan2(p.Vel.Z, p.Vel.X), off = MathF.Abs(MathF.IEEERemainder(a - v, 2f * MathF.PI)) * 57.3f; float speed = p.Vel.Length;
                string k = p.Act != StreetAct.None ? "act " + p.Act : m.PassTo == c ? "receiving" : m.Owner == c ? m.Held ? "keeper holds" : "with the ball" : m.Owner < 0 ? "loose ball" : "free running";
                by.TryGetValue(k, out var q); by[k] = (q.n + 1, q.off + (speed > 0.5f ? off : 0f), q.wrong + (speed > 0.5f && off > 40f ? 1 : 0), q.still + (speed < 1.5f ? 1 : 0), q.face + (MathF.Abs(MathF.IEEERemainder(a - p.Heading, 2f * MathF.PI)) > 0.7f ? 1 : 0));
                if (aim > 90f || MathF.Abs(MathF.IEEERemainder(a - aim, 2f * MathF.PI)) > 0.7f) { aim = a; since = m.Tick; open = p.Act == StreetAct.None; } if (open && speed > 2f && off < 20f) { turn.Add(m.Tick - since); open = false; }
            }
            TestContext.WriteLine($"MOVE score {m.Score[0]}-{m.Score[1]} moving {moving / 60} s; man changed under a pushed stick {changes} times, {own} of them not asked for"); turn.Sort();
            TestContext.WriteLine($"MOVE ticks from a new direction to running it: median {turn[turn.Count / 2]}, one in ten over {turn[turn.Count * 9 / 10]}, n {turn.Count}");
            foreach (var l in by) TestContext.WriteLine($"MOVE {l.Key,-14} {l.Value.n / 60.0,5:0.0} s, off by {l.Value.off / l.Value.n,3:0} deg, elsewhere {100 * l.Value.wrong / l.Value.n,2}%, nearly still {100 * l.Value.still / l.Value.n,2}%, facing elsewhere {100 * l.Value.face / l.Value.n,2}%");
        }
    }
}
