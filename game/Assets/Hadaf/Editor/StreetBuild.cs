using System;
using System.IO;
using Hadaf.Street;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Hadaf.Animation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Hadaf.EditorTools
{
    /// The rooftop match as a Windows player, to game/Builds/Haiba/Haiba.exe:
    ///   -executeMethod Hadaf.EditorTools.StreetBuild.Build
    public static class StreetBuild
    {
        const string ScenePath = "Assets/Hadaf/Scenes/Street.unity";

        static T[] All<T>(string folder, string filter) where T : UnityEngine.Object
        {
            string at = "Assets/Hadaf/Street/" + folder; if (!AssetDatabase.IsValidFolder(at) || folder == "Faces" && System.Environment.GetEnvironmentVariable("HAIBA_SHARE") == "1") return new T[0];   // HAIBA_SHARE=1: a build to give away, without the faces whose licence is not known
            var all = new System.Collections.Generic.List<T>();
            foreach (var g in AssetDatabase.FindAssets(filter, new[] { at }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g); if (AssetImporter.GetAtPath(p) is TextureImporter t && (t.maxTextureSize != (p.EndsWith("_normal.png") ? 1024 : 2048) || t.anisoLevel != 4)) { t.maxTextureSize = p.EndsWith("_normal.png") ? 1024 : 2048; t.anisoLevel = 4; t.wrapModeU = TextureWrapMode.Repeat; t.wrapModeV = TextureWrapMode.Clamp; t.mipmapEnabled = true; t.textureCompression = TextureImporterCompression.CompressedHQ; t.SaveAndReimport(); }
                if (AssetImporter.GetAtPath(p) is TextureImporter b && p.EndsWith("_normal.png") && b.textureType != TextureImporterType.NormalMap) { b.textureType = TextureImporterType.NormalMap; b.SaveAndReimport(); }
                if (AssetImporter.GetAtPath(p) is ModelImporter o && (o.materialImportMode != ModelImporterMaterialImportMode.None || !o.isReadable || !o.generateMeshLods))
                { o.animationType = ModelImporterAnimationType.Generic; o.avatarSetup = ModelImporterAvatarSetup.NoAvatar; o.importAnimation = false; o.importCameras = false; o.importLights = false; o.materialImportMode = ModelImporterMaterialImportMode.None; o.importNormals = ModelImporterNormals.Import; o.importTangents = ModelImporterTangents.CalculateMikk; o.maxBonesPerVertex = 4; o.isReadable = true; o.generateMeshLods = true; o.SaveAndReimport(); }
                all.Add(AssetDatabase.LoadAssetAtPath<T>(p));
            }
            return all.ToArray();
        }

        public static void Build()
        {
            int code = 1; string name = PlayerSettings.productName, number = PlayerSettings.bundleVersion; var cut = PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Standalone); bool strip = PlayerSettings.stripUnusedMeshComponents;
            try
            {
                PlayerBuild.EnsurePipeline(); Pipeline(); Scene(); PlayerBuild.CopyData(); PlayerBuild.ApplyPlayerSettings(); PlayerSettings.productName = "Haiba"; PlayerSettings.bundleVersion = File.ReadAllText(Path.Combine(Application.dataPath, "../../tools/installer/VERSION.txt")).Trim(); PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Medium); PlayerSettings.stripUnusedMeshComponents = true; Park();
                string exe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Haiba", "Haiba.exe"));
                var s = BuildPipeline.BuildPlayer(new[] { ScenePath }, exe, BuildTarget.StandaloneWindows64, BuildOptions.None).summary;
                Debug.Log($"HADAF_BUILD result={s.result} errors={s.totalErrors} size_mb={s.totalSize / 1048576.0:0.0} time_s={s.totalTime.TotalSeconds:0} path={exe}");
                code = s.result == BuildResult.Succeeded ? 0 : 2;
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, cut); PlayerSettings.stripUnusedMeshComponents = strip; PlayerSettings.productName = name; PlayerSettings.bundleVersion = number; PlayerBuild.EnsurePipeline(); /* the classic mode's own again, and what was parked back in its place */ AssetDatabase.SaveAssets(); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        // ------------------------------------------------------------------ only what the rooftop uses goes into its player
        /// Everything under a Resources folder is put into a player whether it is used or not. The classic mode's character (its model, kits and masks) and its sounds step
        /// out of theirs while the rooftop is built, and back in afterwards; the assets themselves are not changed.
        static readonly (string Home, string Away)[] Parked = { ("Assets/HadafLocal/M4Player/Resources/HadafCharacterRef.asset", "Assets/HadafLocal/M4Player/HadafCharacterRef.asset"), ("Assets/HadafLocal/Audio/Resources/HadafAudio", "Assets/HadafLocal/Audio/HadafAudio") };
        static bool There(string path) => AssetDatabase.IsValidFolder(path) || File.Exists(path);
        static void Move(string from, string to) { if (!There(from) || There(to)) return; string e = AssetDatabase.MoveAsset(from, to); if (!string.IsNullOrEmpty(e)) throw new Exception(e); }
        static void Park() { foreach (var p in Parked) Move(p.Home, p.Away); }
        /// Also called before the classic mode is built, in case a build of the rooftop was cut short.
        internal static void Unpark() { foreach (var p in Parked) Move(p.Away, p.Home); }

        /// The clips with their speeds and contacts, and nothing of the model they were measured on but its scale. Local, like the set it is taken from.
        static CharacterSet Moves()
        {
            Unpark(); var full = CharacterSet.LoadRef(); if (!full) throw new Exception("no character set"); const string path = "Assets/HadafLocal/M4Player/HaibaMoves.asset"; var set = AssetDatabase.LoadAssetAtPath<CharacterSet>(path); bool fresh = !set; if (fresh) set = ScriptableObject.CreateInstance<CharacterSet>();
            EditorUtility.CopySerialized(full, set); set.name = "HaibaMoves"; var man = UnityEngine.Object.Instantiate(full.Model); set.HumanScale = man.GetComponentInChildren<Animator>().humanScale; UnityEngine.Object.DestroyImmediate(man);
            set.Model = null; set.KitShirt = set.KitShorts = set.KitNumber = null; set.KitMaskShirt = set.KitMaskShorts = set.KitFabricNormal = null; set.KitNumberMesh = set.KitBodyMesh = null; if (fresh) AssetDatabase.CreateAsset(set, path); EditorUtility.SetDirty(set); AssetDatabase.SaveAssets(); return set;
        }

        static Material Of(string shader, string name)
        {
            string path = "Assets/Hadaf/Settings/" + name + ".mat"; var s = Shader.Find(shader); if (!s) throw new Exception("no shader " + shader); var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (!m) { m = new Material(s); AssetDatabase.CreateAsset(m, path); } else if (m.shader != s) m.shader = s; return m;
        }

        /// The rooftop's own pipeline: soft shadows, occlusion in the corners, the haze; and a bare second renderer for the camera under the court.
        static void Pipeline()
        {
            const string dir = "Assets/Hadaf/Settings/"; var main = Renderer(dir + "Haiba_Renderer.asset"); var bare = Renderer(dir + "Haiba_Mirror.asset"); main.copyDepthMode = CopyDepthMode.AfterOpaques;
            var ao = Feature<ScreenSpaceAmbientOcclusion>(main, "Occlusion"); var o = new SerializedObject(ao); void Set(string p, float v) { var q = o.FindProperty("m_Settings." + p) ?? throw new Exception("no setting " + p); if (q.propertyType == SerializedPropertyType.Float) q.floatValue = v; else if (q.propertyType == SerializedPropertyType.Boolean) q.boolValue = v > 0f; else q.intValue = (int)v; }
            Set("AOMethod", 1f); Set("Downsample", 1f); Set("AfterOpaque", 1f); Set("Source", 0f); Set("NormalSamples", 1f); Set("Intensity", 1.3f); Set("DirectLightingStrength", 0.4f); Set("Radius", 0.32f); Set("Samples", 1f); Set("BlurQuality", 1f); Set("Falloff", 60f); o.ApplyModifiedPropertiesWithoutUndo();
            var haze = Feature<HaibaFogFeature>(main, "Haze"); haze.Haze = Of("Hidden/Haiba/Fog", "Mat_HaibaFog"); EditorUtility.SetDirty(haze); EditorUtility.SetDirty(main);
            string at = dir + "Haiba_URP.asset"; var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(at); if (!urp) { urp = UniversalRenderPipelineAsset.Create(main); AssetDatabase.CreateAsset(urp, at); }
            var u = new SerializedObject(urp); var list = u.FindProperty("m_RendererDataList"); list.arraySize = 2; list.GetArrayElementAtIndex(0).objectReferenceValue = main; list.GetArrayElementAtIndex(1).objectReferenceValue = bare;
            void Put(string p, float v) { var q = u.FindProperty(p) ?? throw new Exception("no setting " + p); if (q.propertyType == SerializedPropertyType.Float) q.floatValue = v; else if (q.propertyType == SerializedPropertyType.Boolean) q.boolValue = v > 0f; else q.intValue = (int)v; }
            Put("m_SoftShadowsSupported", 1f); Put("m_SoftShadowQuality", 2f); Put("m_MainLightShadowmapResolution", 2048f); Put("m_ShadowDistance", 48f); Put("m_ShadowCascadeCount", 2f); Put("m_RequireDepthTexture", 1f); Put("m_SupportsHDR", 1f); Put("m_ColorGradingMode", 1f); Put("m_AdditionalLightsRenderingMode", 1f); Put("m_AdditionalLightsPerObjectLimit", 4f); u.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(urp); AssetDatabase.SaveAssets();
            GraphicsSettings.defaultRenderPipeline = urp; int now = QualitySettings.GetQualityLevel(); for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; } QualitySettings.SetQualityLevel(now, false);
        }

        static UniversalRendererData Renderer(string path)
        {
            var r = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path); if (!r) { r = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(r, path); }
            if (!r.postProcessData) r.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset"); EditorUtility.SetDirty(r); return r;
        }

        static T Feature<T>(UniversalRendererData r, string name) where T : ScriptableRendererFeature
        {
            foreach (var x in r.rendererFeatures) if (x is T y) return y; var f = ScriptableObject.CreateInstance<T>(); f.name = name; AssetDatabase.AddObjectToAsset(f, r); AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out long id);
            var o = new SerializedObject(r); var a = o.FindProperty("m_RendererFeatures"); var m = o.FindProperty("m_RendererFeatureMap"); a.arraySize++; a.GetArrayElementAtIndex(a.arraySize - 1).objectReferenceValue = f; m.arraySize = a.arraySize; m.GetArrayElementAtIndex(m.arraySize - 1).longValue = id; o.ApplyModifiedPropertiesWithoutUndo(); return f;
        }

        static void Scene()
        {
            PlayerBuild.EnsurePanelSettings();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; cam.nearClipPlane = 0.2f; cam.farClipPlane = 600f; cam.gameObject.AddComponent<AudioListener>();
            var view = new GameObject("View").AddComponent<StreetView>();
            view.Wall = Of("Haiba/Surface", "Mat_HaibaWall"); view.Ground = Of("Haiba/Court", "Mat_HaibaCourt"); view.Water = Of("Haiba/Water", "Mat_HaibaWater"); view.Bake = Of("Hidden/Haiba/Bake", "Mat_HaibaBake"); view.Many = Of("Haiba/Many", "Mat_HaibaMany"); view.People = Of("Haiba/Crowd", "Mat_HaibaCrowd"); view.Masonry = Of("Haiba/Masonry", "Mat_HaibaMasonry"); view.Card = Of("Haiba/Card", "Mat_HaibaCard"); view.Faces = All<Texture2D>("Faces", "t:Texture2D"); view.Shapes = All<TextAsset>("Faces", "t:TextAsset"); view.Men_ = All<GameObject>("Men", "t:Model") is { Length: > 0 } men ? men[0] : null; view.MenLooks = System.Array.FindAll(All<Texture2D>("Men", "t:Texture2D"), x => x.name == "Skin" || x.name == "Hairs"); view.Hair = Of("Haiba/Hair", "Mat_HaibaHair"); view.Hair.SetTexture("_Strands", System.Array.Find(All<Texture2D>("Men", "t:Texture2D"), x => x.name == "Strands")); view.Net = Of("Haiba/Net", "Mat_HaibaNet"); view.Unlit = PlayerBuild.UnlitMat("Mat_Marker", Color.white); view.Cutout = PlayerBuild.CrowdMat(); view.Glass = PlayerBuild.TransparentUnlitMat("Mat_AiHeat"); view.Occlusion = Feature<ScreenSpaceAmbientOcclusion>(Renderer("Assets/Hadaf/Settings/Haiba_Renderer.asset"), "Occlusion"); (view.Body, view.Looks) = StreetPlayers.Load(); view.Moves = Moves();
            var hudGo = new GameObject("Hud"); var doc = hudGo.AddComponent<UIDocument>(); var so = new SerializedObject(doc);
            so.FindProperty("m_PanelSettings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PanelSettings>(PlayerBuild.PanelSettingsPath); so.ApplyModifiedPropertiesWithoutUndo();
            var hud = hudGo.AddComponent<StreetHud>(); hud.Regular = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Regular.ttf"); hud.Bold = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Bold.ttf");
            var game = new GameObject("Game").AddComponent<StreetGame>(); game.View = view; game.Hud = hud; game.Cam = cam; game.Sound = game.gameObject.AddComponent<StreetSound>();
            if (!hud.Bold || !view.Glass || !view.Cutout) throw new Exception("Street scene: a font or a material is missing");
            EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets();
        }
    }
}
