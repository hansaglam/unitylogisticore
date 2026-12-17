using System.IO;
using System.Security.Cryptography;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The bottom-left transport menu that replaced the map's left rail: one button naming the
    /// selected mode, and Road, Rail, Sea, and Air above it with only Road live.
    /// Editor geometry is not a physical-touch PASS.
    /// </summary>
    public sealed class MapTransportMenuTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";
        const string SceneSha = "e437dc5fbf47f9e7f55b7d76e347fdce63fe1c06bd4506ba931ecfff8bd678a0";
        const string ProjectSettingsPath = "ProjectSettings/ProjectSettings.asset";

        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f),
            new Vector2(844f, 390f),
            new Vector2(932f, 430f),
            new Vector2(960f, 540f),
            new Vector2(1280f, 720f),
            new Vector2(1920f, 1080f),
            new Vector2(2868f, 1320f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(0f, 0f, 844f, 390f),
            new Rect(47f, 21f, 750f, 369f),
            new Rect(32f, 16f, 868f, 398f),
            new Rect(0f, 0f, 960f, 540f),
            new Rect(0f, 0f, 1280f, 720f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(186f, 60f, 2496f, 1200f)
        };

        static readonly string[] Captions = { "Transport", "Ulaşım", "Verkehr" };
        static readonly string[] RoadNames = { "Road", "Karayolu", "Straße" };
        static readonly string[] SoonTags = { "COMING SOON", "YAKINDA", "DEMNÄCHST" };

        GameObject _root;
        MapCommandShell _shell;

        [SetUp]
        public void SetUp()
        {
            // Visual identity step 6 (owner, 17 December): the map shows no transport control while road is the
            // only live mode. This test measures the control as it returns with a second mode (rail).
            MapTransportMenu.LiveModesForTests = 2;
            MapSceneSetup.EnsureLocalization();
            _root = new GameObject("TransportRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            _shell = _root.GetComponent<MapCommandShell>();
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
        }

        [TearDown]
        public void TearDown()
        {
            MapTransportMenu.LiveModesForTests = null;
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            _shell = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        [Test]
        public void Build_HasOneButtonAndFourModesWithOnlyRoadLive()
        {
            var transport = _shell.Transport;
            Assert.IsNotNull(transport);
            Assert.IsTrue(transport.Intact);
            Assert.AreEqual(MapTransportMenu.RootName, transport.Root.name);
            Assert.AreEqual(MapTransportMenu.ButtonName, transport.Button.name);
            Assert.AreEqual(MapTransportMenu.ListName, transport.List.name);
            Assert.AreEqual(1, CountNamed(_shell.transform, MapTransportMenu.RootName));
            Assert.IsTrue(transport.Root.IsChildOf(_shell.transform));
            Assert.IsTrue(transport.Button.transform.IsChildOf(transport.Root));
            Assert.IsTrue(transport.List.IsChildOf(transport.Root));
            Assert.IsFalse(transport.Open);
            Assert.IsFalse(transport.List.gameObject.activeSelf);
            Assert.AreEqual(MapTransportMenu.Road, transport.Selected);
            Assert.AreEqual(4, MapTransportMenu.ModeCount);
            Assert.AreEqual(0, MapTransportMenu.Road);
            Assert.IsNull(transport.Row(-1));
            Assert.IsNull(transport.Row(MapTransportMenu.ModeCount));

            var icons = new[] { UiIcons.Road, UiIcons.Train, UiIcons.Ship, UiIcons.Plane };
            for (var i = 0; i < MapTransportMenu.ModeCount; i++)
            {
                var row = transport.Row(i);
                Assert.IsNotNull(row, "Mode" + i);
                Assert.AreEqual("Mode" + i, row.name);
                Assert.IsTrue(row.transform.IsChildOf(transport.List), "Mode" + i);
                Assert.AreEqual(i == MapTransportMenu.Road, MapTransportMenu.IsLive(i), "Mode" + i);
                Assert.AreEqual(MapTransportMenu.IsLive(i), row.interactable, "Mode" + i);
                Assert.IsTrue(row.targetGraphic.raycastTarget, "Mode" + i);
                Assert.AreEqual(UiIcons.Get(icons[i]), row.transform.Find("Icon").GetComponent<Image>().sprite, "Mode" + i);
                var graphics = row.GetComponentsInChildren<Graphic>(true);
                for (var g = 0; g < graphics.Length; g++)
                {
                    if (graphics[g].gameObject != row.gameObject)
                        Assert.IsFalse(graphics[g].raycastTarget, "Mode" + i + " " + graphics[g].name);
                }

                var locked = row.transform.Find("Lock");
                var soon = row.transform.Find("Soon");
                if (MapTransportMenu.IsLive(i))
                {
                    Assert.IsNull(locked, "Mode" + i);
                    Assert.IsNull(soon, "Mode" + i);
                    continue;
                }

                Assert.IsNotNull(locked, "Mode" + i);
                Assert.AreEqual(UiIcons.Get(UiIcons.Lock), locked.GetComponent<Image>().sprite, "Mode" + i);
                Assert.IsNotNull(soon, "Mode" + i);
                Assert.IsNotNull(soon.GetComponent<Text>(), "Mode" + i);
            }

            Assert.AreEqual(UiIcons.Get(UiIcons.Road), transport.Button.transform.Find("Icon").GetComponent<Image>().sprite);
            Assert.IsFalse(MapTransportMenu.IsLive(-1));
            Assert.IsFalse(MapTransportMenu.IsLive(MapTransportMenu.ModeCount));
        }

        [Test]
        public void Copy_NamesTheMenuTheSelectedModeAndTheLockedModes()
        {
            var transport = _shell.Transport;
            var caption = transport.Button.transform.Find("Caption").GetComponent<Text>().text;
            CollectionAssert.Contains(Captions, caption);
            CollectionAssert.Contains(RoadNames, transport.SelectedLabel);
            Assert.AreEqual(transport.SelectedLabel, transport.Row(MapTransportMenu.Road).transform.Find("Label").GetComponent<Text>().text);
            for (var i = 0; i < MapTransportMenu.ModeCount; i++)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(transport.Row(i).transform.Find("Label").GetComponent<Text>().text), "Mode" + i);
                if (!MapTransportMenu.IsLive(i))
                    CollectionAssert.Contains(SoonTags, transport.Row(i).transform.Find("Soon").GetComponent<Text>().text, "Mode" + i);
            }
        }

        [Test]
        public void Copy_ExistsInEnglishTurkishAndGerman()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(MapContent.Table);
            Assert.IsNotNull(collection);
            Assert.AreEqual("map.transport.title", MapContent.TransportTitle);
            CollectionAssert.Contains(MapContent.Keys, MapContent.TransportTitle);
            Assert.AreEqual(Captions[0], Value(collection, "en", MapContent.TransportTitle));
            Assert.AreEqual(Captions[1], Value(collection, "tr", MapContent.TransportTitle));
            Assert.AreEqual(Captions[2], Value(collection, "de", MapContent.TransportTitle));

            Assert.AreEqual(MapTransportMenu.ModeCount, MapContent.TransportModes.Length);
            Assert.AreEqual(MapContent.RailRoad, MapContent.TransportModes[0]);
            Assert.AreEqual(MapContent.RailRail, MapContent.TransportModes[1]);
            Assert.AreEqual(MapContent.RailSea, MapContent.TransportModes[2]);
            Assert.AreEqual(MapContent.RailAir, MapContent.TransportModes[3]);
            var codes = new[] { "en", "tr", "de" };
            for (var c = 0; c < codes.Length; c++)
            {
                Assert.AreEqual(RoadNames[c], Value(collection, codes[c], MapContent.RailRoad));
                Assert.AreEqual(SoonTags[c], Value(collection, codes[c], MapContent.ModeSoon));
                for (var i = 0; i < MapContent.TransportModes.Length; i++)
                    Assert.IsFalse(string.IsNullOrWhiteSpace(Value(collection, codes[c], MapContent.TransportModes[i])), codes[c] + " " + i);
            }
        }

        [Test]
        public void Toggle_OpensAndClosesTheListAndFlipsTheChevron()
        {
            var transport = _shell.Transport;
            var chevron = transport.Button.transform.Find("Chevron").GetComponent<Image>();
            Assert.AreEqual(UiIcons.Get(UiIcons.ChevronUp), chevron.sprite);
            Assert.AreEqual(0, transport.Button.onClick.GetPersistentEventCount());

            transport.Button.onClick.Invoke();
            Assert.IsTrue(transport.Open);
            Assert.IsTrue(transport.List.gameObject.activeSelf);
            Assert.AreEqual(UiIcons.Get(UiIcons.ChevronDown), chevron.sprite);
            Assert.AreEqual(_shell.transform.childCount - 1, transport.Root.GetSiblingIndex());

            transport.Toggle();
            Assert.IsFalse(transport.Open);
            Assert.IsFalse(transport.List.gameObject.activeSelf);
            Assert.AreEqual(UiIcons.Get(UiIcons.ChevronUp), chevron.sprite);

            transport.Toggle();
            transport.Close();
            Assert.IsFalse(transport.Open);
            Assert.IsFalse(transport.List.gameObject.activeSelf);
            transport.Close();
            Assert.IsFalse(transport.Open);
        }

        [Test]
        public void Layout_KeepsEveryTargetOneTouchWideInsideTheViewport()
        {
            var transport = _shell.Transport;
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var safe = Safes[s];
                var label = w + "x" + h + " " + safe;
                _shell.Apply(w, h, safe);
                transport.Toggle();
                Assert.IsTrue(transport.Open, label);

                var metrics = MapCommandLayout.Evaluate(w, h, safe, _shell.ContextOpen);
                Assert.AreEqual(0f, metrics.Rail.width, 0.01f, label);
                Assert.AreEqual(safe.xMin, metrics.Viewport.xMin, 0.5f, label);
                Assert.AreEqual(metrics.Viewport.xMin, _shell.Viewport.xMin, 0.5f, label);

                var touch = MapCommandLayout.TouchPixels(w, h);
                var viewport = _shell.Viewport;
                var button = TransportGeometry.ButtonScreenRect(_shell, w, h, safe);
                Assert.GreaterOrEqual(button.width, touch - 1f, label + " button");
                Assert.GreaterOrEqual(button.height, touch - 1f, label + " button");
                AssertInside(viewport, button, label + " button");

                var list = TransportGeometry.ListScreenRect(_shell, w, h, safe);
                AssertInside(viewport, list, label + " list");
                if (transport.OpensBeside)
                    Assert.GreaterOrEqual(list.xMin, button.xMax - 0.5f, label + " list beside the button");
                else
                    Assert.GreaterOrEqual(list.yMin, button.yMax - 0.5f, label + " list above the button");

                for (var i = 0; i < MapTransportMenu.ModeCount; i++)
                {
                    var row = TransportGeometry.RowScreenRect(_shell, i, w, h, safe);
                    Assert.GreaterOrEqual(row.width, touch - 1f, label + " Mode" + i);
                    Assert.GreaterOrEqual(row.height, touch - 1f, label + " Mode" + i);
                    AssertInside(list, row, label + " Mode" + i);
                    for (var j = 0; j < i; j++)
                    {
                        var other = TransportGeometry.RowScreenRect(_shell, j, w, h, safe);
                        Assert.IsFalse(Overlaps(row, other), label + " Mode" + i + " vs Mode" + j);
                        Assert.Less(row.yMax, other.yMin + 0.5f, label + " Road stays on top");
                    }

                    var labelText = transport.Row(i).transform.Find("Label").GetComponent<Text>();
                    Assert.GreaterOrEqual(labelText.fontSize, MapTopHud.MinReadableFont, label + " Mode" + i);
                }

                transport.Close();
            }
        }

        [Test]
        public void ChooseRoad_ClosesTheListAndOpensTheRoadPanelThenComesBack()
        {
            Assert.AreEqual(SceneSha, Sha(ScenePath));
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                shell.Apply(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f));
                var transport = shell.Transport;
                Assert.IsTrue(transport.Root.gameObject.activeSelf);

                transport.Toggle();
                transport.Row(MapTransportMenu.Road).onClick.Invoke();
                Assert.IsFalse(transport.Open);
                Assert.IsTrue(shell.ManagementOpen);
                Assert.AreEqual(MapModule.Road, shell.ActiveModule);
                Assert.AreEqual(MapModuleIds.RailIndex(MapModule.Road), shell.ModuleIndex);
                Assert.AreEqual(AppTab.WorldMap, shell.CurrentTab);
                Assert.IsFalse(shell.SoonOpen);
                Assert.IsFalse(transport.Root.gameObject.activeSelf, "hidden while a panel is open");

                shell.Management.CloseButton.onClick.Invoke();
                Assert.IsFalse(shell.ManagementOpen);
                Assert.IsTrue(transport.Root.gameObject.activeSelf, "back after the panel closes");

                // A tab opening a panel over an open list hides the menu and drops the list.
                transport.Toggle();
                Assert.IsTrue(transport.Open);
                shell.OpenManagement(MapModule.Fleet);
                Assert.IsFalse(transport.Root.gameObject.activeSelf);
                Assert.IsFalse(transport.Open);
                shell.CloseContext();
                Assert.IsTrue(transport.Root.gameObject.activeSelf);
                Assert.IsFalse(transport.Open);

                transport.ChooseRoad();
                Assert.AreEqual(MapModule.Road, shell.ActiveModule);
                shell.CloseContext();
                Assert.AreEqual(1, Count<EventSystem>(scene));
                Assert.AreEqual(0, Count<MapSoonPanel>(scene));
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }

            Assert.AreEqual(SceneSha, Sha(ScenePath));
        }

        [Test]
        public void TabBar_KeepsTheMenuInsideTheMapAboveTheBar()
        {
            Assert.AreEqual(SceneSha, Sha(ScenePath));
            var settings = Sha(ProjectSettingsPath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var canvas = shell.GetComponentInParent<Canvas>();
                var bar = shell.AttachTabBar(canvas.transform as RectTransform);
                Assert.IsNotNull(bar);
                var screens = new[] { new Vector2(2868f, 1320f), new Vector2(1920f, 1080f), new Vector2(932f, 430f) };
                var safes = new[] { new Rect(186f, 60f, 2496f, 1200f), new Rect(0f, 0f, 1920f, 1080f), new Rect(59f, 21f, 814f, 409f) };
                for (var s = 0; s < screens.Length; s++)
                {
                    var w = screens[s].x;
                    var h = screens[s].y;
                    var label = w + "x" + h;
                    shell.Apply(w, h, safes[s]);
                    bar.Apply(w, h, safes[s]);
                    var tabs = AppTabBarLayout.Evaluate(w, h, safes[s]);
                    var above = AppTabBarLayout.Above(w, h, safes[s]);
                    Assert.AreEqual(safes[s].xMin, shell.Viewport.xMin, 0.5f, label);
                    shell.Transport.Toggle();
                    var button = TransportGeometry.ButtonScreenRect(shell, w, h, above);
                    var list = TransportGeometry.ListScreenRect(shell, w, h, above);
                    Assert.GreaterOrEqual(button.yMin, tabs.Top - 0.5f, label);
                    Assert.GreaterOrEqual(button.height, MapCommandLayout.TouchPixels(w, h) - 1f, label);
                    AssertInside(shell.Viewport, button, label + " button");
                    AssertInside(shell.Viewport, list, label + " list");
                    shell.Transport.Close();
                }
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }

            Assert.AreEqual(SceneSha, Sha(ScenePath));
            Assert.AreEqual(settings, Sha(ProjectSettingsPath));
        }

        [Test]
        public void TwentyCycles_KeepOneMenuAndOneEventSystem()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                shell.Apply(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f));
                var transport = shell.Transport;
                for (var i = 0; i < 20; i++)
                {
                    transport.Toggle();
                    transport.Row(1).onClick.Invoke();
                    Assert.IsTrue(transport.Open, "cycle " + i + " locked row");
                    transport.ChooseRoad();
                    shell.SetManagementExpanded(true);
                    shell.Management.CloseButton.onClick.Invoke();
                    shell.ShowModule(0);
                    shell.CloseContext();
                    Assert.IsFalse(shell.ManagementOpen, "cycle " + i);
                    Assert.IsTrue(transport.Root.gameObject.activeSelf, "cycle " + i);
                    Assert.AreSame(transport, shell.Transport, "cycle " + i);
                    Assert.AreEqual(1, CountNamed(shell.transform, MapTransportMenu.RootName), "cycle " + i);
                    Assert.AreEqual(1, Count<MapCommandShell>(scene), "cycle " + i);
                    Assert.AreEqual(1, Count<EventSystem>(scene), "cycle " + i);
                    Assert.AreEqual(0, Count<MapSoonPanel>(scene), "cycle " + i);
                }
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void AssertInside(Rect outer, Rect inner, string label)
        {
            Assert.GreaterOrEqual(inner.xMin, outer.xMin - 0.5f, label + " left");
            Assert.GreaterOrEqual(inner.yMin, outer.yMin - 0.5f, label + " bottom");
            Assert.LessOrEqual(inner.xMax, outer.xMax + 0.5f, label + " right");
            Assert.LessOrEqual(inner.yMax, outer.yMax + 0.5f, label + " top");
        }

        static bool Overlaps(Rect a, Rect b)
        {
            return a.xMin < b.xMax - 0.5f && a.xMax > b.xMin + 0.5f && a.yMin < b.yMax - 0.5f && a.yMax > b.yMin + 0.5f;
        }

        static string Value(StringTableCollection collection, string code, string key)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != code)
                    continue;

                var entry = table.GetEntry(key);
                Assert.IsNotNull(entry, code + " " + key);
                return entry.Value;
            }

            Assert.Fail("Missing table " + code);
            return null;
        }

        static int CountNamed(Transform root, string name)
        {
            var count = 0;
            var items = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < items.Length; i++)
            {
                if (items[i].name == name)
                    count++;
            }

            return count;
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

    /// <summary>
    /// Screen-pixel frames of the transport menu, from the canvas placement the shell writes:
    /// the menu root is anchored at the shell's bottom-left corner, which sits at the layout
    /// safe area's origin (the safe area, or the strip above the tab bar when one is attached).
    /// </summary>
    internal static class TransportGeometry
    {
        public static Rect ButtonScreenRect(MapCommandShell shell, float width, float height, Rect origin)
        {
            var transport = shell.Transport;
            var button = (RectTransform)transport.Button.transform;
            return ToScreen(origin, width, height, transport.Root.anchoredPosition + button.anchoredPosition, button.sizeDelta);
        }

        public static Rect ListScreenRect(MapCommandShell shell, float width, float height, Rect origin)
        {
            var transport = shell.Transport;
            return ToScreen(origin, width, height, transport.Root.anchoredPosition + transport.List.anchoredPosition, transport.List.sizeDelta);
        }

        public static Rect RowScreenRect(MapCommandShell shell, int index, float width, float height, Rect origin)
        {
            var transport = shell.Transport;
            var row = (RectTransform)transport.Row(index).transform;
            var position = transport.Root.anchoredPosition + transport.List.anchoredPosition + row.anchoredPosition;
            return ToScreen(origin, width, height, position, row.sizeDelta);
        }

        static Rect ToScreen(Rect origin, float width, float height, Vector2 canvasPosition, Vector2 canvasSize)
        {
            var scale = MapHudLayout.CanvasScale(width, height);
            if (scale < 0.0001f)
                scale = 1f;
            var safe = origin.width < 1f || origin.height < 1f ? new Rect(0f, 0f, width, height) : origin;
            return new Rect(
                safe.xMin + canvasPosition.x * scale,
                safe.yMin + canvasPosition.y * scale,
                canvasSize.x * scale,
                canvasSize.y * scale);
        }
    }
}
