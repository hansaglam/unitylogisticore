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
    ///
    /// Item 2: every accept result (accepted, a backend error, the LIVE_HOLD refusal) is a notice right above the
    /// accept button, not a small line under the Contracts header.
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

        // --- 2: the accept result next to the accept button ----------------------------------------------------------

        [Test]
        public void Accept_LiveHoldRefusal_IsANoticeAtTheButton_TrEnDe_844And1920()
        {
            foreach (var locale in Locales)
            {
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = locale + " " + Screens[s].x + "x" + Screens[s].y + " LIVE_HOLD";
                    WithFreshMapScene(locale, s, true, (shell, jobs) =>
                    {
                        // The emulator read, no command invoker: live commands are held (the owner's run).
                        BindRead(null);
                        OpenManisaWithOneTap(shell, label);
                        Assert.IsFalse(jobs.TryAccept(), label + " nothing is sent");
                        Assert.AreEqual(OpsContent.ErrorLiveHold, MapJobsAccept.MessageKey, label);
                        AssertNotice(jobs, MapJobsView.AcceptNotice.Error, OpsContent.ErrorLiveHold, true, label);
                        AssertGoesAway(jobs, label);
                    });
                }
            }
        }

        [Test]
        public void Accept_BackendError_IsANoticeAtTheButton_TrEnDe_844And1920()
        {
            foreach (var locale in Locales)
            {
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = locale + " " + Screens[s].x + "x" + Screens[s].y + " error";
                    WithFreshMapScene(locale, s, true, (shell, jobs) =>
                    {
                        ClientConnectionAuthorization.ApproveForTests();
                        BindRead((_, __) => throw new ClientCommandException("CONTRACT_QUOTA_REACHED"));
                        OpenManisaWithOneTap(shell, label);
                        Assert.IsTrue(jobs.TryAccept(), label + " the accept went out");
                        Assert.AreEqual(MapJobsAcceptPhase.Failed, MapJobsAccept.Phase, label);
                        AssertNotice(jobs, MapJobsView.AcceptNotice.Error, OpsContent.JobsAcceptQuota, true, label);
                        AssertGoesAway(jobs, label);
                    });
                }
            }
        }

        [Test]
        public void Accept_Success_IsANoticeAtTheButton_TrEnDe_844And1920()
        {
            foreach (var locale in Locales)
            {
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = locale + " " + Screens[s].x + "x" + Screens[s].y + " accepted";
                    WithFreshMapScene(locale, s, true, (shell, jobs) =>
                    {
                        ClientConnectionAuthorization.ApproveForTests();
                        BindRead((name, payload) =>
                        {
                            Assert.AreEqual(ClientCallableCatalog.AcceptContract, name, label);
                            return Envelope(Map(
                                "contractId", Fb12OfferFixture.Manisa,
                                "status", "accepted",
                                "acceptedAt", "2026-12-14T10:00:00.000Z",
                                "reward", "689000",
                                "currency", "LGC",
                                "scale", 2L,
                                "routeId", Fb12OfferFixture.ManisaRoute,
                                "equipmentReserved", false));
                        });
                        OpenManisaWithOneTap(shell, label);
                        Assert.IsTrue(jobs.TryAccept(), label + " the accept went out");
                        Assert.IsTrue(MapJobsStore.Current.TryGet(Fb12OfferFixture.Manisa, out var item), label);
                        Assert.AreEqual(MapJobContractStatus.Accepted, item.ContractStatus, label + " the trusted read says accepted");
                        // The accepted job may leave the Available tab; the notice then sits at the panel's bottom.
                        AssertNotice(jobs, MapJobsView.AcceptNotice.Success, OpsContent.JobsAcceptDone, jobs.AcceptButton.gameObject.activeInHierarchy, label);
                        AssertGoesAway(jobs, label);
                    });
                }
            }
        }

        [Test]
        public void Accept_InTheRouteDemo_IsANoticeAtTheButtonToo_Tr1920()
        {
            WithFreshMapScene(LocaleCodes.Turkish, 1, true, (shell, jobs) =>
            {
                ClientJobsRuntime.HoldNoSessionForTests();
                MapDispatchDemo.Begin();
                shell.ShowCity(Ankara);
                Assert.IsTrue(shell.CityPanel.TapOffer(0), "the demo's first job");
                Assert.IsTrue(jobs.TryAccept(), "the demo answers the accept");
                AssertNotice(jobs, MapJobsView.AcceptNotice.Success, OpsContent.JobsAcceptDone, false, "demo");
                AssertGoesAway(jobs, "demo");
                MapDispatchDemo.End();
            });
        }

        static void AssertNotice(MapJobsView jobs, MapJobsView.AcceptNotice kind, string key, bool atButton, string label)
        {
            Assert.AreEqual(kind, jobs.NoticeKind, label);
            Assert.IsTrue(jobs.NoticeVisible, label + " the notice shows");
            Assert.AreEqual(Copy(key), jobs.NoticeText, label + " the notice reads the localized copy");
            Assert.IsFalse(jobs.StatusText.Contains(Copy(key)), label + " not in the small line under the header any more");
            var notice = World(jobs.NoticeRect);
            var font = jobs.NoticeRect.GetComponentInChildren<Text>();
            Assert.GreaterOrEqual(font.fontSize, jobs.AcceptLabel.fontSize, label + " as large as the accept button's text");
            Assert.IsTrue(MapTextFit.WordsFit(font), label + " no word is cut");
            Assert.LessOrEqual(font.preferredHeight, font.rectTransform.rect.height + 0.5f, label + " every line of the notice shows");
            var panel = World((RectTransform)jobs.transform);
            Assert.IsTrue(Contains(panel, notice), label + " inside the panel");
            foreach (var button in new[] { jobs.AcceptButton, jobs.OriginButton, jobs.DestinationButton })
            {
                if (button == null || !button.gameObject.activeInHierarchy)
                    continue;
                Assert.IsFalse(Overlaps(notice, World((RectTransform)button.transform)), label + " the notice does not cover " + button.name);
            }

            if (atButton)
            {
                var accept = World((RectTransform)jobs.AcceptButton.transform);
                Assert.IsTrue(jobs.AcceptButton.gameObject.activeInHierarchy, label);
                var gap = notice.yMin - accept.yMax;
                Assert.GreaterOrEqual(gap, -0.5f, label + " above the accept button");
                Assert.LessOrEqual(gap, accept.height * 0.5f, label + " right above the accept button (gap " + gap + ")");
                Assert.IsTrue(notice.xMin <= accept.xMax && notice.xMax >= accept.xMin, label + " over the accept button's column");
            }
        }

        /// <summary>The notice goes after <see cref="MapJobsView.NoticeSeconds"/>, and at once at the next action.</summary>
        static void AssertGoesAway(MapJobsView jobs, string label)
        {
            var until = jobs.NoticeUntil;
            Assert.Greater(until, 0f, label + " the notice has an end");
            jobs.TickNotice(until - 0.1f);
            Assert.IsTrue(jobs.NoticeVisible, label + " still readable just before its time");
            jobs.TickNotice(until + 0.01f);
            Assert.IsFalse(jobs.NoticeVisible, label + " gone after " + MapJobsView.NoticeSeconds + " s");
            Assert.AreEqual(MapJobsView.AcceptNotice.None, jobs.NoticeKind, label);
            jobs.Refresh();
            Assert.IsFalse(jobs.NoticeVisible, label + " a refresh does not bring it back");
            Assert.IsFalse(jobs.StatusText.Contains(Copy(MapJobsAccept.MessageKey ?? "")) && !string.IsNullOrEmpty(MapJobsAccept.MessageKey),
                label + " nor moves it to the header line");

            // The next action ends a shown notice at once (here a step tab; a route pick, back or a row tap do the same).
            if (!jobs.DetailVisible || !jobs.RouteCard.StepsShown)
                return;
            if (jobs.AcceptButton.gameObject.activeInHierarchy && jobs.TryAccept() || jobs.NoticeVisible)
            {
                Assert.IsTrue(jobs.NoticeVisible, label + " again");
                jobs.RouteCard.StepButton(0).onClick.Invoke();
                Assert.IsFalse(jobs.NoticeVisible, label + " the next tap ends it");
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
