using System;
using System.Linq;
using Hadaf.Sim;
using Hadaf.Sim.Street;
using NUnit.Framework;

namespace Hadaf.Simulation.Tests
{
    public class StreetTests
    {
        static readonly StreetInput None = default;

        static StreetMatch Started(ulong seed = 3, bool human = true)
        {
            // A match whose side 0 kicks off, already in play.
            for (ulong s = seed; ; s++)
            {
                var m = new StreetMatch(s, null, human);
                if (m.Owner != 4) continue;
                while (m.Phase == StreetPhase.KickOff) m.Step(None, None);
                return m;
            }
        }

        [Test]
        public void Same_seed_and_inputs_give_the_same_match()
        {
            ulong Run()
            {
                var m = new StreetMatch(11, null, true); var r = new DetRng(5); var h = StateHasher.Create();
                for (int i = 0; i < 6000; i++) { m.Step(StreetInput.From(r.Range(-1f, 1f), r.Range(-1f, 1f), (StreetButtons)(i % 9 == 0 ? r.Range(0, 64) : 8)), None); h.Add(m.StateHash()); }
                return h.Value;
            }
            Assert.AreEqual(Run(), Run());
        }

        [TestCase(1ul), TestCase(2ul), TestCase(3ul), TestCase(4ul)]
        public void The_ball_and_players_never_leave_the_court_and_every_match_ends(ulong seed)
        {
            var m = new StreetMatch(seed); int guard = 0;
            while (m.Phase != StreetPhase.Over)
            {
                m.Step(None, None);
                Assert.True(++guard < 60 * 60 * 12, "match did not end");
                var b = m.Ball.Pos;
                Assert.True(Math.Abs(b.Z) <= m.HalfWidth + 0.01f && Math.Abs(b.X) <= m.HalfLength + m.T.GoalDepth + 0.01f && b.Y >= 0f && b.Y <= m.T.RoofNet + 0.01f, $"tick {m.Tick} ball {b}");
                Assert.That(m.Haiba, Is.InRange(-1f, 1f));
                foreach (var p in m.Players) Assert.True(Math.Abs(p.Pos.X) <= m.HalfLength && Math.Abs(p.Pos.Z) <= m.HalfWidth && !float.IsNaN(p.Pos.X));
            }
            int g0 = (int)m.Events.Where(e => e.Type == StreetEventType.Goal && e.Side == 0).Sum(e => e.Value);
            Assert.AreEqual(g0, m.Score[0]);
        }

        [Test]
        public void A_runner_reaches_ninety_percent_of_his_speed_in_a_quarter_second_and_stops_as_fast()
        {
            var m = Started(); var p = m.Players[4]; int t = 0;
            float full = m.T.Run * m.T.WithBall;
            while (p.Vel.Length < 0.9f * full) { m.Step(StreetInput.From(0f, 1f, 0), None); t++; Assert.True(t < 60); }
            Assert.True(t <= 15, $"{t} ticks to run");
            t = 0; while (p.Vel.Length > 0.2f) { m.Step(None, None); t++; Assert.True(t < 60); }
            Assert.True(t <= 12, $"{t} ticks to stop");
        }

        [Test]
        public void A_pass_press_leaves_the_foot_within_four_ticks_and_control_goes_with_it()
        {
            var m = Started(); int t = 0;
            m.Step(StreetInput.From(-1f, 0.5f, StreetButtons.Pass), None);
            while (m.Owner == 4) { m.Step(StreetInput.From(-1f, 0.5f, 0), None); t++; Assert.True(t < 20); }
            Assert.True(t <= 4, $"{t} ticks");
            m.Step(None, None);
            Assert.AreEqual(m.PassTo, m.Controlled[0]);
            Assert.AreNotEqual(4, m.Controlled[0]);
        }

        [Test]
        public void The_receiver_gets_the_ball_with_the_stick_released()
        {
            int ok = 0, n = 0;
            for (ulong s = 1; s <= 40; s++)
            {
                var m = Started(s * 7); n++;
                m.Step(StreetInput.From(-1f, 0.4f, StreetButtons.Pass), None);
                for (int i = 0; i < 90 && m.Owner == 4; i++) m.Step(None, None);
                for (int i = 0; i < 120 && m.Owner < 0; i++) m.Step(None, None);
                if (m.Owner > 0 && m.Owner < 5) ok++;
            }
            TestContext.WriteLine($"received {ok}/{n}");
            Assert.True(ok >= 0.9f * n, $"{ok}/{n}");
        }

        [Test]
        public void A_press_just_before_the_ball_arrives_is_played_first_time()
        {
            int ok = 0, n = 0;
            for (ulong s = 1; s <= 30; s++)
            {
                var m = Started(s * 5);
                m.Step(StreetInput.From(-1f, 0.4f, StreetButtons.Pass), None);
                bool pressed = false; int got = -1;
                for (int i = 0; i < 150; i++)
                {
                    var c = m.Players[m.Controlled[0]]; bool near = m.Owner < 0 && c.Id != 4 && Vec3.Distance(c.Pos, m.Ball.Pos.Flat) < 2.2f && !pressed;
                    if (near) pressed = true;
                    m.Step(StreetInput.From(0f, near ? -0.8f : 0f, near ? StreetButtons.Pass : 0), None);
                    if (pressed && got < 0 && m.Owner >= 0) got = m.Tick;
                    if (got >= 0 && m.Owner < 0) break;
                    if (got >= 0 && m.Tick - got > 12) break;
                }
                if (got < 0) continue;
                n++; if (m.Owner < 0) ok++;
            }
            TestContext.WriteLine($"one-touch {ok}/{n}");
            Assert.True(n > 15 && ok >= 0.9f * n, $"{ok}/{n}");
        }

        [Test]
        public void A_wall_pass_meant_by_the_stick_goes_off_the_wall_to_a_team_mate_and_earns_haiba()
        {
            int wall = 0, n = 0;
            for (ulong s = 1; s <= 40; s++)
            {
                var m = Started(s * 3);
                // Aim at the point on the wall that banks the ball to player 3.
                var to = m.Players[3].Pos; float w = m.HalfWidth - m.Ball.Radius, a = w - m.Ball.Pos.Z, b = (w - to.Z) / m.T.WallRestitution;
                float x = m.Ball.Pos.X + (to.X - m.Ball.Pos.X) * a / (a + b) - m.Ball.Pos.X; float l = MathF.Sqrt(x * x + a * a);
                n++; int from = m.Events.Count; float before = m.Haiba;
                m.Step(StreetInput.From(x / l, a / l, StreetButtons.Pass), None);
                for (int i = 0; i < 150 && (m.Owner == 4 || m.Owner < 0); i++) m.Step(None, None);
                if (m.Events.Skip(from).Any(e => e.Type == StreetEventType.WallPass && e.Side == 0)) { wall++; Assert.True(m.Haiba > before); }
            }
            TestContext.WriteLine($"wall passes {wall}/{n}");
            Assert.True(wall >= 0.6f * n, $"{wall}/{n}");
        }

        [Test]
        public void A_tackle_during_the_dodge_misses_and_one_without_it_wins_the_ball()
        {
            // Two humans face to face: side 1 tackles; side 0 dodges or does nothing.
            bool Keeps(bool dodge)
            {
                StreetMatch m = null;
                for (ulong s = 1; m == null || m.Owner != 4; s++) m = new StreetMatch(s, null, true, true);
                while (m.Phase == StreetPhase.KickOff) m.Step(None, None);
                for (int i = 0; i < 200 && Vec3.Distance(m.Players[m.Controlled[1]].Pos, m.Ball.Pos) > 1.6f; i++)
                {
                    var d = (m.Ball.Pos - m.Players[m.Controlled[1]].Pos).Flat.Normalized;
                    m.Step(None, StreetInput.From(d.X, d.Z, 0));
                }
                m.Step(StreetInput.From(0.8f, 0.6f, dodge ? StreetButtons.Skill : 0), StreetInput.From(-1f, 0f, StreetButtons.Skill));
                for (int i = 0; i < 14; i++) m.Step(StreetInput.From(dodge ? 0.8f : 0f, dodge ? 0.6f : 0f, dodge ? StreetButtons.Skill : 0), StreetInput.From(-1f, 0f, StreetButtons.Skill));
                if (dodge) Assert.True(m.Haiba > 0f, "a fooled tackler gives haiba");
                return m.Owner >= 0 && m.Players[m.Owner].Side == 0;
            }
            Assert.True(Keeps(true)); Assert.False(Keeps(false));
        }

        [Test]
        public void Sitting_on_the_ball_in_ones_own_half_hands_haiba_to_the_other_side()
        {
            var m = Started(9); foreach (var k in new[] { 5, 6, 7, 8, 9 }) m.Players[k].Pos = new Vec3(14f, 0f, k - 7f);
            m.Ai[1] = new StreetSkill { Think = 60, Press = 0f };
            for (int i = 0; i < 700 && m.Owner == 4; i++) m.Step(StreetInput.From(m.Players[4].Pos.X > -6f ? -1f : 0f, 0f, 0), None);
            Assert.True(m.Haiba < -0.2f, $"haiba {m.Haiba}");
        }

        [Test]
        public void The_lit_minute_counts_double_for_both_sides_and_then_the_meter_is_empty()
        {
            int lit = 0, dbl = 0;
            for (ulong s = 1; s <= 60; s++)
            {
                var m = new StreetMatch(s);
                while (m.Phase != StreetPhase.Over)
                {
                    int was = m.LitSide, a = m.Score[0] + m.Score[1]; m.Step(None, None);
                    if (was < 0 && m.LitSide >= 0) lit++;
                    int d = m.Score[0] + m.Score[1] - a;
                    if (d > 0) { Assert.AreEqual(m.LitSide >= 0 ? 2 : 1, d, "the minute ends before the ball moves in the same tick"); if (d == 2) dbl++; }
                    if (was >= 0 && m.LitSide < 0) Assert.That(Math.Abs(m.Haiba), Is.LessThan(0.35f));   // emptied; the same tick may already hold a new move
                }
            }
            TestContext.WriteLine($"ignitions {lit}, double goals {dbl} in 60 matches");
            Assert.True(lit > 0 && dbl > 0);
        }

        // ------------------------------------------------------------------ what a player complained of, one test each
        /// Everybody far away except those the test places; the ball is struck by player 4 at `v` from `from`.
        static StreetMatch Struck(Vec3 from, Vec3 v, Action<StreetMatch> place)
        {
            var m = Started(3); m.Ai[0] = m.Ai[1] = new StreetSkill { Think = 60, React = 600, Late = 600 };
            foreach (var p in m.Players) { p.Pos = new Vec3(-15f, 0f, p.Id - 4.5f); p.Vel = Vec3.Zero; }
            place(m); m.Loose(4, from, v, true); return m;
        }

        [Test]
        public void A_shot_comes_off_the_point_of_the_body_it_meets()
        {
            Vec3 After(float offset)
            {
                var m = Struck(new Vec3(0f, 0.11f, offset), new Vec3(22f, 2.5f, 0f), k => { k.Players[6].Pos = new Vec3(5f, 0f, 0f); k.Players[6].Heading = MathF.PI; });
                for (int i = 0; i < 40 && !m.Events.Any(e => e.Type == StreetEventType.Block); i++) m.Step(None, None);
                return m.Ball.Vel;
            }
            var full = After(0f); var left = After(0.2f); var right = After(-0.2f); var past = After(0.8f);
            Assert.True(full.X < -2f && Math.Abs(full.Z) < 3f, $"full on it comes back: {full}");
            Assert.True(left.Z > 4f && right.Z < -4f, $"off the side it goes off to that side: {left} {right}"); Assert.True(past.X > 15f, $"past him it is not touched: {past}");
        }

        [Test]
        public void A_man_standing_with_the_ball_is_not_shoved_about_and_is_challenged_soon()
        {
            float worst = 0f; int bites = 0; const int N = 20;
            for (ulong s = 1; s <= N; s++)
            {
                var m = Started(s * 13); var c = m.Players[4]; var at = c.Pos; bool bite = false;
                for (int i = 0; i < 240 && m.Owner == 4; i++)
                {
                    m.Step(None, None); if (m.Owner == 4) worst = Math.Max(worst, Vec3.Distance(c.Pos, at));
                    bite |= m.Players.Any(p => p.Side == 1 && p.Act == StreetAct.Tackle);
                }
                if (bite) bites++;
            }
            TestContext.WriteLine($"pushed at most {worst:0.00} m, challenged within four seconds {bites}/{N}");
            Assert.Less(worst, 0.35f); Assert.GreaterOrEqual(bites, N * 0.7);
        }

        [Test]
        public void A_diving_keeper_is_at_full_stretch_when_the_ball_gets_there_and_keeps_it_still_in_his_hands()
        {
            int dives = 0, inTime = 0, saves = 0, held = 0;
            for (int n = 0; n < 40; n++)
            {
                float z = (n % 2 == 0 ? 1 : -1) * (0.9f + n % 5 * 0.1f);
                var m = Struck(new Vec3(5f, 0.11f, 0f), new Vec3(19f, 2.2f, z * 1.45f), k => { k.Players[5].Pos = new Vec3(15.4f, 0f, 0f); k.Ai[1] = StreetSkill.Hard; }); var g = m.Players[5]; bool dived = false;
                for (int i = 0; i < 60; i++)
                {
                    m.Step(None, None); if (g.Act == StreetAct.Dive && !dived) { dived = true; dives++; if (g.ActHit - g.ActTick <= 32) inTime++; }
                    if (m.Events.Any(e => e.Type == StreetEventType.Save)) { saves++; break; }
                }
                if (m.Owner != 5) continue;
                held++; for (int i = 0; i < 30; i++) { m.Step(None, None); Assert.AreEqual(5, m.Owner); }
                Assert.Less(m.Ball.Vel.Length, 0.01f); Assert.Less(Vec3.Distance(m.Ball.Pos.Flat, g.Pos), 0.6f);
            }
            TestContext.WriteLine($"dives {dives}, quick {inTime}, saves {saves}, held {held} of 40"); Assert.AreEqual(dives, inTime); Assert.Greater(saves, 15); Assert.Greater(held, 0);
        }

        /// Shoulder to shoulder: both feel it, the one who stood more than the one who ran, neither goes through the other, and it is over in a quarter of a second.
        [Test]
        public void Two_who_run_into_each_other_feel_it_and_do_not_pass_through()
        {
            var m = Started(7, true); var c = m.Players[4]; var d = m.Players[9]; foreach (var p in m.Players) if (p != c && p != d && !p.Keeper) p.Pos = new Vec3(-12f, 0f, p.Id - 5f);
            c.Pos = new Vec3(0f, 0f, 0f); c.Vel = Vec3.Zero; d.Pos = new Vec3(0.72f, 0f, 0f); d.Vel = new Vec3(-7f, 0f, 0f); float side = 1f, near = 9f;
            for (int i = 0; i < 12 && !m.Events.Any(e => e.Type == StreetEventType.Bump); i++) { m.Step(None, None); near = Math.Min(near, Vec3.Distance(c.Pos, d.Pos)); side = d.Pos.X - c.Pos.X; }
            var b = m.Events.First(e => e.Type == StreetEventType.Bump); TestContext.WriteLine($"met at {b.Value:0.0} m/s, {near:0.00} m apart, jolts {c.JoltUntil - m.Tick} and {d.JoltUntil - m.Tick}");
            Assert.Greater(b.Value, m.T.BumpFrom); Assert.Greater(near, 0.5f); Assert.Greater(side, 0f); Assert.AreEqual(c.Id, b.Player); Assert.LessOrEqual(c.JoltUntil - m.Tick, 15);
        }

        /// Bodies apart, above all in front of goal, and off the ball they run like people: no twitching from one direction to another.
        [Test]
        public void Players_do_not_stand_in_each_other_and_run_smoothly()
        {
            const int N = 24; long ticks = 0, near = 0, inBox = 0, crowd = 0, away = 0, still = 0, turns = 0, runs = 0; double jerk = 0; var gate = new object();
            System.Threading.Tasks.Parallel.For(1, N + 1, i =>
            {
                var m = new StreetMatch((ulong)i * 77); long t = 0, a = 0, b = 0, c = 0, e = 0, h = 0, f = 0, r = 0; double j = 0; var v = new Vec3[StreetMatch.Count]; var dv = new Vec3[StreetMatch.Count];
                while (m.Phase != StreetPhase.Over)
                {
                    m.Step(default, default); if (m.Phase != StreetPhase.Play) continue; t++; bool box = false, any = false, three = false, free = false, stand = false;
                    for (int p = 0; p < StreetMatch.Count; p++)
                    {
                        var P = m.Players[p]; int by = 0; float g = 17f - Math.Abs(P.Pos.X);
                        for (int q = 0; q < StreetMatch.Count; q++) if (q != p) { float d = Vec3.Distance(P.Pos, m.Players[q].Pos); if (d < 0.6f) { any = true; if (g < 7f) box = true; } if (d < 1f) by++; }
                        if (by >= 2) { three = true; if (Vec3.Distance(P.Pos, m.Ball.Pos.Flat) > 1.6f) free = true; if (P.Act == StreetAct.None) stand = true; }
                        var n = P.Vel - v[p]; if (P.Act == StreetAct.None && m.Owner != p && !P.Keeper) { r++; j += (n - dv[p]).Length * 60f; if (Vec3.Dot(n, dv[p]) < -0.02f) f++; }
                        dv[p] = n; v[p] = P.Vel;
                    }
                    if (any) a++; if (box) b++; if (three) c++; if (free) e++; if (stand) h++;
                }
                lock (gate) { ticks += t; near += a; inBox += b; crowd += c; away += e; still += h; turns += f; runs += r; jerk += j; }
            });
            TestContext.WriteLine($"apart: two within 0.6 m {100.0 * near / ticks:0.0}% of the time, near a goal {100.0 * inBox / ticks:0.0}%, three within 1 m {100.0 * crowd / ticks:0.0}% (away from the ball {100.0 * away / ticks:0.0}%, on their feet {100.0 * still / ticks:0.0}%), change of acceleration {jerk / runs:0.00} m/s2 a tick, twitches {100.0 * turns / runs:0.0}%");
            Assert.That(100.0 * crowd / ticks, Is.LessThan(4.0), "three men within a metre"); Assert.That(100.0 * inBox / ticks, Is.LessThan(0.5), "bodies in each other near a goal"); Assert.That(100.0 * turns / runs, Is.LessThan(3.0), "twitches");
        }

        /// The better head wins: the same legs and feet on both sides, one side runs on, breaks in behind and covers, the other does not.
        [Test]
        public void A_side_that_thinks_beats_one_that_does_not()
        {
            int wise = 0, plain = 0; var gate = new object(); const int N = 160;
            System.Threading.Tasks.Parallel.For(1, N + 1, i =>
            {
                var m = new StreetMatch((ulong)i * 53); int s = i & 1; m.Ai[s] = StreetSkill.Normal; var p = StreetSkill.Normal; p.Wise = false; m.Ai[1 - s] = p;
                while (m.Phase != StreetPhase.Over) m.Step(default, default); lock (gate) { wise += m.Score[s]; plain += m.Score[1 - s]; }
            });
            TestContext.WriteLine($"goals: thinking {wise}, not {plain} in {N} matches"); Assert.Greater(wise, plain * 1.15);
        }

        /// What the matches are like: the numbers the feel is tuned on.
        [Test]
        public void The_matches_are_busy_and_even()
        {
            int N = int.TryParse(Environment.GetEnvironmentVariable("STREET_N"), out int n0) ? n0 : 240; int kinds = Enum.GetValues(typeof(StreetEventType)).Length; var gate = new object(); var lost = new int[5];
            var wins = new int[3]; var goals = new int[2]; var totals = new int[kinds]; int margin = 0, close = 0, golden = 0, spells = 0, passes = 0, good = 0; long loose = 0, ticks = 0, held = 0;
            System.Threading.Tasks.Parallel.For(1, N + 1, i =>
            {
                var m = new StreetMatch((ulong)i * 101); int side = -1, sp = 0, ps = 0, ok = 0, pass = -1; long lo = 0, ti = 0; int seen = 0; var why = new int[5]; int prevOwner = -1; StreetEventType lastKick = StreetEventType.Kick; bool lastTo = false;
                while (m.Phase != StreetPhase.Over)
                {
                    m.Step(default, default);
                    if (m.Phase == StreetPhase.Play) { ti++; if (m.Owner < 0) lo++; }
                    if (m.Owner >= 0 && m.Players[m.Owner].Side != side) 
                    {
                        side = m.Players[m.Owner].Side; sp++;
                        why[prevOwner >= 0 ? (m.Events.Skip(seen).Any(e => e.Type == StreetEventType.TackleWon) ? 0 : 1) : lastKick == StreetEventType.Shot ? 2 : lastTo ? 3 : 4]++;
                    }
                    prevOwner = m.Owner;
                    for (; seen < m.Events.Count; seen++)
                    {
                        var e = m.Events[seen]; if (e.Type == StreetEventType.Kick || e.Type == StreetEventType.Shot) { lastKick = e.Type; lastTo = m.PassTo >= 0; }
                        if (e.Type == StreetEventType.Kick && m.PassTo >= 0) { ps++; pass = e.Side; }
                        else if (e.Type == StreetEventType.Receive && pass >= 0) { if (e.Side == pass) ok++; pass = -1; }
                    }
                }
                lock (gate)
                {
                    wins[m.Winner]++; goals[0] += m.Score[0]; goals[1] += m.Score[1]; int d = Math.Abs(m.Score[0] - m.Score[1]); margin += d; if (d <= 2) close++; if (m.Golden) golden++;
                    foreach (var e in m.Events) totals[(int)e.Type]++;
                    for (int w = 0; w < 5; w++) lost[w] += why[w]; loose += lo; ticks += ti; spells += sp; passes += ps; good += ok; held += ti;
                }
            });
            TestContext.WriteLine($"wins {string.Join("/", wins)} goals {goals[0]}-{goals[1]} margin {margin / (float)N:0.0} within two {close}/{N} golden {golden} loose {100 * loose / ticks}% spell {held / 60f / spells:0.0} s passes {passes / N} ({100 * good / passes}% good) lost by tackle/steal/shot/pass/other {string.Join("/", lost.Select(w => w / N))}");
            var line = ""; foreach (StreetEventType t in Enum.GetValues(typeof(StreetEventType))) line += $"{t} {totals[(int)t] / (float)N:0.0}  ";
            TestContext.WriteLine(line);
            float g = (goals[0] + goals[1]) / (float)N, spell = held / 60f / spells;
            Assert.That(g, Is.InRange(4.5f, 11f), "goals in a match of three minutes (in one of five it was 6 to 14)");
            Assert.That(spell, Is.GreaterThan(2.3f), "seconds between changes of possession (first draft: 0.9)");
            Assert.That(100f * good / passes, Is.GreaterThan(70f), "passes that arrive");
            Assert.That(totals[(int)StreetEventType.Ignite] / (float)N, Is.InRange(0.7f, 5f));
            Assert.That(Math.Abs(wins[0] - wins[1]), Is.LessThanOrEqualTo(N / 6), "one side is favoured");
        }
    }
}
