using System.IO;
using Hadaf.Sim.Data;
using Hadaf.Sim.Match;
using NUnit.Framework;
using UnityEngine;

namespace Hadaf.Tests
{
    /// Integration: the engine-free simulation package compiles and runs inside Unity (Mono)
    /// and reads the same data files. Determinism is per runtime (ADR-003): Mono has its own
    /// golden hash, and two runs under Mono must be bit-identical.
    public class SimulationInEditorTests
    {
        static string Repo => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        static string Cfg(string f) => File.ReadAllText(Path.Combine(Repo, "data", "config", f));
        static SimConfig Load() => SimConfig.FromJson(Cfg("rules.json"), Cfg("ball.json"), Cfg("surfaces.json"), Cfg("clocks.json"));

        [Test] public void GoldenHashMatchesMonoValue()
        {
            var cfg = Load();
            ulong h = ScriptedBot.Replay(cfg, 2026, ScriptedBot.Record(cfg, 2026, 9, 3600));
            string golden = File.ReadAllText(Path.Combine(Repo, "data", "tests", "golden-hash-mono.txt")).Trim();
            Debug.Log($"[Hadaf] golden hash (Unity Mono): {h:x16}, file: {golden}");
            Assert.AreEqual(golden, h.ToString("x16"));
        }

        [Test] public void DeterministicWithinMono()
        {
            var cfg = Load();
            var input = ScriptedBot.Record(cfg, 77, 3, 7200);
            Assert.AreEqual(ScriptedBot.Replay(cfg, 77, input), ScriptedBot.Replay(cfg, 77, input));
        }

        [Test] public void AllModulesCompile()
        {
            Assert.IsTrue(Hadaf.Locomotion.ModuleInfo.IsSimulationLayer);
            Assert.IsTrue(Hadaf.AI.ModuleInfo.IsSimulationLayer);
            Assert.IsTrue(Hadaf.Career.ModuleInfo.IsSimulationLayer);
            Assert.IsTrue(Hadaf.Persistence.ModuleInfo.IsSimulationLayer);
            Assert.IsFalse(Hadaf.Platform.ModuleInfo.IsSimulationLayer);
            Assert.IsFalse(Hadaf.InputBridge.ModuleInfo.IsSimulationLayer);
            Assert.IsFalse(Hadaf.Animation.ModuleInfo.IsSimulationLayer);
            Assert.IsFalse(Hadaf.CameraRig.ModuleInfo.IsSimulationLayer);
            Assert.IsFalse(Hadaf.Presentation.ModuleInfo.IsSimulationLayer);
            Assert.IsFalse(Hadaf.Audio.ModuleInfo.IsSimulationLayer);
            Assert.IsFalse(Hadaf.UI.ModuleInfo.IsSimulationLayer);
            Assert.IsFalse(Hadaf.Modes.ModuleInfo.IsSimulationLayer);
            Assert.IsFalse(Hadaf.DebugTools.ModuleInfo.IsSimulationLayer);
        }
    }
}
