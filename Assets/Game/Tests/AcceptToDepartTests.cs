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
    /// Owner decision (13 Dec, "kabul → yola çık"): after a successful accept with a truck and a driver picked for the
    /// player, the job card's depart step shows them on one line ("06 LX 001 · Murat K.": the backend's plate and
    /// driver name from the fleet read, else the fleet panel's names "Kamyon 1 · Sürücü 1") with "Değiştir" / "Change" / "Ändern", a full touch button
    /// that goes back to the truck &amp; driver picker. The text fits at 844×390, 1920×1080 and 2532×1170 in en/tr/de:
    /// no word is cut, only the names may end with "…".
    /// </summary>
    public sealed class AcceptToDepartTests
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
            new Rect(47f, 21f, 750f, 369f)
        };

        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        GameObject _root;
        System.Func<string, string> _resolve;

        [SetUp]
        public void SetUp()
        {
            _resolve = MapDispatchCard.Resolve;
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapJobsStore.ClearOverride();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            MapDispatchCard.Resolve = _resolve;
            MapDispatchDemo.End();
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
        public void Change_GoesBackToTheTruckAndDriverPickerWithoutSending()
        {
            MapDispatchDemo.Begin();
            var view = JobsView(420f);
            view.Select(MapDispatchDemo.JobYalova);
            Assert.IsTrue(view.TryAccept());
            var card = view.RouteCard;
            Assert.IsTrue(card.StepCurrent(2));
            Assert.IsTrue(card.CrewVisible);
            var button = card.CrewChangeButton;
            Assert.IsTrue(button.IsActive() && button.interactable, "Change takes taps");
            Assert.AreEqual(
                ((RectTransform)card.DepartButton.transform).rect.height,
                ((RectTransform)button.transform).rect.height,
                0.01f,
                "Change is a full touch target, as high as Depart");
            Assert.IsTrue(((Image)button.targetGraphic).raycastTarget);
            var calls = MapDispatchDemo.Calls;
            var intent = MapDispatchDemo.LastIntent;

            button.onClick.Invoke();
            Assert.IsTrue(card.StepCurrent(1), "truck & driver is current again");
            Assert.IsFalse(card.StepCurrent(2));
            Assert.IsFalse(card.CrewVisible, "the summary belongs to the depart step");
            Assert.AreEqual(calls, MapDispatchDemo.Calls, "Change sends nothing");
            Assert.AreEqual(intent, MapDispatchDemo.LastIntent);
            Assert.AreEqual(MapDispatchDemo.TruckA, MapJobsEquipmentSelection.TruckId, "the pick is kept until the player picks");
            Assert.AreEqual(MapDispatchDemo.DriverA, MapJobsEquipmentSelection.DriverId);
            Assert.IsTrue(view.EquipmentVisible, "the picker is shown");
            Assert.GreaterOrEqual(
                view.EquipmentTop - view.DetailScrollY,
                card.StepsHeight + 8f - 0.01f,
                "the detail scrolled to the picker, under the pinned step tabs");
            var picker = view.DetailScrollY;
            view.OnStepTapped(0);
            view.OnStepTapped(1);
            Assert.AreEqual(picker, view.DetailScrollY, 0.01f, "the same place as the truck & driver tab");
            Assert.IsTrue(card.StepCurrent(1), "a step tab does not undo Change");

            // Picking (here the same truck again) moves the card on to the depart step with its summary.
            Assert.IsTrue(view.TrySelectEquipment(0));
            Assert.IsTrue(card.StepCurrent(2));
            Assert.IsTrue(card.CrewVisible);

            // The depart tab also leaves the truck & driver step.
            Assert.IsTrue(card.TapChangeCrew());
            Assert.IsTrue(card.StepCurrent(1));
            Assert.IsTrue(card.TapStep(2));
            Assert.IsTrue(card.StepCurrent(2));
            Assert.IsTrue(card.CrewVisible);
        }

        [Test]
        public void Summary_UsesTheFleetNamesAndNamesThePickedPair()
        {
            MapDispatchDemo.Begin();
            // The first job takes truck 1 and driver 1; the next one is given truck 2 and driver 2.
            OwnerFeedback2Tests.Depart(MapDispatchDemo.JobKayseri);
            // Tall enough that the detail does not scroll, so no pinned step row lies over the content.
            var view = JobsView(2400f);
            MapDispatchCard.Resolve = key => key == OpsContent.FleetKindTruck ? "Kamyon" : key == OpsContent.FleetKindDriver ? "Sürücü" : key;
            view.Select(MapDispatchDemo.JobYalova);
            Assert.IsTrue(view.TryAccept());
            Assert.AreEqual(MapDispatchDemo.TruckB, MapJobsEquipmentSelection.TruckId);
            Assert.AreEqual(MapDispatchDemo.DriverB, MapJobsEquipmentSelection.DriverId);
            Assert.AreEqual(MapDispatchDemo.PlateB + " · " + MapDispatchDemo.DriverNameB, view.RouteCard.CrewLine);
            Assert.AreEqual(view.RouteCard.CrewLine, view.RouteCard.CrewText, "the line fits whole on this card");
            Canvas.ForceUpdateCanvases();
            Assert.IsFalse(view.RouteCard.StepsPinned);
            var blockers = OwnerFeedback2Tests.RaycastBlockers(view.transform);
            Assert.IsEmpty(blockers, string.Join("\n", blockers));
        }

        [Test]
        public void Departed_DetailNamesTheTruckByItsPlateNeverItsId()
        {
            // fb9: after Depart the detail said "Assigned vehicle demo_route_truck_1"; the player sees the plate.
            MapDispatchDemo.Begin();
            OwnerFeedback2Tests.Depart(MapDispatchDemo.JobYalova);
            var view = JobsView(2400f);
            view.SetCategory(MapJobCategory.Active);
            view.Select(MapDispatchDemo.JobYalova);
            Assert.IsTrue(view.DetailVisible);
            Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobYalova, out var item));
            Assert.IsTrue(item.HasVehicle, "the backend's job names its truck");
            var body = view.DetailBody;
            StringAssert.DoesNotContain(item.AssignedVehicleId, body);
            Assert.IsTrue(MapDispatch.Fleet.TryGet(item.AssignedVehicleId, out var truck));
            StringAssert.Contains(truck.Plate, body, "the plate from the fleet read");
        }

        [Test]
        [JobsListScreen]
        public void DepartStep_SummaryAndChangeFit_ThreeResolutionsEnTrDe()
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
                var accepted = false;
                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale), locale);
                    // Owner decision (13 Dec): the backend's plate and driver name, the same in every locale.
                    var pair = MapDispatchDemo.PlateA + " · " + MapDispatchDemo.DriverNameA;
                    var change = locale == LocaleCodes.Turkish ? "Değiştir" : locale == LocaleCodes.German ? "Ändern" : "Change";
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        var w = Screens[s].x;
                        var h = Screens[s].y;
                        var label = locale + " " + w + "x" + h;
                        shell.Apply(w, h, Safes[s]);
                        bar.Apply(w, h, Safes[s]);
                        bar.TabButton(AppTab.Contracts).onClick.Invoke();
                        var jobs = shell.Management.Jobs;
                        if (!accepted)
                        {
                            jobs.SetCategory(MapJobCategory.Available);
                            jobs.Select(MapDispatchDemo.JobYalova);
                            Assert.IsTrue(jobs.TryAccept(), label);
                            accepted = true;
                        }

                        jobs.SetCategory(MapJobCategory.Active);
                        jobs.Select(MapDispatchDemo.JobYalova);
                        Assert.IsTrue(jobs.DetailVisible, label);
                        var card = jobs.RouteCard;
                        Assert.IsTrue(card.StepCurrent(2), label + " the depart step");
                        Assert.IsTrue(card.CrewVisible, label + " the summary shows");
                        Assert.AreEqual(pair, card.CrewLine, label);

                        var text = card.CrewLabel;
                        var shown = card.CrewText;
                        Assert.AreEqual(HorizontalWrapMode.Overflow, text.horizontalOverflow, label + " one line");
                        Assert.LessOrEqual(MapTextFit.Width(text, shown), text.rectTransform.rect.width + 0.5f, label + " the summary fits: \"" + shown + "\"");
                        if (shown != pair)
                        {
                            StringAssert.EndsWith("…", shown, label + " only the names may be cut");
                            StringAssert.StartsWith(shown.Substring(0, shown.Length - 1), pair, label);
                        }

                        // The picker rows show the same plate and name, on one line; only a name may end with "…".
                        for (var r = 0; r < jobs.EquipmentRowCount; r++)
                        {
                            var nameLabel = jobs.EquipmentNameLabel(r);
                            var whole = jobs.EquipmentNameLine(r);
                            // Every truck and driver of the company is listed (owner, 23 Dec), not only the suggested pair.
                            var plate = whole == MapDispatchDemo.PlateA || whole == MapDispatchDemo.PlateB;
                            Assert.IsTrue(plate || whole == MapDispatchDemo.DriverNameA || whole == MapDispatchDemo.DriverNameB, label + " picker row " + whole);
                            Assert.LessOrEqual(MapTextFit.Width(nameLabel, nameLabel.text), nameLabel.rectTransform.rect.width + 0.5f, label + " picker row fits");
                            if (plate)
                                Assert.AreEqual(whole, nameLabel.text, label + " the plate is whole");
                        }

                        var changeLabel = card.CrewChangeLabel;
                        Assert.AreEqual(change, changeLabel.text, label + " Change is whole");
                        Assert.LessOrEqual(MapTextFit.Width(changeLabel, changeLabel.text), changeLabel.rectTransform.rect.width + 0.5f, label + " Change fits its button");
                        Assert.GreaterOrEqual(changeLabel.fontSize, card.DepartButton.GetComponentInChildren<Text>().fontSize, label + " Change is the size of Depart");

                        var row = MapCityPanelFeedbackTests.WorldRect(card.CrewRect);
                        var buttonRect = MapCityPanelFeedbackTests.WorldRect((RectTransform)card.CrewChangeButton.transform);
                        var textRect = MapCityPanelFeedbackTests.WorldRect(text.rectTransform);
                        Assert.GreaterOrEqual(buttonRect.xMin, row.xMin - 0.01f, label + " Change is in its row");
                        Assert.LessOrEqual(buttonRect.xMax, row.xMax + 0.01f, label + " Change is in its row");
                        Assert.GreaterOrEqual(buttonRect.yMin, row.yMin - 0.01f, label + " Change is in its row");
                        Assert.LessOrEqual(buttonRect.yMax, row.yMax + 0.01f, label + " Change is in its row");
                        Assert.IsFalse(textRect.Overlaps(buttonRect), label + " the summary leaves Change alone");
                        Assert.AreEqual(
                            ((RectTransform)card.DepartButton.transform).rect.height,
                            ((RectTransform)card.CrewChangeButton.transform).rect.height,
                            0.01f,
                            label + " Change is a full touch target");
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

        MapJobsView JobsView(float height)
        {
            _root = new GameObject("JobsRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(1280f, height);
            var view = MapJobsView.Attach((RectTransform)_root.transform);
            view.Place(8f, 40f, 14f, 16f, 44f, 1f, true);
            return view;
        }
    }
}
