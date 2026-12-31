using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization.Settings;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 22 Dec: no map name reads under an open panel or is cut at its edge, and a region label hides when it
    /// touches a city name. The headquarters list opens with the chosen city on top, the next name readable, and never
    /// shows a nameless strip of a row.
    /// </summary>
    public sealed class MapPanelCoverTests
    {
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
            _root = new GameObject("Root", typeof(RectTransform), typeof(Canvas));
            _root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_root.transform).sizeDelta = new Vector2(844f, 390f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            MapCityStore.ClearOverride();
        }

        [Test]
        public void OpenPanel_GivesItsScreenRectangle_AClosedOneDoesNot()
        {
            var item = new GameObject("Panel", typeof(RectTransform));
            item.transform.SetParent(_root.transform, false);
            var rect = (RectTransform)item.transform;
            rect.anchoredPosition = new Vector2(200f, 0f);
            rect.sizeDelta = new Vector2(300f, 200f);
            MapPanelCover.Mark(rect);
            MapPanelCover.Mark(rect);
            Assert.AreEqual(1, item.GetComponents<MapPanelCover>().Length);
            var cover = item.GetComponent<MapPanelCover>();
            var found = new Rect[MapPanelCover.Max];
            MapPanelCover.OpenForTests(cover, true);
            try
            {
                // A 1688 pixel screen on an 844 unit canvas: the answer is in screen pixels.
                Assert.AreEqual(1, MapPanelCover.Collect(item.scene, 1688f, 780f, found, 0));
                Assert.AreEqual(944f, found[0].xMin, 0.5f);
                Assert.AreEqual(1544f, found[0].xMax, 0.5f);
                Assert.AreEqual(190f, found[0].yMin, 0.5f);
                Assert.AreEqual(590f, found[0].yMax, 0.5f);
            }
            finally
            {
                MapPanelCover.OpenForTests(cover, false);
            }

            Assert.AreEqual(0, MapPanelCover.Collect(item.scene, 1688f, 780f, found, 0));
        }

        /// <summary>
        /// The allocations on this thread, not the process's heap: choosing Africa's country names and asking for the open
        /// panels under them (what the name layer does each frame) allocate nothing.
        /// </summary>
        [Test]
        public void CountryNamesAndPanelCovers_AllocateNothing()
        {
            var item = new GameObject("Panel", typeof(RectTransform));
            item.transform.SetParent(_root.transform, false);
            ((RectTransform)item.transform).sizeDelta = new Vector2(300f, 200f);
            MapPanelCover.Mark((RectTransform)item.transform);
            var cover = item.GetComponent<MapPanelCover>();
            var safe = new Rect(0f, 0f, 1920f, 1080f);
            const float aspect = 1920f / 1080f;
            MapFrames.WorldPresentation(out var worldMin, out var worldMax);
            MapCameraRig.FrameScope(MapScope.Africa, aspect, 1920f, 1080f, safe, worldMin, worldMax, out var center, out var size);
            MapFrames.Turkey(out var min, out var max);
            MapViewMath.Fit(min, max, aspect, MapFrames.TurkeyFocusPadding, out _, out var turkey);
            var zoom = MapCountryLabels.Zoom(size, MapFrames.MaximumOrthographicSize(aspect), turkey);
            var units = MapMarkerLod.UnitsPerPixel(size, 1080f);
            var screen = new Vector2[MapCountryCatalog.All.Length];
            for (var i = 0; i < screen.Length; i++)
                screen[i] = MapMarkerLod.ToScreen(MapProjection.Project(MapCountryCatalog.All[i].Latitude, MapCountryCatalog.All[i].Longitude), center, units, 1920f, 1080f);
            var viewport = MapCommandLayout.Evaluate(1920f, 1080f, safe, false).Viewport;
            var chosen = new int[MapCountryLabels.Capacity];
            var occupied = new Rect[MapCountryLabels.Capacity];
            var covers = new Rect[MapPanelCover.Max];
            var names = 0;
            var panels = 0;
            MapPanelCover.OpenForTests(cover, true);
            try
            {
                TestDelegate frame = () =>
                {
                    names = MapCountryLabels.Choose(zoom, "tr", screen, 12f, null, 18.4f, viewport, chosen, occupied, MapScope.Africa);
                    panels = MapPanelCover.Collect(item.scene, 1920f, 1080f, covers, 0);
                    MapPanelCover.Touches(occupied[0], covers, panels);
                };
                frame();
                Assert.Greater(names, 0);
                Assert.AreEqual(1, panels);
                Assert.That(frame, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not));
            }
            finally
            {
                MapPanelCover.OpenForTests(cover, false);
            }
        }

        [Test]
        public void CityName_UnderOrCutByAPanel_IsHidden()
        {
            var panel = new[] { new Rect(500f, 40f, 300f, 300f) };
            var open = new[] { true, true, true };
            var center = new[] { new Vector2(600f, 200f), new Vector2(495f, 200f), new Vector2(400f, 200f) };
            var half = new[] { new Vector2(30f, 8f), new Vector2(30f, 8f), new Vector2(30f, 8f) };
            Assert.AreEqual(2, MapCityLabelLod.HideUnderChrome(3, open, center, half, new int[3], panel, 1));
            Assert.IsFalse(open[0], "under the panel");
            Assert.IsFalse(open[1], "cut at its edge");
            Assert.IsTrue(open[2], "beside it");
        }

        [Test]
        public void RegionLabel_HidesUnderAPanelAndOnACityName()
        {
            var panel = new[] { new Rect(500f, 40f, 300f, 300f) };
            var names = new[] { new Rect(90f, 150f, 40f, 16f) };
            Assert.IsTrue(MapLockedRegionLabels.Covered(new Rect(600f, 100f, 120f, 16f), panel, 1, names, 1), "under");
            Assert.IsTrue(MapLockedRegionLabels.Covered(new Rect(440f, 100f, 120f, 16f), panel, 1, names, 1), "cut");
            Assert.IsTrue(MapLockedRegionLabels.Covered(new Rect(10f, 155f, 120f, 16f), panel, 1, names, 1), "on a city name");
            Assert.IsFalse(MapLockedRegionLabels.Covered(new Rect(200f, 100f, 120f, 16f), panel, 1, names, 1), "clear");
            Assert.IsFalse(MapLockedRegionLabels.Covered(new Rect(600f, 100f, 120f, 16f), panel, 0, null, 0), "nothing open");
        }

        [Test]
        public void ListHeight_NeverEndsOnANamelessStrip()
        {
            const float step = MapHeadquartersLayout.RowStep;
            for (var room = 44f; room < 400f; room += 0.5f)
            {
                var height = MapHeadquartersLayout.FitList(room);
                Assert.LessOrEqual(height, room + 0.001f);
                var rest = height - Mathf.Floor(height / step) * step;
                Assert.IsTrue(rest >= MapHeadquartersLayout.ReadableRow - 0.01f && rest <= MapHeadquartersLayout.Row + 0.01f, room + " -> " + height);
            }
        }

        [Test]
        public void List_RestsOnARowOrAtItsEnd()
        {
            Assert.AreEqual(100f, MapHeadquartersLayout.RestAt(120f, 50f, 1010f), 0.001f);
            Assert.AreEqual(150f, MapHeadquartersLayout.RestAt(126f, 50f, 1010f), 0.001f);
            Assert.AreEqual(1010f, MapHeadquartersLayout.RestAt(1008f, 50f, 1010f), 0.001f);
            Assert.AreEqual(1000f, MapHeadquartersLayout.RestAt(1003f, 50f, 1010f), 0.001f);
            Assert.AreEqual(0f, MapHeadquartersLayout.RestAt(30f, 50f, 0f), 0.001f);
        }

        [TestCase(844f, 390f)]
        [TestCase(1024f, 768f)]
        [TestCase(1920f, 1080f)]
        [TestCase(2868f, 1320f)]
        public void HeadquartersList_ShowsTheChosenCityFirst_AndTheNextName(float width, float height)
        {
            MapCityStore.Override(MapCitySnapshot.Fixture(new ClientCityState("", "city_unlock_v1", "LGC", 2, new ClientCityTerms[0])));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(width, height);
            var panel = MapHeadquartersPanel.Open(_root.transform);
            panel.Fit(width, height, new Rect(0f, 0f, width, height));
            var last = "";
            var first = "";
            var y = 0f;
            foreach (var city in MapCities.All)
            {
                var row = -panel.Row(city.Id).offsetMax.y;
                if (last.Length == 0 || row > y)
                {
                    y = row;
                    last = city.Id;
                }

                if (row < 0.5f)
                    first = city.Id;
            }

            foreach (var id in new[] { first, "tr-06-ankara", "tr-35-izmir", "tr-42-konya", last })
            {
                panel.Select(id, false);
                var at = width + "x" + height + " " + id;
                var top = -panel.Row(id).offsetMax.y - panel.List.content.anchoredPosition.y;
                if (id != last)
                    Assert.AreEqual(0f, top, 0.5f, at + " on top");
                AssertNoStrip(panel, at, id == last ? 1 : 2);
            }

            // Left between two rows, or searched: it settles on a row and shows no strip on the way.
            panel.ShowList();
            var content = panel.List.content;
            foreach (var offset in new[] { 13f, 471f, 1290f })
            {
                content.anchoredPosition = new Vector2(0f, offset);
                for (var i = 0; i < 60; i++)
                {
                    panel.SettleList(1f / 60f);
                    if (i > 0)
                        AssertNoStrip(panel, "settling from " + offset, 1);
                }

                AssertNoStrip(panel, "settled from " + offset, 2);
            }

            var search = panel.GetComponentInChildren<InputField>(true);
            foreach (var query in new[] { "a", "kar", "izm", "zzz", "" })
            {
                search.text = query;
                AssertNoStrip(panel, "search " + query, query == "zzz" ? 0 : 1);
            }
        }

        static void AssertNoStrip(MapHeadquartersPanel panel, string at, int least)
        {
            var view = ((RectTransform)panel.List.viewport.transform).rect.height;
            var y = panel.List.content.anchoredPosition.y;
            var readable = 0;
            foreach (var city in MapCities.All)
            {
                var row = panel.Row(city.Id);
                if (!row.gameObject.activeSelf || row.GetComponent<CanvasGroup>().alpha <= 0f)
                    continue;
                var top = -row.offsetMax.y - y;
                var bottom = -row.offsetMin.y - y;
                Assert.LessOrEqual(top, bottom);
                // The name stands on the picture's upper edge: where its tag is, not in the row's middle.
                var name = panel.RowName(city.Id);
                var tag = (RectTransform)name.transform.parent;
                var middle = top - tag.anchoredPosition.y + tag.rect.height * 0.5f;
                Assert.GreaterOrEqual(middle - name.fontSize * 0.5f, -0.5f, at + ": " + city.Id + " name cut above");
                Assert.LessOrEqual(middle + name.fontSize * 0.5f, view + 0.5f, at + ": " + city.Id + " name cut below");
                readable++;
            }

            Assert.GreaterOrEqual(readable, least, at + ": names in view");
        }
    }
}
