using System.IO;
using System.Security.Cryptography;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    public sealed class MapChromeLayoutTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";
        const string SceneSha = "e437dc5fbf47f9e7f55b7d76e347fdce63fe1c06bd4506ba931ecfff8bd678a0";
        const string ProjectSettingsPath = "ProjectSettings/ProjectSettings.asset";

        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f),
            new Vector2(932f, 430f),
            new Vector2(960f, 540f),
            new Vector2(1280f, 720f),
            new Vector2(1920f, 1080f),
            new Vector2(2868f, 1320f)
        };

        static readonly Rect[] Frames =
        {
            new Rect(0f, 0f, 844f, 390f),
            new Rect(32f, 16f, 868f, 398f),
            new Rect(0f, 0f, 960f, 540f),
            new Rect(0f, 0f, 1280f, 720f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(186f, 60f, 2496f, 1200f)
        };

        static readonly string[] Locales = { "tr", "en", "de" };

        [TearDown]
        public void ResetTransportPose()
        {
            MapTransportMenu.LiveModesForTests = null;
        }

        [Test]
        public void PhoneTransport_ShowsRoadAndFutureModesWithoutStatusChipOverlap()
        {
            // Visual identity step 6 (owner, 17 December): the map shows no transport control while road is the
            // only live mode. This test measures the control as it returns with a second mode (rail).
            MapTransportMenu.LiveModesForTests = 2;
            Assert.AreEqual(SceneSha, Sha(ScenePath));
            var beforeSettings = Sha(ProjectSettingsPath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var phone = new Rect(186f, 60f, 2496f, 1200f);
                shell.Apply(2868f, 1320f, phone);
                Canvas.ForceUpdateCanvases();

                var metrics = MapCommandLayout.Evaluate(2868f, 1320f, phone, true);
                Assert.AreEqual(0f, metrics.Rail.width, 0.01f);
                Assert.AreEqual(phone.xMin, metrics.Viewport.xMin, 0.5f);
                Assert.AreEqual(4, MapContent.TransportModes.Length);
                Assert.AreEqual(MapTransportMenu.ModeCount, MapContent.TransportModes.Length);
                Assert.IsFalse(Find(shell.transform, "ModuleRail").gameObject.activeSelf);

                // Visual identity (16 Dec): the footer strip is gone; the status is a chip that floats beside
                // the transport control, on its baseline.
                var summary = Find(shell.transform, "SummaryBar") as RectTransform;
                var scale = MapHudLayout.CanvasScale(2868f, 1320f);
                var summaryTop = 60f + (summary.anchoredPosition.y + summary.sizeDelta.y) * scale;
                var summaryLeft = phone.xMin + summary.anchoredPosition.x * scale;
                var transport = shell.Transport;
                transport.Toggle();
                Assert.IsTrue(transport.List.gameObject.activeInHierarchy);

                var touch = MapCommandLayout.TouchPixels(2868f, 1320f);
                var button = TransportGeometry.ButtonScreenRect(shell, 2868f, 1320f, phone);
                Assert.GreaterOrEqual(button.yMin, metrics.Viewport.yMin - 0.5f, "the button stays in the map viewport");
                Assert.GreaterOrEqual(summaryLeft, button.xMax - 0.5f, "the status chip starts after the button");
                Assert.GreaterOrEqual(button.yMax, summaryTop - 0.5f, "the open list starts above the status chip");
                Rect previous = default;
                for (var i = 0; i < MapTransportMenu.ModeCount; i++)
                {
                    var row = TransportGeometry.RowScreenRect(shell, i, 2868f, 1320f, phone);
                    Assert.IsTrue(transport.Row(i).gameObject.activeInHierarchy, "Mode" + i);
                    Assert.GreaterOrEqual(row.height, touch - 1f, "Mode" + i);
                    Assert.GreaterOrEqual(row.width, touch - 1f, "Mode" + i);
                    Assert.GreaterOrEqual(row.yMin, button.yMax - 0.5f, "Mode" + i + " above the button");
                    Assert.GreaterOrEqual(row.xMin, metrics.Viewport.xMin - 0.5f, "Mode" + i);
                    Assert.LessOrEqual(row.yMax, metrics.Viewport.yMax + 0.5f, "Mode" + i + " below the header");
                    Assert.GreaterOrEqual(row.yMin, summaryTop - 0.5f, "Mode" + i + " above the status chip");

                    var icon = transport.Row(i).transform.Find("Icon") as RectTransform;
                    var label = transport.Row(i).transform.Find("Label") as RectTransform;
                    Assert.IsNotNull(icon, "Mode" + i);
                    Assert.IsNotNull(label, "Mode" + i);
                    Assert.Less(icon.anchoredPosition.x, label.anchoredPosition.x, "Mode" + i + " icon leads");

                    // Road at the top, then Rail, Sea, and Air below without overlapping.
                    if (i > 0)
                        Assert.LessOrEqual(row.yMax, previous.yMin + 0.5f, "Mode" + i);
                    previous = row;
                }

                Assert.IsTrue(shell.SelectRegion(0));
                AssertBrandChip(shell, 2868f, 1320f, phone, null);
                Assert.IsTrue(shell.SelectRegion(1));
                AssertBrandChip(shell, 2868f, 1320f, phone, null);
                Assert.IsTrue(shell.SelectRegion(0));
                AssertBrandChip(shell, 2868f, 1320f, phone, null);

                shell.ShowModule(0);
                Assert.IsTrue(shell.ManagementOpen);
                Assert.IsFalse(shell.ContextOpen);
                Assert.IsFalse(transport.Root.gameObject.activeSelf);
                Assert.IsFalse(transport.Open);
                AssertBrandChip(shell, 2868f, 1320f, phone, null);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }

            Assert.AreEqual(SceneSha, Sha(ScenePath));
            Assert.AreEqual(beforeSettings, Sha(ProjectSettingsPath));
        }

        [Test]
        public void BrandAndChip_StayClearAcrossRegionsLocalesAndFixtures()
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
                var labels = new[]
                {
                    new[] { "Dünya", "Türkiye", "Avrupa", "Asya", "Afrika", "Kuzey Amerika", "Güney Amerika", "Okyanusya" },
                    new[] { "World", "Turkey", "Europe", "Asia", "Africa", "North America", "South America", "Oceania" },
                    new[] { "Welt", "Türkei", "Europa", "Asien", "Afrika", "Nordamerika", "Südamerika", "Ozeanien" }
                };

                for (var frame = 0; frame < Screens.Length; frame++)
                {
                    var screen = Screens[frame];
                    var safe = Frames[frame];
                    shell.Apply(screen.x, screen.y, safe);
                    Canvas.ForceUpdateCanvases();
                    var metrics = MapCommandLayout.Evaluate(screen.x, screen.y, safe, true);
                    for (var locale = 0; locale < labels.Length; locale++)
                    {
                        for (var region = 0; region < 8; region++)
                        {
                            Assert.IsTrue(shell.SelectRegion(region), Locales[locale] + " " + region);
                            shell.PreviewRegionLabel(labels[locale][region]);
                            Canvas.ForceUpdateCanvases();
                            AssertBrandChip(shell, screen.x, screen.y, safe, labels[locale][region]);
                        }
                    }

                    // The transport control stays in the map viewport at every fixture.
                    Assert.AreEqual(safe.xMin, metrics.Viewport.xMin, 0.5f, screen.ToString());
                    var transport = TransportGeometry.ButtonScreenRect(shell, screen.x, screen.y, safe);
                    Assert.IsTrue(shell.Transport.Root.gameObject.activeInHierarchy, screen.ToString());
                    Assert.GreaterOrEqual(transport.xMin, safe.xMin - 0.5f, screen.ToString());
                    Assert.GreaterOrEqual(transport.yMin, metrics.Viewport.yMin - 0.5f, screen.ToString());
                    Assert.LessOrEqual(transport.yMax, metrics.Viewport.yMax + 0.5f, screen.ToString());
                }
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }

            Assert.AreEqual(SceneSha, Sha(ScenePath));
        }

        static void AssertBrandChip(MapCommandShell shell, float width, float height, Rect safe, string expectedChip)
        {
            Canvas.ForceUpdateCanvases();
            var scale = MapHudLayout.CanvasScale(width, height);
            var header = Find(shell.transform, "CommandHeader") as RectTransform;
            var brand = Find(shell.transform, "Brand") as RectTransform;
            var core = Find(shell.transform, "BrandCore") as RectTransform;
            var chip = Find(shell.transform, "RegionChip") as RectTransform;
            var brandText = brand.GetComponent<Text>();
            var coreText = core.GetComponent<Text>();
            Assert.AreEqual("Logisti", brandText.text);
            Assert.AreEqual("Core", coreText.text);
            Assert.AreEqual(brandText.fontSize, coreText.fontSize);
            Assert.AreEqual(brand.anchoredPosition.y, core.anchoredPosition.y, 0.05f);
            Assert.AreEqual(brand.sizeDelta.y, core.sizeDelta.y, 0.05f);

            var brandLeft = safe.xMin + (header.anchoredPosition.x + brand.anchoredPosition.x) * scale;
            var coreLeft = safe.xMin + (header.anchoredPosition.x + core.anchoredPosition.x) * scale;
            var coreRight = coreLeft + core.sizeDelta.x * scale;
            Assert.AreEqual(brandLeft + brand.sizeDelta.x * scale, coreLeft, 0.75f);
            // Visual identity (16 Dec): the brand is its own glass chip and the region chip's face follows it
            // after the 6 pt chip gap. The region button's touch area (44 pt around the 34 pt face) never
            // reaches the brand's words.
            var unit = UiScale.Unit(height, scale);
            var brandChip = Find(shell.transform, UiTopChips.BrandChipName) as RectTransform;
            var face = chip.Find(UiTopChips.FaceName) as RectTransform;
            Assert.IsNotNull(brandChip, width + "x" + height);
            Assert.IsNotNull(face, width + "x" + height);
            var brandChipRight = brandChip.anchoredPosition.x + brandChip.sizeDelta.x;
            Assert.LessOrEqual(core.anchoredPosition.x + core.sizeDelta.x, brandChipRight + 0.75f, width + "x" + height + " the words stay on their chip");
            Assert.GreaterOrEqual(
                UiTopChips.FaceLeft(chip, face.sizeDelta.x) - brandChipRight,
                UiMetrics.TopChipGap * unit - 0.75f,
                width + "x" + height);
            Assert.GreaterOrEqual(
                chip.anchoredPosition.x,
                core.anchoredPosition.x + core.sizeDelta.x - 0.75f,
                width + "x" + height + " the region touch area clears the brand");
            var chipLeft = safe.xMin + (header.anchoredPosition.x + chip.anchoredPosition.x) * scale;
            var chipRight = chipLeft + chip.sizeDelta.x * scale;
            Assert.LessOrEqual(chipRight, safe.xMax + 0.5f);
            Assert.GreaterOrEqual(chipLeft, safe.xMin - 0.5f);
            if (!string.IsNullOrEmpty(expectedChip))
                Assert.AreEqual(expectedChip, Find(chip, "Name").GetComponent<Text>().text);
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name)
                return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var hit = Find(root.GetChild(i), name);
                if (hit != null)
                    return hit;
            }

            return null;
        }

        static string Sha(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(stream);
                var text = new char[hash.Length * 2];
                for (var i = 0; i < hash.Length; i++)
                {
                    var value = hash[i];
                    text[i * 2] = Hex(value >> 4);
                    text[i * 2 + 1] = Hex(value & 15);
                }

                return new string(text);
            }
        }

        static char Hex(int value)
        {
            return (char)(value < 10 ? '0' + value : 'a' + (value - 10));
        }
    }
}
