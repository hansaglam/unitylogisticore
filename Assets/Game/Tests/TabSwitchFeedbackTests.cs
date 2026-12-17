using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Tab switch speed, step 1 (17 Dec): a tab that loads another screen answers in the frame it is tapped.
    /// The tapped tab is lit and a light, wordless veil covers the screen being left; the switch itself is asked
    /// for on the next frame, once. Tabs that stay on the screen show no veil.
    /// Frames are passed in by hand here; the real frames are checked in TabSwitchPlayModeTests.
    /// </summary>
    public sealed class TabSwitchFeedbackTests
    {
        GameObject _root;
        AppTabBar _bar;

        [SetUp]
        public void SetUp()
        {
            AppNavigation.BlockSceneLoad = true;
            AppNavigation.SceneAvailableOverride = _ => true;
            _root = new GameObject("TabSwitchRoot", typeof(RectTransform), typeof(Canvas));
            _bar = AppTabBar.Attach((RectTransform)_root.transform);
            _bar.SetActive(AppTab.WorldMap);
            _bar.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            _bar = null;
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.SetLoadingForTests(false);
        }

        [Test]
        public void LeavingForAnotherScreen_LightsTheTappedTabAtOnce()
        {
            Assert.IsTrue(_bar.Cell(AppTab.WorldMap).enabled, "the screen's own tab is lit before the tap");

            _bar.BeginLeave(AppTab.Facility, 10);

            Assert.AreEqual(AppTab.Facility, _bar.Active);
            Assert.AreEqual(AppTab.Facility, _bar.Leaving);
            Assert.IsTrue(_bar.Cell(AppTab.Facility).enabled, "the tapped tab is lit in the tapped frame");
            Assert.IsFalse(_bar.Cell(AppTab.WorldMap).enabled, "the old tab is no longer lit");
            Assert.AreEqual(MapHudPalette.Cyan, _bar.Icon(AppTab.Facility).color);
        }

        [Test]
        public void LeavingForAnotherScreen_VeilsTheWholeScreenUnderTheBar_WithoutWords()
        {
            Assert.IsNull(_bar.Veil, "no veil exists before the first switch");

            _bar.BeginLeave(AppTab.Facility, 10);

            Assert.IsTrue(_bar.VeilShown);
            var veil = _bar.Veil;
            Assert.AreEqual(AppTabBar.VeilName, veil.name);
            Assert.AreSame(_bar.transform.parent, veil.transform.parent, "the veil covers the screen the bar is on");
            Assert.AreEqual(_bar.transform.GetSiblingIndex() - 1, veil.transform.GetSiblingIndex(), "right under the bar, so the lit tab stays clear");
            Assert.AreEqual(Vector2.zero, veil.rectTransform.anchorMin);
            Assert.AreEqual(Vector2.one, veil.rectTransform.anchorMax);
            Assert.AreEqual(Vector2.zero, veil.rectTransform.offsetMin);
            Assert.AreEqual(Vector2.zero, veil.rectTransform.offsetMax);
            Assert.IsTrue(veil.raycastTarget, "nothing on the screen being left can be tapped");
            Assert.AreEqual(MapHudPalette.Veil, veil.color);
            Assert.AreEqual(0, veil.GetComponentsInChildren<Text>(true).Length, "the veil has no text");
            Assert.AreEqual(0, veil.transform.childCount, "and nothing else on it");

            // A re-layout while leaving keeps the bar above the veil.
            _bar.Apply(932f, 430f, new Rect(0f, 0f, 932f, 430f));
            Assert.Less(veil.transform.GetSiblingIndex(), _bar.transform.GetSiblingIndex());
        }

        [Test]
        public void TheSwitch_IsAskedForOnTheFrameAfterTheTap_AndOnlyOnce()
        {
            AppNavigation.ShowTab(AppTab.Facility);
            Assert.AreEqual(AppTab.Facility, AppNavigation.LastTab);

            _bar.BeginLeave(AppTab.Company, 10);
            _bar.StepLeave(10);
            Assert.AreEqual(AppTab.Facility, AppNavigation.LastTab, "nothing is asked for in the tapped frame");

            _bar.StepLeave(11);
            Assert.AreEqual(AppTab.Company, AppNavigation.LastTab, "the switch is asked for on the next frame");
            Assert.AreEqual(AppNavigation.CompanySceneName, AppNavigation.LastDestination.SceneName);

            // Something else navigates meanwhile; the bar must not ask for its own switch again.
            AppNavigation.ShowTab(AppTab.Facility);
            _bar.StepLeave(12);
            Assert.AreEqual(AppTab.Facility, AppNavigation.LastTab, "the switch is not asked for a second time");
            Assert.AreEqual(AppTab.Company, _bar.Leaving, "one frame is left for the loaded screen to replace the bar");
            Assert.IsTrue(_bar.VeilShown);
        }

        [Test]
        public void WhenNoScreenWasLoaded_TheVeilGoesAndTheOwnTabIsLitAgain()
        {
            _bar.BeginLeave(AppTab.Company, 10);
            _bar.StepLeave(11);
            _bar.StepLeave(12);
            _bar.StepLeave(13);

            Assert.AreEqual(AppTab.None, _bar.Leaving);
            Assert.IsFalse(_bar.VeilShown, "the screen is not left covered");
            Assert.AreEqual(AppTab.WorldMap, _bar.Active);
            Assert.IsTrue(_bar.Cell(AppTab.WorldMap).enabled);
            Assert.IsFalse(_bar.Cell(AppTab.Company).enabled);
        }

        /// <summary>
        /// Tab switch speed, steps 3 and 4: the screen loads next to the map over several frames. The veil stays
        /// for all of them, and no other screen is asked for meanwhile.
        /// </summary>
        [Test]
        public void WhileTheScreenLoads_TheVeilStays_AndNoOtherScreenIsAskedFor()
        {
            _bar.BeginLeave(AppTab.Company, 10);
            _bar.StepLeave(11);
            Assert.AreEqual(AppTab.Company, AppNavigation.LastTab, "the switch was asked for");

            AppNavigation.SetLoadingForTests(true);
            for (var frame = 12; frame < 80; frame++)
            {
                _bar.StepLeave(frame);
                Assert.AreEqual(AppTab.Company, _bar.Leaving, "frame " + frame);
                Assert.IsTrue(_bar.VeilShown, "the veil stays until the screen is there (frame " + frame + ")");
                Assert.IsTrue(_bar.Cell(AppTab.Company).enabled, "frame " + frame);
            }

            AppNavigation.ShowTab(AppTab.Facility);
            AppNavigation.ShowMap();
            AppNavigation.ShowCompany();
            Assert.AreEqual(AppTab.Company, AppNavigation.LastTab, "a screen on its way is not replaced by another request");

            // Nothing arrived after all (not in the build): the screen is not left covered.
            AppNavigation.SetLoadingForTests(false);
            _bar.StepLeave(80);
            Assert.AreEqual(AppTab.None, _bar.Leaving);
            Assert.IsFalse(_bar.VeilShown);
            Assert.AreEqual(AppTab.WorldMap, _bar.Active);
        }

        /// <summary>
        /// Routes never scan for unused assets (that scan was most of the old switch time); the scan runs when
        /// the device reports low memory, and once behind a map that is back on screen.
        /// </summary>
        [Test]
        public void LowMemory_AsksForTheUnusedAssetScan_AndRoutesDoNot()
        {
            var before = AppNavigation.LowMemoryCleanups;
            var returns = AppNavigation.ReturnCleanups;

            AppNavigation.ShowTab(AppTab.Facility);
            AppNavigation.ShowTab(AppTab.WorldMap);
            AppNavigation.ShowTab(AppTab.Company);
            AppNavigation.ShowMap();
            Assert.AreEqual(before, AppNavigation.LowMemoryCleanups, "a route asks for no scan");
            Assert.AreEqual(returns, AppNavigation.ReturnCleanups, "a route asks for no scan");

            AppNavigation.HandleLowMemory();
            Assert.AreEqual(before + 1, AppNavigation.LowMemoryCleanups, "low memory asks for one");
        }

        /// <summary>
        /// What an unloaded screen leaves behind is freed by one scan behind the map: in a frame after the map
        /// came back, never while a screen is on its way, and once. A route does not wait for it; the scan stays
        /// owed instead.
        /// </summary>
        [Test]
        public void ScanOwedAfterAScreen_RunsOnceBehindTheMap_InALaterFrame_AndNotWhileAScreenLoads()
        {
            var before = AppNavigation.ReturnCleanups;
            Assert.IsFalse(AppNavigation.CleanUpBehindMap(9), "nothing was unloaded, nothing is scanned");

            // A screen was unloaded and the map came back in frame 10.
            AppNavigation.OweCleanupForTests(10);
            Assert.IsFalse(AppNavigation.CleanUpBehindMap(10), "not in the frame the map came back");

            AppNavigation.SetLoadingForTests(true);
            for (var frame = 11; frame < 40; frame++)
                Assert.IsFalse(AppNavigation.CleanUpBehindMap(frame), "not while a screen is on its way (frame " + frame + ")");
            Assert.AreEqual(before, AppNavigation.ReturnCleanups);
            Assert.IsTrue(AppNavigation.CleanupOwed, "the scan is still owed");

            AppNavigation.SetLoadingForTests(false);
            Assert.IsTrue(AppNavigation.CleanUpBehindMap(40));
            Assert.AreEqual(before + 1, AppNavigation.ReturnCleanups);
            Assert.IsFalse(AppNavigation.CleanupOwed);
            Assert.IsFalse(AppNavigation.CleanUpBehindMap(41), "once per unloaded screen");
            Assert.AreEqual(before + 1, AppNavigation.ReturnCleanups);
        }

        [Test]
        public void ATapWhileLeaving_IsDropped()
        {
            AppNavigation.ShowTab(AppTab.Facility);
            _bar.BeginLeave(AppTab.Facility, 10);

            _bar.Select(AppTab.Company);

            Assert.AreEqual(AppTab.Facility, _bar.Leaving, "the first tap stands");
            Assert.AreEqual(AppTab.Facility, AppNavigation.LastTab, "the second tap asked for nothing");
        }

        [Test]
        public void OutsidePlay_ATabSwitchesAtOnceWithoutAVeil()
        {
            _bar.Select(AppTab.Company);

            Assert.AreEqual(AppTab.Company, AppNavigation.LastTab);
            Assert.AreEqual(AppTab.None, _bar.Leaving);
            Assert.IsNull(_bar.Veil);
        }

        [Test]
        public void Veil_IsTheScreenGroundAtTheGuideStrength_AndLighterThanAPanel()
        {
            Assert.AreEqual(0.45f, MapHudPalette.VeilAlpha);
            var ground = MapHudPalette.Ground;
            Assert.AreEqual(ground.r, MapHudPalette.Veil.r, 0.0001f);
            Assert.AreEqual(ground.g, MapHudPalette.Veil.g, 0.0001f);
            Assert.AreEqual(ground.b, MapHudPalette.Veil.b, 0.0001f);
            Assert.AreEqual(
                MapHudPalette.LinearAlpha(ground, MapHudPalette.VeilAlpha, MapHudPalette.MapTone),
                MapHudPalette.Veil.a,
                0.0001f,
                "the veil looks 45 % over the map in linear colour space");
            Assert.Less(MapHudPalette.Veil.a, MapHudPalette.Glass.a, "the screen under the veil still reads; a panel hides more");
        }
    }
}
