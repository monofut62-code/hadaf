using System;
using System.IO;
using System.Linq;
using Hadaf.Animation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hadaf.EditorTools
{
    /// The street match's action clips: added to the local character set with the moment of contact measured on the model
    /// (the instant one foot is fastest relative to the hips), and drawn as a sheet to be checked by eye.
    ///   -executeMethod Hadaf.EditorTools.StreetClips.Setup
    public static class StreetClips
    {
        static readonly string[] Names = { "Soccer Pass", "strike foward jog", "soccer tackle", "soccer trip", "goalkeeper catch", "goalkeeper diving save", "goalkeeper diving save (2)" };

        public static void Setup()
        {
            int code = 1;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);      // first: it unloads whatever is not referenced
                var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(CharacterLabSetup.SetPath);
                if (!set) throw new Exception("no CharacterSet; run the character lab setup first");
                var all = CharacterLabSetup.LoadClips(); var clips = Names.Select(n => all.First(c => c.name == n)).ToArray();
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharacterLabSetup.PlayerFbx));
                var anim = go.GetComponent<Animator>();
                CharacterSet.Action A(int i) => new CharacterSet.Action { Motion = clips[i], Contact = Contact(go, anim, clips[i]) };
                set.Pass = A(0); set.Strike = A(1); set.Tackle = A(2); set.Trip = A(3); set.Catch = A(4);
                EditorUtility.SetDirty(set); AssetDatabase.SaveAssets();
                Sheet(go, clips);
                code = 0;
            }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        static float Contact(GameObject go, Animator anim, AnimationClip clip)
        {
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            var feet = new[] { anim.GetBoneTransform(HumanBodyBones.LeftToes), anim.GetBoneTransform(HumanBodyBones.RightToes) };
            const float dt = 1f / 120f; float best = 0f, at = 0f; int foot = 0; var prev = new Vector3[2];
            for (float t = 0f; t < clip.length; t += dt)
            {
                clip.SampleAnimation(go, t);
                for (int f = 0; f < 2; f++)
                {
                    var p = feet[f].position - hips.position;
                    float v = t > 0f ? (p - prev[f]).magnitude / dt : 0f;
                    prev[f] = p;
                    if (v > best && v < 60f) { best = v; at = t; foot = f; }
                }
            }
            Debug.Log($"HADAF_STREET clip '{clip.name}' length={clip.length:0.00} contact={at:0.00} foot={(foot == 0 ? "left" : "right")} speed={best:0.0}");
            return at;
        }

        static void Sheet(GameObject go, AnimationClip[] clips)
        {
            var light = new GameObject("Key").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.6f; light.transform.rotation = Quaternion.Euler(35, 150, 0);
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.16f, 0.17f, 0.2f); cam.fieldOfView = 34; cam.nearClipPlane = 0.1f;
            const int S = 190, Cols = 14;
            var rt = new RenderTexture(S, S, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; cam.targetTexture = rt;
            var sheet = new Texture2D(S * Cols, S * clips.Length, TextureFormat.RGB24, false); var tile = new Texture2D(S, S, TextureFormat.RGB24, false);
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            var shown = new GameObject("Baked"); var baked = new Mesh();
            shown.AddComponent<MeshFilter>().sharedMesh = baked; shown.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials; smr.enabled = false;
            for (int c = 0; c < clips.Length; c++)
                for (int i = 0; i < Cols; i++)
                {
                    clips[c].SampleAnimation(go, clips[c].length * i / Cols);
                    smr.BakeMesh(baked, true); baked.RecalculateBounds();
                    shown.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    var at = baked.bounds.center + smr.transform.position; at.y = 0.9f;
                    cam.transform.position = at + new Vector3(5f, 0.6f, 1.5f); cam.transform.LookAt(at);
                    if (i == 0 && c == 0) cam.Render();
                    cam.Render();
                    RenderTexture.active = rt; tile.ReadPixels(new Rect(0, 0, S, S), 0, 0); tile.Apply(); RenderTexture.active = null;
                    sheet.SetPixels(S * i, S * (clips.Length - 1 - c), S, S, tile.GetPixels());
                }
            sheet.Apply();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "captures", "haiba")); Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "clips.png"), sheet.EncodeToPNG());
        }
    }
}
