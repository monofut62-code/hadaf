using System.Collections.Generic;
using Hadaf.Animation;
using Hadaf.Sim.Street;
using UnityEngine;

namespace Hadaf.Street
{
    /// Which clip a player shows, and at which second of it, for what he is doing in the simulation. Every clip is hung on the tick that
    /// matters: the foot on the ball, the leg out, the keeper at full stretch when the ball gets there. Several clips for each act, and
    /// left and right of each, chosen by where the ball is and then by turns, so the same one is not seen twice running.
    sealed class StreetPoses
    {
        readonly Dictionary<string, CharacterSet.Action> _clips = new Dictionary<string, CharacterSet.Action>(); readonly CharacterSet _set;
        readonly int[] _act = new int[StreetMatch.Count], _pick = new int[StreetMatch.Count], _got = new int[StreetMatch.Count]; readonly float[] _loop = new float[StreetMatch.Count]; int _owner = -1;

        public StreetPoses(CharacterSet set)
        {
            _set = set; foreach (var a in set.Street) _clips[a.Motion.name] = a;
            for (int i = 0; i < _act.Length; i++) { _act[i] = -1; _got[i] = -999; }
        }

        void Show(CharacterAnimator a, string clip, float at, bool left = false)
        {
            if (_clips.TryGetValue(left ? clip + " L" : clip, out var c)) a.SetAction(c.Motion, Mathf.Max(0f, at)); else Debug.LogError("HADAF_STREET no clip " + clip);
        }

        /// From `from` to `peak` while the ball is on its way, then on from there at `rate`.
        static float Reach(StreetPlayer p, float tick, float from, float peak, float rate) =>
            tick < p.ActHit ? Mathf.Lerp(from, peak, Mathf.InverseLerp(p.ActTick, p.ActHit, tick)) : peak + (tick - p.ActHit) / StreetMatch.Hz * rate;

        public void Pose(StreetMatch m, int i, StreetPlayer p, float tick, float dt, CharacterAnimator a)
        {
            const float Hz = StreetMatch.Hz; float t = Mathf.Max(0f, tick - p.ActTick) / Hz, hit = (tick - p.ActHit) / Hz; float speed = p.Vel.Length; a.Stance = false;
            if (m.Owner != _owner) { _owner = m.Owner; if (_owner >= 0) _got[_owner] = m.Tick; }
            int id = p.Act == StreetAct.None ? -1 : p.ActTick * 16 + (int)p.Act;
            if (id != _act[i]) { _act[i] = id; if (id >= 0 && p.Act != StreetAct.Stumble && p.Act != StreetAct.Catch) _pick[i] = p.ActTick / 7 + i; }
            int k = _pick[i]; bool left = (k & 1) == 1;
            switch (p.Act)
            {
                case StreetAct.Pass when p.Keeper:
                    if (p.Kind == 1) Show(a, "goalkeeper overhand throw", 1.42f + hit * (hit < 0f ? 2.2f : 1.4f)); else Show(a, "goalkeeper pass", 1.18f + hit * (hit < 0f ? 1.8f : 1.4f)); return;
                case StreetAct.Pass when hit > 0.20f: case StreetAct.Shoot when hit > 0.24f: a.SetAction(null); return;      // the ball is gone: the leg comes down and he runs on
                case StreetAct.Pass: hit *= hit > 0f ? 1.15f : 1f; if (speed > 3.2f) Show(a, "Chip", 0.46f + hit, left); else Show(a, "Soccer Pass", 0.45f + hit, left); return;
                case StreetAct.Shoot: hit *= hit > 0f ? 1.2f : 1f; if (k % 4 < 2) Show(a, "strike foward jog", 0.45f + hit, left); else Show(a, "soccer penalty kick", 0.71f + hit, left); return;
                case StreetAct.Tackle when p.Kind == 0: Show(a, "kick soccerball (2)", Mathf.Min(0.49f, 0.26f + t * 1.3f), left); return;
                case StreetAct.Stumble when p.Kind == 0: a.SetAction(null); return;
                // One movement from the lunge to standing again.
                case StreetAct.Tackle: Slide(a, k, left, t); return;
                case StreetAct.Stumble when p.Kind == 1: Slide(a, k, left, t + m.T.SlideTicks / Hz); return;
                case StreetAct.Stumble when p.Kind == 2: if (t < 0.13f) Show(a, "soccer trip", 0.04f + t * 1.2f, left); else a.SetAction(null); return;
                case StreetAct.Stumble: if (tick < p.ActUntil - 15) Show(a, "soccer trip", 0.12f + t * 1.7f, left); else a.SetAction(null); return;
                case StreetAct.Dive:
                case StreetAct.Catch when p.Kind == 1: Dive(a, p, k, tick); return;
                case StreetAct.Save:
                case StreetAct.Catch when p.Kind == 2:
                    if (p.ActAt.Y < 0.55f) Show(a, "goalkeeper scoop", Reach(p, tick, 0.25f, 0.76f, 1.6f), left);
                    else if (p.ActAt.Y < 1.5f) Show(a, "goalkeeper catch (2)", Mathf.Min(0.95f, Reach(p, tick, 0.05f, 0.42f, 1f)), left);
                    else Show(a, (k & 2) == 0 ? "goalkeeper catch (4)" : "goalkeeper catch (3)", (k & 2) == 0 ? Reach(p, tick, 0.25f, 0.68f, 1.5f) : Reach(p, tick, 0.95f, 1.42f, 1.5f), left);
                    return;
                case StreetAct.Catch: Show(a, "goalkeeper scoop", 0.68f + t * 1.7f, left); return;
                // The roll and the drag back are poses by angle (StreetParty.Trick).
                case StreetAct.Skill when p.Trick >= StreetTrick.Side: a.SetAction(null); return;
                // Through the legs: a touch of the toe, and round him.
                case StreetAct.Skill when p.Trick == StreetTrick.Through: if (t < 0.17f) Show(a, "Soccer Pass", 0.40f + t, left); else a.SetAction(null); return;
                case StreetAct.Skill:
                    // Away to the side or back: he rolls it round with his body. Past a man in front: a drop of the shoulder (the lean).
                    if (Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(p.ActDir.Z, p.ActDir.X) * Mathf.Rad2Deg, _heading[i])) > 40f || k % 3 == 0) Show(a, "Soccer Spin", 0.22f + t * 2.2f, left); else a.SetAction(null); return;
            }
            _heading[i] = p.Heading * Mathf.Rad2Deg;
            if (p.Keeper && m.Owner != i)
            {
                // On his line he shuffles sideways, low, and never crosses his feet.
                float side = p.Vel.X * -Mathf.Sin(p.Heading) + p.Vel.Z * Mathf.Cos(p.Heading);       // to his left
                if (speed < 0.35f) { a.Stance = true; a.SetAction(_set.KeeperIdle, tick / Hz); return; }
                if (speed < 4f && Mathf.Abs(side) > 0.6f * speed) { a.Stance = true; string n = "goalkeeper sidestep"; _loop[i] += dt * Mathf.Clamp(speed / 2.18f, 0.5f, 2f); Show(a, n, _loop[i], side < 0f); return; }
                a.SetAction(null); return;
            }
            if (p.Keeper) { a.Stance = speed < 0.5f; a.SetAction(speed < 0.5f ? _set.KeeperIdle : null, tick / Hz); return; }
            // He kills a ball that comes to him standing.
            if (m.Owner == i && tick - _got[i] < 20f && speed < 2f) { Show(a, "receive soccerball", 0.10f + (tick - _got[i]) / Hz, left); return; }
            a.SetAction(null);
        }
        readonly float[] _heading = new float[StreetMatch.Count];

        void Slide(CharacterAnimator a, int k, bool left, float t) { if ((k & 2) == 0) Show(a, "soccer tackle (2)", 0.09f + t * 1.6f, left); else Show(a, "soccer tackle", 0.58f + t * 2f, left); }

        void Dive(CharacterAnimator a, StreetPlayer p, int k, float tick)
        {
            bool left = p.ActDir.Z * Mathf.Cos(p.Heading) - p.ActDir.X * Mathf.Sin(p.Heading) > 0f;
            // Low ones he goes down behind; the rest he flies at. The clips named (2) go to his right as they are.
            if (p.ActAt.Y < 0.7f)
            {
                if ((k & 2) == 0) Show(a, "goalkeeper body block (3)", Reach(p, tick, 0.55f, 1.08f, 2.1f), !left); else Show(a, "goalkeeper body block", Reach(p, tick, 0.35f, 0.92f, 1.6f), !left);
            }
            else if ((k & 2) == 0) Show(a, "goalkeeper diving save", Reach(p, tick, 0.48f, 0.90f, 2.3f), !left); else Show(a, "goalkeeper diving save (2)", Reach(p, tick, 0.42f, 0.92f, 2.2f), left);
        }
    }
}
