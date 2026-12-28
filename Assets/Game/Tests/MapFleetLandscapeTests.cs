using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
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
    /// The Fleet tab on landscape phones: the fleet panel opens expanded with the vehicle list and the
    /// selected vehicle side by side, every control is a 44 pt touch target, type is readable, and
    /// the panel stays between the map header and the tab bar.
    /// </summary>
    public sealed class MapFleetLandscapeTests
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

        /// <summary>
        /// These checks are about the "no session" screens: the backend is held Unconfigured/offline for each test,
        /// whatever this editor's LocalClientEnvironment or emulator sign-in is, and restored afterwards.
        /// </summary>
        [SetUp]
        public void HoldNoSession()
        {
            ClientJobsRuntime.HoldNoSessionForTests();
        }

        [TearDown]
        public void ReleaseNoSession()
        {
            ClientJobsRuntime.ReleaseNoSessionForTests();
        }

        [TearDown]
        public void TearDown()
        {
            MapFleetStore.ClearOverride();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            if (_root != null)
                Object.DestroyImmediate(_root);
        }

        [Test]
        public void FleetTab_OpensExpandedWithTheListBesideTheDetail()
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
                MapFleetStore.Override(MapFleetFixtures.ReadyThree());

                for (var s = 0; s < Screens.Length; s++)
                {
                    var w = Screens[s].x;
                    var h = Screens[s].y;
                    var safe = Safes[s];
                    var label = w + "x" + h;
                    shell.Apply(w, h, safe);
                    bar.Apply(w, h, safe);

                    bar.TabButton(AppTab.Fleet).onClick.Invoke();
                    Assert.IsTrue(shell.ManagementOpen, label);
                    Assert.AreEqual(MapModule.Fleet, shell.ActiveModule, label);
                    Assert.AreEqual(AppTab.Fleet, bar.Active, label);
                    Assert.IsTrue(shell.Management.Expanded, label + " the Fleet tab uses the whole width");

                    var fleet = shell.Management.Fleet;
                    Assert.AreEqual(3, fleet.ActiveRowCount, label);
                    Assert.AreEqual("starter_truck", fleet.SelectedId, label);
                    Assert.IsTrue(fleet.SplitActive, label);
                    Assert.IsTrue(fleet.ListVisible, label);
                    Assert.IsTrue(fleet.DetailVisible, label + " the selected vehicle opens beside the list");
                    Assert.IsTrue(fleet.ListBesideDetail, label);
                    Assert.IsFalse(fleet.BackVisible, label + " no back button side by side");
                    Assert.IsTrue(fleet.FocusActive, label + " the starter truck has a known city");

                    AssertBetweenTheBars(shell, w, h, safe, label);
                    var need = MapCommandLayout.TouchPixels(w, h) - 0.5f;
                    for (var i = 0; i < fleet.ActiveRowCount; i++)
                    {
                        AssertTouch(fleet.RowHitPixels(i), need, label + " row " + i);
                        Assert.IsFalse(fleet.RowTitleOverlapsMeta(i), label + " row " + i);
                    }

                    AssertTouch(fleet.FocusHitPixels(), need, label + " focus");
                    AssertTouch(shell.Management.CloseHitPixels(), need, label + " panel close");
                    AssertTouch(shell.Management.ExpandHitPixels(), need, label + " panel expand");
                    AssertTouch(shell.Management.ChipHitPixels(), need, label + " module chip");
                    AssertReadable(fleet, w, h, label);
                    Assert.IsFalse(fleet.DetailTextUnderFocus(), label);

                    // Another row opens beside the list; the list stays.
                    fleet.Select("busy_truck");
                    Assert.AreEqual("busy_truck", fleet.SelectedId, label);
                    Assert.IsTrue(fleet.ListBesideDetail, label);
                    Assert.IsFalse(fleet.BackVisible, label);
                    fleet.Select("starter_truck");

                    // The other tabs keep the compact panel.
                    bar.TabButton(AppTab.Facility).onClick.Invoke();
                    Assert.AreEqual(MapModule.Warehouses, shell.ActiveModule, label);
                    Assert.IsFalse(shell.Management.Expanded, label);
                    bar.TabButton(AppTab.Fleet).onClick.Invoke();
                    Assert.IsTrue(shell.Management.Expanded, label + " Fleet opens wide again");
                    shell.CloseContext();
                    Assert.IsFalse(shell.ManagementOpen, label);
                }
            }
            finally
            {
                MapFleetStore.ClearOverride();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void NarrowPanel_StacksTheDetailWithABackButton()
        {
            var view = Attach(480f, 320f);
            MapFleetStore.Override(MapFleetFixtures.ReadyThree());
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            Assert.IsFalse(view.SplitActive);
            Assert.IsTrue(view.ListVisible);
            Assert.IsFalse(view.DetailVisible, "no detail without room beside the list until a row is picked");

            view.Select("busy_truck");
            Assert.IsTrue(view.DetailVisible);
            Assert.IsFalse(view.ListVisible);
            Assert.IsTrue(view.BackVisible);
            var back = view.BackHitPixels();
            Assert.GreaterOrEqual(back.height, 43.5f);
            Assert.GreaterOrEqual(back.width, 43.5f);

            view.ShowList();
            Assert.IsTrue(view.ListVisible);
            Assert.IsFalse(view.DetailVisible);
            Assert.IsFalse(view.BackVisible);
        }

        [Test]
        public void WidePanel_SplitsInPointsAndCompactPanelKeepsItsList()
        {
            var view = Attach(1280f, 720f);
            MapFleetStore.Override(MapFleetFixtures.ReadyThree());
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            Assert.IsTrue(view.SplitActive);
            Assert.IsTrue(view.DetailVisible);
            Assert.IsTrue(view.ListBesideDetail);
            Assert.AreEqual(MapJobsLayout.ListShare, view.ListFractionShown, 0.0001f);

            // The same canvas width on a 3x denser canvas is only ~420 pt: stacked, not split.
            view.Place(8f, 40f, 14f, 16f, 132f, 1f, true);
            Assert.IsFalse(view.SplitActive);

            // Compact (the rail's narrow panel) is unchanged: list only.
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, false);
            Assert.IsFalse(view.SplitActive);
            Assert.IsFalse(view.DetailVisible);
            Assert.IsTrue(view.ListVisible);
        }

        [Test]
        public void ShortDetail_ScrollsAboveTheFocusButton()
        {
            var view = Attach(1280f, 200f);
            MapFleetStore.Override(MapFleetFixtures.ReadyThree());
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            Assert.IsTrue(view.DetailVisible);
            Assert.IsTrue(view.FocusActive);
            Assert.IsTrue(view.DetailScrollEnabled, "the facts scroll when they do not fit");
            Assert.IsFalse(view.DetailTextUnderFocus());
            var focus = view.FocusHitPixels();
            Assert.GreaterOrEqual(focus.height, 43.5f);

            _root.GetComponent<RectTransform>().sizeDelta = new Vector2(1280f, 900f);
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            Assert.IsFalse(view.DetailScrollEnabled, "no scrolling when everything fits");
        }

        /// <summary>
        /// 28 Dec: a company without a trailer has no Trailers tab, whatever asked for it, and no "No trailer" line under its
        /// truck; both are back with the first trailer. The tab row is as wide either way.
        /// </summary>
        [Test]
        public void Trailers_HaveTheirTabOnlyWhenThereIsOne()
        {
            MapSceneSetup.EnsureLocalization();
            var demo = MapFleetDemo.Fleet().Assets;
            var without = System.Array.FindAll(demo, x => x.Kind != MapFleetKind.Trailer);
            Assert.AreEqual(demo.Length - 1, without.Length, "the demo has one trailer");
            var view = Attach(1280f, 720f);
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);

            MapFleetStore.Override(MapFleetSnapshot.Fixture(MapFleetStatus.Ready, without, ""));
            view.SetTab(MapFleetView.Tab.Trailers);
            Assert.AreEqual(4, view.ActiveRowCount, "the trucks show instead");
            Assert.AreEqual(MapFleetView.Tab.Trucks, view.CurrentTab);
            Assert.IsNull(Part(view, "FleetTabTrailers"));
            Assert.IsNotNull(Part(view, "FleetTabDrivers"));
            Assert.IsFalse(HasFact(view, OpsContent.FleetLabelTrailer), "no 'No trailer' line");
            Assert.IsTrue(HasFact(view, OpsContent.FleetLabelDriver));
            var width = Part(view, "FleetTabs").rect.width;
            Assert.Less(width, 1280f * 0.6f, "over the list, not over the whole panel");

            // Nobody drives either: the empty tab says so and the tab row stays where it was.
            MapFleetStore.Override(MapFleetSnapshot.Fixture(MapFleetStatus.Ready, System.Array.FindAll(without, x => x.Kind == MapFleetKind.Truck), ""));
            view.SetTab(MapFleetView.Tab.Drivers);
            Assert.AreEqual(0, view.ActiveRowCount);
            Assert.AreEqual(width, Part(view, "FleetTabs").rect.width, 0.5f, "an empty tab does not stretch the row");

            MapFleetStore.Override(MapFleetSnapshot.Fixture(MapFleetStatus.Ready, demo, ""));
            view.SetTab(MapFleetView.Tab.Trailers);
            Assert.AreEqual(1, view.ActiveRowCount);
            Assert.AreEqual(MapFleetView.Tab.Trailers, view.CurrentTab);
            Assert.IsNotNull(Part(view, "FleetTabTrailers"));
            Assert.AreEqual(width, Part(view, "FleetTabs").rect.width, 0.5f);
            view.SetTab(MapFleetView.Tab.Trucks);
            Assert.AreEqual(4, view.ActiveRowCount);
            Assert.IsTrue(HasFact(view, OpsContent.FleetLabelTrailer));

            // The last trailer goes while its tab is open.
            view.SetTab(MapFleetView.Tab.Trailers);
            MapFleetStore.Override(MapFleetSnapshot.Fixture(MapFleetStatus.Ready, without, ""));
            view.Refresh();
            Assert.AreEqual(4, view.ActiveRowCount);
            Assert.AreEqual(MapFleetView.Tab.Trucks, view.CurrentTab);
        }

        static RectTransform Part(MapFleetView view, string name)
        {
            foreach (var item in view.GetComponentsInChildren<RectTransform>(false))
            {
                if (item.name == name)
                    return item;
            }

            return null;
        }

        static bool HasFact(MapFleetView view, string key)
        {
            var copy = FacilityHud.Lookup(OpsContent.Table, key);
            Assert.IsNotEmpty(copy);
            foreach (var label in view.GetComponentsInChildren<Text>(false))
            {
                if (label.name == "FactLabel" && label.text == copy)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// No session: the screen shows the marked demo fleet with all four duties, the selected
        /// vehicle's driver and operation and Follow. The Trucks tab is open with the first truck in
        /// the detail. There are no held driver assignment or maintenance buttons (18 Dec: a button
        /// that does nothing is not shown). Nothing enters the store.
        /// </summary>
        [Test]
        public void Demo_ShowsDutiesDetailFollowAndHeldActions()
        {
            MapSceneSetup.EnsureLocalization();
            MapFleetStore.ClearOverride();
            var view = Attach(1280f, 720f);
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            view.Refresh();
            Assert.AreEqual(MapFleetStatus.Unconfigured, view.Status);
            Assert.IsFalse(MapFleetStore.HasOverride);
            Assert.IsTrue(view.IsDemo);
            Assert.AreEqual(MapFleetView.Tab.Trucks, view.CurrentTab);
            Assert.AreEqual(4, view.ActiveRowCount, "the Trucks tab lists the demo's four trucks");
            Assert.IsTrue(view.DetailVisible, "the first truck opens in the detail beside the list");
            Assert.AreEqual(MapFleetDemo.TruckOnDelivery, view.SelectedId);

            string[] ids = { MapFleetDemo.TruckOnDelivery, MapFleetDemo.TruckLoading, MapFleetDemo.TruckIdle, MapFleetDemo.TruckMaintenance };
            MapFleetDuty[] duties = { MapFleetDuty.OnDelivery, MapFleetDuty.Active, MapFleetDuty.Idle, MapFleetDuty.Maintenance };
            for (var i = 0; i < ids.Length; i++)
            {
                view.Select(ids[i]);
                Assert.AreEqual(ids[i], view.SelectedId);
                Assert.IsTrue(view.DetailVisible, ids[i]);
                Assert.AreEqual(duties[i], view.SelectedDuty, ids[i]);
                Assert.IsTrue(view.DetailPictureVisible, ids[i]);
                Assert.IsFalse(string.IsNullOrEmpty(view.DetailName), ids[i]);
                Assert.IsFalse(string.IsNullOrEmpty(view.FollowText), ids[i]);
                Assert.IsFalse(view.AssignVisible, ids[i] + " no held driver assignment button");
                Assert.IsFalse(view.MaintenanceVisible, ids[i] + " no held maintenance button");
                Assert.AreEqual(string.Empty, view.HoldText, ids[i]);
                StringAssert.DoesNotContain("ops.", view.DetailBody);
                StringAssert.DoesNotContain("ops.", view.HoldText);
                StringAssert.DoesNotContain("cities.", view.DetailBody);
            }

            // Rows: duty first in the meta, coloured; never raw keys.
            for (var i = 0; i < view.ActiveRowCount; i++)
            {
                Assert.IsFalse(string.IsNullOrEmpty(view.RowMetaText(i)), "row " + i);
                StringAssert.DoesNotContain("ops.", view.RowTitle(i));
                StringAssert.DoesNotContain("ops.", view.RowMetaText(i));
            }

            // Selecting a driver or the trailer opens its own tab; neither has an action button.
            view.Select(MapFleetDemo.DriverIdle);
            Assert.AreEqual(MapFleetView.Tab.Drivers, view.CurrentTab);
            Assert.AreEqual(3, view.ActiveRowCount, "the demo's three drivers");
            Assert.IsFalse(view.AssignVisible);
            Assert.IsFalse(view.MaintenanceVisible);
            view.Select(MapFleetDemo.Trailer);
            Assert.AreEqual(MapFleetView.Tab.Trailers, view.CurrentTab);
            Assert.AreEqual(1, view.ActiveRowCount, "the demo's trailer");
            Assert.IsFalse(view.AssignVisible);
            Assert.IsFalse(view.MaintenanceVisible);
            Assert.IsFalse(MapFleetStore.HasOverride, "selecting in the demo never writes the store");

            // A real fleet replaces the demo.
            MapFleetStore.Override(MapFleetFixtures.ReadyThree());
            view.SetTab(MapFleetView.Tab.Trucks);
            view.Refresh();
            Assert.IsFalse(view.IsDemo);
            Assert.AreEqual(3, view.ActiveRowCount);
        }

        MapFleetView Attach(float width, float height)
        {
            _root = new GameObject("FleetLandscapeRoot", typeof(RectTransform), typeof(Canvas));
            var root = (RectTransform)_root.transform;
            root.sizeDelta = new Vector2(width, height);
            return MapFleetView.Attach(root);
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

        static void AssertTouch(Rect hit, float need, string label)
        {
            Assert.GreaterOrEqual(hit.height, need, label + " " + hit);
            Assert.GreaterOrEqual(hit.width, need, label + " " + hit);
        }

        static void AssertReadable(MapFleetView fleet, float w, float h, string label)
        {
            var scale = MapHudLayout.CanvasScale(w, h);
            var point = MapCommandLayout.PointScale(w, h);
            var texts = fleet.GetComponentsInChildren<Text>(false);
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
