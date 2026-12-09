using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

/// Batch-mode setup for the Unity spike (runs after URP is installed):
///   Unity -batchmode -projectPath spikes/unity -executeMethod SpikeSetup.Build -quit -logFile -
public static class SpikeSetup
{
    class LegacyAnim : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.Legacy;
            mi.globalScale = 1f;
        }
    }

    static Material Mat(string name, string shader, Color c, bool instancing = false)
    {
        var m = new Material(Shader.Find(shader)) { enableInstancing = instancing };
        m.SetColor("_BaseColor", c);
        AssetDatabase.CreateAsset(m, $"Assets/Resources/{name}.mat");
        return m;
    }

    public static void Build()
    {
        // 1. URP asset
        var rd = ScriptableObject.CreateInstance<UniversalRendererData>();
        AssetDatabase.CreateAsset(rd, "Assets/Settings/SpikeRenderer.asset");
        var urp = UniversalRenderPipelineAsset.Create(rd);
        urp.shadowDistance = 120f;
        AssetDatabase.CreateAsset(urp, "Assets/Settings/SpikeURP.asset");
        GraphicsSettings.defaultRenderPipeline = urp;
        for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; }

        // 2. Materials (in Resources so the build keeps their shaders)
        Mat("Mat_Pitch", "Universal Render Pipeline/Lit", Color.white).SetFloat("_Smoothness", 0.05f);
        Mat("Mat_Ball", "Universal Render Pipeline/Lit", new Color(0.95f, 0.95f, 0.92f));
        Mat("Mat_Stand", "Universal Render Pipeline/Lit", new Color(0.32f, 0.33f, 0.36f));
        Mat("Mat_TeamA", "Universal Render Pipeline/Lit", new Color(0.85f, 0.35f, 0.1f));
        Mat("Mat_TeamB", "Universal Render Pipeline/Lit", new Color(0.15f, 0.35f, 0.8f));
        var crowd = new[] { new Color(0.9f, 0.5f, 0.5f), new Color(0.5f, 0.7f, 0.9f), new Color(0.9f, 0.85f, 0.5f), new Color(0.6f, 0.9f, 0.6f) };
        for (int i = 0; i < 4; i++) { var m = Mat("Mat_Crowd" + i, "Universal Render Pipeline/Unlit", crowd[i], true); m.SetFloat("_Cull", 0f); }

        // 3. UI Toolkit panel settings with the default runtime theme
        var ps = ScriptableObject.CreateInstance<PanelSettings>();
        ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        ps.referenceResolution = new Vector2Int(1920, 1080);
        var theme = AssetDatabase.FindAssets("t:ThemeStyleSheet").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
        if (theme != null) ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(theme);
        Debug.Log("SPIKE theme: " + (theme ?? "none"));
        AssetDatabase.CreateAsset(ps, "Assets/Resources/SpikePanelSettings.asset");

        // 4. Scenes
        var s1 = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Spike").AddComponent<Spike.SpikeMain>();
        EditorSceneManager.SaveScene(s1, "Assets/Main.unity");
        var s2 = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Cam").AddComponent<Camera>();
        new GameObject("Menu").AddComponent<Spike.SpikeMenu>();
        EditorSceneManager.SaveScene(s2, "Assets/Menu.unity");
        AssetDatabase.SaveAssets();

        BuildPlayers();
    }

    /// Rebuild only (after code changes): -executeMethod SpikeSetup.BuildPlayers
    public static void BuildPlayers()
    {
        // 5. Player settings and builds (Mono backend, Windows x64)
        PlayerSettings.enableFrameTimingStats = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.usePlayerLog = true;
        PlayerSettings.runInBackground = true; // benchmarks must not pause when the window loses focus
        BuildMain("Assets/Main.unity", "Builds/Main/SpikeMain.exe");
        BuildMain("Assets/Menu.unity", "Builds/Menu/SpikeMenu.exe");
    }

    static void BuildMain(string scene, string path)
    {
        var r = BuildPipeline.BuildPlayer(new[] { scene }, path, BuildTarget.StandaloneWindows64, BuildOptions.None);
        Debug.Log($"SPIKE build {path}: {r.summary.result} size={r.summary.totalSize / 1048576} MB time={r.summary.totalTime}");
    }
}
