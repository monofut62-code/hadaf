using System.Collections;
using System.IO;
using Hadaf.CameraRig;
using Hadaf.Platform;
using UnityEngine;

namespace Hadaf.Modes
{
    /// M4 visual checks for the cameras and the instant replays (screen captures, HUD included).
    ///   -camerashots <png>  12 s of game time in: one frame from each selectable camera, a 3 x 2 sheet
    ///   -replayshots <png>  during the first instant replay: six frames 1.8 s apart (both passes), a 3 x 2 sheet
    /// Nothing here changes the match; the camera mode is put back after the camera sheet.
    public sealed class CameraShots : MonoBehaviour
    {
        string _cams, _replays; MatchDirector _dir; float _t; bool _camsDone, _repDone, _busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var cl = CommandLine.Current;
            if (!cl.Has("camerashots") && !cl.Has("replayshots")) return;
            var c = new GameObject("CameraShots").AddComponent<CameraShots>();
            DontDestroyOnLoad(c.gameObject);       // the player starts in the menu scene and then loads the match
            c._cams = cl.Has("camerashots") ? cl.Get("camerashots", "") : null;
            c._replays = cl.Has("replayshots") ? cl.Get("replayshots", "") : null;
        }

        void Update()
        {
            if (!_dir) { _dir = FindFirstObjectByType<MatchDirector>(); return; }
            if (_dir.View == null || _busy) return;
            _t += _dir.View.FrameGameDt;
            if (_cams != null && !_camsDone && _t >= 12f) { _camsDone = true; StartCoroutine(Cameras()); }
            if (_replays != null && !_repDone && _dir.ReplayPass == 1) { _repDone = true; StartCoroutine(Replays()); }
        }

        const int W = 640, H = 360;
        static void Put(Texture2D sheet, Texture2D shot, int cell)
        {
            var rt = RenderTexture.GetTemporary(W, H);
            Graphics.Blit(shot, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, W, H), (cell % 3) * W, (1 - cell / 3) * H);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        }

        IEnumerator Cameras()
        {
            _busy = true;
            var cam = _dir.BroadcastCamera; var before = cam.Mode;
            var sheet = new Texture2D(W * 3, H * 2, TextureFormat.RGB24, false);
            for (int k = 0; k < BroadcastCamera.Selectable.Length; k++)
            {
                cam.SetMode(BroadcastCamera.Selectable[k]);
                yield return null; yield return null;
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                Put(sheet, shot, k); Destroy(shot);
            }
            cam.SetMode(before);
            sheet.Apply(); File.WriteAllBytes(_cams, sheet.EncodeToPNG()); Destroy(sheet);
            Debug.Log("HADAF_CAMERASHOTS " + _cams);
            _busy = false;
        }

        IEnumerator Replays()
        {
            var sheet = new Texture2D(W * 3, H * 2, TextureFormat.RGB24, false);
            for (int k = 0; k < 6; k++)
            {
                yield return new WaitForSecondsRealtime(k == 0 ? 0.8f : 1.8f);
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                Put(sheet, shot, k); Destroy(shot);
                Debug.Log($"HADAF_REPLAYSHOTS frame={k} pass={_dir.ReplayPass}");
            }
            sheet.Apply(); File.WriteAllBytes(_replays, sheet.EncodeToPNG()); Destroy(sheet);
            Debug.Log("HADAF_REPLAYSHOTS " + _replays);
        }
    }
}
