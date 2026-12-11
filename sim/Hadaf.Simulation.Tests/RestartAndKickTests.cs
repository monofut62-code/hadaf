using System.Linq;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M2 P0: B-014 (one kick per press) and B-007 (restarts per Laws 8, 15, 16, 17).
    /// Home attacks +X (defends the -X goal line); Away attacks -X (defends +X).
    public class RestartAndKickTests
    {
        const int HomePlayer = 0, AwayPlayer = 11;
        MatchSimulation _sim;
        float _hl, _hw, _br;

        [SetUp] public void SetUp()
        {
            _sim = new MatchSimulation(TestUtil.LoadConfig(), 42) { AutoSwitch = false, AiEnabled = false };
            for (int i = 0; i < 22; i++) { _sim.Players[i].Pos = new Vec3(-40f + i * 3.5f, 0f, -30f); _sim.Players[i].Vel = Vec3.Zero; }   // bystanders out of the way
            _hl = _sim.Config.Rules.PitchLength / 2f; _hw = _sim.Config.Rules.PitchWidth / 2f; _br = _sim.Ball.Radius;
        }

        /// Controller 0 plays Home, controller 1 plays Away.
        static int Ctl(int player) => player < 11 ? 0 : 1;

        static InputFrame Frame(int controller, ActionButtons held) =>
            new InputFrame { Commands = new[] { PlayerCommand.FromStick((byte)controller, 0f, 0f, held, 0.5f) } };

        void Idle(int ticks = 1) { for (int i = 0; i < ticks; i++) _sim.Step(new InputFrame()); }

        /// Puts the player beside the ball and presses Shoot once: that player is the last to touch.
        void KickBy(int player)
        {
            if (_sim.RestartPending && _sim.LastRestart.Team != _sim.Players[player].Side)
            {
                _sim.Ball.Place(_sim.Ball.Pos + new Vec3(0f, 0f, _sim.Ball.Pos.Z > 0f ? -0.5f : 0.5f));   // restart taken: ball in play
                Idle();
            }
            _sim.Players[player].Pos = _sim.Ball.Pos.Flat - new Vec3(0.3f, 0f, 0f);
            _sim.Players[player].Vel = Vec3.Zero;
            _sim.SetControl(Ctl(player), player);
            int shots = _sim.Events.Count<ShotTaken>();
            _sim.Step(Frame(Ctl(player), ActionButtons.Shoot));
            Assert.AreEqual(shots + 1, _sim.Events.Count<ShotTaken>(), "setup kick did not happen");
            Assert.AreEqual(player, _sim.LastTouchPlayer);
        }

        /// Moves the ball to a point beyond a line (stationary, on the ground) and lets the rules run.
        BallOutOfPlay SendOut(float x, float z)
        {
            int before = _sim.Events.Count<BallOutOfPlay>();
            _sim.Ball.Place(new Vec3(x, _br, z));
            Idle();
            Assert.AreEqual(before + 1, _sim.Events.Count<BallOutOfPlay>(), "ball should be out of play");
            return _sim.Events.Journal.OfType<BallOutOfPlay>().Last();
        }

        void AssertRestart(Restart type, TeamSide team, float x, float z, BallOutOfPlay? e = null)
        {
            if (e.HasValue) { Assert.AreEqual(type, e.Value.Restart); Assert.AreEqual(team, e.Value.AwardedTo); }
            Assert.AreEqual(type, _sim.LastRestart.Type);
            Assert.AreEqual(team, _sim.LastRestart.Team);
            Assert.AreEqual(x, _sim.LastRestart.Spot.X, 1e-3f, "spot x");
            Assert.AreEqual(z, _sim.LastRestart.Spot.Z, 1e-3f, "spot z");
            Assert.AreEqual(_sim.LastRestart.Spot.X, _sim.Ball.Pos.X, 1e-3f, "ball placed on the spot");
            Assert.AreEqual(_sim.LastRestart.Spot.Z, _sim.Ball.Pos.Z, 1e-3f, "ball placed on the spot");
        }

        // ---- B-014: one kick per press ----

        [Test] public void HoldingShootKicksOnce()
        {
            _sim.Players[HomePlayer].Pos = new Vec3(-0.3f, 0f, 0f);
            _sim.SetControl(0, HomePlayer);
            for (int t = 0; t < 60; t++) _sim.Step(Frame(0, ActionButtons.Shoot));
            Assert.AreEqual(1, _sim.Events.Count<ShotTaken>());
        }

        [Test] public void SecondPressInsideCooldownIsIgnoredAfterItCounts()
        {
            KickBy(HomePlayer);
            _sim.Ball.Place(_sim.Players[HomePlayer].Pos + new Vec3(0.3f, _br, 0f));   // ball back at the foot
            _sim.Step(new InputFrame());                                                // release
            _sim.Step(Frame(0, ActionButtons.Shoot));                                   // press again at tick +2
            Assert.AreEqual(1, _sim.Events.Count<ShotTaken>(), "press inside the cooldown must not kick");
            Idle(MatchSimulation.KickCooldownTicks);
            _sim.Step(new InputFrame());                                                // release
            _sim.Ball.Place(_sim.Players[HomePlayer].Pos + new Vec3(0.3f, _br, 0f));
            _sim.Step(Frame(0, ActionButtons.Shoot));
            Assert.AreEqual(2, _sim.Events.Count<ShotTaken>(), "press after the cooldown kicks");
        }

        [Test] public void ScriptedMatchHasNoDoubleKicks()
        {
            var input = ScriptedBot.Record(_sim.Config, 2026, 9, 60 * 60 * 5);
            var sim = new MatchSimulation(_sim.Config, 2026);
            foreach (var f in input) sim.Step(f);
            var shots = sim.Events.Journal.OfType<ShotTaken>().ToList();
            Assert.Greater(shots.Count, 5);
            for (int i = 1; i < shots.Count; i++)
                if (shots[i].ShooterId == shots[i - 1].ShooterId)
                    Assert.GreaterOrEqual(shots[i].Tick - shots[i - 1].Tick, MatchSimulation.KickCooldownTicks, $"double kick at tick {shots[i].Tick}");
        }

        // ---- B-007: Laws 8, 15, 16, 17 ----

        [Test] public void MatchStartsWithHomeKickOffOnTheCentreMark() => AssertRestart(Restart.KickOff, TeamSide.Home, 0f, 0f);

        [Test] public void ThrowInGoesToTheOpponentsOfTheLastToucher()
        {
            KickBy(HomePlayer);
            var e = SendOut(20f, _hw + 1f);
            AssertRestart(Restart.ThrowIn, TeamSide.Away, 20f, _hw, e);
            KickBy(AwayPlayer);
            e = SendOut(-30f, -_hw - 1f);
            AssertRestart(Restart.ThrowIn, TeamSide.Home, -30f, -_hw, e);
        }

        [Test] public void AttackerLastOverGoalLineGivesGoalKick()
        {
            KickBy(HomePlayer);                                   // Home attacks +X
            var e = SendOut(_hl + 1f, 12f);
            AssertRestart(Restart.GoalKick, TeamSide.Away, _hl - 2.75f, 0f, e);
            KickBy(AwayPlayer);                                   // Away attacks -X
            e = SendOut(-_hl - 1f, -15f);
            AssertRestart(Restart.GoalKick, TeamSide.Home, -_hl + 2.75f, 0f, e);
        }

        [Test] public void DefenderLastOverOwnGoalLineGivesCornerOnThatSide()
        {
            KickBy(AwayPlayer);                                   // Away defends +X
            var e = SendOut(_hl + 1f, 12f);
            AssertRestart(Restart.CornerKick, TeamSide.Home, _hl, _hw, e);
            KickBy(HomePlayer);                                   // Home defends -X
            e = SendOut(-_hl - 1f, -15f);
            AssertRestart(Restart.CornerKick, TeamSide.Away, -_hl, -_hw, e);
        }

        [Test] public void TeamThatConcededKicksOff()
        {
            KickBy(HomePlayer);
            _sim.Ball.Place(new Vec3(_hl + 0.6f, 0.5f, 0f));      // Home scores in the +X goal
            Idle();
            Assert.AreEqual(1, _sim.HomeGoals);
            AssertRestart(Restart.KickOff, TeamSide.Away, 0f, 0f);
            KickBy(AwayPlayer);
            _sim.Ball.Place(new Vec3(-_hl - 0.6f, 0.5f, 1f));     // Away scores in the -X goal
            Idle();
            Assert.AreEqual(1, _sim.AwayGoals);
            AssertRestart(Restart.KickOff, TeamSide.Home, 0f, 0f);
        }

        [Test] public void RestartInfoIsPartOfTheStateHash()
        {
            var a = new MatchSimulation(_sim.Config, 5);
            var b = new MatchSimulation(_sim.Config, 5);
            Assert.AreEqual(a.StateHash(), b.StateHash());
            b.Players[HomePlayer].Pos = b.Ball.Pos.Flat - new Vec3(0.3f, 0f, 0f);
            a.Players[HomePlayer].Pos = b.Players[HomePlayer].Pos;
            a.SetControl(0, HomePlayer); b.SetControl(0, HomePlayer);
            b.Step(Frame(0, ActionButtons.Shoot));
            a.Step(Frame(0, ActionButtons.None));
            Assert.AreNotEqual(a.StateHash(), b.StateHash());
        }
    }
}
