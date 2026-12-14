using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Hadaf.Animation;
using Hadaf.Platform;
using Hadaf.Presentation;
using UnityEngine;

namespace Hadaf.DebugTools
{
    /// In-match check of the animated characters (M4 T7), on with "-charcheck <report path>" (and "-characters ref").
    /// Every frame, for every character: planted-foot slide (contact point within 2 cm of its rest height,
    /// horizontal speed, same joint in both frames), split standing / moving, and how often the playback rate
    /// hits its cap. Runs after the foot lock (late execution order). Writes the report when the application quits.
    /// "-charshot <png>": six side close-ups, 0.05 s of game time apart (about one sprint stride), of the
    /// fastest-moving player 12 s of game time into the match.
    [DefaultExecutionOrder(10000)]
    public sealed class CharacterCheck : MonoBehaviour
    {
        string _path;
        MatchView _view;
        readonly List<float> _slideMoving = new List<float>(), _slideStanding = new List<float>(), _speeds = new List<float>();
        readonly List<float> _slideLocked = new List<float>(), _slideFree = new List<float>(), _contactH = new List<float>();
        int _footSamples, _footLocked;
        readonly List<float> _slideFull = new List<float>(), _slideBlend = new List<float>(), _slideLockedWhileFree = new List<float>();
        int _frames, _samples, _capped, _moving;
        Vector3[,] _prev = new Vector3[0, 0];
        bool[,] _had;
        float _maxSpeed; double _gameTime;
        string _shotPath; int _shotIndex = -1, _shotTarget = -1; float _shotNext; Texture2D _sheet; Camera _cam; RenderTexture _rt;
        const int ShotW = 320, ShotH = 400, Shots = 6;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var cl = CommandLine.Current;
            if (!cl.Has("charcheck")) return;
            var go = new GameObject("CharacterCheck");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<CharacterCheck>();
            c._path = cl.Get("charcheck", "charcheck.txt");
            c._shotPath = cl.Has("charshot") ? cl.Get("charshot", "charshot.png") : null;
        }

        void LateUpdate()
        {
            if (!_view) _view = FindFirstObjectByType<MatchView>();
            if (!_view || !_view.Characters) return;
            var anims = _view.GetComponentsInChildren<CharacterAnimator>();
            float dt = _view.FrameGameDt;     // game time, like the animation (autoplay runs faster than real time)
            _gameTime += dt;
            if (_shotPath != null) Shoot(anims);
            if (_prev.GetLength(0) != anims.Length) { _prev = new Vector3[anims.Length, 4]; _had = new bool[anims.Length, 4]; }
            _frames++;
            for (int i = 0; i < anims.Length; i++)
            {
                var a = anims[i];
                _samples++;
                _speeds.Add(a.Speed); _maxSpeed = Mathf.Max(_maxSpeed, a.Speed);
                if (a.RateCapped) _capped++;
                if (a.Speed > 0.15f) _moving++;
                for (int foot = 0; foot < 2; foot++)
                {
                    var p = a.ContactPoint(foot, out float h, out bool toes);
                    _footSamples++; bool locked = a.Lock != null && a.Lock.LockWeight(foot) > 0f; if (locked) _footLocked++;
                    if (_frames % 10 == 0) _contactH.Add(h);
                    int slot = foot * 2 + (toes ? 1 : 0);
                    if (h < 0.02f && _had[i, slot] && dt > 0f)
                    {
                        var d = p - _prev[i, slot]; d.y = 0;
                        (a.Speed > 0.15f ? _slideMoving : _slideStanding).Add(d.magnitude / dt);
                        if (a.Speed > 0.15f) (locked ? _slideLocked : _slideFree).Add(d.magnitude / dt);
                        if (a.Speed > 0.15f && locked)
                        {
                            if (a.Lock.LockWeight(foot) >= 1f) _slideFull.Add(d.magnitude / dt);
                            else (a.Lock.IsLocked(foot) ? _slideBlend : _slideLockedWhileFree).Add(d.magnitude / dt);
                        }
                    }
                    for (int j = 0; j < 2; j++) { _prev[i, foot * 2 + j] = a.Joint(foot, j == 1); _had[i, foot * 2 + j] = true; }
                }
            }
        }

        void Shoot(CharacterAnimator[] anims)
        {
            float t = (float)_gameTime;
            if (_shotIndex < 0)
            {
                if (t < 12f) return;
                _shotTarget = 0;
                for (int i = 1; i < anims.Length; i++) if (anims[i].Speed > anims[_shotTarget].Speed) _shotTarget = i;
                _shotIndex = 0; _shotNext = t;
                _sheet = new Texture2D(ShotW * Shots, ShotH, TextureFormat.RGB24, false);
                _rt = new RenderTexture(ShotW, ShotH, 24) { antiAliasing = 4 };
                _cam = new GameObject("CharShotCam").AddComponent<Camera>();
                _cam.enabled = false; _cam.fieldOfView = 30; _cam.targetTexture = _rt;
                _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.4f, 0.45f, 0.5f);
            }
            if (_shotIndex >= Shots || t < _shotNext) return;
            var a = anims[_shotTarget].transform;
            Vector3 vel = anims[_shotTarget].Speed > 0.15f ? a.forward : a.forward;
            Vector3 side = Vector3.Cross(Vector3.up, vel).normalized;
            var target = a.position + Vector3.up * 0.85f;
            _cam.transform.position = target + side * 4f + Vector3.up * 0.3f;
            _cam.transform.LookAt(target);
            _cam.Render();
            RenderTexture.active = _rt;
            var tile = new Texture2D(ShotW, ShotH, TextureFormat.RGB24, false);
            tile.ReadPixels(new Rect(0, 0, ShotW, ShotH), 0, 0); tile.Apply();
            RenderTexture.active = null;
            _sheet.SetPixels(ShotW * _shotIndex, 0, ShotW, ShotH, tile.GetPixels());
            Destroy(tile);
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "HADAF_CHARSHOT {0} player={1} speed={2:0.00} rate={3:0.00}", _shotIndex, _shotTarget, anims[_shotTarget].Speed, anims[_shotTarget].Rate));
            _shotIndex++; _shotNext = t + 0.05f;
            if (_shotIndex == Shots)
            {
                _sheet.Apply();
                File.WriteAllBytes(_shotPath, _sheet.EncodeToPNG());
                Destroy(_cam.gameObject); _rt.Release();
            }
        }

        static string Stats(List<float> v)
        {
            if (v.Count == 0) return "n=0";
            var s = v.OrderBy(x => x).ToList();
            float P(float q) => s[(int)(q * (s.Count - 1))];
            return string.Format(CultureInfo.InvariantCulture, "n={0} median={1:0.000} p90={2:0.000} p95={3:0.000} p99={4:0.000}", s.Count, P(0.5f), P(0.9f), P(0.95f), P(0.99f));
        }

        void OnApplicationQuit()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Hadaf CharacterCheck (M4 T7): planted-foot slide in the match, m/s");
            sb.AppendLine($"frames={_frames} character_samples={_samples}");
            sb.AppendLine("slide_moving   " + Stats(_slideMoving));
            sb.AppendLine("slide_standing " + Stats(_slideStanding));
            sb.AppendLine("slide_moving_locked " + Stats(_slideLocked));
            sb.AppendLine("slide_moving_free   " + Stats(_slideFree));
            sb.AppendLine("  locked_full       " + Stats(_slideFull));
            sb.AppendLine("  blend_in          " + Stats(_slideBlend));
            sb.AppendLine("  blend_out         " + Stats(_slideLockedWhileFree));
            if (_view)
            {
                int lift = 0, drift = 0;
                foreach (var a in _view.GetComponentsInChildren<CharacterAnimator>()) if (a.Lock != null) { lift += a.Lock.ReleasesLift; drift += a.Lock.ReleasesDrift; }
                sb.AppendLine($"releases (lift)={lift} drag_frames (drift limit)={drift}");
            }
            sb.AppendLine("contact_height      " + Stats(_contactH));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "foot_locked_share={0:0.000}", _footSamples > 0 ? (float)_footLocked / _footSamples : 0));
            sb.AppendLine("speed          " + Stats(_speeds) + string.Format(CultureInfo.InvariantCulture, " max={0:0.00}", _maxSpeed));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "moving_share={0:0.000} rate_capped_share={1:0.0000}",
                _samples > 0 ? (float)_moving / _samples : 0, _samples > 0 ? (float)_capped / _samples : 0));
            File.WriteAllText(_path, sb.ToString());
            Debug.Log("HADAF_CHARCHECK\n" + sb);
        }
    }
}
