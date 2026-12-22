using System;
using System.IO;
using Hadaf.Street;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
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
                PlayerBuild.EnsurePipeline(); Scene(); PlayerBuild.CopyData(); PlayerBuild.ApplyPlayerSettings(); PlayerSettings.productName = "Haiba";
                string exe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Haiba", "Haiba.exe"));
                var s = BuildPipeline.BuildPlayer(new[] { ScenePath }, exe, BuildTarget.StandaloneWindows64, BuildOptions.None).summary;
                Debug.Log($"HADAF_BUILD result={s.result} errors={s.totalErrors} size_mb={s.totalSize / 1048576.0:0.0} time_s={s.totalTime.TotalSeconds:0} path={exe}");
                code = s.result == BuildResult.Succeeded ? 0 : 2;
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { PlayerSettings.productName = name; AssetDatabase.SaveAssets(); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        static void Scene()
        {
            PlayerBuild.EnsurePanelSettings();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; cam.nearClipPlane = 0.2f; cam.farClipPlane = 600f; cam.gameObject.AddComponent<AudioListener>();
            var view = new GameObject("View").AddComponent<StreetView>();
            view.Lit = PlayerBuild.Mat("Mat_Street", Color.white, 0.1f); view.Unlit = PlayerBuild.UnlitMat("Mat_Marker", Color.white); view.Cutout = PlayerBuild.CrowdMat(); view.Glass = PlayerBuild.TransparentUnlitMat("Mat_AiHeat"); (view.Body, view.Looks) = StreetPlayers.Load();
            var hudGo = new GameObject("Hud"); var doc = hudGo.AddComponent<UIDocument>(); var so = new SerializedObject(doc);
            so.FindProperty("m_PanelSettings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PanelSettings>(PlayerBuild.PanelSettingsPath); so.ApplyModifiedPropertiesWithoutUndo();
            var hud = hudGo.AddComponent<StreetHud>(); hud.Regular = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Regular.ttf"); hud.Bold = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Bold.ttf");
            var game = new GameObject("Game").AddComponent<StreetGame>(); game.View = view; game.Hud = hud; game.Cam = cam; game.Sound = game.gameObject.AddComponent<StreetSound>();
            if (!hud.Bold || !view.Glass || !view.Cutout) throw new Exception("Street scene: a font or a material is missing");
            EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets();
        }
    }
}
