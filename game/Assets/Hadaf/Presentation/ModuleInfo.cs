namespace Hadaf.Presentation
{
    /// Scene binding of sim state, pitch, stadium, crowds, replays from the input stream.
    /// Layer: presentation (reads simulation state and events only).
    public static class ModuleInfo
    {
        public const string Name = "Hadaf.Presentation";
        public const bool IsSimulationLayer = false;
    }
}
