using LogistiCore.EditorTools;
using LogistiCore.Localization;
using NUnit.Framework;
using UnityEditor.Localization;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day 8 copy: every new key (Marketplace, reward and level-up, game guide) is in its content class with
    /// English, Turkish and German lines, and the string tables hold exactly those lines.
    /// </summary>
    public sealed class Day8KeysTests
    {
        [Test]
        public void NewKeys_AreInTheStringTablesInEveryLanguage()
        {
            MapSceneSetup.EnsureLocalization();
            FoundationSetup.EnsureLocalization();
            var ops = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            var shell = LocalizationEditorSettings.GetStringTableCollection(ShellContent.Table);
            Assert.IsNotNull(ops);
            Assert.IsNotNull(shell);
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                var line = OpsContent.Lines[i];
                if (!line.Key.StartsWith("ops.reward.") && !line.Key.StartsWith("ops.levelup.") && !line.Key.StartsWith("ops.tutorial."))
                    continue;
                Day8Keys.AssertTable(ops, line.Key, line.English, line.Turkish, line.German);
            }

            string[] shellKeys = { ShellContent.CompanyMarket, ShellContent.CompanySoon, ShellContent.CompanyMarketNote, ShellContent.SettingsGuide };
            for (var i = 0; i < shellKeys.Length; i++)
            {
                var line = Day8Keys.ShellLine(shellKeys[i]);
                Day8Keys.AssertTable(shell, line.Key, line.English, line.Turkish, line.German);
            }
        }
    }

    static class Day8Keys
    {
        public static OpsContent.Line OpsLine(string key)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                if (OpsContent.Lines[i].Key == key)
                    return OpsContent.Lines[i];
            }

            Assert.Fail("Missing " + key);
            return default;
        }

        public static ShellContent.Line ShellLine(string key)
        {
            for (var i = 0; i < ShellContent.Lines.Length; i++)
            {
                if (ShellContent.Lines[i].Key == key)
                    return ShellContent.Lines[i];
            }

            Assert.Fail("Missing " + key);
            return default;
        }

        public static void AssertOps(string[] keys)
        {
            for (var k = 0; k < keys.Length; k++)
            {
                CollectionAssert.Contains(OpsContent.Keys, keys[k]);
                var line = OpsLine(keys[k]);
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.English), keys[k] + " en");
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.Turkish), keys[k] + " tr");
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.German), keys[k] + " de");
            }
        }

        public static void AssertShell(string[] keys)
        {
            for (var k = 0; k < keys.Length; k++)
            {
                CollectionAssert.Contains(ShellContent.Keys, keys[k]);
                var line = ShellLine(keys[k]);
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.English), keys[k] + " en");
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.Turkish), keys[k] + " tr");
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.German), keys[k] + " de");
            }
        }

        public static void AssertTable(StringTableCollection collection, string key, string en, string tr, string de)
        {
            Assert.AreEqual(en, Value(collection, LocaleCodes.English, key), key + " en");
            Assert.AreEqual(tr, Value(collection, LocaleCodes.Turkish, key), key + " tr");
            Assert.AreEqual(de, Value(collection, LocaleCodes.German, key), key + " de");
        }

        static string Value(StringTableCollection collection, string code, string key)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != code)
                    continue;

                var entry = table.GetEntry(key);
                return entry != null ? entry.Value : null;
            }

            Assert.Fail(code);
            return null;
        }
    }
}
