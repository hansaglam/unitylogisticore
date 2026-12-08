using System.Collections;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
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
    /// The facility HUD: ramp status, the truck's loading label and the shipment card, inside the
    /// band between the shared top bar and the tab bar, on demo data or any bound source.
    /// </summary>
    public class FacilityHudTests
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

        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        static readonly string[] FacilityKeys =
        {
            OpsContent.FacilityRampTitle,
            OpsContent.FacilityRampFree,
            OpsContent.FacilityRampArriving,
            OpsContent.FacilityRampLoading,
            OpsContent.FacilityRampDeparting,
            OpsContent.FacilityShipmentTitle,
            OpsContent.FacilityShipmentNone,
            OpsContent.FacilityShipmentContract,
            OpsContent.FacilityShipmentCargo,
            OpsContent.FacilityShipmentDestination,
            OpsContent.FacilityShipmentAmount,
            OpsContent.FacilityShipmentUnits,
            OpsContent.FacilityDemo
        };

        Scene _scene;

        [SetUp]
        public void SetUp()
        {
            _scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        [Test]
        public void DemoSource_LoopsFreeArrivingLoadingDeparting()
        {
            var start = FacilityDemoHudSource.FreeSeconds + FacilityDemoHudSource.ArrivingSeconds;
            Assert.AreEqual(FacilityHudDockState.Free, FacilityDemoHudSource.StateAt(0f));
            Assert.AreEqual(FacilityHudDockState.Arriving, FacilityDemoHudSource.StateAt(FacilityDemoHudSource.FreeSeconds + 0.1f));
            Assert.AreEqual(FacilityHudDockState.Docked, FacilityDemoHudSource.StateAt(start + 0.1f));
            Assert.AreEqual(FacilityHudDockState.Departing, FacilityDemoHudSource.StateAt(FacilityDemoHudSource.CycleSeconds - 0.1f));
            Assert.AreEqual(FacilityHudDockState.Free, FacilityDemoHudSource.StateAt(FacilityDemoHudSource.CycleSeconds + 0.1f));

            Assert.AreEqual(0f, FacilityDemoHudSource.ProgressAt(start - 0.1f));
            Assert.AreEqual(0.5f, FacilityDemoHudSource.ProgressAt(start + FacilityDemoHudSource.LoadingSeconds * 0.5f), 0.0001f);
            Assert.AreEqual(1f, FacilityDemoHudSource.ProgressAt(FacilityDemoHudSource.CycleSeconds - 0.1f));
            var last = -1f;
            for (var t = start; t < start + FacilityDemoHudSource.LoadingSeconds; t += 0.25f)
            {
                var progress = FacilityDemoHudSource.ProgressAt(t);
                Assert.GreaterOrEqual(progress, last);
                last = progress;
            }

            var demo = new FacilityDemoHudSource(null);
            Assert.IsTrue(demo.IsDemo);
            Assert.AreEqual(FacilityHudDockState.Free, demo.DockState);
            Assert.IsFalse(demo.TryGetShipment(out _), "a free ramp has no shipment");
            demo.Advance(start + 1f);
            Assert.AreEqual(FacilityHudDockState.Docked, demo.DockState);
            Assert.IsTrue(demo.TryGetShipment(out var shipment));
            Assert.AreEqual(FacilityDemoHudSource.DemoContractId, shipment.ContractId);
            Assert.AreEqual(OpsContent.JobsCargoGeneralFreight, shipment.CargoKey);
            Assert.AreEqual(FacilityDemoHudSource.DemoAmount, shipment.Amount);
            demo.Advance(FacilityDemoHudSource.CycleSeconds);
            Assert.AreEqual(start + 1f, demo.Clock, 0.001f, "the clock wraps every cycle");
            demo.Advance(float.NaN);
            demo.Advance(-5f);
            demo.Advance(float.PositiveInfinity);
            Assert.AreEqual(start + 1f, demo.Clock, 0.001f, "bad steps are ignored");
        }

        [Test]
        public void Percent_IsAWholeNumberFromZeroToHundred()
        {
            Assert.AreEqual(0, FacilityHudLayout.Percent(0f));
            Assert.AreEqual(50, FacilityHudLayout.Percent(0.5f));
            Assert.AreEqual(99, FacilityHudLayout.Percent(0.999f));
            Assert.AreEqual(100, FacilityHudLayout.Percent(1f));
            Assert.AreEqual(0, FacilityHudLayout.Percent(-1f));
            Assert.AreEqual(100, FacilityHudLayout.Percent(3f));
            Assert.AreEqual(0, FacilityHudLayout.Percent(float.NaN));
            Assert.AreEqual(57, FacilityHudLayout.Percent(0.57f));
        }

        [Test]
        public void Layout_StaysBetweenTheBarsInsideTheSafeArea()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var safe = Safes[s];
                var label = w + "x" + h;
                var m = FacilityHudLayout.Evaluate(w, h, safe);
                var frame = ShellFrameLayout.Frame(w, h, safe);
                var barBottom = ShellTopBar.HeaderMetrics(w, h, safe).Header.yMin;
                var tabTop = AppTabBarLayout.Evaluate(w, h, safe).Top;

                Assert.AreEqual(frame, m.Frame, label);
                Rect[] parts = { m.Ramp, m.Card, m.CardEmpty };
                for (var p = 0; p < parts.Length; p++)
                {
                    var part = parts[p];
                    Assert.Greater(part.width, 1f, label + " part " + p);
                    Assert.Greater(part.height, 1f, label + " part " + p);
                    Assert.IsTrue(ShellFrameLayout.Contains(frame, part), label + " part " + p + " " + part + " in " + frame);
                    Assert.LessOrEqual(part.yMax, barBottom + 0.5f, label + " under the top bar " + p);
                    Assert.GreaterOrEqual(part.yMin, tabTop - 0.5f, label + " over the tab bar " + p);
                    Assert.GreaterOrEqual(part.xMin, safe.xMin - 0.5f, label + " left safe " + p);
                    Assert.LessOrEqual(part.xMax, safe.xMax + 0.5f, label + " right safe " + p);
                }

                Assert.IsFalse(m.Ramp.Overlaps(m.Card), label + " ramp and card overlap");
                Assert.AreEqual(m.Card.yMax, m.CardEmpty.yMax, 0.5f, label + " the empty card keeps its top edge");
                Assert.GreaterOrEqual(m.Ramp.height, 44f * m.Point - 0.5f, label + " ramp status is a full touch row high");
                Assert.LessOrEqual(m.LabelSize.x, frame.width, label);
                Assert.LessOrEqual(m.LabelSize.y, frame.height, label);
            }
        }

        [Test]
        public void LabelRect_FollowsThePointAndHidesOffFrameOrBehindTheCamera()
        {
            var m = FacilityHudLayout.Evaluate(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var centre = m.Frame.center;
            Assert.IsTrue(FacilityHudLayout.TryLabelRect(m, new Vector3(centre.x, centre.y, 10f), out var a));
            Assert.AreEqual(centre.x, a.center.x, 0.5f, "centred over the truck");
            Assert.Greater(a.yMin, centre.y, "above the truck");
            Assert.IsTrue(FacilityHudLayout.TryLabelRect(m, new Vector3(centre.x + 100f, centre.y, 10f), out var b));
            Assert.AreEqual(100f, b.x - a.x, 0.5f, "moves with the truck");

            Assert.IsFalse(FacilityHudLayout.TryLabelRect(m, new Vector3(centre.x, centre.y, -1f), out _), "behind the camera");
            Assert.IsFalse(FacilityHudLayout.TryLabelRect(m, new Vector3(m.Frame.xMax + 5f, centre.y, 10f), out _), "off the right edge");
            Assert.IsFalse(FacilityHudLayout.TryLabelRect(m, new Vector3(centre.x, m.Frame.yMax + 5f, 10f), out _), "under the top bar");
            Assert.IsFalse(FacilityHudLayout.TryLabelRect(m, new Vector3(centre.x, m.Frame.yMin - 5f, 10f), out _), "over the tab bar");

            // Near the top edge the label is pushed down so it never reaches the top bar.
            Assert.IsTrue(FacilityHudLayout.TryLabelRect(m, new Vector3(m.Frame.xMin + 1f, m.Frame.yMax - 1f, 10f), out var edge));
            Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, edge), edge.ToString());
        }

        [Test]
        public void Shell_BuildsOneHudUnderTheBarsThatTakesNoTouches()
        {
            var shell = Shell();
            Assert.IsNotNull(shell.Hud);
            Assert.AreEqual(1, shell.GetComponentsInChildren<FacilityHud>(true).Length);
            Assert.AreEqual(0, shell.Hud.transform.GetSiblingIndex(), "the bars draw over the HUD");
            shell.BuildIfNeeded();
            Assert.AreEqual(1, shell.GetComponentsInChildren<FacilityHud>(true).Length);

            var graphics = shell.Hud.GetComponentsInChildren<Graphic>(true);
            Assert.Greater(graphics.Length, 0);
            for (var i = 0; i < graphics.Length; i++)
                Assert.IsFalse(graphics[i].raycastTarget, graphics[i].name + " would block the facility gestures");
            Assert.AreEqual(0, shell.Hud.GetComponentsInChildren<Selectable>(true).Length);

            for (var s = 0; s < Screens.Length; s++)
            {
                var label = Screens[s].x + "x" + Screens[s].y;
                shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                var frame = ShellFrameLayout.Frame(Screens[s].x, Screens[s].y, Safes[s]);
                Assert.IsTrue(ShellFrameLayout.Contains(frame, shell.Hud.RampScreenRect), label + " ramp " + shell.Hud.RampScreenRect);
                Assert.IsTrue(ShellFrameLayout.Contains(frame, shell.Hud.CardScreenRect), label + " card " + shell.Hud.CardScreenRect);
                Assert.LessOrEqual(shell.Hud.RampScreenRect.yMax, shell.TopBar.Bottom + 0.5f, label);
                Assert.GreaterOrEqual(shell.Hud.CardScreenRect.yMin, shell.TabBar.Metrics.Top - 0.5f, label);

                var m = shell.Hud.Metrics;
                var texts = shell.Hud.Texts;
                for (var t = 0; t < texts.Length; t++)
                {
                    var pixels = texts[t].fontSize * m.CanvasScale;
                    Assert.GreaterOrEqual(
                        pixels,
                        FacilityHudLayout.MinReadablePoints * m.Point * 0.95f,
                        label + " " + texts[t].name + " is too small to read");
                }
            }
        }

        [Test]
        public void Hud_WithoutASourceShowsAFreeRampAndNoShipment()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.IsNull(shell.Hud.Source, "edit mode binds nothing; play binds the demo");
            Assert.AreEqual(FacilityHudDockState.Free, shell.Hud.ShownState);
            Assert.IsFalse(shell.Hud.HasShipmentShown);
            Assert.IsFalse(shell.Hud.LabelVisible);
            Assert.AreEqual(shell.Hud.Metrics.CardEmpty.height, shell.Hud.CardScreenRect.height, 0.5f);
            AssertNoRawKeys(shell.Hud);
        }

        [UnityTest]
        public IEnumerator Hud_ShowsEveryRampStateAndTheShipmentInEveryLanguage()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(932f, 430f, new Rect(59f, 21f, 814f, 409f));
            var demo = shell.Hud.BindDemo(null, null);
            Assert.AreSame(demo, shell.Hud.Demo);
            var clocks = new[]
            {
                0.5f,
                FacilityDemoHudSource.FreeSeconds + 0.5f,
                FacilityDemoHudSource.FreeSeconds + FacilityDemoHudSource.ArrivingSeconds + 1f,
                FacilityDemoHudSource.CycleSeconds - 0.5f
            };
            var states = new[] { FacilityHudDockState.Free, FacilityHudDockState.Arriving, FacilityHudDockState.Docked, FacilityHudDockState.Departing };

            for (var l = 0; l < Locales.Length; l++)
            {
                if (LocaleService.IsReady)
                    LocaleService.TrySelect(Locales[l]);
                for (var s = 0; s < states.Length; s++)
                {
                    demo.SetClock(clocks[s]);
                    var expected = Copy(FacilityHud.StateKey(states[s]), l);
                    for (var frame = 0; frame < 300 && shell.Hud.RampStateText != expected; frame++)
                    {
                        shell.Hud.Refresh();
                        if (shell.Hud.RampStateText != expected)
                            yield return null;
                    }

                    var label = Locales[l] + " " + states[s];
                    Assert.AreEqual(states[s], shell.Hud.ShownState, label);
                    Assert.AreEqual(expected, shell.Hud.RampStateText, label);
                    Assert.AreEqual(Copy(OpsContent.FacilityRampTitle, l), shell.Hud.RampTitleText, label);
                    Assert.AreEqual(Copy(OpsContent.FacilityShipmentTitle, l), shell.Hud.CardTitleText, label);
                    Assert.AreEqual(Copy(OpsContent.FacilityDemo, l), shell.Hud.DemoText, label);
                    if (states[s] == FacilityHudDockState.Free)
                    {
                        Assert.IsFalse(shell.Hud.HasShipmentShown, label);
                        Assert.AreEqual(Copy(OpsContent.FacilityShipmentNone, l), shell.Hud.CardEmptyText, label);
                        Assert.AreEqual(string.Empty, shell.Hud.RowValueText(0), label);
                    }
                    else
                    {
                        Assert.IsTrue(shell.Hud.HasShipmentShown, label);
                        Assert.AreEqual(string.Empty, shell.Hud.CardEmptyText, label);
                        Assert.AreEqual(Copy(OpsContent.FacilityShipmentContract, l), shell.Hud.RowLabelText(0), label);
                        Assert.AreEqual(Copy(OpsContent.FacilityShipmentCargo, l), shell.Hud.RowLabelText(1), label);
                        Assert.AreEqual(Copy(OpsContent.FacilityShipmentDestination, l), shell.Hud.RowLabelText(2), label);
                        Assert.AreEqual(Copy(OpsContent.FacilityShipmentAmount, l), shell.Hud.RowLabelText(3), label);
                        Assert.AreEqual(FacilityDemoHudSource.DemoContractId, shell.Hud.RowValueText(0), label);
                        Assert.AreEqual(Copy(OpsContent.JobsCargoGeneralFreight, l), shell.Hud.RowValueText(1), label);
                        Assert.IsFalse(string.IsNullOrEmpty(shell.Hud.RowValueText(2)), label + " destination");
                        StringAssert.DoesNotContain("cities.", shell.Hud.RowValueText(2), label);
                        StringAssert.Contains(FacilityDemoHudSource.DemoAmount.ToString(), shell.Hud.RowValueText(3), label);
                        StringAssert.Contains(Copy(OpsContent.FacilityShipmentUnits, l), shell.Hud.RowValueText(3), label);
                        Assert.AreEqual(shell.Hud.Metrics.Card.height, shell.Hud.CardScreenRect.height, 0.5f, label);
                    }

                    AssertNoRawKeys(shell.Hud);
                    Assert.IsFalse(shell.Hud.LabelVisible, label + " no camera, no truck label");
                }
            }
        }

        [Test]
        public void TruckLabel_ShowsTheLoadPercentAboveTheTruckAndFollowsIt()
        {
            var shell = Shell();
            var w = 1920f;
            var h = 1080f;
            shell.Apply(w, h, new Rect(0f, 0f, w, h));
            var camera = Camera3D(w / h);
            var truck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            truck.name = FacilityShell.DemoTruckObjectName;
            SceneManager.MoveGameObjectToScene(truck, _scene);
            truck.transform.position = Vector3.zero;
            truck.transform.localScale = new Vector3(2f, 3f, 6f);

            var demo = shell.Hud.BindDemo(truck.transform, camera);
            var start = FacilityDemoHudSource.FreeSeconds + FacilityDemoHudSource.ArrivingSeconds;

            demo.SetClock(FacilityDemoHudSource.FreeSeconds + 0.5f);
            shell.Hud.Refresh();
            Assert.IsFalse(shell.Hud.LabelVisible, "no loading label while the truck is arriving");

            demo.SetClock(start + FacilityDemoHudSource.LoadingSeconds * 0.5f);
            shell.Hud.Refresh();
            Assert.IsTrue(shell.Hud.LabelVisible);
            Assert.AreEqual(50, shell.Hud.LabelPercent);
            StringAssert.Contains("50", shell.Hud.LabelText);
            StringAssert.Contains("%", shell.Hud.LabelText);
            var frame = ShellFrameLayout.Frame(w, h, new Rect(0f, 0f, w, h));
            var first = shell.Hud.LabelScreenRect;
            Assert.IsTrue(ShellFrameLayout.Contains(frame, first), first.ToString());

            // Centred over the top of the truck, a little above it.
            var top = FacilityHud.Project(camera, new Vector3(0f, 1.5f, 0f), w, h);
            Assert.AreEqual(top.x, first.center.x, 1f);
            Assert.Greater(first.yMin, top.y);

            demo.SetClock(start + FacilityDemoHudSource.LoadingSeconds * 0.75f);
            shell.Hud.Refresh();
            Assert.AreEqual(75, shell.Hud.LabelPercent);
            StringAssert.Contains("75", shell.Hud.LabelText);

            truck.transform.position = new Vector3(4f, 0f, 0f);
            shell.Hud.Refresh();
            var moved = shell.Hud.LabelScreenRect;
            Assert.IsTrue(shell.Hud.LabelVisible);
            Assert.Greater(Mathf.Abs(moved.center.x - first.center.x) + Mathf.Abs(moved.center.y - first.center.y), 5f, "the label follows the truck");
            var expected = FacilityHud.Project(camera, new Vector3(4f, 1.5f, 0f), w, h);
            Assert.AreEqual(expected.x, moved.center.x, 1f);

            // The camera moves (pan): the label moves on screen with the truck's projection.
            camera.transform.position += new Vector3(-3f, 0f, 0f);
            shell.Hud.Refresh();
            var panned = FacilityHud.Project(camera, new Vector3(4f, 1.5f, 0f), w, h);
            Assert.AreEqual(panned.x, shell.Hud.LabelScreenRect.center.x, 1f);

            truck.transform.position = new Vector3(500f, 0f, 0f);
            shell.Hud.Refresh();
            Assert.IsFalse(shell.Hud.LabelVisible, "off screen");

            truck.transform.position = Vector3.zero;
            camera.transform.position = new Vector3(0f, 20f, 40f);
            camera.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            shell.Hud.Refresh();
            Assert.IsFalse(shell.Hud.LabelVisible, "behind the camera");

            demo.SetClock(FacilityDemoHudSource.CycleSeconds - 0.5f);
            shell.Hud.Refresh();
            Assert.IsFalse(shell.Hud.LabelVisible, "no loading label while departing");
        }

        [Test]
        public void Bind_ReplacesTheDemoWithAnotherSourceAndUsesItsLabels()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f));
            shell.Hud.BindDemo(null, null);
            Assert.IsNotNull(shell.Hud.Demo);

            var source = new FixedSource
            {
                State = FacilityHudDockState.Arriving,
                Shipment = new FacilityHudShipment("C-77", string.Empty, "Steel coils", string.Empty, "Port of Mersin", 1200)
            };
            shell.Hud.Bind(source, null);
            Assert.AreSame(source, shell.Hud.Source);
            Assert.IsNull(shell.Hud.Demo);
            shell.Hud.Tick(5f);
            Assert.AreEqual(FacilityHudDockState.Arriving, shell.Hud.ShownState);
            Assert.AreEqual(string.Empty, shell.Hud.DemoText, "real data carries no demo mark");
            if (LocaleService.IsReady && shell.Hud.RowLabelText(0).Length > 0)
            {
                Assert.AreEqual("C-77", shell.Hud.RowValueText(0));
                Assert.AreEqual("Steel coils", shell.Hud.RowValueText(1));
                Assert.AreEqual("Port of Mersin", shell.Hud.RowValueText(2));
                StringAssert.Contains("200", shell.Hud.RowValueText(3));
            }

            source.Shipment = new FacilityHudShipment("C-78", string.Empty, "Grain", string.Empty, "Ankara", 5);
            shell.Hud.Refresh();
            if (LocaleService.IsReady && shell.Hud.RowLabelText(0).Length > 0)
                Assert.AreEqual("C-78", shell.Hud.RowValueText(0), "a new shipment replaces the card");

            source.Shipment = default;
            shell.Hud.Refresh();
            Assert.IsFalse(shell.Hud.HasShipmentShown, "an empty contract id is no shipment");
        }

        [Test]
        public void FacilityKeys_ExistInEnglishTurkishAndGerman()
        {
            MapSceneSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.IsNotNull(collection);
            for (var k = 0; k < FacilityKeys.Length; k++)
            {
                var key = FacilityKeys[k];
                CollectionAssert.Contains(OpsContent.Keys, key);
                StringAssert.StartsWith("ops.facility.", key);
                for (var l = 0; l < Locales.Length; l++)
                {
                    var value = Value(collection, Locales[l], key);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value), key + " " + Locales[l]);
                    Assert.AreEqual(Copy(key, l), value, key + " " + Locales[l]);
                }
            }

            Assert.AreEqual("Yükleniyor", Value(collection, LocaleCodes.Turkish, OpsContent.FacilityRampLoading));
            Assert.AreEqual("Rampe", Value(collection, LocaleCodes.German, OpsContent.FacilityRampTitle));
        }

        FacilityShell Shell()
        {
            var shell = FacilityShell.Ensure(_scene);
            Assert.IsNotNull(shell);
            shell.BuildIfNeeded();
            return shell;
        }

        Camera Camera3D(float aspect)
        {
            var item = new GameObject("Main Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(item, _scene);
            var camera = item.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 12f;
            camera.aspect = aspect;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 500f;
            camera.transform.position = new Vector3(0f, 20f, -20f);
            camera.transform.LookAt(Vector3.zero);
            return camera;
        }

        static void AssertNoRawKeys(FacilityHud hud)
        {
            var texts = hud.Texts;
            for (var i = 0; i < texts.Length; i++)
            {
                StringAssert.DoesNotContain("ops.", texts[i].text, texts[i].name);
                StringAssert.DoesNotContain("cities.", texts[i].text, texts[i].name);
            }
        }

        static string Copy(string key, int locale)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                var line = OpsContent.Lines[i];
                if (line.Key != key)
                    continue;

                switch (locale)
                {
                    case 1:
                        return line.Turkish;
                    case 2:
                        return line.German;
                    default:
                        return line.English;
                }
            }

            Assert.Fail("Missing " + key);
            return null;
        }

        static string Value(StringTableCollection collection, string code, string key)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != code)
                    continue;

                var entry = table.GetEntry(key);
                return entry != null ? entry.Value : null;
            }

            Assert.Fail(code);
            return null;
        }

        sealed class FixedSource : IFacilityHudSource
        {
            public FacilityHudDockState State;
            public float Progress;
            public FacilityHudShipment Shipment;

            public FacilityHudDockState DockState => State;
            public float LoadProgress => Progress;
            public Transform Truck => null;
            public bool IsDemo => false;

            public bool TryGetShipment(out FacilityHudShipment shipment)
            {
                shipment = Shipment;
                return !Shipment.IsEmpty;
            }
        }
    }
}
