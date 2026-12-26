using System;
using System.IO;
using Hadaf.Street;
using UnityEditor;
using UnityEditor.Build.Reporting;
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

        public static void Build()
        {
            int code = 1; string name = PlayerSettings.productName;
            try
            {
                PlayerBuild.EnsurePipeline(); Pipeline(); Scene(); PlayerBuild.CopyData(); PlayerBuild.ApplyPlayerSettings(); PlayerSettings.productName = "Haiba";
                string exe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Haiba", "Haiba.exe"));
                var s = BuildPipeline.BuildPlayer(new[] { ScenePath }, exe, BuildTarget.StandaloneWindows64, BuildOptions.None).summary;
                Debug.Log($"HADAF_BUILD result={s.result} errors={s.totalErrors} size_mb={s.totalSize / 1048576.0:0.0} time_s={s.totalTime.TotalSeconds:0} path={exe}");
                code = s.result == BuildResult.Succeeded ? 0 : 2;
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { PlayerSettings.productName = name; PlayerBuild.EnsurePipeline(); /* the classic mode's own again */ AssetDatabase.SaveAssets(); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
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
            view.Wall = Of("Haiba/Surface", "Mat_HaibaWall"); view.Ground = Of("Haiba/Court", "Mat_HaibaCourt"); view.Water = Of("Haiba/Water", "Mat_HaibaWater"); view.Bake = Of("Hidden/Haiba/Bake", "Mat_HaibaBake"); view.Many = Of("Haiba/Many", "Mat_HaibaMany"); view.People = Of("Haiba/Crowd", "Mat_HaibaCrowd"); view.Unlit = PlayerBuild.UnlitMat("Mat_Marker", Color.white); view.Cutout = PlayerBuild.CrowdMat(); view.Glass = PlayerBuild.TransparentUnlitMat("Mat_AiHeat"); view.Occlusion = Feature<ScreenSpaceAmbientOcclusion>(Renderer("Assets/Hadaf/Settings/Haiba_Renderer.asset"), "Occlusion"); (view.Body, view.Looks) = StreetPlayers.Load();
            var hudGo = new GameObject("Hud"); var doc = hudGo.AddComponent<UIDocument>(); var so = new SerializedObject(doc);
            so.FindProperty("m_PanelSettings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PanelSettings>(PlayerBuild.PanelSettingsPath); so.ApplyModifiedPropertiesWithoutUndo();
            var hud = hudGo.AddComponent<StreetHud>(); hud.Regular = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Regular.ttf"); hud.Bold = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Bold.ttf");
            var game = new GameObject("Game").AddComponent<StreetGame>(); game.View = view; game.Hud = hud; game.Cam = cam; game.Sound = game.gameObject.AddComponent<StreetSound>();
            if (!hud.Bold || !view.Glass || !view.Cutout) throw new Exception("Street scene: a font or a material is missing");
            EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets();
        }
    }
}
