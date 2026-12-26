using System;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 26 Dec: the Jobs screen compact and plain. The list shows where a job goes as the city's picture and the
    /// demo button leaves it a row; an accepted job opens on the step it is at, with the crew and the picked route in
    /// one place; a job on the road opens on its arrival, with the share of the way done under it. Nothing is cut.
    /// </summary>
    public sealed class MapJobsFreshLookTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(2532f, 1170f),
            new Vector2(1920f, 1080f),
            new Vector2(844f, 390f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(141f, 63f, 2250f, 1107f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(0f, 0f, 844f, 390f)
        };

        static readonly string[] Locales = { LocaleCodes.Turkish, LocaleCodes.German };

        DateTime _now;

        [SetUp]
        public void SetUp()
        {
            _now = new DateTime(2026, 12, 26, 14, 39, 0, DateTimeKind.Utc);
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsStore.ClearOverride();
            MapDispatchDemo.UseClockForTests(() => _now);
            ClientServerClock.DeviceUtc = () => _now;
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatchDemo.End();
            MapDispatchDemo.UseClockForTests(null);
            ClientServerClock.ResetForTests();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            LocaleService.TrySelect(LocaleCodes.English);
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
        }

        [Test]
        [JobsListScreen]
        public void List_ShowsTheCityOfEachJobAndItsWholeName()
        {
            OnEveryScreen((shell, jobs, at) =>
            {
                jobs.SetCategory(MapJobCategory.Available);
                jobs.Select(MapDispatchDemo.JobYalova);
                Canvas.ForceUpdateCanvases();
                Assert.GreaterOrEqual(jobs.ActiveRowCount, 3, at);
                for (var i = 0; i < jobs.ActiveRowCount; i++)
                {
                    var picture = jobs.RowPictureRect(i);
                    Assert.IsNotNull(picture, at + " row " + i + " has its city's picture");
                    Assert.IsNotNull(jobs.RowPictureTexture(i), at + " row " + i);
                    var row = MapCityPanelFeedbackTests.WorldRect(jobs.RowRect(i));
                    var tile = MapCityPanelFeedbackTests.WorldRect(picture);
                    Assert.GreaterOrEqual(tile.xMin, row.xMin, at);
                    Assert.GreaterOrEqual(tile.yMin, row.yMin, at);
                    Assert.LessOrEqual(tile.yMax, row.yMax, at);
                    Assert.LessOrEqual(tile.xMax, MapCityPanelFeedbackTests.WorldRect(jobs.RowTitleRect(i)).xMin, at + " the words start after the picture");
                    StringAssert.DoesNotContain("…", jobs.RowTitleText(i), at + " row " + i);
                    StringAssert.DoesNotContain("…", jobs.RowMetaText(i), at + " row " + i);
                }

                // Different cities, different pictures.
                Assert.AreNotSame(jobs.RowPictureTexture(0), jobs.RowPictureTexture(1), at);
            });
        }

        [Test]
        [JobsListScreen]
        public void AcceptedJob_OpensOnDepartWithTheCrewAndThePickedRoute()
        {
            OnEveryScreen((shell, jobs, at) =>
            {
                MapDispatchDemo.End();
                MapDispatchDemo.Begin();
                jobs.SetCategory(MapJobCategory.Available);
                jobs.Select(MapDispatchDemo.JobYalova);
                Assert.IsTrue(jobs.TryAccept(), at);
                jobs.TickNotice(Time.realtimeSinceStartup + 60f);
                AssertDepartInView(jobs, at + " after Accept");

                // Another job, then this one again: it opens on its step, not on the route cards.
                jobs.SetCategory(MapJobCategory.Available);
                jobs.Select(MapDispatchDemo.JobKayseri);
                Canvas.ForceUpdateCanvases();
                Assert.AreEqual(0f, jobs.DetailScrollY, 0.01f, at + " an offer opens at its top");
                jobs.SetCategory(MapJobCategory.Active);
                jobs.Select(MapDispatchDemo.JobYalova);
                jobs.Refresh();
                AssertDepartInView(jobs, at + " opened again");
            });
        }

        [Test]
        public void DepartedJob_OpensOnItsArrivalWithTheWayDone()
        {
            OnEveryScreen((shell, jobs, at) =>
            {
                _now = new DateTime(2026, 12, 26, 14, 39, 0, DateTimeKind.Utc);
                MapDispatchDemo.End();
                MapDispatchDemo.Begin();
                jobs.SetCategory(MapJobCategory.Available);
                jobs.Select(MapDispatchDemo.JobYalova);
                Assert.IsTrue(jobs.TryAccept(), at);
                Assert.IsTrue(jobs.RouteCard.TapDepart(), at);
                _now = _now.AddSeconds(60);
                MapDispatchDemo.Advance();
                jobs.Refresh();
                Canvas.ForceUpdateCanvases();
                jobs.Refresh();

                var card = jobs.RouteCard;
                Assert.IsTrue(card.OnTheRoad, at);
                Assert.AreEqual(0f, jobs.DetailScrollY, 0.01f, at + " the arrival is what opens");
                Assert.IsNotNull(card.RoadCardRect, at);
                var road = MapCityPanelFeedbackTests.WorldRect(card.RoadCardRect);
                var label = MapCityPanelFeedbackTests.WorldRect(card.ArrivalLabel.rectTransform);
                Assert.GreaterOrEqual(label.xMin, road.xMin, at);
                Assert.LessOrEqual(label.yMax, road.yMax + 0.01f, at);
                Assert.GreaterOrEqual(label.yMin, road.yMin - 0.01f, at);
                Assert.IsTrue(MapTextFit.WordsFit(card.ArrivalLabel), at);
                Assert.Greater(card.RoadShare, 0.1f, at + " a minute of a four minute way");
                Assert.Less(card.RoadShare, 0.6f, at);
                var early = card.RoadShare;

                _now = _now.AddMinutes(30);
                MapDispatchDemo.Advance();
                jobs.Refresh();
                Assert.AreEqual(1f, card.RoadShare, 0.0001f, at + " arrived: the whole way (it was " + early + ")");
            });
        }

        static void AssertDepartInView(MapJobsView jobs, string at)
        {
            Canvas.ForceUpdateCanvases();
            var card = jobs.RouteCard;
            Assert.IsTrue(card.StepCurrent(2), at);
            Assert.IsTrue(card.CrewVisible, at);
            var picked = card.PickedRect;
            Assert.IsNotNull(picked, at + " the picked route stands under the crew");
            StringAssert.Contains(card.OptionDurationLabel(0).text, card.PickedRouteLabel.text, at);
            Assert.AreEqual(card.OptionNetLabel(0).text, card.PickedNetLabel.text, at + " the net of the picked card");
            Assert.LessOrEqual(MapTextFit.Width(card.PickedRouteLabel, card.PickedRouteLabel.text), card.PickedRouteLabel.rectTransform.rect.width + 0.5f, at);
            var view = MapCityPanelFeedbackTests.WorldRect((RectTransform)card.CrewRect.parent.parent.parent);
            var crew = MapCityPanelFeedbackTests.WorldRect(card.CrewRect);
            Assert.LessOrEqual(crew.yMax, view.yMax + 0.01f, at + " the crew is in view, under the step tabs");
            Assert.GreaterOrEqual(MapCityPanelFeedbackTests.WorldRect(picked).yMin, view.yMin - 0.01f, at + " and so is the picked route");
        }

        static void OnEveryScreen(Action<MapCommandShell, MapJobsView, string> check)
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var canvas = shell.GetComponentInParent<Canvas>();
                var bar = shell.AttachTabBar(canvas.transform as RectTransform);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                MapDispatchDemo.Begin();
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                        bar.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                        bar.TabButton(AppTab.Contracts).onClick.Invoke();
                        check(shell, shell.Management.Jobs, locale + " " + Screens[s].x + "x" + Screens[s].y);
                    }
                }
            }
            finally
            {
                MapDispatchDemo.End();
                LocaleService.TrySelect(LocaleCodes.English);
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
