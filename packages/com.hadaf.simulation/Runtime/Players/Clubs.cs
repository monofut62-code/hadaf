using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hadaf.Sim.AI;
using Hadaf.Sim.Data;

namespace Hadaf.Sim.Players
{
    public readonly struct KitColour : IEquatable<KitColour>
    {
        public readonly byte R, G, B;
        public KitColour(byte r, byte g, byte b) { R = r; G = g; B = b; }
        public static KitColour Parse(string hex)
        {
            if (hex.Length != 6) throw new FormatException($"colour '{hex}' is not RRGGBB");
            int v = int.Parse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            return new KitColour((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        }
        public bool Equals(KitColour o) => R == o.R && G == o.G && B == o.B;
        public override bool Equals(object o) => o is KitColour c && Equals(c);
        public override int GetHashCode() => R << 16 | G << 8 | B;
    }

    public enum KitPattern : byte { Plain, Stripes, Hoops, Halves, Sash, Band }

    /// One kit. Second is the pattern's other colour; Trim is the collar, cuffs, side panels and sock band.
    public sealed class ClubKit
    {
        public KitPattern Pattern; public KitColour Shirt, Second, Trim, Shorts, Socks;

        public static ClubKit Plain(string shirt, string trim) => new ClubKit
        { Shirt = KitColour.Parse(shirt), Second = KitColour.Parse(trim), Trim = KitColour.Parse(trim), Shorts = KitColour.Parse(trim), Socks = KitColour.Parse(shirt) };

        /// The colours the shirt reads as from the stands: both when the pattern shares it about equally.
        public IEnumerable<KitColour> MainColours()
        {
            yield return Shirt;
            if (Pattern == KitPattern.Stripes || Pattern == KitPattern.Hoops || Pattern == KitPattern.Halves) yield return Second;
        }
    }

    /// A club's level on the 0-99 scale, from its first eleven.
    public readonly struct ClubRatings
    {
        public readonly int Attack, Midfield, Defence, Overall;
        public ClubRatings(int a, int m, int d, int o) { Attack = a; Midfield = m; Defence = d; Overall = o; }
    }

    public sealed class Club
    {
        public string Id, NameKey, Formation;
        public ClubKit[] Kits;              // home, away, third
        public PlayerInfo[] Players;        // 23; the first eleven start, in the order of the formation's slots

        /// What a player is worth in the role, from the attributes that role uses most. The constants put the roles on one scale:
        /// an average player of any role rates about the same.
        public static float Rate(in PlayerInfo p)
        {
            var a = p.Attr;
            switch (p.Role)
            {
                // Dive reach comes from agility (GDD §6). Keepers' agility is stored around 52 where an equal outfield player has 70.
                case Role.GK: return a.Agility * 0.8f + a.LongPassing * 0.2f + 16f;
                case Role.DF: return a.StandingTackle * 0.35f + a.SlidingTackle * 0.15f + a.SprintSpeed * 0.15f + a.Acceleration * 0.1f + a.Balance * 0.1f + a.ShortPassing * 0.15f + 3f;
                case Role.MF: return a.ShortPassing * 0.3f + a.LongPassing * 0.15f + a.BallControl * 0.25f + a.Agility * 0.1f + a.Acceleration * 0.1f + a.StandingTackle * 0.1f;
                default: return a.Finishing * 0.35f + a.ShotPower * 0.15f + a.BallControl * 0.2f + a.SprintSpeed * 0.15f + a.Acceleration * 0.15f - 5f;
            }
        }

        public ClubRatings Ratings()
        {
            var first = Players.Take(11).ToArray();
            int Mean(Func<PlayerInfo, bool> pick) => (int)(first.Where(pick).Average(p => Rate(p)) + 0.5f);
            return new ClubRatings(Mean(p => p.Role == Role.FW), Mean(p => p.Role == Role.MF), Mean(p => p.Role == Role.GK || p.Role == Role.DF), Mean(p => true));
        }
    }

    /// The clubs of data/teams/clubs.json, and the match line-ups made from two of them.
    public sealed class ClubDatabase
    {
        public readonly List<Club> Clubs = new List<Club>();
        readonly Dictionary<string, Formation> _formations;
        ClubDatabase(Dictionary<string, Formation> f) { _formations = f; }

        public Club Find(string id) => Clubs.Find(c => c.Id == id) ?? throw new KeyNotFoundException($"no club '{id}'");
        public Formation FormationOf(Club c) => _formations[c.Formation];

        public static ClubDatabase FromJson(string clubs, string formations)
        {
            var db = new ClubDatabase(Formation.FromJson(formations));
            foreach (var o in (List<object>)JsonRead.Get(MiniJson.Parse(clubs), "clubs"))
            {
                var c = new Club { Id = JsonRead.S(o, "id"), NameKey = JsonRead.S(o, "name"), Formation = JsonRead.S(o, "formation") };
                KitColour Col(object k, string key) => KitColour.Parse(JsonRead.S(k, key));
                c.Kits = ((List<object>)JsonRead.Get(o, "kits")).Select(k => new ClubKit
                {
                    Pattern = (KitPattern)Enum.Parse(typeof(KitPattern), JsonRead.S(k, "pattern"), true),
                    Shirt = Col(k, "shirt"), Second = Col(k, "second"), Trim = Col(k, "trim"), Shorts = Col(k, "shorts"), Socks = Col(k, "socks"),
                }).ToArray();
                c.Players = ((List<object>)JsonRead.Get(o, "players")).Select(MatchTeams.ReadPlayer).ToArray();
                if (c.Kits.Length != 3 || c.Players.Length < 11) throw new FormatException($"{c.Id}: needs 3 kits and at least 11 players");
                var roles = db.FormationOf(c).Roles;
                for (int i = 0; i < 11; i++) if (c.Players[i].Role != roles[i]) throw new FormatException($"{c.Id}: player {i + 1} does not fit slot {i} of {c.Formation}");
                db.Clubs.Add(c);
            }
            return db;
        }

        public MatchTeams LineUps(Club home, Club away)
        {
            var t = new MatchTeams { HomeClubKey = home.NameKey, AwayClubKey = away.NameKey, Formation = FormationOf(home).Slots, AwayFormation = FormationOf(away).Slots };
            Array.Copy(home.Players, 0, t.Players, 0, 11);
            Array.Copy(away.Players, 0, t.Players, 11, 11);
            return t;
        }
    }

    /// Law 4: the two teams, the keepers and the referee must be told apart. Colours are compared as seen normally and
    /// as seen with red-green colour blindness, and the smaller difference counts.
    public static class KitRules
    {
        /// Smallest accepted difference between two shirts (CIE Lab distance).
        public const float MinDistance = 28f;

        static readonly ClubKit[] Keepers = { ClubKit.Plain("289646", "141618"), ClubKit.Plain("F58C14", "141618"), ClubKit.Plain("E8E03C", "141618"), ClubKit.Plain("E85AA0", "141618"), ClubKit.Plain("2FC4E8", "141618"), ClubKit.Plain("8E98A4", "141618"), ClubKit.Plain("7A3FC0", "F0F0EC"), ClubKit.Plain("C62430", "F0F0EC"), ClubKit.Plain("F0F0EC", "141618"), ClubKit.Plain("141A22", "F0F0EC") };
        static readonly ClubKit[] Referees = { ClubKit.Plain("26262C", "E4BA3A"), ClubKit.Plain("D8F03C", "141618"), ClubKit.Plain("E85AA0", "141618") };

        public static float Distance(ClubKit a, ClubKit b) => a.MainColours().Min(x => b.MainColours().Min(y => Distance(x, y)));
        public static bool Clash(ClubKit a, ClubKit b) => Distance(a, b) < MinDistance;

        public static float Distance(KitColour a, KitColour b) => Math.Min(LabDistance(Linear(a), Linear(b)), LabDistance(Deutan(Linear(a)), Deutan(Linear(b))));

        /// The away kit to wear against a home kit: the wanted one, else the next that does not clash.
        public static int AwayKit(ClubKit home, Club away, int wanted = 0)
        {
            for (int i = 0; i < away.Kits.Length; i++) { int k = (wanted + i) % away.Kits.Length; if (!Clash(home, away.Kits[k])) return k; }
            return Enumerable.Range(0, away.Kits.Length).OrderByDescending(k => Distance(home, away.Kits[k])).First();
        }

        /// Home, home keeper, away, away keeper, referee.
        public static ClubKit[] MatchKits(ClubKit home, ClubKit away)
        {
            // All combinations: the first where every pair can be told apart, else the one whose closest pair is furthest apart.
            ClubKit[] best = null; float bestWorst = -1f;
            foreach (var r in Referees)
                foreach (var hk in Keepers)
                    foreach (var ak in Keepers)
                    {
                        if (hk == ak) continue;
                        var k = new[] { home, hk, away, ak, r };
                        float worst = float.MaxValue;
                        for (int x = 0; x < 5; x++) for (int y = x + 1; y < 5; y++) if (x != 0 || y != 2) worst = Math.Min(worst, Distance(k[x], k[y]));
                        if (worst >= MinDistance) return k;
                        if (worst > bestWorst) { bestWorst = worst; best = k; }
                    }
            return best;
        }

        // ---- colour
        static double[] Linear(KitColour c)
        {
            double L(byte v) { double s = v / 255.0; return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
            return new[] { L(c.R), L(c.G), L(c.B) };
        }

        /// Deuteranopia in linear RGB (Vienot, Brettel and Mollon 1999).
        static double[] Deutan(double[] c)
        {
            double y = 0.29275 * c[0] + 0.70725 * c[1];
            return new[] { y, y, Math.Max(0.0, -0.02234 * c[0] + 0.02234 * c[1] + c[2]) };
        }

        static float LabDistance(double[] a, double[] b)
        {
            double[] Lab(double[] c)
            {
                double F(double t) => t > 0.008856 ? Math.Pow(t, 1.0 / 3.0) : 7.787 * t + 16.0 / 116.0;
                double x = F((0.4124 * c[0] + 0.3576 * c[1] + 0.1805 * c[2]) / 0.95047), y = F(0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]), z = F((0.0193 * c[0] + 0.1192 * c[1] + 0.9505 * c[2]) / 1.08883);
                return new[] { 116 * y - 16, 500 * (x - y), 200 * (y - z) };
            }
            var p = Lab(a); var q = Lab(b);
            return (float)Math.Sqrt((p[0] - q[0]) * (p[0] - q[0]) + (p[1] - q[1]) * (p[1] - q[1]) + (p[2] - q[2]) * (p[2] - q[2]));
        }
    }
}
