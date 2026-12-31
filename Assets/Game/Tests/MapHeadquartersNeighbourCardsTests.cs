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
    /// Akış-2 (c), owner: the headquarters done card ("Merkezin: Konya") had an empty area. It now carries one small
    /// card per free neighbour (city icon, name, "+X first delivery bonus" with the backend's amount from the city
    /// read after the choice; no amount line before that read), and the map frames the headquarters and both
    /// neighbours left of the card. 844x390, 1920x1080, 2868x1320 in tr/en/de.
    /// </summary>
    public sealed class MapHeadquartersNeighbourCardsTests
    {
        const string Hq = "tr-42-konya";
        const string First = "tr-70-karaman";
        const string Second = "tr-68-aksaray";

        static readonly string[][] Wording =
        {
            new[] { LocaleCodes.Turkish, "bonus", "lk sevkiyat" },
            new[] { LocaleCodes.English, "bonus", "first" },
            new[] { LocaleCodes.German, "Bonus", "erste Lieferung" }
        };

        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
            MapDispatch.ResetForTests();
            MapCityBanners.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            MapCityStore.ClearOverride();
            MapCityBanners.ResetForTests();
            MapDispatch.ResetForTests();
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        /// <summary>The read before the choice (no headquarters) or after it (the backend's amounts).</summary>
        static MapCitySnapshot Read(bool chosen)
        {
            var cities = new[]
            {
                new ClientCityTerms(Hq, chosen, 0, "", 0, false, "", false),
                new ClientCityTerms(First, chosen, 1, "1240000", 2, chosen, "155000", false),
                new ClientCityTerms(Second, chosen, 1, "1240000", 2, chosen, "310000", false)
            };
            return MapCitySnapshot.Fixture(new ClientCityState(chosen ? Hq : "", "city_unlock_v1", "LGC", 2, cities));
        }

        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        [TestCase(2868f, 1320f)]
        public void DoneCard_NamesBothNeighbours_TheBackendsAmountOnlyAfterTheRead_AndFits(float width, float height)
        {
            foreach (var words in Wording)
            {
                Assert.IsTrue(LocaleService.TrySelect(words[0]), words[0]);
                var at = words[0] + " " + width + "x" + height;
                MapCityStore.Override(Read(false));
                Root(width, height);
                var safe = new Rect(0f, 0f, width, height);
                var panel = MapHeadquartersPanel.Open(_root.transform);
                Assert.IsNotNull(panel, at);
                System.Action<MapCityCommandOutcome> reply = null;
                panel.Send = (city, done) => reply = done;
                panel.Fit(width, height, safe);
                panel.Select(Hq, false);
                panel.ChooseButton.onClick.Invoke();
                panel.ConfirmYes.onClick.Invoke();
                Assert.IsNotNull(reply, at);
                reply(new MapCityCommandOutcome(ClientCallableFault.None, "", 1, new ClientHeadquartersResult(Hq, null, new[] { First, Second }), null));
                Assert.AreEqual(MapHeadquartersPanel.Phase.Done, panel.Current, at);
                Canvas.ForceUpdateCanvases();

                // Before the read after the choice: the names, no amount.
                for (var i = 0; i < 2; i++)
                {
                    var id = i == 0 ? First : Second;
                    Assert.IsTrue(panel.NeighbourCard(i).gameObject.activeInHierarchy, at + " card " + i);
                    Assert.AreEqual(Name(id), panel.NeighbourName(i).text, at);
                    Assert.IsNotNull(panel.NeighbourPicture(i).texture, at + " its picture");
                    Assert.IsFalse(panel.NeighbourBonus(i).gameObject.activeInHierarchy, at + " no amount before the read: never computed");
                }

                AssertFits(panel, width, height, at + " before the read");

                // The read after the choice: the backend's amount per city.
                MapCityStore.Override(Read(true));
                panel.PaintForTests();
                Canvas.ForceUpdateCanvases();
                var culture = LocaleService.CurrentCulture;
                for (var i = 0; i < 2; i++)
                {
                    var minor = i == 0 ? "155000" : "310000";
                    var bonus = panel.NeighbourBonus(i);
                    Assert.IsTrue(bonus.gameObject.activeInHierarchy, at + " amount " + i);
                    var money = MapDispatchCopy.Money(minor, "LGC", 2, culture);
                    Assert.AreEqual("+" + money + " " + words[1], bonus.text, at);
                    Assert.AreEqual(MapHudPalette.Amber, bonus.color, at);
                }

                StringAssert.Contains(words[2], panel.BodyLabel.text, at + " the words say what the bonus is for");
                AssertFits(panel, width, height, at + " after the read");

                // The map frames the headquarters and both neighbours left of the card.
                CollectionAssert.AreEqual(new[] { Hq, First, Second }, panel.FramedCityIds, at);
                AssertFramed(panel.FramedCityIds, width, height, at);
                panel.SetOpen(false);
            }
        }

        [Test]
        public void ABonusAlreadyPaid_OrNoHeadquartersInTheRead_GivesNoAmountLine()
        {
            MapCityStore.Override(Read(false));
            Assert.AreEqual("", MapHeadquartersPanel.NeighbourBonusText(First), "the read before the choice");
            var cities = new[]
            {
                new ClientCityTerms(Hq, true, 0, "", 0, false, "", false),
                new ClientCityTerms(First, true, 1, "1240000", 2, true, "155000", true)
            };
            MapCityStore.Override(MapCitySnapshot.Fixture(new ClientCityState(Hq, "city_unlock_v1", "LGC", 2, cities)));
            Assert.AreEqual("", MapHeadquartersPanel.NeighbourBonusText(First), "paid");
            Assert.AreEqual("", MapHeadquartersPanel.NeighbourBonusText(Second), "not in the read");
        }

        static string Name(string id)
        {
            Assert.IsTrue(MapCities.TryGet(id, out var city), id);
            return MapCities.Name(city, LocaleService.CurrentCode);
        }

        static void AssertFits(MapHeadquartersPanel panel, float width, float height, string at)
        {
            var card = World(panel.CardRect);
            var body = World(panel.BodyLabel.rectTransform);
            var button = World((RectTransform)panel.ChooseButton.transform);
            Assert.LessOrEqual(panel.BodyLabel.preferredHeight, panel.BodyLabel.rectTransform.rect.height + 0.5f, at + " the body whole");
            var previousRight = card.xMin;
            Assert.LessOrEqual(body.yMax, World(panel.Badge).yMin + 0.5f, at + " the words under the badge");
            for (var i = 0; i < 2; i++)
            {
                var r = World(panel.NeighbourCard(i));
                AssertInside(card, r, at + " card " + i + " inside the panel");
                Assert.LessOrEqual(r.yMax, body.yMin + 0.5f, at + " card " + i + " under the words");
                Assert.GreaterOrEqual(r.xMin, previousRight - 0.5f, at + " card " + i + " beside the first");
                Assert.GreaterOrEqual(r.yMin, button.yMax - 0.5f, at + " card " + i + " above the button");
                previousRight = r.xMax;
                AssertInside(r, World(panel.NeighbourPicture(i).rectTransform), at + " picture");
                foreach (var text in new[] { panel.NeighbourName(i), panel.NeighbourBonus(i) })
                {
                    if (!text.gameObject.activeInHierarchy)
                        continue;
                    AssertInside(r, World(text.rectTransform), at + " " + text.name);
                    var generator = text.cachedTextGenerator;
                    Assert.AreEqual(1, generator.lineCount, at + " " + text.name + " on one line: " + text.text);
                    Assert.AreEqual(text.text.Length, generator.characterCountVisible, at + " " + text.name + " whole: " + text.text);
                    // No best fit: the size drawn is the Text's own, in canvas units like the floor.
                    Assert.IsFalse(text.resizeTextForBestFit, at);
                    Assert.GreaterOrEqual(text.fontSize, Mathf.RoundToInt(UiType.MinPoints * UiScale.Factor(height) / MapHudLayout.CanvasScale(width, height)) - 1, at + " readable");
                    Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 0.5f, at + " " + text.name + " within its card's width");
                    Assert.GreaterOrEqual(text.rectTransform.rect.height, text.fontSize * MapHeadquartersPanel.FontLine - 0.5f, at + " " + text.name + " box holds the font's line");
                }
            }
        }

        static void AssertFramed(string[] ids, float width, float height, string at)
        {
            var safe = new Rect(0f, 0f, width, height);
            var point = UiScale.Factor(height);
            var aspect = width / height;
            var card = MapHeadquartersLayout.Evaluate(width, height, safe, point).Card;
            var window = MapHeadquartersLayout.MapWindow(width, height, safe, point);
            var points = new Vector2[3];
            var count = MapHeadquartersPanel.FramePoints(MapCities.IndexOf(ids[0]), ids[1], ids[2], points);
            Assert.AreEqual(3, count, at);
            MapPlayArea.OpeningFrame(aspect, width, height, MapPlayArea.FreeMap(width, height, safe, point), out _, out var opening);
            Assert.IsTrue(MapCameraRig.FrameStep(MapScope.Turkey, points, count, opening, aspect, width, height, safe, window, Vector2.zero, Vector2.zero, out var center, out var size), at);
            var units = MapMarkerLod.UnitsPerPixel(size, height);
            for (var i = 0; i < count; i++)
            {
                var screen = MapMarkerLod.ToScreen(points[i], center, units, width, height);
                Assert.IsTrue(window.Contains(screen), at + " " + ids[i] + " in the map left of the card");
                Assert.Less(screen.x, card.xMin, at + " " + ids[i] + " left of the card");
            }
        }

        void Root(float width, float height)
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = new GameObject("NeighbourRoot", typeof(RectTransform), typeof(Canvas));
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.scaleFactor = MapHudLayout.CanvasScale(width, height);
        }

        static Rect World(RectTransform rect)
        {
            Assert.IsNotNull(rect);
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        static void AssertInside(Rect outer, Rect inner, string what)
        {
            Assert.GreaterOrEqual(inner.xMin, outer.xMin - 0.5f, what);
            Assert.LessOrEqual(inner.xMax, outer.xMax + 0.5f, what);
            Assert.GreaterOrEqual(inner.yMin, outer.yMin - 0.5f, what);
            Assert.LessOrEqual(inner.yMax, outer.yMax + 0.5f, what);
        }
    }
}
