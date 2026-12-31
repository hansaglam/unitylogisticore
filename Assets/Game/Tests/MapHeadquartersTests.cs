using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Ş9 headquarters screen, the parts that need no engine: the first run's order (<see cref="AppFirstRun"/>),
    /// when the screen is due, the card's rows on every tested screen, and the city list's search and order.
    /// </summary>
    public sealed class MapHeadquartersPureTests
    {
        // ---- first-run order (owner, 21 Dec: sign in -> headquarters -> guide) ----

        [Test]
        public void FirstRun_SignInThenHeadquartersThenGuide()
        {
            Assert.AreEqual(FirstRunStep.Welcome, AppFirstRun.Next(true, false, true, true, false, true, 0f), "sign-in first");
            Assert.AreEqual(FirstRunStep.Headquarters, AppFirstRun.Next(true, false, false, true, false, true, 0f), "then the headquarters");
            Assert.AreEqual(FirstRunStep.Guide, AppFirstRun.Next(true, false, false, false, false, true, 0f), "then the guide");
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(true, false, false, false, false, false, 0f), "all done");
        }

        [Test]
        public void FirstRun_NothingOpensOverAnotherScreenOrOffTheMap()
        {
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(true, true, true, true, true, true, 0f), "something is open");
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(false, false, true, true, true, true, 0f), "not on the map");
        }

        [Test]
        public void FirstRun_TheGuideWaitsForTheCityReadButNotForever()
        {
            Assert.AreEqual(FirstRunStep.Wait, AppFirstRun.Next(true, false, false, false, true, true, 0f));
            Assert.AreEqual(FirstRunStep.Wait, AppFirstRun.Next(true, false, false, false, true, true, AppFirstRun.HoldSeconds - 0.1f));
            Assert.AreEqual(FirstRunStep.Guide, AppFirstRun.Next(true, false, false, false, true, true, AppFirstRun.HoldSeconds));
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(true, false, false, false, true, false, 0f), "no guide due: nothing to hold");
            // A legacy player whose guide was seen long ago still gets the headquarters screen once the read lands.
            Assert.AreEqual(FirstRunStep.Headquarters, AppFirstRun.Next(true, false, false, true, false, false, 0f));
        }

        [Test]
        public void HeadquartersDue_OnlyOnTheBackendsStateWithoutOne()
        {
            var none = State("");
            var chosen = State("tr-50-nevsehir");
            Assert.IsTrue(AppMoments.HeadquartersDue(new MapCitySnapshot(MapCityStateStatus.Ready, none, false)));
            Assert.IsFalse(AppMoments.HeadquartersDue(new MapCitySnapshot(MapCityStateStatus.Ready, chosen, false)), "already chosen");
            Assert.IsFalse(AppMoments.HeadquartersDue(MapCitySnapshot.Fixture(none)), "never on a fixture or the demo");
            Assert.IsFalse(AppMoments.HeadquartersDue(new MapCitySnapshot(MapCityStateStatus.Loading, null, false)));
            Assert.IsFalse(AppMoments.HeadquartersDue(new MapCitySnapshot(MapCityStateStatus.Error, null, false)));
            Assert.IsFalse(AppMoments.HeadquartersDue(MapCitySnapshot.Unconfigured()));
        }

        internal static ClientCityState State(string headquarters)
        {
            var cities = new[]
            {
                new ClientCityTerms("tr-06-ankara", true, 0, "", 0, false, "", false),
                new ClientCityTerms("tr-50-nevsehir", headquarters == "tr-50-nevsehir", 1, "620000", 2, false, "", false),
                new ClientCityTerms("tr-68-aksaray", headquarters == "tr-50-nevsehir", 1, "620000", 2, headquarters == "tr-50-nevsehir", "155000", false),
                new ClientCityTerms("tr-04-agri", false, 4, "2480000", 8, false, "620000", false)
            };
            return new ClientCityState(headquarters, "city_unlock_v1", "LGC", 2, cities);
        }

        // ---- layout ----

        [TestCase(844f, 390f)]
        [TestCase(852f, 393f)]
        [TestCase(932f, 430f)]
        [TestCase(1024f, 768f)]
        [TestCase(1920f, 1080f)]
        [TestCase(2868f, 1320f)]
        public void Layout_EveryRowFitsTheCardAndTheListScrolls(float width, float height)
        {
            var layout = MapHeadquartersLayout.Evaluate(width, height, new Rect(0f, 0f, width, height), UiScale.Factor(height));
            Assert.Greater(layout.Card.width, 0f);
            Assert.LessOrEqual(layout.Card.xMax, width + 0.5f, "inside the screen");
            Assert.GreaterOrEqual(layout.Card.yMin, -0.5f);
            Assert.LessOrEqual(layout.Card.yMax, height + 0.5f);
            Assert.LessOrEqual(layout.Card.width, width * MapHeadquartersLayout.MaxViewportShare + 0.5f, "the map stays in view beside the card");
            Assert.GreaterOrEqual(layout.ListHeight, MapHeadquartersLayout.MinList - 0.01f, width + "x" + height + " the list keeps one card and a half");
            Assert.LessOrEqual(layout.ListTop + layout.ListHeight, layout.Height - MapHeadquartersLayout.Pad + 0.01f, width + "x" + height + " the list inside the card");
            Assert.Less(layout.TitleTop, layout.SearchTop);
            Assert.Less(layout.SearchTop + MapHeadquartersLayout.SearchHeight, layout.ListTop + 0.01f);
            foreach (var neighbours in new[] { true, false })
            {
                // The chosen city's face, from the top down: the picture, the cargo, the line, the pictures, the button.
                var at = width + "x" + height + " neighbours " + neighbours;
                Assert.GreaterOrEqual(layout.PictureTop, layout.BodyTop, at);
                Assert.GreaterOrEqual(layout.PictureHeight(neighbours), 90f, at + " the picture stays large");
                Assert.LessOrEqual(layout.PictureTop + layout.PictureHeight(neighbours), layout.FactsTop(neighbours) + 0.01f, at);
                Assert.LessOrEqual(layout.FactsTop(neighbours) + MapHeadquartersLayout.FactsHeight, layout.StatusTop(neighbours) + 0.01f, at);
                Assert.LessOrEqual(layout.StatusTop(neighbours) + (neighbours ? MapHeadquartersLayout.StatusHeight : MapHeadquartersLayout.RefusalHeight),
                    (neighbours ? layout.NeighboursTop : layout.ButtonTop) + 0.01f, at);
            }

            Assert.LessOrEqual(layout.NeighboursTop + MapHeadquartersLayout.NeighbourHeight, layout.ButtonTop + 0.01f);
            Assert.LessOrEqual(layout.ButtonTop + MapHeadquartersLayout.ButtonHeight, layout.Height - MapHeadquartersLayout.Pad + 0.01f, "the button inside the card");
            Assert.GreaterOrEqual(MapHeadquartersLayout.ButtonHeight, UiMetrics.MinTouch - 1f, "a touch target");
            // The longest button label ("Kahramanmaraş merkezim olsun") fits the button at its size (0.62 em a character).
            var label = "Kahramanmaraş merkezim olsun".Length * UiType.ButtonPrimary.Size * 0.62f;
            Assert.LessOrEqual(label, layout.Inner, width + "x" + height + " the longest label fits");
        }

        [Test]
        public void Layout_ShortScreenDropsTheCopyBeforeTheList()
        {
            var tall = MapHeadquartersLayout.Evaluate(1024f, 768f, new Rect(0f, 0f, 1024f, 768f), UiScale.Factor(768f));
            Assert.IsTrue(tall.ShowsBody, "a 4:3 tablet has room for the copy");
            // First minutes, 31 Dec: without the tab bar and the list's own button both still fit at 300 pt.
            var low = MapHeadquartersLayout.Evaluate(800f, 300f, new Rect(0f, 0f, 800f, 300f), 1f);
            Assert.IsTrue(low.ShowsBody, "room for both");
            Assert.GreaterOrEqual(low.ListHeight, MapHeadquartersLayout.MinList - 0.01f);
            var shortLayout = MapHeadquartersLayout.Evaluate(800f, 270f, new Rect(0f, 0f, 800f, 270f), 1f);
            Assert.IsFalse(shortLayout.ShowsBody, "a very short screen keeps the list instead");
            Assert.GreaterOrEqual(shortLayout.ListHeight, MapHeadquartersLayout.MinList - 0.01f, "the list keeps its least height");
        }

        // ---- search and order ----

        [Test]
        public void Fold_MatchesTurkishAndGermanLettersWhateverTheCase()
        {
            Assert.AreEqual("izmir", MapHeadquartersList.Fold("İZMİR"));
            Assert.AreEqual("izmir", MapHeadquartersList.Fold("IZMIR"));
            Assert.AreEqual("canakkale", MapHeadquartersList.Fold("Çanakkale"));
            Assert.AreEqual("sanliurfa", MapHeadquartersList.Fold("Şanlıurfa"));
            Assert.AreEqual("mugla", MapHeadquartersList.Fold("Muğla"));
            Assert.AreEqual("dusseldorf", MapHeadquartersList.Fold("Düsseldorf"));
            Assert.AreEqual("strasse", MapHeadquartersList.Fold("Straße"));
            Assert.AreEqual("", MapHeadquartersList.Fold("  "));
        }

        [Test]
        public void Search_ByNameInAnyCaseOrByPlate()
        {
            Assert.IsTrue(MapCities.TryGet("tr-35-izmir", out var izmir));
            Assert.IsTrue(MapHeadquartersList.Matches(izmir, "izm", "tr"));
            Assert.IsTrue(MapHeadquartersList.Matches(izmir, "İZM", "en"));
            Assert.IsTrue(MapHeadquartersList.Matches(izmir, "35", "tr"), "by plate");
            Assert.IsFalse(MapHeadquartersList.Matches(izmir, "ank", "tr"));
            Assert.IsTrue(MapHeadquartersList.Matches(izmir, "", "tr"), "an empty search shows every city");
            Assert.IsTrue(MapCities.TryGet("tr-06-ankara", out var ankara));
            Assert.IsTrue(MapHeadquartersList.Matches(ankara, "6", "tr"), "plate without its zero");
            Assert.IsTrue(MapHeadquartersList.Matches(ankara, "06", "tr"));
            var all = MapHeadquartersList.Filter(MapHeadquartersList.Order("tr"), "", "tr");
            Assert.AreEqual(MapCities.All.Length, all.Count, "all 81");
            var sanli = MapHeadquartersList.Filter(MapHeadquartersList.Order("tr"), "sanli", "tr");
            Assert.AreEqual(1, sanli.Count);
            Assert.AreEqual("tr-63-sanliurfa", MapCities.All[sanli[0]].Id);
        }

        [TestCase("tr")]
        [TestCase("en")]
        [TestCase("de")]
        public void Order_IsAlphabeticalInTheLanguageAndHasEveryCityOnce(string code)
        {
            var order = MapHeadquartersList.Order(code);
            Assert.AreEqual(MapCities.All.Length, order.Length);
            CollectionAssert.AllItemsAreUnique(order);
            for (var i = 1; i < order.Length; i++)
            {
                var before = MapHeadquartersList.Fold(MapCities.Name(MapCities.All[order[i - 1]], code));
                var after = MapHeadquartersList.Fold(MapCities.Name(MapCities.All[order[i]], code));
                Assert.LessOrEqual(string.CompareOrdinal(before, after), 0, before + " before " + after);
            }

            Assert.AreEqual("tr-01-adana", MapCities.All[order[0]].Id, "Adana first");
        }
    }

    /// <summary>Ş9 headquarters screen in the engine: rows, search, selection, the irreversible confirmation, the command and its outcomes.</summary>
    public sealed class MapHeadquartersPanelTests
    {
        GameObject _root;
        MapCommandShell _shell;
        MapHeadquartersPanel _panel;
        readonly List<string> _sent = new List<string>();
        Action<MapCityCommandOutcome> _reply;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.English);
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
            _root = new GameObject("HqRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            _shell = _root.GetComponent<MapCommandShell>();
            _shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            _sent.Clear();
            _reply = null;
            _panel = MapHeadquartersPanel.Open(_shell.transform);
            _panel.Send = (city, done) =>
            {
                _sent.Add(city);
                _reply = done;
            };
            _panel.Fit(844f, 390f, new Rect(0f, 0f, 844f, 390f));
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        [Test]
        public void Opens_WithEveryCityTheCopyAndNoChoiceYet()
        {
            Assert.IsTrue(_panel.IsOpen);
            Assert.IsTrue(MapHeadquartersPanel.Choosing);
            Assert.AreEqual(MapCities.All.Length, _panel.ShownCount, "81 cities");
            Assert.AreEqual("tr-01-adana", _panel.ShownCityId(0));
            Assert.AreEqual("Choose your headquarters", _panel.TitleText);
            Assert.AreEqual("Pick a city", _panel.ChooseText);
            Assert.IsFalse(_panel.ChooseButton.interactable, "nothing to confirm before a city is picked");
            Assert.IsNull(_root.transform.Find(MapHeadquartersPanel.ObjectName).Find("Close"), "no way out but choosing");
            Assert.IsFalse(_panel.CityOpen);
            Assert.IsFalse(_panel.ChooseButton.gameObject.activeSelf, "the list has no button that does nothing");
            Assert.IsNotNull(_panel.RowPicture("tr-01-adana").texture, "each city by its picture");
        }

        [Test]
        public void Search_FiltersAndARowTapSelects()
        {
            _panel.Search.text = "nevş";
            Assert.AreEqual(1, _panel.ShownCount);
            Assert.AreEqual("tr-50-nevsehir", _panel.ShownCityId(0));
            _panel.RowButton("tr-50-nevsehir").onClick.Invoke();
            Assert.AreEqual("tr-50-nevsehir", _panel.SelectedCityId);
            Assert.AreEqual("Make Nevşehir my HQ", _panel.ChooseText);
            Assert.IsTrue(_panel.ChooseButton.interactable);
            Assert.IsTrue(_panel.CityOpen, "the chosen city's own face");
            Assert.AreEqual("Nevşehir", _panel.CityNameLabel.text);
            Assert.IsNotNull(_panel.CityPicture.texture);
            Assert.IsFalse(_panel.List.gameObject.activeSelf);
            _panel.OtherButton.onClick.Invoke();
            Assert.IsFalse(_panel.CityOpen, "\"Another city\": the list again");
            Assert.IsTrue(_panel.List.gameObject.activeSelf);
            Assert.IsFalse(_panel.ChooseButton.interactable);
            _panel.Search.text = "zzz";
            Assert.AreEqual(0, _panel.ShownCount);
            _panel.Select("tr-35-izmir", false);
            Assert.AreEqual("", _panel.Search.text, "a map tap on a city the search hides clears the search");
            Assert.AreEqual("tr-35-izmir", _panel.SelectedCityId);
        }

        [Test]
        public void Confirm_IsIrreversibleAndSendsOnce_ThenNamesTheFreeNeighbours()
        {
            _panel.Select("tr-50-nevsehir", false);
            _panel.ChooseButton.onClick.Invoke();
            Assert.IsTrue(_panel.ConfirmOpen);
            Assert.AreEqual("Nevşehir as your headquarters?", _panel.ConfirmTitleText);
            Assert.AreEqual(0, _sent.Count, "the first tap only asks");

            _panel.ConfirmNo.onClick.Invoke();
            Assert.IsFalse(_panel.ConfirmOpen, "Back: nothing sent");
            Assert.AreEqual(0, _sent.Count);

            _panel.ChooseButton.onClick.Invoke();
            _panel.ConfirmYes.onClick.Invoke();
            _panel.ConfirmYes.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "tr-50-nevsehir" }, _sent, "one command, however often Confirm is tapped");
            Assert.AreEqual(MapHeadquartersPanel.Phase.Sending, _panel.Current);

            var finished = 0;
            Action onFinished = () => finished++;
            MapHeadquartersPanel.Finished += onFinished;
            try
            {
                _reply(new MapCityCommandOutcome(ClientCallableFault.None, "", 1,
                    new ClientHeadquartersResult("tr-50-nevsehir", null, new[] { "tr-68-aksaray", "tr-38-kayseri" }), null));
                Assert.AreEqual(MapHeadquartersPanel.Phase.Done, _panel.Current);
                Assert.AreEqual("Your headquarters: Nevşehir", _panel.TitleText);
                Assert.AreEqual("Aksaray and Kayseri are now open for free.", _panel.BodyText, "the backend's free neighbours, never the client's guess");
                Assert.AreEqual("Continue", _panel.ChooseText);
                Assert.IsFalse(MapHeadquartersPanel.Choosing);
                _panel.ChooseButton.onClick.Invoke();
                Assert.IsFalse(_panel.IsOpen);
                Assert.AreEqual(1, finished, "the first run moves on to the guide");
            }
            finally
            {
                MapHeadquartersPanel.Finished -= onFinished;
            }
        }

        [Test]
        public void Failures_KeepTheChoiceOpenWithOneLine()
        {
            _panel.Select("tr-06-ankara", false);
            _panel.Choose();
            _panel.Confirm();
            _reply(new MapCityCommandOutcome(ClientCallableFault.ConnectionHold, "LIVE_HOLD", 0, null, null));
            Assert.AreEqual(MapHeadquartersPanel.Phase.Choosing, _panel.Current);
            Assert.AreEqual("No connection to the game server. Try again later.", _panel.StatusText);

            _panel.Choose();
            _panel.Confirm();
            _reply(new MapCityCommandOutcome(ClientCallableFault.NonRetryableCommand, "CITY_NOT_FOUND", 1, null, null));
            Assert.AreEqual("Your headquarters was not saved. Try again.", _panel.StatusText);
            Assert.AreEqual(2, _sent.Count, "each try is the player's own tap; nothing retries");

            _panel.Choose();
            _panel.Confirm();
            _reply(new MapCityCommandOutcome(ClientCallableFault.NonRetryableCommand, "HEADQUARTERS_ALREADY_SELECTED", 1, null, null));
            Assert.IsFalse(_panel.IsOpen, "already chosen elsewhere: nothing left to choose");
        }

        [TestCase(LocaleCodes.Turkish, "Merkez şehrini seç", "Nevşehir merkezim olsun", "Nevşehir merkezin olsun mu?")]
        [TestCase(LocaleCodes.German, "Wähle deinen Hauptsitz", "Nevşehir als Hauptsitz", "Nevşehir als Hauptsitz?")]
        public void Copy_InTurkishAndGerman(string code, string title, string choose, string confirm)
        {
            Assert.IsTrue(LocaleService.TrySelect(code));
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
            _panel.SetOpen(true);
            _panel.Select("tr-50-nevsehir", false);
            Assert.AreEqual(title, _panel.TitleText);
            Assert.AreEqual(choose, _panel.ChooseText);
            _panel.Choose();
            Assert.AreEqual(confirm, _panel.ConfirmTitleText);
        }

        /// <summary>31 Dec: the next player on the phone met the last one's search and city.</summary>
        [Test]
        public void OpenedAgain_ItStartsFresh()
        {
            _panel.Search.text = "esk";
            _panel.Select("tr-26-eskisehir", false);
            _panel.SetOpen(false);
            _panel.SetOpen(true);
            Assert.AreEqual("", _panel.Search.text);
            Assert.AreEqual(MapCities.All.Length, _panel.ShownCount);
            Assert.AreEqual("", _panel.SelectedCityId);
            Assert.IsFalse(_panel.CityOpen);
        }

        [Test]
        public void Choosing_HoldsOnlyWhileTheScreenIsOpen()
        {
            Assert.IsTrue(MapHeadquartersPanel.Choosing);
            _panel.SetOpen(false);
            Assert.IsFalse(MapHeadquartersPanel.Choosing);
            Assert.IsFalse(MapHeadquartersPanel.AnyOpen);
        }

        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        public void Card_RowsSitInsideItAndTheButtonIsATouchTarget(float width, float height)
        {
            _shell.Apply(width, height, new Rect(0f, 0f, width, height));
            _panel.Fit(width, height, new Rect(0f, 0f, width, height));
            _panel.Select("tr-46-kahramanmaras", false);
            var card = _panel.CardRect.rect;
            var button = (RectTransform)_panel.ChooseButton.transform;
            Assert.LessOrEqual(-button.offsetMin.y, card.height + 0.5f, "the button inside the card");
            var scale = _panel.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
            Assert.GreaterOrEqual(button.rect.height * scale, UiMetrics.MinTouch - 1f, "a touch target");
        }
    }
}
