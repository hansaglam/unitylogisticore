using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ6 on the client: the <c>route_choice_v2</c> settlement fields <c>speedPremiumBps</c> and <c>speedPremium</c>
    /// (absent on older terms) parsed and shown as a "Speed premium" line on each route option and on the delivery
    /// result; the client never computes the premium and never adds it (the backend's net already holds it).
    /// Single-route offers (<c>minRouteOptions: 1</c>) show their one route preselected and accept without a tap.
    /// Also guards the shape of the shared localization tables. The card and result card views are in
    /// <see cref="MapSpeedPremiumViewTests"/>.
    /// </summary>
    public sealed class MapSpeedPremiumTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(2532f, 1170f),
            new Vector2(1920f, 1080f),
            new Vector2(844f, 390f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(141f, 63f, 2250f, 1107f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(47f, 21f, 750f, 369f)
        };

        static readonly DateTime Start = new DateTime(2026, 12, 12, 9, 0, 0, DateTimeKind.Utc);

        DateTime _now;

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            _now = Start;
            MapDispatchDemo.UseClockForTests(() => _now);
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatch.ResetForTests();
            MapDispatchDemo.UseClockForTests(null);
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            MapRoadEventsStore.ClearDemo();
        }

        // --- parsing -------------------------------------------------------------------------------------------

        [Test]
        public void Settlement_ReadsTheSpeedPremiumWhenPresent()
        {
            var raw = ClientSettlementParserTests.Settlement();
            raw["speedPremiumBps"] = 978;
            raw["speedPremium"] = "29144";
            raw["netReward"] = "147144";
            Assert.IsTrue(ClientReadParser.TrySettlement(raw, out var s));
            Assert.AreEqual(978, s.SpeedPremiumBps);
            Assert.AreEqual("29144", s.SpeedPremium);
            Assert.AreEqual("147144", s.NetReward, "the net already includes the premium; nothing is added");

            var numbers = ClientSettlementParserTests.Settlement();
            numbers["speedPremiumBps"] = 1500L;
            numbers["speedPremium"] = 9000L;
            Assert.IsTrue(ClientReadParser.TrySettlement(numbers, out s));
            Assert.AreEqual(1500, s.SpeedPremiumBps);
            Assert.AreEqual("9000", s.SpeedPremium);

            var mapped = Map(raw);
            Assert.IsTrue(mapped.HasSpeedPremium);
            Assert.AreEqual(978, mapped.SpeedPremiumBps);
            Assert.AreEqual("29144", mapped.SpeedPremium);
            Assert.AreEqual("147144", mapped.NetReward);
        }

        [Test]
        public void Settlement_OlderTermsWithoutThePremiumStayAsTheyWere()
        {
            var absent = ClientSettlementParserTests.Settlement();
            Assert.IsTrue(ClientReadParser.TrySettlement(absent, out var s), "v3 terms have no premium fields");
            Assert.AreEqual(0, s.SpeedPremiumBps);
            Assert.AreEqual("", s.SpeedPremium);
            Assert.IsFalse(Map(absent).HasSpeedPremium);

            var bad = ClientSettlementParserTests.Settlement();
            bad["speedPremiumBps"] = "978";
            bad["speedPremium"] = "291.44";
            Assert.IsTrue(ClientReadParser.TrySettlement(bad, out s), "a bad premium hides only the premium");
            Assert.AreEqual(0, s.SpeedPremiumBps);
            Assert.AreEqual("", s.SpeedPremium);
            Assert.AreEqual("118000", s.NetReward);

            var negative = ClientSettlementParserTests.Settlement();
            negative["speedPremiumBps"] = -5;
            negative["speedPremium"] = "-5";
            Assert.IsTrue(ClientReadParser.TrySettlement(negative, out s));
            Assert.AreEqual(0, s.SpeedPremiumBps);
            Assert.AreEqual("", s.SpeedPremium);

            var zero = ClientSettlementParserTests.Settlement();
            zero["speedPremiumBps"] = 0;
            zero["speedPremium"] = "0";
            Assert.IsTrue(ClientReadParser.TrySettlement(zero, out s), "the shortest route has a zero premium");
            Assert.IsFalse(Map(zero).HasSpeedPremium, "a zero premium is not shown");
        }

        [Test]
        public void RouteOptions_CarryEachOptionsPremiumAndASingleOptionIsKept()
        {
            var fastest = Option("rt-06-38-fastest", "fastest");
            ((Dictionary<string, object>)fastest["settlement"])["speedPremiumBps"] = 978;
            ((Dictionary<string, object>)fastest["settlement"])["speedPremium"] = "29144";
            var options = MapRouteChoiceBridge.Options(ClientRouteChoiceParser.RouteOptions(new List<object>
            {
                Option("rt-06-38-shortest", "shortest"),
                fastest
            }));
            Assert.AreEqual(2, options.Length);
            Assert.IsFalse(options[0].Settlement.HasSpeedPremium, "no premium on the shortest route");
            Assert.IsTrue(options[1].Settlement.HasSpeedPremium);
            Assert.AreEqual("29144", options[1].Settlement.SpeedPremium);

            var single = ClientRouteChoiceParser.RouteOptions(new List<object> { Option("rt-06-18-shortest", "shortest") });
            Assert.AreEqual(1, single.Length, "İ6 slot 0 may offer one route");
        }

        // --- display -------------------------------------------------------------------------------------------

        [Test]
        public void OptionFacts_ShowThePremiumOnlyWhenTheBackendSentOne()
        {
            var en = CultureInfo.GetCultureInfo("en-US");
            var with = RouteOption(new MapDeliverySettlement("298000", "86500", "46000", "19000", "45800", "197300", "129844", "LGC", 2, 0, "", 978, "29144"));
            var facts = MapDispatchCopy.OptionFacts(with, en, "Toll {0}", "Net {0}", "Pass", false, "Speed premium {0}");
            StringAssert.EndsWith("\nSpeed premium +291.44 LGC", facts, "the premium has its own line");
            StringAssert.Contains("Net 1,298.44 LGC", facts, "the net is the backend's, premium included");

            var without = RouteOption(new MapDeliverySettlement("298000", "80000", "47500", "17500", "0", "145000", "153000", "LGC", 2));
            StringAssert.DoesNotContain("Speed premium", MapDispatchCopy.OptionFacts(without, en, "Toll {0}", "Net {0}", "Pass", false, "Speed premium {0}"));
            StringAssert.DoesNotContain("Speed premium", MapDispatchCopy.OptionFacts(with, en, "Toll {0}", "Net {0}", "Pass", false), "no format, no line");
        }

        [Test]
        public void Result_ShowsThePremiumOnlyWhenAboveZero()
        {
            var en = CultureInfo.GetCultureInfo("en-US");
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            var with = Result("d1", 978, "29144");
            Assert.IsTrue(with.HasSpeedPremium);
            Assert.AreEqual("+291.44 LGC", with.SpeedPremiumText(en));
            Assert.AreEqual("+9.8%", with.SpeedPremiumShareText(en));
            Assert.AreEqual("+%9,8", with.SpeedPremiumShareText(tr));
            Assert.AreEqual("+15%", Result("d1", 1500, "1").SpeedPremiumShareText(en));
            Assert.AreEqual("164844", with.Settlement.NetReward, "the headline stays the backend's net");
            Assert.AreEqual(MapDeliveryResult.MoneyText("164844", "LGC", 2, en), with.HeadlineText(en));
            Assert.AreEqual("", Result("d2", 0, "500").SpeedPremiumShareText(en), "no share without the backend's bps");
            Assert.IsFalse(Result("d3", 978, "0").HasSpeedPremium, "a zero premium is hidden");
            Assert.IsFalse(Result("d4", 0, "").HasSpeedPremium, "older terms have none");
            Assert.AreEqual(LocalizedFormatting.Missing, Result("d4", 0, "").SpeedPremiumText(en));
            var v1 = new MapDeliveryResult("d5", "c", "izmir", "ankara", "timber", "150000", "LGC", 2, "", "", "");
            Assert.IsFalse(v1.HasSpeedPremium);
        }

        [Test]
        public void ResultLayout_FitsThePremiumRowUnderTheTollAndAboveTheBonus()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                var viewport = new Rect(Safes[s].x, Safes[s].y + h * 0.12f, Safes[s].width, Safes[s].height * 0.7f);
                var point = MapCommandLayout.PointScale(w, h);
                var plain = MapContractResultLayout.Evaluate(viewport, w, h, true, false);
                var both = MapContractResultLayout.Evaluate(viewport, w, h, true, false, true, true);
                var premium = MapContractResultLayout.Evaluate(viewport, w, h, true, false, false, true);
                Assert.IsTrue(both.HasBonus && both.HasPremium, label);
                Assert.IsTrue(premium.HasPremium && !premium.HasBonus, label);
                var margin = MapContractResultLayout.MarginPoints * point;
                var room = viewport.height - margin * 2f;
                Assert.AreEqual(
                    Mathf.Min(plain.Card.height + 2f * MapContractResultLayout.RowPoints * point, room),
                    both.Card.height,
                    0.01f,
                    label + " two more rows, or the whole viewport on a short screen");
                if (plain.Card.height + 2f * MapContractResultLayout.RowPoints * point <= room)
                    Assert.AreEqual(plain.CostRow(0).height, both.CostRow(0).height, 0.01f, label + " rows keep their height");
                Assert.IsTrue(ShellFrameLayout.Contains(viewport, both.Card), label + " the taller card stays in the viewport");
                Assert.IsFalse(both.Breakdown.Overlaps(both.Button), label);
                var rows = new List<Rect>();
                for (var i = 0; i < MapContractResultLayout.CostRows; i++)
                    rows.Add(both.CostRow(i));
                rows.Add(both.PremiumRow);
                rows.Add(both.BonusRow);
                for (var i = 0; i < rows.Count; i++)
                {
                    Assert.IsTrue(ShellFrameLayout.Contains(both.Breakdown, rows[i]), label + " row " + i);
                    Assert.GreaterOrEqual(rows[i].height, MapContractResultLayout.RowType * 1.2f * point - 0.5f, label + " row " + i + " holds a line");
                    for (var j = i + 1; j < rows.Count; j++)
                        Assert.IsFalse(rows[i].Overlaps(rows[j]), label + " rows " + i + "/" + j);
                }

                Assert.Less(both.PremiumRow.yMax, both.CostRow(3).yMax, label + " premium under the toll");
                Assert.Less(both.BonusRow.yMax, both.PremiumRow.yMax, label + " bonus under the premium");
                Assert.Less(premium.PremiumRow.yMax, premium.CostRow(3).yMax, label);
                Assert.IsFalse(MapContractResultLayout.Evaluate(viewport, w, h, false, false, false, true).HasPremium, label + " no premium without a breakdown");
            }
        }

        // --- single-route offers -------------------------------------------------------------------------------

        [Test]
        public void SingleRoute_IsPreselectedAndAcceptsWithoutAChoice()
        {
            MapDispatchDemo.Begin();
            Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobCankiri, out var item));
            Assert.AreEqual(1, item.RouteOptions.Length);
            Assert.IsTrue(item.HasSingleRoute);
            Assert.IsTrue(item.HasRouteChoice, "the route step still shows");
            Assert.AreEqual("rt-06-18-shortest", MapDispatch.ChosenRoute(item), "the only route is picked already");
            Assert.AreEqual(0, MapDispatch.ChosenIndex(item));
            Assert.IsTrue(MapDispatch.RouteReady(item));

            var source = new RecordingSource();
            MapDispatch.UseSourceForTests(source);
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobCankiri), "accept works without a tap");
            Assert.AreEqual("accept:" + MapDispatchDemo.JobCankiri + ":rt-06-18-shortest", source.Last, "only the id travels");
            Assert.AreEqual(1, source.Calls);
        }

        [Test]
        public void SingleRoute_DemoRunsFromAcceptToArrivalWithoutReroutes()
        {
            MapDispatchDemo.Begin();
            Assert.IsTrue(MapDispatch.TryAccept(MapDispatchDemo.JobCankiri));
            Assert.AreEqual("acceptContract:" + MapDispatchDemo.JobCankiri + ":rt-06-18-shortest", MapDispatchDemo.LastIntent);
            Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobCankiri, out var accepted));
            Assert.AreEqual(MapJobContractStatus.Accepted, accepted.ContractStatus);
            MapJobsEquipmentSelection.Sync(accepted, MapDispatch.Jobs, MapDispatch.Fleet);
            Assert.IsTrue(MapDispatch.TryStart(MapDispatchDemo.JobCankiri));
            var delivery = MapDispatch.Road.Items[0];
            Assert.AreEqual(0, delivery.Plan.RerouteOptions.Length, "no other route to change to");
            Assert.IsFalse(MapDispatch.CanReroute(delivery));
        }

        [Test]
        public void Demo_HasOnePremiumExampleAndOneSingleRouteJob()
        {
            MapDispatchDemo.Begin();
            Assert.AreEqual(5, MapDispatch.Jobs.Items.Length);
            Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobKayseri, out var kayseri));
            Assert.IsFalse(kayseri.RouteOptions[0].Settlement.HasSpeedPremium, "shortest: no premium");
            var fastest = kayseri.RouteOptions[1].Settlement;
            Assert.IsTrue(fastest.HasSpeedPremium);
            Assert.AreEqual(978, fastest.SpeedPremiumBps);
            Assert.AreEqual("29144", fastest.SpeedPremium);
            Assert.AreEqual("129844", fastest.NetReward, "a constant, premium already inside, as the backend sends it");
            var premiums = 0;
            for (var i = 0; i < MapDispatch.Jobs.Items.Length; i++)
            {
                var options = MapDispatch.Jobs.Items[i].RouteOptions;
                for (var j = 0; j < options.Length; j++)
                {
                    if (options[j].Settlement.HasSpeedPremium)
                        premiums++;
                }
            }

            Assert.AreEqual(1, premiums, "one premium example");
            Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobCankiri, out var cankiri));
            Assert.AreEqual("tr-06-ankara", cankiri.OriginCityId);
            Assert.AreEqual(132, cankiri.DistanceKm);
            Assert.AreEqual(4, MapCityPanelModel.Offers(MapDispatch.Jobs, "tr-06-ankara").Count);
        }

        // --- keys and tables -----------------------------------------------------------------------------------

        [Test]
        public void Keys_HaveEnglishTurkishAndGermanInCodeAndInTheTableFiles()
        {
            string[] keys = { OpsContent.RouteSpeedPremium, OpsContent.RouteOnly, OpsContent.ResultSpeedPremium, OpsContent.ResultSpeedPremiumShare };
            var folder = Path.Combine("Assets", "Game", "Localization", "Tables");
            var shared = File.ReadAllLines(Path.Combine(folder, "Ops Shared Data.asset"));
            string[] tables =
            {
                File.ReadAllText(Path.Combine(folder, "Ops_en.asset")).Replace("\r\n", "\n"),
                File.ReadAllText(Path.Combine(folder, "Ops_tr.asset")).Replace("\r\n", "\n"),
                File.ReadAllText(Path.Combine(folder, "Ops_de.asset")).Replace("\r\n", "\n")
            };
            for (var k = 0; k < keys.Length; k++)
            {
                CollectionAssert.Contains(OpsContent.Keys, keys[k]);
                var found = false;
                for (var i = 0; i < OpsContent.Lines.Length; i++)
                {
                    var line = OpsContent.Lines[i];
                    if (line.Key != keys[k])
                        continue;
                    found = true;
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line.English), keys[k]);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line.Turkish), keys[k]);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line.German), keys[k]);
                }

                Assert.IsTrue(found, keys[k]);
                var at = Array.IndexOf(shared, "    m_Key: " + keys[k]);
                Assert.Greater(at, 0, keys[k] + " in the shared table");
                var id = shared[at - 1].Trim();
                StringAssert.StartsWith("- m_Id: ", id, keys[k]);
                for (var l = 0; l < tables.Length; l++)
                    StringAssert.Contains(id + "\n    m_Localized: ", tables[l], keys[k] + " in table " + l);
            }
        }

        /// <summary>
        /// Every entry of the shared key tables is one well-formed four-line block (id, key, metadata, items). Two
        /// earlier hand edits nested an entry inside its neighbour; Unity cannot read such a table.
        /// </summary>
        [Test]
        public void SharedTables_EveryEntryIsWellFormed()
        {
            string[] names = { "Foundation Shared Data.asset", "Map Shared Data.asset", "Ops Shared Data.asset" };
            var folder = Path.Combine("Assets", "Game", "Localization", "Tables");
            for (var n = 0; n < names.Length; n++)
            {
                var lines = File.ReadAllLines(Path.Combine(folder, names[n]));
                var start = Array.IndexOf(lines, "  m_Entries:");
                Assert.GreaterOrEqual(start, 0, names[n]);
                var i = start + 1;
                var count = 0;
                var ids = new HashSet<string>();
                while (i < lines.Length && lines[i].StartsWith("  - m_Id: ", StringComparison.Ordinal))
                {
                    var at = names[n] + " line " + (i + 1);
                    Assert.IsTrue(ids.Add(lines[i]), at + " duplicate id");
                    StringAssert.StartsWith("    m_Key: ", lines[i + 1], at);
                    Assert.AreEqual("    m_Metadata:", lines[i + 2], at);
                    StringAssert.StartsWith("      m_Items:", lines[i + 3], at);
                    i += 4;
                    while (i < lines.Length && lines[i].StartsWith("      - ", StringComparison.Ordinal))
                        i++;
                    count++;
                }

                Assert.Greater(count, 0, names[n]);
                Assert.AreEqual("  m_Metadata:", lines[i], names[n] + " line " + (i + 1) + " ends the entries");
            }
        }

        // --- helpers -------------------------------------------------------------------------------------------

        static MapJobsItem Job(string id)
        {
            Assert.IsTrue(MapDispatch.Jobs.TryGet(id, out var item), id);
            return item;
        }

        static MapDeliverySettlement Map(Dictionary<string, object> raw)
        {
            Assert.IsTrue(ClientReadParser.TrySettlement(raw, out var s));
            return MapRouteChoiceBridge.Option(new ClientRouteOption(
                "rt-06-38-fastest", "fastest", new[] { "tr-06-ankara", "tr-38-kayseri" }, new[] { "e-a" },
                384, 229, false, 296, 177600, 21, s, null)).Settlement;
        }

        static MapRouteOption RouteOption(MapDeliverySettlement settlement)
        {
            return new MapRouteOption(
                "rt-06-38-fastest",
                MapRouteKind.Fastest,
                new MapRouteRef(new[] { "tr-06-ankara", "tr-38-kayseri" }, new[] { "e-a" }),
                384,
                229,
                false,
                296,
                177600,
                21,
                settlement,
                null);
        }

        static MapDeliveryResult Result(string id, int premiumBps, string premium, int bonusBps = 0, string bonus = "")
        {
            return new MapDeliveryResult(
                id,
                "contract_" + id,
                "tr-06-ankara",
                "tr-38-kayseri",
                "lc_dev_general_freight_v1",
                "298000",
                "LGC",
                2,
                "2026-12-12T09:00:00.000Z",
                "2026-12-12T09:03:00.000Z",
                "2026-12-12T09:03:00.000Z",
                new MapDeliverySettlement("298000", "86500", "46000", "19000", "45800", "197300", "164844", "LGC", 2, bonusBps, bonus, premiumBps, premium));
        }

        static Dictionary<string, object> Option(string routeId, string kind)
        {
            return new Dictionary<string, object>
            {
                { "routeId", routeId },
                { "kind", kind },
                { "nodeIds", new List<object> { "tr-06-ankara", "tr-38-kayseri" } },
                { "edgeIds", new List<object> { "e-a" } },
                { "distanceKm", 355 },
                { "motorwayKm", 0 },
                { "mountainPass", false },
                { "driveMinutes", 306 },
                { "durationMs", 244800 },
                { "xp", 22 },
                { "settlement", ClientSettlementParserTests.Settlement() },
                { "activeEventIds", new List<object>() }
            };
        }

        sealed class RecordingSource : IMapDispatchSource
        {
            public int Calls;
            public string Last = "";

            public bool IsDemo => false;

            public void Accept(string contractId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                Last = "accept:" + contractId + ":" + routeId;
                done(MapDispatchResult.Success());
            }

            public void Start(string contractId, string truckId, string driverId, string trailerId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                Last = "start:" + contractId + ":" + routeId;
                done(MapDispatchResult.Success());
            }

            public void Reroute(string deliveryId, string routeId, Action<MapDispatchResult> done)
            {
                Calls++;
                Last = "reroute:" + deliveryId + ":" + routeId;
                done(MapDispatchResult.Success());
            }
        }
    }
}
