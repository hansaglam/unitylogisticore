using System.Collections;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LogistiCore.Tests
{
    /// <summary>The "Next goal" list and its card: order, only known numbers, the confirmation, and no text cut.</summary>
    public sealed class MapGoalTests
    {
        const float W = 844f;
        const float H = 390f;
        Scene _scene;
        MapGoalFacts _facts;

        [SetUp]
        public void SetUp()
        {
            ClientJobsRuntime.ResetForTests();
            _scene = TestScenes.NewAdditive();
        }

        [TearDown]
        public void TearDown()
        {
            MapGoals.FactsForTests = null;
            LocaleService.TrySelect(LocaleCodes.English);
            ClientJobsRuntime.ResetForTests();
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        static MapGoalTerms Terms(string price, int level) => new MapGoalTerms { PriceMinor = price, Currency = "LGC", Scale = 2, RequiredLevel = level };

        static MapGoalFacts Company()
        {
            return new MapGoalFacts
            {
                CompanyId = "co",
                DeliveriesKnown = true,
                StaffKnown = true,
                TrucksKnown = true,
                Trucks = 1,
                TruckTerms = Terms("8000000", 1),
                FacilityKnown = true,
                Ramps = 2,
                RampTerms = Terms("1550000", 3),
                ColdRoomTerms = Terms("2480000", 4),
                CitiesKnown = true,
                CityId = "tr-26-eskisehir",
                CityTerms = Terms("400000", 2),
                EconomyKnown = true,
                BalanceMinor = "1500000",
                Currency = "LGC",
                Scale = 2,
                Level = 9,
                Xp = 40,
                LevelFloorXp = 0,
                NextLevelXp = 100
            };
        }

        static void Expect(MapGoalKind kind, int ordinal, MapGoalFacts facts)
        {
            var goal = MapGoals.Next(facts);
            Assert.AreEqual(kind, goal.Kind);
            Assert.AreEqual(ordinal, goal.Ordinal, kind.ToString());
        }

        [Test]
        public void Goals_ComeInTheOwnersOrder()
        {
            var f = Company();
            Expect(MapGoalKind.FirstDelivery, 0, f);
            f.Delivered = true;
            Expect(MapGoalKind.FirstStaff, 0, f);
            f.HasStaff = true;
            Expect(MapGoalKind.Truck, 2, f);
            f.Trucks = 2;
            Expect(MapGoalKind.Ramp, 3, f);
            f.Ramps = 3;
            Expect(MapGoalKind.City, 0, f);
            f.CityOpened = true;
            Expect(MapGoalKind.Truck, 3, f);
            f.Trucks = 3;
            Expect(MapGoalKind.Truck, 4, f);
            f.Trucks = 4;
            Expect(MapGoalKind.ColdRoom, 0, f);
            f.ColdRoom = true;
            Expect(MapGoalKind.Ramp, 4, f);
            f.Ramps = 5;
            Expect(MapGoalKind.NextLevel, 0, f);
            Assert.AreEqual(10, MapGoals.Next(f).Level);
            f.AtMaxLevel = true;
            Assert.IsTrue(MapGoals.Next(f).IsNone, "nothing left to point at");
        }

        /// <summary>Owner, 2 Jan 2027: a reward that waits is pointed at before anything to buy, but not before the first delivery.</summary>
        [Test]
        public void ADailyReward_GoesBeforeEverythingToBuy_AfterTheFirstDelivery()
        {
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            var f = Company();
            f.DailyLogin = true;
            Expect(MapGoalKind.FirstDelivery, 0, f);
            f.Delivered = true;
            Expect(MapGoalKind.Daily, 0, f);
            var login = MapGoals.Next(f);
            Assert.AreEqual(UiIcons.Daily, MapGoalCard.Icon(login));
            Assert.AreNotEqual("", OpsContent.GoalDaily);
            f.DailyLogin = false;
            f.DailyQuests = 2;
            Expect(MapGoalKind.Daily, 1, f);
            Assert.IsFalse(MapGoals.Done(login, f), "collected on its own screen: no second cheer here");
            f.DailyQuests = 0;
            Expect(MapGoalKind.FirstStaff, 0, f);
            Assert.IsFalse(MapGoals.Next(f).SameTarget(login));
            Assert.AreEqual("", MapGoalCard.Title(default, tr));
        }

        [Test]
        public void FirstStaff_WaitsForItsLevel_AndShowsItsPrice()
        {
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            var f = Company();
            f.Delivered = true;
            f.StaffTerms = Terms("300000", 2);
            f.Level = 1;
            var goal = MapGoals.Next(f);
            Assert.AreEqual(MapGoalKind.FirstStaff, goal.Kind);
            Assert.AreEqual(2, goal.Level, "the staff opens at level 2: the level comes first");
            f.Level = 2;
            goal = MapGoals.Next(f);
            Assert.AreEqual(0, goal.Level);
            Assert.AreEqual("3.000 / 3.000 LGC", MapGoalCard.Detail(goal, tr));
            f.StaffTerms = default;
            f.Level = 1;
            goal = MapGoals.Next(f);
            Assert.AreEqual(0, goal.Level, "a server that names no level: the goal as it always was");
            Assert.IsFalse(goal.HasMoney);
        }

        [Test]
        public void TheLevelOfTheGiftTruck_SaysSo_AndNobodyIsToldToBuyIt()
        {
            var f = Company();
            f.Delivered = true;
            f.StaffTerms = Terms("300000", 2);
            f.Level = 1;
            f.GiftLevel = 2;
            var goal = MapGoals.Next(f);
            Assert.IsTrue(goal.Gift, "the level brings the truck, whatever else opens with it");
            Assert.AreEqual(2, goal.Level);
            Assert.AreEqual(UiIcons.Truck, MapGoalCard.Icon(goal));
            f.HasStaff = true;
            f.TruckTerms = default;
            goal = MapGoals.Next(f);
            Assert.AreEqual(MapGoalKind.Truck, goal.Kind);
            Assert.IsTrue(goal.Gift);
            Assert.IsFalse(goal.HasMoney, "no price: it is a gift");
            f.Level = 2;
            Assert.IsTrue(MapGoals.Done(goal, f));
            Expect(MapGoalKind.Ramp, 3, f);
            Assert.IsFalse(MapGoals.Next(f).Gift, "level 3 brings none");
            f.Trucks = 2;
            f.GiftLevel = 0;
            Expect(MapGoalKind.Ramp, 3, f);
        }

        [Test]
        public void OwnedThings_AreSkipped_AndUnknownOnesWait()
        {
            var f = Company();
            f.Delivered = f.HasStaff = f.CityOpened = true;
            f.Trucks = 5;
            f.Ramps = 4;
            Expect(MapGoalKind.ColdRoom, 0, f);
            f.FacilityKnown = false;
            Assert.IsTrue(MapGoals.Next(f).IsNone, "the facility is not read: no guess");
            f.DeliveriesKnown = false;
            Assert.IsTrue(MapGoals.Next(f).IsNone);
        }

        [Test]
        public void Numbers_AreShownOnlyWhenTheServerSentThem()
        {
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            var f = Company();
            f.Delivered = f.HasStaff = true;
            var goal = MapGoals.Next(f);
            Assert.AreEqual("15.000 / 80.000 LGC", MapGoalCard.Detail(goal, tr));
            Assert.AreEqual(0.1875f, goal.Progress, 0.0001f);

            f.BalanceMinor = "9668500";
            goal = MapGoals.Next(f);
            Assert.AreEqual("80.000 / 80.000 LGC", MapGoalCard.Detail(goal, tr), "more than enough reads as enough");
            Assert.AreEqual(1f, goal.Progress, 0.0001f);
            f.BalanceMinor = Company().BalanceMinor;

            f.TruckTerms = default;
            goal = MapGoals.Next(f);
            Assert.AreEqual(MapGoalKind.Truck, goal.Kind);
            Assert.IsFalse(goal.HasMoney, "no price read: no number");
            Assert.Less(goal.Progress, 0f, "and no line");

            f.TruckTerms = Terms("8000000", 10);
            goal = MapGoals.Next(f);
            Assert.AreEqual(10, goal.Level);
            Assert.IsTrue(goal.HasXp);
            Assert.AreEqual(0.4f, goal.Progress, 0.0001f);
            f.LevelFloorXp = f.NextLevelXp = ClientEconomyState.NoThreshold;
            goal = MapGoals.Next(f);
            Assert.IsFalse(goal.HasXp, "no level band: no number");
            f.EconomyKnown = false;
            Assert.IsFalse(MapGoals.Next(f).HasMoney);
        }

        [Test]
        public void City_IsTheLowestLevelThenTheLowestPrice_AndGivenCitiesDoNotCount()
        {
            var cities = new[]
            {
                City("tr-06-ankara", true, 0, "", 0, false),
                City("tr-68-aksaray", true, 1, "400000", 2, true),
                City("tr-34-istanbul", false, 3, "900000", 5, false),
                City("tr-26-eskisehir", false, 1, "1240000", 2, false),
                City("tr-42-konya", false, 1, "980000", 2, false)
            };
            var f = new MapGoalFacts();
            MapGoals.ReadCities(MapCitySnapshot.Fixture(new ClientCityState("tr-06-ankara", "r", "LGC", 2, cities)), ref f);
            Assert.IsTrue(f.CitiesKnown);
            Assert.IsFalse(f.CityOpened, "start cities and the free neighbours were given");
            Assert.AreEqual("tr-42-konya", f.CityId);
            cities[3] = City("tr-26-eskisehir", true, 1, "1240000", 2, false);
            f = new MapGoalFacts();
            MapGoals.ReadCities(MapCitySnapshot.Fixture(new ClientCityState("tr-06-ankara", "r", "LGC", 2, cities)), ref f);
            Assert.IsTrue(f.CityOpened);
        }

        static ClientCityTerms City(string id, bool open, int ring, string price, int level, bool free)
        {
            return new ClientCityTerms(id, open, ring, price, level, free, "", false);
        }

        [Test]
        public void TurkishLevels_TakeTheRightEnding()
        {
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            var expected = new[] { "2'ye", "3'e", "4'e", "5'e", "6'ya", "7'ye", "8'e", "9'a", "10'a", "11'e", "20'ye", "30'a", "40'a", "50'ye", "60'a" };
            foreach (var text in expected)
                Assert.AreEqual(text, MapGoalCard.LevelTo(int.Parse(text.Split('\'')[0]), tr));
            Assert.AreEqual("6", MapGoalCard.LevelTo(6, CultureInfo.GetCultureInfo("de-DE")));
        }

        MapGoalCard Card(out MapCommandShell shell)
        {
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
            _scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            EditorSceneManager.SetActiveScene(_scene);
            shell = MapCommandShell.Attach(_scene);
            shell.Apply(W, H, new Rect(0f, 0f, W, H));
            var card = shell.GoalCard;
            card.BlockedForTests = () => false;
            MapGoals.FactsForTests = () => _facts;
            return card;
        }

        [Test]
        public void ReachedGoal_SaysSo_ThenTheNextOneComes_AndAnotherCompanyCelebratesNothing()
        {
            _facts = Company();
            var card = Card(out _);
            card.Tick(1f);
            Assert.IsTrue(card.Showing);
            Assert.AreEqual(MapGoalKind.FirstDelivery, card.Goal.Kind);

            _facts.Delivered = true;
            card.Tick(1f);
            Assert.IsTrue(card.Confirming);
            Assert.AreEqual(1f, card.LineShare);
            var blocked = true;
            card.BlockedForTests = () => blocked;
            card.Tick(MapGoalCard.DoneSeconds + 1f);
            Assert.IsFalse(card.Showing);
            Assert.IsTrue(card.Confirming, "waits for a clear map");
            blocked = false;
            card.Tick(MapGoalCard.DoneSeconds + 1f);
            Assert.IsFalse(card.Confirming);
            Assert.AreEqual(MapGoalKind.FirstStaff, card.Goal.Kind);

            _facts.StaffKnown = false;
            card.Tick(1f);
            Assert.AreEqual(MapGoalKind.FirstStaff, card.Goal.Kind, "a read on its way changes nothing");

            _facts = Company();
            _facts.CompanyId = "other";
            _facts.Delivered = _facts.HasStaff = true;
            card.Tick(1f);
            Assert.IsFalse(card.Confirming);
            Assert.AreEqual(MapGoalKind.Truck, card.Goal.Kind);
        }

        [Test]
        public void Tap_OpensTheScreen_AndAnOpenPanelHidesTheCard()
        {
            _facts = Company();
            var card = Card(out var shell);
            card.BlockedForTests = null;
            card.Tick(1f);
            Assert.IsTrue(card.Showing);
            card.Button.onClick.Invoke();
            Assert.IsTrue(shell.ManagementOpen);
            Assert.AreEqual(MapModule.Jobs, shell.ActiveModule);
            card.Tick(1f);
            Assert.IsFalse(card.Showing);
        }

        [Test]
        public void TheShopOpenedAgain_KeepsItsOwnTitleAndTextSizes()
        {
            Card(out var shell);
            shell.OpenManagement(MapModule.Fleet);
            var fleet = shell.Management.Fleet;
            fleet.OpenShop();
            Assert.Greater(fleet.ShopRowCount, 0);
            var sizes = ShopSizes(fleet);
            Assert.Greater(sizes.Count, 3);

            // Closing shows the panel's title again and lays the shell out; nothing in the shop changed.
            shell.CloseContext();
            shell.Management.SetSwitchHidden(false);
            shell.Apply(W, H, new Rect(0f, 0f, W, H));
            shell.OpenManagement(MapModule.Fleet);
            fleet.OpenShop();
            Assert.Greater(fleet.ShopRowCount, 0);
            Assert.IsFalse(shell.Management.SwitchButton.gameObject.activeSelf, "the Shop has its own title");
            CollectionAssert.AreEqual(sizes, ShopSizes(fleet), "text sizes");
        }

        static System.Collections.Generic.List<int> ShopSizes(MapFleetView fleet)
        {
            var sizes = new System.Collections.Generic.List<int>();
            foreach (var text in fleet.GetComponentsInChildren<UnityEngine.UI.Text>(false))
                sizes.Add(text.fontSize);
            return sizes;
        }

        [Test]
        public void Card_KeepsNamesClear_ButIsNoOpenPanel()
        {
            _facts = Company();
            var card = Card(out _);
            card.Tick(1f);
            var cover = card.CardRect.GetComponent<MapPanelCover>();
            MapPanelCover.OpenForTests(cover, true);
            try
            {
                var found = new Rect[MapPanelCover.Max];
                Assert.AreEqual(1, MapPanelCover.Collect(_scene, W, H, found, 0));
                Assert.IsFalse(MapPanelCover.AnyOpen(_scene, null));
                Assert.GreaterOrEqual(found[0].height, 43.9f, "44 pt to touch");
                Assert.LessOrEqual(found[0].yMax, H - UiMetrics.TopBand + 0.1f, "under the top bar");
            }
            finally
            {
                MapPanelCover.OpenForTests(cover, false);
            }
        }

        [UnityTest]
        public IEnumerator Texts_AreWhole_InEveryLanguage([Values("en", "tr", "de")] string code)
        {
            MapSceneSetup.EnsureLocalization();
            LocaleService.TrySelect(code);
            for (var i = 0; i < 300 && FacilityHud.Lookup(OpsContent.Table, OpsContent.GoalLabel).Length == 0; i++)
                yield return null;
            _facts = Company();
            var card = Card(out _);
            for (var step = 0; step < 12; step++)
            {
                var goal = MapGoals.Next(_facts);
                card.Tick(1f);
                card.Tick(MapGoalCard.DoneSeconds + 1f);
                foreach (var text in card.Texts)
                {
                    Assert.IsNotEmpty(text.text, goal.Kind + " " + code);
                    Assert.IsFalse(text.text.Contains("{") || text.text.Contains("…"), text.text);
                    Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 0.5f, text.text);
                }

                switch (step)
                {
                    case 0: _facts.Delivered = true; break;
                    case 1: _facts.HasStaff = true; break;
                    case 2: _facts.Trucks = 2; break;
                    case 3: _facts.Ramps = 3; _facts.CityId = "tr-03-afyonkarahisar"; break;
                    case 4: _facts.CityTerms = Terms("123456700", 2); _facts.BalanceMinor = "987654300"; break;
                    case 5: _facts.CityOpened = true; break;
                    case 6: _facts.Trucks = 4; break;
                    case 7: _facts.ColdRoom = true; break;
                    case 8: _facts.RampTerms = new MapGoalTerms { Building = true }; break;
                    case 9: _facts.RampTerms = Terms("1", 20); break;
                    case 10: _facts.Ramps = 5; break;
                }
            }
        }
    }
}
