using System.IO;
using Hadaf.Sim.Match;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    public class TraceDump
    {
        [Test, Explicit("diagnostic")] public void WriteCoreClrTrace() =>
            File.WriteAllText(Path.Combine(TestUtil.RepoRoot, "captures", "tests", "trace-coreclr.txt"), DeterminismTrace.Run(TestUtil.LoadConfig(), 600));
    }
}
