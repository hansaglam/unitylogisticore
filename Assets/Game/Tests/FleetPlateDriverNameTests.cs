using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner decision (13 Dec): the job card shows the picked truck and driver as "06 LX 001 · Murat K.", the backend's
    /// optional getMyFleetState fields <c>plate</c> (trucks) and <c>driverName</c> (drivers), FLEET_CONTRACT "Plaka ve
    /// sürücü adı eki". Absent or malformed fields fall back to the generic label; the client never derives them.
    /// </summary>
    public sealed class FleetPlateDriverNameTests
    {
        System.Func<string, string> _resolve;

        [SetUp]
        public void SetUp()
        {
            _resolve = MapDispatchCard.Resolve;
            MapDispatchCard.Resolve = key => key == OpsContent.FleetKindTruck ? "Kamyon" : key == OpsContent.FleetKindDriver ? "Sürücü" : key == OpsContent.FleetKindTrailer ? "Dorse" : key;
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatchCard.Resolve = _resolve;
        }

        [Test]
        public void Parser_ReadsPlateAndDriverName()
        {
            var truck = Row("starter_truck", "truck");
            truck["plate"] = "35 LX 001";
            var driver = Row("starter_driver", "driver");
            driver["driverName"] = "Murat K.";
            Assert.IsTrue(ClientReadParser.TryFleet(Page(truck, driver, Row("starter_trailer", "trailer")), out var state));
            Assert.AreEqual("35 LX 001", state.Items[0].Plate, "the headquarters' province");
            Assert.AreEqual("", state.Items[0].DriverName);
            Assert.AreEqual("Murat K.", state.Items[1].DriverName);
            Assert.AreEqual("", state.Items[1].Plate);
            Assert.AreEqual("", state.Items[2].Plate);
            Assert.AreEqual("", state.Items[2].DriverName);

            var fleet = ClientStoreBridge.Fleet(state);
            Assert.AreEqual("35 LX 001", fleet.Assets[0].Plate);
            Assert.AreEqual("35 LX 001", fleet.Assets[0].Identity);
            Assert.AreEqual("Murat K.", fleet.Assets[1].DriverName);
            Assert.AreEqual("Murat K.", fleet.Assets[1].Identity);
            Assert.AreEqual("", fleet.Assets[2].Identity);
        }

        /// <summary>FLEET_CONTRACT <c>ownDriverId</c> (2 Jan 2027): who came with whom, shown while both are free.</summary>
        [Test]
        public void OwnDriver_IsTheBackendsPair_AndOnlyWhileBothAreFree()
        {
            var truck = Row("gift_truck", "truck");
            truck["ownDriverId"] = "gift_driver";
            Assert.IsTrue(ClientReadParser.TryFleet(Page(Row("starter_truck", "truck"), Row("starter_driver", "driver"), truck, Row("gift_driver", "driver")), out var state));
            var fleet = ClientStoreBridge.Fleet(state);
            Assert.AreEqual("gift_driver", MapFleetDuties.OwnDriver(fleet, "gift_truck"));
            Assert.AreEqual("", MapFleetDuties.OwnDriver(fleet, "starter_truck"), "an older server names no pair");
            Assert.IsTrue(MapFleetDuties.TryOwn(fleet, fleet.Assets[2], MapFleetKind.Driver, out var driver));
            Assert.AreEqual("gift_driver", driver.AssetId);
            Assert.IsTrue(MapFleetDuties.TryOwn(fleet, fleet.Assets[3], MapFleetKind.Truck, out var own));
            Assert.AreEqual("gift_truck", own.AssetId);
            Assert.IsFalse(MapFleetDuties.TryOwn(fleet, fleet.Assets[1], MapFleetKind.Truck, out _));
            Assert.IsTrue(MapFleetDuties.BelongsToFreeTruck(fleet, "gift_driver"));
            Assert.IsFalse(MapFleetDuties.BelongsToFreeTruck(fleet, "starter_driver"));

            // The truck works with somebody else: its own driver is anybody's.
            truck["assignmentId"] = "a1";
            Assert.IsTrue(ClientReadParser.TryFleet(Page(truck, Row("gift_driver", "driver")), out state));
            fleet = ClientStoreBridge.Fleet(state);
            Assert.IsFalse(MapFleetDuties.BelongsToFreeTruck(fleet, "gift_driver"));
            Assert.IsFalse(MapFleetDuties.TryOwn(fleet, fleet.Assets[1], MapFleetKind.Truck, out _));
        }

        [Test]
        public void Parser_ToleratesAbsentFields()
        {
            Assert.IsTrue(ClientReadParser.TryFleet(Page(Row("starter_truck", "truck"), Row("starter_driver", "driver")), out var state));
            Assert.AreEqual(2, state.Items.Length);
            Assert.AreEqual("", state.Items[0].Plate);
            Assert.AreEqual("", state.Items[1].DriverName);
            var fleet = ClientStoreBridge.Fleet(state);
            Assert.AreEqual("", fleet.Assets[0].Identity);
            Assert.AreEqual("", fleet.Assets[1].Identity);
        }

        [Test]
        public void Parser_DropsMalformedOrMisplacedValues_WithoutFailingTheRead()
        {
            var badPlates = new object[] { "06 LX 000", "06 LX 01", "00 LX 001", "82 LX 001", "3A LX 001", "34 AB 001", "06 lx 001", "06 LX 0011", "06 LX 0A1", 1, null, "" };
            foreach (var bad in badPlates)
            {
                var truck = Row("t", "truck");
                truck["plate"] = bad;
                Assert.IsTrue(ClientReadParser.TryFleet(Page(truck), out var state), "" + bad);
                Assert.AreEqual("", state.Items[0].Plate, "" + bad);
            }

            var badNames = new object[] { "", "   ", new string('A', ClientReadParser.MaxDriverNameLength + 1), "Murat\nK.", 7, null };
            foreach (var bad in badNames)
            {
                var driver = Row("d", "driver");
                driver["driverName"] = bad;
                Assert.IsTrue(ClientReadParser.TryFleet(Page(driver), out var state), "" + bad);
                Assert.AreEqual("", state.Items[0].DriverName, "" + bad);
            }

            // A plate on a driver and a name on a truck are not shown.
            var misplacedDriver = Row("d", "driver");
            misplacedDriver["plate"] = "06 LX 001";
            var misplacedTruck = Row("t", "truck");
            misplacedTruck["driverName"] = "Murat K.";
            Assert.IsTrue(ClientReadParser.TryFleet(Page(misplacedDriver, misplacedTruck), out var mixed));
            Assert.AreEqual("", mixed.Items[0].Plate);
            Assert.AreEqual("", mixed.Items[1].DriverName);
            var map = ClientStoreBridge.Fleet(mixed);
            Assert.AreEqual("", map.Assets[0].Identity);
            Assert.AreEqual("", map.Assets[1].Identity);
        }

        /// <summary>
        /// The plate the player sees (2 Jan 2027, FLEET_CONTRACT "Görünen plaka"): the server writes it whole with its country, in any
        /// country's form; the older field stands in when an older server sends no text.
        /// </summary>
        [Test]
        public void Parser_ShowsTheServersPlateText_AndItsCountry()
        {
            var truck = Row("starter_truck", "truck");
            truck["plate"] = "35 LX 001";
            truck["plateText"] = "35 LC 01";
            truck["plateCountry"] = "TR";
            var abroad = Row("t2", "truck");
            abroad["plateText"] = "B-LC 1024";
            abroad["plateCountry"] = "DE";
            Assert.IsTrue(ClientReadParser.TryFleet(Page(truck, abroad), out var state));
            var fleet = ClientStoreBridge.Fleet(state);
            Assert.AreEqual("35 LC 01", fleet.Assets[0].Plate);
            Assert.AreEqual("TR", fleet.Assets[0].PlateCountry);
            Assert.AreEqual("B-LC 1024", fleet.Assets[1].Plate, "no Turkish form is asked of it");
            Assert.AreEqual("DE", fleet.Assets[1].PlateCountry);

            foreach (var bad in new object[] { "", "35", "35 lc 01", " 35 LC 01", "35 LC 01 ", "35  LC 01", "35 LC 01 TOO LONG", "35\nLC 01", 7, null })
            {
                truck["plateText"] = bad;
                Assert.IsTrue(ClientReadParser.TryFleet(Page(truck), out state), "" + bad);
                Assert.AreEqual("35 LX 001", state.Items[0].Plate, "'" + bad + "': the older field");
            }

            foreach (var bad in new object[] { "", "T", "tr", "TUR", "T1", 7, null })
            {
                truck["plateCountry"] = bad;
                Assert.IsTrue(ClientReadParser.TryFleet(Page(truck), out state), "" + bad);
                Assert.AreEqual("", state.Items[0].PlateCountry, "'" + bad + "': a blank band");
            }

            var driver = Row("d", "driver");
            driver["plateText"] = "35 LC 01";
            driver["plateCountry"] = "TR";
            Assert.IsTrue(ClientReadParser.TryFleet(Page(driver), out state));
            Assert.AreEqual("", state.Items[0].Plate + state.Items[0].PlateCountry, "a driver has no plate");
        }

        [Test]
        public void MapAsset_KeepsOnlyTheFieldOfItsKind()
        {
            var trailer = new MapFleetAsset("x", MapFleetKind.Trailer, "", MapFleetAssetStatus.Operational, true, "", "", "", false, 0d, false, 0d, "06 LX 001", "Murat K.");
            Assert.AreEqual("", trailer.Plate);
            Assert.AreEqual("", trailer.DriverName);
            Assert.AreEqual("", trailer.Identity);
        }

        [Test]
        public void Summary_ShowsPlateAndName_FallsBackPerMissingField()
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var named = Fleet("06 LX 001", "Murat K.");
            Assert.AreEqual("06 LX 001", MapDispatchCard.AssetName(named, MapFleetKind.Truck, "truck_a", culture));
            Assert.AreEqual("Murat K.", MapDispatchCard.AssetName(named, MapFleetKind.Driver, "driver_a", culture));

            var plateOnly = Fleet("06 LX 001", "");
            Assert.AreEqual("06 LX 001", MapDispatchCard.AssetName(plateOnly, MapFleetKind.Truck, "truck_a", culture));
            Assert.AreEqual("Sürücü 1", MapDispatchCard.AssetName(plateOnly, MapFleetKind.Driver, "driver_a", culture));

            var none = Fleet("", "");
            Assert.AreEqual("Kamyon 1", MapDispatchCard.AssetName(none, MapFleetKind.Truck, "truck_a", culture));
            Assert.AreEqual("Sürücü 1", MapDispatchCard.AssetName(none, MapFleetKind.Driver, "driver_a", culture));

            // Unknown asset or kind mismatch: the bare kind, never another asset's plate.
            Assert.AreEqual("Kamyon", MapDispatchCard.AssetName(named, MapFleetKind.Truck, "missing", culture));
            Assert.AreEqual("Kamyon", MapDispatchCard.AssetName(named, MapFleetKind.Truck, "driver_a", culture));
        }

        [Test]
        public void DemoData_UsesTheBackendFormats()
        {
            foreach (var plate in new[] { MapDispatchDemo.PlateA, MapDispatchDemo.PlateB })
                Assert.AreEqual(plate, ClientReadParser.FleetPlateText(plate), plate);
            foreach (var name in new[] { MapDispatchDemo.DriverNameA, MapDispatchDemo.DriverNameB })
            {
                Assert.AreEqual(name, ClientReadParser.FleetDriverName(name), name);
                StringAssert.IsMatch(@"^\p{Lu}\p{Ll}+ \p{Lu}\.$", name);
            }

            var fleet = MapFleetDemo.Fleet();
            var trucks = 0;
            var drivers = 0;
            for (var i = 0; i < fleet.Assets.Length; i++)
            {
                var asset = fleet.Assets[i];
                if (asset.Kind == MapFleetKind.Truck)
                {
                    trucks++;
                    StringAssert.IsMatch(@"^06 LC [0-9]{2}$", asset.Plate, asset.AssetId);
                    Assert.AreEqual("TR", asset.PlateCountry, asset.AssetId);
                }
                else if (asset.Kind == MapFleetKind.Driver)
                {
                    drivers++;
                    StringAssert.IsMatch(@"^\p{Lu}\p{Ll}+ \p{Lu}\.$", asset.DriverName, asset.AssetId);
                }
                else
                {
                    Assert.AreEqual("", asset.Identity, asset.AssetId);
                }
            }

            Assert.Greater(trucks, 0);
            Assert.Greater(drivers, 0);
        }

        static MapFleetSnapshot Fleet(string plate, string driverName)
        {
            return MapFleetSnapshot.Fixture(
                MapFleetStatus.Ready,
                new[]
                {
                    MapFleetFixtures.Truck("truck_a", "", true, false, MapFleetAssetStatus.Operational, plate: plate),
                    MapFleetFixtures.Driver("driver_a", "", true, false, driverName: driverName)
                });
        }

        static Dictionary<string, object> Page(params Dictionary<string, object>[] items)
        {
            return new Dictionary<string, object>
            {
                { "hasCompany", true },
                { "economyReady", true },
                { "starterFleetReady", true },
                { "items", new List<object>(items) },
                { "nextCursor", null }
            };
        }

        static Dictionary<string, object> Row(string id, string kind)
        {
            return new Dictionary<string, object>
            {
                { "assetId", id },
                { "kind", kind },
                { "catalogId", "lc_starter_" + kind },
                { "catalogVersion", "lc_dev_fleet_v2" },
                { "status", "operational" },
                { "assignmentId", null },
                { "available", true }
            };
        }
    }
}
