using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// Enforces the TDD dependency rules on the Unity assembly definitions:
    /// simulation-layer assemblies have noEngineReferences = true and reference only other
    /// simulation-layer assemblies; nothing in the simulation layer references presentation.
    public class ArchitectureTests
    {
        static readonly HashSet<string> SimLayer = new HashSet<string>
            { "Hadaf.Simulation", "Hadaf.Locomotion", "Hadaf.AI", "Hadaf.Career", "Hadaf.Persistence" };

        static IEnumerable<(string file, JsonElement json)> Asmdefs()
        {
            foreach (var dir in new[] { Path.Combine(TestUtil.RepoRoot, "packages"), Path.Combine(TestUtil.RepoRoot, "game", "Assets", "Hadaf") })
                foreach (var f in Directory.GetFiles(dir, "*.asmdef", SearchOption.AllDirectories))
                    yield return (f, JsonDocument.Parse(File.ReadAllText(f)).RootElement);
        }

        [Test] public void SimulationLayerHasNoEngineAndNoPresentationReferences()
        {
            int checkedCount = 0;
            foreach (var (file, json) in Asmdefs())
            {
                string name = json.GetProperty("name").GetString();
                if (!SimLayer.Contains(name)) continue;
                checkedCount++;
                Assert.IsTrue(json.TryGetProperty("noEngineReferences", out var ne) && ne.GetBoolean(), $"{name} must set noEngineReferences");
                var refs = json.GetProperty("references").EnumerateArray().Select(r => r.GetString()).ToList();
                var bad = refs.Where(r => !SimLayer.Contains(r)).ToList();
                Assert.IsEmpty(bad, $"{name} references non-simulation assemblies: {string.Join(", ", bad)}");
            }
            Assert.AreEqual(SimLayer.Count, checkedCount, "every simulation-layer assembly exists");
        }

        [Test] public void EveryMinimumModuleExists()
        {
            var names = Asmdefs().Select(a => a.json.GetProperty("name").GetString()).ToHashSet();
            foreach (var m in new[] { "Hadaf.Simulation", "Hadaf.Platform", "Hadaf.InputBridge", "Hadaf.Locomotion", "Hadaf.Animation",
                                      "Hadaf.AI", "Hadaf.CameraRig", "Hadaf.Presentation", "Hadaf.Audio", "Hadaf.UI", "Hadaf.Modes",
                                      "Hadaf.Career", "Hadaf.Persistence", "Hadaf.DebugTools", "Hadaf.Tests.EditMode" })
                Assert.IsTrue(names.Contains(m), $"missing module {m}");
        }
    }
}
