using System;
using System.Linq;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M2 P1: attribute-driven locomotion (GDD §6), GDD §5.1 player-control criterion, switching.
    public class PlayerControlTests
    {
        static MatchTeams Graybox() => MatchTeams.FromJson(System.IO.File.ReadAllText(System.IO.Path.Combine(TestUtil.RepoRoot, "data", "teams", "graybox.json")));

        static MatchSimulation NewSim(MatchTeams teams = null) => new MatchSimulation(TestUtil.LoadConfig(), 3, "dry", teams) { AutoSwitch = false, AiEnabled = false };

        static InputFrame Stick(float x, float z, ActionButtons held = ActionButtons.None, int controller = 0) =>
            new InputFrame { Commands = new[] { PlayerCommand.FromStick((byte)controller, x, z, held) } };

        /// Player 5 (Home, faces +X) on an empty part of the pitch under controller 0.
        static int Ready(MatchSimulation sim, PlayerAttributes? attr = null)
        {
            const int id = 5;
            if (attr.HasValue) sim.Teams.Players[id].Attr = attr.Value;
            sim.Players[id].Pos = new Vec3(-30f, 0f, 20f); sim.Players[id].Vel = Vec3.Zero; sim.Players[id].Heading = 0f;
            sim.SetControl(0, id);
            return id;
        }

        // ---- GDD §5.1 Player control: 95% of sprint speed within the attribute-defined time ±10% ----

        [TestCase((byte)0)] [TestCase((byte)50)] [TestCase((byte)99)]
        public void ReachesNinetyFivePercentOfSprintSpeedInTheDefinedTime(byte value)
        {
            var sim = NewSim();
            var attr = PlayerAttributes.Uniform(value);
            int id = Ready(sim, attr);
            float vmax = LocomotionModel.TopSpeed(attr), defined = LocomotionModel.TimeTo95(attr), dt = sim.Config.Clock.GameplayDt;
            int ticks = 0;
            while (sim.Players[id].Vel.Length < 0.95f * vmax && ticks < 1200) { sim.Step(Stick(1f, 0f, ActionButtons.Sprint)); ticks++; }
            float t = ticks * dt;
            TestContext.WriteLine($"attr {value}: vmax {vmax:0.00} m/s, t95 measured {t:0.000} s, defined {defined:0.000} s");
            Assert.AreEqual(defined, t, defined * 0.10f);
        }

        [Test] public void TopSpeedAndRunSpeedFollowTheMapping()
        {
            var sim = NewSim(); var attr = PlayerAttributes.Uniform(80); int id = Ready(sim, attr);
            for (int i = 0; i < 600; i++) sim.Step(Stick(1f, 0f, ActionButtons.Sprint));
            Assert.AreEqual(LocomotionModel.TopSpeed(attr), sim.Players[id].Vel.Length, 0.01f * LocomotionModel.TopSpeed(attr));
            for (int i = 0; i < 600; i++) sim.Step(Stick(1f, 0f));
            Assert.AreEqual(LocomotionModel.TopSpeed(attr) * LocomotionModel.RunFraction, sim.Players[id].Vel.Length, 0.02f);
        }

        [Test] public void FasterAttributesAreFaster()
        {
            Assert.Greater(LocomotionModel.TopSpeed(PlayerAttributes.Uniform(99)), LocomotionModel.TopSpeed(PlayerAttributes.Uniform(0)));
            Assert.Less(LocomotionModel.TimeTo95(PlayerAttributes.Uniform(99)), LocomotionModel.TimeTo95(PlayerAttributes.Uniform(0)));
            Assert.AreEqual(9.6f, LocomotionModel.TopSpeed(PlayerAttributes.Uniform(99)), 1e-4f);
            Assert.AreEqual(3.0f, LocomotionModel.TimeTo95(PlayerAttributes.Uniform(99)), 1e-4f);
        }

        // ---- GDD §5.1: stick-to-motion response shows on the next gameplay tick ----

        [Test] public void StickMovesThePlayerOnTheNextTick()
        {
            var sim = NewSim(); int id = Ready(sim);
            var before = sim.Players[id].Pos;
            sim.Step(Stick(1f, 0f));
            Assert.Greater(sim.Players[id].Vel.X, 0f, "velocity along the stick after one tick");
            Assert.Greater(sim.Players[id].Pos.X, before.X);
        }

        [Test] public void StickTurnsThePlayerOnTheNextTick()
        {
            var sim = NewSim(); int id = Ready(sim);
            sim.Step(Stick(0f, 1f));                                    // stick 90° to the left of the heading
            Assert.Greater(sim.Players[id].Heading, 0f, "heading moved toward the stick");
        }

        [Test] public void AgilityTurnsFasterAndBalanceKeepsSpeedAtTopSpeed()
        {
            float Turn(PlayerAttributes a, out float speedAfter)
            {
                var sim = NewSim(); int id = Ready(sim, a);
                for (int i = 0; i < 600; i++) sim.Step(Stick(1f, 0f, ActionButtons.Sprint));
                for (int i = 0; i < 6; i++) sim.Step(Stick(-1f, 0.05f, ActionButtons.Sprint));   // 0.1 s of a U-turn
                speedAfter = sim.Players[id].Vel.Length;
                return Math.Abs(sim.Players[id].Heading);
            }
            var lo = PlayerAttributes.Uniform(60); var agile = lo; agile.Agility = 99; var balanced = lo; balanced.Balance = 99;
            float hLo = Turn(lo, out float sLo), hAgile = Turn(agile, out _);
            Turn(balanced, out float sBal);
            Assert.Greater(hAgile, hLo, "higher agility turns further in the same time");
            Assert.Greater(sBal, sLo, "higher balance keeps more speed in the turn");
        }

        // ---- Switching ----

        [Test] public void ManualSwitchGoesToTheTeammateNearestTheBallAndNeverTheKeeper()
        {
            var sim = NewSim(); int id = Ready(sim);
            sim.Ball.Place(new Vec3(-50f, sim.Ball.Radius, 0f));       // right next to the Home goalkeeper
            sim.Players[0].Pos = new Vec3(-51f, 0f, 0f);
            sim.Players[3].Pos = new Vec3(-45f, 0f, 2f);
            sim.Step(Stick(0f, 0f, ActionButtons.Switch));
            Assert.AreEqual(3, sim.ControlledBy(0));
        }

        [Test] public void DirectionSwitchPicksTheTeammateInTheStickCone()
        {
            var sim = NewSim(); int id = Ready(sim);                    // player 5 at (-30, 20)
            for (int i = 1; i < 11; i++) if (i != id) sim.Players[i].Pos = new Vec3(30f, 0f, -30f + i);
            sim.Players[7].Pos = new Vec3(-30f, 0f, 30f);               // 10 m along +Z (stick)
            sim.Players[8].Pos = new Vec3(-20f, 0f, 22f);               // 10 m along +X, 2 m toward +Z
            sim.Step(Stick(0f, 1f, ActionButtons.Switch));
            Assert.AreEqual(7, sim.ControlledBy(0));
            for (int i = 0; i < MatchSimulation.SwitchHoldTicks; i++) sim.Step(new InputFrame());
            sim.Step(Stick(1f, 0f, ActionButtons.Switch));             // from 7 at (-30,30): 8 is at -38.7° (inside the 45° cone)
            Assert.AreEqual(8, sim.ControlledBy(0));
        }

        [Test] public void AutoSwitchMovesToAClearlyCloserTeammateWithHysteresis()
        {
            var sim = NewSim(); int id = Ready(sim);
            sim.AutoSwitch = true;
            sim.Players[9].Pos = new Vec3(10f, 0f, 0f);
            sim.Ball.Place(new Vec3(12f, sim.Ball.Radius, 0f));         // 9 is ~2 m away, 5 is ~45 m away
            sim.Step(new InputFrame());
            int first = sim.ControlledBy(0);
            Assert.AreNotEqual(id, first);
            sim.Players[first].Pos = new Vec3(-40f, 0f, -30f);          // now another teammate is closer...
            sim.Players[4].Pos = new Vec3(11f, 0f, 1f);
            for (int i = 0; i < MatchSimulation.SwitchHoldTicks - 2; i++) sim.Step(new InputFrame());
            Assert.AreEqual(first, sim.ControlledBy(0), "no new switch inside the hold time");
            for (int i = 0; i < 3; i++) sim.Step(new InputFrame());
            Assert.AreNotEqual(first, sim.ControlledBy(0), "switches after the hold time");
        }

        [Test] public void AutoSwitchOffKeepsControl()
        {
            var sim = NewSim(); int id = Ready(sim);
            sim.Players[9].Pos = new Vec3(10f, 0f, 0f);
            sim.Ball.Place(new Vec3(12f, sim.Ball.Radius, 0f));
            for (int i = 0; i < 120; i++) sim.Step(new InputFrame());
            Assert.AreEqual(id, sim.ControlledBy(0));
        }

        [Test] public void TwoControllersNeverShareAPlayer()
        {
            var sim = NewSim(); Ready(sim);
            sim.SetControl(1, 6);                                       // second human on Home
            sim.Players[6].Pos = new Vec3(5f, 0f, 0f);
            sim.Ball.Place(new Vec3(5.5f, sim.Ball.Radius, 0f));
            sim.Step(new InputFrame { Commands = new[] { PlayerCommand.FromStick(0, 0f, 0f, ActionButtons.Switch) } });
            Assert.AreNotEqual(6, sim.ControlledBy(0));
            Assert.AreEqual(6, sim.ControlledBy(1));
        }

        // ---- Team data ----

        [Test] public void GrayboxTeamsLoadWithKeepersFirstAndValidAttributes()
        {
            var t = Graybox();
            Assert.AreEqual(Role.GK, t.Players[0].Role); Assert.AreEqual(Role.GK, t.Players[11].Role);
            Assert.AreEqual(22, t.Players.Count(p => p.NameKey.StartsWith("player.")));
            Assert.AreEqual("club.atlas_athletic", t.HomeClubKey);
        }

        [Test] public void TeamDataIsValidated()
        {
            string ok = System.IO.File.ReadAllText(System.IO.Path.Combine(TestUtil.RepoRoot, "data", "teams", "graybox.json"));
            Assert.Throws<FormatException>(() => MatchTeams.FromJson(ok.Replace("\"acceleration\": 48", "\"acceleration\": 120")));
        }

        [Test] public void MatchWithTeamsAndSwitchingIsDeterministic()
        {
            var cfg = TestUtil.LoadConfig(); var teams = Graybox();
            ulong Run()
            {
                var sim = new MatchSimulation(cfg, 11, "dry", teams);
                var bot = new ScriptedBot(4);
                for (int i = 0; i < 3600; i++) sim.Step(bot.Next(sim));
                return sim.StateHash();
            }
            Assert.AreEqual(Run(), Run());
        }
    }
}
