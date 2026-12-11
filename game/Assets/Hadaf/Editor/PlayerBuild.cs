using System;
using System.IO;
using Hadaf.CameraRig;
using Hadaf.DebugTools;
using Hadaf.Presentation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hadaf.EditorTools
{
    /// Reproducible player build for the benchmark scene (used by tools/ci/run-benchmark.ps1):
    ///   Unity -batchmode -quit -projectPath game -executeMethod Hadaf.EditorTools.PlayerBuild.BuildBenchmark
    /// Creates the graybox materials and the scene if they are missing, copies data/ into
    /// StreamingAssets, and builds Windows x64 (Mono) to game/Builds/Benchmark/Hadaf.exe.
    public static class PlayerBuild
    {
        public const string ScenePath = "Assets/Hadaf/Scenes/Benchmark.unity";
        const string MatDir = "Assets/Hadaf/Presentation/Graybox";

        public static void BuildBenchmark()
        {
            int code = 1;
            try
            {
                EnsurePipeline();
                EnsureScene();
                CopyData();
                ApplyPlayerSettings();
                string exe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Benchmark", "Hadaf.exe"));
                var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, exe, BuildTarget.StandaloneWindows64, BuildOptions.None);
                var s = report.summary;
                Debug.Log($"HADAF_BUILD result={s.result} errors={s.totalErrors} size_mb={s.totalSize / 1048576.0:0.0} time_s={s.totalTime.TotalSeconds:0} path={exe}");
                code = s.result == BuildResult.Succeeded ? 0 : 2;
            }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        const string SettingsDir = "Assets/Hadaf/Settings";

        /// URP must be the active pipeline, or every URP material renders magenta (found in the
        /// first benchmark capture, 2026-12-11). Creates and assigns the asset if it is missing.
        public static void EnsurePipeline()
        {
            string urpPath = SettingsDir + "/Hadaf_URP.asset", rdPath = SettingsDir + "/Hadaf_Renderer.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
            if (!urp)
            {
                Directory.CreateDirectory(SettingsDir);
                var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, rdPath);
                urp = UniversalRenderPipelineAsset.Create(rd);
                urp.shadowDistance = 120f;
                AssetDatabase.CreateAsset(urp, urpPath);
            }
            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();
        }

        static Material Mat(string name, Color c, float smooth = 0.2f)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            Directory.CreateDirectory(MatDir);
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        public static void EnsureScene()
        {
            var pitch = Mat("Mat_Pitch", Color.white, 0.1f);
            var ball = Mat("Mat_Ball", new Color(0.95f, 0.95f, 0.95f), 0.5f);
            var home = Mat("Mat_Home", new Color(0.17f, 0.84f, 0.48f));      // Hadaf green (Art Bible §3)
            var away = Mat("Mat_Away", new Color(1.0f, 0.70f, 0.25f));       // Signal amber
            var frame = Mat("Mat_Frame", new Color(0.97f, 0.97f, 0.97f), 0.6f);
            AssetDatabase.SaveAssets();
            if (File.Exists(ScenePath)) return;

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.42f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.22f, 0.2f);

            var camGo = new GameObject("BroadcastCamera");
            camGo.AddComponent<Camera>().backgroundColor = new Color(0.06f, 0.11f, 0.18f);
            var bc = camGo.AddComponent<BroadcastCamera>();

            var match = new GameObject("Match");
            var view = match.AddComponent<MatchView>();
            view.PitchMaterial = pitch; view.BallMaterial = ball; view.HomeMaterial = home; view.AwayMaterial = away; view.FrameMaterial = frame;
            var harness = match.AddComponent<BenchmarkHarness>();
            harness.View = view; harness.BroadcastCamera = bc;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        static void CopyData()
        {
            string src = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data"));
            string dst = Path.Combine(Application.dataPath, "StreamingAssets", "data");
            if (Directory.Exists(dst)) Directory.Delete(dst, true);
            foreach (var sub in new[] { "config", "loc" })
            {
                string s = Path.Combine(src, sub);
                if (!Directory.Exists(s)) continue;
                Directory.CreateDirectory(Path.Combine(dst, sub));
                foreach (var f in Directory.GetFiles(s, "*.json")) File.Copy(f, Path.Combine(dst, sub, Path.GetFileName(f)));
            }
            AssetDatabase.Refresh();
        }

        static void ApplyPlayerSettings()
        {
            PlayerSettings.productName = "Hadaf";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.runInBackground = true;      // benchmarks must not pause when the window loses focus
        }
    }
}
