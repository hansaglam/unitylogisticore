using LogistiCore.EditorTools;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The Contracts tab on landscape phones: the Jobs panel opens expanded with the list and the
    /// selected contract side by side, every control is a 44 pt touch target, type is readable, and
    /// the panel stays between the map header and the tab bar.
    /// </summary>
    public sealed class MapJobsLandscapeTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(2868f, 1320f),
            new Vector2(1920f, 1080f),
            new Vector2(932f, 430f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(186f, 60f, 2496f, 1200f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(59f, 21f, 814f, 409f)
        };

        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            MapFleetStore.ClearOverride();
            MapJobsEquipmentSelection.Clear();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            if (_root != null)
                Object.DestroyImmediate(_root);
        }

        [Test]
        public void Layout_DecidesTheSplitInPoints()
        {
            Assert.AreEqual(1f, MapJobsLayout.CanvasPerPoint(44f), 0.0001f);
            Assert.AreEqual(2f, MapJobsLayout.CanvasPerPoint(88f), 0.0001f);
            Assert.AreEqual(1f, MapJobsLayout.CanvasPerPoint(0f), 0.0001f);

            Assert.IsFalse(MapJobsLayout.Split(MapJobsLayout.SplitMinPoints - 1f, 1f));
            Assert.IsTrue(MapJobsLayout.Split(MapJobsLayout.SplitMinPoints, 1f));
            Assert.IsFalse(MapJobsLayout.Split(MapJobsLayout.SplitMinPoints * 2f - 4f, 2f), "same points on a denser canvas");
            Assert.IsTrue(MapJobsLayout.Split(MapJobsLayout.SplitMinPoints * 2f, 2f));

            float[] widths = { 520f, 640f, 800f, 1200f, 1900f };
            for (var i = 0; i < widths.Length; i++)
            {
                var fraction = MapJobsLayout.ListFraction(widths[i], 1f);
                var list = widths[i] * fraction;
                Assert.GreaterOrEqual(fraction, 0.25f, widths[i].ToString());
                Assert.LessOrEqual(fraction, 0.6f, widths[i].ToString());
                Assert.GreaterOrEqual(list, MapJobsLayout.ListMinPoints - 0.5f, widths[i] + " list");
                Assert.GreaterOrEqual(widths[i] - list, MapJobsLayout.DetailMinPoints - 0.5f, widths[i] + " detail");
                Assert.AreEqual(fraction, MapJobsLayout.ListFraction(widths[i] * 3f, 3f), 0.0001f, "points, not pixels");
            }

            var three = 3f * MapJobsLayout.ActionMinPoints + 2f * MapJobsLayout.ActionGap;
            Assert.IsTrue(MapJobsLayout.ActionsInOneRow(three, 1f, 3));
            Assert.IsFalse(MapJobsLayout.ActionsInOneRow(three - 1f, 1f, 3));
            Assert.IsTrue(MapJobsLayout.ActionsInOneRow(10f, 1f, 1));

            Assert.AreEqual(19, MapJobsLayout.Font(15f, 1f, 19), "never smaller than before");
            Assert.AreEqual(34, MapJobsLayout.Font(15f, 2.275f, 14), "15 pt on a 932x430 canvas");
        }

        [Test]
        public void ContractsTab_OpensExpandedWithTheListBesideTheDetail()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var canvas = shell.GetComponentInParent<Canvas>();
                Assert.IsNotNull(canvas);
                var bar = shell.AttachTabBar(canvas.transform as RectTransform);
                Assert.IsNotNull(bar);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                MapJobsStore.Override(MapJobsFixtures.Mixed());

                for (var s = 0; s < Screens.Length; s++)
                {
                    var w = Screens[s].x;
                    var h = Screens[s].y;
                    var safe = Safes[s];
                    var label = w + "x" + h;
                    shell.Apply(w, h, safe);
                    bar.Apply(w, h, safe);

                    bar.TabButton(AppTab.Contracts).onClick.Invoke();
                    Assert.IsTrue(shell.ManagementOpen, label);
                    Assert.AreEqual(MapModule.Jobs, shell.ActiveModule, label);
                    Assert.AreEqual(AppTab.Contracts, bar.Active, label);
                    Assert.IsTrue(shell.Management.Expanded, label + " the Contracts tab uses the whole width");

                    var jobs = shell.Management.Jobs;
                    Assert.AreEqual(6, jobs.ActiveRowCount, label);
                    Assert.IsTrue(jobs.SplitActive, label);
                    Assert.IsTrue(jobs.ListVisible, label);
                    Assert.IsTrue(jobs.DetailVisible, label + " the selected contract opens beside the list");
                    Assert.IsTrue(jobs.ListBesideDetail, label);
                    Assert.AreEqual("offer_izmir_istanbul", jobs.SelectedId, label);

                    AssertBetweenTheBars(shell, w, h, safe, label);
                    AssertTouchTargets(shell, w, h, label);
                    AssertReadable(jobs, w, h, label);
                    Assert.IsFalse(jobs.RowTitleOverlapsMeta(0), label);
                    Assert.IsFalse(jobs.DetailBlocksOverlap(), label);
                    Assert.IsFalse(jobs.ActionsOverlap(), label);
                    Assert.IsTrue(jobs.OriginActive, label);
                    Assert.IsTrue(jobs.DestinationActive, label);
                    Assert.IsTrue(jobs.ActionsOneRow, label + " the route actions share one row");

                    // Closing keeps the detail closed; a row opens it again beside the list.
                    jobs.CloseDetail();
                    Assert.IsFalse(jobs.DetailVisible, label);
                    Assert.IsTrue(jobs.ListVisible, label);
                    jobs.Refresh();
                    Assert.IsFalse(jobs.DetailVisible, label);
                    jobs.SetCategory(MapJobCategory.Active);
                    Assert.AreEqual("active_ankara_bursa", jobs.SelectedId, label);
                    Assert.IsTrue(jobs.DetailVisible, label + " a new category opens its selection");
                    jobs.Select("active_ankara_bursa");
                    Assert.IsTrue(jobs.ListBesideDetail, label);
                    Assert.IsFalse(jobs.DetailBlocksOverlap(), label);
                    jobs.SetCategory(MapJobCategory.Available);

                    // Fleet opens wide too; the other tabs keep the compact panel.
                    bar.TabButton(AppTab.Fleet).onClick.Invoke();
                    Assert.AreEqual(MapModule.Fleet, shell.ActiveModule, label);
                    Assert.IsTrue(shell.Management.Expanded, label);
                    bar.TabButton(AppTab.Facility).onClick.Invoke();
                    Assert.AreEqual(MapModule.Warehouses, shell.ActiveModule, label);
                    Assert.IsFalse(shell.Management.Expanded, label);
                    shell.CloseContext();
                    Assert.IsFalse(shell.ManagementOpen, label);
                }
            }
            finally
            {
                MapJobsStore.ClearOverride();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void NarrowPanel_StillStacksTheDetailWithABackButton()
        {
            var view = Attach(480f, 320f);
            MapJobsStore.Override(MapJobsFixtures.Mixed());
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            Assert.IsFalse(view.SplitActive);
            Assert.IsTrue(view.ListVisible);
            Assert.IsFalse(view.DetailVisible, "no automatic detail without room beside the list");

            view.Select("offer_izmir_istanbul");
            Assert.IsTrue(view.DetailVisible);
            Assert.IsFalse(view.ListVisible);
            view.ShowList();
            Assert.IsTrue(view.ListVisible);
            Assert.IsFalse(view.DetailVisible);
        }

        [Test]
        public void WidePanel_OpensTheSelectionAndCompactPanelKeepsItsList()
        {
            var view = Attach(1280f, 720f);
            MapJobsStore.Override(MapJobsFixtures.Mixed());
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            Assert.IsTrue(view.SplitActive);
            Assert.IsTrue(view.DetailVisible);
            Assert.IsTrue(view.ListBesideDetail);
            Assert.AreEqual(MapJobsLayout.ListShare, view.ListFractionShown, 0.0001f);

            // Compact (the rail's narrow panel) is unchanged: list only, the route in the status line.
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, false);
            Assert.IsFalse(view.SplitActive);
            Assert.IsFalse(view.DetailVisible);
            Assert.IsTrue(view.ListVisible);
        }

        [Test]
        public void EquipmentSelectAndDetailClose_AreFullTouchTargets()
        {
            var view = Attach(1280f, 720f);
            MapFleetStore.Override(MapFleetSnapshot.Fixture(
                MapFleetStatus.Ready,
                new[]
                {
                    MapFleetFixtures.Truck("starter_truck", "do-not-show", true, false, MapFleetAssetStatus.Operational),
                    MapFleetFixtures.Driver("starter_driver", "do-not-show", true, false)
                }));
            var item = MapJobsFixtures.AcceptedDriverTruck();
            MapJobsStore.Override(MapJobsSnapshot.Fixture(MapJobsStatus.Ready, new[] { item }, item.ContractId, MapJobCategory.Active));
            const float touch = 44f;
            view.Place(8f, 40f, 14f, 16f, touch, 1f, true);
            view.SetCategory(MapJobCategory.Active);
            view.Select(item.ContractId);
            Assert.IsTrue(view.DetailVisible);
            Assert.IsTrue(view.EquipmentVisible);
            Assert.Greater(view.EquipmentRowCount, 0);
            for (var i = 0; i < view.EquipmentRowCount; i++)
            {
                var hit = view.EquipmentSelectHitPixels(i);
                Assert.GreaterOrEqual(hit.height, touch - 0.5f, "select " + i);
                Assert.GreaterOrEqual(hit.width, touch - 0.5f, "select " + i);
            }

            var close = view.DetailCloseHitPixels();
            Assert.GreaterOrEqual(close.height, touch - 0.5f);
            Assert.GreaterOrEqual(close.width, touch - 0.5f);
            Assert.IsFalse(view.DetailBlocksOverlap());
            Assert.IsFalse(view.ActionsOverlap());
        }

        MapJobsView Attach(float width, float height)
        {
            _root = new GameObject("JobsLandscapeRoot", typeof(RectTransform), typeof(Canvas));
            var root = (RectTransform)_root.transform;
            root.sizeDelta = new Vector2(width, height);
            return MapJobsView.Attach(root);
        }

        static void AssertBetweenTheBars(MapCommandShell shell, float w, float h, Rect safe, string label)
        {
            var frame = shell.Management.PlacedScreenFrame;
            var tabTop = AppTabBarLayout.Evaluate(w, h, safe).Top;
            Assert.Greater(frame.width, 1f, label);
            Assert.GreaterOrEqual(frame.yMin, tabTop - 0.5f, label + " under the tab bar " + frame);
            Assert.LessOrEqual(frame.yMax, shell.HeaderRect.yMin + 0.5f, label + " under the top bar " + frame);
            Assert.GreaterOrEqual(frame.xMin, safe.xMin - 0.5f, label + " left safe " + frame);
            Assert.LessOrEqual(frame.xMax, safe.xMax + 0.5f, label + " right safe " + frame);
        }

        static void AssertTouchTargets(MapCommandShell shell, float w, float h, string label)
        {
            var need = MapCommandLayout.TouchPixels(w, h) - 0.5f;
            var jobs = shell.Management.Jobs;
            AssertTouch(jobs.RowHitPixels(0), need, label + " row");
            AssertTouch(jobs.CategoryHitPixels(0), need, label + " category");
            AssertTouch(jobs.DetailCloseHitPixels(), need, label + " detail close");
            AssertTouch(jobs.OriginHitPixels(), need, label + " origin");
            AssertTouch(jobs.DestinationHitPixels(), need, label + " destination");
            AssertTouch(shell.Management.CloseHitPixels(), need, label + " panel close");
            AssertTouch(shell.Management.ExpandHitPixels(), need, label + " panel expand");
            AssertTouch(shell.Management.ChipHitPixels(), need, label + " module chip");
        }

        static void AssertTouch(Rect hit, float need, string label)
        {
            Assert.GreaterOrEqual(hit.height, need, label + " " + hit);
            Assert.GreaterOrEqual(hit.width, need, label + " " + hit);
        }

        static void AssertReadable(MapJobsView jobs, float w, float h, string label)
        {
            var scale = MapHudLayout.CanvasScale(w, h);
            var point = MapCommandLayout.PointScale(w, h);
            var texts = jobs.GetComponentsInChildren<Text>(false);
            var checkedAny = false;
            for (var i = 0; i < texts.Length; i++)
            {
                if (!texts[i].enabled || string.IsNullOrEmpty(texts[i].text))
                    continue;

                checkedAny = true;
                var points = texts[i].fontSize * scale / point;
                Assert.GreaterOrEqual(points, MapJobsLayout.MinReadablePoints * 0.95f, label + " " + texts[i].name + " " + points + " pt");
            }

            Assert.IsTrue(checkedAny, label);
        }
    }
}
