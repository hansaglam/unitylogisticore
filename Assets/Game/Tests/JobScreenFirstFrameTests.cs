using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using static LogistiCore.Tests.Fb12JobScreenChecks;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner test fb12 (integration 5e48160, emulator, 1920×1080, tr): the big job screen opened by one tap on
    /// Ankara → Manisa (a single-route offer) showed "…" on its three step tabs, no route row under "Rota seç" and a big
    /// gap under the title; a little scroll fixed it all. The views measured text before the rows had their real
    /// width. These tests open the screen exactly as the player does (one tap in the city panel of the real
    /// WorldMapVerticalSlice scene, freshly loaded, with the emulator's offer DTO parsed by the client) and check the
    /// state of that one call: no scroll, no second layout, no waiting.
    /// </summary>
    public sealed class JobScreenFirstFrameTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";
        const string Ankara = "tr-06-ankara";
        const string Uid = "uid-fb12";

        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f),
            new Vector2(1920f, 1080f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(47f, 21f, 750f, 369f),
            new Rect(0f, 0f, 1920f, 1080f)
        };

        static readonly string[] Locales = { LocaleCodes.Turkish, LocaleCodes.English, LocaleCodes.German };

        ClientEnvironmentSettings _settings;

        [SetUp]
        public void SetUp()
        {
            Reset();
        }

        [TearDown]
        public void TearDown()
        {
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            _settings = null;
            Reset();
            ClientJobsRuntime.ReleaseNoSessionForTests();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            LocaleService.TrySelect(LocaleCodes.English);
        }

        static void Reset()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientEmulatorLiveAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            MapJobsContractsRead.ResetForTests();
            MapJobsAccept.ResetForTests();
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
        }

        // --- 1: the first frame of the big job screen ----------------------------------------------------------------

        [Test]
        public void OneTapOnARealOffer_FirstFrameHasWholeTabsTheRouteRowAndNoGap_TrEnDe_844And1920()
        {
            foreach (var locale in Locales)
            {
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = locale + " " + Screens[s].x + "x" + Screens[s].y;
                    // A fresh scene each time: the views are built anew, as at the player's first open.
                    WithFreshMapScene(locale, s, false, (shell, jobs) =>
                    {
                        OpenManisaWithOneTap(shell, label);
                        Canvas.ForceUpdateCanvases();
                        AssertFirstFrame(jobs, label, Screens[s].x >= 1900f);
                    });
                }
            }
        }

        // --- scene, data and helpers ---------------------------------------------------------------------------------

        void WithFreshMapScene(string locale, int screen, bool bound, System.Action<MapCommandShell, MapJobsView> body)
        {
            Reset();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            Assert.IsTrue(LocaleService.TrySelect(locale), locale);
            if (!bound)
            {
                ClientJobsRuntime.HoldNoSessionForTests();
                Assert.IsTrue(MapJobsStore.TryApplyTrusted(Fb12OfferFixture.Snapshot(Fb12OfferFixture.Page())), "the emulator offers apply");
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var canvas = shell.GetComponentInParent<Canvas>();
                var bar = shell.AttachTabBar(canvas.transform as RectTransform);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                canvas.scaleFactor = MapHudLayout.CanvasScale(Screens[screen].x, Screens[screen].y);
                shell.Apply(Screens[screen].x, Screens[screen].y, Safes[screen]);
                bar.Apply(Screens[screen].x, Screens[screen].y, Safes[screen]);
                body(shell, shell.Management != null ? shell.Management.Jobs : null);
            }
            finally
            {
                if (!bound)
                    ClientJobsRuntime.ReleaseNoSessionForTests();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
                Reset();
            }
        }

        /// <summary>The emulator read session with the fb12 offers (then the accepted row) and an optional command invoker.</summary>
        void BindRead(ClientCommandInvoker commands)
        {
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            _settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            _settings.Configure(
                ClientBackendEnvironment.LocalEmulator,
                ClientProtocol.DemoProjectId,
                "local-app",
                "fake-api-key",
                "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort,
                ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin,
                ClientProtocol.FunctionsRegion);
            var accepted = false;
            var read = new ClientReadSession();
            read.SetInvoker((name, payload) =>
            {
                if (name != ClientCallableCatalog.GetMyContracts)
                    return Envelope(Map("items", new List<object>(), "nextCursor", null));
                return Envelope(accepted ? Fb12OfferFixture.AcceptedPage() : Fb12OfferFixture.Page());
            });
            ClientJobsRuntime.BindForTests(
                new ClientBackendStatus(ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, ""),
                read,
                _settings);
            if (commands != null)
            {
                ClientJobsRuntime.SetCommandInvokerForTests((name, payload) =>
                {
                    var result = commands(name, payload);
                    accepted = true;
                    return result;
                });
            }

            ClientJobsRuntime.NotifyAuth(Uid);
            Assert.IsTrue(MapJobsStore.Current.TryGet(Fb12OfferFixture.Manisa, out _), "the emulator read applied the offers");
        }

        /// <summary>The player's path: Ankara's city panel, one tap on the Manisa job.</summary>
        static void OpenManisaWithOneTap(MapCommandShell shell, string label)
        {
            shell.ShowCity(Ankara);
            var panel = shell.CityPanel;
            var index = -1;
            for (var i = 0; i < panel.OfferRowCount; i++)
            {
                if (panel.OfferId(i) == Fb12OfferFixture.Manisa)
                    index = i;
            }

            Assert.GreaterOrEqual(index, 0, label + " Ankara's panel lists the Manisa job");
            Assert.IsTrue(panel.TapOffer(index), label);
            var jobs = shell.Management.Jobs;
            Assert.IsTrue(shell.Management.Expanded, label + " one tap: the big screen");
            Assert.AreEqual(Fb12OfferFixture.Manisa, jobs.SelectedId, label);
        }

        static Dictionary<string, object> Envelope(Dictionary<string, object> result)
        {
            return Map("protocolVersion", 1L, "serverTime", System.DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"), "result", result);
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

namespace LogistiCore.Tests
{
    /// <summary>The engine-free half: the fb12 offer fixture reads as the emulator read does (single route, 602 km).</summary>
    public sealed class Fb12OfferFixtureTests
    {
        [Test]
        public void Fixture_ParsesAsTheEmulatorContractsRead()
        {
            var jobs = Fb12OfferFixture.Snapshot(Fb12OfferFixture.Page());
            Assert.AreEqual(MapJobsStatus.Ready, jobs.Status);
            Assert.IsFalse(jobs.Synthetic, "a trusted read, not a fixture snapshot");
            Assert.AreEqual(3, jobs.Items.Length);
            Assert.IsTrue(jobs.TryGet(Fb12OfferFixture.Manisa, out var manisa));
            Assert.AreEqual(MapJobContractStatus.Offered, manisa.ContractStatus);
            Assert.AreEqual("tr-06-ankara", manisa.OriginCityId);
            Assert.AreEqual("tr-45-manisa", manisa.DestinationCityId);
            Assert.IsTrue(manisa.HasSingleRoute, "the owner's job had one route");
            Assert.AreEqual(Fb12OfferFixture.ManisaRoute, manisa.RouteOptions[0].RouteId);
            Assert.AreEqual(Fb12OfferFixture.ManisaKm, manisa.RouteOptions[0].DistanceKm);
            Assert.AreEqual(2, manisa.Candidates.Length);
            Assert.IsTrue(jobs.TryGet(Fb12OfferFixture.Kahramanmaras, out var cold));
            Assert.IsTrue(cold.ColdChain);
            Assert.IsTrue(cold.HasSingleRoute);
            Assert.IsTrue(jobs.TryGet(Fb12OfferFixture.Izmir, out var izmir));
            Assert.AreEqual(2, izmir.RouteOptions.Length);

            var accepted = Fb12OfferFixture.Snapshot(Fb12OfferFixture.AcceptedPage());
            Assert.IsTrue(accepted.TryGet(Fb12OfferFixture.Manisa, out var done));
            Assert.AreEqual(MapJobContractStatus.Accepted, done.ContractStatus);
        }
    }
}
