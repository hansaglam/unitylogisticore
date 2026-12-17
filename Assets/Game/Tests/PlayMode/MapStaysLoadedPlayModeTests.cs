using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Tab switch speed, steps 3 and 4 (17 Dec), in the running game: the map stays loaded and is hidden behind
    /// Company and the Facility, which load next to it. At every moment the player has one camera, one audio
    /// listener, one event system, one top bar and one tab bar; the screen showing is the active scene (its light
    /// and render settings apply); a hidden map runs nothing and comes back as it was left; a screen on its way is
    /// not loaded twice; and the unused-asset scan runs on low memory and once behind a map that is back on screen,
    /// never on the way to a screen, so twenty visits to the Facility leave no meshes behind.
    /// </summary>
    public sealed class MapStaysLoadedPlayModeTests
    {
        const string Map = AppNavigation.MapSceneName;
        const string Facility = AppNavigation.FacilitySceneName;
        const string Company = AppNavigation.CompanySceneName;

        int _overlapWarnings;

        [SetUp]
        public void SetUp()
        {
            ClientJobsRuntime.HoldNoSessionForTests();
            _overlapWarnings = 0;
            Application.logMessageReceived += OnLog;
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            MapCompanyStore.ClearTrusted();
            ClientJobsRuntime.ReleaseNoSessionForTests();
        }

        void OnLog(string condition, string stackTrace, LogType type)
        {
            if (condition != null && (condition.Contains("Event System") || condition.Contains("audio listeners")))
                _overlapWarnings++;
        }

        [UnityTest]
        public IEnumerator TwentyRoundTrips_KeepOneOfEverything_TheSceneOrder_AndTheSameMap()
        {
            yield return OpenMap();
            var shell = MapCommandShell.Find(SceneManager.GetActiveScene());
            Assert.IsNotNull(shell);
            var mapBar = InScene<AppTabBar>(SceneManager.GetActiveScene());
            _overlapWarnings = 0;
            AssertOneOfEverything(Map, "start");

            for (var round = 0; round < 20; round++)
            {
                var screen = round % 2 == 0 ? Facility : Company;
                var tab = round % 2 == 0 ? AppTab.Facility : AppTab.Company;
                var label = "round " + round + " " + screen;

                mapBar.TabButton(tab).onClick.Invoke();
                yield return WaitSettled(screen);
                AssertOneOfEverything(screen, label);
                Assert.AreEqual(2, SceneManager.sceneCount, label + ": the map and the screen");
                Assert.AreEqual(Map, SceneManager.GetSceneAt(0).name, label + ": the map stays the first scene");
                Assert.AreEqual(screen, SceneManager.GetSceneAt(1).name, label);
                Assert.IsTrue(AppNavigation.MapHidden, label);
                Assert.AreEqual(0, EnabledIn(SceneManager.GetSceneAt(0)), label + ": a hidden map runs nothing");
                AssertMapLayers(1, 0, label);

                var bar = InScene<AppTabBar>(SceneManager.GetActiveScene());
                Assert.AreNotSame(mapBar, bar, label);
                Assert.AreEqual(tab, bar.Active, label);
                bar.TabButton(AppTab.WorldMap).onClick.Invoke();
                yield return WaitSettled(Map);
                AssertOneOfEverything(Map, label + " back");
                Assert.AreEqual(1, SceneManager.sceneCount, label + ": the screen was unloaded");
                Assert.IsFalse(AppNavigation.MapHidden, label);
                Assert.AreSame(shell, MapCommandShell.Find(SceneManager.GetActiveScene()), label + ": the map was kept, not built again");
                Assert.AreSame(mapBar, InScene<AppTabBar>(SceneManager.GetActiveScene()), label);
                Assert.AreEqual(AppTab.WorldMap, mapBar.Active, label);
                Assert.IsFalse(mapBar.VeilShown, label);
                AssertMapLayers(1, 1, label + " back");
            }

            Assert.AreEqual(0, _overlapWarnings, "no frame had two event systems or two audio listeners");
        }

        [UnityTest]
        public IEnumerator HiddenMap_ComesBackAsItWasLeft()
        {
            yield return OpenMap();
            var scene = SceneManager.GetActiveScene();
            var shell = MapCommandShell.Find(scene);
            var camera = InScene<MapCameraRig>(scene).GetComponent<Camera>();
            Assert.IsTrue(shell.SelectRegion(2));
            yield return WaitStill(camera);
            var position = camera.transform.position;
            var size = camera.orthographicSize;

            InScene<AppTabBar>(scene).TabButton(AppTab.Facility).onClick.Invoke();
            yield return WaitSettled(Facility);
            Assert.IsFalse(camera.isActiveAndEnabled, "the map camera is off behind the Facility");
            for (var i = 0; i < 30; i++)
                yield return null;
            Assert.AreEqual(0, EnabledIn(scene), "a hidden map runs nothing");

            InScene<AppTabBar>(SceneManager.GetActiveScene()).TabButton(AppTab.WorldMap).onClick.Invoke();
            yield return WaitSettled(Map);
            Assert.AreSame(shell, MapCommandShell.Find(SceneManager.GetActiveScene()));
            Assert.IsTrue(camera.isActiveAndEnabled);
            Assert.AreEqual(position, camera.transform.position, "the map is where the player left it");
            Assert.AreEqual(size, camera.orthographicSize, 1e-5f);
            Assert.AreEqual(2, shell.RegionIndex, "the region the player picked is still shown");
            Assert.AreEqual(MapCommandShell.PanelState.Closed, shell.State);
            Assert.IsTrue(shell.SelectRegion(AppNavigation.DefaultRegion));
        }

        [UnityTest]
        public IEnumerator ScreenOnItsWay_IsLoadedOnce_AndTheVeilStaysUntilItIsThere()
        {
            yield return OpenMap();
            var bar = InScene<AppTabBar>(SceneManager.GetActiveScene());

            bar.TabButton(AppTab.Facility).onClick.Invoke();
            Assert.IsTrue(bar.VeilShown, "the veil is there in the tapped frame");
            var frames = 0;
            while (SceneManager.GetActiveScene().name != Facility && frames++ < 600)
            {
                // Taps and direct requests that arrive on the way change nothing.
                bar.TabButton(AppTab.Company).onClick.Invoke();
                if (AppNavigation.Loading)
                {
                    AppNavigation.ShowTab(AppTab.Company);
                    AppNavigation.ShowCompany();
                    AppNavigation.ShowMap();
                }

                Assert.IsTrue(bar.VeilShown, "the veil stays until the screen is there");
                Assert.LessOrEqual(SceneManager.sceneCount, 2, "one screen is loading, not two");
                yield return null;
            }

            yield return WaitSettled(Facility);
            Assert.AreEqual(AppTab.Facility, AppNavigation.LastTab, "the first tap won");
            Assert.AreEqual(2, SceneManager.sceneCount);
            Assert.IsFalse(SceneManager.GetSceneByName(Company).IsValid(), "the Company screen was never loaded");
            AssertOneOfEverything(Facility, "after the load");

            InScene<AppTabBar>(SceneManager.GetActiveScene()).TabButton(AppTab.WorldMap).onClick.Invoke();
            yield return WaitSettled(Map);
            Assert.IsFalse(bar.VeilShown, "the map comes back without the veil");
            Assert.AreEqual(AppTab.None, bar.Leaving);
        }

        [UnityTest]
        public IEnumerator Facility_HasItsOwnLightRenderSettingsAndCamera_AndTheMapGetsItsOwnBack()
        {
            yield return OpenMap();
            var mapScene = SceneManager.GetActiveScene();
            var mapFog = RenderSettings.fog;
            var mapAmbientMode = RenderSettings.ambientMode;
            var mapAmbient = RenderSettings.ambientLight;
            Assert.IsFalse(mapFog, "the map has no fog");

            InScene<AppTabBar>(mapScene).TabButton(AppTab.Facility).onClick.Invoke();
            yield return WaitSettled(Facility);
            var facility = SceneManager.GetActiveScene();
            Assert.IsTrue(RenderSettings.fog, "the Facility's fog");
            Assert.AreEqual(UnityEngine.Rendering.AmbientMode.Trilight, RenderSettings.ambientMode, "the Facility's ambient light");
            var lights = 0;
            var all = Resources.FindObjectsOfTypeAll<Light>();
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !all[i].isActiveAndEnabled || !all[i].gameObject.scene.isLoaded)
                    continue;
                lights++;
                Assert.AreEqual(facility, all[i].gameObject.scene, "only the Facility's light is on");
            }

            Assert.AreEqual(1, lights, "the Facility's one directional light");

            // Everything in the Facility looks through the Facility's own camera, never the map's (both are MainCamera).
            var own = InScene<FacilityCameraRig>(facility).GetComponent<Camera>();
            Assert.AreSame(own, Camera.main, "the one camera that is on");
            Assert.AreSame(own, FacilityShell.FindCamera(facility));
            var audio = InScene<FacilityAudio>(facility);
            if (audio != null && audio.ViewCameraRef != null)
                Assert.AreSame(own, audio.ViewCameraRef, "the Facility sound listens from its own camera");
            AssertViewCamera(InScene<FacilityEffects>(facility), own, "the Facility effects");
            AssertViewCamera(InScene<FacilityBuildMode>(facility), own, "build mode");

            InScene<AppTabBar>(facility).TabButton(AppTab.WorldMap).onClick.Invoke();
            yield return WaitSettled(Map);
            Assert.AreEqual(mapScene, SceneManager.GetActiveScene());
            Assert.AreEqual(mapFog, RenderSettings.fog, "the map's render settings are back");
            Assert.AreEqual(mapAmbientMode, RenderSettings.ambientMode);
            Assert.AreEqual(mapAmbient, RenderSettings.ambientLight);
        }

        [UnityTest]
        public IEnumerator FacilityToCompany_SwitchesDirectly_WithTheMapStillHidden()
        {
            yield return OpenMap();
            var mapScene = SceneManager.GetActiveScene();
            var shell = MapCommandShell.Find(mapScene);
            _overlapWarnings = 0;

            InScene<AppTabBar>(mapScene).TabButton(AppTab.Facility).onClick.Invoke();
            yield return WaitSettled(Facility);

            for (var i = 0; i < 3; i++)
            {
                var facilityBar = InScene<AppTabBar>(SceneManager.GetActiveScene());
                facilityBar.TabButton(AppTab.Company).onClick.Invoke();
                Assert.IsTrue(facilityBar.VeilShown, "the Facility is veiled in the tapped frame");
                yield return WaitSettled(Company);
                AssertOneOfEverything(Company, "Facility to Company " + i);
                Assert.AreEqual(2, SceneManager.sceneCount, "the map and the Company screen; the Facility was unloaded");
                Assert.AreEqual(Map, SceneManager.GetSceneAt(0).name);
                Assert.IsTrue(AppNavigation.MapHidden);
                Assert.AreEqual(0, EnabledIn(mapScene), "the map stays hidden");
                Assert.IsNotNull(InScene<CompanyShell>(SceneManager.GetActiveScene()));

                InScene<AppTabBar>(SceneManager.GetActiveScene()).TabButton(AppTab.Facility).onClick.Invoke();
                yield return WaitSettled(Facility);
                AssertOneOfEverything(Facility, "Company to Facility " + i);
                Assert.AreEqual(2, SceneManager.sceneCount);
                Assert.AreEqual(0, EnabledIn(mapScene), "the map stays hidden");
            }

            // A map tab from another screen: the map comes back with that panel open.
            InScene<AppTabBar>(SceneManager.GetActiveScene()).TabButton(AppTab.Fleet).onClick.Invoke();
            yield return WaitSettled(Map);
            AssertOneOfEverything(Map, "back with Fleet");
            Assert.AreSame(shell, MapCommandShell.Find(SceneManager.GetActiveScene()));
            Assert.IsTrue(shell.ManagementOpen, "the Fleet panel the tab asked for is open");
            Assert.AreEqual(MapModule.Fleet, shell.ActiveModule);
            Assert.AreEqual(AppTab.Fleet, InScene<AppTabBar>(SceneManager.GetActiveScene()).Active);
            shell.CloseContext();
            Assert.AreEqual(0, _overlapWarnings, "no frame had two event systems or two audio listeners");
        }

        [UnityTest]
        public IEnumerator BalanceChangedWhileTheMapWasHidden_ShowsWhenTheMapComesBack()
        {
            yield return OpenMap();
            var mapScene = SceneManager.GetActiveScene();
            var balance = BalanceLabel(mapScene);
            Assert.IsNotNull(balance, "the map's balance chip");
            Assert.IsFalse(Digits(balance.text).StartsWith("2500"), balance.text);

            InScene<AppTabBar>(mapScene).TabButton(AppTab.Facility).onClick.Invoke();
            yield return WaitSettled(Facility);
            // What a build order does on the Facility screen: the trusted balance changes while the map is hidden.
            Assert.IsTrue(MapCompanyStore.TryApplyTrusted(Economy("250000")));
            yield return null;
            yield return null;

            InScene<AppTabBar>(SceneManager.GetActiveScene()).TabButton(AppTab.WorldMap).onClick.Invoke();
            yield return WaitSettled(Map);
            yield return WaitForDigits(balance, "2500");
            StringAssert.StartsWith("2500", Digits(balance.text), "the map shows the balance of now, not of when it was hidden: " + balance.text);
        }

        /// <summary>
        /// The map is switched on again, not loaded: it is still greeted like a screen that was just opened. The
        /// same soft cut (the curtain), its music picked up again, and a level that was reached (and celebrated) on
        /// another screen is the new baseline, not celebrated a second time.
        /// </summary>
        [UnityTest]
        public IEnumerator ReturningToTheMap_GreetsItLikeANewlyOpenedScreen()
        {
            yield return OpenMap();
            var mapScene = SceneManager.GetActiveScene();
            var bar = InScene<AppTabBar>(mapScene);
            var root = bar.transform.parent;
            Assert.IsTrue(MapCompanyStore.TryApplyTrusted(Economy("100000", 2)));
            for (var i = 0; i < 30; i++)
                yield return null;
            var player = UiSoundPlayer.Find(bar);
            var music = player != null ? player.Music : null;
            var musicBefore = music != null && music.Playing;

            bar.TabButton(AppTab.Facility).onClick.Invoke();
            for (var i = 0; i < 600 && SceneManager.GetActiveScene().name != Facility; i++)
                yield return null;
            yield return null;
            var facilityCurtain = InScene<AppTabBar>(SceneManager.GetActiveScene()).transform.parent.Find(UiScreenCurtain.ObjectName) != null;
            yield return WaitSettled(Facility);
            if (music != null)
                Assert.IsFalse(music.Playing, "the map's music stops while the map is hidden");
            // The company reaches level 3 while the player is on the Facility screen.
            Assert.IsTrue(MapCompanyStore.TryApplyTrusted(Economy("100000", 3)));
            for (var i = 0; i < 5; i++)
                yield return null;

            InScene<AppTabBar>(SceneManager.GetActiveScene()).TabButton(AppTab.WorldMap).onClick.Invoke();
            for (var i = 0; i < 600 && SceneManager.GetActiveScene().name != Map; i++)
                yield return null;
            Assert.AreEqual(facilityCurtain, root.Find(UiScreenCurtain.ObjectName) != null, "the map comes back with the same soft cut a loaded screen gets");
            yield return WaitSettled(Map);
            for (var i = 0; i < 30; i++)
                yield return null;
            Assert.AreEqual(musicBefore, music != null && music.Playing, "the map's music picks up again");
            var overlay = root.Find(RewardOverlay.ObjectName);
            Assert.IsTrue(overlay == null || !overlay.GetComponent<RewardOverlay>().IsOpen, "a level reached on another screen is not celebrated again on the map");
        }

        [UnityTest]
        public IEnumerator LowMemory_RunsTheUnusedAssetScan_AndTheWayToAScreenDoesNot()
        {
            yield return OpenMap();
            var mapScene = SceneManager.GetActiveScene();
            var before = AppNavigation.LowMemoryCleanups;
            var returns = AppNavigation.ReturnCleanups;

            // The way to a screen leaves what was loaded in memory: an asset nothing refers to survives it.
            const string leftover = "MapStaysLoaded_UnusedTexture";
            MakeUnusedTexture(leftover);
            Assert.AreEqual(1, CountTextures(leftover));
            InScene<AppTabBar>(mapScene).TabButton(AppTab.Facility).onClick.Invoke();
            yield return WaitSettled(Facility);
            for (var i = 0; i < 10; i++)
                yield return null;
            Assert.AreEqual(before, AppNavigation.LowMemoryCleanups, "a route asks for no scan");
            Assert.AreEqual(returns, AppNavigation.ReturnCleanups, "a route asks for no scan");
            Assert.AreEqual(1, CountTextures(leftover), "the way to a screen does not scan for unused assets");

            // The device reports low memory, the way the engine raises it.
            RaiseLowMemory();
            Assert.AreEqual(before + 1, AppNavigation.LowMemoryCleanups, "low memory asks for the scan, once");
            var waited = 0f;
            while (waited < 10f && CountTextures(leftover) > 0)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }

            Assert.AreEqual(0, CountTextures(leftover), "the scan ran: the unused asset is gone");
            Assert.AreEqual(Facility, SceneManager.GetActiveScene().name);
            Assert.IsNotNull(InScene<FacilityCameraRig>(SceneManager.GetActiveScene()), "the screen showing is untouched by the scan");
            Assert.IsNotNull(MapCommandShell.Find(mapScene), "and so is the hidden map");

            InScene<AppTabBar>(SceneManager.GetActiveScene()).TabButton(AppTab.WorldMap).onClick.Invoke();
            yield return WaitSettled(Map);
        }

        /// <summary>
        /// The Facility scene keeps meshes inside its own file; the engine leaves them in memory when the scene is
        /// unloaded. One scan behind the map frees them: in a frame after the map is back and the Facility is gone,
        /// never in the frame of the tap, never on the way to a screen and never while one is up.
        /// </summary>
        [UnityTest]
        public IEnumerator TwentyFacilityVisits_LeaveNoMeshesOrMemoryBehind_AndTheScanNeverRunsOnTheWay()
        {
            yield return OpenMap();
            var mapScene = SceneManager.GetActiveScene();
            var mapBar = InScene<AppTabBar>(mapScene);
            const string leftover = "MapStaysLoaded_VisitLeftover";

            // The first visit brings in what every later visit shares; the count starts after it.
            yield return VisitFacility(mapBar, leftover, "warm-up");
            var meshes = CountMeshes(out var meshBytes);
            var memory = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            var mostMeshes = meshes;
            var mostMemory = memory;

            for (var round = 0; round < 20; round++)
            {
                yield return VisitFacility(mapBar, leftover, "visit " + round);
                var now = CountMeshes(out var bytes);
                mostMeshes = Mathf.Max(mostMeshes, now);
                mostMemory = System.Math.Max(mostMemory, UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());
                Assert.LessOrEqual(now, meshes + MeshSlack, "visit " + round + ": meshes left in memory (" + meshes + " after the first visit)");
                Assert.LessOrEqual(bytes, meshBytes + MeshByteSlack, "visit " + round + ": mesh memory (" + meshBytes + " after the first visit)");
            }

            Debug.Log("[MapStaysLoaded] meshes " + meshes + " -> most " + mostMeshes + ", mesh bytes " + meshBytes
                + ", total " + memory / 1048576f + " MB -> most " + mostMemory / 1048576f + " MB");
            Assert.Less(mostMemory - memory, MemorySlack, "total memory after twenty visits (MB before: " + memory / 1048576f + ")");
        }

        /// <summary>
        /// The player goes back to the Facility at once, before the scan behind the map has started: the route does
        /// not wait for it and the scan does not start under it. It stays owed and runs when the map is back again.
        /// </summary>
        [UnityTest]
        public IEnumerator ScreenAskedForBeforeTheScan_IsNotHeldUp_AndTheScanWaitsForTheNextReturn()
        {
            yield return OpenMap();
            var mapScene = SceneManager.GetActiveScene();
            var mapBar = InScene<AppTabBar>(mapScene);
            const string leftover = "MapStaysLoaded_BusyLeftover";
            yield return VisitFacility(mapBar, leftover, "warm-up");
            var meshes = CountMeshes(out _);

            MakeUnusedTexture(leftover);
            var cleanups = AppNavigation.ReturnCleanups;
            mapBar.TabButton(AppTab.Facility).onClick.Invoke();
            yield return WaitSettled(Facility);
            InScene<AppTabBar>(SceneManager.GetActiveScene()).TabButton(AppTab.WorldMap).onClick.Invoke();
            var frames = 0;
            while (SceneManager.GetActiveScene().name != Map && frames++ < 600)
                yield return null;
            Assert.AreEqual(Map, SceneManager.GetActiveScene().name);
            Assert.AreEqual(cleanups, AppNavigation.ReturnCleanups, "the map is back in this frame; nothing was scanned yet");
            Assert.IsTrue(AppNavigation.CleanupOwed);

            // Tapped in the first frame the map is back.
            mapBar.TabButton(AppTab.Facility).onClick.Invoke();
            frames = 0;
            while (SceneManager.GetActiveScene().name != Facility && frames++ < 600)
            {
                Assert.AreEqual(cleanups, AppNavigation.ReturnCleanups, "no scan under a screen that is on its way");
                Assert.IsFalse(AppNavigation.Cleaning);
                yield return null;
            }

            yield return WaitSettled(Facility);
            for (var i = 0; i < 20; i++)
            {
                Assert.AreEqual(cleanups, AppNavigation.ReturnCleanups, "no scan while a screen is up");
                yield return null;
            }

            Assert.IsTrue(AppNavigation.CleanupOwed, "the scan is still owed");
            Assert.AreEqual(1, CountTextures(leftover), "nothing was scanned");
            AssertOneOfEverything(Facility, "the second visit");

            InScene<AppTabBar>(SceneManager.GetActiveScene()).TabButton(AppTab.WorldMap).onClick.Invoke();
            yield return WaitSettled(Map);
            yield return WaitCleaned(cleanups + 1);
            Assert.AreEqual(0, CountTextures(leftover), "the scan ran once the map was back");
            Assert.LessOrEqual(CountMeshes(out _), meshes + MeshSlack, "both visits were cleaned up by the one scan");
        }

        // A visit that is not cleaned up leaves more than forty meshes and megabytes of mesh data behind.
        const int MeshSlack = 4;
        const long MeshByteSlack = 256 * 1024;
        const long MemorySlack = 24L * 1024 * 1024;

        /// <summary>
        /// One visit to the Facility and back, checked in every frame: no scan from the tap until the Facility is
        /// up, none while it is up, none in the frame the map is back; then exactly one, after the Facility is gone.
        /// </summary>
        static IEnumerator VisitFacility(AppTabBar mapBar, string leftover, string label)
        {
            MakeUnusedTexture(leftover);
            var cleanups = AppNavigation.ReturnCleanups;
            mapBar.TabButton(AppTab.Facility).onClick.Invoke();
            var frames = 0;
            while ((SceneManager.GetActiveScene().name != Facility || AppNavigation.Loading || AppNavigation.Unloading) && frames++ < 600)
            {
                Assert.AreEqual(cleanups, AppNavigation.ReturnCleanups, label + ": no scan on the way to the Facility");
                Assert.IsFalse(AppNavigation.Cleaning, label + ": no scan on the way to the Facility");
                yield return null;
            }

            Assert.AreEqual(Facility, SceneManager.GetActiveScene().name, label);
            for (var i = 0; i < 5; i++)
            {
                Assert.AreEqual(cleanups, AppNavigation.ReturnCleanups, label + ": no scan while the Facility is up");
                yield return null;
            }

            Assert.AreEqual(1, CountTextures(leftover), label + ": nothing was scanned yet");
            InScene<AppTabBar>(SceneManager.GetActiveScene()).TabButton(AppTab.WorldMap).onClick.Invoke();
            Assert.AreEqual(cleanups, AppNavigation.ReturnCleanups, label + ": no scan in the frame of the tap");
            frames = 0;
            while (SceneManager.GetActiveScene().name != Map && frames++ < 600)
            {
                Assert.AreEqual(cleanups, AppNavigation.ReturnCleanups, label + ": no scan before the map is back");
                yield return null;
            }

            Assert.AreEqual(Map, SceneManager.GetActiveScene().name, label);
            Assert.AreEqual(cleanups, AppNavigation.ReturnCleanups, label + ": no scan in the frame the map came back");
            frames = 0;
            while (AppNavigation.ReturnCleanups == cleanups && frames++ < 600)
            {
                yield return null;
                if (AppNavigation.ReturnCleanups != cleanups)
                {
                    Assert.IsFalse(AppNavigation.Unloading, label + ": the scan starts after the Facility is gone");
                    Assert.IsFalse(AppNavigation.Loading, label);
                    Assert.AreEqual(1, SceneManager.sceneCount, label + ": the scan starts after the Facility is gone");
                }
            }

            yield return WaitCleaned(cleanups + 1);
            Assert.AreEqual(0, CountTextures(leftover), label + ": the scan ran");
            for (var i = 0; i < 5; i++)
                yield return null;
            Assert.AreEqual(cleanups + 1, AppNavigation.ReturnCleanups, label + ": one scan per visit");
        }

        /// <summary>Waits until the scan behind the map was asked for <paramref name="count"/> times and has finished.</summary>
        static IEnumerator WaitCleaned(int count)
        {
            var waited = 0f;
            while (waited < 10f && (AppNavigation.ReturnCleanups < count || AppNavigation.Cleaning))
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }

            yield return null;
            Assert.AreEqual(count, AppNavigation.ReturnCleanups, "the scan behind the map");
            Assert.IsFalse(AppNavigation.Cleaning);
        }

        static int CountMeshes(out long bytes)
        {
            bytes = 0;
            var all = Resources.FindObjectsOfTypeAll<Mesh>();
            for (var i = 0; i < all.Length; i++)
                bytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(all[i]);
            return all.Length;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void MakeUnusedTexture(string name)
        {
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            texture.name = name;
        }

        static int CountTextures(string name)
        {
            var count = 0;
            var all = Resources.FindObjectsOfTypeAll<Texture2D>();
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == name)
                    count++;
            }

            return count;
        }

        /// <summary>
        /// Raises Application.lowMemory the way the engine does: its private CallLowMemory with the Critical memory
        /// level (the level at which the engine reports low memory).
        /// </summary>
        static void RaiseLowMemory()
        {
            var call = typeof(Application).GetMethod("CallLowMemory", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(call, "Application.CallLowMemory");
            var parameters = call.GetParameters();
            var arguments = new object[parameters.Length];
            for (var i = 0; i < parameters.Length; i++)
            {
                var type = parameters[i].ParameterType;
                arguments[i] = type.IsEnum ? System.Enum.Parse(type, "Critical") : System.Activator.CreateInstance(type);
            }

            call.Invoke(null, arguments);
        }

        static void AssertViewCamera(Component item, Camera own, string what)
        {
            if (item == null)
                return;
            var field = item.GetType().GetField("viewCamera", BindingFlags.Instance | BindingFlags.NonPublic);
            var view = field != null ? field.GetValue(item) as Camera : null;
            if (view != null)
                Assert.AreSame(own, view, what + " looks through the Facility camera");
        }

        static ClientEconomyState Economy(string balanceMinor, int level = 2)
        {
            return new ClientEconomyState(true, true, "co_tab_switch", balanceMinor, "LGC", 2, 40, level, "cfg", "rules");
        }

        static Text BalanceLabel(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var all = roots[i].GetComponentsInChildren<Text>(true);
                for (var n = 0; n < all.Length; n++)
                {
                    var parent = all[n].transform.parent;
                    if (parent != null && parent.name == MapTopHud.BalanceRootName && all[n].name == "Economy")
                        return all[n];
                }
            }

            return null;
        }

        static string Digits(string text)
        {
            var digits = new System.Text.StringBuilder();
            for (var i = 0; text != null && i < text.Length; i++)
            {
                if (char.IsDigit(text[i]))
                    digits.Append(text[i]);
            }

            return digits.ToString();
        }

        static IEnumerator WaitForDigits(Text label, string start)
        {
            var waited = 0f;
            while (waited < 3f && !Digits(label.text).StartsWith(start))
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }
        }

        static IEnumerator OpenMap()
        {
            for (var i = 0; i < 8 && EventSystem.current != null; i++)
                EventSystem.current.gameObject.SetActive(false);
            yield return SceneManager.LoadSceneAsync(Map, LoadSceneMode.Single);
            yield return null;
            yield return null;
            Assert.AreEqual(Map, SceneManager.GetActiveScene().name);
            Assert.AreEqual(1, SceneManager.sceneCount);
            Assert.IsFalse(AppNavigation.MapHidden);
            Assert.IsTrue(AppNavigation.FacilityAvailable, "Facility must be in the build list");
        }

        /// <summary>
        /// Waits for a route to end: the screen asked for is the active scene, nothing is loading and the screen
        /// that was left has finished unloading. Five seconds at most, then the test fails.
        /// </summary>
        static IEnumerator WaitSettled(string sceneName)
        {
            var waited = 0f;
            while (waited < 5f
                && (SceneManager.GetActiveScene().name != sceneName || AppNavigation.Loading || AppNavigation.Unloading))
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
            }

            yield return null;
            yield return null;
            Assert.AreEqual(sceneName, SceneManager.GetActiveScene().name, "the route ended on " + sceneName);
            Assert.IsFalse(AppNavigation.Loading);
            Assert.IsFalse(AppNavigation.Unloading);
        }

        static IEnumerator WaitStill(Camera camera)
        {
            var waited = 0f;
            var still = 0;
            var last = camera.transform.position;
            var size = camera.orthographicSize;
            while (still < 5 && waited < 3f)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
                still = camera.transform.position == last && Mathf.Approximately(camera.orthographicSize, size) ? still + 1 : 0;
                last = camera.transform.position;
                size = camera.orthographicSize;
            }

            Assert.GreaterOrEqual(still, 5, "the camera came to rest");
        }

        /// <summary>
        /// What the player has at this moment, over every loaded scene (DontSave objects included): one camera, one
        /// audio listener, one event system, one tab bar and one top bar, all of them in the screen that is showing.
        /// </summary>
        static void AssertOneOfEverything(string sceneName, string label)
        {
            var active = SceneManager.GetActiveScene();
            Assert.AreEqual(sceneName, active.name, label + ": the active scene");
            AssertOne<Camera>(active, label + ": cameras");
            AssertOne<AudioListener>(active, label + ": audio listeners");
            AssertOne<EventSystem>(active, label + ": event systems");
            AssertOne<AppTabBar>(active, label + ": tab bars");
            Assert.IsNotNull(EventSystem.current, label);
            Assert.AreEqual(active, EventSystem.current.gameObject.scene, label + ": input belongs to the screen showing");

            // Every top bar has one balance chip.
            var bars = 0;
            var all = Resources.FindObjectsOfTypeAll<RectTransform>();
            for (var i = 0; i < all.Length; i++)
            {
                var item = all[i];
                if (item == null || item.name != MapTopHud.BalanceRootName || !item.gameObject.activeInHierarchy || !item.gameObject.scene.isLoaded)
                    continue;
                bars++;
                Assert.AreEqual(active, item.gameObject.scene, label + ": the top bar belongs to the screen showing");
            }

            Assert.AreEqual(1, bars, label + ": top bars");
        }

        static void AssertOne<T>(Scene active, string what) where T : Behaviour
        {
            var count = 0;
            var all = Resources.FindObjectsOfTypeAll<T>();
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !all[i].isActiveAndEnabled || !all[i].gameObject.scene.isLoaded)
                    continue;
                count++;
                Assert.AreEqual(active, all[i].gameObject.scene, what + ": in the screen showing");
            }

            Assert.AreEqual(1, count, what);
        }

        /// <summary>Live map layers (they are DontSave roots): how many exist, and how many of them are switched on.</summary>
        static void AssertMapLayers(int live, int enabled, string label)
        {
            AssertLayer<MapRouteLayer>(live, enabled, label + ": route layers");
            AssertLayer<MapRoadNetworkLayer>(live, enabled, label + ": road network layers");
            AssertLayer<MapRoadEventLayer>(live, enabled, label + ": road event layers");
            AssertLayer<MapRoutePreviewLayer>(live, enabled, label + ": route preview layers");
        }

        static void AssertLayer<T>(int live, int enabled, string what) where T : Behaviour
        {
            var found = 0;
            var on = 0;
            var all = Resources.FindObjectsOfTypeAll<T>();
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !(all[i].gameObject.scene.IsValid() || (all[i].gameObject.hideFlags & HideFlags.DontSave) != 0))
                    continue;
                found++;
                if (all[i].isActiveAndEnabled)
                    on++;
            }

            Assert.AreEqual(live, found, what + " that exist");
            Assert.AreEqual(enabled, on, what + " that are on");
        }

        /// <summary>Enabled behaviours of <paramref name="scene"/>, DontSave objects included.</summary>
        static int EnabledIn(Scene scene)
        {
            var count = 0;
            var all = Resources.FindObjectsOfTypeAll<Behaviour>();
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.scene == scene && all[i].isActiveAndEnabled)
                    count++;
            }

            return count;
        }

        static T InScene<T>(Scene scene) where T : Component
        {
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            return null;
        }
    }
}
