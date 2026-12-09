using System;
using System.IO;
using Hadaf.Sim.Data;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    static class TestUtil
    {
        static string _root;
        public static string RepoRoot
        {
            get
            {
                if (_root != null) return _root;
                var d = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "data", "config"))) d = d.Parent;
                _root = d?.FullName ?? throw new DirectoryNotFoundException("data/config not found above test directory");
                return _root;
            }
        }

        public static string ReadConfig(string name) => File.ReadAllText(Path.Combine(RepoRoot, "data", "config", name));

        public static SimConfig LoadConfig() => SimConfig.FromJson(
            ReadConfig("rules.json"), ReadConfig("ball.json"), ReadConfig("surfaces.json"), ReadConfig("clocks.json"));

        public static Vec3 Launch(float speed, float elevationDeg, float yawDeg = 0f)
        {
            double e = elevationDeg * Math.PI / 180.0, y = yawDeg * Math.PI / 180.0;
            return new Vec3((float)(Math.Cos(e) * Math.Cos(y)), (float)Math.Sin(e), (float)(Math.Cos(e) * Math.Sin(y))) * speed;
        }
    }
}
