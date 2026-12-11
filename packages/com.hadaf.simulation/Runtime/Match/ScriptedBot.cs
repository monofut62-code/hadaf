using System.Collections.Generic;
using Hadaf.Sim.Data;
using Hadaf.Sim.Input;

namespace Hadaf.Sim.Match
{
    /// Deterministic "human" bot for controller 0 (whichever player it controls): chases the ball and shoots when close,
    /// with seeded stick noise. Used to record input streams for determinism tests,
    /// golden-hash checks across runtimes, and the fixed benchmark replay.
    public sealed class ScriptedBot
    {
        readonly DetRng _rng;
        public ScriptedBot(ulong botSeed) { _rng = new DetRng(botSeed, 99); }

        /// The command for the next tick, decided from the current state (before Step).
        public InputFrame Next(MatchSimulation sim)
        {
            int id = sim.ControlledBy(0);
            if (id < 0) return new InputFrame { Tick = sim.Tick + 1 };
            var me = sim.Players[id];
            Vec3 to = (sim.Ball.Pos - me.Pos).Flat;
            Vec3 stick = to.Normalized + new Vec3(_rng.Range(-0.3f, 0.3f), 0f, _rng.Range(-0.3f, 0.3f));
            var held = ActionButtons.Sprint | (to.Length < 0.8f ? ActionButtons.Shoot : ActionButtons.None);
            return new InputFrame { Tick = sim.Tick + 1, Commands = new[] { PlayerCommand.FromStick(0, stick.X, stick.Z, held, _rng.NextFloat()) } };
        }

        public static List<InputFrame> Record(SimConfig cfg, ulong matchSeed, ulong botSeed, int ticks)
        {
            var sim = new MatchSimulation(cfg, matchSeed);
            var bot = new ScriptedBot(botSeed);
            var list = new List<InputFrame>(ticks);
            for (int t = 1; t <= ticks; t++)
            {
                var f = bot.Next(sim);
                list.Add(f);
                sim.Step(f);
            }
            return list;
        }

        /// Replay a stream and return the final state hash.
        public static ulong Replay(SimConfig cfg, ulong matchSeed, List<InputFrame> input)
        {
            var sim = new MatchSimulation(cfg, matchSeed);
            foreach (var f in input) sim.Step(f);
            return sim.StateHash();
        }
    }
}

namespace Hadaf.Sim.Match
{
    /// Diagnostic: per-tick trace (hash, ball, player 0) to locate cross-runtime divergence.
    public static class DeterminismTrace
    {
        public static string Run(SimConfig cfg, int ticks)
        {
            var input = ScriptedBot.Record(cfg, 2026, 9, ticks);
            var sim = new MatchSimulation(cfg, 2026);
            var sb = new System.Text.StringBuilder();
            foreach (var f in input)
            {
                sim.Step(f);
                var p = sim.Players[sim.ControlledBy(0)]; var b = sim.Ball;
                sb.Append(sim.Tick).Append(' ').Append(sim.StateHash().ToString("x16"))
                  .Append(" b ").Append(Bits(b.Pos)).Append(Bits(b.Vel))
                  .Append(" p0 ").Append(Bits(p.Pos)).Append(System.BitConverter.SingleToInt32Bits(p.Heading).ToString("x8"))
                  .Append(" p5 ").Append(Bits(sim.Players[5].Pos)).Append('\n');
            }
            return sb.ToString();
        }
        static string Bits(Vec3 v) => $"{System.BitConverter.SingleToInt32Bits(v.X):x8}{System.BitConverter.SingleToInt32Bits(v.Y):x8}{System.BitConverter.SingleToInt32Bits(v.Z):x8} ";
    }
}
