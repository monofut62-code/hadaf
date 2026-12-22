using System;
using System.IO;
using System.Linq;
using Hadaf.Animation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hadaf.EditorTools
{
    /// The street match's action clips, from the same licensed pack as the rest. Every clip also gets a mirrored copy
    /// ("name L"), so a player has two feet and a keeper two sides.
    ///   -executeMethod Hadaf.EditorTools.StreetClips.Import    settings for the clips in HadafLocal/Street/Clips
    ///   -executeMethod Hadaf.EditorTools.StreetClips.Survey    measures each clip and draws it: captures/tmp/clips-sheet.png
    ///   -executeMethod Hadaf.EditorTools.StreetClips.Setup     fills the character set
    public static class StreetClips
    {
        const string Dir = "Assets/HadafLocal/Street/Clips";
        static readonly string[] Loops = { "goalkeeper sidestep", "goalkeeper sidestep (2)", "jog forward diagonal", "jog forward diagonal (2)" };
        static readonly string[] Shared = { "Soccer Pass", "strike foward jog", "soccer penalty kick", "Chip", "soccer tackle", "soccer trip", "goalkeeper catch", "goalkeeper diving save", "goalkeeper diving save (2)", "Dribble" };

        static void Run(Action what) { int code = 1; try { what(); code = 0; } catch (Exception e) { Debug.LogException(e); } if (Application.isBatchMode) EditorApplication.Exit(code); }

        public static void Import() => Run(() =>
        {
            // The clips shared with the 11-a-side match are copied, so that the mirrored take does not touch its import.
            foreach (var n in Shared) { string to = $"{Dir}/{n}.fbx"; if (!File.Exists(to)) File.Copy($"{CharacterLabSetup.ClipDir}/{n}.fbx", to); }
            AssetDatabase.Refresh();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(CharacterLabSetup.YBotFbx).OfType<Avatar>().First();
            foreach (var path in Directory.GetFiles(Dir, "*.fbx").Select(p => p.Replace('\\', '/')))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(path); if (mi.clipAnimations.Length == 2) continue;
                mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; mi.sourceAvatar = avatar;
                mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importCameras = false; mi.importLights = false; mi.importAnimation = true;
                mi.SaveAndReimport();
                string name = Path.GetFileNameWithoutExtension(path);
                ModelImporterClipAnimation Take(bool mirror)
                {
                    var c = mi.defaultClipAnimations[0]; c.name = mirror ? name + " L" : name; c.mirror = mirror; c.loopTime = Loops.Contains(name);
                    c.lockRootRotation = true; c.keepOriginalOrientation = true; c.lockRootHeightY = true; c.keepOriginalPositionY = true; c.heightFromFeet = false; c.lockRootPositionXZ = false; c.keepOriginalPositionXZ = false;
                    return c;
                }
                mi.clipAnimations = new[] { Take(false), Take(true) }; mi.SaveAndReimport();
            }
        });

        static AnimationClip[] All() => Directory.GetFiles(Dir, "*.fbx").OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p.Replace('\\', '/')).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__"))).ToArray();

        public static void Survey() => Run(() =>
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharacterLabSetup.PlayerFbx));
            var anim = go.GetComponent<Animator>(); var clips = All().Where(c => !c.name.EndsWith(" L")).ToArray();
            foreach (var c in clips) Measure(go, anim, c);
            Sheet(go, clips);
        });

        public static void Setup() => Run(() =>
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);      // first: it unloads whatever is not referenced
            var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(CharacterLabSetup.SetPath); if (!set) throw new Exception("no CharacterSet; run the character lab setup first");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharacterLabSetup.PlayerFbx)); var anim = go.GetComponent<Animator>();
            CharacterSet.Action A(AnimationClip c) => new CharacterSet.Action { Motion = c, Contact = c.isLooping ? c.averageSpeed.x : Measure(go, anim, c) };
            var idle = CharacterLabSetup.LoadClips().First(c => c.name == "offensive idle");
            set.Street = All().Select(A).Append(new CharacterSet.Action { Motion = idle }).ToArray(); EditorUtility.SetDirty(set); AssetDatabase.SaveAssets();
            foreach (var a in set.Street) if (a.Motion.isLooping) Debug.Log($"HADAF_STREET loop '{a.Motion.name}' speed {a.Motion.averageSpeed} contact {a.Contact:0.00}");
            Debug.Log($"HADAF_STREET set: {set.Street.Length} clips");
        });

        /// Foot contact, the instant a hand is highest, lowest or furthest to a side, and how far the hips travel.
        static float Measure(GameObject go, Animator anim, AnimationClip clip)
        {
            Transform B(HumanBodyBones b) => anim.GetBoneTransform(b); var hips = B(HumanBodyBones.Hips);
            var feet = new[] { B(HumanBodyBones.LeftToes), B(HumanBodyBones.RightToes) }; var hands = new[] { B(HumanBodyBones.LeftHand), B(HumanBodyBones.RightHand) };
            const float dt = 1f / 120f; float best = 0f, at = 0f; int foot = 0; var prev = new Vector3[2]; var trail = "";
            for (float t = 0f; t < clip.length; t += dt)
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); clip.SampleAnimation(go, t);
                for (int f = 0; f < 2; f++) { var p = feet[f].position - hips.position; float v = t > 0f ? (p - prev[f]).magnitude / dt : 0f; prev[f] = p; if (v > best && v < 60f) { best = v; at = t; foot = f; } }
                if (Mathf.FloorToInt(t / 0.1f) != Mathf.FloorToInt((t - dt) / 0.1f)) { var h = (hands[0].position + hands[1].position) * 0.5f - go.transform.position; trail += $" {t:0.0}:({h.x:0.0},{h.y:0.0},{h.z:0.0})h{hips.position.y:0.0}"; }
            }
            Debug.Log($"HADAF_STREET clip '{clip.name}' length={clip.length:0.00} contact={at:0.00} foot={(foot == 0 ? "left" : "right")} speed={best:0.0} hands{trail}");
            return at;
        }

        static void Sheet(GameObject go, AnimationClip[] clips)
        {
            var light = new GameObject("Key").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.6f; light.transform.rotation = Quaternion.Euler(35, 150, 0);
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.16f, 0.17f, 0.2f); cam.fieldOfView = 34; cam.nearClipPlane = 0.1f;
            const int S = 130, Cols = 15;
            var rt = new RenderTexture(S, S, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; cam.targetTexture = rt;
            var sheet = new Texture2D(S * Cols, S * clips.Length, TextureFormat.RGB24, false); var tile = new Texture2D(S, S, TextureFormat.RGB24, false);
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            var shown = new GameObject("Baked"); var baked = new Mesh();
            shown.AddComponent<MeshFilter>().sharedMesh = baked; shown.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials; smr.enabled = false;
            for (int c = 0; c < clips.Length; c++)
                for (int i = 0; i < Cols; i++)
                {
                    go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); clips[c].SampleAnimation(go, clips[c].length * i / Cols);
                    smr.BakeMesh(baked, true); baked.RecalculateBounds();
                    shown.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    var at = baked.bounds.center + smr.transform.position; at.y = 0.9f;
                    cam.transform.position = at + new Vector3(4f, 0.8f, 3.5f); cam.transform.LookAt(at);
                    if (i == 0 && c == 0) cam.Render();
                    cam.Render();
                    RenderTexture.active = rt; tile.ReadPixels(new Rect(0, 0, S, S), 0, 0); tile.Apply(); RenderTexture.active = null;
                    sheet.SetPixels(S * i, S * (clips.Length - 1 - c), S, S, tile.GetPixels());
                }
            sheet.Apply();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "captures", "tmp")); Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "clips-sheet.png"), sheet.EncodeToPNG());
        }
    }
}
