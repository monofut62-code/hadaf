namespace Hadaf.Locomotion
{
    /// Attribute-driven root motion: speed, acceleration, turn-rate-at-speed, balance. Drives the simulated root; animation follows it.
    /// Layer: simulation (deterministic, no UnityEngine).
    public static class ModuleInfo
    {
        public const string Name = "Hadaf.Locomotion";
        public const bool IsSimulationLayer = true;
    }
}
