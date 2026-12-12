using System;
using System.Collections.Generic;
using Hadaf.Sim.Data;

namespace Hadaf.Sim.AI
{
    /// One of the five difficulty levels (AI Architecture §5). Difficulty changes perception, decision noise,
    /// pressing and the error cone of AI strikes. It never changes physics or attributes.
    public struct Difficulty
    {
        public int Level;
        public float PerceptionMs;     // the AI reads the ball as it was this long ago, and reacts this late to a new ball
        public float Noise;            // relative σ applied to every decision score
        public float Pressing;         // multiplies the team's pressing instruction
        public float ErrorScale;       // multiplies the error cones of the AI's passes and shots

        public Difficulty(int level, float ms, float noise, float pressing, float error)
        { Level = level; PerceptionMs = ms; Noise = noise; Pressing = pressing; ErrorScale = error; }

        /// Built-in table; `data/config/ai.json` holds the same values (a test keeps them equal).
        public static readonly Difficulty[] Levels =
        {
            new Difficulty(1, 400f, 0.30f, 0.4f, 1.6f),
            new Difficulty(2, 300f, 0.20f, 0.6f, 1.3f),
            new Difficulty(3, 220f, 0.12f, 0.8f, 1.1f),
            new Difficulty(4, 160f, 0.07f, 0.9f, 1.0f),
            new Difficulty(5, 120f, 0.04f, 1.0f, 0.9f),
        };

        public static Difficulty Of(int level) => Levels[Math.Max(1, Math.Min(5, level)) - 1];
        public int PerceptionTicks(int hz) => (int)Math.Round(PerceptionMs * hz / 1000f);

        public static Difficulty[] FromJson(string json)
        {
            var list = (List<object>)JsonRead.Get(MiniJson.Parse(json), "difficulty");
            var r = new Difficulty[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                r[i] = new Difficulty(JsonRead.I(o, "level"), JsonRead.F(o, "perceptionMs"), JsonRead.F(o, "noise"), JsonRead.F(o, "pressing"), JsonRead.F(o, "errorScale"));
            }
            return r;
        }
    }

    /// Team instructions (Master Prompt §7E), each 0..1 with 0.5 as balanced.
    public struct TeamInstructions
    {
        public float LineHeight;       // deep block .. high line
        public float Width;            // narrow .. wide in possession
        public float Pressing;         // drop off .. press high
        public float Tempo;            // patient .. direct (bias toward forward passes and early shots)
        public bool OffsideTrap;       // defenders hold one line instead of tracking runners

        public static TeamInstructions Balanced => new TeamInstructions { LineHeight = 0.5f, Width = 0.5f, Pressing = 0.5f, Tempo = 0.5f, OffsideTrap = true };
    }

    /// A formation: eleven slots in the team's frame (x from −1 at the own goal line to 0 at halfway, z from −1 to 1)
    /// and the role each slot plays. Slot 0 is the goalkeeper.
    public sealed class Formation
    {
        public string Name;
        public Vec3[] Slots = new Vec3[11];
        public Players.Role[] Roles = new Players.Role[11];

        /// The M2 graybox 4-4-2 (`MatchTeams.Default442`).
        public static Formation Default442()
        {
            var f = new Formation { Name = "4-4-2" };
            for (int k = 0; k < 11; k++)
            {
                f.Slots[k] = Players.MatchTeams.Default442[k];
                f.Roles[k] = k == 0 ? Players.Role.GK : k < 5 ? Players.Role.DF : k < 9 ? Players.Role.MF : Players.Role.FW;
            }
            return f;
        }

        /// Formations from `data/teams/formations.json`: { "formations": { "4-4-2": [[x, z, "GK"], ...], ... } }.
        public static Dictionary<string, Formation> FromJson(string json)
        {
            var root = JsonRead.Obj(MiniJson.Parse(json), "formations");
            var r = new Dictionary<string, Formation>();
            foreach (var kv in root)
            {
                var slots = (List<object>)kv.Value;
                if (slots.Count != 11) throw new FormatException($"formation {kv.Key} must list 11 slots, found {slots.Count}");
                var f = new Formation { Name = kv.Key };
                for (int k = 0; k < 11; k++)
                {
                    var e = (List<object>)slots[k];
                    f.Slots[k] = new Vec3((float)(double)e[0], 0f, (float)(double)e[1]);
                    f.Roles[k] = (Players.Role)Enum.Parse(typeof(Players.Role), (string)e[2]);
                }
                if (f.Roles[0] != Players.Role.GK) throw new FormatException($"formation {kv.Key}: slot 0 must be the goalkeeper");
                r[kv.Key] = f;
            }
            return r;
        }
    }

    /// Everything the AI needs to know about how one team plays.
    public sealed class TeamSetup
    {
        public Difficulty Difficulty = Difficulty.Of(3);
        public TeamInstructions Instructions = TeamInstructions.Balanced;
        public Formation Formation = Formation.Default442();
    }
}
