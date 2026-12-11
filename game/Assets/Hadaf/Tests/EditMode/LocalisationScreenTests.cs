using System.Linq;
using Hadaf.Localisation;
using Hadaf.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hadaf.Tests
{
    /// The localisation test screen's tree (no rendering): what the three screenshots must show.
    public class LocalisationScreenTests
    {
        GameObject _go;
        LocalisationTestScreen _screen;

        [SetUp] public void SetUp()
        {
            _go = new GameObject("LocScreenTest");
            _screen = _go.AddComponent<LocalisationTestScreen>();
            var tables = new[] { "en", "ar" }.ToDictionary(l => l, l => StringTable.FromJson(Hadaf.Platform.ConfigSource.Read($"loc/{l}.json")));
            _screen.Build(new VisualElement(), tables);
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(_go);

        static bool HasArabic(string s) => s.Any(c => c >= '؀' && c <= 'ۿ');
        static bool HasWesternDigit(string s) => s.Any(c => c >= '0' && c <= '9');

        [Test] public void EnglishIsLeftToRight()
        {
            _screen.Show("en", Numerals.Western);
            Assert.AreEqual(FlexDirection.Row, _screen.TopBar.style.flexDirection.value);
            Assert.AreEqual(FlexDirection.Row, _screen.ButtonRow.style.flexDirection.value);
            Assert.AreEqual(TextAnchor.MiddleLeft, _screen.LeagueLabel.style.unityTextAlign.value);
            Assert.IsFalse(HasArabic(_screen.LeagueLabel.text));
            StringAssert.Contains("⁨12⁩", _screen.LeagueLabel.text);
        }

        [Test] public void ArabicIsMirroredWithIsolatedLatinName()
        {
            _screen.Show("ar", Numerals.Western);
            Assert.AreEqual(FlexDirection.RowReverse, _screen.TopBar.style.flexDirection.value);
            Assert.AreEqual(FlexDirection.RowReverse, _screen.ButtonRow.style.flexDirection.value);
            Assert.AreEqual(TextAnchor.MiddleRight, _screen.LeagueLabel.style.unityTextAlign.value);
            Assert.IsTrue(HasArabic(_screen.LeagueLabel.text));
            StringAssert.Contains("⁨Crescent League⁩", _screen.LeagueLabel.text);
            Assert.AreEqual(LanguageDirection.RTL, _screen.Root.languageDirection);
        }

        [Test] public void ArabicEasternDigitsReplaceInsertedNumbers()
        {
            _screen.Show("ar", Numerals.Eastern);
            Assert.IsFalse(HasWesternDigit(_screen.LeagueLabel.text), _screen.LeagueLabel.text);
            StringAssert.Contains("⁨١٢⁩", _screen.LeagueLabel.text);
            StringAssert.Contains("٢–١", _screen.ScoreLabel.text);
        }

        [Test] public void SwitchingLanguagesRepeatedlyDoesNotDrift()
        {
            _screen.Show("ar", Numerals.Eastern);
            _screen.Show("en", Numerals.Western);
            _screen.Show("ar", Numerals.Western);
            _screen.Show("en", Numerals.Western);
            Assert.AreEqual(FlexDirection.Row, _screen.TopBar.style.flexDirection.value);
            Assert.AreEqual(TextAnchor.MiddleLeft, _screen.LeagueLabel.style.unityTextAlign.value);
        }
    }
}
