using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hadaf.Localisation;
using Hadaf.Sim.AI;
using Hadaf.Sim.Events;
using Hadaf.Sim.Input;
using Hadaf.Sim.Match;
using Hadaf.Sim.Players;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// M5 P3: the 16 fictional clubs (data/teams/clubs.json) and the kit clash rules.
    public class ClubTests
    {
        static string Read(string f) => File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "data", f));
        static readonly ClubDatabase Db = ClubDatabase.FromJson(Read("teams/clubs.json"), Read("teams/formations.json"));

        [Test] public void SixteenClubsWithFullSquads()
        {
            Assert.That(Db.Clubs.Count, Is.EqualTo(16));
            Assert.That(Db.Clubs.Select(c => c.Id), Is.Unique);
            foreach (var c in Db.Clubs)
            {
                Assert.That(c.Players.Length, Is.EqualTo(23), c.Id);
                Assert.That(c.Players.Select(p => p.Number), Is.Unique, c.Id);
                Assert.That(c.Players.Count(p => p.Role == Role.GK), Is.EqualTo(3), c.Id);
                Assert.That(c.Players.Skip(11).Select(p => p.Role).Distinct().Count(), Is.EqualTo(4), c.Id + " bench covers every role");
            }
        }

        [Test] public void NamesAreUniqueInBothScriptsAndFitTheShirt()
        {
            foreach (var l in new[] { "en", "ar" })
            {
                var t = StringTable.FromJson(Read($"loc/{l}.json")).Strings;
                foreach (var keys in new[] { Db.Clubs.Select(c => c.NameKey), Db.Clubs.SelectMany(c => c.Players).Select(p => p.NameKey) })
                    Assert.That(keys.Select(k => t[k].ToLowerInvariant()), Is.Unique, l);
                if (l == "en") foreach (var p in Db.Clubs.SelectMany(c => c.Players)) Assert.That(t[p.NameKey], Does.Match("^[A-Z][a-z]{2,8}$"));
            }
        }

        [Test] public void AttributesAndRatingsAreInRange()
        {
            foreach (var c in Db.Clubs)
            {
                foreach (var p in c.Players)
                {
                    var a = p.Attr;
                    foreach (var v in new[] { a.Acceleration, a.SprintSpeed, a.Agility, a.Balance, a.BallControl, a.ShortPassing, a.LongPassing, a.Finishing, a.ShotPower, a.StandingTackle, a.SlidingTackle })
                        Assert.That(v, Is.InRange(5, 95), p.NameKey);
                }
                var r = c.Ratings();
                TestContext.Out.WriteLine($"{c.Id,-16} {c.Formation,-8} overall {r.Overall} attack {r.Attack} midfield {r.Midfield} defence {r.Defence}");
                foreach (var v in new[] { r.Overall, r.Attack, r.Midfield, r.Defence }) Assert.That(v, Is.InRange(55, 90), c.Id);
            }
            var all = Db.Clubs.Select(c => c.Ratings().Overall).ToList();
            Assert.That(all.Max() - all.Min(), Is.InRange(6, 16), "clubs differ, but every match can be won");
        }

        [Test] public void EveryPairingHasKitsThatCanBeToldApart()
        {
            var faults = new List<string>();
            float worst = 999f; string where = "";
            foreach (var h in Db.Clubs)
                foreach (var a in Db.Clubs)
                    for (int hk = 0; hk < 3; hk++)
                    {
                        if (h == a) continue;
                        var home = h.Kits[hk]; var away = a.Kits[KitRules.AwayKit(home, a)];
                        var k = KitRules.MatchKits(home, away);
                        for (int i = 0; i < 5; i++)
                            for (int j = i + 1; j < 5; j++)
                            {
                                float d = KitRules.Distance(k[i], k[j]);
                                if (d < worst) { worst = d; where = $"{h.Id} kit {hk} v {a.Id}: {i}-{j}"; }
                                if (d < KitRules.MinDistance) faults.Add($"{h.Id} kit {hk} v {a.Id}: kits {i} and {j} {d:0.0}");
                            }
                    }
            TestContext.Out.WriteLine($"closest pair {worst:0.0} ({where})");
            Assert.That(faults, Is.Empty, string.Join("\n", faults.Take(40)));
        }

        [Test] public void ClashRuleSeesWhatPeopleSee()
        {
            var white = ClubKit.Plain("F0F0EC", "163A96"); var cream = ClubKit.Plain("F6E7B2", "163A96"); var blue = ClubKit.Plain("163A96", "F0F0EC");
            Assert.That(KitRules.Clash(white, cream));
            Assert.That(KitRules.Clash(white, blue), Is.False);
            // Told apart by hue alone, so a red-green colour-blind player could not.
            Assert.That(KitRules.Clash(ClubKit.Plain("B4462E", "F0F0EC"), ClubKit.Plain("6E7A2E", "F0F0EC")));
            var stripes = ClubKit.Plain("163A96", "F0F0EC"); stripes.Pattern = KitPattern.Stripes;
            Assert.That(KitRules.Clash(stripes, white), "half of a blue and white striped shirt is white");
        }

        [Test] public void ClubsPlayAMatchInTheirOwnFormations()
        {
            var cfg = TestUtil.LoadConfig(); cfg.Clock.MatchHalfSeconds = 60;
            var home = Db.Find("azmira_sporting"); var away = Db.Find("montevar_city");            // 3-5-2 v 4-3-3
            ulong Play()
            {
                var sim = new MatchSimulation(cfg, 5, "dry", Db.LineUps(home, away));
                var brain = (FootballBrain)sim.Brain;
                brain.Teams[0].Formation = Db.FormationOf(home); brain.Teams[1].Formation = Db.FormationOf(away);
                sim.Unbind(0);
                foreach (var (side, club) in new[] { (TeamSide.Home, home), (TeamSide.Away, away) })
                    for (int k = 0; k < 10; k++)
                    {
                        int i = k + (side == TeamSide.Home ? 0 : 11);
                        float z = Db.FormationOf(club).Slots[k].Z * sim.HalfWidth;
                        Assert.That(sim.Players[i].Pos.Z, Is.EqualTo(z).Within(0.5f), $"{club.Id} player {k + 1} at kick-off");
                    }
                while (sim.Period != Period.FullTime) sim.Step(new InputFrame());
                return sim.StateHash();
            }
            Assert.That(Play(), Is.EqualTo(Play()));
        }
    }
}
