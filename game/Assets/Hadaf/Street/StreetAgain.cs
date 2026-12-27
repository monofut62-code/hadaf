using System.Globalization;
using System.IO;
using Hadaf.Sim.Street;
using UnityEngine;

namespace Hadaf.Street
{
    /// -again FILE: a kept match (last-match.haiba) played again by the game itself. The .NET tests may round differently from the game,
    /// and a match that is one bit off is soon another match: compare this file with theirs before believing what a replay shows.
    public static class StreetAgain
    {
        public static void Run(string file)
        {
            using var r = new BinaryReader(File.OpenRead(file)); ulong seed = r.ReadUInt64(); int level = r.ReadInt32(); var t = new StreetTuning { MatchSeconds = r.ReadInt32(), StartHaiba = r.ReadSingle() }; t.ShotChargeTicks = (int)Hadaf.Platform.CommandLine.Current.Get("charge", t.ShotChargeTicks);
            StreetRivals.Tune(t, level); var m = new StreetMatch(seed, t, true); StreetRivals.Dress(m, level);
            using var w = new StreamWriter(file + ".csv"); w.WriteLine("tick,phase,owner,man,x,z,bx,bz,sx,sz,held,us,them"); int n = 0; string F(float f) => f.ToString("R", CultureInfo.InvariantCulture);
            while (r.BaseStream.Position + 6 <= r.BaseStream.Length)
            {
                sbyte x = r.ReadSByte(), z = r.ReadSByte(); var i = new StreetInput { MoveX = x, MoveZ = z, Held = (StreetButtons)r.ReadInt32() }; m.Step(i, default); var p = m.Players[m.Controlled[0]].Pos;
                w.WriteLine($"{n++},{m.Phase},{m.Owner},{m.Controlled[0]},{F(p.X)},{F(p.Z)},{F(m.Ball.Pos.X)},{F(m.Ball.Pos.Z)},{x},{z},{(int)i.Held},{m.Score[0]},{m.Score[1]}");
            }
            Debug.Log($"HADAF_AGAIN {n} ticks, {m.Score[0]}-{m.Score[1]}, {m.Phase}");
        }
    }
}
