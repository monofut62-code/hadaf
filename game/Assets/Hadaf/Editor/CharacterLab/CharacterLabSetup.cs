using System;
using System.IO;
using System.Linq;
using Hadaf.Animation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hadaf.EditorTools
{
    /// M4 CharacterLab: import settings, materials and the lab scene for the first player.
    /// Inputs are staged (local only, git-ignored) by tools/unity/m4_stage_characterlab.py into Assets/HadafLocal/M4Player.
    ///   Unity -batchmode -quit -projectPath game -executeMethod Hadaf.EditorTools.CharacterLabSetup.Setup
    /// Touches nothing outside Assets/HadafLocal. Match, simulation and existing scenes are not involved.
    public static class CharacterLabSetup
    {
        public const string Root = "Assets/HadafLocal/M4Player";
        public const string PlayerFbx = Root + "/Model/Hadaf_Player_Ref.fbx";
        public const string YBotFbx = Root + "/YBot/Y Bot.fbx";
        public const string ClipDir = Root + "/Clips";
        public const string TexDir = Root + "/Textures";
        public const string MatDir = Root + "/Materials";
        public const string ScenePath = Root + "/CharacterLab.unity";
        /// Runtime character set for the match (-characters ref): a Resources folder inside the local, git-ignored root.
        public const string SetPath = Root + "/Resources/" + CharacterSet.ResourceName + ".asset";

        /// Cyclic clips (loop time on). Everything else plays once.
        public static readonly string[] Loops =
        {
            "offensive idle", "goalkeeper idle", "jog forward", "jog backward", "jog strafe left", "jog strafe right",
            "Walking", "Standard Run", "Sprint", "Dribble"
        };

        public static void Setup()
        {
            int code = 1;
            try { DoSetup(); code = 0; }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        public static void DoSetup()
        {
            if (!File.Exists(PlayerFbx)) throw new FileNotFoundException("Stage the inputs first: python -I tools/unity/m4_stage_characterlab.py", PlayerFbx);
            AssetDatabase.Refresh();
            ConfigureTextures();
            AssetDatabase.Refresh();
            var mats = CreateMaterials();
            ConfigureYBot();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(YBotFbx).OfType<Avatar>().FirstOrDefault();
            if (!avatar || !avatar.isValid || !avatar.isHuman) throw new Exception("Y Bot humanoid avatar is not valid");
            int clips = ConfigureClips(avatar);
            ConfigurePlayer(mats);
            var set = BuildCharacterSet();
            BuildScene();
            AssetDatabase.SaveAssets();
            Debug.Log($"HADAF_LAB setup ok clips={clips} materials={mats.Length} set={SetPath}");
            foreach (var c in set.Forward) Debug.Log($"HADAF_LAB ground speed {c.Motion.name} = {c.GroundSpeed:0.000} m/s");
            foreach (var c in new[] { set.Backward, set.StrafeLeft, set.StrafeRight }) Debug.Log($"HADAF_LAB ground speed {c.Motion.name} = {c.GroundSpeed:0.000} m/s");
        }

        // ------------------------------------------------------------------ textures and materials
        static void ConfigureTextures()
        {
            foreach (var path in Directory.GetFiles(TexDir, "*.png").Select(p => p.Replace('\\', '/')))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti == null) continue;
                string n = Path.GetFileNameWithoutExtension(path);
                ti.textureType = n.EndsWith("_norm") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !(n.EndsWith("_rough") || n.EndsWith("_matal") || n.EndsWith("_MetalSmooth") || n.EndsWith("_norm"));
                ti.maxTextureSize = 4096;               // reference build: no reduction before the comparison
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            foreach (var tile in new[] { "1001", "1002" })
            {
                string outPath = $"{TexDir}/Kit_{tile}_MetalSmooth.png";
                if (File.Exists(outPath)) continue;
                // URP Lit reads metallic from R and smoothness from A of one map: combine the kit's two maps
                var metal = LoadRaw($"{TexDir}/Soccer_Outfit_Kit_01_{tile}_matal.png");
                var rough = LoadRaw($"{TexDir}/Soccer_Outfit_Kit_01_{tile}_rough.png");
                var m = metal.GetPixels32(); var r = rough.GetPixels32();
                var o = new Color32[m.Length];
                for (int i = 0; i < m.Length; i++) o[i] = new Color32(m[i].r, 0, 0, (byte)(255 - r[i].r));
                var tex = new Texture2D(metal.width, metal.height, TextureFormat.RGBA32, false);
                tex.SetPixels32(o); tex.Apply();
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(metal); UnityEngine.Object.DestroyImmediate(rough);
                AssetDatabase.ImportAsset(outPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(outPath);
                ti.sRGBTexture = false; ti.maxTextureSize = 4096; ti.SaveAndReimport();
            }
        }

        static Texture2D LoadRaw(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");

        /// One URP Lit material per slot (team tint comes in the team-materials step, through a property block).
        static Material[] CreateMaterials()
        {
            Directory.CreateDirectory(MatDir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit) throw new Exception("URP Lit shader not found");
            Material Make(string name, string baseMap, string normal, string metalSmooth, float smooth)
            {
                string path = $"{MatDir}/M4_{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
                m.shader = lit;
                m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_BaseMap", Tex(baseMap));
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", 0f);
                if (normal != null) { m.SetTexture("_BumpMap", Tex(normal)); m.EnableKeyword("_NORMALMAP"); }
                if (metalSmooth != null)
                {
                    m.SetTexture("_MetallicGlossMap", Tex(metalSmooth)); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                    m.SetFloat("_Smoothness", 1f);   // scale of the map's alpha
                }
                EditorUtility.SetDirty(m);
                return m;
            }
            return new[]
            {
                Make("Skin", "young_lightskinned_male_diffuse", null, null, 0.35f),
                Make("Eyes", "brown_eye", null, null, 0.8f),
                Make("Shirt", "Soccer_Outfit_Kit_01_1001_bcolor", "Soccer_Outfit_Kit_01_1001_norm", "Kit_1001_MetalSmooth", 1f),
                Make("ShortsSocks", "Soccer_Outfit_Kit_01_1002_bcolor", "Soccer_Outfit_Kit_01_1002_norm", "Kit_1002_MetalSmooth", 1f),
                Make("Boots", "boots_basecolor", null, null, 0.6f),
                Make("Hair", "hair_basecolor", null, null, 0.2f),
            };
        }

        // ------------------------------------------------------------------ models
        static void ConfigureYBot()
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(YBotFbx);
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false;
            mi.importCameras = false; mi.importLights = false;
            mi.SaveAndReimport();
        }

        static int ConfigureClips(Avatar source)
        {
            int n = 0;
            foreach (var path in Directory.GetFiles(ClipDir, "*.fbx").Select(p => p.Replace('\\', '/')))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;   // one humanoid definition for every clip
                mi.sourceAvatar = source;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importCameras = false; mi.importLights = false;
                mi.importAnimation = true;
                mi.clipAnimations = Array.Empty<ModelImporterClipAnimation>();
                mi.SaveAndReimport();
                var def = mi.defaultClipAnimations;
                if (def.Length == 0) throw new Exception("no take in " + path);
                var c = def[0];
                string name = Path.GetFileNameWithoutExtension(path);
                c.name = name;
                c.loopTime = Loops.Contains(name);
                // Root motion: rotation and height stay in the pose; horizontal travel is left on the root and
                // discarded at runtime (applyRootMotion = false): the simulation owns the position.
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                c.lockRootHeightY = true; c.keepOriginalPositionY = true; c.heightFromFeet = false;
                c.lockRootPositionXZ = false; c.keepOriginalPositionXZ = false;
                mi.clipAnimations = new[] { c };
                mi.SaveAndReimport();
                n++;
            }
            return n;
        }

        static void ConfigurePlayer(Material[] mats)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(PlayerFbx);
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;
            mi.importCameras = false; mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var m in mats)
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name.Substring(3)), m);
            mi.SaveAndReimport();
        }

        public static AnimationClip[] LoadClips() =>
            Directory.GetFiles(ClipDir, "*.fbx").OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .Select(p => AssetDatabase.LoadAllAssetsAtPath(p.Replace('\\', '/')).OfType<AnimationClip>()
                    .First(c => !c.name.StartsWith("__preview__")))
                .ToArray();

        // ------------------------------------------------------------------ runtime character set
        /// The match's reference character: model plus locomotion clips with ground speeds measured on this model.
        /// T8 only: add the kit templates to an existing CharacterSet without re-running the whole setup.
        public static void SetupKits()
        {
            try
            {
                var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(SetPath);
                if (!set) throw new Exception("no CharacterSet; run the full setup first");
                AddKits(set);
                AssetDatabase.SaveAssets();
                Debug.Log($"HADAF_LAB kits ok shirt={set.KitShirt.name} shorts={set.KitShorts.name}");
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogError("HADAF_LAB kits FAILED " + e); EditorApplication.Exit(1); }
        }

        /// Grey copies of the two kit maps (brightness = max of R, G, B, so the coloured areas become near white and
        /// the black trim stays black), and one template material per slot. Local files only (HadafLocal).
        static void AddKits(CharacterSet set)
        {
            // Template materials: the kit's normal and metal/smoothness maps, no base map. The match bakes each kit's
            // colours from the original Hadaf masks (KitDesign) and sets the base map per kit.
            Material Kit(string slot)
            {
                var baseMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/M4_{slot}.mat");
                string path = $"{MatDir}/M4_Kit{slot}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(baseMat); AssetDatabase.CreateAsset(m, path); }
                else m.CopyPropertiesFromMaterial(baseMat);
                m.SetTexture("_BaseMap", null);
                m.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(m);
                return m;
            }
            set.KitShirt = Kit("Shirt");
            set.KitShorts = Kit("ShortsSocks");
            // Numbers: URP Lit, alpha-tested; the digit atlas and colour are set per kit in the match.
            string np = $"{MatDir}/M4_KitNumber.mat";
            var num = AssetDatabase.LoadAssetAtPath<Material>(np);
            if (!num) { num = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(num, np); }
            num.SetFloat("_AlphaClip", 1f); num.SetFloat("_Cutoff", 0.5f); num.EnableKeyword("_ALPHATEST_ON");
            num.SetFloat("_Smoothness", 0.25f); num.SetFloat("_Cull", 2f);
            EditorUtility.SetDirty(num);
            set.KitNumber = num;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            KitDesign.BuildMasks();
            // The shirt's third-party normal and metal/smoothness maps carry the printed graphic: replaced by an
            // original fine-knit detail normal (KitDesign.FabricNormal) and a constant smoothness.
            var sh = set.KitShirt;
            sh.SetTexture("_BumpMap", null); sh.DisableKeyword("_NORMALMAP");
            sh.SetTexture("_MetallicGlossMap", null); sh.DisableKeyword("_METALLICSPECGLOSSMAP"); sh.SetFloat("_Smoothness", 0.3f);
            sh.SetTexture("_DetailNormalMap", set.KitFabricNormal); sh.SetFloat("_DetailNormalMapScale", 0.6f);
            sh.SetTextureScale("_DetailAlbedoMap", new Vector2(14f, 14f)); sh.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(sh);
            AssetDatabase.SaveAssets();
        }

        /// M5 P7: add the one-shot action clips to an existing CharacterSet without re-running the whole setup.
        public static void SetupActions()
        {
            try
            {
                var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(SetPath);
                if (!set) throw new Exception("no CharacterSet; run the full setup first");
                AddActions(set);
                EditorUtility.SetDirty(set);
                AssetDatabase.SaveAssets();
                Debug.Log($"HADAF_LAB actions ok {set.Penalty.name}, {set.KeeperIdle.name}, {set.DiveLeft.name}, {set.DiveRight.name}");
                CharacterLabTests.ActionSheet(new[] { set.Penalty, set.DiveLeft, set.DiveRight });
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogError("HADAF_LAB actions FAILED " + e); EditorApplication.Exit(1); }
        }

        static void AddActions(CharacterSet set)
        {
            var clips = LoadClips();
            AnimationClip C(string n) => clips.First(c => c.name == n);
            set.Penalty = C("soccer penalty kick"); set.KeeperIdle = C("goalkeeper idle");
            set.DiveLeft = C("goalkeeper diving save"); set.DiveRight = C("goalkeeper diving save (2)");
        }

        static CharacterSet BuildCharacterSet()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var clips = LoadClips();
            AnimationClip C(string n) => clips.First(c => c.name == n);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerFbx);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            var anim = go.GetComponent<Animator>();
            var rest = go.GetComponentsInChildren<Transform>().Select(t => (t, t.localPosition, t.localRotation)).ToArray();
            CharacterSet.Clip Measure(string n, bool idle = false)
            {
                foreach (var r in rest) { r.t.localPosition = r.Item2; r.t.localRotation = r.Item3; }
                var c = C(n);
                return new CharacterSet.Clip { Motion = c, GroundSpeed = idle ? 0f : CharacterLabTests.GroundSpeed(go, anim, c) };
            }
            var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(SetPath);
            bool create = !set;
            if (create) set = ScriptableObject.CreateInstance<CharacterSet>();
            set.Model = model;
            set.Forward = new[] { Measure("offensive idle", true), Measure("Walking"), Measure("jog forward"), Measure("Standard Run"), Measure("Sprint") };
            set.Backward = Measure("jog backward"); set.StrafeLeft = Measure("jog strafe left"); set.StrafeRight = Measure("jog strafe right");
            UnityEngine.Object.DestroyImmediate(go);
            for (int i = 2; i < set.Forward.Length; i++)
                if (set.Forward[i].GroundSpeed <= set.Forward[i - 1].GroundSpeed) throw new Exception("forward ground speeds are not increasing: " + set.Forward[i].Motion.name);
            if (create) { Directory.CreateDirectory(Path.GetDirectoryName(SetPath)); AssetDatabase.CreateAsset(set, SetPath); }
            AddKits(set);
            AddActions(set);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            return set;
        }

        // ------------------------------------------------------------------ scene
        /// A line-up: the player at rest, then one copy per clip (Play mode plays them; root motion discarded).
        static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerFbx);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground"; ground.transform.localScale = new Vector3(8, 1, 4);
            var clips = LoadClips();
            const float gap = 2.2f;
            for (int i = -1; i < clips.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                int col = (i + 1) % 9, row = (i + 1) / 9;
                go.transform.position = new Vector3((col - 4) * gap, 0, row * gap * 1.6f);
                if (i < 0) { go.name = "Player_Rest"; continue; }
                go.name = "Player_" + clips[i].name;
                var p = go.AddComponent<LabClipPlayer>();
                p.Clip = clips[i];
            }
            var cam = Camera.main;
            cam.transform.position = new Vector3(0, 4.5f, -12f);
            cam.transform.rotation = Quaternion.Euler(14, 0, 0);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}
