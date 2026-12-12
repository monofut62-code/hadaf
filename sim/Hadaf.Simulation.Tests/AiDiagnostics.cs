using System;
using System.Linq;
using Hadaf.Sim.AI;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// Explicit diagnostics for tuning the AI (not part of the suite).
    public class AiDiagnostics
    {
        [Test, Explicit("diagnostics")]
        public void ShotBreakdown()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 900;
            var sim = new MatchSimulation(cfg, 1); sim.Unbind(0);
            int[] byDist = new int[8], goalsByDist = new int[8]; int lastShotBin = -1, lastShotTick = -999;
            double keeperOff = 0; int keeperSamples = 0;
            sim.Events.Subscribe<ShotTaken>(e =>
            {
                var side = sim.Players[e.ShooterId].Side;
                float gx = sim.AttackSign(side) * sim.HalfLength;
                float d = (new Vec3(gx, 0, 0) - e.Origin).Flat.Length;
                int bin = Math.Min(7, (int)(d / 5));
                byDist[bin]++; lastShotBin = bin; lastShotTick = e.Tick;
                int k = sim.Keeper(side == TeamSide.Home ? TeamSide.Away : TeamSide.Home);
                keeperOff += (sim.Players[k].Pos - new Vec3(gx, 0, 0)).Flat.Length; keeperSamples++;
            });
            int fromShot = 0, other = 0;
            sim.Events.Subscribe<GoalScored>(e => { if (e.Tick - lastShotTick < 180 && lastShotBin >= 0) { goalsByDist[lastShotBin]++; fromShot++; } else other++; });
            while (sim.Period != Period.FullTime) sim.Step(new InputFrame());
            for (int b = 0; b < 8; b++) TestContext.WriteLine($"{b * 5,2}-{b * 5 + 5,2} m: shots {byDist[b],3} goals {goalsByDist[b],3}");
            TestContext.WriteLine($"goals after a shot {fromShot}, other goals {other}; keeper distance from goal centre at shots {keeperOff / Math.Max(1, keeperSamples):0.0} m; saves {sim.Events.Count<SaveMade>()}");
        }

        [Test, Explicit("diagnostics")]
        public void FoulAndShotOrigins()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            var sim = new MatchSimulation(cfg, 2); sim.Unbind(0);
            int dogso = 0, spa = 0, inBox = 0, yellow = 0, red = 0, second = 0, fromRestart = 0, openPlay = 0;
            double xg = 0;
            int lastRestartTick = -999;
            sim.Events.Subscribe<FoulCommitted>(e =>
            {
                if (sim.DeniesGoalChance(e.OffenderId, e.VictimId)) dogso++;
                else if (sim.StopsPromisingAttack(e.OffenderId, e.VictimId)) spa++;
                if (sim.InOwnPenaltyArea(e.Position, sim.Players[e.OffenderId].Side)) inBox++;
                if (e.Card == CardColour.Yellow) yellow++; else if (e.Card == CardColour.Red) red++; else if (e.Card == CardColour.SecondYellow) second++;
            });
            bool wasPending = false;
            sim.Events.Subscribe<ShotTaken>(e =>
            {
                var side = sim.Players[e.ShooterId].Side; int sg = sim.AttackSign(side);
                xg += PitchValue.XG(e.Origin.X * sg, e.Origin.Z, sim.HalfLength, 3.66f);
                if (sim.Tick - lastRestartTick < 240) fromRestart++; else openPlay++;
            });
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime)
            {
                sim.Step(empty);
                if (wasPending && !sim.RestartPending) lastRestartTick = sim.Tick;
                wasPending = sim.RestartPending;
            }
            int pens = sim.Events.Journal.OfType<FoulCommitted>().Count(f => sim.InOwnPenaltyArea(f.Position, sim.Players[f.OffenderId].Side));
            TestContext.WriteLine($"score {sim.HomeGoals}-{sim.AwayGoals}; shots open play {openPlay}, within 4 s of a restart {fromRestart}; xG total {xg:0.0}");
            TestContext.WriteLine($"fouls {sim.Events.Count<FoulCommitted>()}: in box {inBox}, DOGSO {dogso}, SPA {spa}; yellow {yellow}, second yellow {second}, red {red}; passes {sim.Events.Count<PassAttempted>()}");
        }

        [Test, Explicit("diagnostics")]
        public void ChanceBuildUp()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 1200;
            var sim = new MatchSimulation(cfg, 3); sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            int team = -1, since = 0, passes = 0; float startX = 0;
            var durations = new System.Collections.Generic.List<float>(); var passCounts = new System.Collections.Generic.List<int>(); var starts = new System.Collections.Generic.List<float>();
            int shotsByKind = 0; var kinds = new int[8];
            sim.Events.Subscribe<PossessionChanged>(e =>
            {
                if (e.PlayerId < 0) return;
                int t = (int)sim.Players[e.PlayerId].Side;
                if (t != team) { team = t; since = e.Tick; passes = 0; startX = sim.Players[e.PlayerId].Pos.X * sim.AttackSign((TeamSide)t); }
            });
            sim.Events.Subscribe<PassAttempted>(e => passes++);
            sim.Events.Subscribe<ShotTaken>(e =>
            {
                durations.Add((e.Tick - since) / 60f); passCounts.Add(passes); starts.Add(startX);
            });
            sim.Events.Subscribe<PassAttempted>(e => kinds[(int)brain.LastChoice[(int)sim.Players[e.PasserId].Side].Kind]++);
            var empty = new InputFrame();
            double defLineGap = 0; int samples = 0, defendersBehindBall = 0;
            while (sim.Period != Period.FullTime)
            {
                sim.Step(empty);
                if (sim.Tick % 60 == 0 && sim.Possessor >= 0)
                {
                    var att = sim.Players[sim.Possessor].Side; var def = att == TeamSide.Home ? TeamSide.Away : TeamSide.Home;
                    int sg = sim.AttackSign(att); float bx = sim.Ball.Pos.X * sg;
                    int behind = 0; for (int j = 0; j < 22; j++) if (sim.Players[j].Side == def && sim.Players[j].Pos.X * sg > bx) behind++;
                    defendersBehindBall += behind; samples++;
                }
            }
            TestContext.WriteLine($"shots {durations.Count}: median possession before shot {AiHarness.Median(durations.Select(d => (double)d)):0.0} s, median passes {AiHarness.Median(passCounts.Select(d => (double)d)):0}, median start x {AiHarness.Median(starts.Select(d => (double)d)):0}");
            TestContext.WriteLine($"defenders goal-side of the ball (avg, of 11): {defendersBehindBall / (double)Math.Max(1, samples):0.0}; pass kinds Pass {kinds[2]} Through {kinds[3]} Lob {kinds[4]}");
        }

        [Test, Explicit("diagnostics")]
        public void WhatPrecedesAShot()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 1200;
            var sim = new MatchSimulation(cfg, 3); sim.Unbind(0);
            int lastParry = -999, lastCatchRelease = -999, lastOppPass = -999, lastTackleWon = -999, lastOwnPass = -999;
            int parry = 0, oppPass = 0, tackle = 0, ownPass = 0, other = 0, caught = 0, parried = 0;
            TeamSide lastPassSide = TeamSide.Home;
            sim.Events.Subscribe<SaveMade>(e => { if (e.Caught) caught++; else { parried++; lastParry = e.Tick; } });
            sim.Events.Subscribe<PassAttempted>(e => { lastPassSide = sim.Players[e.PasserId].Side; lastOwnPass = e.Tick; });
            sim.Events.Subscribe<TackleAttempted>(e => { if (e.WonBall) lastTackleWon = e.Tick; });
            sim.Events.Subscribe<ShotTaken>(e =>
            {
                var side = sim.Players[e.ShooterId].Side;
                int t = e.Tick;
                if (t - lastParry < 180) parry++;
                else if (t - lastOwnPass < 180 && lastPassSide != side) oppPass++;
                else if (t - lastTackleWon < 180) tackle++;
                else if (t - lastOwnPass < 240) ownPass++;
                else other++;
            });
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime) sim.Step(empty);
            TestContext.WriteLine($"shots {sim.Events.Count<ShotTaken>()}: within 3 s of a parry {parry}, of an opponent pass (interception) {oppPass}, of a won tackle {tackle}, after an own pass {ownPass}, other {other}; saves caught {caught}, parried {parried}");
        }

        [Test, Explicit("diagnostics")]
        public void PassCalibration()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 1800;
            var sim = new MatchSimulation(cfg, 4); sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            var n = new int[5, 3]; var ok = new int[5, 3];
            int pendBin = -1, pendZone = 0; TeamSide pendSide = TeamSide.Home;
            void End(bool c) { if (pendBin < 0) return; n[pendBin, pendZone]++; if (c) ok[pendBin, pendZone]++; pendBin = -1; }
            sim.Events.Subscribe<PassAttempted>(e =>
            {
                End(false);
                var side = sim.Players[e.PasserId].Side; var lc = brain.LastChoice[(int)side];
                if (lc.Receiver != e.IntendedReceiverId && lc.Kind != ActionKind.Clear) { }
                float x = sim.Players[e.PasserId].Pos.X * sim.AttackSign(side);
                pendZone = x < -17.5f ? 0 : x < 17.5f ? 1 : 2;
                pendBin = Math.Min(4, (int)(lc.P * 5)); pendSide = side;
            });
            sim.Events.Subscribe<PossessionChanged>(e => { if (e.PlayerId >= 0) End(sim.Players[e.PlayerId].Side == pendSide); });
            sim.Events.Subscribe<BallOutOfPlay>(e => End(false));
            sim.Events.Subscribe<FoulCommitted>(e => End(false));
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime) sim.Step(empty);
            for (int b = 0; b < 5; b++)
                TestContext.WriteLine($"predicted {b * 0.2:0.0}-{b * 0.2 + 0.2:0.0}: own third {ok[b, 0]}/{n[b, 0]}, middle {ok[b, 1]}/{n[b, 1]}, final third {ok[b, 2]}/{n[b, 2]}");
        }

        [Test, Explicit("diagnostics")]
        public void IdleByDuty()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            var sim = new MatchSimulation(cfg, 5); sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            var idle = new int[22]; var byDuty = new int[16];
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime)
            {
                sim.Step(empty);
                if (sim.RestartPending) { Array.Clear(idle, 0, 22); continue; }
                for (int i = 0; i < 22; i++)
                {
                    if (sim.SentOff(i) || sim.Players[i].Vel.Flat.Length >= 0.3f) { idle[i] = 0; continue; }
                    if (++idle[i] == 181)
                    {
                        byDuty[(int)brain.DutyOf(i)]++;
                        TestContext.WriteLine($"t={sim.Tick / 60f:0.0}s player {i} duty {brain.DutyOf(i)} keeperHolding {sim.KeeperHolding} possessor {sim.Possessor} ball {sim.Ball.Pos.X:0.0},{sim.Ball.Pos.Z:0.0} pos {sim.Players[i].Pos.X:0.0},{sim.Players[i].Pos.Z:0.0} passRecv {sim.PassReceiver}");
                    }
                }
            }
        }

        [Test, Explicit("diagnostics")]
        public void CornerOrigins()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 1200;
            var sim = new MatchSimulation(cfg, 6); sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            int shown = 0; string lastTouchKind = "";
            sim.Events.Subscribe<BallTouched>(e => lastTouchKind = $"touch by {e.PlayerId} ({brain.DutyOf(e.PlayerId)}) part {e.Part} at {e.Position.X:0.0},{e.Position.Z:0.0} out {e.OutVelocity.X:0.0},{e.OutVelocity.Z:0.0} tick {e.Tick}");
            sim.Events.Subscribe<BallOutOfPlay>(e => { if (e.Restart == Restart.CornerKick && shown++ < 10) TestContext.WriteLine($"corner at tick {e.Tick}: last {lastTouchKind}"); });
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime) sim.Step(empty);
            TestContext.WriteLine($"corners {sim.Events.Journal.OfType<BallOutOfPlay>().Count(x => x.Restart == Restart.CornerKick)}");
        }

        [Test, Explicit("diagnostics")]
        public void PossessionStructure()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            var sim = new MatchSimulation(cfg, 7); sim.Unbind(0);
            int team = -1, changes = 0, inPlay = 0, byTackle = 0, byInterception = 0, byLoose = 0, byShot = 0, byOut = 0, byFoul = 0;
            int lastPassTick = -999, lastTackleTick = -999, lastShotTick = -999;
            sim.Events.Subscribe<PassAttempted>(e => lastPassTick = e.Tick);
            sim.Events.Subscribe<TackleAttempted>(e => { if (e.WonBall) lastTackleTick = e.Tick; });
            sim.Events.Subscribe<ShotTaken>(e => lastShotTick = e.Tick);
            sim.Events.Subscribe<PossessionChanged>(e =>
            {
                if (e.PlayerId < 0) return;
                int t = (int)sim.Players[e.PlayerId].Side;
                if (t == team) return;
                if (team >= 0)
                {
                    changes++;
                    if (sim.Tick - lastShotTick < 240) byShot++;
                    else if (sim.Tick - lastTackleTick < 60) byTackle++;
                    else if (sim.Tick - lastPassTick < 240) byInterception++;
                    else byLoose++;
                }
                team = t;
            });
            var empty = new InputFrame(); bool pend = false; int restarts = 0;
            while (sim.Period != Period.FullTime)
            {
                sim.Step(empty);
                if (!sim.RestartPending) inPlay++;
                if (sim.RestartPending && !pend) restarts++;
                pend = sim.RestartPending;
            }
            TestContext.WriteLine($"ball in play {inPlay / 3600.0:0.0} min of 90; restarts {restarts}; possession changes in play {changes} (after a shot {byShot}, tackle {byTackle}, after a pass {byInterception}, other/loose {byLoose})");
            TestContext.WriteLine($"passes {sim.Events.Count<PassAttempted>()}, shots {sim.Events.Count<ShotTaken>()}, tackles {sim.Events.Count<TackleAttempted>()}");
        }

        [Test, Explicit("diagnostics")]
        public void KickOffTrace()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            var sim = new MatchSimulation(cfg, 1); sim.Unbind(0);
            var empty = new InputFrame();
            for (int t = 0; t < 2400; t++)
            {
                sim.Step(empty);
                if (t % 300 == 0 || t == 1801 || t == 1805)
                {
                    int taker = -1; float bd = 99;
                    for (int i = 0; i < 11; i++) { float d = (sim.Players[i].Pos - sim.LastRestart.Spot).Flat.Length; if (d < bd) { bd = d; taker = i; } }
                    TestContext.WriteLine($"t={t} pending {sim.RestartPending} type {sim.LastRestart.Type} nearest home {taker} at {bd:0.00} m canStrike {sim.CanStrike(taker)} ball {sim.Ball.Pos.X:0.00},{sim.Ball.Pos.Z:0.00}");
                }
            }
        }

        [Test, Explicit("diagnostics")]
        public void OwnThirdTurnovers()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            var sim = new MatchSimulation(cfg, 7); sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            int team = -1; var kinds = new int[8]; int keeperDist = 0, total = 0, restartLoss = 0;
            int lastPasser = -1, lastPassTick = -999; bool lastPassFromRestart = false; bool pendBefore = false; int restartTakenTick = -999;
            sim.Events.Subscribe<PassAttempted>(e => { lastPasser = e.PasserId; lastPassTick = e.Tick; lastPassFromRestart = e.Tick - restartTakenTick < 3; });
            sim.Events.Subscribe<PossessionChanged>(e =>
            {
                if (e.PlayerId < 0) return;
                int t = (int)sim.Players[e.PlayerId].Side;
                if (team >= 0 && t != team)
                {
                    var p = sim.Players[e.PlayerId]; float x = p.Pos.X * sim.AttackSign((TeamSide)t);
                    if (x > 17.5f)
                    {
                        total++;
                        var lc = brain.LastChoice[team];
                        kinds[(int)lc.Kind]++;
                        if (lastPasser >= 0 && sim.IsKeeper(lastPasser) && sim.Tick - lastPassTick < 240) keeperDist++;
                        if (lastPassFromRestart && sim.Tick - lastPassTick < 240) restartLoss++;
                    }
                }
                team = t;
            });
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime)
            {
                sim.Step(empty);
                if (pendBefore && !sim.RestartPending) restartTakenTick = sim.Tick;
                pendBefore = sim.RestartPending;
            }
            TestContext.WriteLine($"ball won in the final third {total}: last choice of the losing team Shot {kinds[1]} Pass {kinds[2]} Through {kinds[3]} Lob {kinds[4]} Dribble {kinds[5]} Clear {kinds[6]} None {kinds[0]}; after keeper distribution {keeperDist}; after a restart pass {restartLoss}");
        }

        [Test, Explicit("diagnostics")]
        public void ShotContext()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            var sim = new MatchSimulation(cfg, 8); sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            var near = new System.Collections.Generic.List<double>(); var between = new System.Collections.Generic.List<double>(); var xgs = new System.Collections.Generic.List<double>();
            var dutyCount = new int[16]; int fromDribble = 0; var gx = new System.Collections.Generic.List<double>();
            sim.Events.Subscribe<ShotTaken>(e =>
            {
                var side = sim.Players[e.ShooterId].Side; int sg = sim.AttackSign(side);
                var o = e.Origin; float nd = 99; int bt = 0;
                for (int j = 0; j < 22; j++)
                {
                    if (sim.Players[j].Side == side || sim.SentOff(j) || sim.IsKeeper(j)) continue;
                    var q = sim.Players[j].Pos; nd = Math.Min(nd, (q - o).Flat.Length);
                    if (q.X * sg > o.X * sg && Math.Abs(q.Z - o.Z * (1 - (q.X * sg - o.X * sg) / Math.Max(1, sim.HalfLength - o.X * sg))) < 3f) bt++;
                    if (brain.DutyOf(j) < (Duty)16) dutyCount[(int)brain.DutyOf(j)] += (q - o).Flat.Length < 5 ? 1 : 0;
                }
                near.Add(nd); between.Add(bt); xgs.Add(PitchValue.XG(o.X * sg, o.Z, sim.HalfLength, 3.66f));
                gx.Add(sim.HalfLength - o.X * sg);
            });
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime) sim.Step(empty);
            TestContext.WriteLine($"shots {near.Count}, goals {sim.HomeGoals + sim.AwayGoals}: median nearest defender {AiHarness.Median(near):0.0} m, defenders in the lane {AiHarness.Median(between):0}, median xG {AiHarness.Median(xgs):0.00}, median distance {AiHarness.Median(gx):0.0} m");
            TestContext.WriteLine($"defenders within 5 m of the shooter by duty: Shape {dutyCount[0]} Presser {dutyCount[4]} Cover {dutyCount[5]} Marker {dutyCount[6]} Chaser {dutyCount[3]}");
        }

        [Test, Explicit("diagnostics")]
        public void PassKindsAndMismatch()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            var sim = new MatchSimulation(cfg, 9); sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            var n = new int[8]; var ok = new int[8]; int mismatch = 0, total = 0; int pk = -1; TeamSide ps = TeamSide.Home;
            void End(bool c) { if (pk < 0) return; n[pk]++; if (c) ok[pk]++; pk = -1; }
            sim.Events.Subscribe<PassAttempted>(e =>
            {
                End(false);
                var side = sim.Players[e.PasserId].Side; var lc = brain.LastChoice[(int)side];
                pk = (int)lc.Kind; ps = side; total++;
                if (lc.Receiver >= 0 && lc.Receiver != e.IntendedReceiverId) mismatch++;
            });
            sim.Events.Subscribe<PossessionChanged>(e => { if (e.PlayerId >= 0) End(sim.Players[e.PlayerId].Side == ps); });
            sim.Events.Subscribe<BallOutOfPlay>(e => End(false));
            sim.Events.Subscribe<FoulCommitted>(e => End(false));
            sim.Events.Subscribe<OffsideCalled>(e => End(false));
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime) sim.Step(empty);
            string[] names = { "None", "Shot", "Pass", "Through", "Lob", "Dribble", "Clear" };
            for (int k = 0; k < 7; k++) if (n[k] > 0) TestContext.WriteLine($"{names[k]}: {ok[k]}/{n[k]} = {ok[k] / (double)n[k]:0.00}");
            TestContext.WriteLine($"receiver mismatch {mismatch}/{total}");
        }

        [Test, Explicit("diagnostics")]
        public void GoalAnatomy()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            int shown = 0;
            for (ulong seed = 10; seed < 13; seed++)
            {
                var sim = new MatchSimulation(cfg, seed); sim.Unbind(0);
                Vec3 shotOrigin = default, keeperAtShot = default; int shotTick = -999; float shotSpeed = 0; bool inArea = false; int shooter = -1;
                sim.Events.Subscribe<ShotTaken>(e =>
                {
                    var side = sim.Players[e.ShooterId].Side; int k = sim.Keeper(side == TeamSide.Home ? TeamSide.Away : TeamSide.Home);
                    shotOrigin = e.Origin; keeperAtShot = sim.Players[k].Pos; shotTick = e.Tick; shotSpeed = e.Velocity.Length; shooter = e.ShooterId;
                    inArea = sim.InOwnPenaltyArea(keeperAtShot, sim.Players[k].Side);
                });
                sim.Events.Subscribe<GoalScored>(e =>
                {
                    int k = sim.Keeper(e.Side == TeamSide.Home ? TeamSide.Away : TeamSide.Home);
                    var kp = sim.Players[k].Pos;
                    if (shown++ < 14)
                        TestContext.WriteLine($"goal t={e.Tick} scorer {e.ScorerId} shooter {shooter} {(e.Tick - shotTick) / 60f:0.0}s after shot from {shotOrigin.X:0.0},{shotOrigin.Z:0.0} at {shotSpeed:0.0} m/s; keeper at shot {keeperAtShot.X:0.0},{keeperAtShot.Z:0.0} inArea {inArea}; keeper now {kp.X:0.0},{kp.Z:0.0}; ball crossed z {sim.Ball.Pos.Z:0.0} y {sim.Ball.Pos.Y:0.0}; reach {sim.KeeperReach(k):0.0}");
                });
                var empty = new InputFrame();
                while (sim.Period != Period.FullTime) sim.Step(empty);
            }
        }

        [Test, Explicit("diagnostics")]
        public void GoalLastTouch()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            int own = 0, total = 0, afterShot = 0; var cats = new System.Collections.Generic.Dictionary<string, int>();
            for (ulong seed = 10; seed < 14; seed++)
            {
                var sim = new MatchSimulation(cfg, seed); sim.Unbind(0);
                var brain = (FootballBrain)sim.Brain;
                string last = ""; int lastShot = -999; int lastPassTick = -999, lastPasser = -1;
                sim.Events.Subscribe<ShotTaken>(e => lastShot = e.Tick);
                sim.Events.Subscribe<PassAttempted>(e => { lastPassTick = e.Tick; lastPasser = e.PasserId; });
                sim.Events.Subscribe<BallTouched>(e => last = $"{e.Part}/{brain.DutyOf(e.PlayerId)}/{(sim.IsKeeper(e.PlayerId) ? "GK" : "out")}");
                sim.Events.Subscribe<GoalScored>(e =>
                {
                    total++; if (e.OwnGoal) own++;
                    if (e.Tick - lastShot < 180) { afterShot++; return; }
                    string k = (e.OwnGoal ? "own " : "") + last + (e.Tick - lastPassTick < 180 ? (sim.IsKeeper(lastPasser) ? " after keeper pass" : " after pass") : "");
                    cats[k] = cats.TryGetValue(k, out int v) ? v + 1 : 1;
                });
                var empty = new InputFrame();
                while (sim.Period != Period.FullTime) sim.Step(empty);
            }
            TestContext.WriteLine($"goals {total}: within 3 s of a shot {afterShot}, own goals {own}");
            foreach (var kv in cats.OrderByDescending(x => x.Value)) TestContext.WriteLine($"  {kv.Value} × {kv.Key}");
        }

        [Test, Explicit("diagnostics")]
        public void OwnGoalTouches()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            for (ulong seed = 10; seed < 14; seed++)
            {
                var sim = new MatchSimulation(cfg, seed); sim.Unbind(0);
                var brain = (FootballBrain)sim.Brain;
                string last = "";
                sim.Events.Subscribe<BallTouched>(e =>
                {
                    var p = sim.Players[e.PlayerId]; int sg = sim.AttackSign(p.Side);
                    last = $"t={e.Tick} p{e.PlayerId} {brain.DutyOf(e.PlayerId)} at x={p.Pos.X * sg:0.0} z={p.Pos.Z:0.0} vel=({p.Vel.X * sg:0.0},{p.Vel.Z:0.0}) out=({e.OutVelocity.X * sg:0.0},{e.OutVelocity.Z:0.0}) canStrike {sim.CanStrike(e.PlayerId)} oppNear {OppNear(sim, e.PlayerId):0.0}";
                });
                sim.Events.Subscribe<GoalScored>(e => { if (e.OwnGoal) TestContext.WriteLine($"own goal t={e.Tick}: last touch {last}"); });
                var empty = new InputFrame();
                while (sim.Period != Period.FullTime) sim.Step(empty);
            }
        }

        static float OppNear(MatchSimulation s, int i)
        {
            float m = 99;
            for (int j = 0; j < 22; j++) if (s.Players[j].Side != s.Players[i].Side) m = Math.Min(m, (s.Players[j].Pos - s.Players[i].Pos).Flat.Length);
            return m;
        }

        [Test, Explicit("diagnostics")]
        public void OwnGoalTrace()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            int shown = 0;
            for (ulong seed = 10; seed < 14 && shown < 2; seed++) {
            var sim = new MatchSimulation(cfg, seed); sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            var log = new System.Collections.Generic.List<(int, string)>();
            void L(string m) { log.Add((sim.Tick, m)); if (log.Count > 4000) log.RemoveRange(0, 1000); }
            sim.Events.Subscribe<PassAttempted>(e => L($"  pass by {e.PasserId} to {e.IntendedReceiverId} kind {brain.LastChoice[(int)sim.Players[e.PasserId].Side].Kind} dir ({sim.Ball.Vel.X:0.0},{sim.Ball.Vel.Z:0.0})"));
            sim.Events.Subscribe<BallTouched>(e => L($"  touch by {e.PlayerId} {e.Part} duty {brain.DutyOf(e.PlayerId)} out ({e.OutVelocity.X:0.0},{e.OutVelocity.Z:0.0})"));
            sim.Events.Subscribe<GoalScored>(e =>
            {
                if (!e.OwnGoal || shown++ >= 2) return;
                TestContext.WriteLine($"OWN GOAL t={e.Tick} side {e.Side}");
                foreach (var (t, m) in log) if (t > e.Tick - 300) TestContext.WriteLine($"t={t} {m}");
            });
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime)
            {
                sim.Step(empty);
                if (sim.Tick % 20 == 0)
                {
                    int kh = sim.Keeper(TeamSide.Home), ka = sim.Keeper(TeamSide.Away);
                    L($"ball ({sim.Ball.Pos.X:0.0},{sim.Ball.Pos.Z:0.0},{sim.Ball.Pos.Y:0.0}) v ({sim.Ball.Vel.X:0.0},{sim.Ball.Vel.Z:0.0}) GK-H ({sim.Players[kh].Pos.X:0.0},{sim.Players[kh].Pos.Z:0.0}) GK-A ({sim.Players[ka].Pos.X:0.0},{sim.Players[ka].Pos.Z:0.0}) dutyA {brain.DutyOf(ka)} dutyH {brain.DutyOf(kh)} poss {sim.Possessor} recv {sim.PassReceiver}");
                }
            }
            }
        }

        [Test, Explicit("diagnostics")]
        public void GroundPassFailures()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            var sim = new MatchSimulation(cfg, 9); sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            bool active = false; int passer = -1, recv = -1, t0 = 0; Vec3 from = default, to = default; float pEst = 0;
            int ok = 0, opp = 0, outp = 0, other = 0, oppEarly = 0, oppLate = 0, recvFar = 0, mateOther = 0;
            var estFail = new System.Collections.Generic.List<double>(); var estOk = new System.Collections.Generic.List<double>();
            var times = new System.Collections.Generic.List<double>(); var spd = new System.Collections.Generic.List<double>();
            int lowN = 0, lowRestart = 0, lowPressed = 0, restartTick = -99; var lowType = new int[12]; bool pend = false; var lowX = new System.Collections.Generic.List<double>();
            sim.Events.Subscribe<PassAttempted>(e =>
            {
                var lc = brain.LastChoice[(int)sim.Players[e.PasserId].Side];
                active = lc.Kind == ActionKind.Pass; if (!active) return;
                passer = e.PasserId; recv = lc.Receiver; t0 = e.Tick; from = sim.Ball.Pos.Flat; to = lc.Target; pEst = lc.P;
                if (lc.P < 0.5f) { lowN++; if (pend) { lowRestart++; lowType[(int)sim.LastRestart.Type]++; } if (OppNear(sim, passer) < 2.5f) lowPressed++; lowX.Add(sim.Players[passer].Pos.X * sim.AttackSign(sim.Players[passer].Side)); }
                spd.Add(sim.Ball.Vel.Flat.Length);
            });
            sim.Events.Subscribe<PossessionChanged>(e =>
            {
                if (!active || e.PlayerId < 0 || e.PlayerId == passer) return;
                active = false;
                var side = sim.Players[passer].Side;
                if (sim.Players[e.PlayerId].Side == side) { if (e.PlayerId == recv) ok++; else mateOther++; estOk.Add(pEst); times.Add((e.Tick - t0) / 60.0); return; }
                opp++; estFail.Add(pEst);
                Vec3 path = to - from; float len = Math.Max(path.Length, 1f);
                Vec3 at = sim.Ball.Pos.Flat - from;
                float f = (at.X * path.X + at.Z * path.Z) / (len * len);
                if (f < 0.6f) oppEarly++; else oppLate++;
                if (recv >= 0 && (sim.Players[recv].Pos - sim.Ball.Pos).Flat.Length > 3f) recvFar++;
            });
            sim.Events.Subscribe<BallOutOfPlay>(e => { if (active) { outp++; active = false; estFail.Add(pEst); } });
            sim.Events.Subscribe<FoulCommitted>(e => { if (active) { other++; active = false; } });
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime) { sim.Step(empty); if (pend && !sim.RestartPending) restartTick = sim.Tick; pend = sim.RestartPending; }
            TestContext.WriteLine($"passes estimated < 0.5: {lowN}, just after a restart {lowRestart}, opponent within 2.5 m {lowPressed}, median x {AiHarness.Median(lowX):0}; by restart type {string.Join(",", lowType)}");
            TestContext.WriteLine($"ground passes: to receiver {ok}, other mate {mateOther}, opponent {opp} (before 60% of path {oppEarly}, later {oppLate}; receiver >3 m from ball {recvFar}), out {outp}, foul {other}");
            TestContext.WriteLine($"median estimate: completed {AiHarness.Median(estOk):0.00}, failed {AiHarness.Median(estFail):0.00}; median time to receive {AiHarness.Median(times):0.00}s; launch speed {AiHarness.Median(spd):0.0}");
        }

        [Test, Explicit("diagnostics")]
        public void LongestStall()
        {
            var cfg = TestUtil.LoadConfig();
            var sim = new MatchSimulation(cfg, 3, "dry"); sim.Unbind(0);
            int lastTouch = 0, best = 0, bestStart = 0;
            sim.Events.Subscribe<BallTouched>(e => lastTouch = e.Tick);
            var log = new System.Collections.Generic.List<string>();
            var empty = new InputFrame();
            while (sim.Period != Period.FullTime)
            {
                sim.Step(empty);
                if (sim.KeeperHolding >= 0) lastTouch = sim.Tick;
                if (sim.Tick - lastTouch > best) { best = sim.Tick - lastTouch; bestStart = lastTouch; }
            }
            TestContext.WriteLine($"longest {best / 60f:0.0}s from t={bestStart}");
            var sim2 = new MatchSimulation(cfg, 3, "dry"); sim2.Unbind(0);
            var brain = (FootballBrain)sim2.Brain;
            sim2.Events.Subscribe<BallOutOfPlay>(e => { if (e.Tick >= bestStart - 5 && e.Tick <= bestStart + best) TestContext.WriteLine($"  out t={e.Tick} {e.Restart}"); });
            sim2.Events.Subscribe<FoulCommitted>(e => { if (e.Tick >= bestStart - 5 && e.Tick <= bestStart + best) TestContext.WriteLine($"  foul t={e.Tick}"); });
            sim2.Events.Subscribe<GoalScored>(e => { if (e.Tick >= bestStart - 5 && e.Tick <= bestStart + best) TestContext.WriteLine($"  goal t={e.Tick}"); });
            while (sim2.Tick < bestStart + best + 2)
            {
                sim2.Step(empty);
                if (sim2.Tick >= bestStart && (sim2.Tick - bestStart) % 60 == 0)
                {
                    var r = sim2.LastRestart; int tk = -1; float bd = 99;
                    for (int j = 0; j < 22; j++) if (sim2.Players[j].Side == r.Team) { float d = (sim2.Players[j].Pos - r.Spot).Flat.Length; if (d < bd) { bd = d; tk = j; } }
                    TestContext.WriteLine($"t={sim2.Tick} pending {sim2.RestartPending} {r.Type} {r.Team} spot ({r.Spot.X:0.0},{r.Spot.Z:0.0}) nearest {tk} at {bd:0.0} m canStrike {(tk >= 0 && sim2.CanStrike(tk))} ball ({sim2.Ball.Pos.X:0.0},{sim2.Ball.Pos.Z:0.0}) v {sim2.Ball.Vel.Length:0.0} poss {sim2.Possessor} period {sim2.Period}");
                }
            }
        }

        [Test, Explicit("diagnostics")]
        public void KeeperCatchTrace()
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), 32, "dry") { AutoSwitch = false };
            sim.Unbind(0);
            for (int i = 0; i < 22; i++) { sim.Players[i].Pos = new Vec3(i < 11 ? -75f : 75f, 0f, 45f); sim.Players[i].Vel = Vec3.Zero; }
            int k = sim.Keeper(TeamSide.Home);
            float goalX = -sim.AttackSign(TeamSide.Home) * sim.HalfLength, inward = Math.Sign(-goalX);
            sim.Players[k].Pos = new Vec3(goalX + inward * 3f, 0f, 0f);
            for (int i = 1; i < 11; i++) sim.Players[i].Pos = new Vec3(goalX + inward * (15f + 3f * i), 0f, (i % 2 == 0 ? 1 : -1) * (5f + i));
            sim.Ball.Place(new Vec3(goalX + inward * 3.5f, 1.2f, 0f));
            sim.Events.Subscribe<PassAttempted>(e => TestContext.WriteLine($"  pass t={e.Tick} by {e.PasserId}"));
            sim.Events.Subscribe<BallTouched>(e => TestContext.WriteLine($"  touch t={e.Tick} by {e.PlayerId} {e.Part}"));
            sim.Events.Subscribe<BallOutOfPlay>(e => TestContext.WriteLine($"  out t={e.Tick} {e.Restart}"));
            for (int t = 0; t < 40; t++)
            {
                sim.Step(new InputFrame());
                TestContext.WriteLine($"t={sim.Tick} hold {sim.KeeperHolding} poss {sim.Possessor} pending {sim.RestartPending} {sim.LastRestart.Type} ball ({sim.Ball.Pos.X:0.00},{sim.Ball.Pos.Y:0.00},{sim.Ball.Pos.Z:0.00}) v {sim.Ball.Vel.Length:0.0} period {sim.Period}");
            }
        }

        [Test, Explicit("diagnostics")]
        public void KeeperIdleTrace()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 2700;
            var sim = new MatchSimulation(cfg, 2); sim.Unbind(0);
            var brain = (FootballBrain)sim.Brain;
            var empty = new InputFrame(); var slowS = new int[2]; int shown = 0;
            sim.Events.Subscribe<PassAttempted>(e => { if (e.Tick > 172100 && e.Tick < 172320) TestContext.WriteLine($"  pass t={e.Tick} by {e.PasserId} to {e.IntendedReceiverId} target ({e.Target.X:0.0},{e.Target.Z:0.0}) ballv {sim.Ball.Vel.X:0.0},{sim.Ball.Vel.Y:0.0},{sim.Ball.Vel.Z:0.0} choice {brain.LastChoice[1].Kind} r {brain.LastChoice[1].Receiver}"); });
            sim.Events.Subscribe<BallTouched>(e => { if (e.Tick > 172100 && e.Tick < 172320) TestContext.WriteLine($"  touch t={e.Tick} by {e.PlayerId} {e.Part}"); });
            while (sim.Period != Period.FullTime && shown < 12)
            {
                sim.Step(empty);
                for (int side = 0; side < 2; side++)
                {
                    int k = sim.Keeper((TeamSide)side);
                    if (sim.RestartPending || sim.Players[k].Vel.Length >= 0.3f) { slowS[side] = 0; continue; }
                    int slow = ++slowS[side];
                    if (slow > 200 && slow % 60 == 0 && shown++ < 12)
                        TestContext.WriteLine($"t={sim.Tick} keeper {k} slow {slow / 60f:0.0}s hold {sim.KeeperHolding} poss {sim.Possessor} duty {brain.DutyOf(k)} canStrike {sim.CanStrike(k)} holdTicks {sim.HoldTicks} pos ({sim.Players[k].Pos.X:0.0},{sim.Players[k].Pos.Z:0.0}) ball ({sim.Ball.Pos.X:0.0},{sim.Ball.Pos.Y:0.0},{sim.Ball.Pos.Z:0.0}) v {sim.Ball.Vel.Length:0.0}");
                }
            }
        }
    }
}
