using System.IO;
using Hadaf.Sim.Data;
using Hadaf.Sim.Match;
using NUnit.Framework;
using UnityEngine;

namespace Hadaf.Tests
{
    public class TraceDumpUnity
    {
        [Test, Explicit("diagnostic")] public void WriteMonoTrace()
        {
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string C(string f) => File.ReadAllText(Path.Combine(repo, "data", "config", f));
            var cfg = SimConfig.FromJson(C("rules.json"), C("ball.json"), C("surfaces.json"), C("clocks.json"));
            File.WriteAllText(Path.Combine(repo, "captures", "tests", "trace-mono.txt"), DeterminismTrace.Run(cfg, 600));
        }
    }
}
