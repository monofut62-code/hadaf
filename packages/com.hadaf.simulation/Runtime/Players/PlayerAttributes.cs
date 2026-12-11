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
                foreach (var p in list)
                {
                    var a = JsonRead.Obj(p, "attr");
                    byte B(string k) { int v = JsonRead.I(a, k); if (v < 0 || v > 99) throw new FormatException($"{k}={v} outside 0..99"); return (byte)v; }
                    t.Players[i++] = new PlayerInfo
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
            }
            if (t.Players[0].Role != Role.GK || t.Players[11].Role != Role.GK) throw new FormatException("first player of each team must be the GK");
            return t;
        }

        public TeamSide SideOf(int index) => index < 11 ? TeamSide.Home : TeamSide.Away;
    }
}
