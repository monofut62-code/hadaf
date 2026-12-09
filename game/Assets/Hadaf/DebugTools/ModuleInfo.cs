namespace Hadaf.DebugTools
{
    /// Overlays: frame-time graph, ball prediction, event log, AI scores, pitch control, contact error.
    /// Layer: presentation (reads simulation state and events only).
    public static class ModuleInfo
    {
        public const string Name = "Hadaf.DebugTools";
        public const bool IsSimulationLayer = false;
    }
}
