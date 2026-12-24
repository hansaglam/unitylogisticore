using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day 7: the Company Score fields the client reads (COMPANY_SCORE_CONTRACT §5). A getMyDeliveries
    /// item's <c>companyScoreDelta</c> and a claimDeliveryReward result's <c>companyScore.delta</c> fill
    /// the result card's "Puan" tile; getMyCompanyState <c>companyScore</c> fills the Company screen.
    /// Absent, null or malformed values hide the score and never fail the page. The client only parses
    /// and shows; it never computes a score.
    /// </summary>
    public sealed class CompanyScoreParserTests
    {
        [Test]
        public void Deliveries_ReadTheCompanyScoreDeltaAndCarryItToTheResult()
        {
            var scored = ClientSettlementParserTests.Item("d1", "completed", ClientSettlementParserTests.Settlement());
            scored["companyScoreDelta"] = 1174L;
            var zero = ClientSettlementParserTests.Item("d2", "completed", ClientSettlementParserTests.Settlement());
            zero["companyScoreDelta"] = 0;
            var none = ClientSettlementParserTests.Item("d3", "completed", ClientSettlementParserTests.Settlement());
            none["companyScoreDelta"] = null;
            var absent = ClientSettlementParserTests.Item("d4", "completed", null);
            var text = ClientSettlementParserTests.Item("d5", "completed", null);
            text["companyScoreDelta"] = "196";
            var negative = ClientSettlementParserTests.Item("d6", "completed", null);
            negative["companyScoreDelta"] = -3;
            var fraction = ClientSettlementParserTests.Item("d7", "completed", null);
            fraction["companyScoreDelta"] = 1.5d;

            Assert.IsTrue(ClientReadParser.TryDeliveries(
                ClientSettlementParserTests.Page(scored, zero, none, absent, text, negative, fraction), out var page),
                "a bad score never fails the page");
            Assert.AreEqual(7, page.Items.Length);
            Assert.IsTrue(page.Items[0].HasCompanyScoreDelta);
            Assert.AreEqual(1174, page.Items[0].CompanyScoreDelta);
            Assert.IsTrue(page.Items[1].HasCompanyScoreDelta, "0 is a real contribution (a capped delivery)");
            Assert.AreEqual(0, page.Items[1].CompanyScoreDelta);
            for (var i = 2; i < 7; i++)
            {
                Assert.IsFalse(page.Items[i].HasCompanyScoreDelta, "item " + i);
                Assert.AreEqual(ClientCompanyScore.NoDelta, page.Items[i].CompanyScoreDelta, "item " + i);
            }

            var results = ClientStoreBridge.CompletedResults(page);
            Assert.AreEqual(7, results.Length);
            Assert.IsTrue(results[0].HasCompanyScore);
            Assert.AreEqual(1174, results[0].CompanyScoreDelta);
            Assert.IsTrue(results[1].HasCompanyScore);
            Assert.IsFalse(results[2].HasCompanyScore);
            Assert.IsFalse(results[3].HasCompanyScore);
        }

        [Test]
        public void Result_ShowsTheBackendContributionWithAPlusSign()
        {
            var en = CultureInfo.GetCultureInfo("en-US");
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            var de = CultureInfo.GetCultureInfo("de-DE");
            var scored = Result(1174);
            Assert.AreEqual("+1,174", scored.CompanyScoreText(en));
            Assert.AreEqual("+1.174", scored.CompanyScoreText(tr));
            Assert.AreEqual("+1.174", scored.CompanyScoreText(de));
            Assert.AreEqual("+196", Result(196).CompanyScoreText(en));
            Assert.AreEqual("+0", Result(0).CompanyScoreText(en));

            var hidden = Result(MapDeliveryResult.NoCompanyScore);
            Assert.IsFalse(hidden.HasCompanyScore);
            Assert.AreEqual(LocalizedFormatting.Missing, hidden.CompanyScoreText(en));
            Assert.IsFalse(Result(-40).HasCompanyScore, "a negative value is no score");
            Assert.AreEqual(LocalizedFormatting.Missing, scored.CompanyScoreText(null));
        }

        [Test]
        public void ClaimResult_ReadsTheCompanyScoreDelta()
        {
            var claim = new Dictionary<string, object>
            {
                { "deliveryId", "d1" },
                { "status", "claimed" },
                {
                    "companyScore",
                    new Dictionary<string, object>
                    {
                        { "scoreVersion", 1 },
                        { "delta", 1174L },
                        { "deliveryPoints", 196 },
                        { "total", 1174 },
                        { "weekly", 1174 },
                        { "weekKey", "2026-W50" },
                        { "futureField", true }
                    }
                }
            };
            Assert.IsTrue(ClientReadParser.TryClaimCompanyScoreDelta(claim, out var delta));
            Assert.AreEqual(1174, delta);

            Assert.IsFalse(ClientReadParser.TryClaimCompanyScoreDelta(new Dictionary<string, object> { { "status", "claimed" } }, out delta));
            Assert.AreEqual(ClientCompanyScore.NoDelta, delta);
            Assert.IsFalse(ClientReadParser.TryClaimCompanyScoreDelta(
                new Dictionary<string, object> { { "companyScore", null } }, out _));
            Assert.IsFalse(ClientReadParser.TryClaimCompanyScoreDelta(
                new Dictionary<string, object> { { "companyScore", new Dictionary<string, object> { { "delta", "12" } } } }, out _));
            Assert.IsFalse(ClientReadParser.TryClaimCompanyScoreDelta(null, out _));
        }

        [Test]
        public void CompanyState_ReadsTheCompanyScore()
        {
            var state = Company();
            state["companyScore"] = Score(1174, 1174);
            Assert.IsTrue(ClientReadParser.TryCompany(state, out var company));
            Assert.IsTrue(company.HasCompany);
            var score = company.CompanyScore;
            Assert.IsTrue(score.Present);
            Assert.AreEqual(1174, score.Total);
            Assert.AreEqual(1174, score.Weekly);
            Assert.AreEqual("2026-W50", score.WeekKey);
            Assert.AreEqual("2026-12-06T21:00:00.000Z", score.WeekStartsAt);
            Assert.AreEqual("2026-12-13T21:00:00.000Z", score.WeekEndsAt);
            Assert.AreEqual(ClientCompanyScore.LeaderboardDeferred, score.Leaderboard);
            Assert.AreEqual(1, score.Deliveries, "the lifetime count the facility grows with");

            var fresh = Company();
            fresh["companyScore"] = Score(0, 0);
            Assert.IsTrue(ClientReadParser.TryCompany(fresh, out company));
            Assert.IsTrue(company.CompanyScore.Present, "a new player has a score of 0");
            Assert.AreEqual(0, company.CompanyScore.Total);
        }

        [Test]
        public void CompanyState_WithoutAValidScoreStillParses()
        {
            Assert.IsTrue(ClientReadParser.TryCompany(Company(), out var company), "economy not ready: no companyScore");
            Assert.IsFalse(company.CompanyScore.Present);

            var bad = Company();
            bad["companyScore"] = new Dictionary<string, object> { { "total", "1174" }, { "weekly", 3 } };
            Assert.IsTrue(ClientReadParser.TryCompany(bad, out company));
            Assert.IsFalse(company.CompanyScore.Present, "a text total is no score");

            var negative = Company();
            negative["companyScore"] = Score(-1, 0);
            Assert.IsTrue(ClientReadParser.TryCompany(negative, out company));
            Assert.IsFalse(company.CompanyScore.Present);

            var noWeekly = Company();
            noWeekly["companyScore"] = new Dictionary<string, object> { { "total", 10 } };
            Assert.IsTrue(ClientReadParser.TryCompany(noWeekly, out company));
            Assert.IsFalse(company.CompanyScore.Present);

            Assert.IsTrue(ClientReadParser.TryCompany(new Dictionary<string, object> { { "hasCompany", false } }, out company));
            Assert.IsFalse(company.HasCompany);
            Assert.IsFalse(company.CompanyScore.Present);
        }

        static MapDeliveryResult Result(int delta)
        {
            return new MapDeliveryResult(
                "d1", "c1", "ankara", "bursa", "timber", "150000", "LGC", 2,
                "2026-12-11T09:00:00.000Z", "2026-12-11T13:00:00.000Z", "2026-12-11T13:00:00.000Z",
                default, false, delta);
        }

        internal static Dictionary<string, object> Company()
        {
            return new Dictionary<string, object>
            {
                { "hasCompany", true },
                { "companyId", "company_1" },
                { "name", "Anka Lojistik" },
                { "bootstrapStatus", "ready" },
                { "economyReady", true }
            };
        }

        internal static Dictionary<string, object> Score(long total, long weekly)
        {
            return new Dictionary<string, object>
            {
                { "scoreVersion", 1 },
                { "total", total },
                { "weekly", weekly },
                { "weekKey", "2026-W50" },
                { "weekStartsAt", "2026-12-06T21:00:00.000Z" },
                { "weekEndsAt", "2026-12-13T21:00:00.000Z" },
                {
                    "components",
                    new Dictionary<string, object>
                    {
                        { "delivery", 196 }, { "progression", 882 }, { "assets", 0 },
                        { "finance", 96 }, { "reputation", 0 }, { "penalty", 0 }
                    }
                },
                { "deliveries", 1 },
                { "leaderboard", "deferred_v2_1" }
            };
        }
    }
}
