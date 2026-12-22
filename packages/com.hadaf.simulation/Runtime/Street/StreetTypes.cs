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
    public enum StreetAct : byte { None, Pass, Shoot, Tackle, Skill, Stumble, Dive, Catch, Celebrate, Save }

    public enum StreetEventType : byte
    {
        Kick, Shot, Receive, WallBounce, Post, TackleWon, TackleMissed, SkillStart, Beaten, Nutmeg, WallPass, OneTouch,
        Save, Catch, Goal, HaibaReady, Ignite, IgniteEnd, LastMinute, GoldenGoal, KickOff, FullTime, Block,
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
        /// The tick the foot meets the ball in a pass or a shot.
        public int ActHit;
        /// Unit direction of the running action (dodge, lunge, dive).
        public Vec3 ActDir;
        public int SkillReady;
        /// Which one of the act. Tackle: 0 a foot in, 1 a slide. Stumble: 0 a foot that missed, 1 a slide that missed, 2 knocked off the ball, 3 brought down.
        /// Catch: 0 picked up, 1 out of a dive, 2 standing. Pass by a keeper: 0 rolled, 1 thrown.
        public int Kind;
        /// Keeper: where he means to meet the ball (ActHit says when).
        public Vec3 ActAt;
        public Vec3 Forward => new Vec3((float)Math.Cos(Heading), 0f, (float)Math.Sin(Heading));

        internal Vec3 Move, Sway; internal bool Sprint;          // this tick's intent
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
        public float Run = 5.4f, SprintSpeed = 7.4f, WithBall = 0.93f, Accel = 34f, OffBallGrip = 0.7f, Brake = 46f, TurnRate = 14f;
        // buttons
        public int BufferTicks = 18, ShotChargeTicks = 34, PassDelay = 3, ShotDelay = 7, ThrowDelay = 16, OneTouchTicks = 14;
        public float SwitchLead = 1.8f;
        // duel
        public int SkillTicks = 20, SkillImmune = 16, SkillExposed = 14, SkillCooldown = 62;
        public float SkillSpeed = 9f;
        public int TackleTicks = 13, SlideTicks = 20, MissTicks = 13, FloorTicks = 40, KnockTicks = 18, FallTicks = 52, SafeTicks = 26;
        public float TackleSpeed = 6.2f, SlideSpeed = 8.2f, SlideFrom = 1.55f, TackleReach = 0.95f, ExposedReach = 1.35f, LooseTackle = 0.18f, LooseSlide = 0.5f;
        // bodies: how much of a push the man on the ball takes, how near a defender stands off, how lively the ball comes off a leg and a chest
        /// BodyGap: between two who are not after the ball; DuelGap: with the man who has it; SkillGap: past him in a dodge. Room: how near they come by choice. Settle: how much of a new direction is taken up each tick.
        public float BodyGap = 0.82f, DuelGap = 0.64f, SkillGap = 0.42f, Room = 2.1f, Settle = 0.30f, CarrierShare = 0.12f, StandOff = 1.40f, LegBounce = 0.45f, ChestBounce = 0.28f, BodyGrip = 0.82f;
        // haiba
        public float HBeaten = 0.16f, HNutmeg = 0.28f, HFooled = 0.12f, HWallPass = 0.18f, HOneTouch = 0.08f, HTackle = 0.08f,
                     HSave = 0.07f, HGoal = 0.15f, HOneTouchGoal = 0.30f, HWastePerSecond = 0.07f, HRetreatPerSecond = 0.05f;
        public float StartHaiba = 0f;
        public int WasteAfterTicks = 300, RepeatTicks = 480, IgniteTicks = 600;
        // keeper
        public int KeeperReact = 7; public float KeeperDive = 6.0f, KeeperReach = 0.82f, KeeperError = 0.45f;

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
        /// Settle: ticks he keeps the ball before he plays it on. Range: how far out he shoots (m). Pace: his running speed
        /// against a person's. First: how often he plays it first time. Late: ticks his keeper takes to react, over the quickest.
        public int Think, React, Settle, Late; public float Tackle, Dodge, Aim, Press, Range, Pace, First;
        public static readonly StreetSkill Easy = new StreetSkill { Think = 16, React = 24, Settle = 32, Late = 3, Tackle = 0.006f, Dodge = 0.12f, Aim = 0.48f, Press = 0.80f, Range = 10f, Pace = 0.87f, First = 0f };
        public static readonly StreetSkill Normal = new StreetSkill { Think = 10, React = 17, Settle = 24, Late = 1, Tackle = 0.008f, Dodge = 0.22f, Aim = 0.42f, Press = 0.9f, Range = 9.5f, Pace = 0.90f, First = 0.2f };
        public static readonly StreetSkill Hard = new StreetSkill { Think = 9, React = 13, Settle = 18, Late = 0, Tackle = 0.011f, Dodge = 0.32f, Aim = 0.38f, Press = 0.95f, Range = 9.8f, Pace = 0.92f, First = 0.4f };
        /// The person's own team-mates, the same at every level.
        public static readonly StreetSkill Mate = new StreetSkill { Think = 7, React = 10, Settle = 12, Tackle = 0.014f, Dodge = 0.35f, Aim = 0.2f, Press = 1f, Range = 11f, Pace = 1f, First = 0.3f };
    }
}
