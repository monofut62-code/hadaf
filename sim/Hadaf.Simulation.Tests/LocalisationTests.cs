using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hadaf.Localisation;
using NUnit.Framework;

namespace Hadaf.Sim.Tests
{
    /// Localisation Guide §1–§3: string tables, placeholders, isolates, numerals.
    public class LocalisationTests
    {
        static Dictionary<string, StringTable> Tables() =>
            Directory.GetFiles(Path.Combine(TestUtil.RepoRoot, "data", "loc"), "*.json")
                     .Select(f => StringTable.FromJson(File.ReadAllText(f)))
                     .ToDictionary(t => t.Locale);

        static Localiser Loc(string locale, Numerals n) => new Localiser(Tables()[locale], n);

        [Test] public void EnglishAndArabicTablesExistWithDirections()
        {
            var t = Tables();
            Assert.AreEqual(TextDirection.Ltr, t["en"].Direction);
            Assert.AreEqual(TextDirection.Rtl, t["ar"].Direction);
        }

        [Test] public void EveryLanguageHasTheSameKeysAndNoEmptyValue()
        {
            var t = Tables();
            var en = t["en"].Strings.Keys.ToHashSet();
            foreach (var table in t.Values)
            {
                CollectionAssert.AreEquivalent(en, table.Strings.Keys, $"key set of {table.Locale} differs from en");
                foreach (var kv in table.Strings) Assert.IsFalse(string.IsNullOrWhiteSpace(kv.Value), $"{table.Locale}:{kv.Key} is empty");
            }
        }

        [Test] public void PlaceholdersMatchAcrossLanguages()
        {
            var t = Tables();
            foreach (var key in t["en"].Strings.Keys)
                foreach (var table in t.Values)
                    CollectionAssert.AreEqual(StringTable.Placeholders(t["en"].Strings[key]), StringTable.Placeholders(table.Strings[key]),
                                              $"{table.Locale}:{key} placeholders differ from en");
        }

        [Test] public void ArabicTableIsWrittenInArabic()
        {
            // Every Arabic value except the language toggle (which names English) contains Arabic letters.
            foreach (var kv in Tables()["ar"].Strings.Where(k => k.Key != "settings.language.toggle"))
                Assert.IsTrue(kv.Value.Any(c => c >= '؀' && c <= 'ۿ'), $"ar:{kv.Key} has no Arabic letters");
        }

        [Test] public void LiteralLatinDigitsInRtlTextAreIsolated()
        {
            // Found in the M1 screenshot review (2026-12-11): the literal range "(0-9)" in an Arabic value
            // rendered as "(9-0)" in Unity's text engine. Literal Western digits in an RTL value must sit
            // inside an isolate (U+2066..U+2069 opener, U+2069 closer); inserted values are isolated by Format.
            foreach (var table in Tables().Values.Where(t => t.Direction == TextDirection.Rtl))
                foreach (var kv in table.Strings)
                {
                    int depth = 0;
                    foreach (var c in kv.Value)
                    {
                        if (c >= '⁦' && c <= '⁨') depth++;
                        else if (c == '⁩') depth--;
                        else if (c >= '0' && c <= '9')
                            Assert.Greater(depth, 0, $"{table.Locale}:{kv.Key} has a Western digit outside an isolate: {kv.Value}");
                    }
                    Assert.AreEqual(0, depth, $"{table.Locale}:{kv.Key} has unbalanced isolates");
                }
        }

        [Test] public void FormatWrapsEveryValueInAnIsolate()
        {
            var ar = Loc("ar", Numerals.Western);
            string s = ar.Format("menu.league_round", ("league", "Crescent League"), ("season", "2026/27"), ("round", 12));
            StringAssert.Contains("⁨Crescent League⁩", s);
            StringAssert.Contains("⁨2026/27⁩", s);
            StringAssert.Contains("⁨12⁩", s);
            StringAssert.StartsWith("الدوري: ", s);
            Assert.AreEqual(s.Count(c => c == Bidi.FirstStrongIsolate), s.Count(c => c == Bidi.PopDirectionalIsolate), "isolates are balanced");
        }

        [Test] public void EasternNumeralsConvertInsertedNumbers()
        {
            var ar = Loc("ar", Numerals.Eastern);
            string s = ar.Format("menu.league_round", ("league", "Crescent League"), ("season", "2026/27"), ("round", 12));
            StringAssert.Contains("⁨٢٠٢٦/٢٧⁩", s);
            StringAssert.Contains("⁨١٢⁩", s);
            Assert.IsFalse(s.Any(c => c >= '0' && c <= '9'), "no Western digit left: " + s);
            Assert.AreEqual("⁨٢–١⁩", ar.Score(2, 1));
            Assert.AreEqual("⁨2–1⁩", Loc("en", Numerals.Western).Score(2, 1));
        }

        [Test] public void DecimalsUseInvariantFormat()
        {
            var en = Loc("en", Numerals.Western);
            StringAssert.Contains("⁨12.5⁩", en.Format("menu.budget", ("amount", 12.5)));
        }

        [Test] public void DefaultNumeralsFollowDirection()
        {
            Assert.AreEqual(Numerals.Eastern, Localiser.DefaultNumerals(Tables()["ar"]));
            Assert.AreEqual(Numerals.Western, Localiser.DefaultNumerals(Tables()["en"]));
        }

        [Test] public void MissingKeyIsVisibleNotACrash()
        {
            Assert.AreEqual("⟦no.such.key⟧", Loc("en", Numerals.Western).Get("no.such.key"));
        }

        [Test] public void LocalisationAssemblyIsEngineFree()
        {
            string asmdef = File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "packages", "com.hadaf.localisation", "Runtime", "Hadaf.Localisation.asmdef"));
            StringAssert.Contains("\"noEngineReferences\": true", asmdef);
        }
    }
}
