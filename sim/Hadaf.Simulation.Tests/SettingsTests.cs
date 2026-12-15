using System.IO;
using System.Linq;
using Hadaf.Persistence;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    public class SettingsTests
    {
        string _dir, _file;
        [SetUp] public void Up() { _dir = Path.Combine(Path.GetTempPath(), "hadaf-" + Path.GetRandomFileName()); _file = Path.Combine(_dir, "settings.json"); }
        [TearDown] public void Down() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        static GameSettings Changed()
        {
            var s = new GameSettings { Quality = "high", RenderScale = 85, Width = 1280, Height = 720, Windowed = true, Master = 70, Crowd = 0, Effects = 35, TextPercent = 125,
                ColourBlind = true, ReduceMotion = true, SprintToggle = true, ShotToggle = true, Language = "ar", Digits = "western" };
            s.Keys.Set("pass", "P"); s.Pad.Set("lob", "RightShoulder");
            return s;
        }

        [Test] public void EverySettingComesBack()
        {
            var s = Changed(); s.Save(_file);
            var t = GameSettings.Load(_file, out string error);
            Assert.That(error, Is.Null);
            Assert.That(t.ToJson(), Is.EqualTo(s.ToJson()));
            Assert.That(t.Keys["pass"], Is.EqualTo("P")); Assert.That(t.Pad["lob"], Is.EqualTo("RightShoulder"));
            // and each of them was really a change: none is lost by being left out of the file
            foreach (var f in typeof(GameSettings).GetFields().Where(f => !f.IsStatic && f.FieldType != typeof(Bindings)))
            {
                Assert.That(f.GetValue(s), Is.Not.EqualTo(f.GetValue(new GameSettings())), f.Name + " is not changed by this test");
                Assert.That(f.GetValue(t), Is.EqualTo(f.GetValue(s)), f.Name);
            }
        }

        [Test] public void WithoutAFileTheyAreTheOriginalOnes()
        {
            Assert.That(GameSettings.Load(_file, out string error).ToJson(), Is.EqualTo(new GameSettings().ToJson()));
            Assert.That(error, Is.Null);
        }

        [Test] public void ADamagedFileFallsBackToTheOneBefore([Values("truncated", "changed", "empty", "missing")] string damage)
        {
            var first = Changed(); first.Save(_file);
            var second = Changed(); second.Master = 10; second.Save(_file);
            string text = File.ReadAllText(_file);
            if (damage == "missing") File.Delete(_file);
            else File.WriteAllText(_file, damage == "truncated" ? text.Substring(0, text.Length / 2) : damage == "empty" ? "" : text.Replace("\"master\":10", "\"master\":90"));
            var got = GameSettings.Load(_file, out string error);
            Assert.That(error, Is.Not.Null);
            Assert.That(got.Master, Is.EqualTo(70), "the save before");
            // saving again must not replace the good backup by the damaged file
            second.Save(_file); File.WriteAllText(_file, "{");
            Assert.That(GameSettings.Load(_file, out _).Master, Is.EqualTo(70));
        }

        [Test] public void WithBothFilesDamagedTheyAreTheOriginalOnes()
        {
            Changed().Save(_file); Changed().Save(_file);
            File.WriteAllText(_file, "x"); File.WriteAllText(_file + ".bak", "y");
            Assert.That(GameSettings.Load(_file, out string error).ToJson(), Is.EqualTo(new GameSettings().ToJson()));
            Assert.That(error, Is.Not.Null);
        }

        [Test] public void SavingLeavesNoTemporaryFile()
        {
            Changed().Save(_file); Changed().Save(_file);
            Assert.That(Directory.GetFiles(_dir).Select(Path.GetFileName), Is.EquivalentTo(new[] { "settings.json", "settings.json.bak" }));
        }

        [Test] public void ValuesOutOfRangeReadAsTheOriginalOnes()
        {
            var s = GameSettings.FromJson("{\"quality\":\"ultra\",\"renderScale\":5,\"width\":1280,\"master\":900,\"crowd\":-1,\"text\":400,\"language\":\"xx\",\"digits\":3,\"windowed\":\"yes\",\"keys\":{\"pass\":\"P\"},\"pad\":7}");
            Assert.That(s.ToJson(), Is.EqualTo(new GameSettings().ToJson()));
        }

        [Test] public void AControlInUseIsSwapped()
        {
            var k = new GameSettings().Keys; int n = k.Actions.Count();
            k.Set("pass", "K");                              // the lofted pass's key
            Assert.That(k["pass"], Is.EqualTo("K")); Assert.That(k["lob"], Is.EqualTo("J"));
            k.Set("pass", "P"); k.Set("pass", "P");
            Assert.That(k.Actions.Select(a => k[a]).Distinct().Count(), Is.EqualTo(n), "no key has two actions");
            k.Set("nothing", "X"); Assert.That(k.Actions.Count(), Is.EqualTo(n));
            Assert.That(k.IsDefault, Is.False); k.Reset(); Assert.That(k.IsDefault, Is.True);
        }

        [Test] public void ASavedSetWithAControlTwiceIsNotTaken()
        {
            string json = new GameSettings().ToJson().Replace("\"pass\":\"J\"", "\"pass\":\"K\"");
            Assert.That(GameSettings.FromJson(json).Keys.IsDefault, Is.True);
        }
    }
}
