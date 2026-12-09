namespace Hadaf.Platform
{
    /// Core/Platform: boot, clocks bridge (fixed sim ticks + render interpolation), config loading from StreamingAssets, paths.
    /// Layer: presentation (reads simulation state and events only).
    public static class ModuleInfo
    {
        public const string Name = "Hadaf.Platform";
        public const bool IsSimulationLayer = false;
    }
}
