using System;

namespace Hadaf.Persistence
{
    /// A kind of saved document and how its older versions are brought up to date.
    public sealed class SaveFormat
    {
        public readonly string Name; public readonly int Version;
        readonly Func<string, string>[] _steps;

        /// steps[0] turns a version 1 body into version 2, steps[1] 2 into 3, and so on; the version follows from them.
        public SaveFormat(string name, params Func<string, string>[] steps) { Name = name; _steps = steps; Version = steps.Length + 1; }

        public void Save(string path, string body) => SaveFile.Write(path, Name, Version, body);

        /// The body in this version's form. Like SaveFile.Read it never throws: Body is null and Error says why.
        public SaveData Load(string path)
        {
            var d = SaveFile.Read(path, Name);
            if (d.Body == null) return d;
            if (d.Version < 1 || d.Version > Version) { d.Error = $"version {d.Version} is not one this game knows"; d.Body = null; return d; }
            try { for (int v = d.Version; v < Version; v++) { d.Body = _steps[v - 1](d.Body); d.Version = v + 1; } }
            catch (Exception e) { d.Error = $"version {d.Version} could not be brought up to date: {e.Message}"; d.Body = null; }
            return d;
        }
    }
}
