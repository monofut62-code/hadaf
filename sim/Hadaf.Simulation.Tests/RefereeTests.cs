using System;
using System.Linq;
using Hadaf.Sim.Data;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M3 P2–P3: Law 12 fouls and misconduct (severity, cautions, sending-off, DOGSO and SPA), Law 5 advantage,
    /// and the referee's position, line of sight and strictness.
    public class RefereeTests
    {
        const int Tackler = 5, Dribbler = 15, AwayMate = 16;

        static MatchSimulation Pitch(float strictness = 1f, float sight = 1f, ulong seed = 21)
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), seed) { AutoSwitch = false, AiEnabled = false, RefereeStrictness = strictness, RefereeSightOverride = sight };
            for (int i = 0; i < 22; i++) { sim.Players[i].Pos = new Vec3(i < 11 ? -75f : 75f, 0f, 45f); sim.Players[i].Vel = Vec3.Zero; }
            sim.Ball.Place(new Vec3(0f, sim.Ball.Radius, 20f));
            sim.Step(new InputFrame());
            return sim;
        }

        /// The Away dribbler at <paramref name="at"/> facing <paramref name="heading"/>, ball 0.45 m ahead, in possession.
        static void Dribbling(MatchSimulation sim, Vec3 at, float heading = 0f)
        {
            sim.Players[Dribbler].Pos = at; sim.Players[Dribbler].Heading = heading;
            var f = MatchSimulation.Dir(heading);
            sim.Ball.Place(at + f * 0.45f + new Vec3(0f, sim.Ball.Radius, 0f));
            sim.SetControl(1, Dribbler);
            sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(1, f.X * 0.2f, f.Z * 0.2f) } });
            Assert.AreEqual(Dribbler, sim.Possessor, "setup: dribbler in possession");
        }

        /// A standing tackle at speed from directly behind the dribbler (a reckless foul).
        static void TackleFromBehind(MatchSimulation sim)
        {
            var d = sim.Players[Dribbler];
            var f = MatchSimulation.Dir(d.Heading);
            sim.Players[Tackler].Pos = d.Pos - f * 0.7f; sim.Players[Tackler].Heading = d.Heading; sim.Players[Tackler].Vel = f * 9f;   // at speed: still over RecklessSpeed when the challenge lands
            sim.SetControl(0, Tackler);
            sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(0, f.X * 0.5f, f.Z * 0.5f, ActionButtons.Tackle), PlayerCommand.FromStick(1, 0f, 0f) } });
        }

        static FoulCommitted LastFoul(MatchSimulation sim) => sim.Events.Journal.OfType<FoulCommitted>().Last();

        // ---- Severity (Law 12.1) ----

        [Test] public void SeverityFromHowTheChallengeWasMade()
        {
            var sim = Pitch();
            sim.Players[Dribbler].Pos = new Vec3(0f, 0f, 0f); sim.Players[Dribbler].Heading = 0f;
            sim.Players[Tackler].Pos = new Vec3(-1f, 0f, 0f);                 // behind
            sim.Players[Tackler].Vel = new Vec3(4f, 0f, 0f);
            Assert.AreEqual(FoulSeverity.Careless, sim.Severity(Tackler, Dribbler, false, false), "standing, from behind, slow");
            Assert.AreEqual(FoulSeverity.Careless, sim.Severity(Tackler, Dribbler, true, false), "sliding from behind, slow");
            sim.Players[Tackler].Vel = new Vec3(MatchSimulation.RecklessSpeed + 0.1f, 0f, 0f);
            Assert.AreEqual(FoulSeverity.Reckless, sim.Severity(Tackler, Dribbler, false, false), "standing, from behind, at speed");
            Assert.AreEqual(FoulSeverity.Reckless, sim.Severity(Tackler, Dribbler, true, false), "sliding from behind, at speed");
            sim.Players[Tackler].Vel = new Vec3(8f, 0f, 0f);
            Assert.AreEqual(FoulSeverity.Excessive, sim.Severity(Tackler, Dribbler, true, false), "sliding from behind at speed");
            sim.Players[Tackler].Pos = new Vec3(1f, 0f, 0f);                  // from the front
            sim.Players[Tackler].Vel = new Vec3(-4f, 0f, 0f);
            Assert.AreEqual(FoulSeverity.Careless, sim.Severity(Tackler, Dribbler, false, true), "standing, from the front");
            Assert.AreEqual(FoulSeverity.Careless, sim.Severity(Tackler, Dribbler, true, true), "slide from the front, ball played");
            sim.Players[Tackler].Vel = new Vec3(-7f, 0f, 0f);
            Assert.AreEqual(FoulSeverity.Reckless, sim.Severity(Tackler, Dribbler, true, false), "fast slide from the front, ball missed");
        }

        // ---- Cards (Law 12.3) ----

        [Test] public void RecklessFoulIsCautionedByAStrictReferee()
        {
            var sim = Pitch(strictness: 1f);
            Dribbling(sim, new Vec3(-5f, 0f, 10f));
            TackleFromBehind(sim);
            Assert.AreEqual(CardColour.Yellow, LastFoul(sim).Card);
            Assert.AreEqual(1, sim.Yellows(Tackler));
            Assert.AreEqual(Restart.FreeKickDirect, sim.LastRestart.Type);
        }

        [Test] public void StrictnessChangesHowOftenRecklessFoulsAreCautioned()
        {
            int Yellows(float s)
            {
                int n = 0;
                for (ulong seed = 1; seed <= 40; seed++)
                {
                    var sim = Pitch(strictness: s, seed: seed);
                    Dribbling(sim, new Vec3(-5f, 0f, 10f));
                    TackleFromBehind(sim);
                    if (LastFoul(sim).Card == CardColour.Yellow) n++;
                }
                return n;
            }
            int lenient = Yellows(0f), strict = Yellows(1f);
            TestContext.WriteLine($"cautions out of 40: strictness 0 -> {lenient}, strictness 1 -> {strict}");
            Assert.AreEqual(40, strict);
            Assert.That(lenient, Is.InRange(2, 16), "about a fifth at strictness 0 (MatchSimulation.CautionBase)");
        }

        [Test] public void SecondCautionIsASendingOff()
        {
            var sim = Pitch(strictness: 1f);
            Dribbling(sim, new Vec3(-5f, 0f, 10f)); TackleFromBehind(sim);
            for (int t = 0; t < 40; t++) sim.Step(new InputFrame());
            Dribbling(sim, new Vec3(10f, 0f, -10f)); TackleFromBehind(sim);
            Assert.AreEqual(CardColour.SecondYellow, LastFoul(sim).Card);
            Assert.IsTrue(sim.SentOff(Tackler));
            Assert.AreEqual(10, sim.PlayersOnPitch(TeamSide.Home));
            Assert.That(Math.Abs(sim.Players[Tackler].Pos.Z), Is.GreaterThan(sim.HalfWidth), "left the field of play");
            Assert.AreNotEqual(Tackler, sim.ControlledBy(0), "control moved to a teammate");
        }

        [Test] public void SentOffPlayerTakesNoFurtherPart()
        {
            var sim = Pitch(strictness: 1f);
            Dribbling(sim, new Vec3(-5f, 0f, 10f)); TackleFromBehind(sim);
            for (int t = 0; t < 40; t++) sim.Step(new InputFrame());
            Dribbling(sim, new Vec3(10f, 0f, -10f)); TackleFromBehind(sim);
            var pos = sim.Players[Tackler].Pos;
            sim.AiEnabled = true;
            for (int t = 0; t < 120; t++) sim.Step(new InputFrame());
            Assert.AreEqual(pos.X, sim.Players[Tackler].Pos.X, 1e-6f, "does not move");
            Assert.AreNotEqual(Tackler, sim.LastTouchPlayer);
            for (int i = 1; i < 11; i++) if (i != Tackler) sim.Players[i].Pos = new Vec3(-10f, 0f, i * 3f - 15f);
            sim.Players[0].Pos = new Vec3(-50f, 0f, 0f);
            sim.Players[Tackler].Pos = new Vec3(-51f, 0f, -40f);              // even deep, a sent-off player is not counted
            Assert.AreEqual(10f, sim.SecondLastDefenderLine(TeamSide.Away), 1e-4f, "not counted for offside");
        }

        [Test] public void ViolentSlideFromBehindIsARedCard()
        {
            var sim = Pitch(strictness: 0f);
            Dribbling(sim, new Vec3(0f, 0f, 0f));
            sim.Players[Tackler].Pos = sim.Players[Dribbler].Pos - new Vec3(2.0f, 0f, 0f); sim.Players[Tackler].Heading = 0f;
            sim.Players[Tackler].Vel = new Vec3(8f, 0f, 0f);
            sim.SetControl(0, Tackler);
            sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(0, 1f, 0f, ActionButtons.SlideTackle | ActionButtons.Sprint), PlayerCommand.FromStick(1, 0f, 0f) } });
            for (int k = 0; k < MatchSimulation.SlideTicks && sim.Events.Count<FoulCommitted>() == 0; k++) sim.Step(new InputFrame());
            Assert.AreEqual(CardColour.Red, LastFoul(sim).Card);
            Assert.IsTrue(sim.SentOff(Tackler));
        }

        [Test] public void SendingOffTheKeeperPutsAnotherPlayerInGoal()
        {
            var sim = Pitch(strictness: 1f);
            const int keeper = 0;
            Dribbling(sim, new Vec3(-5f, 0f, 10f));
            var d = sim.Players[Dribbler];
            for (int n = 0; n < 2; n++)
            {
                if (n == 1) { for (int t = 0; t < 40; t++) sim.Step(new InputFrame()); Dribbling(sim, new Vec3(10f, 0f, -10f)); d = sim.Players[Dribbler]; }
                sim.Players[keeper].Pos = d.Pos - new Vec3(0.7f, 0f, 0f); sim.Players[keeper].Heading = 0f; sim.Players[keeper].Vel = new Vec3(9f, 0f, 0f);   // reckless speed
                sim.SetControl(0, keeper);
                sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(0, 0.5f, 0f, ActionButtons.Tackle), PlayerCommand.FromStick(1, 0f, 0f) } });
            }
            Assert.IsTrue(sim.SentOff(keeper));
            Assert.AreNotEqual(keeper, sim.Keeper(TeamSide.Home));
            Assert.IsTrue(sim.IsKeeper(sim.Keeper(TeamSide.Home)));
            Assert.AreEqual(TeamSide.Home, sim.Players[sim.Keeper(TeamSide.Home)].Side);
        }

        // ---- DOGSO and SPA (Law 12.3) ----

        [Test] public void DenyingAGoalChanceOutsideTheAreaIsARedCard()
        {
            var sim = Pitch(strictness: 0f);
            float hl = sim.HalfLength;                                       // Away attacks -X in the first half
            Dribbling(sim, new Vec3(-hl + 20f, 0f, 2f), (float)Math.PI);
            sim.Players[Dribbler].Vel = new Vec3(-5f, 0f, 0f);
            Assert.IsTrue(sim.DeniesGoalChance(Tackler, Dribbler));
            TackleFromBehind(sim);
            Assert.AreEqual(CardColour.Red, LastFoul(sim).Card);
            Assert.AreEqual(Restart.FreeKickDirect, sim.LastRestart.Type);
        }

        [Test] public void DenyingAGoalChanceInsideTheAreaIsAPenaltyAndACaution()
        {
            var sim = Pitch(strictness: 0f);
            float hl = sim.HalfLength;
            Dribbling(sim, new Vec3(-hl + 10f, 0f, 2f), (float)Math.PI);
            sim.Players[Dribbler].Vel = new Vec3(-5f, 0f, 0f);
            TackleFromBehind(sim);
            Assert.AreEqual(Restart.Penalty, sim.LastRestart.Type);
            Assert.AreEqual(CardColour.Yellow, LastFoul(sim).Card, "attempt to play the ball in the area: caution (Law 12.3)");
        }

        [Test] public void NoGoalChanceWhenADefenderIsGoalside()
        {
            var sim = Pitch();
            float hl = sim.HalfLength;
            Dribbling(sim, new Vec3(-hl + 20f, 0f, 2f), (float)Math.PI);
            sim.Players[3].Pos = new Vec3(-hl + 8f, 0f, 4f);                  // a covering defender
            Assert.IsFalse(sim.DeniesGoalChance(Tackler, Dribbler));
            sim.Players[3].Pos = new Vec3(-hl + 8f, 0f, 25f);                 // far wide: not covering
            Assert.IsTrue(sim.DeniesGoalChance(Tackler, Dribbler));
            sim.Players[Dribbler].Pos = new Vec3(-hl + 35f, 0f, 2f);          // too far from goal
            sim.Ball.Place(sim.Players[Dribbler].Pos + new Vec3(-0.45f, sim.Ball.Radius, 0f));
            Assert.IsFalse(sim.DeniesGoalChance(Tackler, Dribbler));
        }

        [Test] public void StoppingAPromisingAttack()
        {
            var sim = Pitch();
            for (int i = 1; i < 11; i++) sim.Players[i].Pos = new Vec3(40f, 0f, i * 3f - 15f);   // Home outfield behind the attack
            sim.Players[0].Pos = new Vec3(-50f, 0f, 0f);
            Dribbling(sim, new Vec3(-10f, 0f, 0f), (float)Math.PI);
            sim.Players[Dribbler].Vel = new Vec3(-5f, 0f, 0f);
            Assert.IsTrue(sim.StopsPromisingAttack(Tackler, Dribbler), "in the opponents' half, moving forward, only the keeper ahead");
            for (int i = 1; i <= 3; i++) sim.Players[i].Pos = new Vec3(-20f - i, 0f, i * 3f);
            Assert.IsFalse(sim.StopsPromisingAttack(Tackler, Dribbler), "three defenders ahead");
        }

        // ---- Advantage (Law 5.3) ----

        static MatchSimulation AdvantageFoul()
        {
            var sim = Pitch(strictness: 0f, sight: 1f, seed: 3);
            Dribbling(sim, new Vec3(-5f, 0f, 10f));
            sim.Players[AwayMate].Pos = sim.Ball.Pos.Flat + new Vec3(1.2f, 0f, 0.5f);   // a teammate right by the ball
            TackleFromBehind(sim);
            return sim;
        }

        [Test] public void AdvantageIsPlayedWhenTheFouledTeamKeepsTheBall()
        {
            var sim = AdvantageFoul();
            Assert.AreEqual(1, sim.Events.Count<FoulCommitted>(), "the foul is recorded");
            Assert.AreEqual(1, sim.Events.Count<AdvantagePlayed>());
            Assert.IsTrue(sim.AdvantageActive);
            Assert.AreEqual(Restart.KickOff, sim.LastRestart.Type, "play goes on");
            Assert.IsFalse(sim.RestartPending);
        }

        [Test] public void AdvantageStandsAtTheEndOfTheWindow()
        {
            var sim = AdvantageFoul();
            sim.Players[Tackler].Pos = new Vec3(-30f, 0f, -20f);              // the offender is out of the play
            for (int t = 0; t <= sim.AdvantageWindowTicks + 2; t++) sim.Step(new InputFrame());
            var end = sim.Events.Journal.OfType<AdvantageEnded>().Single();
            Assert.IsTrue(end.Upheld);
            Assert.IsFalse(sim.AdvantageActive);
            Assert.AreEqual(Restart.KickOff, sim.LastRestart.Type, "no free kick");
        }

        [Test] public void AdvantageIsCalledBackWhenTheBallIsLostQuickly()
        {
            var sim = AdvantageFoul();
            var spot = LastFoul(sim).Position;
            sim.Players[AwayMate].Pos = new Vec3(40f, 0f, -30f);
            const int thief = 6;
            // A heavy touch: the ball runs out of the dribbler's control and an opponent picks it up (a controlled
            // ball can only be won with a tackle).
            sim.Ball.Place(sim.Ball.Pos + new Vec3(3f, 0f, 0f));
            sim.Players[thief].Pos = sim.Ball.Pos.Flat + new Vec3(0.3f, 0f, 0f);
            for (int t = 0; t < 10 && !sim.RestartPending; t++) sim.Step(new InputFrame());
            var end = sim.Events.Journal.OfType<AdvantageEnded>().Single();
            Assert.IsFalse(end.Upheld);
            Assert.AreEqual(Restart.FreeKickDirect, sim.LastRestart.Type);
            Assert.AreEqual(TeamSide.Away, sim.LastRestart.Team);
            Assert.AreEqual(spot.X, sim.LastRestart.Spot.X, 1e-3f, "at the place of the original foul");
        }

        [Test] public void AdvantageIsCalledBackWhenTheBallGoesOutToTheOpponents()
        {
            var sim = AdvantageFoul();
            var spot = LastFoul(sim).Position;
            sim.Players[Tackler].Pos = new Vec3(-30f, 0f, -20f);
            sim.Players[AwayMate].Pos = new Vec3(40f, 0f, -30f);
            sim.Ball.Place(new Vec3(spot.X, sim.Ball.Radius, sim.HalfWidth + 1f));   // the dribbler's last touch takes it out
            sim.Step(new InputFrame());
            Assert.AreEqual(Restart.FreeKickDirect, sim.LastRestart.Type, "the foul, not the throw-in");
            Assert.AreEqual(TeamSide.Away, sim.LastRestart.Team);
        }

        [Test] public void NoAdvantageWithoutATeammateNearTheBall()
        {
            var sim = Pitch(strictness: 0f);
            Dribbling(sim, new Vec3(-5f, 0f, 10f));
            TackleFromBehind(sim);
            Assert.AreEqual(0, sim.Events.Count<AdvantagePlayed>());
            Assert.AreEqual(Restart.FreeKickDirect, sim.LastRestart.Type);
        }

        [Test] public void NoAdvantageForAPenalty()
        {
            var sim = Pitch(strictness: 0f);
            float hl = sim.HalfLength;
            Dribbling(sim, new Vec3(-hl + 10f, 0f, 12f));
            sim.Players[AwayMate].Pos = sim.Ball.Pos.Flat + new Vec3(1.2f, 0f, 0.5f);
            TackleFromBehind(sim);
            Assert.AreEqual(0, sim.Events.Count<AdvantagePlayed>());
            Assert.AreEqual(Restart.Penalty, sim.LastRestart.Type);
        }

        // ---- Referee position and line of sight (P3) ----

        [Test] public void RefereeFollowsTheBallAlongTheDiagonal()
        {
            var sim = Pitch();
            sim.Ball.Place(new Vec3(30f, sim.Ball.Radius, 20f));
            var t = sim.RefereeTarget();
            float hl = sim.HalfLength, hw = sim.HalfWidth;
            Assert.AreEqual(t.Z / t.X, hw / hl, 1e-3f, "on the diagonal");
            Assert.That((t - sim.Ball.Pos.Flat).Length, Is.GreaterThanOrEqualTo(MatchSimulation.RefereeBallDistance - 0.01f), "keeps its distance");
            Assert.That((t - sim.Ball.Pos.Flat).Length, Is.LessThan(25f), "stays close to play");
        }

        [Test] public void RefereeMovesAtARunningSpeed()
        {
            var sim = Pitch();
            sim.PlaceReferee(new Vec3(0f, 0f, 0f));
            sim.Ball.Place(new Vec3(40f, sim.Ball.Radius, 25f));
            sim.Step(new InputFrame());
            float step = sim.RefereePos.Length;
            Assert.That(step, Is.LessThanOrEqualTo(MatchSimulation.RefereeSpeed / 60f + 1e-4f));
            Assert.That(step, Is.GreaterThan(0f));
        }

        [Test] public void LineOfSightAndDistanceChangeWhatTheRefereeSees()
        {
            var sim = Pitch(sight: -1f);
            var at = new Vec3(10f, 0f, 0f);
            sim.PlaceReferee(new Vec3(0f, 0f, 0f));
            float clear = sim.RefereeSeeChance(at, Tackler, Dribbler);
            Assert.AreEqual(MatchSimulation.RefereeBaseSight, clear, 1e-4f);
            sim.Players[3].Pos = new Vec3(5f, 0f, 0.2f);                       // a player between
            Assert.IsTrue(sim.RefereeViewBlocked(at, Tackler, Dribbler));
            Assert.AreEqual(clear * MatchSimulation.RefereeOccludedFactor, sim.RefereeSeeChance(at, Tackler, Dribbler), 1e-4f);
            sim.Players[3].Pos = new Vec3(-75f, 0f, 45f);
            sim.PlaceReferee(new Vec3(-40f, 0f, -30f));                        // far away
            Assert.That(sim.RefereeSeeChance(at, Tackler, Dribbler), Is.LessThan(clear));
        }

        [Test] public void AnUnseenFoulIsNotPunished()
        {
            var sim = Pitch(sight: 0f);
            Dribbling(sim, new Vec3(-5f, 0f, 10f));
            TackleFromBehind(sim);
            Assert.AreEqual(0, sim.Events.Count<FoulCommitted>());
            Assert.AreEqual(1, sim.MissedFouls);
            Assert.IsFalse(sim.RestartPending, "play goes on");
            Assert.AreEqual(0, sim.Yellows(Tackler));
        }

        // ---- Whole match (smoke): the laws run inside AI-vs-AI play without breaking its flow ----

        [Test] public void LawsRunThroughAWholeAiMatch()
        {
            var sim = new MatchSimulation(TestUtil.LoadConfig(), 77);
            sim.Unbind(0);
            int ticks = 0;
            while (sim.Period != Period.FullTime && ticks < 200000) { sim.Step(new InputFrame()); ticks++; }
            var j = sim.Events.Journal;
            int off = j.OfType<OffsideCalled>().Count(), fouls = j.OfType<FoulCommitted>().Count();
            int yellow = j.OfType<FoulCommitted>().Count(f => f.Card == CardColour.Yellow), red = j.OfType<FoulCommitted>().Count(f => f.Card >= CardColour.SecondYellow);
            int adv = j.OfType<AdvantagePlayed>().Count(), upheld = j.OfType<AdvantageEnded>().Count(e => e.Upheld);
            TestContext.WriteLine($"{ticks} ticks, score {sim.HomeGoals}-{sim.AwayGoals}, offsides {off}, fouls {fouls} (missed {sim.MissedFouls}), yellow {yellow}, red {red}, advantage {adv} (upheld {upheld})");
            Assert.AreEqual(Period.FullTime, sim.Period);
            Assert.AreEqual(adv, j.OfType<AdvantageEnded>().Count() + (sim.AdvantageActive ? 1 : 0), "every advantage is resolved");
            Assert.That(sim.PlayersOnPitch(TeamSide.Home), Is.GreaterThanOrEqualTo(7), "Law 3: at least seven players");
            Assert.That(sim.PlayersOnPitch(TeamSide.Away), Is.GreaterThanOrEqualTo(7));
        }

        // ---- Law 12.2: preventing the keeper releasing the ball ----

        [Test] public void BlockingAKeepersReleaseIsAnIndirectFreeKick()
        {
            var sim = Pitch();
            const int keeper = 0, opponent = 20;
            float goalX = -sim.AttackSign(TeamSide.Home) * sim.HalfLength, inward = Math.Sign(-goalX);
            sim.Players[keeper].Pos = new Vec3(goalX + inward * 6f, 0f, 0f); sim.Players[keeper].Heading = inward > 0 ? 0f : (float)Math.PI;
            sim.Ball.Place(new Vec3(goalX + inward * 6.4f, 1.2f, 0f));
            for (int t = 0; t < 3 && sim.KeeperHolding != keeper; t++) sim.Step(new InputFrame());
            Assert.AreEqual(keeper, sim.KeeperHolding, "setup: the keeper holds the ball");
            sim.Players[opponent].Pos = new Vec3(goalX + inward * 7.2f, 0f, 0f);   // right in front of the keeper
            for (int t = 0; t < 40; t++) sim.Step(new InputFrame());               // past the catch's own touch window
            sim.SetControl(0, keeper);
            sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(0, inward, 0f, ActionButtons.LobPass, 1f) } });
            for (int t = 0; t < 20 && !sim.RestartPending; t++) sim.Step(new InputFrame());
            Assert.IsTrue(sim.RestartPending, "play stopped");
            Assert.AreEqual(Restart.FreeKickIndirect, sim.LastRestart.Type);
            Assert.AreEqual(TeamSide.Home, sim.LastRestart.Team, "to the keeper's team");
            Assert.AreEqual(opponent, LastFoul(sim).OffenderId);
        }
    }
}
