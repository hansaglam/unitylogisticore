using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using static LogistiCore.Tests.Fb12JobScreenChecks;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 21 Dec (Görev 8, layout decision a): on a 844×390 phone the three route options did not fit without a
    /// scroll. Now the job's name sits in the empty strip right of the "Jobs" row, and the options are side-by-side
    /// columns, each wholly a touch target, with duration, net, km, toll and the events stacked inside; the picked
    /// column carries a cyan line. Two options fill the width with two columns, one option is a single card. No text is
    /// cut. Opened as the player does it: the real scene, the route demo, Ankara's city panel, "Go to job".
    /// </summary>
    public sealed class MapRouteColumnsTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";
        const string Ankara = "tr-06-ankara";
        static readonly Vector2 Phone = new Vector2(844f, 390f);
        static readonly Rect PhoneSafe = new Rect(47f, 21f, 750f, 369f);
        static readonly string[] Locales = { LocaleCodes.Turkish, LocaleCodes.English, LocaleCodes.German };

        [SetUp]
        public void SetUp()
        {
            Reset();
        }

        [TearDown]
        public void TearDown()
        {
            Reset();
            ClientJobsRuntime.ReleaseNoSessionForTests();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            LocaleService.TrySelect(LocaleCodes.English);
        }

        internal static void Reset()
        {
            FirebaseClient.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            MapJobsContractsRead.ResetForTests();
            MapJobsAccept.ResetForTests();
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            MapRoadEventsStore.ClearDemo();
        }

        [Test]
        [JobsListScreen]
        public void ThreeOptions_AreSideBySideColumns_AllInViewWithoutScrolling_844x390_TrEnDe()
        {
            foreach (var locale in Locales)
            WithDemoJob(locale, MapDispatchDemo.JobYalova, (shell, jobs, label) =>
            {
                var card = jobs.RouteCard;
                Assert.AreEqual(3, card.OptionCount, label);
                Assert.AreEqual(0f, jobs.DetailScrollY, 0.01f, label + " opens unscrolled");
                var viewport = World(jobs.DetailViewport);
                var scale = shell.GetComponentInParent<Canvas>().scaleFactor;
                var previous = default(Rect);
                for (var i = 0; i < card.OptionCount; i++)
                {
                    var column = World(card.OptionRect(i));
                    TestContext.WriteLine(label + " option " + i + " " + column + " viewport " + viewport);
                    AssertColumnTextWhole(card, i, column, label);
                    Assert.IsTrue(Contains(viewport, column), label + " option " + i + " is whole in view without a scroll: " + column + " in " + viewport);
                    var hit = MapManagementLayout.HitRect(card.OptionRect(i), scale);
                    Assert.GreaterOrEqual(hit.height, MapCommandLayout.MinTouchPixels - 0.5f, label + " option " + i + " height");
                    Assert.GreaterOrEqual(hit.width, MapCommandLayout.MinTouchPixels - 0.5f, label + " option " + i + " width");
                    if (i > 0)
                    {
                        Assert.AreEqual(previous.yMax, column.yMax, 0.5f, label + " the columns share their top");
                        Assert.GreaterOrEqual(column.xMin, previous.xMax - 0.01f, label + " side by side, not overlapping");
                    }

                    previous = column;
                }

                AssertPickedLine(card, 0, label);
                AssertNameOnTheJobsRow(shell, jobs, label);
            });
        }

        [Test]
        [JobsListScreen]
        public void TwoOptions_FillTheWidth_AndOneOptionIsASingleCard_844x390_TrEnDe()
        {
            foreach (var locale in Locales)
                TwoAndOne(locale);
        }

        void TwoAndOne(string locale)
        {
            Rect single = default;
            WithDemoJob(locale, MapDispatchDemo.JobCankiri, (shell, jobs, label) =>
            {
                var card = jobs.RouteCard;
                Assert.AreEqual(1, card.OptionCount, label);
                single = World(card.OptionRect(0));
                AssertColumnTextWhole(card, 0, single, label);
            });
            WithDemoJob(locale, MapDispatchDemo.JobKayseri, (shell, jobs, label) =>
            {
                var card = jobs.RouteCard;
                Assert.AreEqual(2, card.OptionCount, label);
                var first = World(card.OptionRect(0));
                var second = World(card.OptionRect(1));
                Assert.AreEqual(single.xMin, first.xMin, 0.5f, label + " the columns start where a single card starts");
                Assert.AreEqual(single.xMax, second.xMax, 0.5f, label + " and end where it ends");
                Assert.AreEqual(first.width, second.width, 0.5f, label + " two equal columns");
                Assert.GreaterOrEqual(second.xMin, first.xMax - 0.01f, label);
                for (var i = 0; i < 2; i++)
                    AssertColumnTextWhole(card, i, World(card.OptionRect(i)), label);
                // The owner's no-scroll rule is for three options. Kayseri's fast column (two events and a speed premium)
                // is taller than a 844×390 viewport: its top is in view and the detail scrolls to the rest (asked, 21 Dec).
                var viewport = World(jobs.DetailViewport);
                Assert.LessOrEqual(first.yMax, viewport.yMax + 0.5f, label + " the columns start in view");
                Assert.Greater(first.yMax, viewport.yMin + 40f, label + " their top is readable without a scroll");
                if (!Contains(viewport, first) || !Contains(viewport, second))
                    Assert.IsTrue(jobs.DetailScrollEnabled, label + " the rest is reached by a scroll: " + first + " " + second + " in " + viewport);
                Assert.IsNotEmpty(card.OptionEvents(1), label + " the road works");
                Assert.IsNotEmpty(card.OptionSurprise(1), label + " the clear road");
            });
        }

        /// <summary>Every shown text of the column inside it, with every line and word showing, never "…".</summary>
        static void AssertColumnTextWhole(MapDispatchCard card, int index, Rect column, string label)
        {
            foreach (var text in new[] { card.OptionTitleLabel(index), card.OptionFactsLabel(index), card.OptionEventsLabel(index), card.OptionSurpriseLabel(index) })
            {
                if (text == null || !text.gameObject.activeInHierarchy || string.IsNullOrEmpty(text.text))
                    continue;
                var what = label + " option " + index + " \"" + text.text + "\"";
                Assert.IsTrue(Contains(column, World(text.rectTransform)), what + " is inside its column");
                Assert.IsFalse(text.text.Contains("…"), what + " is not cut");
                Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1f, what + " shows every line");
                Assert.IsTrue(MapTextFit.WordsFit(text), what + " no word is cut");
            }
        }

        static void AssertPickedLine(MapDispatchCard card, int picked, string label)
        {
            for (var i = 0; i < card.OptionCount; i++)
            {
                // Owner, 21 Dec (Jobs panel): the picked card has a cyan edge all around it and a tick in its corner; the
                // kind's icon is cyan on it and grey on the others.
                var edge = World(card.OptionEdgeRect(i));
                var column = World(card.OptionRect(i));
                Assert.AreEqual(column.width, edge.width, 0.5f, label + " option " + i + ": the edge runs around the card");
                Assert.AreEqual(column.height, edge.height, 0.5f, label + " option " + i + ": the edge runs around the card");
                Assert.AreEqual(i == picked ? MapDispatchCopy.SelectedOptionColor : MapHudPalette.LineQuiet, card.OptionEdgeColor(i), label + " option " + i + " edge");
                Assert.AreEqual(i == picked, card.OptionPickedMarkVisible(i), label + " option " + i + " tick");
                Assert.AreEqual(i == picked ? MapDispatchCopy.SelectedOptionColor : MapDispatchCopy.OtherRouteColor, card.OptionColor(i), label + " option " + i);
            }
        }

        /// <summary>The job's name in the strip right of the "Jobs" row: on its line, clear of the chip and the buttons.</summary>
        static void AssertNameOnTheJobsRow(MapCommandShell shell, MapJobsView jobs, string label)
        {
            var management = shell.Management;
            var expand = World((RectTransform)management.ExpandButton.transform);
            var chip = World((RectTransform)management.SwitchButton.transform);
            foreach (var text in new[] { jobs.DetailNameLabel, jobs.DetailHeadTailLabel })
            {
                if (!text.gameObject.activeInHierarchy || string.IsNullOrEmpty(text.text))
                    continue;
                var rect = World(text.rectTransform);
                var what = label + " \"" + text.text + "\"";
                Assert.GreaterOrEqual(rect.yMin, expand.yMin - 0.5f, what + " is on the Jobs row");
                Assert.LessOrEqual(rect.yMax, expand.yMax + 0.5f, what + " is on the Jobs row");
                Assert.LessOrEqual(rect.xMax, expand.xMin + 0.5f, what + " is left of the expand button");
                Assert.GreaterOrEqual(rect.xMin, chip.xMax - 0.5f, what + " is right of the Jobs chip");
            }

            Assert.IsFalse(jobs.DetailNameLabel.text.Contains("…"), label + " the name is whole");
            Assert.GreaterOrEqual(World(jobs.RouteCard.StepsRow).yMax, 0f, label);
            Assert.LessOrEqual(World(jobs.RouteCard.StepsRow).yMax, expand.yMin + 0.5f, label + " the tabs are under the Jobs row");
        }

        internal static void WithDemoJob(string locale, string contractId, System.Action<MapCommandShell, MapJobsView, string> body)
        {
            WithDemoJob(locale, contractId, PhoneSafe, body);
        }

        /// <summary>The phone without a notch: its whole screen is the safe area.</summary>
        internal static readonly Rect NoNotch = new Rect(0f, 0f, 844f, 390f);

        /// <summary>The 844×390 phone's notched safe area.</summary>
        internal static Rect Notch => PhoneSafe;

        /// <summary>As <see cref="WithDemoJob(string, string, System.Action{MapCommandShell, MapJobsView, string})"/>, with the given safe area.</summary>
        internal static void WithDemoJob(string locale, string contractId, Rect safe, System.Action<MapCommandShell, MapJobsView, string> body)
        {
            var label = locale + " " + Phone.x + "x" + Phone.y + (safe == PhoneSafe ? " notch" : safe == NoNotch ? " no notch" : " safe " + safe) + " " + contractId;
            Reset();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            Assert.IsTrue(LocaleService.TrySelect(locale), locale);
            ClientJobsRuntime.HoldNoSessionForTests();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var canvas = shell.GetComponentInParent<Canvas>();
                var bar = shell.AttachTabBar(canvas.transform as RectTransform);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                canvas.scaleFactor = MapHudLayout.CanvasScale(Phone.x, Phone.y);
                shell.Apply(Phone.x, Phone.y, safe);
                bar.Apply(Phone.x, Phone.y, safe);
                MapDispatchDemo.Begin();
                shell.ShowCity(Ankara);
                var panel = shell.CityPanel;
                var index = -1;
                for (var i = 0; i < panel.OfferRowCount; i++)
                {
                    if (panel.OfferId(i) == contractId)
                        index = i;
                }

                Assert.GreaterOrEqual(index, 0, label + " Ankara's panel lists the job");
                MapOneTapJobTests.SelectThenGo(shell, index, label);
                var jobs = shell.Management.Jobs;
                Assert.AreEqual(contractId, jobs.SelectedId, label);
                Canvas.ForceUpdateCanvases();
                body(shell, jobs, label);
            }
            finally
            {
                MapDispatchDemo.End();
                ClientJobsRuntime.ReleaseNoSessionForTests();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
                Reset();
            }
        }
    }
}
