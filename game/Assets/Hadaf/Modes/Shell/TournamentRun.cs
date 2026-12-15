using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hadaf.Platform;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Events;
using UnityEngine;

namespace Hadaf.Modes
{
    /// The tournament being played: its rules and results (Tournament), how the human's matches are played, and the
    /// other matches of each round, which run as full simulations on worker threads while the menus stay live.
    public sealed class TournamentRun
    {
        /// Half length of the matches nobody plays: long enough for football scores (about two goals a match).
        const int OthersHalfSeconds = 900;

        public readonly Tournament T;
        readonly MatchRequest _settings;
        Task<MatchScore[]> _work;
        List<Fixture> _playing;
        float _startedAt;
        int _done, _seen;

        public TournamentRun(TournamentFormat format, int clubs, string human, MatchRequest settings, ulong seed)
        {
            // The human's club and others drawn from the rest.
            var rng = new Hadaf.Sim.DetRng(seed, 6);
            var rest = ClubMatch.Db.Clubs.Select(c => c.Id).Where(id => id != human).ToList();
            var entry = new List<string> { human };
            while (entry.Count < clubs) { int i = rng.Range(0, rest.Count); entry.Add(rest[i]); rest.RemoveAt(i); }
            T = new Tournament(format, entry, human, seed);
            _settings = settings.With(new ClubMatch());
        }

        public bool Busy => _work != null;
        /// How far the other matches have got.
        public int Finished => _seen;
        public int Started => _playing?.Count ?? 0;

        /// The human's next match, with kits that do not clash. Null when there is none this round.
        public MatchRequest Next()
        {
            var f = T.Mine;
            if (f == null || Busy) return null;
            var clubs = new ClubMatch();
            clubs.SetHome(ClubMatch.Db.Find(f.Home)); clubs.SetAway(ClubMatch.Db.Find(f.Away));
            var rq = _settings.With(clubs);
            rq.Fixture = f;
            rq.Side = f.Home == T.Human ? TeamSide.Home : TeamSide.Away;
            return rq;
        }

        /// Starts the rest of the round once the human has no match left in it.
        public void PlayOthers()
        {
            if (Busy || T.Over || T.Mine != null) return;
            _playing = T.Others; _done = _seen = 0;
            _startedAt = Time.realtimeSinceStartup;
            var list = _playing; var db = ClubMatch.Db;
            var configs = list.Select(_ => { var c = ConfigSource.LoadSim(); c.Clock.MatchHalfSeconds = OthersHalfSeconds; return c; }).ToArray();
            var limit = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, SystemInfo.processorCount - 2) };     // two are left for drawing the menus
            _work = Task.Run(() =>
            {
                var scores = new MatchScore[list.Count];
                Parallel.For(0, list.Count, limit, i => { scores[i] = HeadlessMatch.Play(configs[i], db, list[i]); Interlocked.Increment(ref _done); });
                return scores;
            });
        }

        /// Records the results when they are all ready. True when the screen has something new to show.
        public bool Poll()
        {
            int done = Volatile.Read(ref _done);
            if (_work != null && !_work.IsCompleted) { if (done == _seen) return false; _seen = done; return true; }
            if (_work == null) return false;
            var ready = _work; _work = null;
            var scores = ready.Result;                                  // throws what a match threw
            for (int i = 0; i < scores.Length; i++) T.Record(_playing[i], scores[i]);
            Debug.Log($"HADAF_CUP round played matches={scores.Length} seconds={Time.realtimeSinceStartup - _startedAt:0.0}");
            return true;
        }
    }
}
