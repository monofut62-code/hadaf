using System;
using System.Collections.Generic;
using Hadaf.Sim.Events;
using Hadaf.Sim.Match;
using UnityEngine;

namespace Hadaf.Audio
{
    /// The match's sound (M4). Presentation only: it reads the simulation's state and listens to its events, and never
    /// writes to either, so recordings replay identically with sound on or off.
    ///   Crowd: five recorded loops mixed by what is happening (a murmur bed, a livelier layer and a dense layer that
    ///   rise as the ball nears a goal, the home end's chant and drums while the home side attacks), the goal roar,
    ///   a reaction after a save or a shot gone wide. Clips: Resources/HadafAudio (staged by tools/unity/m4_stage_audio.py).
    ///   Pitch: whistle, strikes, woodwork, net and bounces, synthesised in code (SfxSynth).
    ///   -audio off   no sound (also off in batch mode)
    public sealed class MatchAudio : MonoBehaviour
    {
        /// Set by the director each frame.
        public bool Paused, InReplay;

        MatchSimulation _sim;
        readonly List<IDisposable> _subs = new List<IDisposable>();
        Loop _bed, _mid, _dense, _chant, _drums;
        AudioSource _cheer, _reaction;
        AudioClip _cheerHome, _cheerAway, _react;
        AudioClip _whistleShort, _whistleLong, _whistleHalf, _whistleFull, _post, _net, _bounce, _head;
        AudioClip[] _kicks;
        readonly AudioSource[] _pool = new AudioSource[10];
        int _poolNext;
        float _excite, _shotBoost, _cheerLeft, _master = 1f;
        int _lastShotTick = -100, _lastSoundTick = -100;
        bool _restartPending;
        float _prevBallVy;
        int _shotTick = -1000;
        public int Kicks, Whistles, Posts, Nets, Bounces, Cheers, Reactions;

        sealed class Loop
        {
            public AudioSource Src; public float Vol;
            public void Step(float target, float tau, float dt, float master)
            {
                if (Src == null) return;
                Vol += (target - Vol) * (1f - Mathf.Exp(-dt / tau));
                Src.volume = Vol * master;
            }
        }

        public static bool Disabled()
        {
            if (Application.isBatchMode) return true;
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-audio" && a[i + 1] == "off") return true;
            return false;
        }

        void Awake()
        {
            int found = 0;
            AudioClip Load(string n) { var c = Resources.Load<AudioClip>("HadafAudio/" + n); if (c) found++; else Debug.LogWarning($"HADAF_AUDIO missing clip {n}"); return c; }
            _bed = MakeLoop(Load("crowd_bed"));
            _mid = MakeLoop(Load("crowd_mid"));
            _dense = MakeLoop(Load("crowd_dense"));
            _chant = MakeLoop(Load("crowd_rhythm"));
            _drums = MakeLoop(Load("drums"));
            _cheerHome = Load("cheer_goal"); _cheerAway = Load("cheer_goal2"); _react = Load("reaction");
            _cheer = Source(false); _reaction = Source(false);

            _whistleShort = SfxSynth.Whistle("whistle_short", 0.28f);
            _whistleLong = SfxSynth.Whistle("whistle_long", 0.75f, 1, 0.18f, 2);
            _whistleHalf = SfxSynth.Whistle("whistle_half", 0.45f, 2, 0.22f, 3);
            _whistleFull = SfxSynth.Whistle("whistle_full", 0.4f, 3, 0.2f, 4);
            _kicks = new[] { SfxSynth.Kick("kick_soft", 0.15f, false, 21), SfxSynth.Kick("kick_mid", 0.45f, false, 22), SfxSynth.Kick("kick_hard", 0.9f, false, 23) };
            _head = SfxSynth.Kick("header", 0.4f, true, 24);
            _post = SfxSynth.Post("post"); _net = SfxSynth.Net("net"); _bounce = SfxSynth.Bounce("bounce");
            for (int i = 0; i < _pool.Length; i++) _pool[i] = Source(false);
            Debug.Log($"HADAF_AUDIO crowd_clips={found}/8 synth=9 rate={AudioSettings.outputSampleRate}");
        }

        Loop MakeLoop(AudioClip c)
        {
            var l = new Loop();
            if (c == null) return l;
            l.Src = Source(true); l.Src.clip = c; l.Src.volume = 0f;
            l.Src.timeSamples = UnityEngine.Random.Range(0, c.samples / 2);
            l.Src.Play();
            return l;
        }

        AudioSource Source(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f; s.dopplerLevel = 0f;
            return s;
        }

        /// From the settings, 0 to 1. The overall volume is the AudioListener's.
        public static float CrowdVolume = 1f, EffectsVolume = 1f;

        /// Training: empty stands, only the pitch and the whistle are heard. Set before Bind.
        public bool NoCrowd;

        /// The camera the sound is heard from (it gets the AudioListener; pan and distance are taken from it).
        public Camera Cam;

        public void Bind(MatchSimulation sim, Camera cam)
        {
            Cam = cam ? cam : Cam ? Cam : Camera.main ? Camera.main : FindFirstObjectByType<Camera>();
            if (Cam != null && FindAnyObjectByType<AudioListener>() == null) Cam.gameObject.AddComponent<AudioListener>();
            foreach (var d in _subs) d.Dispose();
            _subs.Clear();
            _sim = sim;
            _excite = _shotBoost = _cheerLeft = 0f; _lastShotTick = _lastSoundTick = _shotTick = -1000;
            _restartPending = sim.RestartPending; _prevBallVy = 0f;
            if (_cheer) _cheer.Stop();
            _subs.Add(sim.Events.Subscribe<BallTouched>(OnTouch));
            _subs.Add(sim.Events.Subscribe<ShotTaken>(e => { _lastShotTick = _shotTick = e.Tick; Kick(Speed(e.Velocity), false, e.Origin, 1.15f); _shotBoost = 1f; }));
            _subs.Add(sim.Events.Subscribe<WoodworkHit>(e => { Posts++; Play(_post, Mathf.Clamp01(0.45f + e.Speed / 30f), e.Position, 1f + UnityEngine.Random.Range(-0.03f, 0.03f)); Reaction(0.8f); }));
            _subs.Add(sim.Events.Subscribe<GoalScored>(OnGoal));
            _subs.Add(sim.Events.Subscribe<PenaltyTaken>(e =>
            {
                if (e.Scored) { Nets++; Play(_net, 0.85f, _sim.Ball.Pos, 1f); Cheer(e.Side == TeamSide.Home, 6f); }
                else if (_sim.LastTouchPlayer == _sim.Taker) Reaction(0.8f);             // saves have their own (SaveMade)
            }));
            _subs.Add(sim.Events.Subscribe<SaveMade>(e => { if (_sim.Tick - _shotTick < 4 * _sim.Config.Clock.GameplayHz) Reaction(0.75f); }));
            _subs.Add(sim.Events.Subscribe<FoulCommitted>(e => Whistle(e.Card == CardColour.None ? _whistleShort : _whistleLong, 0.9f)));
            _subs.Add(sim.Events.Subscribe<OffsideCalled>(e => Whistle(_whistleShort, 0.85f)));
            _subs.Add(sim.Events.Subscribe<PeriodChanged>(e =>
            {
                Whistle(e.Period == (byte)Period.FullTime ? _whistleFull : _whistleHalf, 1f);
                if (e.Period == (byte)Period.FullTime) LogStats();
            }));
            _subs.Add(sim.Events.Subscribe<BallOutOfPlay>(e =>
            {
                // A shot gone wide or over: the crowd groans (the goal kick follows within a few seconds of the shot).
                if (e.Restart == Restart.GoalKick || e.Restart == Restart.CornerKick)
                    if (_sim.Tick - _shotTick < 3 * _sim.Config.Clock.GameplayHz) Reaction(e.Restart == Restart.CornerKick ? 0.6f : 0.7f);
            }));
        }

        static float Speed(Hadaf.Sim.Vec3 v) => Mathf.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);

        void OnTouch(BallTouched e)
        {
            if (e.Tick == _lastShotTick) return;                        // the shot's own strike is already playing
            float s = Speed(e.OutVelocity);
            if (s < 1.2f && e.Tick - _lastSoundTick < 12) return;        // close dribble touches: not every one
            bool head = e.Part == BodyPart.Head;
            Kick(s, head, e.Position, e.Part == BodyPart.Chest || e.Part == BodyPart.Thigh ? 0.6f : 1f);
        }

        void Kick(float speed, bool head, Hadaf.Sim.Vec3 at, float gain)
        {
            Kicks++; _lastSoundTick = _sim.Tick;
            float hard = Mathf.Clamp01(speed / 30f);
            var clip = head ? _head : _kicks[hard < 0.25f ? 0 : hard < 0.6f ? 1 : 2];
            Play(clip, Mathf.Clamp01((0.55f + 0.45f * hard) * gain), at, 1f + UnityEngine.Random.Range(-0.06f, 0.06f));
        }

        void OnGoal(GoalScored e)
        {
            Nets++;
            Play(_net, 0.85f, _sim.Ball.Pos, 1f);
            Whistle(_whistleShort, 0.7f, 0.6f);
            // The home end is the bigger and louder; an away goal draws a smaller roar from the away section.
            bool homeCheers = e.Side == TeamSide.Home;
            Cheer(homeCheers, homeCheers ? 22f : 14f);
        }

        void Cheer(bool homeCheers, float seconds)
        {
            if (NoCrowd) return;
            Cheers++;
            _cheer.clip = homeCheers ? _cheerHome : _cheerAway;
            _cheer.volume = 0f;
            if (_cheer.clip) _cheer.Play();
            _cheerLeft = seconds;
        }

        void Reaction(float vol)
        {
            if (_react == null || _cheerLeft > 0f || NoCrowd) return;
            Reactions++;
            _reaction.volume = CrowdVolume;
            _reaction.pitch = 1f + UnityEngine.Random.Range(-0.05f, 0.05f);
            _reaction.PlayOneShot(_react, vol);
        }

        void Whistle(AudioClip c, float vol, float delay = 0f)
        {
            Whistles++;
            var s = Next();
            s.panStereo = 0f; s.pitch = 1f; s.clip = c; s.volume = vol * 0.55f * _master * EffectsVolume;
            if (delay > 0f) s.PlayDelayed(delay); else s.Play();
        }

        void Play(AudioClip c, float vol, Hadaf.Sim.Vec3 at, float pitch)
        {
            if (c == null) return;
            var s = Next();
            var cam = Cam;
            float pan = 0f, near = 1f;
            if (cam != null)
            {
                var p = new Vector3(at.X, at.Y, at.Z);
                var vp = cam.WorldToViewportPoint(p);
                pan = Mathf.Clamp((vp.x - 0.5f) * 1.2f, -0.6f, 0.6f);
                near = Mathf.Clamp(45f / Mathf.Max(1f, Vector3.Distance(cam.transform.position, p)), 0.7f, 1f);   // pitch-side mics: strikes carry
            }
            s.clip = c; s.panStereo = pan; s.pitch = pitch; s.volume = vol * near * _master * EffectsVolume;
            s.Play();
        }

        AudioSource Next() { var s = _pool[_poolNext]; _poolNext = (_poolNext + 1) % _pool.Length; return s; }

        void Update()
        {
            if (_sim == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _master += ((Paused ? 0.3f : 1f) - _master) * (1f - Mathf.Exp(-dt / 0.25f));

            // Restarts: the referee whistles the kick-off, free kicks and penalties as they are taken.
            if (!InReplay)
            {
                if (_restartPending && !_sim.RestartPending)
                {
                    var r = _sim.LastRestart.Type;
                    if (r == Restart.KickOff || r == Restart.FreeKickDirect || r == Restart.FreeKickIndirect) Whistle(_whistleShort, 0.8f);
                    else if (r == Restart.Penalty) Whistle(_whistleLong, 0.9f);
                }
                _restartPending = _sim.RestartPending;

                // The ball landing on the grass (a falling ball turning upwards near the ground).
                var b = _sim.Ball;
                if (_prevBallVy < -3f && b.Vel.Y > 0f && b.Pos.Y < 0.4f) { Bounces++; Play(_bounce, Mathf.Clamp01(-_prevBallVy / 12f), b.Pos, 1f); }
                _prevBallVy = b.Vel.Y;
            }

            // Excitement: the ball's closeness to either goal, raised by a shot and dying away after it.
            bool over = _sim.Period == Period.FullTime;
            float hl = _sim.HalfLength, bx = _sim.Ball.Pos.X;
            float near = Mathf.Clamp01(1f - (hl - Mathf.Abs(bx)) / 35f);
            _shotBoost = Mathf.Max(0f, _shotBoost - dt * 0.6f);
            float target = over ? 0f : Mathf.Clamp01(near * near * 0.8f + _shotBoost * 0.6f);
            _excite += (target - _excite) * (1f - Mathf.Exp(-dt / 0.8f));

            // The home end chants and drums while the home side has the ball in the opponents' half.
            bool homeBall = _sim.Possessor >= 0 && _sim.Players[_sim.Possessor].Side == TeamSide.Home;
            bool homeAttack = homeBall && bx * _sim.AttackSign(TeamSide.Home) > 0f && !over;

            float cheer = 0f;
            if (_cheerLeft > 0f)
            {
                _cheerLeft -= dt;
                cheer = Mathf.Clamp01(_cheerLeft / 4f);                  // the roar fades in its last seconds
                float was = CrowdVolume > 0.01f ? _cheer.volume / CrowdVolume : 1f;
                if (_cheer.clip) _cheer.volume = Mathf.Min(1f, was + dt * 6f) * cheer * _master * CrowdVolume;
            }

            if (NoCrowd) return;
            float crowd = _master * CrowdVolume;
            _bed.Step(over ? 0.35f : 0.55f, 1.5f, dt, crowd);
            _mid.Step(0.12f + 0.55f * _excite, 0.7f, dt, crowd * (1f - 0.6f * cheer));
            _dense.Step(0.18f + 0.3f * _excite, 0.9f, dt, crowd * (1f - 0.6f * cheer));
            _chant.Step(homeAttack ? 0.45f : 0.06f, 2.5f, dt, crowd * (1f - cheer));
            _drums.Step(over ? 0f : homeAttack ? 0.55f : 0.32f, 2.0f, dt, crowd);
        }

        void OnDestroy()
        {
            foreach (var d in _subs) d.Dispose();
            _subs.Clear();
            LogStats();
        }

        void LogStats()
        {
            Debug.Log($"HADAF_AUDIO_STATS kicks={Kicks} whistles={Whistles} posts={Posts} nets={Nets} bounces={Bounces} cheers={Cheers} reactions={Reactions}");
        }
    }
}
