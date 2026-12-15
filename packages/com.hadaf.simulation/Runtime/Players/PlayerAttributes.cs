using System;
using System.Collections.Generic;
using Hadaf.Sim.Data;
using Hadaf.Sim.Events;

namespace Hadaf.Sim.Players
{
    public enum Role : byte { GK, DF, MF, FW }

    /// The M2 subset of the 0–99 attributes (Master Prompt §7C). Attributes never decide outcomes
    /// directly; they set parameters (GDD §6 lists every mapping, its formula and its test).
    public struct PlayerAttributes
    {
        public byte Acceleration, SprintSpeed, Agility, Balance, BallControl,
                    ShortPassing, LongPassing, Finishing, ShotPower, StandingTackle, SlidingTackle;

        public static PlayerAttributes Uniform(byte v) => new PlayerAttributes
        {
            Acceleration = v, SprintSpeed = v, Agility = v, Balance = v, BallControl = v, ShortPassing = v,
            LongPassing = v, Finishing = v, ShotPower = v, StandingTackle = v, SlidingTackle = v,
        };

        /// Attribute as 0..1.
        public static float N(byte a) => Math.Min(a, (byte)99) / 99f;
    }

    public struct PlayerInfo
    {
        public int Number; public Role Role; public string NameKey; public PlayerAttributes Attr;
    }

    /// Both line-ups: index 0–10 Home, 11–21 Away (same order as MatchSimulation.Players).
    public sealed class MatchTeams
    {
        public readonly PlayerInfo[] Players = new PlayerInfo[22];
        public string HomeClubKey = "", AwayClubKey = "";

        /// Formation slots (both teams), attack-normalised: X from -1 (own goal line) to 0 (halfway line)
        /// as a fraction of half the pitch length, Z from -1 to 1 as a fraction of half the width. Index = shirt order.
        public Vec3[] Formation = (Vec3[])Default442.Clone();

        /// The away team's own slots (club matches, M5); null: both teams use Formation.
        public Vec3[] AwayFormation;
        /// The slot of player 0-21.
        public Vec3 Slot(int player) => (player >= 11 && AwayFormation != null ? AwayFormation : Formation)[player % 11];

        public static readonly Vec3[] Default442 =
        {
            new Vec3(-0.95f, 0f, 0f),
            new Vec3(-0.70f, 0f, -0.65f), new Vec3(-0.75f, 0f, -0.22f), new Vec3(-0.75f, 0f, 0.22f), new Vec3(-0.70f, 0f, 0.65f),
            new Vec3(-0.45f, 0f, -0.70f), new Vec3(-0.48f, 0f, -0.22f), new Vec3(-0.48f, 0f, 0.22f), new Vec3(-0.45f, 0f, 0.70f),
            new Vec3(-0.22f, 0f, -0.20f), new Vec3(-0.22f, 0f, 0.20f),
        };

        /// Kick-off position (Law 8): the slot, inside the team's own half and outside the centre circle.
        public Vec3 KickOffSlot(int player)
        {
            var f = Slot(player);
            return new Vec3(Math.Min(f.X, -0.2f), 0f, f.Z);
        }

        public static MatchTeams Uniform(byte v)
        {
            var t = new MatchTeams();
            for (int i = 0; i < 22; i++)
                t.Players[i] = new PlayerInfo { Number = i % 11 + 1, Role = i % 11 == 0 ? Role.GK : i % 11 < 5 ? Role.DF : i % 11 < 9 ? Role.MF : Role.FW, NameKey = "", Attr = PlayerAttributes.Uniform(v) };
            return t;
        }

        /// data/teams/*.json: { "home": { "club": key, "players": [ { "number", "role", "name", "attr": {...} } x11 ] }, "away": {...} }
        public static MatchTeams FromJson(string json)
        {
            var root = MiniJson.Parse(json);
            var t = new MatchTeams();
            int i = 0;
            foreach (var side in new[] { "home", "away" })
            {
                var team = JsonRead.Obj(root, side);
                if (side == "home") t.HomeClubKey = JsonRead.S(team, "club"); else t.AwayClubKey = JsonRead.S(team, "club");
                var list = (List<object>)JsonRead.Get(team, "players");
                if (list.Count != 11) throw new FormatException($"{side} must list 11 players, found {list.Count}");
                foreach (var p in list) t.Players[i++] = ReadPlayer(p);
            }
            if (t.Players[0].Role != Role.GK || t.Players[11].Role != Role.GK) throw new FormatException("first player of each team must be the GK");
            if (root is Dictionary<string, object> rd && rd.ContainsKey("formation"))
            {
                var slots = (List<object>)rd["formation"];
                if (slots.Count != 11) throw new FormatException($"formation must list 11 slots, found {slots.Count}");
                for (int k = 0; k < 11; k++)
                {
                    var xz = (List<object>)slots[k];
                    float x = (float)(double)xz[0], z = (float)(double)xz[1];
                    if (x < -1f || x > 0f || z < -1f || z > 1f) throw new FormatException($"formation slot {k} outside the own half");
                    t.Formation[k] = new Vec3(x, 0f, z);
                }
            }
            return t;
        }

        internal static PlayerInfo ReadPlayer(object p)
        {
            var a = JsonRead.Obj(p, "attr");
            byte B(string k) { int v = JsonRead.I(a, k); if (v < 0 || v > 99) throw new FormatException($"{k}={v} outside 0..99"); return (byte)v; }
            return new PlayerInfo
            {
                Number = JsonRead.I(p, "number"),
                Role = (Role)Enum.Parse(typeof(Role), JsonRead.S(p, "role")),
                NameKey = JsonRead.S(p, "name"),
                Attr = new PlayerAttributes
                {
                    Acceleration = B("acceleration"), SprintSpeed = B("sprintSpeed"), Agility = B("agility"), Balance = B("balance"),
                    BallControl = B("ballControl"), ShortPassing = B("shortPassing"), LongPassing = B("longPassing"),
                    Finishing = B("finishing"), ShotPower = B("shotPower"), StandingTackle = B("standingTackle"), SlidingTackle = B("slidingTackle"),
                },
            };
        }

        public TeamSide SideOf(int index) => index < 11 ? TeamSide.Home : TeamSide.Away;
    }
}
