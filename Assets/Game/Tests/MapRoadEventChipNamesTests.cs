using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 20 Dec (Görev 7 rule: no readable map text under a panel or a chip): while a road event chip is open no
    /// city, sea or country name sits under it; the names move aside or hide, and come back when the chip goes. The
    /// owner's frames at 844×390: the Kop chip covered "Bayburt" (and, as these tests place the names, "Erzurum"),
    /// the Bursa accident chip "Marmara Denizi" (here "Yalova").
    /// </summary>
    public sealed class MapRoadEventChipNamesTests
    {
        const int Width = 844;
        const int Height = 390;

        /// <summary>The camera size of the owner's close-up frames (image 03) at 844×390.</summary>
        const float CloseUp = 4.546385f;

        static readonly Rect Safe = new Rect(47f, 21f, 750f, 369f);

        [TearDown]
        public void TearDown()
        {
            MapDispatchDemo.End();
            LocaleService.TrySelect(LocaleCodes.English);
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
        }

        [Test]
        public void KopChip_KeepsBayburtAndErzurumOutFromUnderIt_AndBayburtReturnsWhenItHides()
        {
            WithChipOpen("e-69-25", (markers, water, countries, chip, covered, centre) =>
            {
                Assert.IsTrue(chip.CopyText.StartsWith("Kop Geçidi"), chip.CopyText);
                AssertNoNameUnder(markers, water, countries, covered, "Kop chip open");
                var bayburtId = Id(markers, "bayburt");
                if (markers.TryLabelRect(bayburtId, out var bayburt))
                    Assert.IsFalse(bayburt.Overlaps(covered), "Bayburt under the chip " + bayburt + " " + covered);

                chip.Tick(MapRoadEventChip.ShowSeconds + 1f, Width, Height);
                Assert.IsFalse(chip.Showing);
                Assert.IsFalse(chip.TryScreenRect(centre, CloseUp, Width, Height, out _), "a hidden chip covers nothing");
                markers.ApplyViewport(Width, Height, false);
                Assert.IsTrue(markers.TryLabelRect(bayburtId, out bayburt), "Bayburt shows again once the chip is gone");
            });
        }

        [Test]
        public void BursaAccidentChip_KeepsTheSeaNamesOutFromUnderIt()
        {
            WithChipOpen("e-16-10", (markers, water, countries, chip, covered, centre) =>
            {
                Assert.IsTrue(chip.CopyText.StartsWith("Bursa – Balıkesir"), chip.CopyText);
                AssertNoNameUnder(markers, water, countries, covered, "Bursa chip open");
            });
        }

        delegate void ChipBody(MapMarkerLayer markers, MapWaterLabelLayer water, MapCountryLabelLayer countries, MapRoadEventChip chip, Rect covered, Vector2 centre);

        /// <summary>
        /// The map scene at 844×390 in Turkish with the demo events, the camera at the close-up on <paramref name="edgeId"/>'s
        /// event; checks a name sat where the chip lands before it opened, then taps the icon and places the names again.
        /// </summary>
        static void WithChipOpen(string edgeId, ChipBody body)
        {
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.Turkish);
            MapDispatchDemo.End();
            MapJobsStore.ClearOverride();
            MapWarehouseStore.ClearOverride();
            var scene = EditorSceneManager.OpenScene(MapRibbonPresenter.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var shellCanvas = shell.GetComponentInParent<Canvas>();
                var bar = shell.AttachTabBar(shellCanvas.transform as RectTransform);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                var scale = MapHudLayout.CanvasScale(Width, Height);
                shellCanvas.scaleFactor = scale;
                var canvas = LabelCanvas(scene);
                canvas.scaleFactor = scale;
                shell.Apply(Width, Height, Safe);
                bar.Apply(Width, Height, Safe);

                MapDispatchDemo.Begin();
                var events = MapRoadEventLayer.AttachTo(scene);
                events.Tick(1f, Height);
                var index = -1;
                for (var i = 0; i < events.ShownCount; i++)
                {
                    if (events.EdgeAt(i) == edgeId)
                        index = i;
                }

                Assert.GreaterOrEqual(index, 0, "the demo has an event on " + edgeId);
                var at = events.PositionAt(index);
                var centre = new Vector2(at.x, at.y);
                var camera = CameraIn(scene);
                camera.orthographic = true;
                camera.aspect = Width / (float)Height;
                camera.orthographicSize = CloseUp;
                camera.transform.position = new Vector3(at.x, at.y, MapCameraRig.CameraZ);
                events.Tick(CloseUp, Width, Height, centre, 0f);

                var markers = FindInScene<MapMarkerLayer>(scene);
                // Every catalog city, as the player's first frame gives them (the scene holds eight).
                markers.CompleteCities();
                markers.PosedSafeArea = Safe;
                markers.ApplyViewport(Width, Height, true);
                var water = MapWaterLabelLayer.Attach(scene);
                water.Refresh(Width, Height, Safe, LocaleCodes.Turkish, false);
                var countries = MapCountryLabelLayer.Attach(scene);
                countries.Refresh(Width, Height, Safe, LocaleCodes.Turkish, false);

                var chip = MapRoadEventChip.AttachTo(scene);
                Assert.IsNotNull(chip);
                Assert.IsTrue(chip.Tap(events, new Vector2(Width * 0.5f, Height * 0.5f), centre, CloseUp, Width, Height), "the tap hits the icon");
                Assert.IsTrue(chip.TryScreenRect(centre, CloseUp, Width, Height, out var covered));
                Assert.Greater(covered.width, 100f, "the chip has its laid out size " + covered);
                var bayburtNow = markers.TryLabelRect(Id(markers, "bayburt"), out var bayburtRect) ? bayburtRect.ToString() : "hidden";
                Assert.IsTrue(AnyNameUnder(markers, water, countries, covered, out var before), "the owner's frame: a name sat where the chip lands; chip " + covered + " bayburt " + bayburtNow);
                TestContext.WriteLine(edgeId + " chip " + covered + " covered " + before);

                markers.ApplyViewport(Width, Height, false);
                water.Refresh(Width, Height, Safe, LocaleCodes.Turkish, false);
                countries.Refresh(Width, Height, Safe, LocaleCodes.Turkish, false);
                body(markers, water, countries, chip, covered, centre);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void AssertNoNameUnder(MapMarkerLayer markers, MapWaterLabelLayer water, MapCountryLabelLayer countries, Rect covered, string label)
        {
            Assert.IsFalse(AnyNameUnder(markers, water, countries, covered, out var name), label + ": " + name + " sits under the chip " + covered);
        }

        static bool AnyNameUnder(MapMarkerLayer markers, MapWaterLabelLayer water, MapCountryLabelLayer countries, Rect covered, out string name)
        {
            for (var i = 0; i < markers.MarkerCount; i++)
            {
                var id = IdAt(markers, i);
                if (markers.TryLabelRect(id, out var rect) && rect.Overlaps(covered))
                {
                    name = id + " " + rect;
                    return true;
                }
            }

            var seas = new MapWaterLabelLayer.Placed[32];
            var count = water.CopyPlaced(seas);
            for (var i = 0; i < count; i++)
            {
                if (seas[i].Text.Length > 0 && seas[i].Bounds.Overlaps(covered))
                {
                    name = seas[i].Text + " " + seas[i].Bounds;
                    return true;
                }
            }

            var lands = new MapCountryLabelLayer.Placed[64];
            count = countries.CopyPlaced(lands);
            for (var i = 0; i < count; i++)
            {
                if (lands[i].Text.Length > 0 && lands[i].Bounds.Overlaps(covered))
                {
                    name = lands[i].Text + " " + lands[i].Bounds;
                    return true;
                }
            }

            name = "";
            return false;
        }

        static string IdAt(MapMarkerLayer layer, int index)
        {
            return layer.DotOf(index).transform.parent.GetComponent<MapCityMarker>().CityId;
        }

        /// <summary>The marker id of the city whose id ends in <paramref name="name"/> ("tr-69-bayburt").</summary>
        static string Id(MapMarkerLayer layer, string name)
        {
            for (var i = 0; i < layer.MarkerCount; i++)
            {
                var id = IdAt(layer, i);
                if (id == name || id.EndsWith("-" + name, System.StringComparison.Ordinal))
                    return id;
            }

            Assert.Fail("no marker for " + name);
            return "";
        }

        static Camera CameraIn(Scene scene)
        {
            return FindInScene<MapCameraRig>(scene).GetComponent<Camera>();
        }

        static Canvas LabelCanvas(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.transform.Find("CityLabels") != null && root.TryGetComponent<Canvas>(out var canvas))
                    return canvas;
            }

            Assert.Fail("no canvas with CityLabels");
            return null;
        }

        static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            Assert.Fail("no " + typeof(T).Name);
            return null;
        }
    }
}
