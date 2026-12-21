using System.Collections;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using HudAdapter = LogistiCore.Facility.FacilityHudAdapter;
using TruckLoopDriver = LogistiCore.Facility.FacilityTruckLoopDriver;

namespace LogistiCore.Tests
{
    public sealed class AppShellPlayModeTests
    {
        int _eventSystemWarnings;

        [UnityTest]
        public IEnumerator FacilityTab_OpensTheFacilitySceneWithTheTopBarAndTabBar()
        {
            _eventSystemWarnings = 0;
            Application.logMessageReceived += OnLog;
            try
            {
                ReleaseEventSystems();
                yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
                yield return null;
                yield return null;
                _eventSystemWarnings = 0;
                Assert.IsTrue(AppNavigation.FacilityAvailable, "Facility must be in the build list");

                for (var i = 0; i < 3; i++)
                {
                    // A real load through the tab (next to the map, which stays loaded): the regression was an
                    // Awake that ran before the scene counted as loaded and silently made no chrome.
                    AppNavigation.ShowTab(AppTab.Facility);
                    yield return WaitSettled(AppNavigation.FacilitySceneName);
                    AssertSettled(AppNavigation.FacilitySceneName, ScreenLayoutMode.Landscape);
                    var shell = FindInActiveScene<FacilityShell>();
                    Assert.IsNotNull(shell, "FacilityShell missing on cycle " + i);
                    Assert.AreEqual(1, CountInActiveScene<FacilityShell>());
                    Assert.IsTrue(shell.gameObject.activeInHierarchy);
                    Assert.IsNotNull(shell.TopBar);
                    Assert.IsTrue(shell.TopBar.Header.gameObject.activeInHierarchy);
                    Assert.Greater(shell.TopBar.Header.rect.height, 1f);
                    Assert.AreEqual("LogistiCore", shell.TopBar.BrandText);
                    var tabs = FindInActiveScene<AppTabBar>();
                    Assert.IsNotNull(tabs);
                    Assert.AreEqual(1, CountInActiveScene<AppTabBar>());
                    Assert.AreEqual(AppTab.Facility, tabs.Active);
                    Assert.AreEqual(1, CountInActiveScene<EventSystem>());
                    // The facility HUD reads the scene's truck loop; only a scene without one gets the demo.
                    Assert.IsNotNull(shell.Hud, "FacilityHud missing on cycle " + i);
                    Assert.IsNotNull(shell.Hud.Source, "FacilityHud has no source on cycle " + i);
                    var truckLoop = FindInActiveScene<TruckLoopDriver>();
                    if (truckLoop != null && truckLoop.isActiveAndEnabled)
                    {
                        Assert.IsInstanceOf<HudAdapter>(shell.Hud.Source, "the HUD reads the truck loop on cycle " + i);
                        Assert.AreSame(truckLoop, ((HudAdapter)shell.Hud.Source).Driver);
                        Assert.IsNull(shell.Hud.Demo, "no demo next to the real loop on cycle " + i);
                    }
                    else
                    {
                        Assert.IsNotNull(shell.Hud.Demo, "the demo stands in without a truck loop on cycle " + i);
                    }

                    // The player can leave: the World Map tab goes back to the map.
                    tabs.TabButton(AppTab.WorldMap).onClick.Invoke();
                    yield return WaitSettled(AppNavigation.MapSceneName);
                    AssertSettled(AppNavigation.MapSceneName, ScreenLayoutMode.Landscape);
                    Assert.IsNotNull(FindInActiveScene<MapCommandShell>());
                }

                Assert.AreEqual(0, _eventSystemWarnings);
            }
            finally
            {
                // No ClearMapRequest here: it is internal to the edit-mode tests, and the last World Map
                // tap above already handed its request to the map.
                Application.logMessageReceived -= OnLog;
            }
        }

        [UnityTest]
        public IEnumerator MapAndCompany_TenCyclesKeepOneEventSystemAndTheRequestedLayout()
        {
            _eventSystemWarnings = 0;
            Application.logMessageReceived += OnLog;
            try
            {
                // The game opens on the map, the first build scene; there is no Home screen.
                ReleaseEventSystems();
                yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
                yield return null;
                yield return null;

                // The bootstrap scene can overlap this first load. Product transitions
                // go through AppNavigation, which is what the cycles below exercise.
                _eventSystemWarnings = 0;
                AssertSettled(AppNavigation.MapSceneName, ScreenLayoutMode.Landscape);

                for (var i = 0; i < 10; i++)
                {
                    AssertSettled(AppNavigation.MapSceneName, ScreenLayoutMode.Landscape);
                    Assert.AreEqual(1, CountInActiveScene<MapCameraRig>(), "Cycle " + i);
                    Assert.AreEqual(0, CountInActiveScene<CompanyShell>(), "Cycle " + i);
                    var map = FindInActiveScene<MapCommandShell>();
                    Assert.IsNotNull(map, "MapCommandShell missing on cycle " + i);
                    Assert.AreEqual(1, CountInActiveScene<MapCommandShell>());
                    Assert.IsTrue(map.gameObject.activeInHierarchy);
                    Assert.IsNull(FindNamed(map.transform, "Home"));
                    Assert.IsNotNull(map.RegionButton);
                    Assert.IsFalse(map.RegionMenuOpen);
                    Assert.AreEqual(MapCommandShell.PanelState.Closed, map.State);
                    Assert.IsFalse(map.ContextOpen);
                    Assert.IsTrue(map.RegionButton.interactable);
                    var tabs = FindInActiveScene<AppTabBar>();
                    Assert.IsNotNull(tabs);
                    Assert.AreEqual(1, CountInActiveScene<AppTabBar>());
                    Assert.AreEqual(AppTab.WorldMap, tabs.Active);

                    if (i == 0)
                    {
                        map.Apply(1320f, 2868f, new Rect(0f, 0f, 1320f, 2868f));
                        Assert.IsTrue(map.gameObject.activeInHierarchy);
                        map.Apply(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f));
                        Assert.Greater(map.Viewport.width, 400f);
                        Assert.IsTrue(map.RegionButton.interactable);
                        Assert.GreaterOrEqual(map.RegionButton.GetComponent<RectTransform>().rect.height, 28f);

                        var rows = map.GetComponentsInChildren<Button>(true);
                        for (var r = 0; r < rows.Length; r++)
                            Assert.AreNotEqual("CurrentMode", rows[r].name);

                        // Fleet left the rail for the bottom tab bar.
                        var fleetRow = tabs.TabButton(AppTab.Fleet);
                        Assert.IsNotNull(fleetRow);
                        Assert.IsNull(FindNamed(map.transform, "Page"));
                        yield return WaitForLabel(fleetRow, "Fleet", "Filo", "Flotte");
                        fleetRow.onClick.Invoke();
                        yield return null;
                        Assert.AreEqual(AppNavigation.MapSceneName, SceneManager.GetActiveScene().name);
                        Assert.AreEqual(AppTab.Fleet, tabs.Active);
                        Assert.AreEqual(MapCommandShell.PanelState.Module, map.State);
                        var bodyReady = 0f;
                        while (bodyReady < 8f && string.IsNullOrEmpty(map.ModuleBody))
                        {
                            bodyReady += Time.unscaledDeltaTime;
                            yield return null;
                        }

                        Assert.That(
                            map.ModuleBody,
                            Is.EqualTo("No live fleet data connection.")
                                .Or.EqualTo("Canlı filo verisi bağlantısı yok.")
                                .Or.EqualTo("Keine Live-Fuhrparkverbindung."));
                        Assert.IsTrue(map.ManagementOpen);
                        Assert.AreEqual(MapModule.Fleet, map.ActiveModule);
                        map.CloseContext();
                        Assert.AreEqual(MapCommandShell.PanelState.Closed, map.State);
                        Assert.IsFalse(map.ContextOpen);
                    }

                    var companyTab = tabs.TabButton(AppTab.Company);
                    Assert.IsNotNull(companyTab);
                    yield return WaitForLabel(companyTab, "Company", "Şirket", "Unternehmen");
                    companyTab.onClick.Invoke();
                    yield return WaitSettled(AppNavigation.CompanySceneName);

                    AssertSettled(AppNavigation.CompanySceneName, ScreenLayoutMode.Landscape);
                    Assert.AreEqual(1, CountInActiveScene<CompanyShell>());
                    Assert.AreEqual(0, CountInActiveScene<MapCommandShell>());
                    Assert.AreEqual(0, CountInActiveScene<MapCameraRig>());
                    // fb9: every visit to another tab used to leave four more map layers running. The map now stays
                    // loaded behind the Company screen, so there is exactly one of each, switched off, on every cycle.
                    AssertOneHidden<MapRouteLayer>("Route layers on cycle " + i);
                    AssertOneHidden<MapRoadNetworkLayer>("Road layers on cycle " + i);
                    AssertOneHidden<MapRoadEventLayer>("Event layers on cycle " + i);
                    AssertOneHidden<MapRoutePreviewLayer>("Preview layers on cycle " + i);
                    var company = FindInActiveScene<CompanyShell>();
                    Assert.IsNotNull(company);
                    Assert.IsNull(FindNamed(company.transform, "Home"));
                    company.Apply(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f));
                    Assert.IsNotNull(company.MarketButton);
                    Assert.IsTrue(company.MarketButton.interactable);
                    Assert.IsNotNull(company.TabBar);
                    Assert.AreEqual(AppTab.Company, company.TabBar.Active);
                    Assert.IsNotNull(company.TopBar);
                    Assert.AreEqual("LogistiCore", company.TopBar.BrandText);
                    Assert.IsTrue(company.TopBar.RegionChip.interactable);
                    // One design pattern (owner, 21 Dec): the locked Marketplace reads "Marketplace · Coming soon".
                    yield return WaitForLabel(company.MarketButton, "Marketplace \u00b7 Coming soon", "Pazar \u00b7 Yakında", "Marktplatz \u00b7 Demnächst");
                    var ready = 0f;
                    while (ready < 8f && string.IsNullOrEmpty(company.TitleText))
                    {
                        ready += Time.unscaledDeltaTime;
                        yield return null;
                    }

                    // The card's title row; the old "Not connected yet" box is gone (values read "—" in place).
                    Assert.That(company.TitleText, Is.EqualTo("Company").Or.EqualTo("Şirket").Or.EqualTo("Unternehmen"));
                    var texts = company.CardTexts();
                    for (var t = 0; t < texts.Length; t++)
                    {
                        StringAssert.DoesNotContain("not connected", texts[t].text.ToLowerInvariant());
                        StringAssert.DoesNotContain("bağlı değil", texts[t].text.ToLowerInvariant());
                    }

                    company.TabBar.TabButton(AppTab.WorldMap).onClick.Invoke();
                    yield return WaitSettled(AppNavigation.MapSceneName);
                }

                AssertSettled(AppNavigation.MapSceneName, ScreenLayoutMode.Landscape);
                Assert.AreEqual(0, CountInActiveScene<CompanyShell>());
                Assert.AreEqual(0, _eventSystemWarnings, "EventSystem overlap warning during navigation.");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
        }

        [UnityTest]
        public IEnumerator CompanyRegionChip_NamesTheMapRegionAndOpensTheRegionMenu()
        {
            ReleaseEventSystems();
            yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;

            var map = FindInActiveScene<MapCommandShell>();
            Assert.IsNotNull(map);
            Assert.IsTrue(map.SelectRegion(2));
            Assert.AreEqual(2, AppNavigation.LastRegion);
            yield return null;

            FindInActiveScene<AppTabBar>().TabButton(AppTab.Company).onClick.Invoke();
            yield return WaitSettled(AppNavigation.CompanySceneName);
            AssertSettled(AppNavigation.CompanySceneName, ScreenLayoutMode.Landscape);
            var company = FindInActiveScene<CompanyShell>();
            Assert.IsNotNull(company);
            var chip = company.TopBar.RegionChip;
            Assert.IsNotNull(chip);
            Assert.AreEqual(ShellTopBar.RegionChipName, chip.name);

            // The chip names the region the map showed last.
            var waited = 0f;
            while (waited < 8f && string.IsNullOrEmpty(company.TopBar.RegionLabel))
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.That(company.TopBar.RegionLabel, Is.EqualTo("Europe").Or.EqualTo("Avrupa").Or.EqualTo("Europa"));

            chip.onClick.Invoke();
            yield return WaitSettled(AppNavigation.MapSceneName);
            AssertSettled(AppNavigation.MapSceneName, ScreenLayoutMode.Landscape);
            map = FindInActiveScene<MapCommandShell>();
            Assert.IsNotNull(map);
            Assert.AreEqual(1, CountInActiveScene<MapCommandShell>());
            Assert.IsTrue(map.RegionMenuOpen, "The map did not open on its region menu.");
            Assert.AreEqual(AppTab.WorldMap, FindInActiveScene<AppTabBar>().Active);
            Assert.IsFalse(AppNavigation.TryTakeRegionMenuRequest());
            map.ToggleRegionMenu();
            Assert.IsFalse(map.RegionMenuOpen);
            Assert.IsTrue(map.SelectRegion(AppNavigation.DefaultRegion));
        }

        [UnityTest]
        public IEnumerator RegionNavigation_RendersLocalesAndFocusesEveryPreset()
        {
            ReleaseEventSystems();
            yield return SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            yield return null;
            yield return null;

            var shell = FindInActiveScene<MapCommandShell>();
            var rig = FindInActiveScene<MapCameraRig>();
            var markers = FindInActiveScene<MapMarkerLayer>();
            Assert.IsNotNull(shell);
            Assert.IsNotNull(rig);
            Assert.IsNotNull(markers);
            Assert.AreEqual(1, EnabledEventSystems());

            var ready = 0f;
            while (!LogistiCore.Localization.LocaleService.IsReady && ready < 8f)
            {
                ready += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsTrue(LogistiCore.Localization.LocaleService.IsReady, "LocaleService did not initialize in Play Mode.");
            Assert.IsNotNull(FindSceneText("Logisti"));
            Assert.IsNotNull(FindSceneText("Core"));

            var locales = new[] { "tr", "en", "de" };
            var names = new[]
            {
                new[] { "Dünya", "Türkiye", "Avrupa", "Asya", "Afrika", "Kuzey Amerika", "Güney Amerika", "Okyanusya" },
                new[] { "World", "Turkey", "Europe", "Asia", "Africa", "North America", "South America", "Oceania" },
                new[] { "Welt", "Türkei", "Europa", "Asien", "Afrika", "Nordamerika", "Südamerika", "Ozeanien" }
            };
            var france = new[] { "Fransa", "France", "Frankreich" };
            var istanbul = new[] { "İstanbul", "Istanbul", "Istanbul" };
            for (var locale = 0; locale < locales.Length; locale++)
            {
                Assert.IsTrue(LogistiCore.Localization.LocaleService.TrySelect(locales[locale]), locales[locale]);
                yield return null;
                yield return null;
                shell.ToggleRegionMenu();
                Assert.IsTrue(shell.RegionMenuOpen, locales[locale]);
                for (var i = 0; i < 8; i++)
                {
                    var row = FindNamed(shell.transform, "Region" + i);
                    var label = FindNamed(row, "Name").GetComponent<Text>();
                    var waited = 0f;
                    while (label.text != names[locale][i] && waited < 4f)
                    {
                        waited += Time.unscaledDeltaTime;
                        yield return null;
                    }

                    Assert.AreEqual(names[locale][i], label.text, locales[locale] + " row " + i);
                }

                shell.ToggleRegionMenu();
                Assert.IsFalse(shell.RegionMenuOpen);
                var rail = FindInActiveScene<MapCommandShell>().RegionButton;
                Assert.IsNotNull(rail);
                var fleet = FindInActiveScene<AppTabBar>().TabButton(AppTab.Fleet);
                yield return WaitForLabel(fleet, "Fleet", "Filo", "Flotte");
            }

            Assert.IsTrue(LogistiCore.Localization.LocaleService.TrySelect("en"));
            yield return null;
            var europeCenter = Vector2.zero;
            var europeSize = 0f;
            for (var i = 0; i < 8; i++)
            {
                var started = Time.realtimeSinceStartup;
                Assert.IsTrue(shell.SelectRegion(i), "region " + i);
                Assert.IsFalse(shell.RegionMenuOpen);
                Assert.AreEqual((MapScope)i, rig.Scope);
                Assert.AreEqual(i, shell.RegionIndex);
                if (i == 0)
                {
                    var posed = new Vector2(rig.transform.position.x, rig.transform.position.y);
                    Assert.Greater((posed - rig.TargetCenter).sqrMagnitude, 1f, "World selection snapped.");
                }

                yield return WaitForFrame(rig);
                Assert.Less(Time.realtimeSinceStartup - started, 3f, "region " + i + " stalled");
                var chip = FindNamed(FindNamed(shell.transform, "RegionChip"), "Name");
                Assert.AreEqual(names[1][i], chip.GetComponent<Text>().text, "chip " + i);
                if (i == 2)
                {
                    europeCenter = rig.TargetCenter;
                    europeSize = rig.TargetOrthographicSize;
                    var seen = 0f;
                    var country = FindSceneText(france[1]);
                    while (country == null && seen < 3f)
                    {
                        seen += Time.unscaledDeltaTime;
                        country = FindSceneText(france[1]);
                        if (country == null)
                            country = FindSceneText("Germany");
                        yield return null;
                    }

                    Assert.IsNotNull(country, "No country name was drawn at the Europe frame.");
                }

                if (i == 1)
                {
                    var seen = 0f;
                    var city = FindSceneText(istanbul[1]);
                    while (city == null && seen < 3f)
                    {
                        seen += Time.unscaledDeltaTime;
                        city = FindSceneText(istanbul[1]);
                        if (city == null)
                            city = FindSceneText("Ankara");
                        yield return null;
                    }

                    Assert.IsNotNull(city, "No Turkish city name was drawn at the Turkey frame. " + CityLabelReport(rig, markers));
                }
            }

            Assert.IsTrue(shell.SelectRegion(2));
            yield return WaitForFrame(rig);
            rig.PanScreenDelta(new Vector2(80f, -30f));
            Assert.IsTrue(rig.UserAdjusted);
            Assert.AreEqual(2, shell.RegionIndex);
            var panned = rig.TargetCenter;
            rig.ZoomAtScreen(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), 1.15f);
            Assert.IsTrue(shell.SelectRegion(2));
            Assert.AreEqual(europeCenter, rig.TargetCenter);
            Assert.AreEqual(europeSize, rig.TargetOrthographicSize, 0.01f);
            Assert.AreNotEqual(panned, rig.TargetCenter);
            Assert.IsFalse(rig.UserAdjusted);

            Assert.IsTrue(shell.SelectRegion(7));
            var flightStart = new Vector2(rig.transform.position.x, rig.transform.position.y);
            Assert.Greater((flightStart - rig.TargetCenter).sqrMagnitude, 1f, "Oceania selection snapped.");
            yield return null;
            rig.PanScreenDelta(new Vector2(24f, -12f));
            var cancelled = new Vector2(rig.transform.position.x, rig.transform.position.y);
            Assert.IsTrue(rig.UserAdjusted);
            yield return null;
            var stayed = new Vector2(rig.transform.position.x, rig.transform.position.y);
            Assert.AreEqual(cancelled.x, stayed.x, 0.001f, "Pan did not cancel the region flight.");
            Assert.AreEqual(cancelled.y, stayed.y, 0.001f, "Pan did not cancel the region flight.");
            Assert.IsTrue(shell.SelectRegion(5));
            yield return null;
            rig.ZoomAtScreen(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), 1.12f);
            var pinched = new Vector2(rig.transform.position.x, rig.transform.position.y);
            Assert.IsTrue(rig.UserAdjusted);
            yield return null;
            var heldPinch = new Vector2(rig.transform.position.x, rig.transform.position.y);
            Assert.AreEqual(pinched.x, heldPinch.x, 0.001f, "Pinch did not cancel the region flight.");
            Assert.AreEqual(pinched.y, heldPinch.y, 0.001f, "Pinch did not cancel the region flight.");
            Assert.IsTrue(shell.SelectRegion(2));
            Assert.AreEqual(2, shell.RegionIndex);

            var fleetButton = FindInActiveScene<AppTabBar>().TabButton(AppTab.Fleet);
            fleetButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(MapCommandShell.PanelState.Module, shell.State);
            Assert.AreEqual(2, shell.RegionIndex, "Opening the fleet panel moved the region.");
            var close = FindNamed(shell.transform, "Close").GetComponent<Button>();
            close.onClick.Invoke();
            yield return null;
            Assert.AreEqual(MapCommandShell.PanelState.Closed, shell.State);
            Assert.AreEqual(MapScope.Europe, rig.Scope);

            Assert.IsTrue(shell.SelectRegion(1));
            yield return WaitForFrame(rig);
            Assert.IsTrue(MapCities.TryGet("ankara", out var ankara));
            var projected = MapProjection.Project(ankara.Latitude, ankara.Longitude);
            var camera = rig.GetComponent<Camera>();
            var units = MapMarkerLod.UnitsPerPixel(camera.orthographicSize, Screen.height);
            var point = MapMarkerLod.ToScreen(
                projected,
                new Vector2(rig.transform.position.x, rig.transform.position.y),
                units,
                Screen.width,
                Screen.height);
            Assert.IsTrue(markers.TrySelect(point, out var selected));
            Assert.AreEqual("tr-06-ankara", selected);
            yield return null;
            Assert.AreEqual(MapCommandShell.PanelState.City, shell.State);
            Assert.AreEqual(1, shell.RegionIndex);
            close = FindNamed(shell.transform, "Close").GetComponent<Button>();
            close.onClick.Invoke();
            yield return null;
            Assert.AreEqual(MapCommandShell.PanelState.Closed, shell.State);
            Assert.AreEqual(1, EnabledEventSystems());
            Assert.IsTrue(shell.RegionButton.interactable);
        }

        static IEnumerator WaitForFrame(MapCameraRig rig)
        {
            var camera = rig.GetComponent<Camera>();
            var waited = 0f;
            while (waited < 3f)
            {
                var center = new Vector2(rig.transform.position.x, rig.transform.position.y);
                if ((center - rig.TargetCenter).sqrMagnitude < 0.01f
                    && Mathf.Abs(camera.orthographicSize - rig.TargetOrthographicSize) < 0.05f)
                    yield break;

                waited += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        static Transform FindNamed(Transform root, string name)
        {
            if (root == null)
                return null;
            if (root.name == name)
                return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = FindNamed(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
        }

        /// <summary>What the city labels looked like when a name was expected (failure message only).</summary>
        static string CityLabelReport(MapCameraRig rig, MapMarkerLayer markers)
        {
            var camera = rig.GetComponent<Camera>();
            MapFrames.Turkey(out var min, out var max);
            MapViewMath.Fit(min, max, camera.aspect, MapFrames.TurkeyFocusPadding, out _, out var frame);
            var report = new System.Text.StringBuilder();
            report.Append("screen=").Append(Screen.width).Append('x').Append(Screen.height)
                .Append(" safe=").Append(Screen.safeArea)
                .Append(" size=").Append(camera.orthographicSize.ToString("F3"))
                .Append(" turkeyFrame=").Append(frame.ToString("F3"))
                .Append(" markers=").Append(markers.MarkerCount)
                .Append(" individual=").Append(markers.IndividualCount)
                .Append(" selected=").Append(markers.SelectedId ?? "-");
            var scene = SceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            Transform labels = null;
            for (var i = 0; i < roots.Length && labels == null; i++)
                labels = roots[i].transform.Find("CityLabels");
            if (labels == null)
                return report.Append(" CityLabels=missing").ToString();

            report.Append(" CityLabels.active=").Append(labels.gameObject.activeInHierarchy);
            var open = 0;
            var shown = new System.Text.StringBuilder();
            var texts = labels.GetComponentsInChildren<Text>(true);
            for (var i = 0; i < texts.Length; i++)
            {
                var name = texts[i].name;
                if (name == "Label_istanbul" || name == "Label_ankara" || name == "Label_tr-34-istanbul" || name == "Label_tr-06-ankara")
                    report.Append(' ').Append(name).Append("=\"").Append(texts[i].text).Append("\" active=").Append(texts[i].gameObject.activeInHierarchy);
                if (!texts[i].gameObject.activeInHierarchy)
                    continue;
                open++;
                if (open <= 6)
                    shown.Append(" \"").Append(texts[i].text).Append('"');
            }

            return report.Append(" openLabels=").Append(open).Append(shown).ToString();
        }

        static Transform FindSceneText(string value)
        {
            var scene = SceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var found = FindTextObject(roots[i].transform, value);
                if (found != null)
                    return found;
            }

            return null;
        }

        static Transform FindText(Transform root, string value)
        {
            return FindTextObject(root, value);
        }

        static Transform FindTextObject(Transform root, string value)
        {
            if (root == null)
                return null;
            var text = root.GetComponent<Text>();
            if (text != null && text.text == value && text.gameObject.activeInHierarchy)
                return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = FindTextObject(root.GetChild(i), value);
                if (found != null)
                    return found;
            }

            return null;
        }

        void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Warning && type != LogType.Error)
                return;
            if (condition == null)
                return;
            if (condition.IndexOf("Event System", System.StringComparison.Ordinal) >= 0
                || condition.IndexOf("event systems in the scene", System.StringComparison.Ordinal) >= 0)
                _eventSystemWarnings++;
        }

        static void ReleaseEventSystems()
        {
            for (var i = 0; i < 8 && EventSystem.current != null; i++)
                EventSystem.current.gameObject.SetActive(false);
        }

        /// <summary>
        /// Waits for a route to end: the screen asked for is the active scene, nothing is loading and the screen
        /// that was left has finished unloading. Five seconds at most; the checks that follow fail otherwise.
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
        }

        /// <summary>Exactly one live <typeparamref name="T"/>, and it is switched off (the map is hidden, not unloaded).</summary>
        static void AssertOneHidden<T>(string what) where T : Behaviour
        {
            var live = 0;
            var enabled = 0;
            var all = Resources.FindObjectsOfTypeAll<T>();
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !(all[i].gameObject.scene.IsValid() || (all[i].gameObject.hideFlags & HideFlags.DontSave) != 0))
                    continue;
                live++;
                if (all[i].isActiveAndEnabled)
                    enabled++;
            }

            Assert.AreEqual(1, live, what + ": one, not one more per visit");
            Assert.AreEqual(0, enabled, what + ": switched off while the map is hidden");
        }

        static void AssertSettled(string sceneName, ScreenLayoutMode layout)
        {
            Assert.AreEqual(sceneName, SceneManager.GetActiveScene().name);
            if (sceneName == AppNavigation.MapSceneName)
            {
                Assert.AreEqual(1, SceneManager.sceneCount, "only the map is loaded");
                Assert.IsFalse(AppNavigation.MapHidden);
            }
            else
            {
                // The map stays loaded, first and hidden, behind the screen; nothing else is loaded.
                Assert.AreEqual(2, SceneManager.sceneCount, "the map and the screen");
                Assert.AreEqual(AppNavigation.MapSceneName, SceneManager.GetSceneAt(0).name, "the map stays the first scene");
                Assert.IsTrue(AppNavigation.MapHidden);
            }

            Assert.AreEqual(layout, ScreenLayouts.Requested);
            Assert.IsFalse(Screen.autorotateToPortraitUpsideDown);
            if (layout == ScreenLayoutMode.Portrait)
            {
                Assert.IsTrue(Screen.autorotateToPortrait);
                Assert.IsFalse(Screen.autorotateToLandscapeLeft);
                Assert.IsFalse(Screen.autorotateToLandscapeRight);
            }
            else
            {
                Assert.IsFalse(Screen.autorotateToPortrait);
                Assert.IsTrue(Screen.autorotateToLandscapeLeft);
                Assert.IsTrue(Screen.autorotateToLandscapeRight);
            }

            Assert.AreEqual(1, EnabledEventSystems());
            Assert.IsNotNull(EventSystem.current);
            Assert.AreEqual(SceneManager.GetActiveScene(), EventSystem.current.gameObject.scene);
        }

        static IEnumerator WaitForLabel(Button button, string english, string turkish, string german)
        {
            var ready = 0f;
            Text label = null;
            while (ready < 8f)
            {
                label = button.GetComponentInChildren<Text>(true);
                if (label != null && !string.IsNullOrEmpty(label.text))
                    break;
                ready += Time.unscaledDeltaTime;
                yield return null;
            }

            Assert.IsNotNull(label);
            Assert.IsFalse(label.text.Contains("No translation found"), label.text);
            Assert.That(label.text, Is.EqualTo(english).Or.EqualTo(turkish).Or.EqualTo(german));
        }

        static int EnabledEventSystems()
        {
            var count = 0;
            var scenes = SceneManager.sceneCount;
            for (var s = 0; s < scenes; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.IsValid() || !scene.isLoaded)
                    continue;

                var roots = scene.GetRootGameObjects();
                for (var i = 0; i < roots.Length; i++)
                {
                    var systems = roots[i].GetComponentsInChildren<EventSystem>(true);
                    for (var n = 0; n < systems.Length; n++)
                    {
                        if (systems[n] != null && systems[n].isActiveAndEnabled)
                            count++;
                    }
                }
            }

            return count;
        }

        static T FindInActiveScene<T>() where T : Component
        {
            var scene = SceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            return null;
        }

        // Counts live components, including DontSave roots a closed scene left behind (they lose their scene, and
        // FindObjectsByType skips them); assets have neither a scene nor DontSave.
        static int CountLive<T>() where T : Component
        {
            var count = 0;
            var all = Resources.FindObjectsOfTypeAll<T>();
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i] != null && (all[i].gameObject.scene.IsValid() || (all[i].gameObject.hideFlags & HideFlags.DontSave) != 0))
                    count++;
            }

            return count;
        }

        static int CountInActiveScene<T>() where T : Component
        {
            var count = 0;
            var scene = SceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
                count += roots[i].GetComponentsInChildren<T>(true).Length;
            return count;
        }
    }
}
