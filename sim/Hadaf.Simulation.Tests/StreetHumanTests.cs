using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Hadaf.Sim.Street;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// An ordinary person at the keyboard, stood in for by a script: he sees the game a third of a second late, steers in
    /// eight directions, and does the obvious thing. It says whether the levels are fair to him; it cannot say if they are fun.
    sealed class OrdinaryPerson
    {
        readonly Random _r; readonly Queue<(Vec3 me, Vec3 ball, int owner, Vec3 rival, bool open)> _seen = new Queue<(Vec3, Vec3, int, Vec3, bool)>();
        int _shoot, _busy; Vec3 _dir;
        /// He knows one dodge only and uses it every time: the stick this far from the rival (rad).
        public float? Only;
        readonly int _hand; public OrdinaryPerson(int seed, int hand = 0) { _r = new Random(seed); _hand = hand; }

        public StreetInput Play(StreetMatch m)
        {
            int side = m.SideOf(_hand), way = StreetMatch.Dir(side); var p = m.Players[m.Controlled[_hand]]; var rival = m.Players.Where(q => q.Side != side).OrderBy(q => Vec3.Distance(q.Pos, p.Pos)).First();
            _seen.Enqueue((p.Pos, m.Ball.Pos, m.Owner, rival.Pos, Vec3.Distance(m.Players[5 - side * 5].Pos, new Vec3(way * m.HalfLength, 0f, 0f)) > 3.4f)); if (_seen.Count < 18) return default;   // a third of a second: a match is played at 54 ticks a second (StreetGame.Tempo)
            var s = _seen.Dequeue(); var b = StreetButtons.None;
            if (_shoot > 0) { _shoot--; return StreetInput.From(_dir.X, _dir.Z, _shoot > 0 ? StreetButtons.Shoot : StreetButtons.None); }
            bool have = s.owner >= 0 && s.owner / 5 == side; var to = have ? new Vec3(way * m.HalfLength, 0f, 0f) - s.me : s.ball - s.me; to.Y = 0f;
            float a = MathF.Round(MathF.Atan2(to.Z, to.X) / (MathF.PI / 4f)) * MathF.PI / 4f; _dir = new Vec3(MathF.Cos(a), 0f, MathF.Sin(a));
            if (--_busy <= 0)
            {
                float near = Vec3.Distance(s.rival, s.me);
                // Their keeper off his line: half the time he thinks of lifting it over him. A rival through on goal: his own keeper out.
                if (have && s.open && s.me.X * way > m.HalfLength - 12f && _r.Next(2) == 0) { b = StreetButtons.Lob; _busy = 25; }
                else if (!have && s.owner >= 0 && s.owner % 5 != 0 && s.ball.X * way < 8f - m.HalfLength && s.me.X * way > s.ball.X * way) { b = StreetButtons.Lob; _busy = 20; }
                else if (have && s.me.X * way > m.HalfLength - 9f) { _shoot = (6 + _r.Next(14)) * 9 / 10;   /* as the pad of a real person showed: 0.1 to 0.33 s */ _busy = 40; }
                else if (have && near < 2.2f && Only is { } o) { var d = (s.rival - s.me).Flat.Normalized; if (way * d.X < 0f && o < 2f) { _busy = 6; } else { if (d.Z * s.me.Z < 0f) o = -o; _busy = 25; return StreetInput.From(d.X * MathF.Cos(o) - d.Z * MathF.Sin(o), d.X * MathF.Sin(o) + d.Z * MathF.Cos(o), StreetButtons.Skill); } }
                else if (have && near < 2.2f) { b = _r.Next(3) == 0 ? StreetButtons.Skill : StreetButtons.Pass; _busy = 25; }
                else if (!have && s.owner >= 0 && Vec3.Distance(s.ball, s.me) < 1.5f) { b = StreetButtons.Skill; _busy = 45; }
                else if (m.ReadySide == side) b = StreetButtons.Ignite;
            }
            return StreetInput.From(_dir.X, _dir.Z, b | StreetButtons.Sprint);
        }
    }

    [TestFixture] public class StreetHumanTests
    {
        static readonly StreetSkill[] Levels = { StreetSkill.Easy, StreetSkill.Normal, StreetSkill.Hard };

        [Test] public void An_ordinary_person_gets_a_fair_match_at_every_level()
        {
            const int N = 40; var margin = new double[3]; var wins = new int[3]; var line = new string[3];
            Parallel.For(0, 3, level =>
            {
                int us = 0, them = 0, won = 0, shotsUs = 0, shotsThem = 0, spells = 0, litUs = 0, litThem = 0; long held = 0, far = 0, defending = 0;
                for (int g = 0; g < N; g++)
                {
                    var m = new StreetMatch((ulong)(900 + g), null, true); m.Ai[1] = Levels[level]; var h = new OrdinaryPerson(g); int side = -1;
                    while (m.Phase != StreetPhase.Over)
                    {
                        m.Step(h.Play(m), default);
                        if (m.Owner < 0) continue; int s = m.Owner / 5; if (s != side) { spells++; side = s; } held++;
                        if (s != 1) continue; defending++;
                        float mine = Vec3.Distance(m.Players[m.Controlled[0]].Pos, m.Ball.Pos), best = m.Players.Where(q => q.Side == 0 && !q.Keeper).Min(q => Vec3.Distance(q.Pos, m.Ball.Pos)); if (mine > best + 2f) far++;
                    }
                    us += m.Score[0]; them += m.Score[1]; if (m.Winner == 0) won++;
                    litUs += m.Events.Count(e => e.Type == StreetEventType.Ignite && e.Side == 0); litThem += m.Events.Count(e => e.Type == StreetEventType.Ignite && e.Side == 1);
                    shotsUs += m.Events.Count(e => e.Type == StreetEventType.Shot && e.Side == 0); shotsThem += m.Events.Count(e => e.Type == StreetEventType.Shot && e.Side == 1);
                }
                wins[level] = won; margin[level] = (us - them) / (double)N;
                line[level] = $"level {level}: goals {us / (double)N:0.0}-{them / (double)N:0.0}, won {won}/{N}, shots {shotsUs / N}-{shotsThem / N}, ignitions {litUs / (double)N:0.0}-{litThem / (double)N:0.0}, a side keeps the ball {held / 60.0 / spells:0.0} s, controlled man too far {100.0 * far / defending:0}% of defending";
            });
            foreach (var l in line) TestContext.WriteLine(l);
            Assert.GreaterOrEqual(wins[0], 30, "easy lets him win"); Assert.That(wins[1], Is.InRange(8, 28), "normal is a real match"); Assert.Greater(margin[2], -6.0, "hard is hard, not a massacre");
            Assert.Greater(margin[0], margin[1]); Assert.Greater(margin[1], margin[2]);
        }

        static StreetMatch Alone(ulong seed, float z)
        {
            // One of theirs through on our goal, everybody else far behind him.
            var m = new StreetMatch(seed, new StreetTuning(), true); while (m.Phase == StreetPhase.KickOff) m.Step(default, default);
            foreach (var p in m.Players) { p.Act = StreetAct.None; p.Vel = Vec3.Zero; p.Pos = new Vec3(9f + p.Id % 5, 0f, (p.Id % 5 - 2) * 3f); }
            m.Players[0].Pos = new Vec3(-15.6f, 0f, 0f); m.Players[9].Pos = new Vec3(-7f, 0f, z); m.Loose(9, new Vec3(-7.6f, 0.11f, z), new Vec3(-3f, 0f, 0f), false); return m;
        }

        [Test] public void Each_neighbourhood_of_the_story_is_harder_than_the_one_two_before()
        {
            const int N = 40; var won = new int[StreetRivals.Count]; var line = new string[StreetRivals.Count];
            Parallel.For(0, StreetRivals.Count, c =>
            {
                int us = 0, them = 0;
                for (int g = 0; g < N; g++) { var m = new StreetMatch((ulong)(3000 + g), new StreetTuning { StartHaiba = StreetRivals.Start(c) }, true); StreetRivals.Dress(m, StreetRivals.Story + c); var h = new OrdinaryPerson(g); while (m.Phase != StreetPhase.Over) m.Step(h.Play(m), default); us += m.Score[0]; them += m.Score[1]; if (m.Winner == 0) won[c]++; }
                line[c] = $"level story {c + 1}: goals {us / (float)N:0.0}-{them / (float)N:0.0}, won {won[c]}/{N}";
            });
            foreach (var l in line) TestContext.WriteLine(l); for (int c = 2; c < won.Length; c++) Assert.Less(won[c], won[c - 2]); Assert.GreaterOrEqual(won[0], 28, "a kind start"); Assert.That(won[4], Is.InRange(5, 20), "the last is hard, not hopeless");
        }

        [Test] public void The_lift_button_without_the_ball_brings_the_keeper_out_and_he_goes_back_when_it_is_let_go()
        {
            int won = 0; float outMost = 0f, stays = 0f;
            for (ulong s = 1; s <= 20; s++)
                foreach (bool call in new[] { false, true })
                {
                    var m = Alone(s, (s % 5 - 2f) * 0.8f); var goal = new Vec3(-m.HalfLength, 0f, 0f); float o = 0f;
                    for (int i = 0; i < 150 && m.Phase == StreetPhase.Play && m.Owner != 0; i++) { m.Step(StreetInput.From(0f, 0f, call ? StreetButtons.Lob : 0), default); o = Math.Max(o, Vec3.Distance(m.Players[0].Pos, goal)); }
                    if (call) { outMost += o / 20f; if (m.Owner == 0) won++; } else stays += o / 20f;
                }
            TestContext.WriteLine($"level keeper: out to {outMost:0.0} m when called, {stays:0.0} when not; has it {won}/20"); Assert.Greater(outMost, stays + 1f); Assert.That(won, Is.InRange(4, 18), "worth trying, not a sure thing");
            var n = Alone(3, 0f); n.Step(StreetInput.From(0f, 0f, StreetButtons.Lob), default); n.Loose(9, new Vec3(12f, 0.11f, 6f), Vec3.Zero, false); for (int i = 0; i < 240; i++) n.Step(default, default); Assert.Less(Vec3.Distance(n.Players[0].Pos, new Vec3(-n.HalfLength, 0f, 0f)), 3.2f, "back on his line");
        }

        [Test] public void The_shot_button_tackles_the_pass_button_closes_down_and_a_held_light_waits_for_the_meter()
        {
            var m = Alone(5, 0f); while (m.Owner != 9) m.Step(default, default); var me = m.Players[m.Controlled[0]]; me.Pos = m.Players[9].Pos + new Vec3(1.2f, 0f, 0f); m.Step(StreetInput.From(0f, 0f, StreetButtons.Shoot), default); Assert.AreEqual(StreetAct.Tackle, m.Players[m.Controlled[0]].Act);
            // Won with the button still down: letting it go is not a shot.
            m = Alone(5, 0f); while (m.Owner != 9) m.Step(default, default); m.Step(StreetInput.From(0f, 0f, StreetButtons.Shoot), default); int mine = m.Controlled[0]; m.Loose(9, m.Players[mine].Pos + new Vec3(0.3f, 0.11f, 0f), Vec3.Zero, false);
            for (int i = 0; i < 40 && m.Owner != mine; i++) m.Step(StreetInput.From(0f, 0f, StreetButtons.Shoot), default); for (int i = 0; i < 12; i++) m.Step(default, default); Assert.AreEqual(0, m.Events.Count(e => e.Type == StreetEventType.Shot && e.Side == 0));
            foreach (bool pass in new[] { false, true })
            {
                m = Alone(5, 0f); while (m.Owner != 9) m.Step(default, default); var p = m.Players[m.Controlled[0]]; float d = Vec3.Distance(p.Pos, m.Ball.Pos); for (int i = 0; i < 25; i++) m.Step(StreetInput.From(0f, 0f, pass ? StreetButtons.Pass : 0), default); float speed = m.Players[m.Controlled[0]].Vel.Length; if (pass) Assert.Greater(speed, 0.5f, "he goes at it"); else Assert.Less(speed, 0.1f, "left alone he does not");
            }
            var t = new StreetTuning { StartHaiba = 0.97f }; int lit = 0; for (ulong s = 1; s <= 12; s++) { m = new StreetMatch(s, t, true); var h = new OrdinaryPerson((int)s); for (int i = 0; i < 1800 && m.LitSide != 0; i++) { var a = h.Play(m); a.Held |= StreetButtons.Ignite; m.Step(a, default); } if (m.LitSide == 0) lit++; } Assert.Greater(lit, 5);
        }

        [Test] public void Under_a_pushed_stick_the_man_stays_the_same_faces_that_way_and_runs_that_way()
        {
            int changed = 0, away = 0, astray = 0, all = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var m = new StreetMatch(seed, new StreetTuning(), true); m.Ai[1] = StreetSkill.Normal; int was = -1;
                for (int i = 0; i < 1800 && m.Phase != StreetPhase.Over; i++)
                {
                    float a = i / 45 * 2.356f; m.Step(StreetInput.From(MathF.Cos(a), MathF.Sin(a), 0), default); int c = m.Controlled[0]; var p = m.Players[c];
                    if (m.Phase != StreetPhase.Play) { was = -1; continue; } if (was >= 0 && c != was && m.Owner / 5 == 1) changed++; was = c;
                    if (i % 45 < 15 || p.Act != StreetAct.None || p.Id == m.PassTo || p.Keeper) continue; all++; float Off(float b) => MathF.Abs(MathF.IEEERemainder(a - b, 2f * MathF.PI));
                    if (Off(p.Heading) > 0.7f) away++; bool wall = MathF.Abs(p.Pos.X) > m.HalfLength - 1f || MathF.Abs(p.Pos.Z) > m.HalfWidth - 1f; if (!wall && p.Vel.Length > 1f && Off(MathF.Atan2(p.Vel.Z, p.Vel.X)) > 0.7f) astray++;
                }
            }
            TestContext.WriteLine($"level stick: man changed {changed / 20f:0.0} times in 30 s while they have it, faces elsewhere {100 * away / all}%, runs elsewhere {100 * astray / all}% of {all} ticks"); Assert.Greater(all, 10000); Assert.Less(100 * away / all, 6); Assert.Less(100 * astray / all, 8); Assert.Less(changed / 20f, 5f);
        }

        [Test] public void The_person_gives_it_out_of_his_keepers_hands_where_he_points()
        {
            foreach (float z in new[] { -1f, 1f })
            {
                var m = Alone(7, 0f); foreach (var p in m.Players) if (p.Side == 1) p.Pos = new Vec3(14f, 0f, p.Id - 7f); m.Players[2].Pos = new Vec3(-10f, 0f, -6f); m.Players[3].Pos = new Vec3(-10f, 0f, 6f); m.Loose(9, new Vec3(-14.6f, 0.11f, 0f), new Vec3(-2f, 0f, 0f), false);
                for (int i = 0; i < 120 && !(m.Held && m.Owner == 0); i++) m.Step(default, default); Assert.AreEqual(0, m.Owner); for (int i = 0; i < 60; i++) m.Step(default, default); Assert.AreEqual(0, m.Owner, "he waits for the person"); Assert.AreEqual(0, m.Controlled[0]);
                m.Step(StreetInput.From(0.4f, z, StreetButtons.Pass), default); for (int i = 0; i < 40 && m.PassTo < 0; i++) m.Step(StreetInput.From(0.4f, z, 0), default); Assert.AreEqual(z < 0f ? 2 : 3, m.PassTo);
            }
        }

        [Test] public void A_pass_pressed_while_the_rival_has_it_is_not_played_after_the_ball_is_won()
        {
            var m = Alone(5, 0f); while (m.Owner != 9) m.Step(default, default); m.Step(StreetInput.From(0f, 0f, StreetButtons.Pass), default); int me = m.Controlled[0]; var p = m.Players[me];
            m.Loose(9, p.Pos + new Vec3(0.3f, 0.11f, 0f), Vec3.Zero, false); for (int i = 0; i < 14; i++) { m.Step(default, default); Assert.AreNotEqual(StreetAct.Pass, p.Act); } Assert.AreEqual(me, m.Owner);
        }

        /// After a goal the scorer celebrates and at least two mates join him; a press cuts it short, and leaving it alone does not.
        [TestCase(false)] [TestCase(true)] public void After_a_goal_they_celebrate_and_a_press_skips_it(bool press)
        {
            var kinds = new HashSet<int>(); int goals = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var m = new StreetMatch(seed, new StreetTuning(), true); var man = new OrdinaryPerson((int)seed); int ticks = 0, joined = 0; bool scorer = false, own = false;
                for (int t = 0; t < 60 * 60 && m.Phase != StreetPhase.Over; t++)
                {
                    bool goal = m.Phase == StreetPhase.Goal;
                    m.Step(!goal ? man.Play(m) : StreetInput.From(0f, 0f, press && ticks > 50 && ticks % 2 == 0 ? StreetButtons.Pass : StreetButtons.None), default);
                    if (m.Phase == StreetPhase.Goal)
                    {
                        ticks++; if (m.Scorer < 0) { own = true; continue; } int side = m.Players[m.Scorer].Side;
                        scorer |= m.Players[m.Scorer].Act == StreetAct.Celebrate; joined = Math.Max(joined, m.Players.Count(q => q.Side == side && q.Id != m.Scorer && q.Act == StreetAct.Celebrate));
                    }
                    else if (goal)
                    {
                        // Into his own net: nobody celebrates, and it is over sooner.
                        if (own) { Assert.LessOrEqual(ticks, 91); ticks = joined = 0; scorer = own = false; continue; }
                        goals++; kinds.Add(m.Party); Assert.IsTrue(scorer, $"seed {seed}: the scorer celebrates");
                        if (press) Assert.Less(ticks, 60, "a press ends it"); else { Assert.GreaterOrEqual(ticks, 170, "it runs its length"); Assert.GreaterOrEqual(joined, 2, $"seed {seed}: mates join"); }
                        ticks = joined = 0; scorer = false;
                    }
                }
            }
            TestContext.WriteLine($"goals {goals}, celebrations {string.Join(" ", kinds.OrderBy(k => k))}"); Assert.Greater(goals, 10); Assert.GreaterOrEqual(kinds.Count, 4, "not always the same one");
        }
    }
}
