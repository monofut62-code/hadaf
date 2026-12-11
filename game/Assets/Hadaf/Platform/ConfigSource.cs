using System;
using System.Collections.Generic;
using System.IO;
using Hadaf.Sim.Data;
using UnityEngine;

namespace Hadaf.Platform
{
    /// Where data files live. In the editor: the repository's data/ folder (single source of truth).
    /// In a player: StreamingAssets/data, copied from the repository at build time.
    public static class ConfigSource
    {
        public static string DataRoot => Application.isEditor
            ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data"))
            : Path.Combine(Application.streamingAssetsPath, "data");

        public static string Read(string relative) => File.ReadAllText(Path.Combine(DataRoot, relative));

        public static SimConfig LoadSim() => SimConfig.FromJson(
            Read("config/rules.json"), Read("config/ball.json"), Read("config/surfaces.json"), Read("config/clocks.json"));
    }

    /// "-key value" and "-flag" command-line arguments.
    public sealed class CommandLine
    {
        readonly Dictionary<string, string> _args = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public CommandLine(string[] argv)
        {
            for (int i = 0; i < argv.Length; i++)
            {
                if (!argv[i].StartsWith("-")) continue;
                string k = argv[i].TrimStart('-');
                bool hasValue = i + 1 < argv.Length && !argv[i + 1].StartsWith("-");
                _args[k] = hasValue ? argv[++i] : "";
            }
        }

        public static CommandLine Current => new CommandLine(Environment.GetCommandLineArgs());
        public bool Has(string k) => _args.ContainsKey(k);
        public string Get(string k, string d) => _args.TryGetValue(k, out var v) && v.Length > 0 ? v : d;
        public float Get(string k, float d) => float.TryParse(Get(k, ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : d;
        public ulong Get(string k, ulong d) => ulong.TryParse(Get(k, ""), out var u) ? u : d;
    }
}
