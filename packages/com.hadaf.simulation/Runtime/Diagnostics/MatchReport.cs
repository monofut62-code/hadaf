using System.Collections.Generic;
using Hadaf.Sim.Events;
using Hadaf.Sim.Match;

namespace Hadaf.Sim.Diagnostics
{
    /// What the players see on the pause and results screens (M5): the goals in order and the statistics of each team.
    /// Listens to the event bus and reads the state; it never changes the match. Call Observe() after every Step.
    /// Passes and possession follow the definitions of MatchStatsCollector. A shot is on target when a keeper saves
    /// it or it goes in. A ball that goes in without a shot (a pass or cross nobody touched) counts as a shot on target.
    public sealed class MatchReport
    {
        public sealed class Team
        {
            public int Goals, Shots, OnTarget, Saves, Passes, PassesCompleted, TacklesWon, Corners, Fouls, Offsides, Yellows, Reds, PossessionTicks;
            public int PassAccuracy => Passes == 0 ? 0 : (int)(100f * PassesCompleted / Passes + 0.5f);
        }

        public readonly struct Goal
        {
            public readonly TeamSide Side; public readonly int ScorerId; public readonly bool OwnGoal; public readonly int Minute;
            public Goal(TeamSide side, int scorer, bool own, int minute) { Side = side; ScorerId = scorer; OwnGoal = own; Minute = minute; }
        }

        public readonly Team Home = new Team(), Away = new Team();
        public readonly List<Goal> Goals = new List<Goal>();
        public Team Of(TeamSide s) => s == TeamSide.Home ? Home : Away;

        /// Home share of possession in whole per cent; the away share is the rest, so the two always add up to 100.
        public int HomePossession
        {
            get { int t = Home.PossessionTicks + Away.PossessionTicks; return t == 0 ? 50 : (int)(100f * Home.PossessionTicks / t + 0.5f); }
        }

        enum Shot { None, Live, Counted }          // Counted: already on target (saved), so a rebound off the keeper is not a second shot

        readonly MatchSimulation _s;
        int _passTeam = -1, _passer = -1, _lastTeam = -1;
        Shot _shot; TeamSide _shotSide;

        public MatchReport(MatchSimulation s)
        {
            _s = s;
            var ev = s.Events;
            ev.Subscribe<PassAttempted>(e => { EndPass(FirstTime(e.PasserId)); _shot = Shot.None; _passTeam = (int)SideOf(e.PasserId); _passer = e.PasserId; Of(SideOf(e.PasserId)).Passes++; });
            ev.Subscribe<ShotTaken>(e => { if (_s.Period == Period.Shootout) return; EndPass(FirstTime(e.ShooterId)); _shot = Shot.Live; _shotSide = SideOf(e.ShooterId); Of(_shotSide).Shots++; });
            ev.Subscribe<SaveMade>(e =>
            {
                if (_s.Period == Period.Shootout) return;                    // Law 10: the kicks are not part of the match
                var keeper = SideOf(e.KeeperId);
                if (_shot == Shot.Live && _shotSide != keeper) { _shot = Shot.Counted; Of(_shotSide).OnTarget++; Of(keeper).Saves++; }
            });
            ev.Subscribe<GoalScored>(e =>
            {
                EndPass(false);
                var t = Of(e.Side);
                t.Goals++;
                if (_shot == Shot.Live && _shotSide == e.Side) t.OnTarget++;
                else if (!e.OwnGoal && !(_shot == Shot.Counted && _shotSide == e.Side)) { t.Shots++; t.OnTarget++; }
                _shot = Shot.None;
                Goals.Add(new Goal(e.Side, e.ScorerId, e.OwnGoal, Minute));
            });
            ev.Subscribe<PossessionChanged>(e =>
            {
                if (e.PlayerId < 0) return;
                int team = (int)SideOf(e.PlayerId);
                _lastTeam = team;
                // The keeper gains the ball just before SaveMade is published: his possession does not end the shot.
                if (!s.IsKeeper(e.PlayerId)) _shot = Shot.None;
                if (_passTeam >= 0) EndPass(team == _passTeam);
            });
            ev.Subscribe<TackleAttempted>(e => { if (e.WonBall) Of(SideOf(e.TacklerId)).TacklesWon++; });
            ev.Subscribe<FoulCommitted>(e =>
            {
                EndPass(false);
                var t = Of(SideOf(e.OffenderId));
                t.Fouls++;
                if (e.Card == CardColour.Yellow || e.Card == CardColour.SecondYellow) t.Yellows++;
                if (e.Card == CardColour.Red || e.Card == CardColour.SecondYellow) t.Reds++;
            });
            ev.Subscribe<OffsideCalled>(e => { EndPass(false); Of(SideOf(e.OffenderId)).Offsides++; });
            ev.Subscribe<BallOutOfPlay>(e => { EndPass(false); if (e.Restart == Restart.CornerKick) Of(e.AwardedTo).Corners++; });
        }

        /// The match minute on a 90-minute clock, as football counts it (the first minute is 1).
        public int Minute
        {
            get
            {
                int end = _s.Period == Period.FirstHalf ? 45 : _s.Period == Period.SecondHalf ? 90 : _s.Period == Period.ExtraFirst ? 105 : _s.PlayedExtraTime ? 120 : 90;
                return System.Math.Min(end, 1 + _s.ClockSeconds / 60);
            }
        }

        public void Observe()
        {
            if (_s.Period == Period.FullTime || _s.Period == Period.Shootout || _s.RestartPending) return;
            int holder = _s.KeeperHolding >= 0 ? _s.KeeperHolding : _s.Possessor;
            if (holder >= 0) _lastTeam = (int)SideOf(holder);
            if (_lastTeam >= 0) Of((TeamSide)_lastTeam).PossessionTicks++;
        }

        TeamSide SideOf(int player) => _s.Players[player].Side;
        bool FirstTime(int player) => _passTeam >= 0 && player != _passer && (int)SideOf(player) == _passTeam;
        void EndPass(bool completed)
        {
            if (_passTeam < 0) return;
            if (completed) Of((TeamSide)_passTeam).PassesCompleted++;
            _passTeam = -1;
        }
    }
}
