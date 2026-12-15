using System.Collections.Generic;
using System.Globalization;
using Hadaf.Sim.Events;

namespace Hadaf.Sim.Diagnostics
{
    /// Keeps the last N match events as readable lines for the debug event-log overlay.
    /// Reads the bus journal incrementally; never writes to the simulation.
    public sealed class EventLog
    {
        readonly int _capacity, _hz;
        readonly Queue<string> _lines = new Queue<string>();
        int _read;

        public EventLog(int capacity, int gameplayHz) { _capacity = capacity; _hz = gameplayHz; }

        public IEnumerable<string> Lines => _lines;
        public int Count => _lines.Count;
        public int TotalSeen { get; private set; }

        /// Pulls every journal entry published since the last call.
        public void Pull(EventBus bus)
        {
            var j = bus.Journal;
            if (_read > j.Count) _read = 0;                       // journal was replaced
            for (; _read < j.Count; _read++) Add(j[_read]);
        }

        public void Add(IMatchEvent e)
        {
            TotalSeen++;
            _lines.Enqueue(Describe(e, _hz));
            while (_lines.Count > _capacity) _lines.Dequeue();
        }

        public static string Clock(int tick, int hz)
        {
            float s = tick / (float)hz;
            int m = (int)(s / 60f);
            return m.ToString("00", CultureInfo.InvariantCulture) + ":" + (s - m * 60f).ToString("00.00", CultureInfo.InvariantCulture);
        }

        public static string Describe(IMatchEvent e, int hz)
        {
            string t = Clock(e.Tick, hz) + "  ";
            string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
            switch (e)
            {
                case BallTouched x: return t + $"Touch    #{x.PlayerId} {x.Part} out {F(x.OutVelocity.Length)} m/s";
                case PassAttempted x: return t + $"Pass     #{x.PasserId} -> #{x.IntendedReceiverId}";
                case ShotTaken x: return t + $"Shot     #{x.ShooterId} {F(x.Velocity.Length)} m/s spin {F(x.Spin.Length)} rad/s";
                case TackleAttempted x: return t + $"Tackle   #{x.TacklerId} on #{x.TargetId}{(x.Sliding ? " sliding" : "")} {(x.WonBall ? "won" : "lost")}";
                case FoulCommitted x: return t + $"Foul     #{x.OffenderId} on #{x.VictimId}{(x.Card != CardColour.None ? " " + x.Card : "")}";
                case AdvantagePlayed x: return t + $"Advantage {x.Beneficiary}";
                case AdvantageEnded x: return t + (x.Upheld ? $"Advantage {x.Beneficiary} upheld" : $"Advantage {x.Beneficiary} called back");
                case OffsideCalled x: return t + $"Offside  #{x.OffenderId}";
                case PossessionChanged x: return t + (x.PlayerId >= 0 ? $"Possess  #{x.PlayerId}" : $"Loose    (was #{x.PreviousId})");
                case SaveMade x: return t + $"Save     #{x.KeeperId} {(x.Caught ? "caught" : "parried")}";
                case PeriodChanged x: return t + (x.Period == 2 ? "Second half" : x.Period == 3 ? "Full time" : x.Period == 4 ? "Extra time" : x.Period == 5 ? "Extra time, second half" : "Penalty shootout");
                case PenaltyTaken x: return t + $"Penalty  {x.Side} #{x.TakerId} {(x.Scored ? "scored" : "missed")}";
                case BallOutOfPlay x: return t + $"Out      {x.Restart} to {x.AwardedTo}";
                case GoalScored x: return t + $"GOAL     {x.Side} #{x.ScorerId}{(x.OwnGoal ? " (own goal)" : "")}";
                case SubstitutionMade x: return t + $"Sub      {x.Side} #{x.OffId} -> #{x.OnId}";
                case InjuryOccurred x: return t + $"Injury   #{x.PlayerId} severity {x.Severity}";
                case WoodworkHit x: return t + $"Woodwork {F(x.Speed)} m/s";
                default: return t + e.GetType().Name;
            }
        }
    }
}
