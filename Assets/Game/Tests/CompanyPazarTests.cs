using System;
using System.Collections;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day 8 Pazar (9 December decision): the old commodity market screen is gone from the client, and the
    /// Company screen's "Marketplace" (Pazar, Marktplatz) button is visible but locked with a "Coming soon"
    /// badge. A tap opens nothing and sends nothing; it shows a short "vehicle trading arrives in March" note
    /// that hides by itself. Hidden in the game until the market comes (v2.3). Checked at 2868×1320, 1920×1080 and 932×430, in English, Turkish and German.
    /// </summary>
    public sealed class CompanyPazarTests
    {
        static readonly Vector2[] Screens = DailyLayoutTests.Screens;
        static readonly Rect[] Safes = DailyLayoutTests.Safes;

        Scene _company;

        /// <summary>The button waits for v2.3 (owner, 27 Dec); its look stays checked with it switched on.</summary>
        [SetUp]
        public void SetUp()
        {
            CompanyShellLayout.Marketplace = true;
        }

        [TearDown]
        public void TearDown()
        {
            CompanyShellLayout.Marketplace = false;
            CompanyShell.LeaderboardNoticeDismissed = false;
            AppNavigation.BlockSceneLoad = false;
            if (_company.IsValid() && _company.isLoaded)
                EditorSceneManager.CloseScene(_company, true);
        }

        [Test]
        public void Copy_IsMarketplacePazarMarktplatzWithComingSoonAndTheMarchNote()
        {
            Day8Keys.AssertShell(new[] { ShellContent.CompanyMarket, ShellContent.CompanySoon, ShellContent.CompanyMarketNote });
            var market = Day8Keys.ShellLine(ShellContent.CompanyMarket);
            Assert.AreEqual("Marketplace", market.English);
            Assert.AreEqual("Pazar", market.Turkish);
            Assert.AreEqual("Marktplatz", market.German);
            var soon = Day8Keys.ShellLine(ShellContent.CompanySoon);
            Assert.AreEqual("Coming soon", soon.English);
            Assert.AreEqual("Yakında", soon.Turkish);
            Assert.AreEqual("Demnächst", soon.German);
            var note = Day8Keys.ShellLine(ShellContent.CompanyMarketNote);
            StringAssert.Contains("March", note.English);
            StringAssert.Contains("Mart", note.Turkish);
            StringAssert.Contains("März", note.German);

            FoundationSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(ShellContent.Table);
            Day8Keys.AssertTable(collection, ShellContent.CompanyMarket, "Marketplace", "Pazar", "Marktplatz");
            Day8Keys.AssertTable(collection, ShellContent.CompanySoon, "Coming soon", "Yakında", "Demnächst");
        }

        [Test]
        public void OldMarketScreen_IsRemovedFromTheClient()
        {
            Assert.IsNull(Type.GetType("LogistiCore.Map.MapMarketView, LogistiCore.Runtime"));
            Assert.IsNull(Type.GetType("LogistiCore.Map.MapMarketStore, LogistiCore.Runtime"));
            Assert.IsNull(Type.GetType("LogistiCore.Map.MapMarketSnapshot, LogistiCore.Runtime"));
            Assert.IsNull(Type.GetType("LogistiCore.EditorTools.MapMarketFixtures, LogistiCore.Editor"));
            Assert.IsNull(typeof(MapManagementPanel).GetProperty("Market"), "no market view on the management panel");
            Assert.IsTrue(MapModuleIds.IsRetired(MapModule.Market));
            Assert.IsFalse(MapModuleIds.IsRetired(MapModule.Warehouses));
            for (var i = 0; i < OpsContent.Keys.Length; i++)
                Assert.IsFalse(OpsContent.Keys[i].StartsWith("ops.market.", StringComparison.Ordinal), OpsContent.Keys[i]);
            Assert.AreEqual(4, MapManagementPanel.VisibleChoiceCount, "fleet, jobs, warehouses, road");
        }

        /// <summary>
        /// One design pattern (owner, 21 Dec): the Marketplace card reads "Marketplace · Coming soon" beside its lock
        /// (the separate "Coming soon" badge is gone), and the drawn label fits in every language; the March note stays a
        /// pill above the tab bar.
        /// </summary>
        [Test]
        public void Geometry_BadgeInTheButtonAndNoteAboveTheTabBarAtEveryResolution()
        {
            string[] market = { "Marketplace", "Pazar", "Marktplatz" };
            string[] soon = { "Coming soon", "Yakında", "Demnächst" };
            var probe = OpenCompany().MarketLabel;
            string[] note =
            {
                Day8Keys.ShellLine(ShellContent.CompanyMarketNote).English,
                Day8Keys.ShellLine(ShellContent.CompanyMarketNote).Turkish,
                Day8Keys.ShellLine(ShellContent.CompanyMarketNote).German
            };
            for (var s = 0; s < Screens.Length; s++)
            {
                var label = Screens[s].x + "x" + Screens[s].y;
                var metrics = CompanyShellLayout.Evaluate(Screens[s].x, Screens[s].y, Safes[s], true);
                CompanyShell.MarketNoteGeometry(Screens[s].x, Screens[s].y, Safes[s], metrics, out var noteRect, out var noteFont);
                var scale = metrics.CanvasScale;
                // The label beside the 20 pt lock (12 + 20 + 8 points before it, 12 after).
                var labelWidth = metrics.MarketButton.width / scale - 52f * metrics.Unit;
                probe.fontSize = metrics.ButtonLabelSize;
                for (var l = 0; l < soon.Length; l++)
                {
                    probe.text = market[l] + " \u00b7 " + soon[l];
                    Assert.LessOrEqual(probe.preferredWidth, labelWidth, label + " " + soon[l]);
                }

                Assert.GreaterOrEqual(metrics.ButtonLabelSize * scale, 12f - 0.5f, label + " label readable");

                var frame = ShellFrameLayout.Frame(Screens[s].x, Screens[s].y, Safes[s]);
                Assert.IsTrue(ShellFrameLayout.Contains(frame, noteRect), label + " note inside the frame");
                Assert.IsTrue(ShellFrameLayout.Contains(Safes[s], noteRect), label + " note inside the safe area");
                Assert.GreaterOrEqual(noteRect.yMin, AppTabBarLayout.Evaluate(Screens[s].x, Screens[s].y, Safes[s]).Top - 0.5f, label + " above the tab bar");
                // Up to two lines of readable type.
                Assert.GreaterOrEqual(noteFont * scale, 12f - 0.5f, label + " note readable");
                Assert.GreaterOrEqual(noteRect.height, noteFont * scale * 2.4f, label + " room for two lines");
                for (var l = 0; l < note.Length; l++)
                    Assert.IsTrue(ShellFrameLayout.LabelFits(note[l], noteFont, (noteRect.width / scale - 24f) * 2f), label + " " + note[l]);
            }
        }

        [UnityTest]
        public IEnumerator Tap_ShowsOnlyTheNoteAndOpensNothing()
        {
            MapSceneSetup.EnsureLocalization();
            FoundationSetup.EnsureLocalization();
            var shell = OpenCompany();
            for (var s = 0; s < Screens.Length; s++)
            {
                shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                // "Marketplace · Coming soon" on the card itself (owner, 21 Dec).
                Assert.IsNotNull(shell.MarketLabel, "the Coming soon label");
                Assert.IsTrue(shell.MarketLabel.transform.IsChildOf(shell.MarketButton.transform));
                Assert.IsTrue(shell.MarketButton.interactable, "visible and tappable (for the note)");
            }

            Assert.IsFalse(shell.MarketNoteVisible);
            AppNavigation.BlockSceneLoad = true;
            var scene = AppNavigation.LastDestination.SceneName;
            shell.ShowMarketNote();
            Assert.IsTrue(shell.MarketNoteVisible);
            Assert.AreEqual(scene, AppNavigation.LastDestination.SceneName, "no scene opens");
            Assert.IsFalse(AppNavigation.TryTakeMapRequest(out _), "no map panel is requested");
            for (var frame = 0; frame < 300 && shell.MarketNoteText.Length == 0; frame++)
            {
                shell.TickNote(0f);
                if (shell.MarketNoteText.Length == 0)
                    yield return null;
            }

            StringAssert.Contains(Expected(Day8Keys.ShellLine(ShellContent.CompanyMarketNote)).Substring(0, 6), shell.MarketNoteText);
            Assert.AreEqual(0, shell.MarketNoteRect.GetComponentsInChildren<Button>(true).Length, "the note has no button");
            Assert.IsFalse(shell.MarketNoteRect.GetComponent<CanvasGroup>().blocksRaycasts, "and does not block taps");
            Assert.IsFalse(shell.MarketNoteRect.IsChildOf(shell.transform.Find("Safe")), "outside the card's layer");

            shell.TickNote(CompanyShell.NoteSeconds - 0.1f);
            Assert.IsTrue(shell.MarketNoteVisible);
            Assert.Less(shell.MarketNoteRect.GetComponent<CanvasGroup>().alpha, 1f, "fading out");
            shell.TickNote(0.2f);
            Assert.IsFalse(shell.MarketNoteVisible, "hides by itself");
            Assert.IsFalse(UiFeatures.RewardedAds);
        }

        static string Expected(ShellContent.Line line)
        {
            var code = LocaleService.CurrentCode;
            return code == LocaleCodes.Turkish ? line.Turkish : code == LocaleCodes.German ? line.German : line.English;
        }

        CompanyShell OpenCompany()
        {
            CompanyShell.LeaderboardNoticeDismissed = false;
            _company = EditorSceneManager.OpenScene(AppNavigation.CompanyScenePath, OpenSceneMode.Additive);
            EditorSceneManager.SetActiveScene(_company);
            CompanyShell shell = null;
            var roots = _company.GetRootGameObjects();
            for (var i = 0; i < roots.Length && shell == null; i++)
                shell = roots[i].GetComponentInChildren<CompanyShell>(true);
            Assert.IsNotNull(shell);
            shell.BuildIfNeeded();
            return shell;
        }
    }
}
