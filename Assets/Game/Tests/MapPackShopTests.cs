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
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The Shop's packs, the Gold price on a locked city and the top bar's Gold (25 Dec design round). Without a store read
    /// none of it shows; with one, every amount is the read's, nothing is cut or overlaps in three languages on a phone, a
    /// notched phone and a 16:9 screen, and the trucks and drivers stay in the Shop.
    /// </summary>
    public sealed class MapPackShopTests
    {
        const string Rize = "tr-53-rize";
        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };
        static readonly Vector2[] Screens = { new Vector2(844f, 390f), new Vector2(852f, 393f), new Vector2(1920f, 1080f) };
        static readonly Rect[] Safes = { new Rect(0f, 0f, 844f, 390f), new Rect(59f, 21f, 734f, 372f), new Rect(0f, 0f, 1920f, 1080f) };
        Scene _scene;

        [SetUp]
        public void SetUp()
        {
            ClientJobsRuntime.ResetForTests();
            MapPackShopStore.ClearOverride();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            Select(LocaleCodes.English);
            _scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            EditorSceneManager.SetActiveScene(_scene);
        }

        [TearDown]
        public void TearDown()
        {
            MapPackShopStore.ClearOverride();
            MapCityStore.ClearOverride();
            Select(LocaleCodes.English);
            ClientJobsRuntime.ResetForTests();
            TestScenes.Close(_scene);
        }

        static void Select(string code)
        {
            Assert.IsTrue(LocaleService.TrySelect(code), code);
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
        }

        MapCommandShell Shell(int screen)
        {
            var shell = MapCommandShell.Attach(_scene);
            shell.Apply(Screens[screen].x, Screens[screen].y, Safes[screen]);
            return shell;
        }

        static MapFleetView Shop(MapCommandShell shell, bool expanded = true, int part = MapFleetView.PacksPart)
        {
            shell.OpenManagement(MapModule.Fleet);
            shell.SetManagementExpanded(expanded);
            shell.Management.Fleet.OpenShop(part);
            return shell.Management.Fleet;
        }

        static void LockRize(int level = 1)
        {
            MapCityStore.Override(MapCitySnapshot.Fixture(new ClientCityState("tr-06-ankara", "city_unlock_v1", "LGC", 2, new[]
            {
                new ClientCityTerms("tr-06-ankara", true, 0, "", 0, false, "", false, "", ""),
                new ClientCityTerms(Rize, false, 1, "620000", level, false, "155000", false, "lc_cargo_dry_food_v1", "lc_cargo_frozen_food_v1")
            })));
        }

        static void Tap(MapCommandShell shell, int part)
        {
            Find(shell.transform, "ShopPart" + part).GetComponent<Button>().onClick.Invoke();
        }

        static Transform Find(Transform root, string name)
        {
            foreach (var item in root.GetComponentsInChildren<Transform>(true))
            {
                if (item.name == name)
                    return item;
            }

            return null;
        }

        static string Shown(Transform root, string name)
        {
            var item = Find(root, name);
            Assert.IsNotNull(item, name);
            return item.GetComponent<Text>().text;
        }

        // ----- Nothing without a read -----

        [Test]
        public void WithoutAStoreRead_TheShopTheCityAndTheBarAreAsTheyWere()
        {
            var shell = Shell(0);
            LockRize();
            var fleet = Shop(shell);
            Assert.IsNull(fleet.PackShelf);
            Assert.Greater(fleet.ShopRowCount, 0);
            Assert.IsNotNull(Find(shell.transform, "ShopTitle"), "the Shop is open under the shell");
            Assert.IsNull(Find(shell.transform, "ShopParts"));
            Assert.IsNull(Find(shell.transform, "ShopFleetTitle"));
            Assert.IsFalse(Find(shell.transform, MapTopHud.GoldRootName).gameObject.activeSelf);
            fleet.OpenPack("karadeniz_hatti_v1");
            Assert.IsNull(fleet.PackWindow, "a pack nobody sent opens nothing");

            shell.CloseContext();
            shell.ShowCity(Rize);
            var city = shell.CityPanel;
            Assert.IsTrue(city.Locked);
            Assert.IsFalse(city.GoldOffered);
            Assert.AreEqual("", city.PackText);
            StringAssert.StartsWith("Unlock", city.GoText);
            Assert.IsFalse(city.GoldButton.gameObject.activeSelf);
            Assert.IsFalse(city.PackButton.gameObject.activeSelf);
        }

        [Test]
        public void TheSample_IsTheEditorsAlone_AndItsPriceIsNoAmount()
        {
            Assert.AreEqual("LogistiCore.Editor", typeof(MapPackShopFixtures).Assembly.GetName().Name);
            foreach (var locale in Locales)
            {
                Select(locale);
                foreach (var letter in MapPackShopFixtures.Price())
                    Assert.IsFalse(char.IsDigit(letter), locale);
            }
        }

        [Test]
        public void OneCity_IsSaidAsOne()
        {
            var one = new[] { "1 city", "1 şehir", "1 Stadt" };
            var opens = new[] { "1 city opens", "1 şehir açılır", "1 neue Stadt" };
            var six = new[] { "6 cities", "6 şehir", "6 Städte" };
            for (var i = 0; i < Locales.Length; i++)
            {
                Select(Locales[i]);
                Assert.AreEqual(one[i], MapPackCopy.Cities(1));
                Assert.AreEqual(opens[i], MapPackCopy.OpenCities(1));
                Assert.AreEqual(six[i], MapPackCopy.Cities(6));
            }
        }

        // ----- The Shop -----

        [Test]
        public void TheShop_FitsEveryCard_AndKeepsTheTrucks_InBothPanelSizes()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var shell = Shell(s);
                foreach (var locale in Locales)
                {
                    Select(locale);
                    foreach (var expanded in new[] { true, false })
                    {
                        MapPackShopStore.Override(MapPackShopFixtures.Sample());
                        var fleet = Shop(shell, expanded);
                        var where = locale + " " + Screens[s] + (expanded ? "" : " small panel");
                        var shelf = fleet.PackShelf;
                        Assert.IsNotNull(shelf, where);
                        Assert.AreEqual(3, shelf.Cards.Count, where);
                        foreach (var card in shelf.Cards)
                            AssertClean(card, where + " " + card.name);
                        Assert.AreEqual(3, shelf.PackButtons.Count, where);
                        Assert.IsFalse(expanded && fleet.ShopScroll.vertical, where + " the packs are all in sight on the full panel");
                        var unit = MapJobsLayout.CanvasPerPoint(Touch(s));
                        foreach (var button in shelf.PackButtons)
                            AssertTouch(button, unit, where);
                        for (var part = 0; part < 3; part++)
                        {
                            var hit = ((RectTransform)Find(shell.transform, "ShopPart" + part).Find("Hit")).rect;
                            Assert.GreaterOrEqual(Mathf.Min(hit.width, hit.height), UiMetrics.MinTouch * unit - 0.6f, where + " part " + part);
                        }

                        fleet.ShowShopPart(MapFleetView.GoldPart);
                        shelf = fleet.PackShelf;
                        Assert.AreEqual(3, shelf.Cards.Count, where + " gold");
                        foreach (var card in shelf.Cards)
                            AssertClean(card, where + " " + card.name);
                        Assert.AreEqual(3, shelf.GoldButtons.Count, where);
                        Assert.IsFalse(expanded && fleet.ShopScroll.vertical, where + " the Gold is all in sight");
                        foreach (var button in shelf.GoldButtons)
                            AssertTouch(button, unit, where);

                        fleet.ShowShopPart(MapFleetView.TrucksPart);
                        Assert.IsNull(fleet.PackShelf, where);
                        Assert.Greater(fleet.ShopRowCount, 0, where + " trucks and drivers stay");
                        Assert.IsFalse(expanded && fleet.ShopScroll.vertical, where + " the trucks and drivers are all in sight");
                        AssertClean(fleet.ShopScroll.content, where + " trucks");
                    }
                }

                shell.CloseContext();
            }
        }

        [Test]
        public void Buy_OpensTheShopAtTheTrucks_AndTheCitysPackRowAtThePacks()
        {
            var shell = Shell(0);
            MapPackShopStore.Override(MapPackShopFixtures.Sample());
            shell.OpenManagement(MapModule.Fleet);
            shell.SetManagementExpanded(true);
            var fleet = shell.Management.Fleet;
            Assert.AreEqual(AppTab.Fleet, shell.CurrentTab);
            fleet.OpenShop();
            Assert.Greater(fleet.ShopRowCount, 0, "opened at the trucks and drivers");
            Assert.IsNull(fleet.PackShelf);
            Assert.AreEqual(AppTab.Shop, shell.CurrentTab, "the Shop's own tab is lit");
            Assert.IsNotNull(Find(shell.transform, "ShopBack"), "back to Fleet, where the player came from");

            // The rows of the store arriving again keep the part the player came for.
            MapPackShopStore.Override(MapPackShopFixtures.Sample());
            Assert.Greater(fleet.ShopRowCount, 0);
            Find(shell.transform, "ShopBack").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(0, fleet.ShopRowCount);
            Assert.AreEqual(AppTab.Fleet, shell.CurrentTab);

            shell.OpenPack("karadeniz_hatti_v1");
            Assert.IsNotNull(fleet.PackWindow);
            Assert.IsNotNull(fleet.PackShelf, "the packs are under the pack's window");
            Assert.AreEqual(3, fleet.PackShelf.PackButtons.Count);
        }

        [Test]
        public void ACelebrationOverThePacksWindow_StaysOverIt_WhenTheRowsArriveAgain()
        {
            var shell = Shell(0);
            MapPackShopStore.Override(MapPackShopFixtures.Sample());
            shell.OpenPack("karadeniz_hatti_v1");
            var fleet = shell.Management.Fleet;
            Assert.IsNotNull(fleet.PackWindow);
            var party = MapPackCelebration.Open(shell.transform, MapPackShopFixtures.Grant("karadeniz_hatti_v1"), MapPackShopFixtures.Sample(), Screens[0].x, Screens[0].y, () => { });
            try
            {
                Transform Window() => party.transform.parent.Find("PackOverlay");
                Assert.Greater(party.transform.GetSiblingIndex(), Window().GetSiblingIndex());
                // The bought pack changes the shop and the balance: the window is drawn again.
                MapPackShopStore.Override(MapPackShopFixtures.Sample());
                fleet.Refresh();
                Assert.IsNotNull(fleet.PackWindow);
                Assert.Greater(party.transform.GetSiblingIndex(), Window().GetSiblingIndex(), "the celebration stays in sight");
            }
            finally
            {
                Object.DestroyImmediate(party.gameObject);
            }

            // A window opened anew goes on top.
            fleet.ClosePack();
            fleet.OpenPack("ege_hatti_v1");
            var anew = shell.GetComponentInParent<Canvas>().rootCanvas.transform.Find("PackOverlay");
            Assert.AreEqual(anew.parent.childCount - 1, anew.GetSiblingIndex());
        }

        [Test]
        public void TheShopTab_OpensThePacks_AndFleetsTabGoesBackToTheFleet()
        {
            AppNavigation.BlockSceneLoad = true;
            try
            {
                var shell = Shell(0);
                MapPackShopStore.Override(MapPackShopFixtures.Sample());
                AppNavigation.ShowTab(AppTab.Shop);
                shell.TakeNavigationRequest();
                var fleet = shell.Management.Fleet;
                Assert.IsTrue(shell.ManagementExpanded);
                Assert.AreEqual(AppTab.Shop, shell.CurrentTab);
                Assert.AreEqual(3, fleet.PackShelf.PackButtons.Count);
                Assert.IsNull(Find(shell.transform, "ShopBack"), "nobody came from Fleet");

                // Its own tab again keeps the page the player is on.
                fleet.ShowShopPart(MapFleetView.GoldPart);
                AppNavigation.ShowTab(AppTab.Shop);
                shell.TakeNavigationRequest();
                Assert.AreEqual(3, fleet.PackShelf.GoldButtons.Count);

                AppNavigation.ShowTab(AppTab.Fleet);
                shell.TakeNavigationRequest();
                Assert.IsFalse(fleet.ShopOpen);
                Assert.AreEqual(AppTab.Fleet, shell.CurrentTab);
                Assert.AreEqual(0, fleet.ShopRowCount, "the Fleet page is built again");
                Assert.IsNull(Find(shell.transform, "ShopTitle"));
            }
            finally
            {
                AppNavigation.ClearMapRequest();
                AppNavigation.BlockSceneLoad = false;
            }
        }

        [Test]
        public void TheShopsParts_LeadToThePacksTheGoldAndTheTrucks()
        {
            var shell = Shell(0);
            MapPackShopStore.Override(MapPackShopFixtures.Sample());
            var fleet = Shop(shell);
            // The page is laid out when it is first asked for.
            Assert.IsNotNull(fleet.ShopScroll);
            Assert.IsNotNull(Find(shell.transform, "ShopParts"));
            Assert.AreEqual(3, fleet.PackShelf.PackButtons.Count);
            Tap(shell, 1);
            Assert.AreEqual(3, fleet.PackShelf.GoldButtons.Count);
            Assert.AreEqual(0, fleet.PackShelf.PackButtons.Count);
            Tap(shell, 2);
            Assert.IsNull(fleet.PackShelf);
            Assert.Greater(fleet.ShopRowCount, 0);
            Tap(shell, 0);
            Assert.AreEqual(3, fleet.PackShelf.PackButtons.Count);
            Assert.AreEqual(0, fleet.ShopRowCount);
        }

        // ----- The pack window -----

        [Test]
        public void ThePackWindow_SaysWhatEachCityGives_AndTheReadsOwnTotals()
        {
            var shell = Shell(0);
            Select(LocaleCodes.Turkish);
            var sample = MapPackShopFixtures.Sample();
            // Totals that no sum of the rows gives: the window must show the read's, not its own.
            Assert.IsTrue(sample.TryPack("karadeniz_hatti_v1", out var pack));
            pack.TotalMinor = "7770000";
            pack.TotalGold = 77;
            pack.OpenCityCount = 5;
            MapPackShopStore.Override(sample);
            var fleet = Shop(shell);
            fleet.PackShelf.PackButtons[0].onClick.Invoke();
            var window = fleet.PackWindow;
            Assert.IsNotNull(window);
            Assert.AreEqual("Karadeniz Hattı", Shown(window.Window, "PackName"));
            Assert.AreEqual("Açılacak", Shown(Find(window.Window, "City-tr-53-rize"), "Outcome"));
            var credit = Find(window.Window, "City-tr-28-giresun");
            Assert.AreEqual("Zaten açık", Shown(credit, "Why"));
            Assert.AreEqual("6.200 LGC", Shown(credit, "Value"));
            var back = Find(window.Window, "City-tr-52-ordu");
            Assert.AreEqual("Altınla açılmış", Shown(back, "Why"));
            Assert.AreEqual("10 Altın geri gelir", Shown(back, "Value"));
            Assert.AreEqual("5 şehir açılır", Shown(window.Window, "TotalCities"));
            Assert.AreEqual("77.700 LGC", Shown(window.Window, "TotalLgc"));
            Assert.AreEqual("77 Altın", Shown(window.Window, "TotalGold"));
            window.Close.onClick.Invoke();
            Assert.IsNull(fleet.PackWindow);
        }

        [Test]
        public void ThePackWindow_FitsInThreeLanguages()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var shell = Shell(s);
                foreach (var locale in Locales)
                {
                    Select(locale);
                    MapPackShopStore.Override(MapPackShopFixtures.Sample());
                    var fleet = Shop(shell);
                    foreach (var pack in MapPackShopStore.Current.Packs)
                    {
                        fleet.OpenPack(pack.PackId);
                        var window = fleet.PackWindow;
                        var where = locale + " " + Screens[s] + " " + pack.PackId;
                        AssertClean(window.Window, where, window.Scroll.content);
                        for (var i = 0; i < window.Scroll.content.childCount; i++)
                            AssertClean((RectTransform)window.Scroll.content.GetChild(i), where + " row " + i);
                        Assert.AreEqual(pack.Cities.Length > 6, window.Scroll.vertical, where + " six cities are all in sight");
                        var unit = MapJobsLayout.CanvasPerPoint(Touch(s));
                        AssertTouch(window.Buy, unit, where);
                        var lastTotal = Find(window.Window, pack.TotalGold > 0 ? "TotalGold" : "TotalLgc");
                        Assert.GreaterOrEqual(Box((RectTransform)window.Buy.transform).xMin - Box((RectTransform)lastTotal).xMax, 8f * unit * window.Window.lossyScale.x, where + " air between the total and the button");
                        AssertTouch(window.Close, unit, where);
                    }
                }

                shell.CloseContext();
            }
        }

        // ----- The locked city -----

        [Test]
        public void ALockedCity_ShowsBothPrices_AndLeadsToItsPack()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var shell = Shell(s);
                foreach (var locale in Locales)
                {
                    Select(locale);
                    MapPackShopStore.Override(MapPackShopFixtures.Sample());
                    LockRize();
                    shell.ShowCity(Rize);
                    var city = shell.CityPanel;
                    var where = locale + " " + Screens[s];
                    Assert.IsTrue(city.GoldOffered, where);
                    StringAssert.Contains("LGC", city.GoText, where);
                    StringAssert.Contains(MapPackCopy.Name("karadeniz_hatti_v1"), city.PackText, where);
                    var unit = MapJobsLayout.CanvasPerPoint(Touch(s));
                    var go = Box((RectTransform)city.GoButton.transform);
                    var gold = Box((RectTransform)city.GoldButton.transform);
                    var pack = Box((RectTransform)city.PackButton.transform);
                    var title = Box(city.OpenTitleLabel.rectTransform);
                    Assert.Less(go.xMax, gold.xMin, where + " side by side");
                    Assert.Greater(go.yMin, pack.yMax, where + " the pack is under the prices");
                    Assert.Greater(title.yMin, go.yMax - 0.5f, where);
                    AssertTouch(city.GoButton, unit, where);
                    AssertTouch(city.GoldButton, unit, where);
                    AssertTouch(city.PackButton, unit, where);
                    AssertClean((RectTransform)city.GoldButton.transform, where + " Gold price");
                    AssertClean((RectTransform)city.PackButton.transform, where + " pack row");
                    AssertClean((RectTransform)city.GoButton.transform, where + " LGC price");
                    // The jobs title and the line under it stay whole over the prices.
                    Assert.IsTrue(city.TitleShown, where);
                    Assert.GreaterOrEqual(Box(city.EmptyLabel.rectTransform).yMin, title.yMax - 0.5f, where + " the line over the prices");
                    shell.CloseContext();
                }
            }

            var last = Shell(0);
            last.ShowCity(Rize);
            Assert.IsTrue(last.CityPanel.TapPack());
            Assert.IsTrue(last.ManagementOpen);
            Assert.AreEqual(MapFleetView.Page.Shop, last.Management.Fleet.CurrentPage);
            Assert.IsNotNull(last.Management.Fleet.PackWindow);
        }

        [Test]
        public void TheLevel_IsTheLgcPricesAlone_AndTheRegionAlwaysShows()
        {
            var lines = new[] { "LGC from level 5 · Gold any time", "LGC 5. seviyede · Altınla şimdi", "LGC ab Stufe 5 · Gold sofort" };
            try
            {
                MapCompanyStore.TryApplyTrusted(new ClientEconomyState(true, true, "co_test", "2500000", "LGC", 2, 40, 3, "cfg", "rules"));
                for (var s = 0; s < Screens.Length; s++)
                {
                    var shell = Shell(s);
                    for (var l = 0; l < Locales.Length; l++)
                    {
                        Select(Locales[l]);
                        MapPackShopStore.Override(MapPackShopFixtures.Sample());
                        LockRize(5);
                        shell.ShowCity(Rize);
                        var city = shell.CityPanel;
                        var where = Locales[l] + " " + Screens[s];
                        Assert.IsTrue(city.LevelGated, where);
                        Assert.AreEqual(lines[l], city.OpenTitleLabel.text, where);
                        Assert.IsTrue(MapTextFit.WordsFit(city.OpenTitleLabel), where);
                        Assert.IsTrue(city.OpenTitleTag.Shown, where + " the level tag");
                        Assert.AreEqual(UiLevelTag.Style.Color, city.OpenTitleLabel.color, where);
                        Assert.IsFalse(city.WarehouseTag.Shown, where + " the level is said once");
                        // The LGC face lies pressed on its edge: the Gold one stands level with it.
                        var lgc = Box(city.GoButton.GetComponent<UiButtonFace>().Face);
                        var gold = Box(city.GoldButton.GetComponent<UiButtonFace>().Face);
                        Assert.AreEqual(lgc.yMin, gold.yMin, 0.5f, where + " the two prices end on one line");
                        Assert.AreEqual(lgc.yMax, gold.yMax, 0.5f, where + " and start on one line");
                        Assert.IsFalse(city.GoButton.interactable, where + " the LGC price waits for the level");
                        Assert.IsTrue(city.GoldButton.interactable, where + " the Gold price has no level");
                        Assert.IsTrue(city.AllJobsButton.gameObject.activeSelf, where + " all jobs");
                        var region = MapPackCopy.Line(MapDispatchCopy.RegionKey(MapCities.TryGet(Rize, out var rize) ? rize.Region : ""));
                        Assert.IsTrue(city.RegionLabel.gameObject.activeInHierarchy || city.WarehouseLabel.text.Contains(region), where + " " + region);
                        Assert.IsTrue(MapTextFit.WordsFit(city.WarehouseLabel), where);
                        shell.CloseContext();
                    }
                }
            }
            finally
            {
                MapCompanyStore.ClearTrusted();
            }
        }

        /// <summary>A level still to reach: the tag with its lock at the card's right, whole in every language and clear of the name.</summary>
        [Test]
        public void ALevelLockedOffer_ShowsTheWholeLevelTag_ClearOfItsName([Values(false, true)] bool gift)
        {
            try
            {
                if (gift)
                {
                    var company = CompanyScoreParserTests.Company();
                    company["teamGift"] = new System.Collections.Generic.Dictionary<string, object> { { "status", "locked" }, { "requiredLevel", 2L } };
                    TeamGift.Take(company);
                }

                MapFleetStore.Override(MapFleetSnapshot.Fixture(MapFleetStatus.Ready, MapFleetDemo.Fleet().Assets, ""));
                MapShopStore.Override(MapShopSnapshot.Fixture(MapShopStatus.Ready, new[]
                {
                    new MapShopOffer("o1", MapShopOffer.KindTruckWithDriver, "8000000", "LGC", 2, 12, false, MapShopOffer.CodeLevel),
                    new MapShopOffer("o2", MapShopOffer.KindDriver, "1500000", "LGC", 2, 4, false, MapShopOffer.CodeLevel)
                }));
                for (var s = 0; s < Screens.Length; s++)
                {
                    foreach (var code in Locales)
                    {
                        Select(code);
                        var shell = Shell(s);
                        var fleet = Shop(shell, true, MapFleetView.TrucksPart);
                        var where = code + " " + Screens[s];
                        Assert.AreEqual(2, fleet.ShopRowCount, where);
                        var seen = 0;
                        var gifts = 0;
                        foreach (var label in fleet.GetComponentsInChildren<Text>(false))
                        {
                            if (label.name != "Locked")
                                continue;
                            seen++;
                            StringAssert.DoesNotContain("\u2026", label.text, where);
                            Assert.LessOrEqual(MapTextFit.Width(label, label.text), label.rectTransform.rect.width + 0.5f, where + " " + label.text);
                            var plate = Find(label.transform.parent, "LevelTag");
                            Assert.IsTrue(plate.gameObject.activeInHierarchy, where);
                            Assert.IsNotNull(Find(plate, "Lock").GetComponent<Image>().sprite, where + " the lock");
                            var name = Find(label.transform.parent, "Name").GetComponent<Text>();
                            Assert.LessOrEqual(Box(name.rectTransform).xMax, Box((RectTransform)plate).xMin + 0.5f, where + " " + name.text);
                            StringAssert.DoesNotContain("\u2026", name.text, where);
                            // The second truck is a gift: its level and no price; the driver keeps both.
                            var given = gift && label.text.Contains("2");
                            Assert.AreEqual(given, Find(label.transform.parent, "Price").GetComponent<Text>().text.Length == 0, where + " " + label.text);
                            gifts += given ? 1 : 0;
                        }

                        Assert.AreEqual(2, seen, where);
                        Assert.AreEqual(gift ? 1 : 0, gifts, where);
                        shell.CloseContext();
                    }
                }
            }
            finally
            {
                TeamGift.Reset();
                MapFleetStore.ClearOverride();
                MapShopStore.ClearOverride();
            }
        }

        [Test]
        public void ALongPrice_FitsEveryPriceButton()
        {
            const string price = "TRY 12.499,99";
            for (var s = 0; s < Screens.Length; s++)
            {
                var shell = Shell(s);
                foreach (var expanded in new[] { true, false })
                {
                    var sample = MapPackShopFixtures.Sample();
                    foreach (var pack in sample.Packs)
                        pack.Price = price;
                    foreach (var product in sample.Products)
                        product.Price = price;
                    MapPackShopStore.Override(sample);
                    var fleet = Shop(shell, expanded);
                    foreach (var card in fleet.PackShelf.Cards)
                        AssertClean(card, Screens[s] + " " + card.name);
                    fleet.ShowShopPart(MapFleetView.GoldPart);
                    foreach (var card in fleet.PackShelf.Cards)
                        AssertClean(card, Screens[s] + " " + card.name);
                    fleet.OpenPack("karadeniz_hatti_v1");
                    AssertClean(fleet.PackWindow.Window, Screens[s] + " window", fleet.PackWindow.Scroll.content);
                }

                shell.CloseContext();
            }
        }

        [Test]
        public void EveryPackCity_HasItsOwnCloseUp()
        {
            var other = MapPackPictures.Landmark("nowhere");
            foreach (var pack in MapPackShopFixtures.Sample().Packs)
            {
                foreach (var city in pack.Cities)
                {
                    var mark = MapPackPictures.Landmark(city.CityId);
                    Assert.AreNotEqual(other, mark, city.CityId);
                    Assert.IsNotNull(MapCityBanners.Get(city.CityId), city.CityId);
                }
            }
        }

        // ----- The top bar -----

        [Test]
        public void TheBar_ShowsTheWallet_LeftOfTheLgc()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var shell = Shell(s);
                MapPackShopStore.Override(MapPackShopFixtures.Sample());
                shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                var gold = (RectTransform)Find(shell.transform, MapTopHud.GoldRootName);
                var where = Screens[s].ToString();
                Assert.IsTrue(gold.gameObject.activeInHierarchy, where);
                Assert.AreEqual("35", Shown(gold, "GoldValue"), where);
                Assert.IsNotNull(Find(gold, "GoldSign").GetComponent<RawImage>().texture, where);
                Assert.IsNull(Find(gold, "GoldIcon"), where + " never the coin");
                Assert.IsFalse(Find(gold, MapTopHud.GoldAddName).gameObject.activeSelf, where);
                Assert.Less(Box(gold).xMax, Box((RectTransform)Find(shell.transform, MapTopHud.BalanceRootName)).xMin, where);
                var level = (RectTransform)Find(shell.transform, MapTopHud.LevelRootName);
                if (Find(level, "LevelLabel").gameObject.activeInHierarchy)
                    Assert.Less(Box(level).xMax, Box(gold).xMin, where);
                MapPackShopStore.ClearOverride();
                Assert.IsFalse(gold.gameObject.activeSelf, where + " gone with the read");
            }
        }

        // ----- Measures -----

        [Test]
        public void EveryState_FitsInThreeLanguages_AndOnlyAnOfferCanBeBought()
        {
            foreach (var code in Locales)
            {
                Select(code);
                foreach (var state in new[] { "owned", "restored", "refunded", "deducted", "goldcut", "verifying", "pending", "waiting", "failed", "noprice", "nothing", "covers", "refund", "goldrefund" })
                {
                    var snapshot = MapPackShopFixtures.State(state);
                    MapPackShopStore.Override(snapshot);
                    for (var screen = 0; screen < 2; screen++)
                    {
                        var where = code + " " + state + " " + Screens[screen];
                        var shell = Shell(screen);
                        var shop = Shop(shell);
                        AssertClean(shop.ShopScroll.content, where);
                        shop.ShowShopPart(MapFleetView.GoldPart);
                        AssertClean(shop.ShopScroll.content, where + " gold");
                        foreach (var pack in snapshot.Packs)
                        {
                            shop.OpenPack(pack.PackId);
                            var detail = shop.PackWindow;
                            AssertClean(detail.Window, where + " " + pack.PackId, detail.Scroll.content);
                            for (var i = 0; i < detail.Scroll.content.childCount; i++)
                                AssertClean((RectTransform)detail.Scroll.content.GetChild(i), where + " row " + i);
                            Assert.AreEqual(!pack.Owned, detail.Buy != null, where);
                            if (detail.Buy != null)
                                Assert.AreEqual(snapshot.CanBuy(pack), detail.Buy.interactable, where + " " + pack.PackId);
                        }
                    }
                }
            }
        }

        [Test]
        public void ARefundOfAPackThisVersionDoesNotKnow_LeavesNoBlankName()
        {
            var shop = MapPackShopFixtures.Sample();
            shop.Refund = new MapStoreRefund { PackId = "akdeniz_hatti_v9" };
            Assert.AreEqual("", MapPackCopy.Refund(shop), "nothing to say");
            shop.Refund.ClosedCities = 2;
            var text = MapPackCopy.Refund(shop);
            Assert.AreEqual(text.Trim(), text);
            StringAssert.Contains("2", text);
            StringAssert.DoesNotContain("{", text);
        }

        [Test]
        public void TheStoreOutOfReach_SaysSo_AndTheTrucksStay()
        {
            MapPackShopStore.Override(MapPackShopFixtures.State("error"));
            var asked = 0;
            MapPackShopStore.Retried += () => asked++;
            var fleet = Shop(Shell(0));
            var shop = fleet.ShopScroll.content;
            Assert.AreEqual(MapPackCopy.Line(OpsContent.StoreError), Shown(Find(shop, "FleetState"), "Title"));
            Find(shop, "FleetState").GetComponentInChildren<Button>().onClick.Invoke();
            Assert.AreEqual(1, asked);
            fleet.ShowShopPart(MapFleetView.TrucksPart);
            Assert.Greater(fleet.ShopRowCount, 0);
        }

        [Test]
        public void TheCelebration_ShowsTheGrant_Fits_AndEndsInUnderTwoSeconds()
        {
            MapPackCelebration.Quality = () => LogistiCore.Facility.FacilityEffectsQuality.High;
            try
            {
                foreach (var code in Locales)
                {
                    Select(code);
                    foreach (var name in new[] { "sea", "land", "gold" })
                    {
                        for (var screen = 0; screen < Screens.Length; screen++)
                        {
                            var shell = Shell(screen);
                            var shown = 0;
                            var party = MapPackCelebration.Open(shell.transform, MapPackShopFixtures.Grant(name), MapPackShopFixtures.Sample(), Screens[screen].x, Screens[screen].y, () => shown++);
                            Assert.AreEqual(name == "gold" ? 1 : 3, party.TileCount);
                            Assert.IsTrue(party.Moving);
                            for (var i = 0; i < 40; i++)
                                party.Step(0.05f);
                            Assert.IsFalse(party.Moving, "under two seconds");
                            AssertClean(party.Window, code + " " + name + " " + Screens[screen]);
                            if (party.MapButton != null)
                                party.MapButton.onClick.Invoke();
                            else
                                party.Close();
                            Assert.AreEqual(name == "gold" ? 0 : 1, shown);
                        }
                    }
                }
            }
            finally
            {
                MapPackCelebration.Quality = null;
            }
        }

        [Test]
        public void SeeOnTheMap_FramesEveryCityOfThePack()
        {
            foreach (var pack in MapPackShopFixtures.Sample().Packs)
            {
                var points = new Vector2[pack.Cities.Length];
                for (var i = 0; i < points.Length; i++)
                {
                    Assert.IsTrue(MapCities.TryGet(pack.Cities[i].CityId, out var city));
                    points[i] = MapProjection.Project(city.Latitude, city.Longitude);
                }

                for (var s = 0; s < Screens.Length; s++)
                {
                    var window = MapPackCheckout.OpenMap(Screens[s].x, Screens[s].y, Safes[s]);
                    Assert.IsTrue(MapCameraRig.FrameClose(MapScope.Turkey, points, points.Length, Screens[s].x / Screens[s].y, Screens[s].x, Screens[s].y, Safes[s],
                        window, Vector2.zero, Vector2.zero, out _, out _), pack.PackId + " " + Screens[s]);
                }
            }
        }

        [Test]
        public void TheGuest_IsWarnedBeforePaying_AndClosingBuysNothing()
        {
            foreach (var code in Locales)
            {
                Select(code);
                for (var screen = 0; screen < Screens.Length; screen++)
                {
                    var linked = 0;
                    var bought = 0;
                    var shell = Shell(screen);
                    var dialog = MapPackGuestDialog.Open(shell.transform, true, Screens[screen].x, Screens[screen].y, () => linked++, () => bought++);
                    AssertClean(dialog.Card, code + " guest " + Screens[screen]);
                    dialog.CloseButton.onClick.Invoke();
                    Assert.AreEqual(0, linked + bought);
                    dialog = MapPackGuestDialog.Open(shell.transform, false, Screens[screen].x, Screens[screen].y, () => linked++, () => bought++);
                    Assert.IsNull(Find(dialog.Card, "Gold"), "a purchase without Gold has no Gold line");
                    dialog.Link.onClick.Invoke();
                    Assert.AreEqual(1, linked);
                    Assert.AreEqual(0, bought);
                }
            }
        }

        [Test]
        public void TheGoldPrice_AsksFirst_AndSendsOnlyWithACommand()
        {
            LockRize(9);
            MapPackShopStore.Override(MapPackShopFixtures.Sample());
            var shell = Shell(0);
            var dialog = MapCityUnlockDialog.Open(shell.transform, Rize, true);
            Assert.IsNotNull(dialog, "the level is the LGC price's alone");
            string sent = null;
            dialog.SendGold = (city, done) => sent = city;
            var lgc = 0;
            dialog.Send = (city, done) => lgc++;
            dialog.Confirm();
            Assert.AreEqual(Rize, sent);
            Assert.AreEqual(0, lgc);
        }

        static float Touch(int screen)
        {
            var width = Screens[screen].x;
            var height = Screens[screen].y;
            return UiMetrics.MinTouch * UiScale.Screen(height) / MapHudLayout.CanvasScale(width, height);
        }

        static void AssertTouch(Button button, float unit, string where)
        {
            var size = UiButtons.TouchSize(button);
            Assert.GreaterOrEqual(size.x, UiMetrics.MinTouch * unit - 0.6f, where + " " + button.name);
            Assert.GreaterOrEqual(size.y, UiMetrics.MinTouch * unit - 0.6f, where + " " + button.name);
        }

        static Rect Box(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>
        /// Every text in <paramref name="card"/> is whole (no "…", no box narrower than its line), inside the card, and
        /// touches no other text and no button beside it.
        /// </summary>
        static void AssertClean(RectTransform card, string where, Transform except = null)
        {
            Canvas.ForceUpdateCanvases();
            var frame = Box(card);
            var slack = 0.75f * card.lossyScale.x * 2f;
            var names = new List<string>();
            var boxes = new List<Rect>();
            var owners = new List<Transform>();
            foreach (var text in card.GetComponentsInChildren<Text>(false))
            {
                if (string.IsNullOrEmpty(text.text) || except != null && text.transform.IsChildOf(except))
                    continue;
                var label = where + " '" + text.text + "'";
                StringAssert.DoesNotEndWith("…", text.text, label);
                Assert.IsTrue(MapTextFit.WordsFit(text), label + " is wider than its box");
                if (text.horizontalOverflow == HorizontalWrapMode.Wrap)
                    Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1f, label + " has more lines than its box");
                var box = Box(text.rectTransform);
                var scale = text.rectTransform.lossyScale.x;
                var button = text.GetComponentInParent<Button>();
                if (button != null && button.transform != card && button.GetComponent<UiButtonFace>() != null)
                {
                    // A button's own label lies in the button: its box stands for both.
                    names.Add(text.text);
                    boxes.Add(Box((RectTransform)button.transform));
                    owners.Add(button.transform);
                }
                else
                {
                    var wide = Mathf.Min(box.width, MapTextFit.Width(text, text.text) * scale);
                    var x = text.alignment == TextAnchor.MiddleRight ? box.xMax - wide : box.xMin;
                    var tall = Mathf.Min(box.height, text.fontSize * 1.05f * scale);
                    if (text.horizontalOverflow == HorizontalWrapMode.Wrap)
                        tall = box.height;
                    names.Add(text.text);
                    boxes.Add(new Rect(x, box.center.y - tall * 0.5f, wide, tall));
                    owners.Add(text.transform);
                }

                var last = boxes[boxes.Count - 1];
                Assert.GreaterOrEqual(last.xMin, frame.xMin - slack, label + " left");
                Assert.LessOrEqual(last.xMax, frame.xMax + slack, label + " right");
                Assert.GreaterOrEqual(last.yMin, frame.yMin - slack, label + " bottom");
                Assert.LessOrEqual(last.yMax, frame.yMax + slack, label + " top");
            }

            for (var i = 0; i < boxes.Count; i++)
            {
                for (var j = i + 1; j < boxes.Count; j++)
                {
                    if (owners[i] == owners[j])
                        continue;
                    var x = Mathf.Min(boxes[i].xMax, boxes[j].xMax) - Mathf.Max(boxes[i].xMin, boxes[j].xMin);
                    var y = Mathf.Min(boxes[i].yMax, boxes[j].yMax) - Mathf.Max(boxes[i].yMin, boxes[j].yMin);
                    Assert.IsFalse(x > slack && y > slack, where + ": '" + names[i] + "' and '" + names[j] + "' overlap");
                }
            }
        }
    }
}
