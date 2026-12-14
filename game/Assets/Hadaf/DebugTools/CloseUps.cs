using System.Collections;
using System.IO;
using Hadaf.Presentation;
using UnityEngine;

namespace Hadaf.DebugTools
{
    /// M4 visual check: "-closeups <png>" renders a 3x2 sheet of close views 12 s of game time into the match
    /// (back and front of a home player, front of an away player, a keeper, the ball, the grass at eye height).
    /// A temporary camera is used; the broadcast view and the simulation are not touched.
    public sealed class CloseUps : MonoBehaviour
    {
        string _path; MatchView _view; float _t; bool _done;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == "-closeups") { var go = new GameObject("CloseUps"); go.AddComponent<CloseUps>()._path = a[i + 1]; DontDestroyOnLoad(go); }
        }

        void LateUpdate()
        {
            if (_done) return;
            if (!_view) { _view = FindFirstObjectByType<MatchView>(); return; }
            _t += _view.FrameGameDt;
            if (_t >= 12f) { _done = true; StartCoroutine(Shoot()); }
        }

        IEnumerator Shoot()
        {
            yield return new WaitForEndOfFrame();
            const int W = 640, H = 480;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            var cam = new GameObject("CloseUpCam").AddComponent<Camera>();
            var main = Camera.main;
            if (main) { cam.clearFlags = main.clearFlags; cam.backgroundColor = main.backgroundColor; }
            cam.fieldOfView = 35f; cam.nearClipPlane = 0.05f; cam.targetTexture = rt; cam.enabled = false;
            var sheet = new Texture2D(W * 3, H * 2, TextureFormat.RGB24, false);
            Transform P(int i) => _view.transform.Find("Player" + i);

            void Shot(int cell, Vector3 eye, Vector3 at)
            {
                cam.transform.position = eye; cam.transform.LookAt(at);
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, W, H), (cell % 3) * W, (1 - cell / 3) * H);
                RenderTexture.active = null;
            }
            Vector3 Chest(Transform p) => p.position + Vector3.up * 1.25f;
            var home = P(6); var away = P(17); var keeper = P(0); var ball = _view.Ball;
            if (home) Shot(0, Chest(home) - home.forward * 2.2f + Vector3.up * 0.1f, Chest(home) - Vector3.up * 0.2f);          // home back
            if (home) Shot(1, Chest(home) + home.forward * 2.2f + Vector3.up * 0.1f, Chest(home) - Vector3.up * 0.2f);          // home front
            if (away) Shot(2, Chest(away) + away.forward * 2.6f, away.position + Vector3.up * 0.9f);                            // away, full body
            if (keeper) Shot(3, Chest(keeper) + keeper.forward * 3.2f, keeper.position + Vector3.up * 0.9f);                   // keeper
            if (ball) { var b = ball.position; Shot(4, b + new Vector3(0.9f, 0.35f, 0.5f), b); }                                // ball
            if (home) { var g = home.position; Shot(5, new Vector3(g.x, 1.7f, g.z) - Vector3.forward * 6f, new Vector3(g.x, 0f, g.z) + Vector3.forward * 6f); }   // grass
            sheet.Apply();
            File.WriteAllBytes(_path, sheet.EncodeToPNG());
            Debug.Log("HADAF_CLOSEUPS " + _path);
            cam.targetTexture = null; Destroy(cam.gameObject); rt.Release(); Destroy(rt); Destroy(sheet);
        }
    }
}
