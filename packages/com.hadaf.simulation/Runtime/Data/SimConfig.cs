using System.Collections.Generic;

namespace Hadaf.Sim.Data
{
    /// Laws-of-the-Game dimensions (IFAB Laws 1–2), metres. Loaded from data/config/rules.json.
    public sealed class RulesConfig
    {
        public string Edition = "2026/27";
        public float PitchLength = 105f, PitchWidth = 68f;
        public float GoalWidth = 7.32f, GoalHeight = 2.44f, PostWidth = 0.12f; // goal posts and crossbar: max 12 cm
        public float GoalDepth = 2.0f;
        public float GoalAreaDepth = 5.5f;                                       // Law 1: 5.5 m from the goal line
        public float PenaltyAreaDepth = 16.5f, PenaltyAreaWidth = 40.32f;        // Law 1: 16.5 m from the goal line, 16.5 m beyond each post
        public float PenaltyMarkDistance = 11f;                                  // Law 1: 11 m from the goal line
        public float RestartDistance = 9.15f;                                    // Laws 8, 13, 16, 17: opponents at least 9.15 m away
        public float BallCircumference = 0.69f, BallMass = 0.43f;               // Law 2: 68–70 cm, 410–450 g
        public int HalfMinutes = 45;
        public float AdvantageSeconds = 2.5f;                                   // Law 5.3: "within a few seconds" (project value, GDD §6)

        public float BallRadius => BallCircumference / (2f * 3.14159265f);
        public float PostRadius => PostWidth * 0.5f;
    }

    public sealed class BallConfig
    {
        public float AirDensity = 1.225f;
        public float CdLow = 0.45f, CdHigh = 0.17f, CrisisStart = 12f, CrisisEnd = 15f;
        public float LiftSlope = 1.2f, LiftMax = 0.35f;
        public float SpinDecayTau = 8f;
        public float KnuckleAmp = 1.2f, KnuckleMinSpeed = 15f, KnuckleMaxSpin = 0.5f;
        public float WoodRestitution = 0.55f;
    }

    public sealed class SurfacePreset
    {
        public string Name = "dry";
        public float Restitution = 0.62f, Friction = 0.55f, RollResist = 0.045f;
    }

    public sealed class ClockConfig
    {
        public int GameplayHz = 60, BallSubsteps = 2;
        public int MatchHalfSeconds = 300;                 // graybox match length (Law 7's 45 minutes stays in RulesConfig.HalfMinutes)
        public float GameplayDt => 1f / GameplayHz;
        public float BallDt => GameplayDt / BallSubsteps;
    }

    public sealed class SimConfig
    {
        public RulesConfig Rules = new RulesConfig();
        public BallConfig Ball = new BallConfig();
        public ClockConfig Clock = new ClockConfig();
        public Dictionary<string, SurfacePreset> Surfaces = new Dictionary<string, SurfacePreset> { ["dry"] = new SurfacePreset() };

        /// Build from the JSON texts of data/config (rules.json, ball.json, surfaces.json, clocks.json).
        public static SimConfig FromJson(string rules, string ball, string surfaces, string clocks)
        {
            var c = new SimConfig();
            var r = MiniJson.Parse(rules);
            c.Rules.Edition = JsonRead.S(r, "ifabEdition");
            var pitch = JsonRead.Obj(r, "pitch");
            c.Rules.PitchLength = JsonRead.F(pitch, "length"); c.Rules.PitchWidth = JsonRead.F(pitch, "width");
            var goal = JsonRead.Obj(r, "goal");
            c.Rules.GoalWidth = JsonRead.F(goal, "width"); c.Rules.GoalHeight = JsonRead.F(goal, "height");
            c.Rules.PostWidth = JsonRead.F(goal, "postWidth"); c.Rules.GoalDepth = JsonRead.F(goal, "depth");
            var bl = JsonRead.Obj(r, "ball");
            c.Rules.BallCircumference = JsonRead.F(bl, "circumference"); c.Rules.BallMass = JsonRead.F(bl, "mass");
            c.Rules.GoalAreaDepth = JsonRead.F(JsonRead.Obj(r, "goalArea"), "depth");
            var pa = JsonRead.Obj(r, "penaltyArea");
            c.Rules.PenaltyAreaDepth = JsonRead.F(pa, "depth"); c.Rules.PenaltyAreaWidth = JsonRead.F(pa, "width");
            c.Rules.PenaltyMarkDistance = JsonRead.F(r, "penaltyMark"); c.Rules.AdvantageSeconds = JsonRead.F(r, "advantageSeconds"); c.Rules.RestartDistance = JsonRead.F(r, "restartDistance");
            c.Rules.HalfMinutes = JsonRead.I(r, "halfMinutes");

            var b = MiniJson.Parse(ball);
            c.Ball.AirDensity = JsonRead.F(b, "airDensity");
            c.Ball.CdLow = JsonRead.F(b, "cdLow"); c.Ball.CdHigh = JsonRead.F(b, "cdHigh");
            c.Ball.CrisisStart = JsonRead.F(b, "crisisStart"); c.Ball.CrisisEnd = JsonRead.F(b, "crisisEnd");
            c.Ball.LiftSlope = JsonRead.F(b, "liftSlope"); c.Ball.LiftMax = JsonRead.F(b, "liftMax");
            c.Ball.SpinDecayTau = JsonRead.F(b, "spinDecayTau");
            c.Ball.KnuckleAmp = JsonRead.F(b, "knuckleAmp"); c.Ball.KnuckleMinSpeed = JsonRead.F(b, "knuckleMinSpeed");
            c.Ball.KnuckleMaxSpin = JsonRead.F(b, "knuckleMaxSpin"); c.Ball.WoodRestitution = JsonRead.F(b, "woodRestitution");

            c.Surfaces.Clear();
            var s = (Dictionary<string, object>)MiniJson.Parse(surfaces);
            foreach (var kv in s)
                c.Surfaces[kv.Key] = new SurfacePreset { Name = kv.Key,
                    Restitution = JsonRead.F(kv.Value, "restitution"), Friction = JsonRead.F(kv.Value, "friction"), RollResist = JsonRead.F(kv.Value, "rollResist") };

            var k = MiniJson.Parse(clocks);
            c.Clock.GameplayHz = JsonRead.I(k, "gameplayHz"); c.Clock.BallSubsteps = JsonRead.I(k, "ballSubsteps");
            c.Clock.MatchHalfSeconds = JsonRead.I(k, "matchHalfSeconds");
            return c;
        }
    }
}
