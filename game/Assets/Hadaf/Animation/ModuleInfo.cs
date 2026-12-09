namespace Hadaf.Animation
{
    /// Visual pose evaluation (blend/motion matching, IK). Reads sim state and action contact data; never writes back.
    /// Layer: presentation (reads simulation state and events only).
    public static class ModuleInfo
    {
        public const string Name = "Hadaf.Animation";
        public const bool IsSimulationLayer = false;
    }
}
