using Hadaf.Platform;
using Hadaf.Sim.Street;
using UnityEngine;

namespace Hadaf.Street
{
    /// The first match teaches itself: one short line at a time, the one that fits the moment (with the ball or without it), gone as soon as it has been done.
    /// Nothing in the match changes. What has been learnt is kept, so nothing is said twice; a line nobody follows goes away by itself.
    ///   -teach N   from the beginning, N seconds a line, nothing kept: for checking
    public sealed class StreetLesson
    {
        const string Kept = "street.taught"; const int Move = 0, Sprint = 1, Pass = 2, Shoot = 3, Dodge = 4, Tackle = 5, Haiba = 6, Trick = 7, Count = 8;
        static readonly string[] Key = { "move", "sprint", "pass", "shoot", "skill", "tackle", "haiba", "trick" };
        readonly float[] _shown = new float[Count]; readonly bool _keep; readonly float _long; int _done, _now = -1; float _held, _well;

        public StreetLesson(bool real)
        {
            float test = CommandLine.Current.Get("teach", 0f); _long = test > 0f ? test : 14f; _keep = real && test <= 0f; _done = _keep ? PlayerPrefs.GetInt(Kept, 0) : test > 0f ? 0 : (1 << Count) - 1;
        }

        public bool Over => _done == (1 << Count) - 1 && _well <= 0f;
        /// The line to show ("street.teach.pass"), or null.
        public string Line => _now < 0 ? null : "street.teach." + Key[_now];
        /// It has just been done: the line stays a moment, in another colour.
        public bool Well => _well > 0f;

        void Learnt(int i) { if (i != _now || _well > 0f) { if (i != Shoot && i != Tackle) return; } if ((_done & 1 << i) != 0) return; _done |= 1 << i; if (i == _now) _well = 0.9f; if (_keep) PlayerPrefs.SetInt(Kept, _done); }

        public void On(StreetEvent e)
        {
            if (e.Side != 0) return;
            switch (e.Type) { case StreetEventType.Kick: Learnt(Pass); break; case StreetEventType.Shot: Learnt(Shoot); break; case StreetEventType.SkillStart: Learnt(e.Value >= (float)StreetTrick.Side && _now == Trick ? Trick : Dodge); break; case StreetEventType.TackleWon: Learnt(Tackle); break; }
        }

        public void Frame(StreetMatch m, Vector2 stick, StreetButtons held, float dt)
        {
            if (Over) { _now = -1; return; } if (m.Phase != StreetPhase.Play) return;
            if (_well > 0f) { if ((_well -= dt) <= 0f) _now = -1; return; }
            bool ours = m.Owner >= 0 && m.Players[m.Owner].Side == 0, theirs = m.Owner >= 0 && !ours;
            if (_now < 0 || ((_now >= Pass && _now <= Dodge || _now == Trick) && theirs) || (_now == Tackle && ours)) { int was = _now; _now = Next(ours, theirs); if (_now != was) _held = 0f; }
            if (_now < 0) return; _shown[_now] += dt;
            if (_now == Move && stick.magnitude > 0.5f || _now == Sprint && stick.magnitude > 0.5f && (held & StreetButtons.Sprint) != 0) { if ((_held += dt) > 0.7f) Learnt(_now); }
            else if (_shown[_now] > (_now == Haiba ? _long * 0.6f : _long)) { int i = _now; Learnt(i); _well = 0f; _now = -1; }
        }

        int Next(bool ours, bool theirs)
        {
            for (int i = 0; i < Count; i++) { if ((_done & 1 << i) != 0) continue; if (i >= Pass && i <= Dodge || i == Trick ? ours : i != Tackle || theirs) if (i != Haiba || (_done & (1 << Haiba) - 1) == (1 << Haiba) - 1) return i; if (i < Pass) return -1; }
            return -1;
        }
    }
}
