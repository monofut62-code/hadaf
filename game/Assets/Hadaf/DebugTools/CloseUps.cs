using System.Collections;
using System.IO;
using Hadaf.Presentation;
using UnityEngine;

namespace Hadaf.DebugTools
{
    /// M4 visual check: "-closeups <png>" renders a 3x2 sheet of close views 12 s of game time into the match
    /// (home back and front, away back, a keeper, the referee, the ball).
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
            var home = P(6); var away = P(17); var keeper = P(0); var ball = _view.Ball; var referee = _view.transform.Find("Referee");
            if (home) Shot(0, Chest(home) - home.forward * 2.0f + Vector3.up * 0.1f, Chest(home) - Vector3.up * 0.15f);          // home back: name, number
            // Home front: the slowest home outfield player (legs nearly straight), so the chest and shorts numbers show.
            Transform still = home; float slow = float.MaxValue;
            for (int i = 1; i <= 10; i++)
            {
                var t = P(i); var an = t ? t.GetComponent<Hadaf.Animation.CharacterAnimator>() : null;
                if (an && an.Speed < slow) { slow = an.Speed; still = t; }
            }
            if (still) Shot(1, still.position + Vector3.up * 1.1f + still.forward * 1.9f, still.position + Vector3.up * 1.0f);
            Debug.Log($"HADAF_CLOSEUPS front player={still?.name} speed={slow:0.00}");
            if (away) Shot(2, Chest(away) - away.forward * 2.0f + Vector3.up * 0.1f, Chest(away) - Vector3.up * 0.15f);          // away back
            if (keeper) Shot(3, Chest(keeper) + keeper.forward * 3.2f, keeper.position + Vector3.up * 0.9f);                   // keeper
            if (referee) Shot(4, Chest(referee) + referee.forward * 3.4f, referee.position + Vector3.up * 0.9f);               // referee
            if (ball) { var b = ball.position; Shot(5, b + new Vector3(0.9f, 0.35f, 0.5f), b); }                                // ball
            sheet.Apply();
            File.WriteAllBytes(_path, sheet.EncodeToPNG());
            Debug.Log("HADAF_CLOSEUPS " + _path);
            cam.targetTexture = null; Destroy(cam.gameObject); rt.Release(); Destroy(rt); Destroy(sheet);
        }
    }
}
