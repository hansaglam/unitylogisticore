using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Localization;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 21 Dec: the Company card's XP bar and "Founded" come from the backend. getMyEconomyState sends the level
    /// band (<c>levelFloorXp</c>, <c>nextLevelXp</c>, null at the last level; ECONOMY_CONTRACT "Seviye bandı") and
    /// getMyCompanyState sends <c>foundedAt</c> (COMPANY_CONTRACT). Both are optional: an older backend sends neither
    /// and the reads still parse, the bar empty and the date "—". The client only parses and divides for display.
    /// </summary>
    public sealed class CompanyLevelBandTests
    {
        static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
        static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
        static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

        [Test]
        public void Economy_ReadsTheLevelBandAndTheBarFraction()
        {
            Assert.IsTrue(ClientReadParser.TryEconomy(Economy(2, 40, 10L, 50L), out var economy));
            Assert.IsTrue(economy.HasLevelBand);
            Assert.IsFalse(economy.AtMaxLevel);
            Assert.AreEqual(10, economy.LevelFloorXp);
            Assert.AreEqual(50, economy.NextLevelXp);
            Assert.AreEqual(0.75f, economy.LevelProgress, 1e-6f, "(40 - 10) / (50 - 10)");

            Assert.IsTrue(ClientReadParser.TryEconomy(Economy(1, 0, 0, 10), out economy));
            Assert.AreEqual(0f, economy.LevelProgress, 1e-6f, "on the floor: empty");
            Assert.IsTrue(ClientReadParser.TryEconomy(Economy(1, 9, 0, 10), out economy));
            Assert.AreEqual(0.9f, economy.LevelProgress, 1e-6f);
            Assert.IsTrue(ClientReadParser.TryEconomy(Economy(3, 1225, 1000, 1500), out economy));
            Assert.AreEqual(0.45f, economy.LevelProgress, 1e-6f);
        }

        [Test]
        public void Economy_LastLevelIsAFullBar()
        {
            var result = Economy(3, 1000, 50, null);
            Assert.IsTrue(ClientReadParser.TryEconomy(result, out var economy));
            Assert.IsTrue(economy.HasLevelBand);
            Assert.IsTrue(economy.AtMaxLevel);
            Assert.AreEqual(50, economy.LevelFloorXp);
            Assert.AreEqual(ClientEconomyState.NoThreshold, economy.NextLevelXp);
            Assert.AreEqual(1f, economy.LevelProgress, 1e-6f);
        }

        [Test]
        public void Economy_WithoutOrWithABrokenBandStillParsesAndTheBarIsEmpty()
        {
            var old = Economy(3, 281, 0, 0);
            old.Remove("levelFloorXp");
            old.Remove("nextLevelXp");
            Assert.IsTrue(ClientReadParser.TryEconomy(old, out var economy), "an older backend sends no band");
            Assert.AreEqual(3, economy.Level);
            Assert.AreEqual(281, economy.Xp);
            Assert.IsFalse(economy.HasLevelBand);
            Assert.IsFalse(economy.AtMaxLevel);
            Assert.AreEqual(0f, economy.LevelProgress);

            var floorOnly = Economy(3, 281, 200L, 0);
            floorOnly.Remove("nextLevelXp");
            object[][] broken =
            {
                new object[] { "floor above xp", Economy(2, 40, 41L, 50L) },
                new object[] { "next not above xp", Economy(2, 50, 10L, 50L) },
                new object[] { "negative floor", Economy(2, 40, -1L, 50L) },
                new object[] { "text floor", Economy(2, 40, "10", 50L) },
                new object[] { "fraction next", Economy(2, 40, 10L, 50.5d) },
                new object[] { "text next", Economy(2, 40, 10L, "50") },
                new object[] { "null floor", Economy(2, 40, null, 50L) },
                new object[] { "next absent (not null)", floorOnly },
            };
            for (var i = 0; i < broken.Length; i++)
            {
                var label = (string)broken[i][0];
                Assert.IsTrue(ClientReadParser.TryEconomy(broken[i][1], out economy), label + ": the read still parses");
                Assert.IsFalse(economy.HasLevelBand, label);
                Assert.IsFalse(economy.AtMaxLevel, label);
                Assert.AreEqual(0f, economy.LevelProgress, label);
            }

            Assert.IsTrue(ClientReadParser.TryEconomy(
                new Dictionary<string, object> { { "hasCompany", true }, { "economyReady", false } }, out economy));
            Assert.IsFalse(economy.HasLevelBand, "pending economy");
            Assert.AreEqual(0f, economy.LevelProgress);
        }

        [Test]
        public void Company_ReadsFoundedAtAsAUtcInstant()
        {
            var company = CompanyScoreParserTests.Company();
            company["foundedAt"] = "2026-12-01T22:30:00.000Z";
            Assert.IsTrue(ClientReadParser.TryCompany(company, out var parsed));
            Assert.AreEqual("2026-12-01T22:30:00.000Z", parsed.FoundedAt);
            Assert.IsTrue(parsed.TryGetFoundedUtc(out var utc));
            Assert.AreEqual(new DateTime(2026, 12, 1, 22, 30, 0, DateTimeKind.Utc), utc);
            Assert.AreEqual(DateTimeKind.Utc, utc.Kind);
        }

        [Test]
        public void Company_WithoutOrWithABrokenFoundedAtStillParses()
        {
            object[] values = { null, "", "yesterday", 1733097000000L, true };
            for (var i = 0; i < values.Length; i++)
            {
                var company = CompanyScoreParserTests.Company();
                company["foundedAt"] = values[i];
                Assert.IsTrue(ClientReadParser.TryCompany(company, out var parsed), "value " + i);
                Assert.AreEqual("Anka Lojistik", parsed.Name);
                Assert.AreEqual("", parsed.FoundedAt, "value " + i);
                Assert.IsFalse(parsed.TryGetFoundedUtc(out _), "value " + i);
            }

            Assert.IsTrue(ClientReadParser.TryCompany(CompanyScoreParserTests.Company(), out var old), "an older backend sends none");
            Assert.AreEqual("", old.FoundedAt);
        }

        [Test]
        public void GameDate_IsTheDateInTurkiyeOnly()
        {
            var utc = new DateTime(2026, 12, 1, 9, 30, 0, DateTimeKind.Utc);
            Assert.AreEqual(new DateTime(2026, 12, 1).ToString("d", Turkish), LocalizedFormatting.GameDate(utc, Turkish));
            Assert.AreEqual(new DateTime(2026, 12, 1).ToString("d", German), LocalizedFormatting.GameDate(utc, German));
            Assert.AreEqual(new DateTime(2026, 12, 1).ToString("d", English), LocalizedFormatting.GameDate(utc, English));

            // 22:30 UTC is already 01:30 the next day in Türkiye (UTC+3), whatever the device time zone.
            var late = new DateTime(2026, 12, 1, 22, 30, 0, DateTimeKind.Utc);
            Assert.AreEqual(new DateTime(2026, 12, 2).ToString("d", Turkish), LocalizedFormatting.GameDate(late, Turkish));
            Assert.AreEqual(new DateTime(2026, 12, 2).ToString("d", German), LocalizedFormatting.GameDate(late, German));
            StringAssert.Contains("12.2026", LocalizedFormatting.GameDate(late, Turkish), "day, month, year");
            StringAssert.DoesNotContain(":", LocalizedFormatting.GameDate(late, English), "date only, no time");
            StringAssert.DoesNotContain("T", LocalizedFormatting.GameDate(late, English), "no raw ISO");
            Assert.Throws<ArgumentNullException>(() => LocalizedFormatting.GameDate(utc, null));
        }

        internal static Dictionary<string, object> Economy(int level, int xp, object floor, object next)
        {
            return new Dictionary<string, object>
            {
                { "hasCompany", true },
                { "economyReady", true },
                { "companyId", "company_1" },
                { "balance", "232936" },
                { "currency", "LGC" },
                { "scale", 2 },
                { "xp", xp },
                { "level", level },
                { "levelFloorXp", floor },
                { "nextLevelXp", next },
                { "configVersion", "lc_dev_economy_v1" },
                { "rulesVersion", "lc_dev_rules_v1" }
            };
        }
    }
}
