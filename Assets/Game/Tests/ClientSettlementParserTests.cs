using System.Collections.Generic;
using LogistiCore.Backend;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// getMyDeliveries items may carry the v2 `settlement` DTO (OPERATING_COST_CONTRACT). The parser
    /// reads it, tolerates its absence (v1) and unknown fields, drops a malformed DTO without failing
    /// the page, and still rejects rows with transportMode.
    /// </summary>
    public sealed class ClientSettlementParserTests
    {
        [Test]
        public void Deliveries_ReadTheSettlementDto()
        {
            var settlement = Settlement();
            settlement["futureField"] = "ignored";
            Assert.IsTrue(ClientReadParser.TryDeliveries(Page(Item("d1", "completed", settlement)), out var page));
            Assert.AreEqual(1, page.Items.Length);
            var s = page.Items[0].Settlement;
            Assert.IsTrue(s.Present);
            Assert.AreEqual(2, s.SettlementVersion);
            Assert.AreEqual("synthetic_net_v2", s.Policy);
            Assert.AreEqual("150000", s.GrossReward);
            Assert.AreEqual("20000", s.FuelCost);
            Assert.AreEqual("8000", s.DriverCost);
            Assert.AreEqual("2500", s.MaintenanceCost);
            Assert.AreEqual("0", s.TollCost);
            Assert.AreEqual("30500", s.TotalOperatingCosts);
            Assert.AreEqual("118000", s.NetReward);
            Assert.AreEqual("LGC", s.Currency);
            Assert.AreEqual(2, s.Scale);
            Assert.AreEqual("150000", page.Items[0].Reward, "reward keeps its gross meaning");
        }

        [Test]
        public void Deliveries_WithoutSettlementAreV1()
        {
            Assert.IsTrue(ClientReadParser.TryDeliveries(Page(Item("d1", "completed", null)), out var page));
            Assert.IsFalse(page.Items[0].Settlement.Present);

            var nulled = Item("d2", "completed", null);
            nulled["settlement"] = null;
            Assert.IsTrue(ClientReadParser.TryDeliveries(Page(nulled), out page));
            Assert.IsFalse(page.Items[0].Settlement.Present);
        }

        [Test]
        public void Deliveries_DropAMalformedSettlementButKeepThePage()
        {
            var missingNet = Settlement();
            missingNet.Remove("netReward");
            var badAmount = Settlement();
            badAmount["fuelCost"] = "12.5";
            var badCurrency = Settlement();
            badCurrency["currency"] = "LG";
            var noScale = Settlement();
            noScale.Remove("scale");
            var item = Item("d5", "completed", null);
            item["settlement"] = "not a map";
            Assert.IsTrue(ClientReadParser.TryDeliveries(
                Page(
                    Item("d1", "completed", missingNet),
                    Item("d2", "completed", badAmount),
                    Item("d3", "completed", badCurrency),
                    Item("d4", "completed", noScale),
                    item),
                out var page));
            Assert.AreEqual(5, page.Items.Length);
            for (var i = 0; i < page.Items.Length; i++)
                Assert.IsFalse(page.Items[i].Settlement.Present, page.Items[i].DeliveryId);
        }

        [Test]
        public void Deliveries_AcceptNumberAmountsAndStillRejectTransportMode()
        {
            var numbers = Settlement();
            numbers["grossReward"] = 150000L;
            numbers["tollCost"] = 0;
            Assert.IsTrue(ClientReadParser.TryDeliveries(Page(Item("d1", "completed", numbers)), out var page));
            Assert.IsTrue(page.Items[0].Settlement.Present);
            Assert.AreEqual("150000", page.Items[0].Settlement.GrossReward);
            Assert.AreEqual("0", page.Items[0].Settlement.TollCost);

            var road = Item("d2", "completed", Settlement());
            road["transportMode"] = "ROAD";
            Assert.IsFalse(ClientReadParser.TryDeliveries(Page(road), out _), "transportMode is still not a documented field");
        }

        internal static Dictionary<string, object> Settlement()
        {
            return new Dictionary<string, object>
            {
                { "settlementVersion", 2 },
                { "policy", "synthetic_net_v2" },
                { "grossReward", "150000" },
                { "fuelCost", "20000" },
                { "driverCost", "8000" },
                { "maintenanceCost", "2500" },
                { "tollCost", "0" },
                { "totalOperatingCosts", "30500" },
                { "netReward", "118000" },
                { "currency", "LGC" },
                { "scale", 2 }
            };
        }

        internal static Dictionary<string, object> Item(string id, string status, Dictionary<string, object> settlement)
        {
            var item = new Dictionary<string, object>
            {
                { "deliveryId", id },
                { "contractId", "contract_" + id },
                { "status", status },
                { "originCityId", "izmir" },
                { "destinationCityId", "ankara" },
                { "routeId", "route" },
                { "cargoId", "timber" },
                { "quantity", "2" },
                { "unit", "t" },
                {
                    "assets",
                    new List<object>
                    {
                        new Dictionary<string, object> { { "assetId", "starter_driver" }, { "kind", "driver" } },
                        new Dictionary<string, object> { { "assetId", "starter_truck" }, { "kind", "truck" } }
                    }
                },
                { "startedAt", "2026-10-20T12:00:00.000Z" },
                { "expectedArrivalAt", "2026-10-20T15:00:00.000Z" },
                { "arrivalReady", false },
                { "completedAt", status == "completed" ? "2026-10-20T15:00:00.000Z" : null },
                { "reward", "150000" },
                { "currency", "LGC" },
                { "scale", 2 }
            };
            if (settlement != null)
                item["settlement"] = settlement;
            return item;
        }

        internal static Dictionary<string, object> Page(params Dictionary<string, object>[] items)
        {
            var list = new List<object>();
            for (var i = 0; i < items.Length; i++)
                list.Add(items[i]);
            return new Dictionary<string, object> { { "items", list }, { "nextCursor", null } };
        }
    }
}
