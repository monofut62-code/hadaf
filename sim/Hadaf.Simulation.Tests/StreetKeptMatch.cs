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
            using var r = new BinaryReader(File.OpenRead(f)); ulong seed = r.ReadUInt64(); int level = r.ReadInt32(); var t = new StreetTuning { MatchSeconds = r.ReadInt32(), StartHaiba = r.ReadSingle() }; var tape = new List<StreetInput>();
            while (r.BaseStream.Position < r.BaseStream.Length) tape.Add(new StreetInput { MoveX = r.ReadSByte(), MoveZ = r.ReadSByte(), Held = (StreetButtons)r.ReadInt32() });
            // HAIBA_SEEDS: hands taken from the pad alone, without their match, are tried on that many.
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("HAIBA_SEEDS"), out int n) ? n : 1; var all = new SortedDictionary<string, (int all, int none)>();
            for (int s = 0; s < seeds; s++) { var m = new StreetMatch(seed + (ulong)s, t, true); m.Ai[1] = level == 0 ? StreetSkill.Easy : level == 1 ? StreetSkill.Normal : StreetSkill.Hard; Read(m, tape, all); if (seeds == 1) TestContext.WriteLine($"score {m.Score[0]}-{m.Score[1]}, {m.Phase} at {m.Tick / 60} s"); }
            foreach (var l in all) TestContext.WriteLine($"PRESS {l.Key,-32} {l.Value.all,5}, nothing came of {100 * l.Value.none / l.Value.all}%");
        }
    }
}
