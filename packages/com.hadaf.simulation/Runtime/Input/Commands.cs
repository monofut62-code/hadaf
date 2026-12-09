using System;

namespace Hadaf.Sim.Input
{
    [Flags]
    public enum ActionButtons : ushort
    {
        None = 0, Pass = 1, LobPass = 2, ThroughPass = 4, Shoot = 8, Sprint = 16,
        Tackle = 32, SlideTackle = 64, Switch = 128, Jockey = 256, Shield = 512,
    }

    /// One controller's intent for one gameplay tick. Quantised so a recorded stream
    /// replays bit-exactly (stick components in 1/127 steps, power in 1/255 steps).
    [Serializable]
    public struct PlayerCommand : IEquatable<PlayerCommand>
    {
        public byte Controller;          // 0..7 human slots, 255 = AI
        public sbyte MoveX, MoveZ;       // left stick, -127..127 in pitch space
        public ActionButtons Held;
        public byte Power;               // charge for pass/shot, 0..255

        public Vec3 Move => new Vec3(MoveX / 127f, 0f, MoveZ / 127f);

        public static PlayerCommand FromStick(byte controller, float x, float z, ActionButtons held = ActionButtons.None, float power = 0f)
        {
            sbyte Q(float v) => (sbyte)Math.Round(Math.Max(-1f, Math.Min(1f, v)) * 127f);
            return new PlayerCommand { Controller = controller, MoveX = Q(x), MoveZ = Q(z), Held = held,
                Power = (byte)Math.Round(Math.Max(0f, Math.Min(1f, power)) * 255f) };
        }

        public bool Equals(PlayerCommand o) => Controller == o.Controller && MoveX == o.MoveX && MoveZ == o.MoveZ && Held == o.Held && Power == o.Power;
        public override bool Equals(object obj) => obj is PlayerCommand c && Equals(c);
        public override int GetHashCode() => HashCode.Combine(Controller, MoveX, MoveZ, Held, Power);
    }

    /// All commands for one tick. The input stream (tick-ordered list of frames + seed + config hash)
    /// is the complete record of a match: replays, bug reports and regression tests replay it.
    [Serializable]
    public sealed class InputFrame
    {
        public int Tick;
        public PlayerCommand[] Commands = Array.Empty<PlayerCommand>();
    }
}
