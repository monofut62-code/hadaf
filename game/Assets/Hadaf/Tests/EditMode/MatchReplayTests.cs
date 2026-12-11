using System.IO;
using System.Linq;
using Hadaf.Localisation;
using Hadaf.Modes;
using Hadaf.Platform;
using Hadaf.Sim;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using NUnit.Framework;

namespace Hadaf.Tests
{
    /// M2 P8: the recording format and replay determinism on Unity's runtime (Mono), and the HUD strings.
    public class MatchReplayTests
    {
        static MatchSimulation NewSim(ulong seed, int halfSeconds)
        {
            var cfg = ConfigSource.LoadSim();
            cfg.Clock.MatchHalfSeconds = halfSeconds;
            return new MatchSimulation(cfg, seed, "dry", MatchTeams.FromJson(ConfigSource.Read("teams/graybox.json")));
        }

        [Test] public void RecordingRoundTripsAndReplaysToTheSameHashEveryTick()
        {
            const ulong seed = 4242;
            var rng = new DetRng(5);
            var sim = NewSim(seed, 20);
            var rec = new Replay { Seed = seed, HalfSeconds = 20 };
            var buttons = new[] { ActionButtons.None, ActionButtons.Sprint, ActionButtons.Pass, ActionButtons.Shoot, ActionButtons.Tackle, ActionButtons.Switch, ActionButtons.LobPass };
            while (sim.Period != Period.FullTime)
            {
                var c = PlayerCommand.FromStick(0, rng.NextFloat() * 2f - 1f, rng.NextFloat() * 2f - 1f, buttons[(int)(rng.NextFloat() * buttons.Length) % buttons.Length], rng.NextFloat());
                sim.Step(new InputFrame { Tick = sim.Tick + 1, Commands = new[] { c } });
                rec.Add(c, sim.StateHash());
            }
            string path = Path.Combine(Path.GetTempPath(), "hadaf-replay-test.hadafreplay");
            rec.Save(path);
            var back = Replay.Load(path);
            File.Delete(path);
            Assert.AreEqual(rec.Ticks, back.Ticks);
            Assert.AreEqual(seed, back.Seed);
            Assert.AreEqual(20, back.HalfSeconds);
            Assert.IsTrue(rec.Commands.SequenceEqual(back.Commands), "commands differ after save/load");

            var again = NewSim(back.Seed, back.HalfSeconds);
            for (int i = 0; i < back.Ticks; i++)
            {
                again.Step(new InputFrame { Tick = i + 1, Commands = new[] { back.Commands[i] } });
                Assert.AreEqual(back.Hashes[i], again.StateHash(), $"hash differs at tick {i + 1}");
            }
            Assert.AreEqual(Period.FullTime, again.Period);
        }

        [Test] public void EveryHudStringExistsInBothLanguages()
        {
            var en = StringTable.FromJson(ConfigSource.Read("loc/en.json"));
            var ar = StringTable.FromJson(ConfigSource.Read("loc/ar.json"));
            var keys = en.Strings.Keys.Where(k => k.StartsWith("hud.")).ToList();
            Assert.GreaterOrEqual(keys.Count, 13);
            foreach (var k in keys) Assert.IsTrue(ar.Strings.TryGetValue(k, out var v) && v.Length > 0, "missing Arabic " + k);
        }
    }
}
