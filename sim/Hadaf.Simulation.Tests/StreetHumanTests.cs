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
        readonly Random _r; readonly Queue<(Vec3 me, Vec3 ball, int owner, Vec3 rival)> _seen = new Queue<(Vec3, Vec3, int, Vec3)>();
        int _shoot, _busy; Vec3 _dir;
        public OrdinaryPerson(int seed) { _r = new Random(seed); }

        public StreetInput Play(StreetMatch m)
        {
            var p = m.Players[m.Controlled[0]]; var rival = m.Players.Where(q => q.Side == 1).OrderBy(q => Vec3.Distance(q.Pos, p.Pos)).First();
            _seen.Enqueue((p.Pos, m.Ball.Pos, m.Owner, rival.Pos)); if (_seen.Count < 20) return default;
            var s = _seen.Dequeue(); var b = StreetButtons.None;
            if (_shoot > 0) { _shoot--; return StreetInput.From(_dir.X, _dir.Z, _shoot > 0 ? StreetButtons.Shoot : StreetButtons.None); }
            bool have = s.owner >= 0 && s.owner / 5 == 0; var to = have ? new Vec3(m.HalfLength, 0f, 0f) - s.me : s.ball - s.me; to.Y = 0f;
            float a = MathF.Round(MathF.Atan2(to.Z, to.X) / (MathF.PI / 4f)) * MathF.PI / 4f; _dir = new Vec3(MathF.Cos(a), 0f, MathF.Sin(a));
            if (--_busy <= 0)
            {
                float near = Vec3.Distance(s.rival, s.me);
                if (have && s.me.X > m.HalfLength - 9f) { _shoot = 8 + _r.Next(20); _busy = 40; }
                else if (have && near < 2.2f) { b = _r.Next(3) == 0 ? StreetButtons.Skill : StreetButtons.Pass; _busy = 25; }
                else if (!have && s.owner >= 0 && Vec3.Distance(s.ball, s.me) < 1.5f) { b = StreetButtons.Skill; _busy = 45; }
                else if (m.ReadySide == 0) b = StreetButtons.Ignite;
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
