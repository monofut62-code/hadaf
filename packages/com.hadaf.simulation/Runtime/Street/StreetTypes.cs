using System;
using Hadaf.Sim.Data;

namespace Hadaf.Sim.Street
{
    [Flags]
    public enum StreetButtons : byte { None = 0, Pass = 1, Shoot = 2, Skill = 4, Sprint = 8, Switch = 16, Ignite = 32, Lob = 64 }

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

    /// Which way he takes it, seen from the rival nearest him. Past: by him at an angle; both tackles miss it, whoever waits for the end of it wins.
    /// Through: between his legs; both tackles miss it, a man standing still shuts them. Side: rolled across; a foot misses it, a slide does not. Back: dragged away; a slide misses it, a foot does not.
    public enum StreetTrick : byte { Past, Through, Side, Back }

    public enum StreetEventType : byte
    {
        Kick, Shot, Receive, WallBounce, Post, TackleWon, TackleMissed, SkillStart, Beaten, Nutmeg, WallPass, OneTouch,
        Save, Catch, Goal, HaibaReady, Ignite, IgniteEnd, LastMinute, GoldenGoal, KickOff, FullTime, Block, Sweet, Volley, Lob, Bump, Joins, Fooled, Shut,
    }

    /// Bump: two opponents run into each other; Player gives way more, Value is the speed they met at.
    /// SkillStart, Fooled (a tackle went by the ball): Value is the StreetTrick. Shut: Player stood still and closed his legs.
    /// Value: ball speed for kicks and bounces, goal worth for Goal, haiba gained for the bold moves.
    public struct StreetEvent
    {
        public int Tick; public StreetEventType Type; public int Side, Player; public float Value; public Vec3 Pos;
    }

    public sealed class StreetPlayer
    {
        public int Id, Side; public bool Keeper;
        /// Not on the court yet (a growing match), and the tick he came on.
        public bool Off { get; internal set; } public int In { get; internal set; } = -1000;
        /// What he does better than his side.
        public StreetGift Gift;
        public Vec3 Pos, Vel; public float Heading;
        public StreetAct Act; public int ActTick, ActUntil;
        /// The tick the foot meets the ball in a pass or a shot.
        public int ActHit;
        /// Unit direction of the running action (dodge, lunge, dive).
        public Vec3 ActDir;
        public int SkillReady;
        /// The last dodge: which, and the tick it began.
        public StreetTrick Trick { get; internal set; } public int TrickTick { get; internal set; } = -1000;
        /// Ticks he has stood still on his feet.
        internal int Still;
        /// AI: he has read the dodge: until when he answers it, and which way he goes with it (nowhere: he shuts his legs).
        internal int SetUntil; internal Vec3 SetWay;
        /// Which one of the act. Tackle: 0 a foot in, 1 a slide. Stumble: 0 a foot that missed, 1 a slide that missed, 2 knocked off the ball, 3 brought down.
        /// Catch: 0 picked up, 1 out of a dive, 2 standing. Pass by a keeper: 0 rolled, 1 thrown. Dive: 0 across the goal, 1 down at the feet of a man.
        public int Kind;
        /// Keeper: where he means to meet the ball (ActHit says when).
        public Vec3 ActAt;
        public Vec3 Forward => new Vec3((float)Math.Cos(Heading), 0f, (float)Math.Sin(Heading));

        internal Vec3 Move, Sway; internal bool Sprint;          // this tick's intent
        internal Vec3 Spot; internal int SpotTick;         // where the AI is heading off the ball
        internal bool TackleFooled, Misled;
        /// Until when a knock keeps him from his full stride, and an opponent is leaning on him; the last tick he was run into.
        public int JoltUntil { get; internal set; } = -1000; public int LeanTick { get; internal set; } = -1000; internal int BumpTick = -1000;
        internal int StealTicks;
        internal int RunUntil;                             // he has played it and goes on into space for the return
        internal float Guess;                              // keeper: this shot's misjudgement, m
    }

    /// One man's own strengths, added to what his side can do; nothing by default. Pace: share of running speed; Shot: m/s; Sweet, Dodge: how often; Tackle: share more often; Reach: keeper's, m.
    /// Leg: how much further his tackle reaches, m. Feet: share by which his dodges come again sooner and leave him open for less. Touch: how much earlier a person's sweet shot begins.
    public struct StreetGift { public float Pace, Shot, Sweet, Dodge, Tackle, Reach, Leg, Feet, Touch; }

    /// Everything that shapes the feel of a street match, in one place. Metres, seconds, ticks at 60 Hz.
    public sealed class StreetTuning
    {
        // court and goals
        public float Length = 34f, Width = 19f, GoalWidth = 3.6f, GoalHeight = 2.2f, GoalDepth = 1.0f, RoofNet = 5.5f;
        public float WallRestitution = 0.80f, WallGrip = 0.97f;
        // clock
        /// The match that grows from one against one: every how many seconds of play a man comes on, how many seconds sooner for the side whose haiba is past GrowLead.
        public bool Grow; public int GrowEvery = 30, GrowEarly = 5; public float GrowLead = 0.15f;
        public int MatchSeconds = 180, GoldenSeconds = 45, LastSeconds = 30, KickOffTicks = 26, GoalTicks = 175, OwnGoalTicks = 90;
        /// After a goal: ticks until the scorer stops running and does his party piece, and until a press may cut it short.
        public int PartyTicks = 46, SkipTicks = 45;
        // running
        public float Run = 6.2f, SprintSpeed = 8.6f, WithBall = 0.95f, Accel = 32f, OffBallGrip = 0.65f, Brake = 46f, TurnRate = 13f;
        // the ball: a pass sets off at PassBase and a little more for every metre it has to go; a shot at ShotBase up to ShotBase + ShotMore
        public float PassBase = 13.2f, PassPerMetre = 0.57f, PassLeast = 14.2f, PassMost = 23f, ShotBase = 20f, ShotMore = 9.2f;
        /// A shot let go while the bar is between these is struck sweetly: harder and truer.
        public float SweetFrom = 0.70f, SweetTo = 0.93f, SweetSpeed = 3f, SweetAim = 0.35f;
        // buttons
        public int BufferTicks = 18, ShotChargeTicks = 20, PassDelay = 3, ShotDelay = 6, ThrowDelay = 12, OneTouchTicks = 14;
        public float SwitchLead = 1.8f;
        // duel
        /// One number for each StreetTrick: how long it lasts, how much of it a tackle misses, how long he is open afterwards, when the next may start, m/s.
        public int[] TrickTicks = { 20, 20, 13, 14 }, TrickSafe = { 16, 16, 13, 14 }, TrickOpen = { 12, 12, 5, 6 }, TrickAgain = { 48, 48, 34, 34 };
        public float[] TrickSpeed = { 10f, 10f, 8.5f, 6.5f };
        /// Up to what angle from the rival (rad) it is Through, Past, Side; beyond, Back. TrickFrom: how near he must be for the angle to count (m). StillTicks: how long a man must have stood to have his legs shut. Learn: how quickly the other side reads a dodge done again and again.
        public float ThroughTo = 0.40f, PastTo = 1.2f, SideTo = 2.1f, TrickFrom = 3f, SlideHook = 0.22f, Learn = 0.22f; public int StillTicks = 8;
        public int TackleTicks = 13, SlideTicks = 20, MissTicks = 13, FloorTicks = 32, KnockTicks = 15, FallTicks = 44, SafeTicks = 26;
        public float TackleSpeed = 7f, SlideSpeed = 9.4f, SlideFrom = 1.55f, TackleReach = 0.95f, ExposedReach = 1.35f, LooseTackle = 0.18f, LooseSlide = 0.5f;
        // bodies: how much of a push the man on the ball takes, how near a defender stands off, how lively the ball comes off a leg and a chest
        /// BodyGap: between two who are not after the ball; DuelGap: with the man who has it; SkillGap: past him in a dodge. Room: how near they come by choice. Settle: how much of a new direction is taken up each tick.
        public float BodyGap = 0.82f, DuelGap = 0.64f, SkillGap = 0.48f, Room = 2.4f, Settle = 0.30f, CarrierShare = 0.12f, StandOff = 1.40f, LegBounce = 0.45f, ChestBounce = 0.28f, BodyGrip = 0.82f;
        /// A knock: from what closing speed it is felt, ticks of it for each m/s, at most, and what is left of his grip meanwhile. LeanPace: running with a man against him. Cover: how much shorter a foot reaches round a body for the ball.
        public float BumpFrom = 2.6f, JoltPerSpeed = 2.4f, JoltGrip = 0.45f, LeanCarrier = 0.95f, LeanOther = 0.97f, Cover = 0.20f; public int JoltMost = 13;
        // haiba
        public float HBeaten = 0.22f, HNutmeg = 0.38f, HFooled = 0.16f, HWallPass = 0.24f, HOneTouch = 0.12f, HTackle = 0.10f, HVolley = 0.25f,
                     HSave = 0.09f, HGoal = 0.20f, HOneTouchGoal = 0.30f, HWastePerSecond = 0.07f, HRetreatPerSecond = 0.05f;
        public float StartHaiba = 0f;
        public int WasteAfterTicks = 240, RepeatTicks = 420, IgniteTicks = 600;
        // keeper
        public int KeeperReact = 6; public float KeeperDive = 6.6f, KeeperReach = 0.82f, KeeperError = 0.45f, SmotherFrom = 2.0f, SmotherReach = 1.0f;
        /// How long a person may keep it in his keeper's hands before the keeper gives it out himself; how long a dodge pressed too early waits.
        public int HoldTicks = 210, SkillBuffer = 14;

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
        /// Out: how near goal (m) a man alone with the ball brings the keeper out to him (0: he stays).
        public int Think, React, Settle, Late; public float Tackle, Dodge, Aim, Press, Range, Pace, First, Sweet, Out;
        /// He runs on after his pass, breaks in behind, lifts the ball over a leg, looks for the better placed man and covers the shot.
        public bool Wise;
        public static readonly StreetSkill Easy = new StreetSkill { Think = 14, React = 21, Settle = 28, Late = 3, Tackle = 0.005f, Dodge = 0.12f, Aim = 0.50f, Press = 0.78f, Range = 10f, Pace = 0.85f, First = 0f, Sweet = 0.05f };
        public static readonly StreetSkill Normal = new StreetSkill { Think = 13, React = 19, Settle = 28, Late = 2, Tackle = 0.006f, Dodge = 0.22f, Aim = 0.51f, Press = 0.85f, Range = 9f, Pace = 0.86f, First = 0.12f, Sweet = 0.1f, Out = 3.8f, Wise = true };
        public static readonly StreetSkill Hard = new StreetSkill { Think = 10, React = 15, Settle = 23, Late = 1, Tackle = 0.008f, Dodge = 0.3f, Aim = 0.47f, Press = 0.88f, Range = 9.4f, Pace = 0.855f, First = 0.3f, Sweet = 0.25f, Out = 4.2f, Wise = true };
        /// The person's own team-mates, the same at every level.
        public static readonly StreetSkill Mate = new StreetSkill { Think = 6, React = 9, Settle = 10, Tackle = 0.010f, Dodge = 0.35f, Aim = 0.2f, Press = 1f, Range = 11f, Pace = 1f, First = 0.3f, Sweet = 0.2f, Out = 7.5f, Wise = true };
    }
}
