using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Map;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// FB12: a recorded <c>getMyContracts</c> / <c>getMyWarehouse</c> page in the emulator's shape
    /// (<c>lc_dev_contract_v7</c>: mostly single-route offers, one with two routes; quantities in kg as decimal
    /// strings with <c>unit:"kg"</c>; the FB12 cargo ids; each route option's settlement with the warehouse bonus),
    /// put through <see cref="ClientReadParser"/> and <see cref="ClientStoreBridge"/> exactly as the client reads a
    /// real session. Tests see the data the player sees, not hand-made read models.
    /// </summary>
    static class Fb12OfferFixture
    {
        public const string Origin = "tr-06-ankara";

        /// <summary>The FB12 cargo ids and their names in en, tr and de (as agreed with the backend).</summary>
        public static readonly string[][] Cargo =
        {
            new[] { "lc_cargo_general_v1", "General cargo", "Genel yük", "Stückgut" },
            new[] { "lc_cargo_textiles_v1", "Textiles", "Tekstil", "Textilien" },
            new[] { "lc_cargo_machinery_v1", "Machine parts", "Makine parçası", "Maschinenteile" },
            new[] { "lc_cargo_building_v1", "Building materials", "Yapı malzemesi", "Baustoffe" },
            new[] { "lc_cargo_furniture_v1", "Furniture", "Mobilya", "Möbel" },
            new[] { "lc_cargo_frozen_food_v1", "Frozen food", "Dondurulmuş gıda", "Tiefkühlkost" },
            new[] { "lc_cargo_fresh_produce_v1", "Fresh produce", "Taze meyve-sebze", "Frisches Obst und Gemüse" },
            new[] { "lc_cargo_dairy_v1", "Dairy", "Süt ürünleri", "Milchprodukte" },
            new[] { "lc_cargo_pharma_v1", "Medicines", "İlaç", "Arzneimittel" }
        };

        /// <summary>Five open offers leaving Ankara (four cards and "+1 more"), long names and both bonus shares.</summary>
        public static MapJobsSnapshot AnkaraOffers()
        {
            var page = Page(
                Offer("c-fb12-erzurum", "tr-25-erzurum", "25", "lc_cargo_fresh_produce_v1", "14500", "1284000", true,
                    Option("rt-06-25-shortest", "shortest", 876, 41520000, "1284000", "1001000", 500)),
                Offer("c-fb12-gaziantep", "tr-27-gaziantep", "27", "lc_cargo_building_v1", "22000", "1102500", false,
                    Option("rt-06-27-shortest", "shortest", 707, 33480000, "1102500", "905200", 1500)),
                Offer("c-fb12-kahramanmaras", "tr-46-kahramanmaras", "46", "lc_cargo_machinery_v1", "9800", "998000", false,
                    Option("rt-06-46-shortest", "shortest", 597, 28800000, "998000", "811000", 1500),
                    Option("rt-06-46-fastest", "fastest", 640, 25560000, "998000", "802400", 1500)),
                Offer("c-fb12-afyon", "tr-03-afyonkarahisar", "03", "lc_cargo_pharma_v1", "3200", "604000", true,
                    Option("rt-06-03-shortest", "shortest", 256, 12240000, "604000", "486300", 500)),
                Offer("c-fb12-sanliurfa", "tr-63-sanliurfa", "63", "lc_cargo_textiles_v1", "850", "890000", false,
                    Option("rt-06-63-shortest", "shortest", 845, 40320000, "890000", "702100", 1500)));
            Assert.IsTrue(ClientReadParser.TryContracts(page, out var parsed), "the recorded page parses");
            var jobs = ClientStoreBridge.Jobs(parsed);
            Assert.AreEqual(MapJobsStatus.Ready, jobs.Status);
            Assert.AreEqual(5, jobs.Items.Length);
            return jobs;
        }

        /// <summary>
        /// FB13: the two longest destinations leaving Ankara, both with or both without cold cargo (the snowflake):
        /// Afyonkarahisar with a single route ("Tek rota") and Kahramanmaraş with two ("2 rota"), the longest reward
        /// and duration copy of the page, read like the emulator's.
        /// </summary>
        public static MapJobsSnapshot LongDestinations(bool cold)
        {
            var page = Page(
                Offer("c-fb13-afyon", "tr-03-afyonkarahisar", "03", cold ? "lc_cargo_pharma_v1" : "lc_cargo_textiles_v1", "3200", "1604000", cold,
                    Option("rt-06-03-shortest", "shortest", 256, 12240000, "1604000", "1486300", cold ? 500 : 1500)),
                Offer("c-fb13-kahramanmaras", "tr-46-kahramanmaras", "46", cold ? "lc_cargo_dairy_v1" : "lc_cargo_machinery_v1", "9800", "11998000", cold,
                    Option("rt-06-46-shortest", "shortest", 597, 28800000, "11998000", "11811000", cold ? 500 : 1500),
                    Option("rt-06-46-fastest", "fastest", 640, 25560000, "11998000", "11802400", cold ? 500 : 1500)));
            Assert.IsTrue(ClientReadParser.TryContracts(page, out var parsed), "the recorded page parses");
            var jobs = ClientStoreBridge.Jobs(parsed);
            Assert.AreEqual(MapJobsStatus.Ready, jobs.Status);
            Assert.AreEqual(2, jobs.Items.Length);
            return jobs;
        }

        /// <summary>
        /// fb14: a city with two open offers (Kayseri → Sivas with two routes, Kayseri → Nevşehir cold with one), read
        /// like the emulator's; the player has no warehouse there.
        /// </summary>
        public const string TwoOfferOrigin = "tr-38-kayseri";

        public static MapJobsSnapshot TwoOffers()
        {
            var page = Page(
                OfferFrom(TwoOfferOrigin, "38", "c-fb14-sivas", "tr-58-sivas", "58", "lc_cargo_furniture_v1", "16500", "742000", false,
                    Option("rt-38-58-shortest", "shortest", 196, 9720000, "742000", "598000", 0),
                    Option("rt-38-58-fastest", "fastest", 214, 8460000, "742000", "590400", 0)),
                OfferFrom(TwoOfferOrigin, "38", "c-fb14-nevsehir", "tr-50-nevsehir", "50", "lc_cargo_dairy_v1", "12400", "418000", true,
                    Option("rt-38-50-shortest", "shortest", 81, 4320000, "418000", "331500", 0)));
            Assert.IsTrue(ClientReadParser.TryContracts(page, out var parsed), "the recorded page parses");
            var jobs = ClientStoreBridge.Jobs(parsed);
            Assert.AreEqual(MapJobsStatus.Ready, jobs.Status);
            Assert.AreEqual(2, jobs.Items.Length);
            return jobs;
        }

        /// <summary>One open offer with <paramref name="cargoId"/> and <paramref name="kilograms"/>, read like the emulator's.</summary>
        public static MapJobsSnapshot OneOffer(string contractId, string cargoId, string kilograms, bool cold, string status = "offered")
        {
            var offer = Offer(contractId, "tr-25-erzurum", "25", cargoId, kilograms, "1284000", cold,
                Option("rt-06-25-shortest", "shortest", 876, 41520000, "1284000", "1001000", cold ? 500 : 1500));
            offer["status"] = status;
            if (status == "accepted")
                offer["acceptedAt"] = "2026-12-14T09:00:00.000Z";
            Assert.IsTrue(ClientReadParser.TryContracts(Page(offer), out var parsed), "the recorded page parses");
            return ClientStoreBridge.Jobs(parsed);
        }

        /// <summary>
        /// fb15: puts <paramref name="jobs"/> on the map as a test override. A page read through
        /// <see cref="ClientStoreBridge"/> is a trusted (non-synthetic) snapshot, and <see cref="MapJobsStore.Override"/>
        /// silently ignores those (only fixtures may override a live session), so the fb12–fb14 panels drew no cards
        /// and "Warehouse status isn't loaded" in the owner's run. The same items, marked as a fixture; the override
        /// also wins over any live emulator data this editor holds, so the result does not depend on test order.
        /// </summary>
        public static void Show(MapJobsSnapshot jobs)
        {
            MapJobsStore.Override(new MapJobsSnapshot(jobs.Status, jobs.Items, jobs.SelectedId, jobs.Category, true));
            Assert.IsTrue(MapJobsStore.HasOverride, "the offers are on the map");
            Assert.AreEqual(jobs.Items.Length, MapJobsStore.Current.Items.Length, "the offers are on the map");
        }

        /// <summary>fb15: <see cref="AnkaraWarehouse"/> on the map as a test override (see <see cref="Show"/>).</summary>
        public static void ShowAnkaraWarehouse()
        {
            var warehouse = AnkaraWarehouse();
            MapWarehouseStore.Override(new MapWarehouseSnapshot(warehouse.Status, warehouse.Items, warehouse.SelectedId, true));
            Assert.IsTrue(MapWarehouseStore.HasOverride, "the warehouse is on the map");
            Assert.AreEqual(MapWarehouseStatus.Ready, MapWarehouseStore.Current.Status, "the warehouse is on the map");
        }

        /// <summary>The player's warehouse in Ankara, read like <c>getMyWarehouse</c>.</summary>
        public static MapWarehouseSnapshot AnkaraWarehouse()
        {
            var row = new Dictionary<string, object>
            {
                { "warehouseId", "wh-fb12-ankara" },
                { "catalogId", "lc_tr_facility_v1" },
                { "catalogVersion", "v1" },
                { "cityId", Origin },
                { "type", "facility" },
                { "level", 1 },
                { "status", "operational" },
                { "capacityModelId", "lc_capacity_v1" },
                { "capacityUnits", "2" },
                { "usedCapacity", "0" }
            };
            var result = new Dictionary<string, object>
            {
                { "items", new List<object> { row } },
                { "hasCompany", true },
                { "economyReady", true },
                { "nextCursor", null }
            };
            Assert.IsTrue(ClientReadParser.TryWarehouse(result, out var parsed), "the recorded warehouse parses");
            return ClientStoreBridge.Warehouse(parsed);
        }

        static Dictionary<string, object> Page(params Dictionary<string, object>[] items)
        {
            var list = new List<object>();
            for (var i = 0; i < items.Length; i++)
                list.Add(items[i]);
            return new Dictionary<string, object> { { "items", list }, { "nextCursor", null } };
        }

        static Dictionary<string, object> Offer(
            string id,
            string destination,
            string plate,
            string cargoId,
            string kilograms,
            string reward,
            bool cold,
            params Dictionary<string, object>[] options)
        {
            return OfferFrom(Origin, "06", id, destination, plate, cargoId, kilograms, reward, cold, options);
        }

        static Dictionary<string, object> OfferFrom(
            string origin,
            string originPlate,
            string id,
            string destination,
            string plate,
            string cargoId,
            string kilograms,
            string reward,
            bool cold,
            params Dictionary<string, object>[] options)
        {
            var routeOptions = new List<object>();
            for (var i = 0; i < options.Length; i++)
                routeOptions.Add(options[i]);
            var first = options[0];
            return new Dictionary<string, object>
            {
                { "contractId", id },
                { "status", "offered" },
                { "expired", false },
                { "originCityId", origin },
                { "destinationCityId", destination },
                { "routeId", "lc_tr_route_" + originPlate + "_" + plate },
                { "cargoId", cargoId },
                { "quantity", kilograms },
                { "unit", "kg" },
                { "reward", reward },
                { "currency", "LGC" },
                { "scale", 2 },
                { "requirements", new Dictionary<string, object> { { "truck", "road_truck" }, { "driver", "road_license" }, { "trailer", cold ? "reefer" : null } } },
                { "candidateAssets", new List<object>
                    {
                        new Dictionary<string, object> { { "assetId", "starter_driver" }, { "kind", "driver" } },
                        new Dictionary<string, object> { { "assetId", "starter_truck" }, { "kind", "truck" } }
                    }
                },
                { "coldChain", cold },
                { "minLevel", 1 },
                { "configVersion", "lc_dev_contract_v7" },
                { "logisticsVersion", "tr_road_network_v3" },
                { "economyVersion", "lc_dev_economy_v6" },
                { "distance", first["distanceKm"] },
                { "routeOptions", routeOptions },
                { "selectedRouteId", null },
                { "expiresAt", "2026-12-14T10:20:00.000Z" },
                { "acceptedAt", null }
            };
        }

        static Dictionary<string, object> Option(string routeId, string kind, int km, long durationMs, string gross, string net, int bonusBps)
        {
            var parts = routeId.Split('-');
            return new Dictionary<string, object>
            {
                { "routeId", routeId },
                { "kind", kind },
                { "nodeIds", new List<object> { "tr-" + parts[1] + "-a", "tr-" + parts[2] + "-b" } },
                { "edgeIds", new List<object> { "e-" + parts[1] + "-" + parts[2] } },
                { "distanceKm", km },
                { "motorwayKm", km / 2 },
                { "mountainPass", false },
                { "driveMinutes", (int)(durationMs / 60000L) },
                { "durationMs", durationMs },
                { "xp", km / 20 },
                { "activeEventIds", new List<object>() },
                { "settlement", new Dictionary<string, object>
                    {
                        { "settlementVersion", 3 },
                        { "policy", "lc_dev_settlement_v3" },
                        { "grossReward", gross },
                        { "fuelCost", "120000" },
                        { "driverCost", "60000" },
                        { "maintenanceCost", "20000" },
                        { "tollCost", "0" },
                        { "totalOperatingCosts", "200000" },
                        { "netReward", net },
                        { "currency", "LGC" },
                        { "scale", 2 },
                        { "warehouseBonusBps", bonusBps },
                        { "warehouseBonus", "100000" }
                    }
                }
            };
        }
    }
}
