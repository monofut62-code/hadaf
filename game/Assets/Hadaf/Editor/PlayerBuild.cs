using System;
using System.IO;
using System.Linq;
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

        public const string MatchScenePath = "Assets/Hadaf/Scenes/Match.unity";

        /// The playable graybox match (M2 P8), Windows x64 Mono, to game/Builds/Match/Hadaf.exe:
        ///   -executeMethod Hadaf.EditorTools.PlayerBuild.BuildMatch
        public static void BuildMatch()
        {
            int code = 1;
            try
            {
                EnsurePipeline();
                EnsureMatchScene();
                EnsureShellScene();
                CopyData();
                ApplyPlayerSettings();
                string exe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Match", "Hadaf.exe"));
                var s = BuildPipeline.BuildPlayer(new[] { ShellScenePath, MatchScenePath }, exe, BuildTarget.StandaloneWindows64, BuildOptions.None).summary;
                Debug.Log($"HADAF_BUILD result={s.result} errors={s.totalErrors} size_mb={s.totalSize / 1048576.0:0.0} time_s={s.totalTime.TotalSeconds:0} path={exe}");
                code = s.result == BuildResult.Succeeded ? 0 : 2;
            }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        static readonly Color MarkerColour = new Color(0.30f, 0.72f, 1.0f);   // controlled-player ring: blue, distinct from both kits and the ball

        public static void EnsureMatchScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MatchScenePath));
            EnsurePanelSettings();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var pitch = Mat("Mat_Pitch", Color.white, 0.1f);
            pitch.EnableKeyword("_DETAIL_MULX2"); EditorUtility.SetDirty(pitch);   // M4: grass detail map (set at runtime)
            var ball = Mat("Mat_Ball", new Color(0.95f, 0.95f, 0.95f), 0.5f);
            var home = Mat("Mat_Home", new Color(0.17f, 0.84f, 0.48f));
            var away = Mat("Mat_Away", new Color(1.0f, 0.70f, 0.25f));
            var frame = Mat("Mat_Frame", new Color(0.97f, 0.97f, 0.97f), 0.6f);
            var marker = UnlitMat("Mat_Marker", MarkerColour);
            marker.SetColor("_BaseColor", MarkerColour);   // kept in step with this code even when the asset exists
            AssetDatabase.SaveAssets();
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.42f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.22f, 0.2f);

            var camGo = new GameObject("BroadcastCamera");
            camGo.AddComponent<Camera>().backgroundColor = new Color(0.06f, 0.11f, 0.18f);
            camGo.AddComponent<LookSettings>();   // M4: -lighting / -quality presets (no change without the flags)
            var bc = camGo.AddComponent<BroadcastCamera>();

            var match = new GameObject("Match");
            var view = match.AddComponent<MatchView>();
            view.PitchMaterial = pitch; view.BallMaterial = ball; view.HomeMaterial = home; view.AwayMaterial = away; view.FrameMaterial = frame;
            view.CrowdMaterial = CrowdMat();   // M4 crowd: alpha-tested Lit (the variant ships because the scene uses it)
            view.MarkerMaterial = marker;

            var hudGo = new GameObject("MatchHud");
            var doc = hudGo.AddComponent<UnityEngine.UIElements.UIDocument>();
            var so = new SerializedObject(doc);
            so.FindProperty("m_PanelSettings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(PanelSettingsPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            var hud = hudGo.AddComponent<Hadaf.UI.MatchHud>();
            hud.Font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Regular.ttf");

            var director = match.AddComponent<Hadaf.Modes.MatchDirector>();
            director.View = view; director.BroadcastCamera = bc; director.Hud = hud;
            match.AddComponent<Hadaf.Modes.FunctionalTest>().Director = director;
            match.AddComponent<Hadaf.Modes.PadFunctionalTest>().Director = director;
            // AI debug overlays (M3, AI Architecture §7): off by default, F4/F5/F6 or -aioverlays.
            var ai = new GameObject("AiOverlay").AddComponent<AiOverlay>();
            ai.View = view;
            ai.HeatMaterial = TransparentUnlitMat("Mat_AiHeat");
            ai.HomeSlotMaterial = UnlitMat("Mat_AiSlotHome", new Color(0.55f, 1.0f, 0.75f));
            ai.AwaySlotMaterial = UnlitMat("Mat_AiSlotAway", new Color(1.0f, 0.86f, 0.55f));
            if (!hud.Font || !view.MarkerMaterial || !ai.HeatMaterial) throw new Exception("Match scene: HUD font, marker or overlay material missing");

            EditorSceneManager.SaveScene(scene, MatchScenePath);
            AssetDatabase.SaveAssets();
            if (File.ReadAllText(MatchScenePath).Contains("m_PanelSettings: {fileID: 0}"))
                throw new Exception("Match scene saved without PanelSettings");
        }

        public const string ShellScenePath = "Assets/Hadaf/Scenes/Shell.unity";

        /// The menu scene (M5 P2), first in the match player: a camera and the GameFlow object with its UI document.
        static void EnsureShellScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hadaf.UI.UiPalette.Standard.Bg; cam.cullingMask = 0;
            var go = new GameObject("GameFlow");
            var doc = go.AddComponent<UnityEngine.UIElements.UIDocument>();
            var so = new SerializedObject(doc);
            so.FindProperty("m_PanelSettings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(PanelSettingsPath);
            so.FindProperty("m_SortingOrder").floatValue = 10f;       // over the match HUD, which shares the panel settings
            so.ApplyModifiedPropertiesWithoutUndo();
            var menu = go.AddComponent<Hadaf.Modes.MenuHost>();
            menu.Regular = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Regular.ttf");
            menu.Bold = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Bold.ttf");
            go.AddComponent<Hadaf.Modes.GameFlow>().Menu = menu;
            go.AddComponent<Hadaf.Modes.ShellTest>();
            if (!menu.Regular || !menu.Bold) throw new Exception("Shell scene: font missing");
            EditorSceneManager.SaveScene(scene, ShellScenePath);
            AssetDatabase.SaveAssets();
            if (File.ReadAllText(ShellScenePath).Contains("m_PanelSettings: {fileID: 0}")) throw new Exception("Shell scene saved without PanelSettings");
        }

        const string SettingsDir = "Assets/Hadaf/Settings";

        /// URP must be the active pipeline, or every URP material renders magenta (found in the
        /// first benchmark capture, 2026-12-11). Creates and assigns the asset if it is missing.
        public static void EnsurePipeline()
        {
            StreetBuild.Unpark();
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
            var rdata = urp.rendererDataList.Length > 0 ? urp.rendererDataList[0] as UniversalRendererData : null;
            if (rdata && !rdata.postProcessData)   // M4: post-processing for the quality presets (URP's default data)
            {
                rdata.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                EditorUtility.SetDirty(rdata);
            }
            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();
        }

        public const string LocScenePath = "Assets/Hadaf/Scenes/LocalisationTest.unity";

        /// Player that writes the three localisation screenshots (Localisation Guide §7):
        ///   -executeMethod Hadaf.EditorTools.PlayerBuild.BuildLocalisationShots
        public static void BuildLocalisationShots()
        {
            int code = 1;
            try
            {
                EnsurePipeline();
                EnsureLocScene();
                CopyData();
                ApplyPlayerSettings();
                string exe = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "LocShots", "Hadaf-Loc.exe"));
                var s = BuildPipeline.BuildPlayer(new[] { LocScenePath }, exe, BuildTarget.StandaloneWindows64, BuildOptions.None).summary;
                Debug.Log($"HADAF_BUILD result={s.result} errors={s.totalErrors} size_mb={s.totalSize / 1048576.0:0.0} time_s={s.totalTime.TotalSeconds:0} path={exe}");
                code = s.result == BuildResult.Succeeded ? 0 : 2;
            }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        internal const string PanelSettingsPath = "Assets/Hadaf/UI/Hadaf_PanelSettings.asset";

        static void EnsureLocScene()
        {
            const string psPath = PanelSettingsPath;
            EnsurePanelSettings();
            var ps = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(psPath);
            // Generated scene: rebuilt every time so it always matches this code.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // NewScene unloads unreferenced assets, which destroys the instance loaded above: reload it.
            ps = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(psPath);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var go = new GameObject("LocalisationTestScreen");
            var doc = go.AddComponent<UnityEngine.UIElements.UIDocument>();
            // Found 2026-12-11: the scene stored fileID 0 and the player drew no UI; the guard below catches it.
            var so = new SerializedObject(doc);
            so.FindProperty("m_PanelSettings").objectReferenceValue = ps;
            so.ApplyModifiedPropertiesWithoutUndo();
            var loc = go.AddComponent<Hadaf.UI.LocalisationTestScreen>();
            loc.Font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Regular.ttf");
            loc.Bold = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Bold.ttf");
            EditorSceneManager.SaveScene(scene, LocScenePath);
            AssetDatabase.SaveAssets();
            if (File.ReadAllText(LocScenePath).Contains("m_PanelSettings: {fileID: 0}"))
                throw new Exception("LocalisationTest scene saved without PanelSettings");
        }

        internal static void EnsurePanelSettings()
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(PanelSettingsPath)) return;
            var ps = ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
            ps.scaleMode = UnityEngine.UIElements.PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = UnityEngine.UIElements.PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 1f;                                            // scale with height (UI/UX §1)
            ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>("Assets/Hadaf/UI/Theme/UnityDefaultRuntimeTheme.tss");
            AssetDatabase.CreateAsset(ps, PanelSettingsPath);
        }

        internal static Material UnlitMat(string name, Color c)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            Directory.CreateDirectory(MatDir);
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", c);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// URP Unlit, transparent (alpha blended, no depth write, both faces): for debug heat maps.
        internal static Material TransparentUnlitMat(string name)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                Directory.CreateDirectory(MatDir);
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_Cull", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// URP Lit with alpha clipping, for the crowd's cut-out figures. Kept in step with this code every build.
        internal static Material CrowdMat()
        {
            var m = Mat("Mat_Crowd", Color.white, 0.1f);
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Smoothness", 0.1f); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
            return m;
        }

        internal static Material Mat(string name, Color c, float smooth = 0.2f)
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
            // Generated scene: rebuilt every time so it always matches this code. Assets are loaded
            // after NewScene, which unloads unreferenced assets (see EnsureLocScene).
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var pitch = Mat("Mat_Pitch", Color.white, 0.1f);
            pitch.EnableKeyword("_DETAIL_MULX2"); EditorUtility.SetDirty(pitch);   // M4: grass detail map (set at runtime)
            var ball = Mat("Mat_Ball", new Color(0.95f, 0.95f, 0.95f), 0.5f);
            var home = Mat("Mat_Home", new Color(0.17f, 0.84f, 0.48f));      // Hadaf green (Art Bible §3)
            var away = Mat("Mat_Away", new Color(1.0f, 0.70f, 0.25f));       // Signal amber
            var frame = Mat("Mat_Frame", new Color(0.97f, 0.97f, 0.97f), 0.6f);
            var debugLine = UnlitMat("Mat_DebugLine", new Color(1.0f, 0.85f, 0.2f));
            AssetDatabase.SaveAssets();
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.42f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.22f, 0.2f);

            var camGo = new GameObject("BroadcastCamera");
            camGo.AddComponent<Camera>().backgroundColor = new Color(0.06f, 0.11f, 0.18f);
            camGo.AddComponent<LookSettings>();   // M4: -lighting / -quality presets (no change without the flags)
            var bc = camGo.AddComponent<BroadcastCamera>();

            var match = new GameObject("Match");
            var view = match.AddComponent<MatchView>();
            view.PitchMaterial = pitch; view.BallMaterial = ball; view.HomeMaterial = home; view.AwayMaterial = away; view.FrameMaterial = frame;
            view.CrowdMaterial = CrowdMat();   // M4 crowd: alpha-tested Lit (the variant ships because the scene uses it)
            var harness = match.AddComponent<BenchmarkHarness>();
            harness.View = view; harness.BroadcastCamera = bc;

            EnsurePanelSettings();
            var overlay = new GameObject("DebugOverlay").AddComponent<Hadaf.DebugTools.DebugOverlay>();
            overlay.Harness = harness; overlay.View = view; overlay.LineMaterial = debugLine;
            overlay.PanelSettings = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(PanelSettingsPath);
            overlay.Font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Hadaf/UI/Fonts/IBMPlexSansArabic-Regular.ttf");
            if (!overlay.PanelSettings || !overlay.LineMaterial || !overlay.Font)
                throw new Exception("Benchmark scene: debug overlay is missing PanelSettings, line material or font");

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        internal static void CopyData()
        {
            string src = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data"));
            string dst = Path.Combine(Application.dataPath, "StreamingAssets", "data");
            if (Directory.Exists(dst)) Directory.Delete(dst, true);
            foreach (var sub in new[] { "config", "loc", "teams", "credits" })
            {
                string s = Path.Combine(src, sub);
                if (!Directory.Exists(s)) continue;
                Directory.CreateDirectory(Path.Combine(dst, sub));
                foreach (var f in Directory.GetFiles(s, "*.json")) File.Copy(f, Path.Combine(dst, sub, Path.GetFileName(f)));
            }
            CopyNotices(src);
            AssetDatabase.Refresh();
        }

        /// The licence texts that must travel with the game: ours to keep (data/credits/licences) and those of the packages in the build.
        static void CopyNotices(string data)
        {
            string dst = Path.Combine(Application.dataPath, "StreamingAssets", "notices");
            if (Directory.Exists(dst)) Directory.Delete(dst, true);
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(Path.Combine(data, "credits", "licences"), "*.txt")) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)));
            foreach (var name in new[] { "com.unity.render-pipelines.core", "com.unity.render-pipelines.universal", "com.unity.nuget.newtonsoft-json" })
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForPackageName(name) ?? throw new Exception("package not found: " + name);
                var found = Directory.GetFiles(package.resolvedPath, "*.md").Where(f => Path.GetFileName(f).StartsWith("third", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (found.Length != 1) throw new Exception("no third-party notices in " + name);
                File.Copy(found[0], Path.Combine(dst, name + ".txt"));
            }
        }

        internal static void ApplyPlayerSettings()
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
