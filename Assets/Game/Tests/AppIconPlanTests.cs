using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LogistiCore.EditorTools;
using NUnit.Framework;
using UnityEditor.Build;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The app icon concepts copied by tools/copy-app-icons.py and the slot plan of the Apply App Icon menu. Pure:
    /// files are read from disk, Player Settings are not touched.
    /// </summary>
    public sealed class AppIconPlanTests
    {
        [Test]
        public void Concepts_MatchTheCopyScriptAndExistWithMetas()
        {
            var script = File.ReadAllText("tools/copy-app-icons.py");
            var listed = Regex.Matches(script, "\\(\"([A-CL])\", \"concept-[a-z-]+\", \"([A-Za-z-]+)\"\\)")
                .Cast<Match>().Select(m => m.Groups[1].Value + "/" + m.Groups[2].Value).ToArray();
            CollectionAssert.AreEqual(AppIconPlan.Concepts.Select(c => c.Letter + "/" + c.Folder), listed);

            foreach (var concept in AppIconPlan.Concepts)
            {
                foreach (var path in concept.RequiredAssets)
                {
                    Assert.IsTrue(File.Exists(path), path);
                    var meta = File.ReadAllText(path + ".meta");
                    StringAssert.Contains("textureType: 0", meta, path);
                    StringAssert.Contains("enableMipMap: 0", meta, path);
                    StringAssert.Contains("textureCompression: 0", meta, path);
                    StringAssert.Contains("nPOTScale: 0", meta, path);
                }

                Assert.IsTrue(File.Exists(AppIconPlan.Root + concept.Folder + ".meta"), concept.Folder);
            }
        }

        [Test]
        public void OnlyTheChosenIconAndTheFavouriteHaveAdaptiveLayers()
        {
            CollectionAssert.AreEqual(new[] { true, true, false, false }, AppIconPlan.Concepts.Select(c => c.HasAdaptiveLayers));
            foreach (var concept in AppIconPlan.Concepts.Where(c => !c.HasAdaptiveLayers))
            {
                Assert.IsFalse(File.Exists(concept.AdaptiveForeground), concept.AdaptiveForeground);
            }
        }

        [Test]
        public void IconSizes_AreTheStoreSizesAndTheAppStoreIconHasNoAlpha()
        {
            foreach (var concept in AppIconPlan.Concepts)
            {
                AssertPng(concept.IosMarketing, 1024, false);
                AssertPng(concept.AndroidLegacy, 512, true);
                if (concept.HasAdaptiveLayers)
                {
                    AssertPng(concept.AdaptiveBackground, 432, true);
                    AssertPng(concept.AdaptiveForeground, 432, true);
                    AssertPng(concept.AdaptiveMonochrome, 432, true);
                }
            }
        }

        [Test]
        public void Ios_EveryKindTakesThe1024Icon()
        {
            var a = AppIconPlan.Find("A");
            foreach (var kind in new[] { "Application", "Settings", "Notifications", "Spotlight", "Marketing" })
            {
                Assert.IsTrue(AppIconPlan.Handles(false, kind), kind);
                Assert.AreEqual(a.IosMarketing, AppIconPlan.TextureFor(a, false, kind, null), kind);
            }
        }

        [Test]
        public void Android_LegacyRoundAndAdaptiveLayers()
        {
            var a = AppIconPlan.Find("A");
            var b = AppIconPlan.Find("B");
            Assert.AreEqual(a.AndroidLegacy, AppIconPlan.TextureFor(a, true, "Legacy", null));
            Assert.AreEqual(b.AndroidLegacy, AppIconPlan.TextureFor(b, true, "Round", null));
            Assert.AreEqual(a.AdaptiveBackground, AppIconPlan.TextureFor(a, true, "Adaptive", "Background"));
            Assert.AreEqual(a.AdaptiveForeground, AppIconPlan.TextureFor(a, true, "Adaptive", "Foreground"));
            Assert.AreEqual(a.AdaptiveMonochrome, AppIconPlan.TextureFor(a, true, "Adaptive", "Monochrome"));
            Assert.IsNull(AppIconPlan.TextureFor(b, true, "Adaptive", "Foreground"), "B has no adaptive layers: cleared");
            Assert.IsFalse(AppIconPlan.Handles(true, "Splash"));
            Assert.IsNull(AppIconPlan.Find("D"));
        }

        [Test]
        public void Android_KindNamesCarryAnApiLevel()
        {
            var icon = AppIconPlan.Find("L");
            Assert.IsTrue(AppIconPlan.Handles(true, "Adaptive (API 26)"));
            Assert.AreEqual("Foreground", AppIconPlan.LayerLabel("Adaptive (API 26)", null, 1));
            Assert.AreEqual(icon.AdaptiveForeground, AppIconPlan.TextureFor(icon, true, "Adaptive (API 26)", "Foreground"));
            Assert.AreEqual(icon.AndroidLegacy, AppIconPlan.TextureFor(icon, true, "Round (API 25)", null));
        }

        [Test]
        public void Android_TheMenuWritesEveryKindTheEditorHas()
        {
            var kinds = AppIconSlots.Kinds(NamedBuildTarget.Android).Select(k => k.ToString()).ToArray();
            Assume.That(kinds, Is.Not.Empty, "Android build support is not installed");
            foreach (var kind in kinds)
            {
                Assert.IsTrue(AppIconPlan.Handles(true, kind), kind);
            }

            Assert.IsNotNull(AppIconSlots.Find(NamedBuildTarget.Android, AppIconSlots.AndroidAdaptive));
            Assert.IsNotNull(AppIconSlots.Find(NamedBuildTarget.Android, AppIconSlots.AndroidRound));
        }

        /// <summary>
        /// The painted L road is the game's icon for good: every iPhone and Android slot of Player Settings holds it.
        /// The slots are read from the file, so the test does not depend on the installed build modules.
        /// </summary>
        [Test]
        public void PlayerSettings_EveryIconSlotHoldsTheLRoad()
        {
            var icon = AppIconPlan.Find("L");
            Assert.AreSame(AppIconPlan.Concepts[0], icon);
            var settings = File.ReadAllText("ProjectSettings/ProjectSettings.asset").Replace("\r\n", "\n");
            var start = settings.IndexOf("m_BuildTargetPlatformIcons:", System.StringComparison.Ordinal);
            var end = settings.IndexOf("m_BuildTargetBatching:", System.StringComparison.Ordinal);
            var block = settings.Substring(start, end - start);
            StringAssert.Contains("m_BuildTarget: iPhone", block);
            StringAssert.Contains("m_BuildTarget: Android", block);
            StringAssert.DoesNotContain("m_Textures: []", block, "an empty icon slot");

            var allowed = icon.RequiredAssets.Select(Guid).ToArray();
            var used = Regex.Matches(block, "guid: ([0-9a-f]{32})").Cast<Match>().Select(m => m.Groups[1].Value)
                .Distinct().ToArray();
            CollectionAssert.IsSubsetOf(used, allowed);
            foreach (var path in new[] { icon.IosMarketing, icon.AndroidLegacy, icon.AdaptiveBackground, icon.AdaptiveForeground })
            {
                CollectionAssert.Contains(used, Guid(path), path);
            }
        }

        static string Guid(string path)
        {
            return Regex.Match(File.ReadAllText(path + ".meta"), "guid: ([0-9a-f]{32})").Groups[1].Value;
        }

        [Test]
        public void LayerLabel_UsesUnityLabelsOrTheAdaptiveDefault()
        {
            Assert.AreEqual("Foreground", AppIconPlan.LayerLabel("Adaptive", null, 1));
            Assert.AreEqual("Background", AppIconPlan.LayerLabel("Adaptive", null, 0));
            Assert.IsNull(AppIconPlan.LayerLabel("Adaptive", null, 2));
            Assert.AreEqual("Monochrome",
                AppIconPlan.LayerLabel("Adaptive", new[] { "Background", "Foreground", "Monochrome" }, 2));
            Assert.IsNull(AppIconPlan.LayerLabel("Legacy", null, 0));
        }

        static void AssertPng(string path, int size, bool alphaAllowed)
        {
            var data = File.ReadAllBytes(path);
            Assert.AreEqual(0x89, data[0], path);
            var width = (data[16] << 24) | (data[17] << 16) | (data[18] << 8) | data[19];
            var height = (data[20] << 24) | (data[21] << 16) | (data[22] << 8) | data[23];
            Assert.AreEqual(size, width, path);
            Assert.AreEqual(size, height, path);
            if (!alphaAllowed)
            {
                Assert.IsFalse(data[25] == 4 || data[25] == 6, path + " has an alpha channel");
            }
        }
    }
}
