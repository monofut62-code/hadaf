namespace Hadaf.Sim.Events
{
    /// Typed match events (Master Prompt §6). The simulation publishes them; presentation,
    /// audio, UI, commentary and statistics only consume them. All are immutable value types
    /// stamped with the gameplay tick on which they happened.
    public interface IMatchEvent { int Tick { get; } }

    public enum TeamSide : byte { Home = 0, Away = 1 }
    public enum BodyPart : byte { RightFoot, LeftFoot, Head, Chest, Thigh, Hand, Other }
    public enum Restart : byte { ThrowIn, GoalKick, CornerKick, FreeKickDirect, FreeKickIndirect, Penalty, KickOff, DropBall }
    public enum CardColour : byte { None, Yellow, SecondYellow, Red }

    public readonly struct BallTouched : IMatchEvent
    {
        public int Tick { get; }
        public readonly int PlayerId; public readonly BodyPart Part; public readonly Vec3 Position; public readonly Vec3 OutVelocity;
        public BallTouched(int tick, int playerId, BodyPart part, Vec3 pos, Vec3 outVel)
        { Tick = tick; PlayerId = playerId; Part = part; Position = pos; OutVelocity = outVel; }
    }

    public readonly struct PassAttempted : IMatchEvent
    {
        public int Tick { get; }
        public readonly int PasserId, IntendedReceiverId; public readonly Vec3 Target;
        public PassAttempted(int tick, int passer, int receiver, Vec3 target) { Tick = tick; PasserId = passer; IntendedReceiverId = receiver; Target = target; }
    }

    public readonly struct ShotTaken : IMatchEvent
    {
        public int Tick { get; }
        public readonly int ShooterId; public readonly Vec3 Origin, Velocity, Spin;
        public ShotTaken(int tick, int shooter, Vec3 origin, Vec3 vel, Vec3 spin) { Tick = tick; ShooterId = shooter; Origin = origin; Velocity = vel; Spin = spin; }
    }

    public readonly struct TackleAttempted : IMatchEvent
    {
        public int Tick { get; }
        public readonly int TacklerId, TargetId; public readonly bool Sliding, WonBall;
        public TackleAttempted(int tick, int tackler, int target, bool sliding, bool won) { Tick = tick; TacklerId = tackler; TargetId = target; Sliding = sliding; WonBall = won; }
    }

    public readonly struct FoulCommitted : IMatchEvent
    {
        public int Tick { get; }
        public readonly int OffenderId, VictimId; public readonly Vec3 Position; public readonly CardColour Card;
        public FoulCommitted(int tick, int offender, int victim, Vec3 pos, CardColour card) { Tick = tick; OffenderId = offender; VictimId = victim; Position = pos; Card = card; }
    }

    public readonly struct AdvantagePlayed : IMatchEvent
    {
        public int Tick { get; }
        public readonly int FoulTick; public readonly TeamSide Beneficiary;
        public AdvantagePlayed(int tick, int foulTick, TeamSide side) { Tick = tick; FoulTick = foulTick; Beneficiary = side; }
    }

    /// End of an advantage (Law 5.3): upheld (play went on) or called back (the original foul is penalised).
    public readonly struct AdvantageEnded : IMatchEvent
    {
        public int Tick { get; }
        public readonly int FoulTick; public readonly TeamSide Beneficiary; public readonly bool Upheld;
        public AdvantageEnded(int tick, int foulTick, TeamSide side, bool upheld) { Tick = tick; FoulTick = foulTick; Beneficiary = side; Upheld = upheld; }
    }

    public readonly struct OffsideCalled : IMatchEvent
    {
        public int Tick { get; }
        public readonly int OffenderId, PassTick; public readonly Vec3 Position;
        public OffsideCalled(int tick, int offender, int passTick, Vec3 pos) { Tick = tick; OffenderId = offender; PassTick = passTick; Position = pos; }
    }

    /// Possession moved: to a player (Id >= 0) or to nobody (-1, a loose ball).
    public readonly struct PossessionChanged : IMatchEvent
    {
        public int Tick { get; }
        public readonly int PlayerId, PreviousId;
        public PossessionChanged(int tick, int player, int previous) { Tick = tick; PlayerId = player; PreviousId = previous; }
    }

    /// A goalkeeper caught (Caught) or parried the ball.
    public readonly struct SaveMade : IMatchEvent
    {
        public int Tick { get; }
        public readonly int KeeperId; public readonly bool Caught;
        public SaveMade(int tick, int keeper, bool caught) { Tick = tick; KeeperId = keeper; Caught = caught; }
    }

    /// The match moved to a new period: 2 = second half, 3 = full time, 4 and 5 extra time, 6 = shootout (Match.Period).
    public readonly struct PeriodChanged : IMatchEvent
    {
        public int Tick { get; }
        public readonly byte Period;
        public PeriodChanged(int tick, byte period) { Tick = tick; Period = period; }
    }

    public readonly struct BallOutOfPlay : IMatchEvent
    {
        public int Tick { get; }
        public readonly Restart Restart; public readonly TeamSide AwardedTo; public readonly Vec3 Position;
        public BallOutOfPlay(int tick, Restart restart, TeamSide awardedTo, Vec3 pos) { Tick = tick; Restart = restart; AwardedTo = awardedTo; Position = pos; }
    }

    public readonly struct GoalScored : IMatchEvent
    {
        public int Tick { get; }
        public readonly TeamSide Side; public readonly int ScorerId; public readonly bool OwnGoal;
        public GoalScored(int tick, TeamSide side, int scorer, bool ownGoal) { Tick = tick; Side = side; ScorerId = scorer; OwnGoal = ownGoal; }
    }

    /// A kick of a penalty shootout is decided. It does not count as a goal of the match (no GoalScored).
    public readonly struct PenaltyTaken : IMatchEvent
    {
        public int Tick { get; }
        public readonly TeamSide Side; public readonly int TakerId; public readonly bool Scored;
        public PenaltyTaken(int tick, TeamSide side, int taker, bool scored) { Tick = tick; Side = side; TakerId = taker; Scored = scored; }
    }

    public readonly struct SubstitutionMade : IMatchEvent
    {
        public int Tick { get; }
        public readonly int OffId, OnId; public readonly TeamSide Side;
        public SubstitutionMade(int tick, TeamSide side, int off, int on) { Tick = tick; Side = side; OffId = off; OnId = on; }
    }

    public readonly struct InjuryOccurred : IMatchEvent
    {
        public int Tick { get; }
        public readonly int PlayerId; public readonly byte Severity;
        public InjuryOccurred(int tick, int player, byte severity) { Tick = tick; PlayerId = player; Severity = severity; }
    }

    /// Ball hit a post or the crossbar (needed by audio and commentary).
    public readonly struct WoodworkHit : IMatchEvent
    {
        public int Tick { get; }
        public readonly Vec3 Position; public readonly float Speed;
        public WoodworkHit(int tick, Vec3 pos, float speed) { Tick = tick; Position = pos; Speed = speed; }
    }
}
