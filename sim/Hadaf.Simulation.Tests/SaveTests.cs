using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hadaf.Persistence;
using Hadaf.Sim.Competition;
using Hadaf.Sim.Training;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    public class SaveTests
    {
        string _dir, _file;
        [SetUp] public void Up() { _dir = Path.Combine(Path.GetTempPath(), "hadaf-" + Path.GetRandomFileName()); _file = Path.Combine(_dir, "cup.json"); }
        [TearDown] public void Down() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        static List<string> Names(int n) => Enumerable.Range(0, n).Select(i => "club_" + i).ToList();
        static Contest Make(string kind) =>
            kind == "cup16" ? new Tournament(TournamentFormat.Cup, Names(16), "club_3", ulong.MaxValue - 5)
            : kind == "groups16" ? new Tournament(TournamentFormat.GroupsThenCup, Names(16), "club_3", 77)
            : kind == "league5" ? new League(Names(5), "club_0", 9, false, 2)
            : (Contest)new League(Names(20), "club_7", 12345678901234567UL);

        static void Play(Contest c, int matches)
        {
            var rng = new DetRng(c.Seed, 40);
            while (matches-- > 0 && !c.Over)
            {
                var f = c.InRound(c.Round).Where(x => !x.Played).OrderBy(_ => rng.NextUInt()).First();      // a round need not be played in order
                var s = new MatchScore { Home = rng.Range(0, 4), Away = rng.Range(0, 4) };
                if (f.Knockout && s.Home == s.Away) { s.ExtraTime = true; s.HomePenalties = 4; s.AwayPenalties = 3 + 2 * rng.Range(0, 2); }
                c.Record(f, s);
            }
        }

        static CompetitionSave Reload(CompetitionSave s) => CompetitionSave.FromJson(s.ToJson(), id => id.StartsWith("club_", StringComparison.Ordinal));

        [Test] public void ACompetitionComesBackAtAnyPointAndEndsTheSame([Values("cup16", "groups16", "league5", "league20")] string kind, [Values(0, 1, 7, 13, 29, 1000)] int played)
        {
            var a = new CompetitionSave { Contest = Make(kind), HalfSeconds = 120, Difficulty = 5, Lighting = "night", Camera = "tele" };
            Play(a.Contest, played);
            var b = Reload(a);
            Assert.That(b.ToJson(), Is.EqualTo(a.ToJson()));
            Assert.That((b.HalfSeconds, b.Difficulty, b.Lighting, b.Camera), Is.EqualTo((120, 5, "night", "tele")));
            void Same(string when)
            {
                Assert.That(b.Contest.Clubs, Is.EqualTo(a.Contest.Clubs), when);
                Assert.That(b.Contest.Fixtures.Select(f => (f.Round, f.Group, f.Home, f.Away, f.Seed, f.Knockout, f.Played, f.Score)), Is.EqualTo(a.Contest.Fixtures.Select(f => (f.Round, f.Group, f.Home, f.Away, f.Seed, f.Knockout, f.Played, f.Score))), when);
                Assert.That((b.Contest.Round, b.Contest.Champion, b.Contest.HumanIn), Is.EqualTo((a.Contest.Round, a.Contest.Champion, a.Contest.HumanIn)), when);
            }
            Same("as saved");
            Play(a.Contest, 1000); Play(b.Contest, 1000);
            Assert.That(a.Contest.Over, Is.True);
            Same("at the end");
        }

        [Test] public void ADamagedCompetitionFallsBackOneSave([Values] bool truncated)
        {
            var s = new CompetitionSave { Contest = Make("cup16") };
            Play(s.Contest, 3); string before = s.ToJson(); CompetitionSave.Format.Save(_file, before);
            Play(s.Contest, 1); CompetitionSave.Format.Save(_file, s.ToJson());
            string text = File.ReadAllText(_file);
            File.WriteAllText(_file, truncated ? text.Substring(0, text.Length - 40) : text.Replace("\"level\":3", "\"level\":1"));
            var got = CompetitionSave.Format.Load(_file);
            Assert.That(got.Source, Is.EqualTo(SaveSource.Backup)); Assert.That(got.Error, Is.Not.Null);
            Assert.That(got.Body, Is.EqualTo(before));
        }

        static IEnumerable<string> Impossible()
        {
            string good = new CompetitionSave { Contest = Make("league5") }.ToJson();
            yield return good.Replace("\"club_4\"", "\"nobody\"");
            yield return good.Replace("\"club_4\"", "\"club_1\"");
            yield return good.Replace("\"human\":\"club_0\"", "\"human\":\"club_9\"");
            yield return good.Replace("\"results\":[null", "\"results\":[[1,0]");
            yield return good.Replace("\"results\":[null", "\"results\":[[-1,0,0,0,0]");
            yield return good.Replace("null]", "[1,0,0,0,0]]");              // the last round before the first
            yield return good.Replace("null]", "null,null]");
            yield return good.Replace("\"seed\":\"9\"", "\"seed\":9");
            yield return "[]";
        }
        [TestCaseSource(nameof(Impossible))] public void ACompetitionThatCannotExistIsRefused(string json)
        {
            Assert.That(json, Is.Not.EqualTo(new CompetitionSave { Contest = Make("league5") }.ToJson()), "the case changes nothing");
            Assert.That(() => CompetitionSave.FromJson(json, id => id.StartsWith("club_", StringComparison.Ordinal)), Throws.Exception);
        }

        [Test] public void OldVersionsAreBroughtUpToDateInOrder()
        {
            new SaveFormat("x").Save(_file, "{\"a\":1}");
            var v2 = new SaveFormat("x", b => b.Replace("\"a\"", "\"b\""));
            var got = v2.Load(_file);
            Assert.That((got.Body, got.Version, got.Error), Is.EqualTo(("{\"b\":1}", 2, (string)null)));
            v2.Save(_file, got.Body);
            var v3 = new SaveFormat("x", b => throw new InvalidOperationException("version 1 only"), b => b.Replace("1", "2"));
            Assert.That(v3.Load(_file).Body, Is.EqualTo("{\"b\":2}"), "only the steps that are needed");
            File.Delete(_file);                                                        // the backup is still version 1
            got = v3.Load(_file);
            Assert.That(got.Body, Is.Null); Assert.That(got.Error, Does.Contain("version 1"));
        }

        [Test] public void ANewerVersionIsRefusedNotMisread()
        {
            new SaveFormat("x", b => b).Save(_file, "{}");
            var got = new SaveFormat("x").Load(_file);
            Assert.That(got.Body, Is.Null); Assert.That(got.Error, Does.Contain("version 2"));
        }

        [Test] public void AnotherFormatIsRefused()
        {
            TrainingSave.Format.Save(_file, "{}");
            Assert.That(CompetitionSave.Format.Load(_file).Body, Is.Null);
        }

        [Test] public void TrainingScoresComeBack()
        {
            var best = new Dictionary<(DrillKind kind, int level), int> { [(DrillKind.Passing, 3)] = 42, [(DrillKind.Defending, 5)] = 0 };
            Assert.That(TrainingSave.FromJson(TrainingSave.ToJson(best)), Is.EquivalentTo(best));
            Assert.That(TrainingSave.FromJson("{\"Passing:9\":4,\"Nothing:1\":4,\"7:1\":3,\"Passing\":1,\"Shooting:2\":-4,\"Shooting:1\":6}"), Is.EquivalentTo(new Dictionary<(DrillKind kind, int level), int> { [(DrillKind.Shooting, 1)] = 6 }));
        }
    }
}
