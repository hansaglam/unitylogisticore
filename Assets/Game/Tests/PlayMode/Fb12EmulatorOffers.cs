using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Map;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner test fb12 (integration 5e48160, emulator): the getMyContracts result the big job screen opened on, in the
    /// shape the backend's <c>contractDto</c> (contractModel.ts, lc_dev_contract_v7) writes it and the Functions SDK
    /// hands it to the client: string amounts, <c>long</c> numbers, lists of objects, unknown fields the client ignores
    /// (requirements, versions). Ankara → Manisa is a single-route offer of 602 km, net 5.196 LGC, as the owner saw it;
    /// a cold single-route offer to Kahramanmaraş (the longest city name in reach) and a two-route offer sit beside it.
    /// Read through <see cref="ClientReadParser.TryContracts"/> and <see cref="ClientStoreBridge.Jobs"/>, as the
    /// emulator read is.
    /// </summary>
    public static class Fb12EmulatorOffers
    {
        public const string Manisa = "6f1c2b8e0a7d4c39b5e2f6a1d8c3b7e4a9f0c1d2e3b4a5968778695a4b3c2d1e";
        public const string Kahramanmaras = "a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b4c5d6e7f8091";
        public const string Izmir = "0d1e2f3a4b5c6d7e8f9011223344556677889900aabbccddeeff001122334455";
        public const string ManisaRoute = "rt-06-45-shortest";
        public const int ManisaKm = 602;

        /// <summary>fb13: Kahramanmaraş → Afyonkarahisar, the two longest city names in reach on one job.</summary>
        public const string KahramanmarasAfyon = "b7c8d9e0f1a2b3c4d5e6f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b4c";
        public const int KahramanmarasAfyonKm = 871;

        /// <summary>The read's <c>result</c>: the three offers; they end 18 minutes from now (a pool lives 20).</summary>
        /// <summary>FB12 (lc_dev_contract_v8): every cargo id the backend sends; the client keys them under ops.jobs.cargo.*.</summary>
        public static readonly string[] CargoIds =
        {
            "lc_cargo_general_v1", "lc_cargo_textiles_v1", "lc_cargo_machinery_v1", "lc_cargo_building_v1",
            "lc_cargo_furniture_v1", "lc_cargo_frozen_food_v1", "lc_cargo_fresh_produce_v1", "lc_cargo_dairy_v1",
            "lc_cargo_pharma_v1"
        };

        public static Dictionary<string, object> Page()
        {
            return Page("lc_dev_general_freight_v1", "18000");
        }

        /// <summary>The same page with every offer carrying <paramref name="cargoId"/> and <paramref name="kilograms"/>.</summary>
        public static Dictionary<string, object> Page(string cargoId, string kilograms)
        {
            var page = Build();
            foreach (Dictionary<string, object> row in (List<object>)page["items"])
            {
                row["cargoId"] = cargoId;
                row["quantity"] = kilograms;
            }

            return page;
        }

        static Dictionary<string, object> Build()
        {
            var expires = DateTime.UtcNow.AddMinutes(18).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            return Map(
                "items", new List<object>
                {
                    Offer(Manisa, "tr-45-manisa", false, "689000", expires, ManisaKm, Option(
                        ManisaRoute, "shortest",
                        new[] { "tr-06-ankara", "tr-j-sivrihisar", "tr-03-afyonkarahisar", "tr-64-usak", "tr-45-manisa" },
                        new[] { "e-06-sivrihisar", "e-sivrihisar-03", "e-64-03", "e-45-64" },
                        602, 0, 431, 344800, 46, Settlement("689000", "102600", "51700", "15100", "0", "169400", 0, "0", "519600", 0, "0"))),
                    Offer(Kahramanmaras, "tr-46-kahramanmaras", true, "742000", expires, 620, Option(
                        "rt-06-46-shortest", "shortest",
                        new[] { "tr-06-ankara", "tr-71-kirikkale", "tr-40-kirsehir", "tr-50-nevsehir", "tr-38-kayseri", "tr-46-kahramanmaras" },
                        new[] { "e-06-71", "e-71-40", "e-50-40", "e-50-38", "e-38-46" },
                        620, 0, 468, 374400, 48, Settlement("742000", "105600", "56200", "15500", "0", "177300", 500, "28235", "592935", 0, "0"))),
                    Offer(Izmir, "tr-35-izmir", false, "702000", expires, 646,
                        Option("rt-06-35-shortest", "shortest",
                            new[] { "tr-06-ankara", "tr-j-sivrihisar", "tr-03-afyonkarahisar", "tr-64-usak", "tr-45-manisa", "tr-35-izmir" },
                            new[] { "e-06-sivrihisar", "e-sivrihisar-03", "e-64-03", "e-45-64", "e-45-35" },
                            646, 44, 452, 361600, 49, Settlement("702000", "110100", "54200", "16200", "4000", "184500", 0, "0", "517500", 0, "0")),
                        Option("rt-06-35-fastest", "fastest",
                            new[] { "tr-06-ankara", "tr-j-sivrihisar", "tr-03-afyonkarahisar", "tr-64-usak", "tr-45-manisa", "tr-35-izmir" },
                            new[] { "e-06-sivrihisar", "e-sivrihisar-03", "e-64-03", "e-45-64", "e-45-35" },
                            652, 120, 418, 334400, 49, Settlement("702000", "111200", "50100", "16300", "9000", "186600", 0, "0", "522265", 978, "6865")))
                },
                "nextCursor", null);
        }

        /// <summary>
        /// fb13: <see cref="Page()"/> plus a single-route offer from Kahramanmaraş to Afyonkarahisar (listed in
        /// Kahramanmaraş's city panel), the longest job name the phone head has to hold.
        /// </summary>
        public static Dictionary<string, object> LongNamesPage()
        {
            var page = Page();
            var expires = DateTime.UtcNow.AddMinutes(18).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            var row = Offer(KahramanmarasAfyon, "tr-03-afyonkarahisar", false, "1042000", expires, KahramanmarasAfyonKm, Option(
                "rt-46-03-shortest", "shortest",
                new[] { "tr-46-kahramanmaras", "tr-38-kayseri", "tr-50-nevsehir", "tr-40-kirsehir", "tr-71-kirikkale", "tr-06-ankara", "tr-j-sivrihisar", "tr-03-afyonkarahisar" },
                new[] { "e-38-46", "e-50-38", "e-50-40", "e-71-40", "e-06-71", "e-06-sivrihisar", "e-sivrihisar-03" },
                KahramanmarasAfyonKm, 0, 642, 513600, 66, Settlement("1042000", "148200", "79900", "21800", "0", "249900", 0, "0", "792100", 0, "0")));
            row["originCityId"] = "tr-46-kahramanmaras";
            row["routeId"] = "tr-46-kahramanmaras-tr-03-afyonkarahisar";
            ((List<object>)page["items"]).Add(row);
            return page;
        }

        /// <summary>The same Manisa offer after acceptContract (the trusted read the client trusts next).</summary>
        public static Dictionary<string, object> AcceptedPage()
        {
            var page = Page();
            var items = (List<object>)page["items"];
            var manisa = (Dictionary<string, object>)items[0];
            manisa["status"] = "accepted";
            manisa["acceptedAt"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            manisa["selectedRouteId"] = ManisaRoute;
            return page;
        }

        /// <summary>The page as the client's trusted Jobs snapshot (the emulator read's own parse and bridge).</summary>
        public static MapJobsSnapshot Snapshot(Dictionary<string, object> page)
        {
            if (!ClientReadParser.TryContracts(page, out var parsed))
                throw new InvalidOperationException("the fb12 fixture no longer parses as getMyContracts");
            return ClientStoreBridge.Jobs(parsed);
        }

        static Dictionary<string, object> Offer(string id, string destination, bool cold, string reward, string expires, long km, params Dictionary<string, object>[] options)
        {
            var shortest = options[0];
            var row = Map(
                "contractId", id,
                "status", "offered",
                "expired", false,
                "originCityId", "tr-06-ankara",
                "destinationCityId", destination,
                "routeId", "tr-06-ankara-" + destination,
                "distanceKm", km,
                "routing", Map(
                    "routeId", shortest["routeId"], "kind", "shortest", "networkVersion", "lc_tr_roads_v2",
                    "nodeIds", shortest["nodeIds"], "edgeIds", shortest["edgeIds"], "distanceKm", km,
                    "motorwayKm", shortest["motorwayKm"], "mountainPass", false,
                    "driveMinutes", shortest["driveMinutes"], "durationMs", shortest["durationMs"]),
                "cargoId", "lc_dev_general_freight_v1",
                "coldChain", cold,
                "quantity", "18000",
                "unit", "kg",
                "reward", reward,
                "currency", "LGC",
                "scale", 2L,
                "requirements", Map("truck", "road_truck_standard", "driver", "driver_class_c", "trailer", null),
                "candidateAssets", new List<object>
                {
                    Map("assetId", "3c9f0e7a1b2d4c6e8f0a1b2c3d4e5f60", "kind", "truck"),
                    Map("assetId", "7d1e2f3a4b5c6d7e8f9a0b1c2d3e4f50", "kind", "driver")
                },
                "minLevel", 1L,
                "configVersion", "lc_dev_contract_v7",
                "logisticsVersion", "lc_dev_logistics_v1",
                "economyVersion", "lc_dev_economy_v1",
                "expiresAt", expires,
                "acceptedAt", null,
                "settlement", shortest["settlement"],
                "routeOptions", new List<object>(options),
                "selectedRouteId", null);
            return row;
        }

        static Dictionary<string, object> Option(string routeId, string kind, string[] nodes, string[] edges, long km, long motorway, long minutes, long durationMs, long xp, Dictionary<string, object> settlement)
        {
            return Map(
                "routeId", routeId,
                "kind", kind,
                "nodeIds", new List<object>(nodes),
                "edgeIds", new List<object>(edges),
                "distanceKm", km,
                "motorwayKm", motorway,
                "mountainPass", false,
                "driveMinutes", minutes,
                "durationMs", durationMs,
                "xp", xp,
                "settlement", settlement,
                "activeEventIds", new List<object>());
        }

        static Dictionary<string, object> Settlement(
            string gross, string fuel, string driver, string maintenance, string toll, string total,
            long bonusBps, string bonus, string net, long premiumBps, string premium)
        {
            var map = Map(
                "settlementVersion", 2L,
                "policy", "lc_dev_operating_cost_v3",
                "grossReward", gross,
                "fuelCost", fuel,
                "driverCost", driver,
                "maintenanceCost", maintenance,
                "tollCost", toll,
                "totalOperatingCosts", total,
                "warehouseBonusBps", bonusBps,
                "warehouseBonus", bonus,
                "speedPremiumBps", premiumBps,
                "speedPremium", premium,
                "netReward", net,
                "currency", "LGC",
                "scale", 2L);
            return map;
        }

        static Dictionary<string, object> Map(params object[] pairs)
        {
            var map = new Dictionary<string, object>();
            for (var i = 0; i < pairs.Length; i += 2)
                map[(string)pairs[i]] = pairs[i + 1];
            return map;
        }
    }
}
