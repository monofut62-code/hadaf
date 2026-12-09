namespace Hadaf.Persistence
{
    /// Versioned save format, autosave, corruption protection; replay (input stream) files.
    /// Layer: simulation (deterministic, no UnityEngine).
    public static class ModuleInfo
    {
        public const string Name = "Hadaf.Persistence";
        public const bool IsSimulationLayer = true;
    }
}
