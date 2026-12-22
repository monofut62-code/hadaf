using System;
using Hadaf.Sim.Data;

namespace Hadaf.Sim.Street
{
    [Flags]
    public enum StreetButtons : byte { None = 0, Pass = 1, Shoot = 2, Skill = 4, Sprint = 8, Switch = 16, Ignite = 32 }

    /// One side's intent for one tick. Skill is the dodge with the ball and the tackle without it.
    [Serializable]
    public struct StreetInput
    {
        public sbyte MoveX, MoveZ;
        public StreetButtons Held;
        public static StreetInput From(float x, float z, StreetButtons held)
        {
            sbyte Q(float v) => (sbyte)Math.Round(Math.Max(-1f, Math.Min(1f, v)) * 127f);
            return new StreetInput { MoveX = Q(x), MoveZ = Q(z), Held = held };
        }
        public Vec3 Move
        {
            get { var v = new Vec3(MoveX / 127f, 0f, MoveZ / 127f); return v.LengthSq > 1f ? v.Normalized : v; }
        }
    }

    public enum StreetPhase : byte { KickOff, Play, Goal, Over }
    public enum StreetAct : byte { None, Pass, Shoot, Tackle, Skill, Stumble, Dive, Catch, Celebrate }

    public enum StreetEventType : byte
    {
        Kick, Shot, Receive, WallBounce, Post, TackleWon, TackleMissed, SkillStart, Beaten, Nutmeg, WallPass, OneTouch,
        Save, Catch, Goal, HaibaReady, Ignite, IgniteEnd, LastMinute, GoldenGoal, KickOff, FullTime,
    }

    /// Value: ball speed for kicks and bounces, goal worth for Goal, haiba gained for the bold moves.
    public struct StreetEvent
    {
        public int Tick; public StreetEventType Type; public int Side, Player; public float Value; public Vec3 Pos;
    }

    public sealed class StreetPlayer
    {
        public int Id, Side; public bool Keeper;
        public Vec3 Pos, Vel; public float Heading;
        public StreetAct Act; public int ActTick, ActUntil;
        /// Unit direction of the running action (dodge, lunge, dive).
        public Vec3 ActDir;
        public int SkillReady;
        public Vec3 Forward => new Vec3((float)Math.Cos(Heading), 0f, (float)Math.Sin(Heading));

        internal Vec3 Move; internal bool Sprint;          // this tick's intent
        internal Vec3 Spot; internal int SpotTick;         // where the AI is heading off the ball
        internal bool TackleFooled;
        internal int StealTicks;
        internal float Guess;                              // keeper: this shot's misjudgement, m
    }

    /// Everything that shapes the feel of a street match, in one place. Metres, seconds, ticks at 60 Hz.
    public sealed class StreetTuning
    {
        // court and goals
        public float Length = 34f, Width = 19f, GoalWidth = 3.6f, GoalHeight = 2.2f, GoalDepth = 1.0f, RoofNet = 5.5f;
        public float WallRestitution = 0.80f, WallGrip = 0.97f;
        // clock
        public int MatchSeconds = 300, GoldenSeconds = 90;
        // running
        public float Run = 5.4f, SprintSpeed = 7.4f, WithBall = 0.93f, Accel = 34f, Brake = 46f, TurnRate = 14f;
        // buttons
        public int BufferTicks = 18, ShotChargeTicks = 34, PassDelay = 3, ShotDelay = 5, OneTouchTicks = 14;
        // duel
        public int SkillTicks = 20, SkillImmune = 16, SkillExposed = 14, SkillCooldown = 62;
        public float SkillSpeed = 9f;
        public int TackleTicks = 15, StumbleTicks = 30, SafeTicks = 26;
        public float TackleSpeed = 8.2f, TackleReach = 0.95f, ExposedReach = 1.35f;
        // haiba
        public float HBeaten = 0.16f, HNutmeg = 0.28f, HFooled = 0.12f, HWallPass = 0.18f, HOneTouch = 0.08f, HTackle = 0.08f,
                     HSave = 0.07f, HGoal = 0.15f, HOneTouchGoal = 0.30f, HWastePerSecond = 0.07f, HRetreatPerSecond = 0.05f;
        public int WasteAfterTicks = 300, RepeatTicks = 480, IgniteTicks = 600;
        // keeper
        public int KeeperReact = 13; public float KeeperDive = 4.4f, KeeperReach = 0.95f, KeeperError = 0.45f;

        public SimConfig BallWorld()
        {
            var c = new SimConfig();
            c.Rules.PitchLength = Length; c.Rules.PitchWidth = Width; c.Rules.GoalWidth = GoalWidth; c.Rules.GoalHeight = GoalHeight; c.Rules.GoalDepth = GoalDepth;
            c.Ball.KnuckleAmp = 0f;
            c.Surfaces["dry"] = new SurfacePreset { Name = "roof", Restitution = 0.60f, Friction = 0.55f, RollResist = 0.06f };
            return c;
        }
    }

    /// How good a side's AI is. Easy, normal and hard differ only here.
    public struct StreetSkill
    {
        public int Think, React; public float Tackle, Dodge, Aim, Press;
        public static readonly StreetSkill Easy = new StreetSkill { Think = 16, React = 22, Tackle = 0.004f, Dodge = 0.12f, Aim = 0.55f, Press = 0.80f };
        public static readonly StreetSkill Normal = new StreetSkill { Think = 10, React = 15, Tackle = 0.007f, Dodge = 0.28f, Aim = 0.32f, Press = 0.92f };
        public static readonly StreetSkill Hard = new StreetSkill { Think = 6, React = 9, Tackle = 0.013f, Dodge = 0.45f, Aim = 0.18f, Press = 1f };
    }
}
