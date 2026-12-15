using System;
using System.IO;
using System.Linq;
using Hadaf.Sim.AI;
using Hadaf.Sim.Data;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using Hadaf.Sim.Training;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M5 P8: the scored training drills.
    public class TrainingTests
    {
        static string Read(string f) => File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "data", f));
        static readonly ClubDatabase Db = ClubDatabase.FromJson(Read("teams/clubs.json"), Read("teams/formations.json"));
        static readonly DrillKind[] Kinds = { DrillKind.Passing, DrillKind.Shooting, DrillKind.Dribbling, DrillKind.Defending };

        static TrainingDrill New(DrillKind k, ulong seed, int level = 3, bool human = true)
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), seed, "dry", Db.LineUps(Db.Find("azmira_sporting"), Db.Find("tamarind")));
            foreach (var t in ((FootballBrain)sim.Brain).Teams) t.Difficulty = Difficulty.Of(level);
            if (!human) sim.Unbind(0);
            return new TrainingDrill(sim, k, seed);
        }

        static PlayerCommand Stick(Vec3 d, ActionButtons b = ActionButtons.None, float power = 0f)
        {
            var n = d.Flat.Length > 1e-3f ? d.Flat.Normalized : Vec3.Zero;
            return PlayerCommand.FromStick(0, n.X, n.Z, b, power);
        }

        /// A plain way to play each drill: what a person does without being clever about it.
        static PlayerCommand Play(TrainingDrill d)
        {
            var s = d.Sim; int me = s.ControlledBy(0);
            if (me < 0 || s.BallDead) return default;
            var p = s.Players[me].Pos; var ball = s.Ball.Pos;
            switch (d.Kind)
            {
                case DrillKind.Passing:
                    if (s.Possessor != me) return default;
                    // Wait for a lane to the marked man, then pass.
                    var to = (s.Players[d.Target].Pos - p).Flat;
                    bool open = true;
                    foreach (int o in new[] { 17, 18 })
                    {
                        if (s.SentOff(o)) continue;
                        var v = (s.Players[o].Pos - p).Flat; float t = (v.X * to.X + v.Z * to.Z) / (to.Length * to.Length);
                        if (t > 0f && t < 1f && (v - to * t).Length < 2f) open = false;
                    }
                    if (!open)
                    {
                        // or, with the defender close, to anyone he is not in front of
                        float near = (s.Players[17].Pos - p).Flat.Length;
                        if (near > 3.5f) return default;
                        var away = Enumerable.Range(5, 6).Where(i => i != me).OrderByDescending(i =>
                        {
                            var w = (s.Players[i].Pos - p).Flat.Normalized; var v = (s.Players[17].Pos - p).Flat.Normalized;
                            return -(w.X * v.X + w.Z * v.Z);
                        }).First();
                        return Stick(s.Players[away].Pos - p, ActionButtons.Pass, 0.4f);
                    }
                    return Stick(to, ActionButtons.Pass, 0.4f);
                case DrillKind.Shooting:
                {
                    var goal = new Vec3(s.HalfLength, 0f, 0f);
                    if (s.Possessor != me) return Stick(ball - p);
                    if ((goal - p).Flat.Length > 18f) return Stick(goal - p);
                    return PlayerCommand.FromStick(0, 0.2f, s.Players[11].Pos.Z > 0f ? -0.9f : 0.9f, ActionButtons.Shoot, 0.6f);
                }
                case DrillKind.Dribbling:
                {
                    var g = d.Gates[Math.Min(d.NextGate, d.Gates.Count - 1)].Pos;
                    // Run at the ball; turn as it comes to the foot, so that the next touch goes the new way.
                    g = new Vec3(g.X, 0f, g.Z - Math.Sign(g.Z) * 1f);                   // the near side of the gate is the short way
                    var way = ((ball.X > g.X + 0.3f ? g - new Vec3(2f, 0f, 0f) : g + new Vec3(0.3f, 0f, 0f)) - ball).Flat.Normalized;   // missed it: round again
                    // A touch sends the ball the way the player runs, and only a ball within reach is touched: turn a little at each touch.
                    var run = (ball - p).Flat; float off = run.Length;
                    if (off > 1.5f) return Stick(run + s.Ball.Vel.Flat * 0.3f, ActionButtons.Sprint);
                    var roll = s.Ball.Vel.Flat.Length > 0.5f ? s.Ball.Vel.Flat : run;
                    double from = Math.Atan2(roll.Z, roll.X), turn = Math.IEEERemainder(Math.Atan2(way.Z, way.X) - from, 2 * Math.PI);
                    double head = from + Math.Max(-0.5, Math.Min(0.5, turn));
                    return PlayerCommand.FromStick(0, (float)Math.Cos(head) * 0.8f, (float)Math.Sin(head) * 0.8f);
                }
                default:
                {
                    // Stay goal side, close down, tackle when in reach.
                    if (s.Possessor >= 0 && s.Players[s.Possessor].Side == TeamSide.Home) return default;
                    float far = (ball - p).Flat.Length;
                    if (far < 1.3f) return Stick(ball - p, s.Tick % 40 == 0 ? ActionButtons.Tackle : ActionButtons.None);
                    var goal = new Vec3(-s.HalfLength, 0f, 0f);
                    return Stick(ball + (goal - ball).Flat.Normalized * Math.Min(1.2f, far * 0.3f) - p, far > 5f ? ActionButtons.Sprint : ActionButtons.None);
                }
            }
        }

        static int Run(TrainingDrill d, Func<TrainingDrill, PlayerCommand> play = null, Action<TrainingDrill> each = null)
        {
            int guard = 0;
            for (; !d.Over; guard++)
            {
                Assert.That(guard, Is.LessThan(60 * 240), d.Kind + " ends by itself");
                d.Sim.Step(play == null ? new InputFrame() : new InputFrame { Commands = new[] { play(d) } });
                d.AfterStep();
                each?.Invoke(d);
            }
            return guard;
        }

        [Test] public void DrillsEndByThemselvesAndRepeat([ValueSource(nameof(Kinds))] DrillKind k)
        {
            foreach (bool plays in new[] { false, true })
            {
                var a = New(k, 5); var b = New(k, 5); ulong ha = 14695981039346656037UL, hb = ha;
                int ticks = Run(a, plays ? Play : (Func<TrainingDrill, PlayerCommand>)null, d => ha = (ha ^ d.Sim.StateHash()) * 1099511628211UL);
                Run(b, plays ? Play : (Func<TrainingDrill, PlayerCommand>)null, d => hb = (hb ^ d.Sim.StateHash()) * 1099511628211UL);
                Assert.That(hb, Is.EqualTo(ha), "same seed and input, same states");
                Assert.That(b.Score, Is.EqualTo(a.Score));
                Assert.That(a.Sim.Period, Is.EqualTo(Period.FullTime));
                Assert.That(a.Attempt, Is.EqualTo(a.Attempts));
                TestContext.WriteLine($"{k} plays={plays} score={a.Score} seconds={ticks / 60f:0} {string.Join(" ", Enum.GetValues(typeof(DrillCall)).Cast<DrillCall>().Where(c => a.Count[(int)c] > 0).Select(c => c + "=" + a.Count[(int)c]))}");
            }
        }

        [Test] public void TheScoreIsTheSumOfWhatHappened([ValueSource(nameof(Kinds))] DrillKind k)
        {
            for (ulong seed = 1; seed <= 5; seed++)
            {
                var d = New(k, seed); int sum = 0, last = -1, bonus = 0;
                Run(d, Play, x => { if (x.CallTick != last) { last = x.CallTick; sum += x.CallPoints; if (x.Call == DrillCall.Course) { bonus = x.CallPoints; sum += TrainingDrill.Worth(DrillCall.Gate); } } });
                int counted = Enum.GetValues(typeof(DrillCall)).Cast<DrillCall>().Sum(c => d.Count[(int)c] * TrainingDrill.Worth(c)) + bonus;
                Assert.That(d.Score, Is.EqualTo(counted)); Assert.That(sum, Is.EqualTo(counted));
                if (d.Attempts > 0) Assert.That(d.Count.Sum() - (k == DrillKind.Shooting ? d.Count[(int)DrillCall.Foul] : 0), Is.EqualTo(d.Attempts), "one call for each attempt; a ball fouled is played again");
            }
        }

        [Test] public void OnlyTheDrillsPlayersTakePart([ValueSource(nameof(Kinds))] DrillKind k)
        {
            var d = New(k, 3); var s = d.Sim;
            Run(d, Play, _ =>
            {
                Assert.That(s.RestartPending, Is.False, "nobody restarts play");
                Assert.That(Enumerable.Range(0, 22).Count(i => !s.Absent(i)), Is.LessThanOrEqualTo(8));
                for (int i = 0; i < 22; i++) if (s.Absent(i)) Assert.That(s.Possessor, Is.Not.EqualTo(i));
                if (!d.Over && !s.BallDead) Assert.That(s.Absent(s.ControlledBy(0)), Is.False);
            });
        }

        [Test] public void AHumanWhoDoesNothingWinsNoMedal([ValueSource(nameof(Kinds))] DrillKind k)
        {
            for (ulong seed = 1; seed <= 6; seed++) { var d = New(k, seed); Run(d); Assert.That(d.Medal, Is.EqualTo(Medal.None), $"{k} seed {seed}: {d.Score}"); }
        }

        /// The thresholds against a plain player, on every level; printed for tuning.
        [Test] public void PlainPlayEarnsSomethingAndHarderIsHarder([ValueSource(nameof(Kinds))] DrillKind k)
        {
            var mean = new double[6];
            foreach (int level in new[] { 1, 3, 5 })
            {
                var runs = Enumerable.Range(1, 20).Select(i => { var d = New(k, (ulong)i, level); Run(d, Play); return d; }).ToList();
                mean[level] = runs.Average(d => d.Score);
                TestContext.WriteLine($"{k} level {level}: mean {mean[level]:0.0} min {runs.Min(d => d.Score)} max {runs.Max(d => d.Score)} medals {string.Join("/", new[] { Medal.None, Medal.Bronze, Medal.Silver, Medal.Gold }.Select(m => runs.Count(d => d.Medal == m)))}  "
                    + string.Join(" ", Enum.GetValues(typeof(DrillCall)).Cast<DrillCall>().Where(c => runs.Sum(d => d.Count[(int)c]) > 0).Select(c => $"{c}={runs.Average(d => d.Count[(int)c]):0.0}")));
            }
            Assert.That(mean[3], Is.GreaterThanOrEqualTo(TrainingDrill.Thresholds(k)[0]), "bronze is in reach");
            Assert.That(mean[5], Is.LessThan(mean[1] + 0.5), "the highest level is not the easiest");
        }

        [Test] public void AGoalStaysInTheNetAndTheNextBallComes()
        {
            var d = New(DrillKind.Shooting, 2); var s = d.Sim; int goals = 0;
            s.Events.Subscribe<GoalScored>(_ => goals++);
            Run(d, Play, _ =>
            {
                if (!s.BallDead || d.Call != DrillCall.Goal && d.Call != DrillCall.GoalCorner) return;
                Assert.That(s.Ball.Pos.X, Is.InRange(s.HalfLength, s.HalfLength + MatchSimulation.NetBottom + 0.5f));
                Assert.That(Math.Abs(s.Ball.Pos.Z), Is.LessThan(4.2f));
            });
            Assert.That(goals, Is.EqualTo(d.Count[(int)DrillCall.Goal] + d.Count[(int)DrillCall.GoalCorner]));
            Assert.That(s.HomeGoals, Is.EqualTo(goals));
        }
    }
}
