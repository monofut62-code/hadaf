namespace Hadaf.InputBridge
{
    /// Input: reads devices, quantises into PlayerCommand frames, records the input stream.
    /// Layer: presentation (reads simulation state and events only).
    public static class ModuleInfo
    {
        public const string Name = "Hadaf.InputBridge";
        public const bool IsSimulationLayer = false;
    }
}
