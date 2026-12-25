using System;
using System.IO;

using Hadaf.Animation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hadaf.EditorTools
{
    /// How the rooftop players stand and run, up close, as the match shows them: one row for each speed and way, from the front, the side and a quarter.
    ///   -executeMethod Hadaf.EditorTools.StreetStance.Sheet    captures/tmp/stance.png, and the angles of knees, back and arms in the log
    public static class StreetStance
    {
        static readonly (string name, float speed, float way)[] Rows = { ("stand", 0f, 0f), ("walk", 1.4f, 0f), ("jog", 3.2f, 0f), ("run", 6.2f, 0f), ("sprint", 8.6f, 0f), ("back", 2.6f, 180f), ("side", 2.6f, 90f) };

        public static void Sheet()
        {
            int code = 1;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var (body, looks) = StreetPlayers.Load(); var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(CharacterLabSetup.SetPath);
                var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.5f; sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f); RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.56f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 4f;
                var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.68f); cam.fieldOfView = 24f; const int W = 200, H = 300, Cols = 8;
                var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; cam.targetTexture = rt; var sheet = new Texture2D(W * Cols, H * Rows.Length, TextureFormat.RGB24, false); var tile = new Texture2D(W, H, TextureFormat.RGB24, false);
                for (int r = 0; r < Rows.Length; r++)
                {
                    int who = new[] { 1, 6, 2, 8, 3, 9, 4 }[r]; var go = UnityEngine.Object.Instantiate(body);
                    foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (s.name != "Body" && s.name != "Head_" + who && s.name != "Hair_" + who) { UnityEngine.Object.DestroyImmediate(s.gameObject); continue; } s.sharedMaterial = looks[who]; s.forceMatrixRecalculationPerRender = true; }
                    var a = go.AddComponent<CharacterAnimator>(); a.Fluid = true; a.Init(set); var an = go.GetComponent<Animator>(); Transform B(HumanBodyBones b) => an.GetBoneTransform(b);
                    var v = Quaternion.Euler(0f, Rows[r].way, 0f) * Vector3.forward * Rows[r].speed; for (int i = 0; i < 90; i++) { a.SetVelocity(v); a.SetLook(new Vector3(0f, 0.2f, 6f), 0.85f); a.Advance(1f / 60f); }
                    float knee = 0f, back = 0f, elbow = 0f, hip = 0f, wide = 0f; int n = 0;
                    for (int c = 0; c < Cols; c++)
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            a.SetVelocity(v); a.SetLook(new Vector3(0f, 0.2f, 6f), 0.85f); a.Advance(1f / 60f); n++;
                            for (int s = 0; s < 2; s++)
                            {
                                var u = B(s == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg).position; var l = B(s == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg).position; var f = B(s == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position; knee += 180f - Vector3.Angle(u - l, f - l);
                                var au = B(s == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position; var al = B(s == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).position; var ah = B(s == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position; elbow += 180f - Vector3.Angle(au - al, ah - al);
                            }
                            back += Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(B(HumanBodyBones.Neck).position - B(HumanBodyBones.Hips).position, Vector3.right), Vector3.right); hip += B(HumanBodyBones.Hips).position.y; wide += Mathf.Abs(B(HumanBodyBones.LeftFoot).position.x - B(HumanBodyBones.RightFoot).position.x);
                        }
                        float yaw = c < 3 ? 0f : c < 6 ? 90f : 40f; cam.transform.position = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 1.35f, 5.2f); cam.transform.LookAt(new Vector3(0f, 0.92f, 0f)); cam.Render(); if (r == 0 && c == 0) cam.Render();
                        RenderTexture.active = rt; tile.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null; sheet.SetPixels32(W * c, H * (Rows.Length - 1 - r), W, H, tile.GetPixels32());
                    }
                    Debug.Log($"HADAF_STANCE {Rows[r].name}: knees bent {knee / n / 2f:0} deg, back forward {back / n:0} deg, elbows {elbow / n / 2f:0} deg, hips at {hip / n:0.00} m, feet {wide / n:0.00} m apart, {a.Cadence:0.00} strides a second, each {a.Stride:0.00} of the clip's"); UnityEngine.Object.DestroyImmediate(go);
                }
                File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "captures", "tmp", "stance.png")), sheet.EncodeToPNG()); code = 0;
            }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        /// Every celebration, eight moments of it: captures/tmp/party.png
        public static void Party()
        {
            int code = 1;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var (body, looks) = StreetPlayers.Load(); var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(CharacterLabSetup.SetPath);
                var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.5f; sun.transform.rotation = Quaternion.Euler(42f, 145f, 0f); RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.56f); var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 4f;
                var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.6f, 0.68f); cam.fieldOfView = 26f; const int W = 200, H = 230, Cols = 9; int[] kinds = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 10, 11, 12, 20, 21, 22 };
                var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; cam.targetTexture = rt; var sheet = new Texture2D(W * Cols, H * kinds.Length, TextureFormat.RGB24, false); var tile = new Texture2D(W, H, TextureFormat.RGB24, false);
                for (int r = 0; r < kinds.Length; r++)
                {
                    int who = 1 + r % 9; if (who == 5) who = 2; var go = UnityEngine.Object.Instantiate(body);
                    foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (s.name != "Body" && s.name != "Head_" + who && s.name != "Hair_" + who) { UnityEngine.Object.DestroyImmediate(s.gameObject); continue; } s.sharedMaterial = looks[who]; s.forceMatrixRecalculationPerRender = true; }
                    var a = go.AddComponent<CharacterAnimator>(); a.Fluid = true; a.Init(set); var v = kinds[r] >= 10 && kinds[r] < 13 ? Vector3.forward * 7f : Vector3.zero; for (int i = 0; i < 60; i++) { a.SetVelocity(v); a.Advance(1f / 60f); }
                    for (int c = 0; c < Cols; c++)
                    {
                        // The last picture is the side of the one before it.
                        for (int i = 0; i < 12 && c < Cols - 1; i++) { bool legs = Hadaf.Street.StreetParty.Show(a.Pose, kinds[r], (c * 12 + i) / 60f, 0); a.Pose.Legs = Mathf.MoveTowards(a.Pose.Legs, legs ? 1f : 0f, 0.11f); a.Pose.Arms = Mathf.MoveTowards(a.Pose.Arms, 1f, 0.11f); a.SetVelocity(v); a.SetLook(new Vector3(0f, 2f, 7f), 0.85f); a.Advance(1f / 60f); }
                        cam.transform.position = Quaternion.Euler(0f, c == Cols - 1 ? 90f : 18f, 0f) * new Vector3(0f, 1.3f, 5.6f); cam.transform.LookAt(new Vector3(0f, 1.05f, 0f)); cam.Render(); if (r == 0 && c == 0) cam.Render();
                        RenderTexture.active = rt; tile.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null; sheet.SetPixels32(W * c, H * (kinds.Length - 1 - r), W, H, tile.GetPixels32());
                    }
                    UnityEngine.Object.DestroyImmediate(go);
                }
                File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "captures", "tmp", "party.png")), sheet.EncodeToPNG()); code = 0;
            }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
