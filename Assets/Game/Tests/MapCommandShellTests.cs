using System.IO;
using System.Security.Cryptography;
using LogistiCore.EditorTools;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    public sealed class MapCommandShellTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";
        const string SceneSha = "e437dc5fbf47f9e7f55b7d76e347fdce63fe1c06bd4506ba931ecfff8bd678a0";

        static readonly Rect[] Frames =
        {
            new Rect(0f, 0f, 844f, 390f),
            new Rect(0f, 0f, 932f, 430f),
            new Rect(0f, 0f, 960f, 540f),
            new Rect(0f, 0f, 1280f, 720f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(186f, 60f, 2496f, 1200f)
        };

        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f),
            new Vector2(932f, 430f),
            new Vector2(960f, 540f),
            new Vector2(1280f, 720f),
            new Vector2(1920f, 1080f),
            new Vector2(2868f, 1320f)
        };

        [TearDown]
        public void ResetTransportPose()
        {
            MapTransportMenu.LiveModesForTests = null;
        }

        [Test]
        public void FramingCityHits_StayInsideTheCommandViewportAndAllCitiesOnScreen()
        {
            Assert.AreEqual(0.46f, MapFrames.ClosestRelativeToTurkeyFrame, 0.0001f);
            Assert.AreEqual(81, MapCities.All.Length);
            for (var i = 0; i < Frames.Length; i++)
            {
                var screen = Screens[i];
                var safe = Frames[i];
                var aspect = screen.x / screen.y;
                MapFrames.Turkey(out var min, out var max);
                MapViewMath.Fit(min, max, aspect, MapFrames.TurkeyFocusPadding, out var center, out var size);
                Assert.AreEqual(size * 0.46f, MapFrames.MinimumOrthographicSize(aspect), 0.001f, screen.ToString());
                MapFrames.WorldPresentation(out var worldMin, out var worldMax);
                MapCameraRig.FitCitiesInside(
                    center,
                    size,
                    aspect,
                    screen.x,
                    screen.y,
                    safe,
                    worldMin,
                    worldMax,
                    out var framedCenter,
                    out var framedSize);
                Assert.GreaterOrEqual(framedSize, size - 0.02f, screen.ToString());
                Assert.LessOrEqual(framedSize, MapFrames.MaximumOrthographicSize(aspect) + 0.02f, screen.ToString());

                var metrics = MapCommandLayout.Evaluate(
                    screen.x,
                    screen.y,
                    safe,
                    true);
                if (!metrics.ContextOpen)
                {
                    metrics = MapCommandLayout.Evaluate(screen.x, screen.y, safe, false);
                }
                var units = MapMarkerLod.UnitsPerPixel(framedSize, screen.y);
                var pad = MapMarkerLod.MarkerHitPixels;
                Assert.AreEqual(framedSize, size, 0.0001f, "The opening frame stays at country scale (no badge). " + screen);
                for (var c = 0; c < MapCities.All.Length; c++)
                {
                    var any = MapCities.All[c];
                    var at = MapMarkerLod.ToScreen(MapProjection.Project(any.Latitude, any.Longitude), framedCenter, units, screen.x, screen.y);
                    Assert.IsTrue(at.x > 0f && at.x < screen.x && at.y > 0f && at.y < screen.y, any.Id + " on screen " + screen);
                }

                for (var c = 0; c < MapCities.Framing.Length; c++)
                {
                    var city = MapCities.Framing[c];
                    var world = MapProjection.Project(city.Latitude, city.Longitude);
                    var point = MapMarkerLod.ToScreen(world, framedCenter, units, screen.x, screen.y);
                    Assert.GreaterOrEqual(point.x - pad, metrics.Viewport.xMin, city.Id + " " + screen);
                    Assert.LessOrEqual(point.x + pad, metrics.Viewport.xMax, city.Id + " " + screen);
                    Assert.GreaterOrEqual(point.y - pad, metrics.Viewport.yMin, city.Id + " " + screen);
                    Assert.LessOrEqual(point.y + pad, metrics.Viewport.yMax, city.Id + " " + screen);
                }
            }
        }

        [Test]
        public void Pan_KeepsTheUsersFrameWhenChromeRefreshes()
        {
            var cameraObject = new GameObject("command-pan");
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.aspect = 1920f / 1080f;
                var rig = cameraObject.AddComponent<MapCameraRig>();
                rig.ApplyImmediate(MapScope.Turkey);
                rig.PanScreenDelta(new Vector2(36f, -12f));
                var held = rig.TargetCenter;
                var heldSize = rig.TargetOrthographicSize;
                Assert.IsTrue(rig.UserAdjusted);
                rig.ReframeForChrome();
                Assert.AreEqual(held.x, rig.TargetCenter.x, 0.0001f);
                Assert.AreEqual(held.y, rig.TargetCenter.y, 0.0001f);
                Assert.AreEqual(heldSize, rig.TargetOrthographicSize, 0.0001f);
                Assert.GreaterOrEqual(heldSize, MapFrames.MinimumOrthographicSize(camera.aspect) - 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void Copy_OmitsInventedOperationsNumbers()
        {
            MapSceneSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(MapContent.Table);
            var keys = new[]
            {
                MapContent.SummaryUnconnected,
                MapContent.ModeSoon,
                MapContent.ModeFleet,
                MapContent.ModeJobs,
                MapContent.ModeWarehouses,
                MapContent.ModeMarket,
                MapContent.ModeRoad,
                MapContent.ModeRail,
                MapContent.ModeSea,
                MapContent.ModeAir
            };

            for (var k = 0; k < keys.Length; k++)
            {
                foreach (var table in collection.StringTables)
                {
                    var value = table.GetEntry(keys[k]).Value;
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value), keys[k]);
                    for (var i = 0; i < value.Length; i++)
                        Assert.IsFalse(char.IsDigit(value[i]), keys[k] + " " + value);
                    StringAssert.DoesNotContain("$", value);
                    StringAssert.DoesNotContain("€", value);
                }
            }

            Assert.AreEqual("Flotte", Value(collection, "de", MapContent.ModeFleet));
            Assert.AreEqual("Aufträge", Value(collection, "de", MapContent.ModeJobs));
            Assert.AreEqual("Straße", Value(collection, "de", MapContent.ModeRoad));
            Assert.AreEqual("DEMNÄCHST", Value(collection, "de", MapContent.ModeSoon));
            Assert.AreEqual("This section is not available yet.", Value(collection, "en", MapContent.ModuleUnavailable));
            Assert.AreEqual("Bu bölüm henüz kullanıma hazır değil.", Value(collection, "tr", MapContent.ModuleUnavailable));
            Assert.AreEqual("Dieser Bereich ist noch nicht verfügbar.", Value(collection, "de", MapContent.ModuleUnavailable));
            Assert.AreEqual("HARİTA", Value(collection, "tr", MapContent.RailMap));
            Assert.AreEqual("MAP", Value(collection, "en", MapContent.RailMap));
            Assert.AreEqual("KARTE", Value(collection, "de", MapContent.RailMap));
            Assert.AreEqual("Depolar", Value(collection, "tr", MapContent.RailWarehouses));
            Assert.AreEqual("Depots", Value(collection, "en", MapContent.RailWarehouses));
            Assert.AreEqual("Warehouses", Value(collection, "en", MapContent.ModeWarehouses));
            Assert.AreEqual("Karayolu", Value(collection, "tr", MapContent.ModeRoad));
            Assert.AreEqual("Karayolu", Value(collection, "tr", MapContent.RailRoad));
            Assert.AreEqual("Rail", Value(collection, "en", MapContent.RailRail));
            Assert.AreEqual("See", Value(collection, "de", MapContent.RailSea));
            Assert.AreEqual("Havayolu", Value(collection, "tr", MapContent.RailAir));
            Assert.AreEqual("Bu taşımacılık modu henüz kullanıma açık değil.", Value(collection, "tr", MapContent.SoonBody));
            Assert.AreEqual("Close", Value(collection, "en", MapContent.Close));
            Assert.AreEqual("Kapat", Value(collection, "tr", MapContent.Close));
            Assert.AreEqual("Schließen", Value(collection, "de", MapContent.Close));
            for (var i = 0; i < Value(collection, "de", MapContent.ModuleUnavailable).Length; i++)
                Assert.IsFalse(char.IsDigit(Value(collection, "de", MapContent.ModuleUnavailable)[i]));
            Assert.AreNotEqual(Value(collection, "en", MapContent.ModeFleet), Value(collection, "de", MapContent.ModeFleet));
            // City keys follow the 81-province ids since 4f60667 (İ2): cities.tr-35-izmir, not cities.izmir.
            Assert.AreEqual("cities.tr-35-izmir", MapContent.CityKey("izmir"));
            Assert.AreEqual("İzmir", Value(collection, "tr", MapContent.CityKey("tr-35-izmir")));
            Assert.AreEqual("İstanbul", Value(collection, "tr", MapContent.CityKey("tr-34-istanbul")));
            Assert.AreEqual("Diyarbakır", Value(collection, "tr", MapContent.CityKey("tr-21-diyarbakir")));
        }

        [Test]
        public void Shell_UsesOneHomeAndDoesNotClickFutureModes()
        {
            // Visual identity step 6 (owner, 17 December): the map shows no transport control while road is the
            // only live mode. This test measures the control as it returns with a second mode (rail).
            MapTransportMenu.LiveModesForTests = 2;
            Assert.AreEqual(SceneSha, Sha(ScenePath));
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var again = MapCommandShell.Attach(scene);
                Assert.AreSame(shell, again);
                shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                // Visual identity (16 Dec): no bar behind the top chips. The header only holds them: it draws
                // nothing and lets a touch between the chips reach the map.
                Assert.AreEqual(0f, GraphicAlpha(shell.transform, "CommandHeader"), 0.001f);
                Assert.IsFalse(Find(shell.transform, "CommandHeader").GetComponent<Image>().raycastTarget);
                Assert.IsFalse(Find(shell.transform, "ModuleRail").gameObject.activeSelf);
                // Visual identity step 5 (16 Dec): the right-hand panel is floating glass (80 %, approved as "Cam A").
                // Its own image only takes the touch; the glass plate under it carries the colour.
                Assert.AreEqual(0f, GraphicAlpha(shell.transform, "ContextPanel"), 0.001f);
                var contextGlass = Find(shell.transform, "ContextPanel").Find(UiTopChips.GlassName + "/Fill");
                Assert.IsNotNull(contextGlass, "the context panel's glass");
                Assert.AreEqual(MapHudPalette.Glass, contextGlass.GetComponent<Image>().color, "the shared glass");
                Assert.AreEqual(0.80f, MapHudPalette.GlassAlpha, 0.0001f, "glass at 80 %");
                Assert.Less(MapHudPalette.Glass.a, 1f, "glass, not an opaque plate");
                // The status is a glass chip: its own image only takes the touch, the glass under it shows.
                Assert.AreEqual(0f, GraphicAlpha(shell.transform, "SummaryBar"), 0.001f);
                Assert.IsNotNull(Find(shell.transform, "SummaryBar").Find(UiTopChips.GlassName + "/Fill"));
                Assert.IsNull(Find(shell.transform, "BrandMark"));
                Assert.AreEqual(1, CountNamed(shell.transform, "RegionChip"));
                Assert.AreEqual("Logisti", Find(shell.transform, "Brand").GetComponent<Text>().text);
                Assert.AreEqual("Core", Find(shell.transform, "BrandCore").GetComponent<Text>().text);
                Assert.IsNotNull(Find(shell.transform, "Icon"));
                Assert.IsNull(Find(shell.transform, "Motif"));
                AssertTransport(shell, 1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                Assert.IsNotNull(Find(shell.transform, "CommandHeader"));
                Assert.IsNotNull(Find(shell.transform, "ModuleRail"));
                Assert.IsNotNull(Find(shell.transform, "ContextPanel"));
                Assert.IsNotNull(Find(shell.transform, "SummaryBar"));
                Assert.IsNull(Find(shell.transform, "TopBar"));
                Assert.AreEqual(1, Count<EventSystem>(scene));
                Assert.IsNull(Find(shell.transform, "Collapse"));
                Assert.AreEqual(MapCommandShell.PanelState.Closed, shell.State);
                Assert.IsNull(Find(shell.transform, "CurrentMode"));
                Assert.IsNull(Find(shell.transform, "Page"));
                Assert.IsTrue(shell.Transport.Root.gameObject.activeSelf);
                Assert.IsFalse(shell.Transport.Open);
                Assert.IsFalse(shell.CloseButton.gameObject.activeInHierarchy);
                Assert.IsNull(Find(shell.transform, "Home"));
                var closedWidth = shell.Viewport.width;

                var graphics = shell.GetComponentsInChildren<Graphic>(true);
                for (var i = 0; i < graphics.Length; i++)
                {
                    if (!graphics[i].raycastTarget)
                        continue;

                    var name = graphics[i].gameObject.name;
                    if (ChipGlass(graphics[i].transform) || ButtonTouchArea(graphics[i].transform) || ResultCardPlate(graphics[i].transform))
                        continue;
                    Assert.IsTrue(AllowedRaycast(name), name);
                }

                Assert.IsFalse(Find(shell.transform, "LeftBleed").GetComponent<Image>().raycastTarget);
                Assert.IsFalse(Find(shell.transform, "RightBleed").GetComponent<Image>().raycastTarget);
                shell.ShowCity(null);
                Assert.IsFalse(shell.CoordinatesVisible);
                Assert.IsFalse(shell.ContextOpen);
                shell.ShowCity("izmir");
                Assert.AreEqual(MapCommandShell.PanelState.City, shell.State);
                Assert.IsTrue(shell.CloseButton.gameObject.activeInHierarchy);
                StringAssert.Contains("35", shell.CityPanel.PlateText);
                Assert.IsFalse(shell.CoordinatesVisible, "no coordinates");
                for (var i = 0; i < shell.SummaryText.Length; i++)
                    Assert.IsFalse(char.IsDigit(shell.SummaryText[i]));
                Assert.Less(shell.Viewport.width, closedWidth);
                shell.ShowModule(0);
                Assert.AreEqual(MapCommandShell.PanelState.Module, shell.State);
                Assert.IsTrue(shell.ManagementOpen);
                Assert.AreEqual(MapModule.Fleet, shell.ActiveModule);
                Assert.AreEqual("izmir", shell.ShownCity);
                Assert.IsFalse(shell.CoordinatesVisible);
                Assert.IsFalse(shell.ContextOpen);
                Assert.AreEqual(closedWidth, shell.Viewport.width, 0.5f);
                // The transport control hides while a management panel is open.
                Assert.IsFalse(shell.Transport.Root.gameObject.activeSelf);
                shell.ShowModule(3);
                Assert.AreEqual(MapModule.Fleet, shell.ActiveModule, "the retired market slot opens nothing");
                Assert.IsFalse(shell.Transport.Root.gameObject.activeSelf);
                shell.ShowMapContext();
                Assert.AreEqual(MapCommandShell.PanelState.Module, shell.State);
                Assert.IsFalse(shell.ManagementOpen);
                Assert.IsNull(Find(shell.transform, "CurrentMode"));
                Assert.IsTrue(shell.Transport.Root.gameObject.activeSelf);
                shell.CloseContext();
                Assert.AreEqual(MapCommandShell.PanelState.Closed, shell.State);
                Assert.IsFalse(shell.CloseButton.gameObject.activeInHierarchy);
                Assert.AreEqual(closedWidth, shell.Viewport.width, 0.5f);
                Assert.IsNull(Find(shell.transform, "Collapse"));
                shell.ShowCity("trabzon");
                StringAssert.Contains("61", shell.CityPanel.PlateText);

                Assert.IsFalse(shell.RegionMenuOpen);
                shell.ToggleRegionMenu();
                Assert.IsTrue(shell.RegionMenuOpen);
                shell.ToggleRegionMenu();
                Assert.IsFalse(shell.RegionMenuOpen);
                Assert.IsFalse(Find(shell.transform, "RegionMenu").gameObject.activeInHierarchy);

                var phone = new Rect(186f, 60f, 2496f, 1200f);
                shell.Apply(2868f, 1320f, phone);
                Assert.AreEqual(0f, shell.HeaderRect.xMin, 0.5f);
                Assert.AreEqual(2868f, shell.HeaderRect.xMax, 0.5f);
                Assert.AreEqual(0f, shell.SummaryRect.xMin, 0.5f);
                Assert.AreEqual(2868f, shell.SummaryRect.xMax, 0.5f);
                Assert.AreEqual(0f, shell.RailRect.xMin, 0.5f);
                Assert.AreEqual(0f, shell.RailRect.width, 0.01f);
                Assert.AreEqual(phone.xMin, shell.Viewport.xMin, 0.5f);
                Assert.AreEqual(1320f, shell.HeaderRect.yMax, 1f);
                Assert.AreEqual(0f, shell.SummaryRect.yMin, 1f);
                Assert.IsTrue(shell.ContextOpen);
                var phoneScale = MapHudLayout.CanvasScale(2868f, 1320f);
                var phoneHeader = Find(shell.transform, "CommandHeader") as RectTransform;
                var phoneSummary = Find(shell.transform, "SummaryBar") as RectTransform;
                var phoneContext = Find(shell.transform, "ContextPanel") as RectTransform;
                Assert.AreEqual(0f, 186f + phoneHeader.anchoredPosition.x * phoneScale, 1f);
                Assert.AreEqual(2868f, 186f + (phoneHeader.anchoredPosition.x + phoneHeader.sizeDelta.x) * phoneScale, 1f);
                Assert.AreEqual(1320f, 60f + (phoneHeader.anchoredPosition.y + phoneHeader.sizeDelta.y) * phoneScale, 1f);
                // Visual identity (16 Dec): the status is a chip inside the map viewport, in its lower half, not
                // a strip across the screen's bottom edge.
                var summaryLeft = 186f + phoneSummary.anchoredPosition.x * phoneScale;
                var summaryBottom = 60f + phoneSummary.anchoredPosition.y * phoneScale;
                Assert.GreaterOrEqual(summaryLeft, shell.Viewport.xMin - 0.5f);
                Assert.LessOrEqual(summaryLeft + phoneSummary.sizeDelta.x * phoneScale, shell.Viewport.xMax + 0.5f);
                Assert.GreaterOrEqual(summaryBottom, shell.Viewport.yMin - 0.5f);
                Assert.Less(summaryBottom + phoneSummary.sizeDelta.y * phoneScale, shell.Viewport.center.y);
                AssertTransport(shell, 2868f, 1320f, phone);
                // Visual identity step 5 (16 Dec): the panel is floating glass inside the safe area, 8 pt from its right
                // edge (was: a strip that ran under the notch to the screen's edge).
                var contextLeft = 186f + phoneContext.anchoredPosition.x * phoneScale;
                var contextRight = contextLeft + phoneContext.sizeDelta.x * phoneScale;
                Assert.AreEqual(phone.xMax - UiMetrics.Edge * UiScale.Screen(1320f), contextRight, 1f);
                Assert.GreaterOrEqual(contextLeft, phone.xMin - 0.5f, "the panel inside the safe area");
                Assert.GreaterOrEqual(contextLeft, shell.Viewport.xMax - 0.5f, "the map viewport ends where the panel begins");
                var brand = Find(shell.transform, "Brand") as RectTransform;
                var brandCore = Find(shell.transform, "BrandCore") as RectTransform;
                Assert.GreaterOrEqual(phoneHeader.anchoredPosition.x * phoneScale + 186f + brand.anchoredPosition.x * phoneScale, phone.xMin - 0.5f);
                Assert.AreEqual(brand.anchoredPosition.y, brandCore.anchoredPosition.y, 0.05f);
                Assert.AreEqual(brand.GetComponent<Text>().fontSize, brandCore.GetComponent<Text>().fontSize);
                var phoneChip = Find(shell.transform, "RegionChip") as RectTransform;
                var coreRight = 186f + (phoneHeader.anchoredPosition.x + brandCore.anchoredPosition.x + brandCore.sizeDelta.x) * phoneScale;
                var chipLeft = 186f + (phoneHeader.anchoredPosition.x + phoneChip.anchoredPosition.x) * phoneScale;
                Assert.Greater(chipLeft, coreRight + 0.5f);
                var chipRight = chipLeft + phoneChip.sizeDelta.x * phoneScale;
                var chipBottom = 60f + (phoneHeader.anchoredPosition.y + phoneChip.anchoredPosition.y) * phoneScale;
                var chipTop = chipBottom + phoneChip.rect.height * phoneScale;
                Assert.GreaterOrEqual(chipLeft, phone.xMin - 0.5f);
                Assert.LessOrEqual(chipRight, phone.xMax + 0.5f);
                Assert.GreaterOrEqual(chipBottom, phone.yMin - 0.5f);
                Assert.LessOrEqual(chipTop, phone.yMax + 0.5f);
                Assert.GreaterOrEqual(phoneChip.rect.height * phoneScale, 40f);
                var close = shell.CloseButton.GetComponent<RectTransform>();
                var closeRight = 186f + (phoneContext.anchoredPosition.x + phoneContext.sizeDelta.x + close.anchoredPosition.x) * phoneScale;
                Assert.LessOrEqual(closeRight, phone.xMax + 0.5f);
                Assert.GreaterOrEqual(close.sizeDelta.x * phoneScale, 40f);

                shell.ShowCity(null);
                Assert.IsFalse(shell.CoordinatesVisible);
                shell.ShowCity("izmir");
                StringAssert.Contains("35", shell.CityPanel.PlateText);
                Assert.IsFalse(shell.CoordinatesVisible, "no coordinates");
                for (var i = 0; i < shell.SummaryText.Length; i++)
                    Assert.IsFalse(char.IsDigit(shell.SummaryText[i]));
                shell.ShowCity("trabzon");
                StringAssert.Contains("61", shell.CityPanel.PlateText);
                var compact = new Rect(32f, 16f, 868f, 398f);
                shell.Apply(932f, 430f, compact);
                Assert.IsTrue(shell.Transport.Root.gameObject.activeSelf);
                var scale = MapHudLayout.CanvasScale(932f, 430f);
                var leftBleed = Find(shell.transform, "LeftBleed") as RectTransform;
                var rightBleed = Find(shell.transform, "RightBleed") as RectTransform;
                Assert.IsFalse(leftBleed.GetComponent<UnityEngine.UI.Image>().raycastTarget);
                Assert.IsFalse(rightBleed.GetComponent<UnityEngine.UI.Image>().raycastTarget);
                // No rail: the map shows through the left safe-area inset, so the left bleed is empty.
                Assert.AreEqual(0f, 32f + leftBleed.anchoredPosition.x * scale, 1f);
                Assert.AreEqual(0f, leftBleed.sizeDelta.x * scale, 0.5f);
                Assert.IsFalse(leftBleed.gameObject.activeSelf);
                // Visual identity step 5 (16 Dec): the panel floats inside the safe area, so the map shows through the
                // right inset as well and the right bleed is empty too (was: the solid panel's fill ran to the edge).
                Assert.AreEqual(0f, rightBleed.sizeDelta.x * scale, 0.5f);
                Assert.IsFalse(rightBleed.gameObject.activeSelf);
                AssertTransport(shell, 932f, 430f, compact);
                Assert.IsTrue(MapCities.TryGet("izmir", out var izmir));
                Assert.AreEqual("tr-35-izmir", izmir.Id);
                Assert.AreEqual(38.4381d, izmir.Latitude, 0.0000001d);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }

            Assert.AreEqual(SceneSha, Sha(ScenePath));
            Assert.AreEqual(0, Object.FindObjectsByType<MapCommandShell>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
        }

        static void AssertTransport(MapCommandShell shell, float width, float height, Rect safe)
        {
            var label = width + "x" + height;
            var touch = MapCommandLayout.TouchPixels(width, height);
            Assert.IsFalse(Find(shell.transform, "ModuleRail").gameObject.activeSelf, label);
            Assert.AreEqual(0f, shell.RailRect.width, 0.01f, label);
            Assert.AreEqual(safe.xMin, shell.Viewport.xMin, 0.5f, label);
            var transport = shell.Transport;
            Assert.IsNotNull(transport, label);
            Assert.IsTrue(transport.Intact, label);
            Assert.AreEqual(1, CountNamed(shell.transform, MapTransportMenu.RootName), label);
            var button = TransportGeometry.ButtonScreenRect(shell, width, height, safe);
            Assert.GreaterOrEqual(button.width, touch - 1f, label);
            Assert.GreaterOrEqual(button.height, touch - 1f, label);
            Assert.GreaterOrEqual(button.xMin, shell.Viewport.xMin - 0.5f, label);
            Assert.GreaterOrEqual(button.yMin, shell.Viewport.yMin - 0.5f, label);
            Assert.LessOrEqual(button.xMax, shell.Viewport.xMax + 0.5f, label);
            Assert.LessOrEqual(button.yMax, shell.Viewport.yMax + 0.5f, label);
            var face = transport.Button.GetComponent<Image>();
            Assert.IsTrue(face.raycastTarget, label);
            var graphics = transport.Button.GetComponentsInChildren<Graphic>(true);
            for (var i = 0; i < graphics.Length; i++)
            {
                if (graphics[i].gameObject != transport.Button.gameObject)
                    Assert.IsFalse(graphics[i].raycastTarget, label + " " + graphics[i].name);
            }
        }

        /// <summary>
        /// The glass of a chip that only shows something (the brand, the level, the balance): it stops a touch
        /// from reaching the map under the chip. Button chips leave the touch to the button.
        /// </summary>
        static bool ChipGlass(Transform graphic)
        {
            if (graphic.name != "Fill" || graphic.parent == null || graphic.parent.name != UiTopChips.GlassName)
                return false;

            var chip = graphic.parent.parent;
            return chip != null
                && (chip.name == UiTopChips.BrandChipName || chip.name == MapTopHud.LevelRootName || chip.name == MapTopHud.BalanceRootName || chip.name == "HudGold");
        }

        /// <summary>The delivery result card's glass: it keeps taps off the map behind it.</summary>
        static bool ResultCardPlate(Transform graphic)
        {
            return graphic.name == "Fill" && graphic.parent != null && graphic.parent.name == "DeliveryResultCard";
        }

        /// <summary>
        /// The invisible touch area of a button from the shared kit (UiButtons): the one thing of the button that
        /// takes the touch, at least 44 pt each way.
        /// </summary>
        static bool ButtonTouchArea(Transform graphic)
        {
            if (graphic.name != "Hit" || graphic.parent == null)
                return false;
            var face = graphic.parent.GetComponent<UiButtonFace>();
            return face != null && face.Hit == graphic && graphic.parent.GetComponent<Button>() != null
                && graphic.GetComponent<Image>().color.a <= 0.001f;
        }

        static bool AllowedRaycast(string name)
        {
            if (name != null && (name.StartsWith("Management") || name.StartsWith("DeliveryResult") || name.StartsWith("Soon") || name.StartsWith("MapSoon") || name.StartsWith("RailScroll") || name.StartsWith("City")))
                return true;

            switch (name)
            {
                case "CommandHeader":
                case "HudGoldAdd":
                case "HudNotifications":
                case "HudSettings":
                case "GoalCard":
                case "TransportButton":
                case "TransportList":
                case "ModuleRail":
                case "RailViewport":
                case "ContextPanel":
                case "SummaryBar":
                case "Close":
                case "RegionChip":
                case "RegionMenu":
                case "RegionViewport":
                case "Region0":
                case "Region1":
                case "Region2":
                case "Region3":
                case "Region4":
                case "Region5":
                case "Region6":
                case "Region7":
                case "Mode0":
                case "Mode1":
                case "Mode2":
                case "Mode3":
                case "Mode4":
                case "Mode5":
                case "Mode6":
                case "Mode7":
                    return true;
                default:
                    return false;
            }
        }

        static string Value(StringTableCollection collection, string code, string key)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code == code)
                    return table.GetEntry(key).Value;
            }

            Assert.Fail(code);
            return null;
        }

        static float GraphicAlpha(Transform root, string name)
        {
            var found = Find(root, name);
            Assert.IsNotNull(found, name);
            var image = found.GetComponent<Image>();
            Assert.IsNotNull(image, name);
            return image.color.a;
        }

        static int CountNamed(Transform parent, string name)
        {
            var count = parent.name == name ? 1 : 0;
            for (var i = 0; i < parent.childCount; i++)
                count += CountNamed(parent.GetChild(i), name);
            return count;
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name)
                return root;

            for (var i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
        }

        static int Count<T>(Scene scene) where T : Component
        {
            var count = 0;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
                count += roots[i].GetComponentsInChildren<T>(true).Length;
            return count;
        }

        static string Sha(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(stream);
                var text = new System.Text.StringBuilder(hash.Length * 2);
                for (var i = 0; i < hash.Length; i++)
                    text.Append(hash[i].ToString("x2"));
                return text.ToString();
            }
        }
    }
}
