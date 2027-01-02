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
            OpsContent.FacilityDemo,
            OpsContent.FacilityGaugeLoading,
            OpsContent.FacilityGaugeDocking,
            OpsContent.FacilityGaugeFree,
            OpsContent.FacilityConstructionLabel,
            OpsContent.FacilityRampsTitle,
            OpsContent.FacilityRampsLoading,
            OpsContent.FacilityRampsDocking,
            OpsContent.FacilityRampsFree
        };

        Scene _scene;

        [SetUp]
        public void SetUp()
        {
            _scene = TestScenes.NewAdditive();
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
                Assert.LessOrEqual(m.GaugeSize.x, frame.width, label);
                Assert.LessOrEqual(m.GaugeSize.y, frame.height, label);
                Assert.LessOrEqual(m.SiteSize.x, frame.width, label);
            }
        }

        [Test]
        public void AnchoredRect_FollowsThePointAndHidesOffFrameOrBehindTheCamera()
        {
            var m = FacilityHudLayout.Evaluate(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var size = m.GaugeSize;
            var centre = m.Frame.center;
            Assert.IsTrue(FacilityHudLayout.TryAnchoredRect(m, new Vector3(centre.x, centre.y, 10f), size, null, 0, out var a));
            Assert.AreEqual(centre.x, a.center.x, 0.5f, "centred over the door");
            Assert.Greater(a.yMin, centre.y, "above the door");
            Assert.IsTrue(FacilityHudLayout.TryAnchoredRect(m, new Vector3(centre.x + 100f, centre.y, 10f), size, null, 0, out var b));
            Assert.AreEqual(100f, b.x - a.x, 0.5f, "moves with the door");

            Assert.IsFalse(FacilityHudLayout.TryAnchoredRect(m, new Vector3(centre.x, centre.y, -1f), size, null, 0, out _), "behind the camera");
            Assert.IsFalse(FacilityHudLayout.TryAnchoredRect(m, new Vector3(m.Frame.xMax + 5f, centre.y, 10f), size, null, 0, out _), "off the right edge");
            Assert.IsFalse(FacilityHudLayout.TryAnchoredRect(m, new Vector3(centre.x, m.Frame.yMax + 5f, 10f), size, null, 0, out _), "under the top bar");
            Assert.IsFalse(FacilityHudLayout.TryAnchoredRect(m, new Vector3(centre.x, m.Frame.yMin - 5f, 10f), size, null, 0, out _), "over the tab bar");
            Assert.IsFalse(FacilityHudLayout.TryAnchoredRect(m, new Vector3(float.NaN, centre.y, 10f), size, null, 0, out _));

            // Near the top edge the gauge is pushed down so it never reaches the top bar.
            Assert.IsTrue(FacilityHudLayout.TryAnchoredRect(m, new Vector3(m.Frame.xMin + 1f, m.Frame.yMax - 1f, 10f), size, null, 0, out var edge));
            Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, edge), edge.ToString());

            // A button where the gauge would go: the gauge moves the shortest way clear of it.
            var button = new Rect(a.x - 20f, a.y - 10f, a.width + 40f, a.height + 20f);
            Assert.IsTrue(FacilityHudLayout.TryAnchoredRect(m, new Vector3(centre.x, centre.y, 10f), size, new[] { button }, 1, out var moved));
            Assert.IsFalse(moved.Overlaps(button), moved + " over " + button);
            Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, moved));

            // No clear spot at all: hidden rather than drawn over a button.
            Assert.IsFalse(FacilityHudLayout.TryAnchoredRect(m, new Vector3(centre.x, centre.y, 10f), size, new[] { m.Frame }, 1, out _));
        }

        [Test]
        public void Clock_IsShortMinutesAndSeconds()
        {
            Assert.AreEqual("0:00", FacilityHudLayout.Clock(0));
            Assert.AreEqual("0:00", FacilityHudLayout.Clock(-4));
            Assert.AreEqual("1:45", FacilityHudLayout.Clock(105));
            Assert.AreEqual("3:00", FacilityHudLayout.Clock(180));
            Assert.AreEqual("45:00", FacilityHudLayout.Clock(2700));
            Assert.AreEqual("1:02:03", FacilityHudLayout.Clock(3723));
        }

        /// <summary>
        /// Gauges anchored on every build-panel surface and next to the ramp status, at the three
        /// screens: each stays inside the frame (between the bars, inside the safe area) and clear of
        /// every button, panel and other gauge.
        /// </summary>
        [Test]
        public void AnchoredRects_StayInTheFrameClearOfButtonsBarsAndEachOther()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var safe = Safes[s];
                var label = w + "x" + h;
                var m = FacilityHudLayout.Evaluate(w, h, safe);
                var b = FacilityBuildLayout.Evaluate(w, h, safe);
                var barBottom = ShellTopBar.HeaderMetrics(w, h, safe).Header.yMin;
                var tabTop = AppTabBarLayout.Evaluate(w, h, safe).Top;

                // Closed panel (Build button, chip), the tray with its close button, the placement bar.
                Rect[][] states =
                {
                    new[] { b.Entry, b.Chip, m.Ramp, m.Card },
                    new[] { b.Tray, b.TrayMessage, m.Ramp },
                    new[] { b.Bar, b.MessageOverBar, m.Ramp }
                };
                Vector2[] probes =
                {
                    b.Entry.center, b.Chip.center, b.Tray.center, b.TrayClose.center, b.Bar.center, b.BarPlace.center,
                    m.Ramp.center, m.Card.center, new Vector2(m.Frame.center.x, m.Frame.yMax - 1f),
                    new Vector2(m.Frame.xMax - 1f, m.Frame.yMin + 1f)
                };

                for (var st = 0; st < states.Length; st++)
                {
                    var blocked = new Rect[states[st].Length + MaxGauges];
                    for (var probe = 0; probe < probes.Length; probe++)
                    {
                        var n = states[st].Length;
                        System.Array.Copy(states[st], blocked, n);
                        // Five gauges side by side around the probe point, as five ramp doors would be.
                        for (var g = 0; g < MaxGauges; g++)
                        {
                            var point = new Vector3(probes[probe].x + (g - 2) * m.GaugeSize.x * 0.5f, probes[probe].y, 10f);
                            var tag = label + " state " + st + " probe " + probe + " gauge " + g;
                            if (!FacilityHudLayout.TryAnchoredRect(m, point, m.GaugeSize, blocked, n, out var rect))
                                continue;

                            Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, rect), tag + " " + rect + " in " + m.Frame);
                            Assert.LessOrEqual(rect.yMax, barBottom + 0.5f, tag + " under the top bar");
                            Assert.GreaterOrEqual(rect.yMin, tabTop - 0.5f, tag + " over the tab bar");
                            Assert.GreaterOrEqual(rect.xMin, safe.xMin - 0.5f, tag + " left safe");
                            Assert.LessOrEqual(rect.xMax, safe.xMax + 0.5f, tag + " right safe");
                            for (var k = 0; k < n; k++)
                                Assert.IsFalse(rect.Overlaps(blocked[k]), tag + " " + rect + " overlaps " + blocked[k]);
                            blocked[n++] = rect;
                        }
                    }
                }
            }
        }

        [Test]
        public void Shell_BuildsOneHudUnderTheBarsThatTakesNoTouchesButTheShipmentRow()
        {
            var shell = Shell();
            Assert.IsNotNull(shell.Hud);
            Assert.AreEqual(1, shell.GetComponentsInChildren<FacilityHud>(true).Length);
            Assert.AreEqual(0, shell.Hud.transform.GetSiblingIndex(), "the bars draw over the HUD");
            shell.BuildIfNeeded();
            Assert.AreEqual(1, shell.GetComponentsInChildren<FacilityHud>(true).Length);

            // Visual identity step 7 (owner, 18 December): the shipment summary row opens its details on a tap. It is
            // the HUD's one control, and with no shipment it takes no touch either; everything else never does.
            var graphics = shell.Hud.GetComponentsInChildren<Graphic>(true);
            Assert.Greater(graphics.Length, 0);
            for (var i = 0; i < graphics.Length; i++)
                Assert.IsFalse(graphics[i].raycastTarget, graphics[i].name + " would block the facility gestures");
            var controls = shell.Hud.GetComponentsInChildren<Selectable>(true);
            Assert.AreEqual(1, controls.Length);
            Assert.AreSame(shell.Hud.ShipmentButton, controls[0], "the shipment row is the one control");
            Assert.IsFalse(shell.Hud.ShipmentButton.interactable, "no shipment, nothing to open");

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
            Assert.IsFalse(shell.Hud.GaugeVisible(0));
            Assert.IsFalse(shell.Hud.ConstructionVisible);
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
                    shell.Hud.Refresh();
                    // The demo has two ramps: the box summarises both ("Ramps · 2"). The title is the same in every
                    // state, so the state was taken by the Refresh above. Edit mode runs no OnEnable, so the HUD does not
                    // hear the locale change: Apply marks its copy dirty until the new language's table is in.
                    var expected = string.Format(Copy(OpsContent.FacilityRampsTitle, l), "2");
                    for (var frame = 0; frame < 300 && shell.Hud.RampTitleText != expected; frame++)
                    {
                        shell.Apply(932f, 430f, new Rect(59f, 21f, 814f, 409f));
                        if (shell.Hud.RampTitleText != expected)
                            yield return null;
                    }

                    var label = Locales[l] + " " + states[s];
                    // Visual identity step 7: closed, the card is one summary row; opened, it shows the four rows.
                    // The row stays as the player left it from one state to the next; start each state closed.
                    if (s == 0)
                        Assert.IsFalse(shell.Hud.ShipmentExpanded, label + " closed by default");
                    shell.Hud.SetShipmentExpanded(false);
                    Assert.AreEqual(string.Empty, shell.Hud.RowLabelText(0), label + " closed: no detail rows");
                    if (states[s] != FacilityHudDockState.Free)
                    {
                        StringAssert.Contains(Copy(OpsContent.JobsCargoGeneralFreight, l), shell.Hud.ShipmentSummaryText, label + " summary");
                        // Their edges may touch; 0.01 px is rounding.
                        Assert.GreaterOrEqual(
                            WorldRect(shell.Hud.CardDemoRect).yMin,
                            WorldRect(shell.Hud.CardSummaryRect).yMax - 0.01f,
                            label + " the demo badge covers the cargo and city");
                    }

                    shell.Hud.SetShipmentExpanded(true);
                    Assert.AreEqual(states[s], shell.Hud.ShownState, label);
                    Assert.AreEqual(expected, shell.Hud.RampTitleText, label);
                    Assert.AreEqual(2, shell.Hud.SummaryRamps, label);
                    Assert.AreEqual(2, shell.Hud.SummaryLoading + shell.Hud.SummaryDocking + shell.Hud.SummaryFree, label);
                    Assert.IsFalse(string.IsNullOrEmpty(shell.Hud.RampStateText), label);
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
                        // A tap on the row closes it again, and the next one opens it.
                        Assert.IsTrue(shell.Hud.ShipmentButton.interactable, label);
                        shell.Hud.ShipmentButton.onClick.Invoke();
                        Assert.IsFalse(shell.Hud.ShipmentExpanded, label + " closed by a tap");
                        Assert.AreEqual(string.Empty, shell.Hud.RowValueText(0), label);
                        shell.Hud.ShipmentButton.onClick.Invoke();
                        Assert.IsTrue(shell.Hud.ShipmentExpanded, label + " opened by a tap");
                    }

                    AssertNoRawKeys(shell.Hud);
                    Assert.IsFalse(shell.Hud.GaugeVisible(0), label + " no camera, no gauge");
                }
            }
        }

        [UnityTest]
        public IEnumerator Gauges_ShowEachRampAboveItsDoorAndNoTruckLabel()
        {
            var shell = Shell();
            var w = 1920f;
            var h = 1080f;
            var safe = new Rect(0f, 0f, w, h);
            shell.Apply(w, h, safe);
            var camera = Camera3D(w / h);
            var source = new RampSource(2);
            source.Ramps[0] = new FacilityHudRamp(1, new Vector3(-4f, 4.5f, 0f), true, 0.78f, false);
            source.Ramps[1] = new FacilityHudRamp(2, new Vector3(4f, 4.5f, 0f), false, 0f, false);
            shell.Hud.Bind(source, camera);
            yield return WaitForGauge(shell.Hud, 1);

            Assert.IsNull(shell.Hud.transform.Find("FacilityTruckLabel"), "no floating label over the truck any more");
            var culture = LocaleService.CurrentCulture;
            Assert.IsTrue(shell.Hud.GaugeVisible(0));
            Assert.IsTrue(shell.Hud.GaugeVisible(1), "a free ramp shows a muted gauge");
            Assert.IsFalse(shell.Hud.GaugeVisible(2), "only as many gauges as ramps");
            Assert.AreEqual(78, shell.Hud.GaugePercent(0));
            Assert.AreEqual(string.Format(culture, Copy(OpsContent.FacilityGaugeLoading, 0), "1", LocalizedFormatting.Percent(0.78, culture, 0)), shell.Hud.GaugeText(0));
            Assert.AreEqual(string.Format(culture, Copy(OpsContent.FacilityGaugeFree, 0), "2"), shell.Hud.GaugeText(1));
            // Glass pills (visual identity step 7): a free ramp's text is the secondary ink, its dot muted; a busy one's dot cyan.
            Assert.AreEqual(MapHudPalette.InkSecondary, shell.Hud.GaugeColor(1));
            Assert.AreEqual(MapHudPalette.InkMuted, shell.Hud.GaugeDotColor(1));
            Assert.AreEqual(MapHudPalette.Cyan, shell.Hud.GaugeDotColor(0));
            Assert.AreEqual(-1, shell.Hud.GaugePercent(1));

            // Each gauge sits centred just above its own door.
            for (var i = 0; i < 2; i++)
            {
                var door = FacilityHud.Project(camera, source.Ramps[i].DoorWorldPosition, w, h);
                var rect = shell.Hud.GaugeScreenRect(i);
                Assert.AreEqual(door.x, rect.center.x, 1f, "gauge " + i);
                Assert.Greater(rect.yMin, door.y, "gauge " + i + " above its door");
                Assert.IsTrue(ShellFrameLayout.Contains(shell.Hud.Metrics.Frame, rect));
            }

            Assert.IsFalse(shell.Hud.GaugeScreenRect(0).Overlaps(shell.Hud.GaugeScreenRect(1)));

            // Text is written only when the whole percent changes.
            var writes = shell.Hud.LabelWrites;
            source.Ramps[0].LoadProgress = 0.781f;
            shell.Hud.Refresh();
            source.Ramps[0].LoadProgress = 0.789f;
            shell.Hud.Refresh();
            Assert.AreEqual(writes, shell.Hud.LabelWrites, "no rewrite within the same whole percent");
            source.Ramps[0].LoadProgress = 0.79f;
            shell.Hud.Refresh();
            Assert.AreEqual(writes + 1, shell.Hud.LabelWrites);
            Assert.AreEqual(79, shell.Hud.GaugePercent(0));

            // Backing in, then a truck at ramp 2.
            source.Ramps[0].Docking = true;
            shell.Hud.Refresh();
            Assert.AreEqual(string.Format(culture, Copy(OpsContent.FacilityGaugeDocking, 0), "1"), shell.Hud.GaugeText(0));
            source.Ramps[1].HasTruck = true;
            source.Ramps[1].LoadProgress = 0.05f;
            shell.Hud.Refresh();
            Assert.AreEqual(5, shell.Hud.GaugePercent(1));

            // The player's own truck waits there: no percentage, its dot lit.
            source.Ramps[1].Waiting = true;
            shell.Hud.Refresh();
            Assert.AreEqual(string.Format(culture, Copy(OpsContent.FacilityGaugeWaiting, 0), "2"), shell.Hud.GaugeText(1));
            Assert.AreEqual(-1, shell.Hud.GaugePercent(1));
            Assert.AreEqual(MapHudPalette.Cyan, shell.Hud.GaugeDotColor(1));
            source.Ramps[1].Waiting = false;
            shell.Hud.Refresh();

            // The camera pans: the gauges follow their doors on screen.
            camera.transform.position += new Vector3(-3f, 0f, 0f);
            shell.Hud.Refresh();
            var panned = FacilityHud.Project(camera, source.Ramps[1].DoorWorldPosition, w, h);
            Assert.AreEqual(panned.x, shell.Hud.GaugeScreenRect(1).center.x, 1f);

            source.Ramps[1].DoorWorldPosition = new Vector3(500f, 4.5f, 0f);
            shell.Hud.Refresh();
            Assert.IsFalse(shell.Hud.GaugeVisible(1), "off screen");
            Assert.IsTrue(shell.Hud.GaugeVisible(0));

            source.Count = 0;
            shell.Hud.Refresh();
            Assert.IsFalse(shell.Hud.GaugeVisible(0));
            AssertNoRawKeys(shell.Hud);
        }

        [UnityTest]
        public IEnumerator RampSummary_CountsEveryRampAndFallsBackWithoutRampData()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(932f, 430f, new Rect(59f, 21f, 814f, 409f));
            var source = new RampSource(2);
            source.Ramps[0] = new FacilityHudRamp(1, Vector3.zero, true, 0.78f, false);
            source.Ramps[1] = new FacilityHudRamp(2, Vector3.zero, false, 0f, false);
            shell.Hud.Bind(source, null);
            var expected = string.Format(Copy(OpsContent.FacilityRampsTitle, 0), "2");
            for (var frame = 0; frame < 300 && shell.Hud.RampTitleText != expected; frame++)
            {
                shell.Hud.Refresh();
                if (shell.Hud.RampTitleText != expected)
                    yield return null;
            }

            Assert.AreEqual(expected, shell.Hud.RampTitleText);
            Assert.AreEqual("1 loading · 1 free", shell.Hud.RampStateText);
            Assert.AreEqual(1, shell.Hud.SummaryLoading);
            Assert.AreEqual(1, shell.Hud.SummaryFree);

            // Five ramps, all three kinds: two lines at most, nothing clipped in English.
            source.Count = 5;
            source.Ramps[1] = new FacilityHudRamp(2, Vector3.zero, true, 0f, true);
            for (var i = 2; i < 5; i++)
                source.Ramps[i] = new FacilityHudRamp(i + 1, Vector3.zero, false, 0f, false);
            shell.Hud.Refresh();
            Assert.AreEqual(string.Format(Copy(OpsContent.FacilityRampsTitle, 0), "5"), shell.Hud.RampTitleText);
            StringAssert.Contains("1 loading", shell.Hud.RampStateText);
            StringAssert.Contains("1 docking", shell.Hud.RampStateText);
            StringAssert.Contains("3 free", shell.Hud.RampStateText);
            StringAssert.DoesNotContain("\u2026", shell.Hud.RampStateText);
            Assert.LessOrEqual(shell.Hud.RampStateText.Split('\n').Length, FacilityHudLayout.SummaryLines);

            // The player's own truck that waits for work is neither loading nor does it leave the ramp free.
            source.Ramps[2] = new FacilityHudRamp(3, Vector3.zero, true, 0f, false, true);
            shell.Hud.Refresh();
            Assert.AreEqual(1, shell.Hud.SummaryLoading);
            Assert.AreEqual(1, shell.Hud.SummaryWaiting);
            Assert.AreEqual(2, shell.Hud.SummaryFree);
            StringAssert.Contains("1 ready", shell.Hud.RampStateText);
            if (shell.Hud.CardEmptyText.Length > 0)
                Assert.AreEqual(Copy(OpsContent.FacilityInfoWaiting, 0), shell.Hud.CardEmptyText, "no load, but the ramps are not empty");
            StringAssert.DoesNotContain("\u2026", shell.Hud.RampStateText);
            Assert.LessOrEqual(shell.Hud.RampStateText.Split('\n').Length, FacilityHudLayout.SummaryLines);

            // Text is rewritten only when a count changes, not when a percent moves.
            var before = shell.Hud.RampStateText;
            source.Ramps[0].LoadProgress = 0.9f;
            shell.Hud.Refresh();
            Assert.AreSame(before, shell.Hud.RampStateText);

            // A source without per-ramp data keeps the single-ramp status.
            var fixedSource = new FixedSource { State = FacilityHudDockState.Docked };
            shell.Hud.Bind(fixedSource, null);
            Assert.AreEqual(0, shell.Hud.SummaryRamps);
            Assert.AreEqual(Copy(OpsContent.FacilityRampTitle, 0), shell.Hud.RampTitleText);
            Assert.AreEqual(Copy(OpsContent.FacilityRampLoading, 0), shell.Hud.RampStateText);
            AssertNoRawKeys(shell.Hud);
        }

        [Test]
        public void DemoSource_ReportsTwoRampsHalfACycleApart()
        {
            var demo = new FacilityDemoHudSource(null);
            Assert.AreEqual(2, demo.RampCount);
            Assert.IsTrue(demo.TryGetRamp(0, out var first));
            Assert.IsTrue(demo.TryGetRamp(1, out var second));
            Assert.IsFalse(demo.TryGetRamp(2, out _));
            Assert.IsFalse(demo.TryGetRamp(-1, out _));
            Assert.AreEqual(1, first.Number);
            Assert.AreEqual(2, second.Number);
            Assert.AreEqual(FacilityDemoHudSource.DefaultDoor1, first.DoorWorldPosition);
            Assert.AreEqual(FacilityDemoHudSource.DefaultDoor2, second.DoorWorldPosition);
            Assert.IsFalse(first.HasTruck, "ramp 1 starts free");
            Assert.IsTrue(second.HasTruck, "ramp 2 runs half a cycle behind");

            var start = FacilityDemoHudSource.FreeSeconds + FacilityDemoHudSource.ArrivingSeconds;
            demo.SetClock(FacilityDemoHudSource.FreeSeconds + 0.5f);
            demo.TryGetRamp(0, out first);
            Assert.IsTrue(first.HasTruck);
            Assert.IsTrue(first.Docking);
            demo.SetClock(start + FacilityDemoHudSource.LoadingSeconds * 0.5f);
            demo.TryGetRamp(0, out first);
            Assert.IsFalse(first.Docking);
            Assert.AreEqual(0.5f, first.LoadProgress, 0.001f);

            demo.SetDoor(1, new Vector3(1f, 2f, 3f));
            demo.TryGetRamp(1, out second);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), second.DoorWorldPosition);
        }

        /// <summary>
        /// Doors whose projections land on the Build button, the tray's close button and the placement
        /// bar's Place button: the gauges move clear of them (or hide), at every screen size.
        /// </summary>
        [Test]
        public void Gauges_NeverCoverTheBuildPanelButtonsOrTheBars()
        {
            var shell = Shell();
            var panel = shell.BuildPanel;
            var build = panel.BindDemo();
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                shell.Apply(w, h, Safes[s]);
                var camera = Camera3D(w / h);
                var source = new RampSource(MaxGauges);
                shell.Hud.Bind(source, camera);
                var b = panel.Metrics;
                var barBottom = shell.TopBar.Bottom;
                var tabTop = shell.TabBar.Metrics.Top;

                for (var mode = 0; mode < 3; mode++)
                {
                    if (mode == 1)
                        Assert.IsTrue(panel.OpenList(), label);
                    if (mode == 2)
                        Assert.IsTrue(panel.Select(0), label);
                    shell.SyncHud();

                    Rect[] buttons =
                    {
                        mode == 0 ? b.Entry : mode == 1 ? b.TrayClose : b.BarPlace,
                        mode == 0 ? b.Chip : mode == 1 ? b.Tray : b.Bar
                    };
                    for (var g = 0; g < MaxGauges; g++)
                    {
                        // Doors right under the button, spread along it.
                        var target = buttons[0].center + new Vector2((g - 2) * buttons[0].width * 0.3f, 0f);
                        var world = camera.ViewportToWorldPoint(new Vector3(target.x / w, target.y / h, 30f));
                        source.Ramps[g] = new FacilityHudRamp(g + 1, world, g % 2 == 0, 0.4f, false);
                    }

                    shell.Hud.Refresh();
                    var panelSurfaces = new Rect[FacilityHud.MaxAvoidRects];
                    var count = panel.CollectSurfaces(panelSurfaces);
                    for (var g = 0; g < MaxGauges; g++)
                    {
                        if (!shell.Hud.GaugeVisible(g))
                            continue;

                        var rect = shell.Hud.GaugeScreenRect(g);
                        var tag = label + " mode " + mode + " gauge " + g + " " + rect;
                        Assert.IsTrue(ShellFrameLayout.Contains(shell.Hud.Metrics.Frame, rect), tag);
                        Assert.LessOrEqual(rect.yMax, barBottom + 0.5f, tag + " under the top bar");
                        Assert.GreaterOrEqual(rect.yMin, tabTop - 0.5f, tag + " over the tab bar");
                        for (var k = 0; k < buttons.Length; k++)
                            Assert.IsFalse(rect.Overlaps(buttons[k]), tag + " covers " + buttons[k]);
                        for (var k = 0; k < count; k++)
                            Assert.IsFalse(rect.Overlaps(panelSurfaces[k]), tag + " covers panel surface " + panelSurfaces[k]);
                        Assert.IsFalse(rect.Overlaps(shell.Hud.RampScreenRect), tag + " covers the ramp status");
                        for (var o = 0; o < g; o++)
                        {
                            if (shell.Hud.GaugeVisible(o))
                                Assert.IsFalse(rect.Overlaps(shell.Hud.GaugeScreenRect(o)), tag + " covers gauge " + o);
                        }
                    }
                }

                panel.CancelPlacement();
                panel.CloseList();
                Object.DestroyImmediate(camera.gameObject);
            }

            Assert.IsNotNull(build);
        }

        [UnityTest]
        public IEnumerator ConstructionLabel_ShowsThePercentAboveTheSiteEveryTwoSeconds()
        {
            var shell = Shell();
            var w = 2868f;
            var h = 1320f;
            var safe = new Rect(186f, 60f, 2496f, 1200f);
            shell.Apply(w, h, safe);
            var camera = Camera3D(w / h);
            shell.Hud.Bind(new RampSource(0), camera);
            var panel = shell.BuildPanel;
            var build = panel.BindDemo();
            build.Anchor = new Vector3(2f, 4f, 0f);
            shell.SyncHud();
            Assert.AreSame(build, shell.Hud.BuildSource, "the HUD reads the source the panel shows");
            shell.Hud.Refresh();
            Assert.IsFalse(shell.Hud.ConstructionVisible, "nothing is being built");

            build.BeginPlacement(FacilityBuildTypes.ExtraRamp);
            build.Place(_ => { });
            build.EndPlacement();
            build.Advance(75f);
            for (var frame = 0; frame < 300 && shell.Hud.ConstructionText.Length == 0; frame++)
            {
                MapSceneSetup.EnsureLocalization();
                shell.Hud.Refresh();
                if (shell.Hud.ConstructionText.Length == 0)
                    yield return null;
            }

            var culture = LocaleService.CurrentCulture;
            // Visual identity step 7: the label says only how far the work is ("Building · 41%"); the time left and
            // the cancel button are in the build chip, so the same fact is not in two places.
            var template = Copy(OpsContent.FacilityConstructionProgress, 0);
            Assert.IsTrue(shell.Hud.ConstructionVisible);
            // 75 s of 3 min: 41 %.
            Assert.AreEqual(string.Format(culture, template, LocalizedFormatting.Percent(0.41, culture, 0)), shell.Hud.ConstructionText);
            StringAssert.DoesNotContain("1:45", shell.Hud.ConstructionText);
            var site = FacilityHud.Project(camera, build.Anchor, w, h);
            var rect = shell.Hud.ConstructionScreenRect;
            Assert.AreEqual(site.x, rect.center.x, 1f);
            Assert.Greater(rect.yMin, site.y);
            Assert.IsTrue(ShellFrameLayout.Contains(shell.Hud.Metrics.Frame, rect));

            // Not rewritten every frame: only once ~2 s have passed.
            build.Advance(1f);
            shell.Hud.Tick(1f);
            Assert.AreEqual(string.Format(culture, template, LocalizedFormatting.Percent(0.41, culture, 0)), shell.Hud.ConstructionText);
            build.Advance(1.1f);
            shell.Hud.Tick(1.1f);
            Assert.AreEqual(string.Format(culture, template, LocalizedFormatting.Percent(0.42, culture, 0)), shell.Hud.ConstructionText);

            // Clamped like the gauges: a site under the Build button keeps clear of it.
            var entry = panel.Metrics.Entry;
            build.Anchor = camera.ViewportToWorldPoint(new Vector3(entry.center.x / w, entry.center.y / h, 30f));
            shell.SyncHud();
            shell.Hud.Refresh();
            if (shell.Hud.ConstructionVisible)
                Assert.IsFalse(shell.Hud.ConstructionScreenRect.Overlaps(entry), shell.Hud.ConstructionScreenRect + " covers " + entry);

            build.Advance(600f);
            shell.Hud.Refresh();
            Assert.IsFalse(shell.Hud.ConstructionVisible, "a finished construction waits for its claim in the chip");
        }

        static IEnumerator WaitForGauge(FacilityHud hud, int index)
        {
            MapSceneSetup.EnsureLocalization();
            for (var frame = 0; frame < 300 && hud.GaugeText(index).Length == 0; frame++)
            {
                if (LocaleService.IsReady)
                    LocaleService.TrySelect(LocaleCodes.English);
                hud.Refresh();
                if (hud.GaugeText(index).Length == 0)
                    yield return null;
            }

            Assert.IsTrue(hud.GaugeText(index).Length > 0, "the Ops table did not load");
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

        const int MaxGauges = FacilityHud.MaxRamps;

        /// <summary>A source with ramps the test sets by hand.</summary>
        sealed class RampSource : IFacilityHudSource
        {
            public readonly FacilityHudRamp[] Ramps = new FacilityHudRamp[FacilityHud.MaxRamps];
            public int Count;

            public RampSource(int count)
            {
                Count = count;
            }

            public FacilityHudDockState DockState => FacilityHudDockState.Docked;
            public float LoadProgress => 0.5f;
            public Transform Truck => null;
            public bool IsDemo => false;
            public int RampCount => Count;

            public bool TryGetShipment(out FacilityHudShipment shipment)
            {
                shipment = default;
                return false;
            }

            public bool TryGetRamp(int index, out FacilityHudRamp ramp)
            {
                ramp = index >= 0 && index < Count ? Ramps[index] : default;
                return index >= 0 && index < Count;
            }
        }

        static Rect WorldRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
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
