using System;
using System.Collections.Generic;
using Hadaf.Sim.AI;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;

namespace Hadaf.Sim.Training
{
    public enum DrillKind : byte { Passing, Shooting, Dribbling, Defending }

    /// What just happened, for the banner. The points each is worth are in TrainingDrill.Worth.
    public enum DrillCall : byte { None, Pass, PassTarget, Lost, Goal, GoalCorner, Saved, Missed, TimeUp, Gate, Course, Won, Held, Keeper, Beaten, Foul }

    public enum Medal : byte { None, Bronze, Silver, Gold }

    /// A gate of the dribbling course: the line between two cones, across the pitch.
    public readonly struct DrillGate
    {
        public readonly Vec3 Pos;
        public DrillGate(Vec3 pos) { Pos = pos; }
        public const float HalfWidth = 2f;
    }

    /// The match's own AI, except that some players keep to a spot and everyone waits while the ball is dead.
    public sealed class DrillBrain : IMatchBrain
    {
        public readonly FootballBrain Inner;
        public readonly Vec3?[] Hold = new Vec3?[22];
        public DrillBrain(FootballBrain inner) { Inner = inner; }

        public void Decide(MatchSimulation s, PlayerCommand[] cmd, bool[] human)
        {
            Inner.Decide(s, cmd, human);
            for (int i = 0; i < 22; i++)
            {
                if (human[i] || s.SentOff(i)) continue;
                if (s.BallDead) cmd[i] = default;
                else if (Hold[i].HasValue && s.PassReceiver != i && s.Possessor != i) cmd[i] = FootballBrain.GoTo(s, i, Hold[i].Value);
            }
        }
        public void Hash(ref StateHasher h) { Inner.Hash(ref h); foreach (var p in Hold) h.Add(p ?? Vec3.Zero); }
        public float ErrorScale(TeamSide side) => Inner.ErrorScale(side);
    }

    /// A scored training drill (M5 P8) played on MatchSimulation. The human is always the home team, which attacks +X.
    ///   Passing    six players in a ring keep the ball from the defenders for a minute; one of them is marked
    ///   Shooting   ten balls from around the area against the goalkeeper, the last five with a defender in the way
    ///   Dribbling  ten gates against the clock, two of them guarded
    ///   Defending  eight attacks to stop before the goalkeeper has to; a second attacker joins, sooner on the higher levels
    /// Use: make the simulation, then this, then AfterStep() after every Step. Everything follows from the seed and the
    /// input, so a recording of a drill replays like a match.
    public sealed class TrainingDrill
    {
        public readonly DrillKind Kind;
        public readonly MatchSimulation Sim;
        public int Score { get; private set; }
        /// Balls or attacks played so far and in all (0 in the drills that run against the clock).
        public int Attempt { get; private set; }
        public int Attempts { get; private set; }
        /// Time left: of the drill when it runs against the clock, else of this ball.
        public float SecondsLeft => Math.Max(0f, _ticksLeft / (float)Hz);
        public bool Timed => Attempts == 0;
        public bool Over => Sim.Period == Period.FullTime;
        /// The last thing that happened and when.
        public DrillCall Call { get; private set; }
        public int CallTick { get; private set; } = -1;
        public int CallPoints { get; private set; }
        /// How often each thing happened (for the result).
        public readonly int[] Count = new int[Enum.GetValues(typeof(DrillCall)).Length];
        /// Passing: the marked teammate. -1 in the other drills.
        public int Target { get; private set; } = -1;
        /// Dribbling: the course and the gate to go through next.
        public IReadOnlyList<DrillGate> Gates => _gates;
        public int NextGate { get; private set; }
        /// How often play has been set up (the view cuts when it changes).
        public int Starts { get; private set; }
        /// Dribbling: the points for the time left at the end of the course.
        public int CourseBonus { get; private set; }

        public const float PassingSeconds = 60f, DribblingSeconds = 45f, ShotSeconds = 8f, AttackSeconds = 14f;
        public const int Shots = 10, Attacks = 8, GateCount = 10;
        const float PauseSeconds = 1.3f, CornerZ = 2.5f, RingRadius = 11f;
        const int TeamMate = 5;                               // first of the six in the ring
        static readonly Vec3 Ring = new Vec3(-24f, 0f, 0f);   // in their own half: no offside (Law 11)

        readonly List<DrillGate> _gates = new List<DrillGate>();
        readonly DetRng _rng;
        readonly DrillBrain _brain;
        readonly int _level;
        int _ticksLeft, _resumeAt = -1, _passer = -1, _passTarget = -1, _wonSince = -1, _looseSince = -1;
        bool _shot, _ballOut, _fouled;
        Vec3 _lastBall;
        DrillCall _pending; int _hz;
        int Hz => _hz;

        /// Points, in the order of DrillCall.
        public static int Worth(DrillCall c)
        {
            switch (c)
            {
                case DrillCall.Pass: return 1;
                case DrillCall.PassTarget: return 3;
                case DrillCall.Goal: return 2;
                case DrillCall.GoalCorner: return 3;
                case DrillCall.Saved: case DrillCall.Held: return 1;
                case DrillCall.Gate: return 2;
                case DrillCall.Won: return 3;
                default: return 0;
            }
        }

        /// The score for bronze, silver and gold.
        public static int[] Thresholds(DrillKind k) => k == DrillKind.Passing ? new[] { 15, 30, 45 } : k == DrillKind.Shooting ? new[] { 8, 14, 20 }
            : k == DrillKind.Dribbling ? new[] { 14, 24, 32 } : new[] { 10, 15, 20 };

        public static Medal MedalFor(DrillKind k, int score)
        {
            var t = Thresholds(k);
            return score >= t[2] ? Medal.Gold : score >= t[1] ? Medal.Silver : score >= t[0] ? Medal.Bronze : Medal.None;
        }
        public Medal Medal => MedalFor(Kind, Score);

        /// <paramref name="sim"/> must not have been stepped and must have the match's own AI, already set to its level.
        public TrainingDrill(MatchSimulation sim, DrillKind kind, ulong seed)
        {
            Sim = sim; Kind = kind;
            _hz = sim.Config.Clock.GameplayHz;
            _rng = new DetRng(seed, 77);
            var inner = (FootballBrain)sim.Brain;
            _level = inner.Teams[1].Difficulty.Level;
            sim.Brain = _brain = new DrillBrain(inner);
            sim.Events.Subscribe<GoalScored>(OnGoal);
            sim.Events.Subscribe<SaveMade>(e => { if (Kind == DrillKind.Shooting) Settle(_shot ? DrillCall.Saved : DrillCall.Lost); else if (Kind == DrillKind.Defending) Settle(DrillCall.Keeper); });
            sim.Events.Subscribe<ShotTaken>(e => _shot = true);
            sim.Events.Subscribe<BallOutOfPlay>(e => _ballOut = true);
            sim.Events.Subscribe<OffsideCalled>(e => Settle(Kind == DrillKind.Defending ? DrillCall.Held : DrillCall.Lost));
            sim.Events.Subscribe<FoulCommitted>(e =>
            {
                bool ours = Sim.Players[e.OffenderId].Side == TeamSide.Home;
                _fouled = !ours;                                              // a foul on us costs nothing: the ball is played again
                if (Kind == DrillKind.Defending) _fouled = false;
                Settle(!ours && Kind == DrillKind.Defending ? DrillCall.Won : DrillCall.Foul);
            });
            sim.Events.Subscribe<PassAttempted>(e => { if (Sim.Players[e.PasserId].Side == TeamSide.Home) { _passer = e.PasserId; _passTarget = Target; } });
            sim.AutoSwitch = kind == DrillKind.Defending;
            Attempts = kind == DrillKind.Shooting ? Shots : kind == DrillKind.Defending ? Attacks : 0;
            if (kind == DrillKind.Passing) _ticksLeft = (int)(PassingSeconds * _hz);
            if (kind == DrillKind.Dribbling)
            {
                _ticksLeft = (int)(DribblingSeconds * _hz);
                // A winding course: a ball at a runner's feet turns a little at each touch, so no gate asks for a sharp turn.
                float wide = _rng.Range(5.5f, 7.5f) * (_rng.Range(0, 2) == 0 ? -1f : 1f), phase = _rng.Range(-0.5f, 0.5f);
                for (int i = 0; i < GateCount; i++)
                    _gates.Add(new DrillGate(new Vec3(-40f + 8f * i, 0f, wide * (float)(Math.Sin(0.7 * i + phase) - Math.Sin(phase)))));
            }
            Begin();
        }

        // ---- starting positions ----

        readonly List<DrillPlace> _places = new List<DrillPlace>();
        void Put(int id, Vec3 pos, Vec3 facing, Vec3? hold = null) { _places.Add(new DrillPlace(id, pos, facing)); _brain.Hold[id] = hold; }
        static Vec3 P(float x, float z) => new Vec3(x, 0f, z);

        void Begin()
        {
            _places.Clear(); Array.Clear(_brain.Hold, 0, 22);
            if (_fouled && Attempts > 0) Attempt--;
            _fouled = false;
            _resumeAt = -1; _passer = -1; _wonSince = -1; _looseSince = -1; _shot = false; _ballOut = false;
            float hl = Sim.HalfLength;
            switch (Kind)
            {
                case DrillKind.Passing:
                {
                    for (int k = 0; k < 6; k++)
                    {
                        double a = Math.PI / 3 * k;
                        var at = Ring + P((float)Math.Cos(a) * RingRadius, (float)Math.Sin(a) * RingRadius);
                        Put(TeamMate + k, at, Ring, at);
                    }
                    Put(17, Ring + P(0f, _rng.Range(-2f, 2f)), Ring + P(-9f, 0f));
                    if (_level >= 4) Put(18, Ring + P(3f, _rng.Range(-3f, 3f)), Ring + P(-9f, 0f));
                    int holder = TeamMate + _rng.Range(0, 6);
                    var h = Place(holder).Pos;
                    NewTarget(holder);
                    Start(h + (Ring - h).Normalized * 0.6f, holder);
                    break;
                }
                case DrillKind.Shooting:
                {
                    Attempt++; _ticksLeft = (int)(ShotSeconds * Hz);
                    float z = _rng.Range(-13f, 13f), x = hl - _rng.Range(17f, 24f);
                    var at = P(x, z); var goal = P(hl, 0f);
                    var to = (goal - at).Normalized;
                    Put(10, at, goal);
                    Put(11, P(hl - 1.5f, z * 0.1f), at);
                    if (Attempt > Shots / 2) Put(13, at + to * 6f + P(-to.Z, to.X) * _rng.Range(-2.5f, 2.5f), at);
                    Start(at + to * 0.7f, 10);
                    break;
                }
                case DrillKind.Dribbling:
                {
                    // From the start, or after losing the ball from the last gate passed..
                    var from = NextGate == 0 ? P(_gates[0].Pos.X - 7f, 0f) : _gates[NextGate - 1].Pos + P(0.8f, 0f);
                    var next = _gates[Math.Min(NextGate, GateCount - 1)].Pos;
                    Put(10, from, next);
                    foreach (var (id, gate) in Guards()) if (gate >= NextGate) { var g = _gates[gate].Pos + P(2.2f, 0f); Put(id, g, from, g); }
                    Start(from + (next - from).Normalized * 0.7f, 10);
                    break;
                }
                default:
                {
                    Attempt++; _ticksLeft = (int)(AttackSeconds * Hz);
                    var goal = P(-hl, 0f);
                    float z = _rng.Range(-14f, 14f), x = -hl + _rng.Range(37f, 41f) - 3f * _level;         // the higher the level, the nearer to goal
                    var at = P(x, z);
                    Put(0, P(-hl + 2.5f, z * 0.1f), at);
                    Put(21, at, goal);
                    // and the further the defender is from where he should be
                    var ahead = (goal - at).Normalized;
                    var mine = at + ahead * 11f + P(-ahead.Z, ahead.X) * ((_rng.Range(0, 2) == 0 ? -1f : 1f) * 1.5f * _level);
                    Put(3, mine, at);
                    if (Attempt > 8 - 2 * (_level - 1))
                    {
                        float side = z > 0f ? -1f : 1f;
                        var second = P(x + 1.5f, z + side * _rng.Range(11f, 15f));
                        Put(20, second, goal);
                        if (_level <= 3) Put(4, second + (goal - second).Normalized * 11f, second);
                    }
                    Start(at + (goal - at).Normalized * 0.7f, 3);
                    break;
                }
            }
        }

        DrillPlace Place(int id) { foreach (var p in _places) if (p.Id == id) return p; return default; }
        (int id, int gate)[] Guards() => _level >= 3 ? new[] { (13, 5), (14, 8) } : new[] { (13, 7) };

        void Start(Vec3 ball, int controlled)
        {
            Sim.StartDrill(_places, ball, Sim.ControlledBy(0) >= 0 ? controlled : -1);
            _lastBall = Sim.Ball.Pos;
            Starts++;
        }

        void NewTarget(int holder)
        {
            int t;
            do t = TeamMate + _rng.Range(0, 6); while (t == holder || t == Target);
            Target = t;
        }

        // ---- scoring ----

        void Note(DrillCall c, int points) { Call = c; CallTick = Sim.Tick; CallPoints = points; Count[(int)c]++; Score += points; }

        /// The attempt is decided (once): the next one starts after a moment.
        void Settle(DrillCall c)
        {
            if (_resumeAt >= 0 || _pending != DrillCall.None) return;
            _pending = c;                                    // applied after the step: events come in the middle of one
        }

        void OnGoal(GoalScored e)
        {
            if (Kind == DrillKind.Defending) Settle(e.Side == TeamSide.Away ? DrillCall.Beaten : DrillCall.Held);
            else if (e.Side == TeamSide.Home) Settle(Math.Abs(Sim.Ball.Pos.Z) > CornerZ ? DrillCall.GoalCorner : DrillCall.Goal);
            else Settle(DrillCall.Missed);
        }

        /// Call after every Sim.Step.
        public void AfterStep()
        {
            if (Over) return;
            if (_resumeAt >= 0)
            {
                if (Sim.Tick < _resumeAt) return;
                if (Attempts > 0 && Attempt >= Attempts && !_fouled) Sim.EndDrill(); else Begin();
                return;
            }
            _ticksLeft--;
            int own = Sim.Possessor;
            var side = own >= 0 ? Sim.Players[own].Side : TeamSide.Home;
            switch (Kind)
            {
                case DrillKind.Passing: PassingStep(own, side); break;
                case DrillKind.Shooting:
                    if (own >= 0 && side == TeamSide.Away) Settle(DrillCall.Lost);
                    else if (_ballOut) Settle(_shot ? DrillCall.Missed : DrillCall.Lost);
                    else if (_ticksLeft <= 0) Settle(_shot ? DrillCall.Missed : DrillCall.TimeUp);
                    break;
                case DrillKind.Dribbling: DribblingStep(own, side); break;
                default:
                    // Won: the ball is ours for a third of a second.
                    if (own >= 0 && side == TeamSide.Home) { if (_wonSince < 0) _wonSince = Sim.Tick; if (Sim.Tick - _wonSince >= Hz / 3) Settle(DrillCall.Won); }
                    else if (own >= 0) _wonSince = -1;
                    if (_ballOut || _ticksLeft <= 0) Settle(DrillCall.Held);
                    break;
            }
            _lastBall = Sim.Ball.Pos;
            if (_pending != DrillCall.None)
            {
                var c = _pending; _pending = DrillCall.None;
                Note(c, Worth(c));
                Sim.StopDrill();
                _resumeAt = Sim.Tick + (int)(PauseSeconds * Hz);
            }
            if (Timed && _ticksLeft <= 0 && !Over) { if (_resumeAt < 0) Note(DrillCall.TimeUp, 0); Sim.EndDrill(); }
        }

        void PassingStep(int own, TeamSide side)
        {
            if (own >= 0 && side == TeamSide.Away || _ballOut) { Settle(DrillCall.Lost); return; }
            if (own >= 0)
            {
                _looseSince = -1;
                if (_passer >= 0 && own != _passer)
                {
                    var c = own == _passTarget ? DrillCall.PassTarget : DrillCall.Pass;
                    Note(c, Worth(c));
                    if (c == DrillCall.PassTarget || own == Target) NewTarget(own);
                }
                if (own != _passer || Sim.Tick - Sim.PassTick > Hz) _passer = -1;
                if (Sim.ControlledBy(0) >= 0 && Sim.ControlledBy(0) != own) Sim.SetControl(0, own);
                return;
            }
            // A ball nobody gets to is played again.
            if (_looseSince < 0) _looseSince = Sim.Tick;
            if (Sim.Tick - _looseSince > 4 * Hz || (Sim.Ball.Pos - Ring).Flat.Length > RingRadius + 9f) Settle(DrillCall.Lost);
        }

        void DribblingStep(int own, TeamSide side)
        {
            var me = Sim.Players[10].Pos;
            foreach (var (id, gate) in Guards())
            {
                var g = _gates[gate].Pos + P(2.2f, 0f);
                float ahead = g.X - Sim.Ball.Pos.X;
                _brain.Hold[id] = ahead > 8f || ahead < -5f ? g : (Vec3?)null;        // he comes out to meet the ball and gives up behind it
            }
            if (own >= 0 && side == TeamSide.Away || _ballOut) { Settle(DrillCall.Lost); return; }
            var gatePos = _gates[NextGate].Pos; var b = Sim.Ball.Pos;
            if (b.X > gatePos.X + 2f) { Settle(DrillCall.Missed); return; }                             // past it outside the cones: again from the last gate
            bool crossed = (_lastBall.X - gatePos.X) * (b.X - gatePos.X) <= 0f && _lastBall.X != b.X;
            if (!crossed || Math.Abs(b.Z - gatePos.Z) > DrillGate.HalfWidth || Sim.LastTouchPlayer != 10 || (b - me).Flat.Length > 4f) return;
            Note(DrillCall.Gate, Worth(DrillCall.Gate));
            if (++NextGate < GateCount) return;
            Note(DrillCall.Course, CourseBonus = (int)SecondsLeft);                                 // one for every second left
            Sim.EndDrill();
        }
    }
}
