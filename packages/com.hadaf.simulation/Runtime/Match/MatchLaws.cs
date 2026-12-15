using System;
using Hadaf.Sim.Events;
using Hadaf.Sim.Players;

namespace Hadaf.Sim.Match
{
    /// Law 12 severity of a foul: careless (free kick), reckless (caution), excessive force (sending-off).
    public enum FoulSeverity : byte { Careless, Reckless, Excessive }

    /// M3 P1–P3: offside (Law 11), fouls and misconduct (Law 12), advantage (Law 5), indirect free kicks (Law 13),
    /// and the referee who applies them from a position on the pitch and can miss what it cannot see.
    public sealed partial class MatchSimulation
    {
        // ---- Settings ----

        /// Referee strictness 0..1 (match setting): caution probability for reckless fouls and the chance that a
        /// careless side-on challenge is penalised. Never changes physics or attributes.
        public float RefereeStrictness = 0.5f;

        // ---- Referee ----

        /// Referee position on the pitch (diagonal system). Moves at RefereeSpeed toward RefereeTarget().
        public Vec3 RefereePos { get; private set; }
        public const float RefereeSpeed = 7f;              // m/s
        public const float RefereeBallDistance = 12f;      // m kept from the ball along the diagonal
        public const float RefereeClearSight = 25f;        // m: beyond this the chance of seeing a foul drops
        public const float RefereeSightFalloff = 0.006f;   // per metre beyond RefereeClearSight
        public const float RefereeOccludedFactor = 0.5f;   // chance of seeing is halved when a player blocks the view
        public const float RefereeBaseSight = 0.98f;
        /// Fouls that happened but the referee did not see (play went on).
        public int MissedFouls { get; private set; }
        /// Debug and test: a fixed chance of seeing every foul (0..1); negative uses the referee model.
        public float RefereeSightOverride = -1f;
        /// Debug and test: put the referee at a point (it keeps moving from there).
        public void PlaceReferee(Vec3 at) => RefereePos = at.Flat;

        /// The left diagonal from (−hl, −hw) to (hl, hw); the target is the ball's foot on it, moved along it to keep distance.
        public Vec3 RefereeTarget()
        {
            float hl = HalfLength, hw = HalfWidth;
            var d = new Vec3(hl, 0f, hw).Normalized;
            var b = Ball.Pos.Flat;
            float t = b.X * d.X + b.Z * d.Z;
            var foot = d * t;
            float off = (b - foot).Length;
            if (off < RefereeBallDistance)
            {
                float along = (float)Math.Sqrt(RefereeBallDistance * RefereeBallDistance - off * off);
                t += t >= 0f ? -along : along;                 // step back toward the centre of the pitch
                foot = d * t;
            }
            float maxT = (float)Math.Sqrt(hl * hl + hw * hw) - 10f;
            t = Math.Max(-maxT, Math.Min(maxT, t));
            return d * t;
        }

        void MoveReferee(float dt)
        {
            var to = RefereeTarget() - RefereePos;
            float len = to.Length, step = RefereeSpeed * dt;
            RefereePos = len <= step ? RefereeTarget() : RefereePos + to * (step / len);
        }

        /// True when another player stands within 0.5 m of the line from the referee to the incident.
        public bool RefereeViewBlocked(Vec3 at, int a, int b)
        {
            Vec3 r = RefereePos.Flat, seg = at.Flat - r;
            float len2 = seg.LengthSq;
            if (len2 < 1f) return false;
            for (int i = 0; i < 22; i++)
            {
                if (i == a || i == b || _sentOff[i]) continue;
                Vec3 o = Players[i].Pos.Flat - r;
                float t = (o.X * seg.X + o.Z * seg.Z) / len2;
                if (t <= 0.05f || t >= 0.95f) continue;
                if ((o - seg * t).Length < 0.5f) return true;
            }
            return false;
        }

        /// Chance that the referee sees an incident at <paramref name="at"/> (distance and line of sight).
        public float RefereeSeeChance(Vec3 at, int a, int b)
        {
            if (RefereeSightOverride >= 0f) return RefereeSightOverride;
            float d = (at.Flat - RefereePos.Flat).Length;
            float p = RefereeBaseSight - RefereeSightFalloff * Math.Max(0f, d - RefereeClearSight);
            if (RefereeViewBlocked(at, a, b)) p *= RefereeOccludedFactor;
            return Math.Max(0.05f, Math.Min(1f, p));
        }

        // ---- Offside (Law 11) ----

        readonly bool[] _offsidePos = new bool[22];
        int _snapTeam = -1, _snapTick, _snapToucher = -1;
        /// Players flagged in an offside position at the last touch by a teammate (diagnostics and tests).
        public bool InOffsidePosition(int i) => _snapTeam >= 0 && (int)Players[i].Side == _snapTeam && _offsidePos[i];

        enum TouchKind : byte { Play, Deflection }

        /// Second-last opponent's position along the attack direction of <paramref name="side"/> (Law 11).
        public float SecondLastDefenderLine(TeamSide side)
        {
            int sgn = AttackSign(side);
            float first = float.MinValue, second = float.MinValue;
            for (int j = 0; j < 22; j++)
            {
                if (Players[j].Side == side || _sentOff[j]) continue;
                float x = Players[j].Pos.X * sgn;
                if (x > first) { second = first; first = x; }
                else if (x > second) second = x;
            }
            return second;
        }

        void TakeSnapshot(int toucher)
        {
            var side = Players[toucher].Side;
            int sgn = AttackSign(side);
            bool exempt = RestartPending && Players[toucher].Side == LastRestart.Team &&
                          (LastRestart.Type == Restart.GoalKick || LastRestart.Type == Restart.ThrowIn || LastRestart.Type == Restart.CornerKick);
            float line = SecondLastDefenderLine(side), ballX = Ball.Pos.X * sgn;
            for (int i = 0; i < 22; i++)
            {
                _offsidePos[i] = false;
                if (exempt || i == toucher || Players[i].Side != side || _sentOff[i]) continue;
                float x = Players[i].Pos.X * sgn;
                _offsidePos[i] = x > 0f && x > ballX && x > line;          // level is onside (Law 11.1)
            }
            _snapTeam = (int)side; _snapTick = Tick; _snapToucher = toucher;
        }

        void ClearSnapshot() { _snapTeam = -1; _snapToucher = -1; Array.Clear(_offsidePos, 0, 22); }

        /// Called before a player's touch takes effect. Returns true when the touch is an offside offence
        /// (play stopped and an indirect free kick awarded; the caller must not apply the touch).
        bool OnTouch(int i, TouchKind kind)
        {
            if (_ifkClean && i != _ifkTaker) _ifkClean = false;
            var side = Players[i].Side;
            if (_snapTeam >= 0 && (int)side == _snapTeam && i != _snapToucher && _offsidePos[i])
            {
                CallOffside(i);
                return true;
            }
            // A save or deflection by an opponent keeps the snapshot; a deliberate play by an opponent resets it (Law 11.2).
            if (_snapTeam >= 0 && (int)side != _snapTeam && kind == TouchKind.Deflection) return false;
            TakeSnapshot(i);
            return false;
        }

        void CallOffside(int i)
        {
            var at = Players[i].Pos.Flat;
            Events.Publish(new OffsideCalled(Tick, i, _snapTick, at));
            if (ResolveAdvantageBeforeRestart(Other(Players[i].Side))) return;   // the earlier foul is penalised instead
            var spot = new Vec3(Math.Max(-HalfLength, Math.Min(HalfLength, at.X)), Ball.Radius, Math.Max(-HalfWidth, Math.Min(HalfWidth, at.Z)));
            Award(Restart.FreeKickIndirect, Other(Players[i].Side), spot);   // Law 11.4 / 13
        }

        // ---- Indirect free kick: no goal directly (Law 13.1) ----

        int _ifkTaker = -1;
        bool _ifkClean;

        /// The taker's kick of an indirect free kick, before anyone else has touched the ball.
        void NoteRestartKick(int i)
        {
            if (RestartPending && LastRestart.Type == Restart.FreeKickIndirect && Players[i].Side == LastRestart.Team) { _ifkTaker = i; _ifkClean = true; }
        }

        // ---- Cards and sending-off (Law 12.3) ----

        readonly byte[] _yellows = new byte[22];
        readonly bool[] _sentOff = new bool[22];
        readonly int[] _keeper = { 0, 11 };
        public int Yellows(int i) => _yellows[i];
        public bool SentOff(int i) => _sentOff[i];
        public int PlayersOnPitch(TeamSide side) { int n = 0; for (int i = 0; i < 22; i++) if (Players[i].Side == side && !_sentOff[i]) n++; return n; }
        public bool IsKeeper(int i) => _keeper[(int)Players[i].Side] == i;

        CardColour ApplyCard(int i, CardColour c)
        {
            if (Drill) return CardColour.None;                                              // a foul costs the attempt, not the player
            if (c == CardColour.Yellow && ++_yellows[i] >= 2) c = CardColour.SecondYellow;
            if (c == CardColour.SecondYellow || c == CardColour.Red) SendOff(i);
            return c;
        }

        void SendOff(int i)
        {
            _sentOff[i] = true;
            var side = Players[i].Side;
            if (Possessor == i) SetPossessor(-1);
            if (KeeperHolding == i) KeeperHolding = -1;
            Players[i].Pos = new Vec3(-8f + (i % 11) * 1.5f, 0f, -(HalfWidth + 6f));   // to the technical area
            Players[i].Vel = Vec3.Zero;
            if (_keeper[(int)side] == i)
                for (int j = 0; j < 22; j++)
                    if (Players[j].Side == side && !_sentOff[j]) { _keeper[(int)side] = j; break; }   // an outfield player goes in goal
            for (int c = 0; c < MaxControllers; c++)
                if (_controlled[c] == i) { _controlled[c] = -1; Switch(c, NearestToBall(side, -1)); }
        }

        public const float RecklessSpeed = 6.5f;           // m/s: a challenge from behind at this speed or more is reckless
        public const float ExcessiveSlideSpeed = 8f;       // m/s: a slide from behind at this speed endangers the opponent
        public const float CautionBase = 0.2f;             // caution chance for a reckless foul at strictness 0 (rising to always at strictness 1, as Law 12 requires)

        /// Law 12: the severity of a challenge from how it was made.
        public FoulSeverity Severity(int offender, int victim, bool sliding, bool playedBall)
        {
            bool behind = ApproachAngle(offender, victim) > FromBehindDeg;
            float speed = Players[offender].Vel.Length;
            if (sliding)
            {
                if (behind) return speed >= ExcessiveSlideSpeed ? FoulSeverity.Excessive : speed >= RecklessSpeed ? FoulSeverity.Reckless : FoulSeverity.Careless;
                return !playedBall && speed >= 6f ? FoulSeverity.Reckless : FoulSeverity.Careless;
            }
            return behind && speed >= RecklessSpeed ? FoulSeverity.Reckless : FoulSeverity.Careless;
        }

        /// Law 12.3 denying an obvious goal-scoring opportunity: close to goal, heading for it, in control,
        /// and no defender other than the goalkeeper between the attacker and the goal line.
        public bool DeniesGoalChance(int offender, int victim)
        {
            var side = Players[victim].Side;
            int sgn = AttackSign(side);
            var v = Players[victim].Pos;
            var goal = new Vec3(sgn * HalfLength, 0f, 0f);
            if ((goal - v).Flat.Length > 25f) return false;
            bool control = Possessor == victim || (Ball.Pos - v).Flat.Length < 2f;
            if (!control) return false;
            var toGoal = (goal - v).Flat;
            var moving = Players[victim].Vel.Flat;
            if (moving.Length > 0.5f && (moving.X * toGoal.X + moving.Z * toGoal.Z) <= 0f) return false;
            for (int j = 0; j < 22; j++)
            {
                if (Players[j].Side == side || j == offender || _sentOff[j] || IsKeeper(j)) continue;
                if (Players[j].Pos.X * sgn > v.X * sgn && Math.Abs(Players[j].Pos.Z - v.Z) < 15f) return false;
            }
            return true;
        }

        /// Law 12.3 stopping a promising attack: the attacker had the ball in the opponents' half moving forward with
        /// at most two defenders ahead of it.
        public bool StopsPromisingAttack(int offender, int victim)
        {
            var side = Players[victim].Side;
            int sgn = AttackSign(side);
            var v = Players[victim].Pos;
            if (Possessor != victim || v.X * sgn <= 0f || Players[victim].Vel.X * sgn <= 1f) return false;
            int ahead = 0;
            for (int j = 0; j < 22; j++)
                if (Players[j].Side != side && j != offender && !_sentOff[j] && Players[j].Pos.X * sgn > v.X * sgn) ahead++;
            return ahead <= 2;
        }

        CardColour CardFor(int offender, int victim, FoulSeverity sev, bool inArea)
        {
            var c = CardColour.None;
            if (sev == FoulSeverity.Excessive) c = CardColour.Red;
            else if (sev == FoulSeverity.Reckless && _refRng.NextFloat() < CautionBase + (1f - CautionBase) * RefereeStrictness) c = CardColour.Yellow;
            // A tackle is an attempt to play the ball: in the penalty area DOGSO is a caution and SPA no card (Law 12.3).
            if (DeniesGoalChance(offender, victim)) { var d = inArea ? CardColour.Yellow : CardColour.Red; if (d > c) c = d; }
            else if (!inArea && StopsPromisingAttack(offender, victim) && c == CardColour.None) c = CardColour.Yellow;
            return c;
        }

        // ---- Fouls and advantage (Laws 5, 12, 13, 14) ----

        struct AdvantageState { public bool Active; public int FoulTick, Until; public TeamSide Team; public Vec3 Spot; }
        AdvantageState _adv;
        public bool AdvantageActive => _adv.Active;
        public int AdvantageWindowTicks => (int)Math.Round(Config.Rules.AdvantageSeconds * Config.Clock.GameplayHz);

        /// The fouled team can benefit: a teammate of the victim is within 6 m of the ball and 1.5 m closer to it than any
        /// opponent other than the offender. Never for a penalty or a sending-off.
        bool AdvantageAvailable(TeamSide team, int victim, int offender)
        {
            float own = float.MaxValue, opp = float.MaxValue;
            for (int j = 0; j < 22; j++)
            {
                if (_sentOff[j] || Stunned(j) || j == victim || j == offender) continue;
                float d = (Ball.Pos - Players[j].Pos).Flat.Length;
                if (Players[j].Side == team) own = Math.Min(own, d); else opp = Math.Min(opp, d);
            }
            return own < 6f && own + 1.5f < opp;
        }

        void Foul(int offender, int victim, bool sliding, bool playedBall = false)
        {
            var spot = Players[victim].Pos.Flat;
            Events.Publish(new TackleAttempted(Tick, offender, victim, sliding, false));
            _stunUntil[victim] = Tick + TackledStunTicks;
            if (RefereeSightOverride < 1f && _refRng.NextFloat() >= RefereeSeeChance(spot, offender, victim)) { MissedFouls++; return; }   // not seen: play on

            var team = Players[victim].Side;
            bool inArea = InOwnPenaltyArea(spot, Players[offender].Side);
            var sev = Severity(offender, victim, sliding, playedBall);
            var card = ApplyCard(offender, CardFor(offender, victim, sev, inArea));
            Events.Publish(new FoulCommitted(Tick, offender, victim, spot, card));

            bool sendingOff = card == CardColour.Red || card == CardColour.SecondYellow;
            if (!inArea && !sendingOff && !_adv.Active && AdvantageAvailable(team, victim, offender))
            {
                _adv = new AdvantageState { Active = true, FoulTick = Tick, Until = Tick + AdvantageWindowTicks, Team = team, Spot = spot };
                Events.Publish(new AdvantagePlayed(Tick, Tick, team));
                return;
            }
            AwardFoulKick(team, spot, inArea, Players[offender].Side);
        }

        void AwardFoulKick(TeamSide team, Vec3 spot, bool inArea, TeamSide offenderSide)
        {
            if (inArea)
            {
                // Law 14: a direct free kick offence in the offender's own penalty area is a penalty kick.
                float goalX = -AttackSign(offenderSide) * HalfLength;
                Award(Restart.Penalty, team, new Vec3(goalX - Math.Sign(goalX) * Config.Rules.PenaltyMarkDistance, Ball.Radius, 0f));
            }
            else
            {
                spot = new Vec3(Math.Max(-HalfLength, Math.Min(HalfLength, spot.X)), Ball.Radius, Math.Max(-HalfWidth, Math.Min(HalfWidth, spot.Z)));
                Award(Restart.FreeKickDirect, team, spot);   // Law 13
            }
        }

        /// Every tick: the advantage is called back if the opponents win the ball inside the window; at the end of
        /// the window it stands if the fouled team still has the ball (Law 5.3).
        void UpdateAdvantage()
        {
            if (!_adv.Active) return;
            bool lost = Possessor >= 0 && Players[Possessor].Side != _adv.Team || KeeperHolding >= 0 && Players[KeeperHolding].Side != _adv.Team;
            if (lost) { CallBackAdvantage(); return; }
            if (Tick < _adv.Until) return;
            bool kept = Possessor >= 0 ? Players[Possessor].Side == _adv.Team : LastTouchPlayer >= 0 && Players[LastTouchPlayer].Side == _adv.Team;
            if (kept) { Events.Publish(new AdvantageEnded(Tick, _adv.FoulTick, _adv.Team, true)); _adv.Active = false; }
            else CallBackAdvantage();
        }

        void CallBackAdvantage()
        {
            var a = _adv; _adv.Active = false;
            Events.Publish(new AdvantageEnded(Tick, a.FoulTick, a.Team, false));
            AwardFoulKick(a.Team, a.Spot, false, Other(a.Team));
        }

        /// Before a restart for something else: the advantage stands if the restart goes to the fouled team (or a
        /// goal was scored), else the original foul is penalised instead. Returns true when it was called back.
        bool ResolveAdvantageBeforeRestart(TeamSide restartTeam, bool goal = false)
        {
            if (!_adv.Active) return false;
            if (goal || restartTeam == _adv.Team) { Events.Publish(new AdvantageEnded(Tick, _adv.FoulTick, _adv.Team, true)); _adv.Active = false; return false; }
            CallBackAdvantage();
            return true;
        }

        void HashLaws(ref StateHasher h)
        {
            h.Add(RefereePos); h.Add(MissedFouls); h.Add(RefereeStrictness); h.Add(RefereeSightOverride);
            h.Add(_snapTeam); h.Add(_snapTick); h.Add(_snapToucher); h.Add(_ifkTaker); h.Add(_ifkClean ? 1 : 0);
            for (int i = 0; i < 22; i++) { h.Add(_offsidePos[i] ? 1 : 0); h.Add(_yellows[i]); h.Add(_sentOff[i] ? 1 : 0); }
            h.Add(_keeper[0]); h.Add(_keeper[1]);
            h.Add(_adv.Active ? 1 : 0); h.Add(_adv.FoulTick); h.Add(_adv.Until); h.Add((int)_adv.Team); h.Add(_adv.Spot);
            h.Add(_refRng.State);
        }
    }
}
