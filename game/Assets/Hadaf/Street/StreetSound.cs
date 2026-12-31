using Hadaf.Audio;
using Hadaf.Sim.Street;
using UnityEngine;

namespace Hadaf.Street
{
    /// The roof's sound: the neighbours' murmur that swells with the play, drums when haiba is full or lit, and the ball. Each side's people sing and clap while things go well,
    /// louder the more of them came (StreetFans); ours groan and fall silent after a goal against us, and whistle when it goes badly.
    public sealed class StreetSound : MonoBehaviour
    {
        AudioSource _bed, _dense, _drums, _cheer, _react; readonly AudioSource[] _pool = new AudioSource[8]; int _next; AudioClip[] _kick; AudioClip _post, _net, _bounce, _whistle, _end, _cheerUs, _cheerThem, _ooh; float _excite, _hush, _numb, _grumble = 12f, _clock;
        AudioSource _ours, _theirs, _clap, _boo; AudioClip _groan, _whistles, _wall, _body; System.Threading.Tasks.Task<StreetVoices.Set> _making;
        static bool Off => Application.isBatchMode || Hadaf.Platform.CommandLine.Current.Get("audio", "") == "off";

        /// All of the sound, 0 to 10, as the player left it.
        public static int Loud { get => Mathf.Clamp(PlayerPrefs.GetInt("street.sound", 10), 0, 10); set { if (value != Loud) PlayerPrefs.SetInt("street.sound", value); AudioListener.volume = Hadaf.Platform.CommandLine.Current.Get("audio", "") == "mute" ? 0f : value * value / 100f; } }

        void Awake()
        {
            if (Off) { enabled = false; return; }
            Loud = Loud;      // -audio mute: everything runs, nothing is heard
            AudioSource S(AudioClip c, bool loop) { var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.clip = c; s.loop = loop; s.volume = loop ? 0f : 1f; if (loop && c) s.Play(); return s; }
            _bed = S(null, true); _dense = S(null, true); _drums = S(null, true); _cheer = S(null, false); _react = S(null, false);
            for (int i = 0; i < _pool.Length; i++) _pool[i] = S(null, false);
            _ours = S(null, true); _theirs = S(null, true); _clap = S(null, true); _boo = S(null, false); _ours.panStereo = -0.35f; _theirs.panStereo = 0.35f; _making = System.Threading.Tasks.Task.Run(StreetVoices.Make);
            _kick = new[] { SfxSynth.Kick("k0", 0.2f, false, 31), SfxSynth.Kick("k1", 0.5f, false, 32), SfxSynth.Kick("k2", 1f, false, 33) }; _post = SfxSynth.Post("post"); _net = SfxSynth.Net("net"); _bounce = SfxSynth.Bounce("bounce"); _whistle = SfxSynth.Whistle("whistle", 0.3f); _end = SfxSynth.Whistle("whistle_end", 0.4f, 3, 0.2f, 4);
        }

        /// They are made while the title is up: a second or so of work on another thread.
        void Voices()
        {
            if (_making == null || !_making.IsCompleted) return; var made = _making; _making = null; if (made.IsFaulted) { Debug.LogException(made.Exception); return; }
            AudioClip C(string n, float[] d) { var c = AudioClip.Create(n, d.Length, 1, StreetVoices.Rate, false); c.SetData(d, 0); return c; } var v = made.Result; _groan = C("groan", v.Groan); _whistles = C("whistles", v.Whistles); _wall = C("wall", v.Wall); _body = C("body", v.Body);
            void Loop(AudioSource s, string n, float[] d) { s.clip = C(n, d); s.Play(); } Loop(_bed, "bed", v.Bed); Loop(_dense, "dense", v.Dense); Loop(_drums, "drums", v.Drums); _cheerUs = C("cheer us", v.CheerUs); _cheerThem = C("cheer them", v.CheerThem); _ooh = C("ooh", v.Ooh); Loop(_ours, "ours", v.Ours); Loop(_theirs, "theirs", v.Theirs); Loop(_clap, "clap", v.Clap); Debug.Log($"HADAF_VOICES ready after {Time.realtimeSinceStartup:0.0} s");
        }

        void Play(AudioClip c, float vol, float pitch = 1f, float x = 0f) { if (!c) return; var s = _pool[_next]; _next = (_next + 1) % _pool.Length; s.clip = c; s.volume = vol; s.panStereo = Mathf.Clamp(x / 17f, -1f, 1f) * 0.45f; s.pitch = pitch * Random.Range(0.95f, 1.05f); s.Play(); }
        void Ooh(float v) { if (_ooh && !_react.isPlaying) _react.PlayOneShot(_ooh, v); }

        public void On(StreetEvent e)
        {
            if (!enabled) return;
            switch (e.Type)
            {
                case StreetEventType.Kick: Play(_kick[e.Value > 15f ? 1 : 0], 0.7f); break;
                case StreetEventType.Shot: Play(_kick[2], 1f); _excite = 1f; break;
                case StreetEventType.WallBounce: Play(_wall, Mathf.Clamp01(e.Value / 15f), Mathf.Lerp(0.9f, 1.1f, e.Value / 25f), e.Pos.X); break;
                case StreetEventType.Bump: Play(_body, Mathf.Clamp01(e.Value / 9f), 1f, e.Pos.X); break;
                case StreetEventType.Block: Play(_kick[0], Mathf.Clamp01(e.Value / 16f), 0.62f); break;
                case StreetEventType.Sweet: Play(_kick[2], 1f, 0.55f); Ooh(0.7f); break;
                case StreetEventType.Volley: Ooh(1f); break;
                case StreetEventType.Post: Play(_post, 0.9f); Ooh(0.8f); break;
                case StreetEventType.Save: Play(_kick[0], 0.8f, 0.8f); Ooh(0.6f); break;
                case StreetEventType.Nutmeg: Ooh(1f); _excite = 1f; break;
                case StreetEventType.Fooled: Ooh(0.3f); break;
                case StreetEventType.Shut: Ooh(0.4f); break;
                case StreetEventType.Beaten: Ooh(0.45f); break;
                case StreetEventType.Goal: Play(_net, 0.9f); _cheer.clip = e.Side == 0 ? _cheerUs : _cheerThem; _cheer.volume = Mathf.Min(1f, 0.8f * StreetFans.Loud(e.Side)); _cheer.Play(); if (e.Side == 1) { _numb = 6f; if (_groan) _boo.PlayOneShot(_groan, 0.9f * Mathf.Min(1f, StreetFans.Loud(0))); } break;
                case StreetEventType.Ignite: if (e.Side == 1 && _whistles) _boo.PlayOneShot(_whistles, 0.55f * Mathf.Min(1f, StreetFans.Loud(0))); _cheer.clip = _cheerUs; _cheer.volume = 0.8f; _cheer.Play(); Play(_kick[2], 1f, 0.4f); break;
                case StreetEventType.KickOff: Play(_whistle, 0.35f); break;
                case StreetEventType.FullTime: Play(_end, 0.45f); break;
            }
        }

        public void Mix(StreetMatch m, bool playing, float dt)
        {
            if (!enabled) return;
            _excite = Mathf.Max(0f, _excite - dt * 0.5f); float near = Mathf.Clamp01(Mathf.Abs(m.Ball.Pos.X) / m.HalfLength), hot = m.LitSide >= 0 ? 1f : m.ReadySide >= 0 ? 0.6f : 0f; _hush = Mathf.MoveTowards(_hush, playing ? 1f : 0.35f, dt * 2f);
            void To(AudioSource s, float v) => s.volume = Mathf.Lerp(s.volume, v * _hush, 1f - Mathf.Exp(-dt * 2.5f));
            Voices(); _clock += dt; _numb = Mathf.Max(0f, _numb - dt); int lead = m.Score[0] - m.Score[1]; float us = StreetFans.Loud(0), them = StreetFans.Loud(1), numb = _numb > 0f ? 0.35f : 1f; bool going = playing && m.Phase != StreetPhase.Over;
            // By turns: a song, the hands, a while of nothing but voices. A side sings while it leads or its haiba is up, and now and then when it is level.
            float turn = Mathf.Repeat(_clock, 46f); bool song = turn < 18f, hands = turn > 21f && turn < 33f, oursUp = m.LitSide == 0 || m.ReadySide == 0, theirsUp = m.LitSide == 1 || m.ReadySide == 1;
            To(_ours, going && _numb <= 0f && lead > -2 && (oursUp || song && lead >= 0) ? (oursUp ? 0.55f : lead > 0 ? 0.42f : 0.26f) * us : 0f); To(_clap, going && _numb <= 0f && hands && lead > -2 ? 0.34f * us : 0f); To(_theirs, going && (theirsUp || (lead < 0 ? song || hands : lead == 0 && turn > 34f)) ? (theirsUp ? 0.50f : lead < 0 ? 0.36f : 0.20f) * them : 0f);
            if (going && lead <= -2 && (_grumble -= dt) <= 0f) { _grumble = Random.Range(16f, 26f); if (_whistles) _boo.PlayOneShot(_whistles, 0.38f * Mathf.Min(1f, us)); }
            To(_bed, (0.32f + 0.2f * near) * numb); To(_dense, (0.12f + 0.4f * _excite + 0.3f * hot) * numb); To(_drums, 0.10f * numb + 0.65f * hot);
        }
    }
}
