using System;
using System.Globalization;
using System.Text;
using Hadaf.Sim.Events;
using Hadaf.Sim.Match;

namespace Hadaf.Sim.Diagnostics
{
    /// Per-match statistics for the AI acceptance ranges (AI Architecture §6). Call Observe() after every Step.
    ///
    /// Definitions:
    /// - Possession: open-play ticks credited to the last team that had the ball (a player in possession or a keeper
    ///   holding it); restarts are not counted.
    /// - Pass completed: the next player to gain possession after a pass is a teammate of the passer. A pass ends as
    ///   failed when an opponent gains it, or play stops first (out of play, foul, offside). A teammate who plays the
    ///   ball on first time (a pass or shot without taking possession) also completes it.
    /// - Idle: a player (not sent off) moving slower than 0.3 m/s for more than 3 s continuously while the ball is
    ///   in open play. Each such stretch counts once.
    public sealed class MatchStatsCollector
    {
        public const float IdleSpeed = 0.3f, IdleSeconds = 3f;

        public int Goals, HomeGoals, AwayGoals, Shots, ShotsOnTarget, Passes, PassesCompleted, Fouls, Yellows, Reds,
                   Offsides, Advantages, Tackles, Saves, Corners, IdleOccurrences, IdleKeeper;
        public readonly int[] PossessionTicks = new int[2];
        public int Ticks;
        public double MaxIdleSeconds;

        readonly MatchSimulation _s;
        readonly int[] _idle = new int[22];
        int _passTeam = -1, _lastTeam = -1, _passer = -1;

        bool FirstTime(int player) => _passTeam >= 0 && player != _passer && (int)_s.Players[player].Side == _passTeam;

        public MatchStatsCollector(MatchSimulation s)
        {
            _s = s;
            s.Events.Subscribe<GoalScored>(e => { Goals++; if (e.Side == TeamSide.Home) HomeGoals++; else AwayGoals++; EndPass(false); });
            s.Events.Subscribe<ShotTaken>(e => { Shots++; EndPass(FirstTime(e.ShooterId)); });
            s.Events.Subscribe<SaveMade>(e => ShotsOnTarget++);
            s.Events.Subscribe<PassAttempted>(e => { EndPass(FirstTime(e.PasserId)); Passes++; _passTeam = (int)s.Players[e.PasserId].Side; _passer = e.PasserId; });
            s.Events.Subscribe<PossessionChanged>(e =>
            {
                if (e.PlayerId < 0) return;
                int team = (int)s.Players[e.PlayerId].Side;
                _lastTeam = team;
                if (_passTeam >= 0) EndPass(team == _passTeam);
            });
            s.Events.Subscribe<FoulCommitted>(e =>
            {
                Fouls++;
                if (e.Card == CardColour.Yellow) Yellows++;
                else if (e.Card == CardColour.SecondYellow) { Yellows++; Reds++; }
                else if (e.Card == CardColour.Red) Reds++;
                EndPass(false);
            });
            s.Events.Subscribe<OffsideCalled>(e => { Offsides++; EndPass(false); });
            s.Events.Subscribe<AdvantagePlayed>(e => Advantages++);
            s.Events.Subscribe<TackleAttempted>(e => Tackles++);
            s.Events.Subscribe<BallOutOfPlay>(e => { if (e.Restart == Restart.CornerKick) Corners++; EndPass(false); });
        }

        void EndPass(bool completed)
        {
            if (_passTeam < 0) return;
            if (completed) PassesCompleted++;
            _passTeam = -1;
        }

        /// Shots that a keeper saved or that scored (a lower bound of shots on target: no shot-frame check).
        public int OnTargetLowerBound => ShotsOnTarget + Goals;

        public void Observe()
        {
            var s = _s;
            if (s.Period == Period.FullTime || s.Period == Period.Shootout) return;
            Ticks++;
            if (s.RestartPending) { Array.Clear(_idle, 0, 22); return; }
            int holder = s.KeeperHolding >= 0 ? s.KeeperHolding : s.Possessor;
            if (holder >= 0) _lastTeam = (int)s.Players[holder].Side;
            if (_lastTeam >= 0) PossessionTicks[_lastTeam]++;
            int limit = (int)(IdleSeconds * s.Config.Clock.GameplayHz);
            for (int i = 0; i < 22; i++)
            {
                if (s.SentOff(i) || s.IsHuman(i) || s.Players[i].Vel.Flat.Length >= IdleSpeed) { _idle[i] = 0; continue; }
                _idle[i]++;
                MaxIdleSeconds = Math.Max(MaxIdleSeconds, _idle[i] / (double)s.Config.Clock.GameplayHz);
                if (_idle[i] == limit + 1) { if (s.IsKeeper(i)) IdleKeeper++; else IdleOccurrences++; }
            }
        }

        public int MissedFouls => _s.MissedFouls;
        public float PassCompletion => Passes == 0 ? 0f : PassesCompleted / (float)Passes;
        /// Possession share of the side with more of the ball.
        public float StrongerPossession
        {
            get { int t = PossessionTicks[0] + PossessionTicks[1]; return t == 0 ? 0.5f : Math.Max(PossessionTicks[0], PossessionTicks[1]) / (float)t; }
        }
        public float HomePossession { get { int t = PossessionTicks[0] + PossessionTicks[1]; return t == 0 ? 0.5f : PossessionTicks[0] / (float)t; } }

        public string ToJson(ulong seed, int halfSeconds, double usPerTick)
        {
            var c = CultureInfo.InvariantCulture;
            var b = new StringBuilder();
            b.Append('{');
            b.AppendFormat(c, "\"seed\":{0},\"halfSeconds\":{1},\"ticks\":{2},\"score\":\"{3}-{4}\",\"goals\":{5},\"shots\":{6},\"onTargetLowerBound\":{7},",
                seed, halfSeconds, Ticks, HomeGoals, AwayGoals, Goals, Shots, OnTargetLowerBound);
            b.AppendFormat(c, "\"passes\":{0},\"passesCompleted\":{1},\"passCompletion\":{2:0.000},\"homePossession\":{3:0.000},\"strongerPossession\":{4:0.000},",
                Passes, PassesCompleted, PassCompletion, HomePossession, StrongerPossession);
            b.AppendFormat(c, "\"fouls\":{0},\"missedFouls\":{1},\"yellows\":{2},\"reds\":{3},\"offsides\":{4},\"advantages\":{5},\"tackles\":{6},\"saves\":{7},\"corners\":{8},",
                Fouls, _s.MissedFouls, Yellows, Reds, Offsides, Advantages, Tackles, ShotsOnTarget, Corners);
            b.AppendFormat(c, "\"idleOutfield\":{0},\"idleKeeper\":{1},\"maxIdleSeconds\":{2:0.00},\"usPerTick\":{3:0.0}", IdleOccurrences, IdleKeeper, MaxIdleSeconds, usPerTick);
            b.Append('}');
            return b.ToString();
        }
    }
}
