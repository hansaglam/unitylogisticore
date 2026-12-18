using System.Collections;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The adapter that lets the facility HUD read the real truck loop, and the shell choosing it over
    /// the demo source whenever the scene has a truck loop.
    /// </summary>
    public class FacilityHudAdapterTests
    {
        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        Scene _scene;

        sealed class OneShipment : IFacilityShipmentSource
        {
            public FacilityShipment Shipment;

            public FacilityShipment Next()
            {
                return Shipment;
            }
        }

        [SetUp]
        public void SetUp()
        {
            // The loop reads the shared Jobs read model; without trusted data it runs on the demo contract.
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            FacilityServedSet.Session.Clear();
            _scene = TestScenes.NewAdditive();
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        GameObject InScene(string name)
        {
            var item = new GameObject(name);
            SceneManager.MoveGameObjectToScene(item, _scene);
            return item;
        }

        FacilityTruckLoopDriver Driver(bool withTruck)
        {
            var driver = InScene("TruckLoop").AddComponent<FacilityTruckLoopDriver>();
            if (withTruck)
            {
                var truck = InScene("Truck").AddComponent<FacilityTruckView>();
                var settings = new SerializedObject(driver);
                settings.FindProperty("truck").objectReferenceValue = truck;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            // One ramp: the HUD follows one truck after another, as in the single-ramp loop.
            driver.Yard.SetRampCount(1);
            return driver;
        }

        static bool TickUntil(FacilityTruckLoopDriver driver, System.Func<bool> done, float maxSeconds = 600f, float step = 0.05f)
        {
            for (var t = 0f; t < maxSeconds; t += step)
            {
                if (done())
                    return true;
                driver.Tick(step);
            }

            return done();
        }

        FacilityShell Shell()
        {
            var shell = FacilityShell.Ensure(_scene);
            Assert.IsNotNull(shell);
            shell.BuildIfNeeded();
            return shell;
        }

        [Test]
        public void ToHud_MapsEveryDockState()
        {
            Assert.AreEqual(FacilityHudDockState.Free, FacilityHudAdapter.ToHud(FacilityDockState.Free));
            Assert.AreEqual(FacilityHudDockState.Arriving, FacilityHudAdapter.ToHud(FacilityDockState.Arriving));
            Assert.AreEqual(FacilityHudDockState.Docked, FacilityHudAdapter.ToHud(FacilityDockState.Docked));
            Assert.AreEqual(FacilityHudDockState.Departing, FacilityHudAdapter.ToHud(FacilityDockState.Departing));
            Assert.Throws<System.ArgumentNullException>(() => new FacilityHudAdapter(null));
        }

        [Test]
        public void Adapter_FollowsTheLoopThroughEveryStateWithProgressAndTruck()
        {
            var driver = Driver(withTruck: true);
            var adapter = new FacilityHudAdapter(driver);
            var timings = driver.Yard.Timings;

            Assert.AreEqual(FacilityHudDockState.Free, adapter.DockState);
            Assert.AreEqual(0f, adapter.LoadProgress);
            Assert.IsNull(adapter.Truck, "no truck while the ramp is free");
            Assert.IsFalse(adapter.TryGetShipment(out var none));
            Assert.IsTrue(none.IsEmpty);
            Assert.IsTrue(adapter.IsDemo, "the loop runs on the demo contract");

            driver.Tick(0.5f);
            Assert.AreEqual(FacilityHudDockState.Arriving, adapter.DockState);
            Assert.AreSame(driver.TruckTransform, adapter.Truck);
            Assert.AreEqual(0f, adapter.LoadProgress);

            Assert.IsTrue(TickUntil(driver, () => adapter.DockState == FacilityHudDockState.Docked));
            Assert.IsTrue(TickUntil(driver, () => adapter.LoadProgress > 0.3f));
            Assert.AreEqual(driver.LoadProgress, adapter.LoadProgress);
            Assert.Less(adapter.LoadProgress, 1f);
            Assert.AreSame(driver.TruckTransform, adapter.Truck);

            Assert.IsTrue(TickUntil(driver, () => adapter.DockState == FacilityHudDockState.Departing));
            Assert.AreEqual(1f, adapter.LoadProgress);
            Assert.IsNotNull(adapter.Truck);

            Assert.IsTrue(TickUntil(driver, () => adapter.DockState == FacilityHudDockState.Free));
            Assert.AreEqual(0f, adapter.LoadProgress);
            Assert.IsNull(adapter.Truck);
            Assert.IsTrue(adapter.IsDemo, "the demo mark stays between demo trucks");
        }

        [Test]
        public void Adapter_ReportsEachRampForItsGauge()
        {
            var driver = Driver(withTruck: true);
            driver.Yard.SetRampCount(3);
            var adapter = new FacilityHudAdapter(driver);
            Assert.AreEqual(3, adapter.RampCount);
            Assert.IsFalse(adapter.TryGetRampInfo(3, out _));
            Assert.IsTrue(adapter.TryGetRampInfo(2, out var third));
            Assert.AreEqual(3, third.Number);
            Assert.AreEqual(driver.Routes.Door(2), third.DoorWorldPosition);

            driver.Tick(0.05f);
            Assert.IsTrue(adapter.TryGetRampInfo(0, out var first));
            Assert.IsTrue(first.HasTruck);
            Assert.IsTrue(first.Docking);
            Assert.IsTrue(TickUntil(driver, () => driver.Yard.RampLoadProgress(0) > 0.3f));
            Assert.IsTrue(adapter.TryGetRampInfo(0, out first));
            Assert.IsFalse(first.Docking);
            Assert.AreEqual(driver.Yard.RampLoadProgress(0), first.LoadProgress, 1e-6f);

            // The HUD's interface sees the same ramp.
            IFacilityHudSource source = adapter;
            Assert.AreEqual(3, source.RampCount);
            Assert.IsTrue(source.TryGetRamp(0, out var hud));
            Assert.AreEqual(1, hud.Number);
            Assert.AreEqual(first.DoorWorldPosition, hud.DoorWorldPosition);
            Assert.IsTrue(hud.HasTruck);
            Assert.IsFalse(hud.Docking);
            Assert.AreEqual(first.LoadProgress, hud.LoadProgress, 1e-6f);
            Assert.IsFalse(source.TryGetRamp(3, out _));
        }

        [Test]
        public void Adapter_WithoutATruckViewReportsNoTruck()
        {
            var driver = Driver(withTruck: false);
            var adapter = new FacilityHudAdapter(driver);

            driver.Tick(driver.Yard.Timings.FreeSeconds + 0.5f);
            Assert.AreEqual(FacilityHudDockState.Arriving, adapter.DockState);
            Assert.IsNull(adapter.Truck);
        }

        [Test]
        public void Adapter_MapsTheShipmentOnceAndReadsWithoutAllocating()
        {
            var driver = Driver(withTruck: true);
            var adapter = new FacilityHudAdapter(driver);
            driver.Tick(driver.Yard.Timings.FreeSeconds + 0.5f);

            Assert.IsTrue(adapter.TryGetShipment(out var shipment));
            Assert.AreEqual("DEMO-0001", shipment.ContractId);
            Assert.AreEqual(OpsContent.JobsCargoGeneralFreight, shipment.CargoKey);
            Assert.AreEqual(string.Empty, shipment.CargoLabel, "a cargo id is never shown as text");
            Assert.AreEqual(MapContent.CityKey(FakeFacilityContract.CityAnkara), shipment.DestinationKey);
            Assert.AreEqual("Ankara", shipment.DestinationLabel);
            Assert.AreEqual(24, shipment.Amount);
            Assert.IsTrue(adapter.IsDemo);

            Assert.IsTrue(adapter.TryGetShipment(out var again));
            Assert.AreSame(shipment.CargoKey, again.CargoKey);
            Assert.AreSame(shipment.DestinationLabel, again.DestinationLabel);

            var sink = 0f;
            TestDelegate reads = () =>
            {
                for (var i = 0; i < 100; i++)
                {
                    adapter.TryGetShipment(out var read);
                    sink += read.Amount + adapter.LoadProgress + (int)adapter.DockState;
                    if (adapter.Truck == null || !adapter.IsDemo)
                        sink -= 1f;
                }
            };
            reads();
            Assert.That(reads, Is.Not.AllocatingGCMemory());
            Assert.Greater(sink, 0f);
        }

        [Test]
        public void Adapter_TakesIsDemoFromTheShipment()
        {
            var driver = Driver(withTruck: true);
            var adapter = new FacilityHudAdapter(driver);
            var source = new OneShipment
            {
                Shipment = new FacilityShipment("C-9", FakeFacilityContract.CargoFood, "İzmir", "izmir", 7, isDemo: false)
            };
            driver.SetShipmentSource(source);
            Assert.IsFalse(adapter.IsDemo, "a real source carries no demo mark");

            driver.Tick(driver.Yard.Timings.FreeSeconds + 0.5f);
            Assert.IsTrue(adapter.TryGetShipment(out var shipment));
            Assert.IsFalse(adapter.IsDemo);
            Assert.AreEqual("C-9", shipment.ContractId);
            Assert.AreEqual(OpsContent.FacilityCargoFood, shipment.CargoKey);
            Assert.AreEqual(MapContent.CityKey("izmir"), shipment.DestinationKey, "a map city id gets its key");
            Assert.AreEqual("İzmir", shipment.DestinationLabel);
            Assert.AreEqual(7, shipment.Amount);
        }

        [Test]
        public void CargoAndCityKeys_MapToTheTables()
        {
            Assert.AreEqual(OpsContent.JobsCargoGeneralFreight, FacilityHudAdapter.OpsCargoKey(FakeFacilityContract.CargoGeneral));
            Assert.AreEqual(OpsContent.FacilityCargoElectronics, FacilityHudAdapter.OpsCargoKey(FakeFacilityContract.CargoElectronics));
            Assert.AreEqual(OpsContent.FacilityCargoFood, FacilityHudAdapter.OpsCargoKey(FakeFacilityContract.CargoFood));
            Assert.AreEqual(OpsContent.FacilityCargoMachinery, FacilityHudAdapter.OpsCargoKey(FakeFacilityContract.CargoMachinery));
            Assert.AreEqual(string.Empty, FacilityHudAdapter.OpsCargoKey("cargo.unknown"));
            Assert.AreEqual(string.Empty, FacilityHudAdapter.OpsCargoKey(null));

            // İ2 (4f60667): an old id maps to its tr-NN city, so both give the İ2 key.
            Assert.AreEqual("cities.tr-35-izmir", FacilityHudAdapter.CityKey("izmir"));
            Assert.AreEqual("cities.tr-06-ankara", FacilityHudAdapter.CityKey("ankara"));
            Assert.AreEqual("cities.tr-35-izmir", FacilityHudAdapter.CityKey("tr-35-izmir"));
            Assert.AreEqual("cities.tr-06-ankara", FacilityHudAdapter.CityKey("tr-06-ankara"));
            Assert.AreEqual(string.Empty, FacilityHudAdapter.CityKey("İzmir"), "ids are exact, never display names");
            Assert.AreEqual(string.Empty, FacilityHudAdapter.CityKey("Izmir"));
            Assert.AreEqual(string.Empty, FacilityHudAdapter.CityKey("hamburg"), "not a map city");
            Assert.AreEqual(string.Empty, FacilityHudAdapter.CityKey(string.Empty));
            Assert.AreEqual(string.Empty, FacilityHudAdapter.CityKey(null));
        }

        [Test]
        public void DemoCargoKeys_ExistInEnglishTurkishAndGerman()
        {
            MapSceneSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.IsNotNull(collection);
            var cargo = new[]
            {
                FakeFacilityContract.CargoGeneral,
                FakeFacilityContract.CargoElectronics,
                FakeFacilityContract.CargoFood,
                FakeFacilityContract.CargoMachinery
            };

            for (var c = 0; c < cargo.Length; c++)
            {
                var key = FacilityHudAdapter.OpsCargoKey(cargo[c]);
                Assert.IsFalse(string.IsNullOrEmpty(key), cargo[c]);
                CollectionAssert.Contains(OpsContent.Keys, key);
                for (var l = 0; l < Locales.Length; l++)
                {
                    var value = Value(collection, Locales[l], key);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value), key + " " + Locales[l]);
                    Assert.AreEqual(Copy(key, l), value, key + " " + Locales[l]);
                }
            }

            Assert.AreEqual("Gıda", Value(collection, LocaleCodes.Turkish, OpsContent.FacilityCargoFood));
            Assert.AreEqual("Maschinen", Value(collection, LocaleCodes.German, OpsContent.FacilityCargoMachinery));
        }

        [Test]
        public void DemoDestinations_AreDomesticMapCitiesInEveryLanguage()
        {
            MapSceneSetup.EnsureLocalization();
            var cities = LocalizationEditorSettings.GetStringTableCollection(MapContent.Table);
            Assert.IsNotNull(cities);
            var contract = new FakeFacilityContract();

            for (var s = 0; s < contract.Count; s++)
            {
                var shipment = contract.Next();
                var cityKey = FacilityHudAdapter.CityKey(shipment.DestinationCityId);
                Assert.IsFalse(string.IsNullOrEmpty(cityKey), shipment.ContractId + " goes to a map city");
                Assert.AreEqual(MapContent.CityKey(shipment.DestinationCityId), cityKey);
                CollectionAssert.Contains(MapContent.Keys, cityKey);
                Assert.IsFalse(string.IsNullOrEmpty(shipment.DestinationLabel), shipment.ContractId + " keeps a fallback label");
                for (var l = 0; l < Locales.Length; l++)
                    Assert.IsFalse(string.IsNullOrWhiteSpace(Value(cities, Locales[l], cityKey)), cityKey + " " + Locales[l]);
            }
        }

        [UnityTest]
        public IEnumerator Hud_ShowsTheLoopsCargoAndCityTranslatedInEveryLanguage()
        {
            MapSceneSetup.EnsureLocalization();
            var cities = LocalizationEditorSettings.GetStringTableCollection(MapContent.Table);
            Assert.IsNotNull(cities);
            var driver = Driver(withTruck: true);
            var shell = Shell();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            shell.BindSourceIfUnbound();
            Assert.IsInstanceOf<FacilityHudAdapter>(shell.Hud.Source);

            var contract = new FakeFacilityContract();
            var timings = driver.Yard.Timings;
            // Half a second into the first arrival, then one full cycle per demo shipment.
            driver.Tick(timings.FreeSeconds + 0.5f);
            for (var s = 0; s < contract.Count; s++)
            {
                var expected = contract.Next();
                Assert.AreEqual(expected.ContractId, driver.ActiveShipment.ContractId);
                var cargoKey = FacilityHudAdapter.OpsCargoKey(expected.CargoKey);
                var cityKey = FacilityHudAdapter.CityKey(expected.DestinationCityId);
                Assert.IsFalse(string.IsNullOrEmpty(cityKey), expected.DestinationCityId);

                for (var l = 0; l < Locales.Length; l++)
                {
                    if (LocaleService.IsReady)
                        LocaleService.TrySelect(Locales[l]);
                    var cargo = Copy(cargoKey, l);
                    // The cold demo truck (food) shows "Food · Cold cargo" on the cargo row.
                    if (expected.ColdChain)
                        cargo += " · " + Copy(OpsContent.ColdChain, l);
                    var city = Value(cities, Locales[l], cityKey);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(city), cityKey + " " + Locales[l]);
                    for (var frame = 0; frame < 300 && (shell.Hud.RowValueText(1) != cargo || shell.Hud.RowValueText(2) != city); frame++)
                    {
                        // Edit mode runs no OnEnable, so the HUD does not hear the locale change: Apply marks its copy dirty.
                        shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                        // Visual identity step 7: the card is one summary row; its detail rows show once it is opened.
                        shell.Hud.SetShipmentExpanded(true);
                        if (shell.Hud.RowValueText(1) != cargo || shell.Hud.RowValueText(2) != city)
                            yield return null;
                    }

                    var label = Locales[l] + " " + expected.CargoKey;
                    Assert.AreEqual(FacilityHudDockState.Arriving, shell.Hud.ShownState, label);
                    Assert.AreEqual(expected.ContractId, shell.Hud.RowValueText(0), label);
                    Assert.AreEqual(cargo, shell.Hud.RowValueText(1), label);
                    Assert.AreEqual(expected.ColdChain, shell.Hud.ColdIconVisible, label + " cold mark");
                    Assert.AreEqual(city, shell.Hud.RowValueText(2), label + " city from the Map table");
                    StringAssert.DoesNotContain("cities.", shell.Hud.RowValueText(2), label);
                    StringAssert.Contains(expected.CargoUnits.ToString(), shell.Hud.RowValueText(3), label);
                    Assert.AreEqual(Copy(OpsContent.FacilityDemo, l), shell.Hud.DemoText, label);
                    StringAssert.DoesNotContain("cargo.", shell.Hud.RowValueText(1), label);
                    StringAssert.DoesNotContain("ops.", shell.Hud.RowValueText(1), label);
                }

                // On to the next truck at the ramp.
                Assert.IsTrue(TickUntil(driver, () => driver.ActiveShipment != null && driver.ActiveShipment.ContractId != expected.ContractId
                    && driver.DockState == FacilityDockState.Arriving));
            }
        }

        [Test]
        public void Shell_PicksTheTruckLoopOverTheDemo()
        {
            var driver = Driver(withTruck: true);
            var shell = Shell();
            Assert.IsNull(shell.Hud.Source, "edit mode binds nothing by itself");
            Assert.AreSame(driver, FacilityShell.FindTruckLoop(_scene));

            shell.BindSourceIfUnbound();

            var adapter = shell.Hud.Source as FacilityHudAdapter;
            Assert.IsNotNull(adapter, "the HUD reads the real loop");
            Assert.AreSame(driver, adapter.Driver);
            Assert.IsNull(shell.Hud.Demo);

            shell.BindSourceIfUnbound();
            Assert.AreSame(adapter, shell.Hud.Source, "a bound source is kept");
        }

        [Test]
        public void Shell_FallsBackToTheDemoWithoutAnActiveTruckLoop()
        {
            var shell = Shell();
            Assert.IsNull(FacilityShell.FindTruckLoop(_scene));
            shell.BindSourceIfUnbound();
            Assert.IsNotNull(shell.Hud.Demo, "no truck loop: the demo stands in");
            Assert.AreSame(shell.Hud.Demo, shell.Hud.Source);

            var disabled = Driver(withTruck: false);
            disabled.enabled = false;
            var second = InScene("Inactive").AddComponent<FacilityTruckLoopDriver>();
            second.gameObject.SetActive(false);
            Assert.IsNull(FacilityShell.FindTruckLoop(_scene), "a disabled or inactive loop does not count");
        }

        static string Copy(string key, int locale)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                var line = OpsContent.Lines[i];
                if (line.Key != key)
                    continue;

                switch (locale)
                {
                    case 1:
                        return line.Turkish;
                    case 2:
                        return line.German;
                    default:
                        return line.English;
                }
            }

            Assert.Fail("Missing " + key);
            return null;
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
