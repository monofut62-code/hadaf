using Hadaf.Audio;
using Hadaf.Sim.Street;
using UnityEngine;

namespace Hadaf.Street
{
    /// The roof's sound: the neighbours' murmur that swells with the play, drums when haiba is full or lit, and the ball.
    public sealed class StreetSound : MonoBehaviour
    {
        AudioSource _bed, _dense, _drums, _cheer, _react; readonly AudioSource[] _pool = new AudioSource[8]; int _next; AudioClip[] _kick; AudioClip _post, _net, _bounce, _whistle, _end, _cheerUs, _cheerThem, _ooh; float _excite, _hush;
        static bool Off => Application.isBatchMode || Hadaf.Platform.CommandLine.Current.Get("audio", "") == "off";

        void Awake()
        {
            if (Off) { enabled = false; return; }
            AudioClip C(string n) { var c = Resources.Load<AudioClip>("HadafAudio/" + n); if (!c) Debug.LogWarning("HADAF_STREET missing sound " + n); return c; }
            AudioSource S(AudioClip c, bool loop) { var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.clip = c; s.loop = loop; s.volume = loop ? 0f : 1f; if (loop && c) s.Play(); return s; }
            _bed = S(C("crowd_mid"), true); _dense = S(C("crowd_dense"), true); _drums = S(C("drums"), true); _cheer = S(null, false); _react = S(null, false); _cheerUs = C("cheer_goal"); _cheerThem = C("cheer_goal2"); _ooh = C("reaction");
            for (int i = 0; i < _pool.Length; i++) _pool[i] = S(null, false);
            _kick = new[] { SfxSynth.Kick("k0", 0.2f, false, 31), SfxSynth.Kick("k1", 0.5f, false, 32), SfxSynth.Kick("k2", 1f, false, 33) }; _post = SfxSynth.Post("post"); _net = SfxSynth.Net("net"); _bounce = SfxSynth.Bounce("bounce"); _whistle = SfxSynth.Whistle("whistle", 0.3f); _end = SfxSynth.Whistle("whistle_end", 0.4f, 3, 0.2f, 4);
        }

        void Play(AudioClip c, float vol, float pitch = 1f) { var s = _pool[_next]; _next = (_next + 1) % _pool.Length; s.clip = c; s.volume = vol; s.pitch = pitch * Random.Range(0.95f, 1.05f); s.Play(); }
        void Ooh(float v) { if (!_react.isPlaying) _react.PlayOneShot(_ooh, v); }

        public void On(StreetEvent e)
        {
            if (!enabled) return;
            switch (e.Type)
            {
                case StreetEventType.Kick: Play(_kick[e.Value > 15f ? 1 : 0], 0.7f); break;
                case StreetEventType.Shot: Play(_kick[2], 1f); _excite = 1f; break;
                case StreetEventType.WallBounce: Play(_kick[0], Mathf.Clamp01(e.Value / 14f), 0.7f); break;
                case StreetEventType.Block: Play(_kick[0], Mathf.Clamp01(e.Value / 16f), 0.62f); break;
                case StreetEventType.Sweet: Play(_kick[2], 1f, 0.55f); Ooh(0.7f); break;
                case StreetEventType.Volley: Ooh(1f); break;
                case StreetEventType.Post: Play(_post, 0.9f); Ooh(0.8f); break;
                case StreetEventType.Save: Play(_kick[0], 0.8f, 0.8f); Ooh(0.6f); break;
                case StreetEventType.Nutmeg: Ooh(1f); _excite = 1f; break;
                case StreetEventType.Beaten: Ooh(0.45f); break;
                case StreetEventType.Goal: Play(_net, 0.9f); _cheer.clip = e.Side == 0 ? _cheerUs : _cheerThem; _cheer.volume = Mathf.Min(1f, 0.8f * StreetFans.Loud(e.Side)); _cheer.Play(); break;
                case StreetEventType.Ignite: _cheer.clip = _cheerUs; _cheer.volume = 0.8f; _cheer.Play(); Play(_kick[2], 1f, 0.4f); break;
                case StreetEventType.KickOff: Play(_whistle, 0.35f); break;
                case StreetEventType.FullTime: Play(_end, 0.45f); break;
            }
        }

        public void Mix(StreetMatch m, bool playing, float dt)
        {
            if (!enabled) return;
            _excite = Mathf.Max(0f, _excite - dt * 0.5f); float near = Mathf.Clamp01(Mathf.Abs(m.Ball.Pos.X) / m.HalfLength), hot = m.LitSide >= 0 ? 1f : m.ReadySide >= 0 ? 0.6f : 0f; _hush = Mathf.MoveTowards(_hush, playing ? 1f : 0.35f, dt * 2f);
            void To(AudioSource s, float v) => s.volume = Mathf.Lerp(s.volume, v * _hush, 1f - Mathf.Exp(-dt * 2.5f));
            To(_bed, 0.32f + 0.2f * near); To(_dense, 0.12f + 0.4f * _excite + 0.3f * hot); To(_drums, 0.10f + 0.65f * hot);
        }
    }
}
