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
    /// The facility build panel: layout inside the band between the shared top bar and the tab bar,
    /// cards read from the source with lock and limit states, placement validity colours, and the
    /// place / cancel / claim flows sending exactly one intent each and showing backend error copy.
    /// </summary>
    public class FacilityBuildPanelTests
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

        static readonly string[] BuildKeys =
        {
            OpsContent.BuildOpen,
            OpsContent.BuildTitle,
            OpsContent.BuildTab,
            OpsContent.BuildRampNumber,
            OpsContent.BuildStructureExtraRamp,
            OpsContent.BuildStructureColdRoom,
            OpsContent.BuildTime,
            OpsContent.BuildEffectLoadingDocks,
            OpsContent.BuildEffectQueueSlots,
            OpsContent.BuildEffectColdRoom,
            OpsContent.BuildEffectRampLoadsPerHour,
            OpsContent.BuildEffectArrivalPerHour,
            OpsContent.BuildEffectStorageUnits,
            OpsContent.BuildEffectFeePerLoadBonus,
            OpsContent.BuildDemo,
            OpsContent.BuildDemoValue,
            OpsContent.BuildLocked,
            OpsContent.BuildLimitReached,
            OpsContent.BuildEmpty,
            OpsContent.BuildPlace,
            OpsContent.BuildCancel,
            OpsContent.BuildValid,
            OpsContent.BuildInvalid,
            OpsContent.BuildChooseSpot,
            OpsContent.BuildRemaining,
            OpsContent.BuildFinished,
            OpsContent.BuildClaim,
            OpsContent.BuildBusy,
            OpsContent.BuildError,
            OpsContent.BuildConfirmTitle,
            OpsContent.BuildConfirmRefund,
            OpsContent.BuildConfirmRefundAmount,
            OpsContent.BuildConfirmAd,
            OpsContent.BuildConfirmAdUnavailable,
            OpsContent.BuildConfirmAdRemaining,
            OpsContent.BuildConfirmKeep,
            OpsContent.BuildConfirmCancel,
            OpsContent.ErrorAdRefundLimitReached,
            OpsContent.ErrorFacilityQueueBusy,
            OpsContent.ErrorLiveHold
        };

        /// <summary>Keys whose copy fills in one value ({0}).</summary>
        static readonly string[] TemplateKeys =
        {
            OpsContent.BuildTime,
            OpsContent.BuildRampNumber,
            OpsContent.BuildEffectLoadingDocks,
            OpsContent.BuildEffectRampLoadsPerHour,
            OpsContent.BuildEffectQueueSlots,
            OpsContent.BuildEffectArrivalPerHour,
            OpsContent.BuildEffectStorageUnits,
            OpsContent.BuildEffectFeePerLoadBonus,
            OpsContent.BuildLocked,
            OpsContent.BuildRemaining,
            OpsContent.BuildConfirmRefund,
            OpsContent.BuildConfirmRefundAmount,
            OpsContent.BuildConfirmAd,
            OpsContent.BuildConfirmAdRemaining,
            OpsContent.BuildConfirmCancel,
            OpsContent.ErrorFacilityQueueBusy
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

        // ---- Layout ----

        [Test]
        public void Layout_StaysBetweenTheBarsWithFullTouchTargets()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var safe = Safes[s];
                var label = w + "x" + h;
                var m = FacilityBuildLayout.Evaluate(w, h, safe);
                var frame = ShellFrameLayout.Frame(w, h, safe);
                var barBottom = ShellTopBar.HeaderMetrics(w, h, safe).Header.yMin;
                var tabTop = AppTabBarLayout.Evaluate(w, h, safe).Top;
                var touch = 44f * m.Point - 0.5f;
                Assert.AreEqual(frame, m.Frame, label);

                Rect[] parts =
                {
                    m.Entry, m.Chip, m.ChipButton, m.Tray, m.TrayHeader, m.TrayClose, m.TrayMessage, m.CardArea,
                    m.Card(0), m.Card(1), m.Bar, m.BarStatus, m.BarCancel, m.BarPlace,
                    m.Confirm, m.ConfirmTitle, m.ConfirmBody, m.ConfirmAd, m.ConfirmNote, m.ConfirmKeep,
                    m.ConfirmCancel, m.MessageOverBottom, m.MessageOverBar
                };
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

                Rect[] targets =
                {
                    m.Entry, m.ChipButton, m.TrayClose, m.Card(0), m.Card(1), m.BarCancel,
                    m.BarPlace, m.ConfirmAd, m.ConfirmKeep, m.ConfirmCancel
                };
                for (var t = 0; t < targets.Length; t++)
                {
                    Assert.GreaterOrEqual(targets[t].width, touch, label + " target " + t + " width " + targets[t]);
                    Assert.GreaterOrEqual(targets[t].height, touch, label + " target " + t + " height " + targets[t]);
                }

                Assert.IsFalse(m.Entry.Overlaps(m.Chip), label + " Build button and chip");
                Assert.IsFalse(m.Card(0).Overlaps(m.Card(1)), label + " cards 0 and 1");
                // Visual identity step 7: two cards side by side, one per structure the tray offers (extra ramp, cold room).
                Assert.AreEqual(2, FacilityBuildLayout.Columns);
                Assert.IsFalse(m.Card(0).Overlaps(m.TrayHeader), label + " cards under the header");
                Assert.IsFalse(m.TrayClose.Overlaps(m.TrayMessage), label + " close and message");
                Assert.IsFalse(m.BarStatus.Overlaps(m.BarCancel), label + " status and Cancel");
                Assert.IsFalse(m.BarCancel.Overlaps(m.BarPlace), label + " Cancel and Place");
                Assert.IsFalse(m.ConfirmKeep.Overlaps(m.ConfirmCancel), label + " confirm buttons");
                Assert.IsFalse(m.MessageOverBar.Overlaps(m.Bar), label + " message over the bar");
                Assert.IsFalse(m.MessageOverBottom.Overlaps(m.Chip), label + " message over the chip");

                // The ramp status at the top left stays visible over the tray and the bar.
                var hud = FacilityHudLayout.Evaluate(w, h, safe);
                Assert.IsFalse(m.Tray.Overlaps(hud.Ramp), label + " tray covers the ramp status");
                Assert.IsFalse(m.Bar.Overlaps(hud.Ramp), label + " bar covers the ramp status");
                Assert.IsFalse(m.Chip.Overlaps(hud.Ramp), label + " chip covers the ramp status");
            }
        }

        [Test]
        public void Shell_PlacesOnePanelOverTheHudWithReadableTypeAndTouchTargets()
        {
            var shell = Shell();
            var panel = shell.BuildPanel;
            Assert.IsNotNull(panel);
            Assert.AreEqual(1, shell.GetComponentsInChildren<FacilityBuildPanel>(true).Length);
            shell.BuildIfNeeded();
            Assert.AreEqual(1, shell.GetComponentsInChildren<FacilityBuildPanel>(true).Length);
            Assert.AreEqual(0, shell.Hud.transform.GetSiblingIndex(), "the HUD draws first");
            Assert.AreEqual(1, panel.transform.GetSiblingIndex(), "the panel draws over the HUD, under the bars");
            Assert.IsNull(panel.Source, "edit mode binds nothing by itself");
            shell.BindSourceIfUnbound();
            Assert.IsNotNull(panel.Demo, "without an adapter the panel runs on its demo");
            Assert.IsTrue(panel.Source.IsDemo);

            for (var s = 0; s < Screens.Length; s++)
            {
                var label = Screens[s].x + "x" + Screens[s].y;
                shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                var frame = ShellFrameLayout.Frame(Screens[s].x, Screens[s].y, Safes[s]);
                var m = panel.Metrics;

                var buttons = panel.GetComponentsInChildren<Button>(true);
                Assert.GreaterOrEqual(buttons.Length, 11, label + " entry, chip, two tabs, close, a card's button each, bar and confirm");
                for (var b = 0; b < buttons.Length; b++)
                {
                    // Hidden on purpose (e.g. the rewarded-ad button while UiFeatures.RewardedAds is off).
                    if (!buttons[b].gameObject.activeSelf)
                        continue;

                    // A kit button's plate is smaller than its touch (36/43 pt) and an invisible hit area grows it to
                    // 44 pt each way (visual identity step 7): the touch is measured on that area, the plate stays in the frame.
                    var rect = panel.ScreenRect((RectTransform)buttons[b].transform);
                    Assert.IsTrue(ShellFrameLayout.Contains(frame, rect), label + " " + buttons[b].name + " " + rect + " in " + frame);
                    if (buttons[b].GetComponent<UiButtonFace>() != null)
                        rect = panel.TouchRect(buttons[b]);
                    Assert.GreaterOrEqual(rect.width, 44f * m.Point - 0.5f, label + " " + buttons[b].name + " width");
                    Assert.GreaterOrEqual(rect.height, 44f * m.Point - 0.5f, label + " " + buttons[b].name + " height");
                }

                var texts = panel.Texts;
                for (var t = 0; t < texts.Length; t++)
                {
                    var pixels = texts[t].fontSize * m.CanvasScale;
                    Assert.GreaterOrEqual(
                        pixels,
                        FacilityBuildLayout.MinReadablePoints * m.Point * 0.95f,
                        label + " " + texts[t].name + " is too small to read");
                    Assert.IsFalse(texts[t].raycastTarget, texts[t].name + " text takes touches");
                }
            }

            // Only the Build button shows while closed; the HUD shipment card hides while the panel covers the frame.
            Assert.IsTrue(panel.EntryVisible);
            Assert.IsFalse(panel.TrayVisible);
            Assert.IsFalse(panel.CoversHud);
            Assert.IsTrue(panel.OpenList());
            Assert.IsTrue(panel.CoversHud);
            shell.Hud.SetShipmentHidden(panel.CoversHud);
            Assert.IsTrue(shell.Hud.ShipmentHidden);
            Assert.IsTrue(panel.CloseList());
            shell.Hud.SetShipmentHidden(panel.CoversHud);
            Assert.IsFalse(shell.Hud.ShipmentHidden);
        }

        // ---- Demo source ----

        [Test]
        public void DemoSource_IsMarkedDemoAndShowsTheRampAndTheColdRoom()
        {
            var demo = new FacilityDemoBuildSource();
            Assert.IsTrue(demo.IsDemo);
            Assert.IsTrue(demo.IsReady);
            Assert.AreEqual(2, demo.OptionCount, "v3 builds only the extra ramp and the cold room");
            var ramp = demo.GetOption(0);
            var cold = demo.GetOption(1);
            Assert.AreEqual(FacilityBuildTypes.ExtraRamp, ramp.StructureType);
            Assert.AreEqual(FacilityBuildTypes.ColdRoom, cold.StructureType);
            Assert.IsTrue(ramp.CanSelect);
            Assert.IsTrue(cold.CanSelect);
            Assert.AreEqual(1, ramp.NextOrdinal);
            Assert.AreEqual(FacilityDemoBuildSource.DemoRampPrice, ramp.PriceMinor);
            Assert.AreEqual(FacilityDemoBuildSource.DemoColdRoomPrice, cold.PriceMinor);
            Assert.AreEqual("LGC", ramp.Currency);
            Assert.AreEqual(2, ramp.Scale);
            Assert.Greater(ramp.DurationMs, 0L);
            Assert.Greater(cold.DurationMs, 0L);
            Assert.AreEqual(0, ramp.Width, "v3 places structures in fixed slots: no footprint");
            Assert.AreEqual(0, cold.Height);
            Assert.AreEqual(2, ramp.Effects.Length);
            Assert.AreEqual(FacilityBuildTypes.EffectLoadingDocks, ramp.Effects[0].Id);
            Assert.AreEqual("1", ramp.Effects[0].Value);
            Assert.AreEqual(FacilityBuildTypes.EffectQueueSlots, ramp.Effects[1].Id);
            Assert.AreEqual("1", ramp.Effects[1].Value, "one waiting spot per ramp");
            Assert.AreEqual(1, cold.Effects.Length);
            Assert.AreEqual(FacilityBuildTypes.EffectColdRoom, cold.Effects[0].Id);
            Assert.IsFalse(demo.GetOption(5).CanSelect, "out of range is no option");
            Assert.IsFalse(demo.CancelTerms.AdUsable, "ad verification is not available yet");

            Assert.AreEqual(FacilityPlacementValidity.Unknown, demo.PlacementValidity);
            demo.BeginPlacement(FacilityBuildTypes.ColdRoom);
            Assert.AreEqual(FacilityPlacementValidity.Valid, demo.PlacementValidity, "the server assigns the place: always valid");
            var result = default(FacilityBuildResult);
            demo.Place(r => result = r);
            Assert.IsTrue(result.Ok);
            Assert.IsTrue(demo.TryGetConstruction(out var construction));
            Assert.AreEqual(FacilityBuildTypes.ColdRoom, construction.StructureType);
            StringAssert.StartsWith(FacilityDemoBuildSource.DemoStructureIdPrefix, construction.StructureId);
            Assert.IsFalse(construction.IsFinished);

            demo.Place(r => result = r);
            Assert.AreEqual("FACILITY_QUEUE_BUSY", result.ErrorCode);
            demo.ClaimCompletion(r => result = r);
            Assert.AreEqual("CONSTRUCTION_NOT_FINISHED", result.ErrorCode);
            demo.CancelConstruction(true, r => result = r);
            Assert.AreEqual("AD_VERIFICATION_UNAVAILABLE", result.ErrorCode);

            demo.Advance(1f);
            Assert.IsTrue(demo.TryGetConstruction(out construction));
            Assert.AreEqual(cold.DurationMs - 1000, construction.RemainingMs);
            demo.Advance(float.NaN);
            demo.Advance(-3f);
            Assert.IsTrue(demo.TryGetConstruction(out var same));
            Assert.AreEqual(construction.RemainingMs, same.RemainingMs, "bad steps are ignored");
            demo.Advance(7200f);
            Assert.IsTrue(demo.TryGetConstruction(out construction));
            Assert.IsTrue(construction.IsFinished);
            Assert.IsTrue(construction.Claimable);
            demo.CancelConstruction(false, r => result = r);
            Assert.AreEqual("CONSTRUCTION_NOT_ACTIVE", result.ErrorCode, "a finished construction cannot be cancelled");
            demo.ClaimCompletion(r => result = r);
            Assert.IsTrue(result.Ok);
            Assert.IsFalse(demo.TryGetConstruction(out _));
        }

        [Test]
        public void DemoSource_RunsTheBuildFlowEndToEndWithTheDecidedDurations()
        {
            var demo = new FacilityDemoBuildSource();
            Assert.AreEqual(180000L, demo.GetOption(0).DurationMs, "extra ramp tier 1: 3 min");
            Assert.AreEqual(1200000L, demo.GetOption(1).DurationMs, "cold room: 20 min");
            Assert.AreEqual("2480000", demo.GetOption(1).PriceMinor, "cold room: 24,800.00 LGC");
            Assert.IsFalse(demo.TryGetConstructionAnchor(out _), "no anchor while nothing is built");
            Assert.AreEqual(0f, demo.ConstructionProgress);

            long[] tiers = { 180000, 900000, 2700000 };
            string[] prices = { "1550000", "3100000", "4650000" };
            var result = default(FacilityBuildResult);
            for (var tier = 0; tier < tiers.Length; tier++)
            {
                var option = demo.GetOption(0);
                Assert.AreEqual(tier + 1, option.NextOrdinal, "tier " + tier);
                Assert.AreEqual(tiers[tier], option.DurationMs, "tier " + tier);
                Assert.AreEqual(prices[tier], option.PriceMinor, "tier " + tier);
                Assert.IsTrue(option.CanSelect, "tier " + tier);

                demo.BeginPlacement(FacilityBuildTypes.ExtraRamp);
                Assert.AreEqual(FacilityPlacementValidity.Valid, demo.PlacementValidity);
                demo.Place(r => result = r);
                Assert.IsTrue(result.Ok, "the demo never errors on a free queue: " + result.ErrorCode);
                demo.EndPlacement();

                Assert.IsTrue(demo.TryGetConstructionAnchor(out var anchor));
                Assert.AreEqual(demo.Anchor, anchor);
                Assert.AreEqual(0f, demo.ConstructionProgress, 0.0001f);
                demo.Advance(tiers[tier] / 4000f);
                Assert.AreEqual(0.25f, demo.ConstructionProgress, 0.001f);
                demo.Advance(tiers[tier] / 1000f);
                Assert.AreEqual(1f, demo.ConstructionProgress, 0.0001f);
                Assert.IsTrue(demo.TryGetConstruction(out var finished));
                Assert.IsTrue(finished.Claimable);
                demo.ClaimCompletion(r => result = r);
                Assert.IsTrue(result.Ok);
                Assert.AreEqual(tier + 1, demo.RampsBuilt);
                Assert.IsFalse(demo.TryGetConstructionAnchor(out _));
            }

            Assert.IsTrue(demo.GetOption(0).LimitReached, "5 ramps is the limit");
            Assert.IsFalse(demo.GetOption(0).CanSelect);
            demo.BeginPlacement(FacilityBuildTypes.ExtraRamp);
            demo.Place(r => result = r);
            Assert.AreEqual("FACILITY_LIMIT_REACHED", result.ErrorCode);

            demo.BeginPlacement(FacilityBuildTypes.ColdRoom);
            demo.Place(r => result = r);
            Assert.IsTrue(result.Ok);
            demo.Advance(1200f);
            demo.ClaimCompletion(r => result = r);
            Assert.IsTrue(demo.ColdRoomBuilt);
            Assert.IsTrue(demo.GetOption(1).LimitReached, "one cold room");
        }

        [Test]
        public void Panel_HasNoRotateButtonOrRotateIntent()
        {
            var shell = Shell();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var buttons = shell.BuildPanel.GetComponentsInChildren<Button>(true);
            for (var i = 0; i < buttons.Length; i++)
                StringAssert.DoesNotContain("Rotate", buttons[i].name);
            CollectionAssert.DoesNotContain(OpsContent.Keys, "ops.build.rotate");
            Assert.IsNull(typeof(IFacilityBuildSource).GetMethod("RotatePlacement"), "the server assigns the place");
            Assert.IsNull(typeof(FacilityBuildPanel).GetMethod("Rotate"));
            for (var i = 0; i < OpsContent.Lines.Length; i++)
                Assert.AreNotEqual("ops.build.rotate", OpsContent.Lines[i].Key);
        }

        [UnityTest]
        public IEnumerator QueueBusy_SaysAConstructionIsRunningWithItsTimeLeft()
        {
            var shell = Shell();
            shell.Apply(932f, 430f, new Rect(59f, 21f, 814f, 409f));
            var panel = shell.BuildPanel;
            var source = Source();
            source.Options[1] = Option(FacilityBuildTypes.ExtraRamp, "3100000", 900000, 6, 0, 0, false, false,
                Effect(FacilityBuildTypes.EffectLoadingDocks, "1"));
            source.HasConstruction = true;
            source.Construction = new FacilityBuildConstruction("S-1", FacilityBuildTypes.ExtraRamp, 105000, false, "", "LGC", 2);
            panel.Bind(source);
            yield return WaitForCopy(panel);
            var culture = LocaleService.CurrentCulture;
            var template = Copy(OpsContent.ErrorFacilityQueueBusy, 0);
            StringAssert.Contains("in progress", template);
            StringAssert.Contains("{0}", template);

            // In the tray, before any tap: the information line with the time left.
            Assert.IsTrue(panel.OpenList());
            Assert.AreEqual(OpsContent.ErrorFacilityQueueBusy, panel.MessageKey);
            Assert.IsTrue(panel.MessageVisible);
            var expected = string.Format(culture, template, LocalizedFormatting.Duration(TimeSpan.FromSeconds(105), culture));
            Assert.AreEqual(expected, panel.MessageText);
            Assert.AreNotEqual(MapHudPalette.Warn, MessageColor(panel), "information, not an error");
            var message = panel.ScreenRect(panel.transform.Find(FacilityBuildPanel.MessageName) as RectTransform);
            Assert.IsFalse(message.Overlaps(panel.ScreenRect((RectTransform)panel.TrayCloseButton.transform)), "the message never covers the close button");

            // The time follows the construction's countdown.
            source.Construction = new FacilityBuildConstruction("S-1", FacilityBuildTypes.ExtraRamp, 45000, false, "", "LGC", 2);
            panel.Refresh();
            Assert.AreEqual(string.Format(culture, template, LocalizedFormatting.Duration(TimeSpan.FromSeconds(45), culture)), panel.MessageText);

            // The backend refuses a placement while it runs: the same line, now as the error.
            Assert.IsTrue(panel.Select(1));
            Assert.IsTrue(panel.ConfirmPlacement());
            source.Complete(FacilityBuildResult.Failure("FACILITY_QUEUE_BUSY"));
            Assert.AreEqual(OpsContent.ErrorFacilityQueueBusy, panel.MessageKey);
            Assert.AreEqual(string.Format(culture, template, LocalizedFormatting.Duration(TimeSpan.FromSeconds(45), culture)), panel.MessageText);
            // Glass palette (visual identity step 7): an error reads in the warning colour.
            Assert.AreEqual(MapHudPalette.Warn, MessageColor(panel));

            // Every language has its own sentence with the time slot.
            for (var l = 0; l < Locales.Length; l++)
            {
                var copy = Copy(OpsContent.ErrorFacilityQueueBusy, l);
                StringAssert.Contains("{0}", copy, Locales[l]);
                if (l > 0)
                    Assert.AreNotEqual(template, copy, Locales[l] + " has its own copy");
            }

            // Once nothing is being built, the tray carries no line.
            source.HasConstruction = false;
            panel.Tick(FacilityBuildPanel.MessageSeconds + 0.1f);
            Assert.IsTrue(panel.CancelPlacement());
            panel.Refresh();
            Assert.AreEqual(FacilityBuildPanelMode.List, panel.Mode);
            Assert.IsFalse(panel.MessageVisible);
        }

        [Test]
        public void CollectSurfaces_ListsTheVisibleButtonsAndPanels()
        {
            var shell = Shell();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var panel = shell.BuildPanel;
            var into = new Rect[FacilityHud.MaxAvoidRects];
            Assert.AreEqual(0, panel.CollectSurfaces(into), "nothing bound: nothing shows");
            panel.Bind(Source());
            panel.Refresh();
            Assert.AreEqual(1, panel.CollectSurfaces(into), "the Build button");
            Assert.IsTrue(Near(panel.Metrics.Entry, into[0]), into[0] + " vs " + panel.Metrics.Entry);
            Assert.IsTrue(panel.OpenList());
            var n = panel.CollectSurfaces(into);
            Assert.GreaterOrEqual(n, 1);
            var tray = panel.Metrics.Tray;
            var found = false;
            for (var i = 0; i < n; i++)
                found |= Near(into[i], tray);
            Assert.IsTrue(found, "the tray (with its close button) is a surface");
        }

        static bool Near(Rect a, Rect b)
        {
            return Mathf.Abs(a.x - b.x) < 0.5f && Mathf.Abs(a.y - b.y) < 0.5f
                && Mathf.Abs(a.width - b.width) < 0.5f && Mathf.Abs(a.height - b.height) < 0.5f;
        }

        static Color MessageColor(FacilityBuildPanel panel)
        {
            var line = panel.transform.Find(FacilityBuildPanel.MessageName + "/Line");
            return line != null ? line.GetComponent<Text>().color : Color.clear;
        }

        // ---- Cards ----

        [UnityTest]
        public IEnumerator Cards_ShowTheSourceRowsWithLockAndLimitStates()
        {
            var shell = Shell();
            shell.Apply(932f, 430f, new Rect(59f, 21f, 814f, 409f));
            var panel = shell.BuildPanel;
            var source = Source();
            panel.Bind(source);
            yield return WaitForCopy(panel);

            Assert.IsTrue(panel.OpenList());
            Assert.AreEqual(FacilityBuildPanelMode.List, panel.Mode);
            Assert.IsTrue(panel.TrayVisible);
            Assert.IsFalse(panel.EntryVisible);
            Assert.AreEqual(2, panel.CardCount);
            Assert.AreEqual(Copy(OpsContent.BuildTab, 0), panel.TrayTitleText);
            Assert.AreEqual(string.Empty, panel.DemoText, "backend data carries no demo mark");

            var culture = LocaleService.CurrentCulture;
            Assert.AreEqual(Copy(OpsContent.BuildStructureColdRoom, 0), panel.CardName(0));
            Assert.AreEqual(string.Empty, panel.CardFootprint(0), "no footprint in v3");
            Assert.AreEqual(LocalizedFormatting.Money(24800.00m, "LGC", culture), panel.CardPrice(0));
            Assert.AreEqual(
                LocalizedFormatting.Duration(TimeSpan.FromMinutes(30), culture),
                panel.CardTime(0));
            Assert.AreEqual(Copy(OpsContent.BuildEffectColdRoom, 0), panel.CardEffect(0, 0), "a yes/no effect has no number");
            Assert.AreEqual(string.Empty, panel.CardEffect(0, 1));
            Assert.AreEqual(string.Empty, panel.CardStatus(0), "real data has no demo or lock line");
            Assert.IsTrue(panel.CardInteractable(0));
            Assert.IsFalse(panel.CardLockShown(0));

            Assert.AreEqual(Copy(OpsContent.BuildStructureExtraRamp, 0), panel.CardName(1));
            Assert.AreEqual(FacilityBuildPanel.Format(Copy(OpsContent.BuildEffectLoadingDocks, 0), "1"), panel.CardEffect(1, 0));
            Assert.AreEqual(FacilityBuildPanel.Format(Copy(OpsContent.BuildEffectQueueSlots, 0), "1"), panel.CardEffect(1, 1));
            Assert.AreEqual("+1 ramp", panel.CardEffect(1, 0));
            Assert.AreEqual("+1 waiting spot", panel.CardEffect(1, 1));
            Assert.AreEqual(FacilityBuildPanel.Format(Copy(OpsContent.BuildLocked, 0), "6"), panel.CardStatus(1));
            Assert.IsFalse(panel.CardInteractable(1), "a locked structure cannot be picked");
            Assert.IsTrue(panel.CardLockShown(1));

            Assert.IsFalse(panel.Select(1));
            panel.CardButton(1).onClick.Invoke();
            Assert.AreEqual(FacilityBuildPanelMode.List, panel.Mode);
            Assert.AreEqual(0, source.BeginCalls);

            // A new state from the source rewrites the cards: the ramp unlocks.
            source.Options[1] = Option(FacilityBuildTypes.ExtraRamp, "1550000", 600000, 3, 0, 0, false, false,
                Effect(FacilityBuildTypes.EffectLoadingDocks, "1"), Effect(FacilityBuildTypes.EffectQueueSlots, "1"));
            panel.Refresh();
            Assert.IsTrue(panel.CardInteractable(1));
            Assert.AreEqual(string.Empty, panel.CardStatus(1));
            Assert.IsFalse(panel.CardLockShown(1));

            // Five ramps: the backend says the limit is reached; no next price.
            source.Options[1] = Option(FacilityBuildTypes.ExtraRamp, string.Empty, 0, 0, 0, 0, false, true);
            panel.Refresh();
            Assert.AreEqual(Copy(OpsContent.BuildLimitReached, 0), panel.CardStatus(1));
            Assert.AreEqual(LocalizedFormatting.Missing, panel.CardPrice(1), "a full structure has no next price");
            Assert.IsFalse(panel.CardInteractable(1), "a full structure cannot be picked");
            Assert.IsFalse(panel.CardLockShown(1));
            Assert.IsFalse(panel.Select(1));

            source.Ready = false;
            panel.Refresh();
            Assert.AreEqual(0, panel.CardCount);
            Assert.IsTrue(panel.TrayEmptyVisible);

            panel.TrayCloseButton.onClick.Invoke();
            Assert.AreEqual(FacilityBuildPanelMode.Closed, panel.Mode);
            Assert.IsTrue(panel.EntryVisible);
            AssertNoRawKeys(panel);
        }

        [UnityTest]
        public IEnumerator Demo_IsMarkedInTheTrayInEveryLanguage()
        {
            var shell = Shell();
            shell.Apply(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f));
            var panel = shell.BuildPanel;
            panel.BindDemo();
            yield return WaitForCopy(panel);
            Assert.IsTrue(panel.OpenList());
            for (var l = 0; l < Locales.Length; l++)
            {
                if (LocaleService.IsReady)
                    LocaleService.TrySelect(Locales[l]);
                var expected = Copy(OpsContent.BuildOpen, l);
                var title = Copy(OpsContent.BuildTab, l);
                for (var frame = 0; frame < 300 && panel.TrayTitleText != title; frame++)
                {
                    // Edit mode has no locale event (OnEnable does not run): Apply rewrites the copy.
                    shell.Apply(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f));
                    if (panel.TrayTitleText != title)
                        yield return null;
                }

                Assert.AreEqual(title, panel.TrayTitleText, Locales[l]);
                Assert.AreEqual(Copy(OpsContent.BuildDemo, l), panel.DemoText, Locales[l]);
                Assert.AreEqual(Copy(OpsContent.BuildStructureExtraRamp, l), panel.CardName(0), Locales[l]);
                Assert.AreEqual(Copy(OpsContent.BuildStructureColdRoom, l), panel.CardName(1), Locales[l]);
                Assert.AreEqual(Copy(OpsContent.BuildDemoValue, l), panel.CardStatus(0), Locales[l] + " demo values are marked");
                Assert.AreEqual(Copy(OpsContent.BuildDemoValue, l), panel.CardStatus(1), Locales[l]);
                Assert.IsNotEmpty(expected);
                AssertNoRawKeys(panel);
            }
        }

        [UnityTest]
        public IEnumerator DepotBonus_ReadsWholeOnEveryCard_InEveryLanguage_OnTheSmallestPhone()
        {
            var shell = Shell();
            var safe = new Rect(47f, 21f, 750f, 369f);
            shell.Apply(844f, 390f, safe);
            var panel = shell.BuildPanel;
            panel.BindDemo();
            yield return WaitForCopy(panel);
            Assert.IsTrue(panel.OpenList());
            var expected = new[]
            {
                new[] { "Warehouse bonus 15% → 17%", "Cold cargo bonus 5% → 7%", "Cold cargo bonus 5% → 15%" },
                new[] { "Depo bonusu %15 → %17", "Soğuk yük bonusu %5 → %7", "Soğuk yük bonusu %5 → %15" },
                new[] { "Lagerbonus 15 % → 17 %", "Kühlfracht-Bonus 5 % → 7 %", "Kühlfracht-Bonus 5 % → 15 %" }
            };
            for (var l = 0; l < Locales.Length; l++)
            {
                if (LocaleService.IsReady)
                    LocaleService.TrySelect(Locales[l]);
                var title = Copy(OpsContent.BuildTab, l);
                for (var frame = 0; frame < 300 && panel.TrayTitleText != title; frame++)
                {
                    shell.Apply(844f, 390f, safe);
                    if (panel.TrayTitleText != title)
                        yield return null;
                }

                var shown = new[] { panel.CardEffect(0, 1), panel.CardEffect(0, 2), panel.CardEffect(1, 0) };
                for (var i = 0; i < shown.Length; i++)
                    Assert.AreEqual(expected[l][i], shown[i].Replace('\u00A0', ' ').Replace('\u202F', ' '), Locales[l]);
                StringAssert.DoesNotContain("…", panel.CardEffect(0, 0), Locales[l]);
                Assert.AreEqual(string.Empty, panel.CardEffect(1, 1), Locales[l] + " the card's title says what it is, no second time");
                Assert.AreEqual(Copy(OpsContent.BuildDepotBonusNote, l), panel.TrayNoteText, "whole, " + Locales[l]);
            }
        }

        [UnityTest]
        public IEnumerator Demo_CardsShowWithoutABackend()
        {
            var shell = Shell();
            shell.Apply(932f, 430f, new Rect(59f, 21f, 814f, 409f));
            var panel = shell.BuildPanel;
            shell.BindSourceIfUnbound();
            yield return WaitForCopy(panel);

            Assert.IsTrue(panel.ShowsDemo);
            Assert.IsTrue(panel.OpenList());
            Assert.AreEqual(2, panel.CardCount, "the tray is never empty in demo mode");
            Assert.IsFalse(panel.TrayEmptyVisible);
            Assert.AreEqual(Copy(OpsContent.BuildDemo, 0), panel.DemoText);
            var culture = LocaleService.CurrentCulture;
            Assert.AreEqual(Copy(OpsContent.BuildStructureExtraRamp, 0), panel.CardName(0));
            Assert.AreEqual(LocalizedFormatting.Money(15500.00m, "LGC", culture), panel.CardPrice(0));
            Assert.AreEqual(
                LocalizedFormatting.Duration(TimeSpan.FromMinutes(3), culture),
                panel.CardTime(0));
            Assert.AreEqual("+1 ramp · +1 waiting spot", panel.CardEffect(0, 0));
            Assert.AreEqual("Warehouse bonus 15% → 17%", panel.CardEffect(0, 1));
            Assert.AreEqual("Cold cargo bonus 5% → 7%", panel.CardEffect(0, 2));
            Assert.AreEqual(Copy(OpsContent.BuildDemoValue, 0), panel.CardStatus(0));
            Assert.AreEqual(Copy(OpsContent.BuildStructureColdRoom, 0), panel.CardName(1));
            Assert.AreEqual(LocalizedFormatting.Money(24800.00m, "LGC", culture), panel.CardPrice(1));
            Assert.AreEqual("Cold cargo bonus 5% → 15%", panel.CardEffect(1, 0), "a cold room leaves the bonus of normal loads alone");
            Assert.AreEqual(string.Empty, panel.CardEffect(1, 1));
            Assert.AreEqual(Copy(OpsContent.BuildDemoValue, 0), panel.CardStatus(1));
            Assert.IsTrue(panel.CardInteractable(0));
            Assert.IsTrue(panel.CardInteractable(1));
            AssertNoRawKeys(panel);
        }

        [UnityTest]
        public IEnumerator Demo_StandsInUntilTheRealSourceIsReadyThenStepsAside()
        {
            var shell = Shell();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var panel = shell.BuildPanel;
            var source = Source();
            source.Ready = false;
            panel.Bind(source, true);
            yield return WaitForCopy(panel);

            Assert.AreSame(source, panel.Source, "the real source stays bound");
            Assert.IsTrue(panel.ShowsDemoFallback);
            Assert.IsTrue(panel.ShowsDemo);
            Assert.IsNotNull(panel.Demo);
            Assert.IsTrue(panel.OpenList());
            Assert.AreEqual(2, panel.CardCount);
            Assert.AreEqual(Copy(OpsContent.BuildDemo, 0), panel.DemoText);
            Assert.AreEqual(Copy(OpsContent.BuildStructureExtraRamp, 0), panel.CardName(0));

            // A demo placement never reaches the real source.
            panel.CardButton(1).onClick.Invoke();
            Assert.AreEqual(FacilityBuildPanelMode.Placing, panel.Mode);
            Assert.AreEqual(0, source.BeginCalls);
            Assert.AreEqual(FacilityBuildTypes.ColdRoom, panel.Demo.PlacingType);
            Assert.IsTrue(panel.CancelPlacement());

            // The first ready read switches to the real data.
            source.Ready = true;
            panel.Refresh();
            Assert.IsFalse(panel.ShowsDemoFallback);
            Assert.IsFalse(panel.ShowsDemo);
            Assert.IsNull(panel.Demo);
            Assert.AreEqual(FacilityBuildPanelMode.Closed, panel.Mode, "the switch closes the tray");
            Assert.IsTrue(panel.OpenList());
            Assert.AreEqual(string.Empty, panel.DemoText);
            Assert.AreEqual(Copy(OpsContent.BuildStructureColdRoom, 0), panel.CardName(0));
            Assert.AreEqual(string.Empty, panel.CardStatus(0));

            // A later re-read (not ready for a moment) does not bring the demo back.
            source.Ready = false;
            panel.Refresh();
            Assert.IsFalse(panel.ShowsDemo);
            Assert.AreEqual(0, panel.CardCount);
            Assert.IsTrue(panel.TrayEmptyVisible);

            // Without the flag a not-ready source stays empty, as before.
            var plain = Source();
            plain.Ready = false;
            panel.Bind(plain);
            Assert.IsFalse(panel.ShowsDemo);
            Assert.IsTrue(panel.OpenList());
            Assert.AreEqual(0, panel.CardCount);
            AssertNoRawKeys(panel);
        }

        /// <summary>Day 9 analytics: Place on a valid spot reports build_place_intent with the structure type.</summary>
        [UnityTest]
        public IEnumerator Place_ReportsBuildPlaceIntent()
        {
            var sink = AppAnalytics.InstallDebugForTests();
            try
            {
                var shell = Shell();
                shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                var panel = shell.BuildPanel;
                var source = Source();
                source.Ready = false;
                panel.Bind(source, true);
                yield return WaitForCopy(panel);

                Assert.IsTrue(panel.OpenList());
                panel.CardButton(0).onClick.Invoke();
                Assert.AreEqual(0, sink.CountOf(AnalyticsNames.BuildPlaceIntent), "choosing a card is not the intent");
                Assert.IsTrue(panel.ConfirmPlacement());
                Assert.AreEqual(1, sink.CountOf(AnalyticsNames.BuildPlaceIntent));
                Assert.IsFalse(string.IsNullOrEmpty(sink.Last.Text(AnalyticsKeys.StructureType)), "read before the demo cleared it");
                Assert.AreEqual(1, sink.Last.Number(AnalyticsKeys.Demo));
            }
            finally
            {
                AppAnalytics.Restore();
            }
        }

        [UnityTest]
        public IEnumerator Demo_ConstructionDoesNotFollowIntoTheRealData()
        {
            var shell = Shell();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var panel = shell.BuildPanel;
            var source = Source();
            source.Ready = false;
            panel.Bind(source, true);
            yield return WaitForCopy(panel);

            Assert.IsTrue(panel.ShowsDemoFallback);
            Assert.IsTrue(panel.OpenList());
            panel.CardButton(0).onClick.Invoke();
            Assert.IsTrue(panel.ConfirmPlacement(), "the demo places on an unrotated ghost");
            Assert.IsFalse(panel.Pending, "the demo answers at once");
            Assert.IsTrue(panel.Demo.TryGetConstruction(out _));
            Assert.IsTrue(panel.ChipVisible);
            Assert.AreEqual(0, source.PlaceCalls, "nothing reaches the real source");

            source.Ready = true;
            panel.Refresh();
            Assert.IsFalse(panel.ShowsDemo);
            Assert.IsFalse(panel.ChipVisible, "the demo construction does not follow into the real data");
            Assert.AreEqual(0, source.PlaceCalls);
        }

        // ---- Placement ----

        [UnityTest]
        public IEnumerator Placement_ShowsValidityColoursAndOnlyPlacesOnAValidSpot()
        {
            var shell = Shell();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var panel = shell.BuildPanel;
            var source = Source();
            panel.Bind(source);
            yield return WaitForCopy(panel);

            Assert.IsTrue(panel.OpenList());
            panel.CardButton(0).onClick.Invoke();
            Assert.AreEqual(FacilityBuildPanelMode.Placing, panel.Mode);
            Assert.AreEqual(1, source.BeginCalls);
            Assert.AreEqual(FacilityBuildTypes.ColdRoom, source.BeganType);
            Assert.IsTrue(panel.BarVisible);
            Assert.IsFalse(panel.TrayVisible);
            Assert.AreEqual(Copy(OpsContent.BuildStructureColdRoom, 0), panel.BarNameText);

            source.Validity = FacilityPlacementValidity.Valid;
            panel.Refresh();
            Assert.AreEqual(Copy(OpsContent.BuildValid, 0), panel.ValidityText);
            // Glass palette (visual identity step 7): a valid spot is cyan, like its frame on the plot; an invalid one the warning colour.
            Assert.AreEqual(MapHudPalette.Cyan, panel.ValidityColor);
            Assert.IsTrue(panel.PlaceInteractable);

            source.Validity = FacilityPlacementValidity.Invalid;
            panel.Refresh();
            Assert.AreEqual(Copy(OpsContent.BuildInvalid, 0), panel.ValidityText);
            Assert.AreEqual(MapHudPalette.Warn, panel.ValidityColor);
            Assert.IsFalse(panel.PlaceInteractable, "no Place on a red spot");
            Assert.IsFalse(panel.ConfirmPlacement());
            Assert.AreEqual(0, source.PlaceCalls);

            source.Validity = FacilityPlacementValidity.Unknown;
            panel.Refresh();
            Assert.AreEqual(Copy(OpsContent.BuildChooseSpot, 0), panel.ValidityText);
            Assert.IsFalse(panel.PlaceInteractable);

            panel.CancelButton.onClick.Invoke();
            Assert.AreEqual(FacilityBuildPanelMode.List, panel.Mode);
            Assert.AreEqual(1, source.EndCalls);
            Assert.AreEqual(0, source.PlaceCalls, "İptal sends no intent");
        }

        [UnityTest]
        public IEnumerator Place_SendsExactlyOneIntentAndShowsTheErrorCopy()
        {
            var shell = Shell();
            shell.Apply(932f, 430f, new Rect(59f, 21f, 814f, 409f));
            var panel = shell.BuildPanel;
            var source = Source();
            panel.Bind(source);
            yield return WaitForCopy(panel);

            panel.EntryButton.onClick.Invoke();
            Assert.IsTrue(panel.Select(0));
            source.Validity = FacilityPlacementValidity.Valid;
            panel.Refresh();

            panel.PlaceButton.onClick.Invoke();
            Assert.AreEqual(1, source.PlaceCalls);
            Assert.IsTrue(panel.Pending);
            Assert.IsFalse(panel.PlaceInteractable, "Place is disabled while the intent is on its way");
            panel.PlaceButton.onClick.Invoke();
            Assert.IsFalse(panel.ConfirmPlacement());
            Assert.IsFalse(panel.CancelPlacement());
            Assert.AreEqual(1, source.PlaceCalls, "a second tap sends nothing");
            Assert.AreEqual(OpsContent.BuildBusy, panel.MessageKey);
            Assert.AreEqual(Copy(OpsContent.BuildBusy, 0), panel.MessageText);

            source.Complete(FacilityBuildResult.Failure("FACILITY_QUEUE_BUSY"));
            Assert.IsFalse(panel.Pending);
            Assert.AreEqual(FacilityBuildPanelMode.Placing, panel.Mode, "a failed placement keeps the ghost");
            Assert.AreEqual("errors.facility_queue_busy", panel.MessageKey);
            // No construction is known to this source: the time reads as missing, never as a raw {0}.
            Assert.AreEqual(string.Format(Copy(OpsContent.ErrorFacilityQueueBusy, 0), LocalizedFormatting.Missing), panel.MessageText);
            StringAssert.DoesNotContain("{0}", panel.MessageText);
            Assert.AreEqual(1, source.PlaceCalls, "nothing is retried");

            // A second reply to the same request changes nothing.
            source.Repeat(FacilityBuildResult.Success);
            Assert.AreEqual(FacilityBuildPanelMode.Placing, panel.Mode);
            Assert.AreEqual(0, source.EndCalls);

            // The error line fades after a while.
            panel.Tick(FacilityBuildPanel.MessageSeconds + 0.1f);
            Assert.IsFalse(panel.MessageVisible);

            // Unknown codes fall back to the general line.
            Assert.IsTrue(panel.ConfirmPlacement());
            source.Complete(FacilityBuildResult.Failure("UNKNOWN_TEST_CODE"));
            Assert.AreEqual("errors.unknown_test_code", panel.MessageKey);
            Assert.AreEqual(Copy(OpsContent.BuildError, 0), panel.MessageText);

            // The player tries again by hand: a new intent, then success closes the panel.
            Assert.IsTrue(panel.ConfirmPlacement());
            Assert.AreEqual(3, source.PlaceCalls);
            source.Complete(FacilityBuildResult.Success);
            Assert.AreEqual(FacilityBuildPanelMode.Closed, panel.Mode);
            Assert.AreEqual(1, source.EndCalls);
            Assert.IsFalse(panel.MessageVisible);
            Assert.IsTrue(panel.EntryVisible);
            AssertNoRawKeys(panel);
        }

        [Test]
        public void Bind_IgnoresARepliesFromTheReplacedSource()
        {
            var shell = Shell();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var panel = shell.BuildPanel;
            var first = Source();
            panel.Bind(first);
            Assert.IsTrue(panel.OpenList());
            Assert.IsTrue(panel.Select(0));
            Assert.IsTrue(panel.ConfirmPlacement());
            Assert.IsTrue(panel.Pending);

            var second = Source();
            panel.Bind(second);
            Assert.AreSame(second, panel.Source);
            Assert.IsFalse(panel.Pending);
            Assert.AreEqual(FacilityBuildPanelMode.Closed, panel.Mode);
            Assert.AreEqual(1, first.EndCalls, "the old ghost is put away");

            first.Complete(FacilityBuildResult.Failure("FACILITY_STALE"));
            Assert.AreEqual(string.Empty, panel.MessageKey, "a late reply from the old source is ignored");
            Assert.AreEqual(FacilityBuildPanelMode.Closed, panel.Mode);
        }

        // ---- Construction, cancel and claim ----

        [UnityTest]
        public IEnumerator Cancel_ConfirmsTheRefundHidesTheAdAndSendsOneIntent()
        {
            var shell = Shell();
            shell.Apply(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f));
            var panel = shell.BuildPanel;
            var source = Source();
            source.HasConstruction = true;
            source.Construction = new FacilityBuildConstruction("S-1", FacilityBuildTypes.ExtraRamp, 125000, false, string.Empty, "LGC", 2);
            source.Terms = new FacilityBuildCancelTerms(5000, 10000, false, 0);
            panel.Bind(source);
            yield return WaitForCopy(panel);

            var culture = LocaleService.CurrentCulture;
            Assert.IsTrue(panel.ChipVisible);
            Assert.IsTrue(panel.EntryVisible);
            Assert.AreEqual(Copy(OpsContent.BuildStructureExtraRamp, 0), panel.ChipTitleText);
            Assert.AreEqual(
                FacilityBuildPanel.Format(Copy(OpsContent.BuildRemaining, 0), LocalizedFormatting.Duration(TimeSpan.FromSeconds(125), culture)),
                panel.ChipValueText);
            Assert.IsTrue(panel.ChipCancelVisible);
            Assert.IsFalse(panel.ClaimVisible);
            Assert.IsFalse(panel.Claim(), "nothing to claim yet");

            // The remaining time follows the source.
            source.Construction = new FacilityBuildConstruction("S-1", FacilityBuildTypes.ExtraRamp, 59001, false, string.Empty, "LGC", 2);
            panel.Refresh();
            Assert.AreEqual(
                FacilityBuildPanel.Format(Copy(OpsContent.BuildRemaining, 0), LocalizedFormatting.Duration(TimeSpan.FromSeconds(60), culture)),
                panel.ChipValueText);

            panel.ChipCancelButton.onClick.Invoke();
            Assert.AreEqual(FacilityBuildPanelMode.Confirm, panel.Mode);
            Assert.IsTrue(panel.ConfirmVisible);
            Assert.IsFalse(panel.ChipVisible);
            var half = FacilityBuildPanel.Percent(5000, culture);
            var full = FacilityBuildPanel.Percent(10000, culture);
            Assert.AreEqual(Copy(OpsContent.BuildConfirmTitle, 0), panel.ConfirmTitleText);
            Assert.AreEqual(FacilityBuildPanel.Format(Copy(OpsContent.BuildConfirmRefund, 0), half), panel.ConfirmBodyText);
            Assert.AreEqual(FacilityBuildPanel.Format(Copy(OpsContent.BuildConfirmCancel, 0), half), panel.ConfirmCancelText);
            // v2.0 hides every rewarded-ad option (UiFeatures.RewardedAds): no ad button, no ad note.
            Assert.IsFalse(UiFeatures.RewardedAds);
            Assert.IsFalse(panel.AdVisible, "the ad option is hidden in v2.0");
            Assert.AreEqual(string.Empty, panel.ConfirmAdText);
            Assert.AreEqual(string.Empty, panel.ConfirmNoteText);
            Assert.IsFalse(panel.AdInteractable);
            Assert.IsFalse(panel.ConfirmCancelWithAd());
            Assert.IsFalse(full.Length == 0);
            panel.ConfirmAdButton.onClick.Invoke();
            Assert.AreEqual(0, source.CancelCalls);

            panel.ConfirmKeepButton.onClick.Invoke();
            Assert.AreEqual(FacilityBuildPanelMode.Closed, panel.Mode);
            Assert.AreEqual(0, source.CancelCalls, "keep building sends nothing");

            Assert.IsTrue(panel.OpenCancelConfirm());
            // Visual identity step 7: the question sits on an opaque plate, nothing of the yard shows through it.
            var back = panel.transform.Find(FacilityBuildPanel.ConfirmName + "/Back");
            Assert.IsNotNull(back, "the confirm's back plate");
            Assert.AreEqual(1f, back.GetComponent<UnityEngine.UI.Graphic>().color.a, 1e-4f, "opaque");
            var tray = panel.transform.Find(FacilityBuildPanel.TrayName + "/Fill");
            Assert.AreEqual(FacilityStaffPanel.PanelGlass, tray.GetComponent<UnityEngine.UI.Graphic>().color, "the tray is as full as the staff panel");
            panel.ConfirmCancelButton.onClick.Invoke();
            panel.ConfirmCancelButton.onClick.Invoke();
            Assert.IsFalse(panel.ConfirmCancel());
            Assert.AreEqual(1, source.CancelCalls, "exactly one cancel intent");
            Assert.IsFalse(source.LastWithAd);
            Assert.IsTrue(panel.Pending);
            Assert.AreEqual(FacilityBuildPanelMode.Confirm, panel.Mode, "the confirm stays while the reply is on its way");

            source.Complete(FacilityBuildResult.Failure("CONSTRUCTION_NOT_ACTIVE"));
            Assert.AreEqual(FacilityBuildPanelMode.Closed, panel.Mode);
            Assert.AreEqual("errors.construction_not_active", panel.MessageKey);
            Assert.AreEqual(Copy(OpsContent.ErrorConstructionNotActive, 0), panel.MessageText);
            Assert.AreEqual(1, source.CancelCalls);

            // With a backend-stated refund amount the confirm shows it too.
            source.Construction = new FacilityBuildConstruction("S-1", FacilityBuildTypes.ExtraRamp, 59001, false, "775000", "LGC", 2);
            panel.Refresh();
            Assert.IsTrue(panel.OpenCancelConfirm());
            StringAssert.Contains(LocalizedFormatting.Money(7750.00m, "LGC", culture), panel.ConfirmBodyText);
            Assert.IsTrue(panel.KeepBuilding());
            AssertNoRawKeys(panel);
        }

        [UnityTest]
        public IEnumerator Cancel_WithAnAdSendsOneAdIntentAndShowsTheLimitCopy()
        {
            // Only with the rewarded-ad switch on (v2.1); v2.0 keeps it off.
            UiFeatures.RewardedAds = true;
            try
            {
                var inner = CancelWithAd();
                while (inner.MoveNext())
                    yield return inner.Current;
            }
            finally
            {
                UiFeatures.RewardedAds = false;
            }
        }

        [UnityTest]
        public IEnumerator Cancel_WithAdsOn_GreysTheAdWhileVerificationIsUnavailable()
        {
            UiFeatures.RewardedAds = true;
            try
            {
                var shell = Shell();
                shell.Apply(2868f, 1320f, new Rect(186f, 60f, 2496f, 1200f));
                var panel = shell.BuildPanel;
                var source = Source();
                source.HasConstruction = true;
                source.Construction = new FacilityBuildConstruction("S-1", FacilityBuildTypes.ExtraRamp, 125000, false, string.Empty, "LGC", 2);
                source.Terms = new FacilityBuildCancelTerms(5000, 10000, false, 0);
                panel.Bind(source);
                yield return WaitForCopy(panel);

                Assert.IsTrue(panel.OpenCancelConfirm());
                var full = FacilityBuildPanel.Percent(10000, LocaleService.CurrentCulture);
                Assert.IsTrue(panel.AdVisible);
                Assert.AreEqual(FacilityBuildPanel.Format(Copy(OpsContent.BuildConfirmAd, 0), full), panel.ConfirmAdText);
                Assert.AreEqual(Copy(OpsContent.BuildConfirmAdUnavailable, 0), panel.ConfirmNoteText);
                Assert.IsFalse(panel.AdInteractable, "the ad option is greyed out while verification is unavailable");
                Assert.IsFalse(panel.ConfirmCancelWithAd());
                panel.ConfirmAdButton.onClick.Invoke();
                Assert.AreEqual(0, source.CancelCalls);
            }
            finally
            {
                UiFeatures.RewardedAds = false;
            }
        }

        IEnumerator CancelWithAd()
        {
            var shell = Shell();
            shell.Apply(932f, 430f, new Rect(59f, 21f, 814f, 409f));
            var panel = shell.BuildPanel;
            var source = Source();
            source.HasConstruction = true;
            source.Construction = new FacilityBuildConstruction("S-2", FacilityBuildTypes.ColdRoom, 30000, false, string.Empty, "LGC", 2);
            source.Terms = new FacilityBuildCancelTerms(5000, 10000, true, 2);
            panel.Bind(source);
            yield return WaitForCopy(panel);

            Assert.IsTrue(panel.OpenCancelConfirm());
            Assert.IsTrue(panel.AdInteractable);
            Assert.AreEqual(
                FacilityBuildPanel.Format(Copy(OpsContent.BuildConfirmAdRemaining, 0), "2"),
                panel.ConfirmNoteText);
            panel.ConfirmAdButton.onClick.Invoke();
            panel.ConfirmAdButton.onClick.Invoke();
            Assert.AreEqual(1, source.CancelCalls);
            Assert.IsTrue(source.LastWithAd);
            source.Complete(FacilityBuildResult.Failure("AD_REFUND_LIMIT_REACHED"));
            Assert.AreEqual(OpsContent.ErrorAdRefundLimitReached, panel.MessageKey);
            Assert.AreEqual(Copy(OpsContent.ErrorAdRefundLimitReached, 0), panel.MessageText);
            Assert.AreEqual(1, source.CancelCalls, "no silent fall back to the plain refund");

            // The confirm closes by itself when the construction is gone.
            Assert.IsTrue(panel.OpenCancelConfirm());
            source.HasConstruction = false;
            panel.Refresh();
            Assert.AreEqual(FacilityBuildPanelMode.Closed, panel.Mode);
            Assert.IsFalse(panel.ChipVisible);
        }

        [UnityTest]
        public IEnumerator Claim_ShowsWhenFinishedAndSendsOneIntent()
        {
            var shell = Shell();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var panel = shell.BuildPanel;
            var source = Source();
            source.HasConstruction = true;
            source.Construction = new FacilityBuildConstruction("S-3", FacilityBuildTypes.ExtraRamp, 0, true, string.Empty, "LGC", 2);
            panel.Bind(source);
            yield return WaitForCopy(panel);

            Assert.IsTrue(panel.ChipVisible);
            Assert.IsTrue(panel.ClaimVisible);
            Assert.IsFalse(panel.ChipCancelVisible, "a finished construction cannot be cancelled");
            Assert.IsFalse(panel.OpenCancelConfirm());
            Assert.AreEqual(Copy(OpsContent.BuildFinished, 0), panel.ChipValueText);

            panel.ClaimButton.onClick.Invoke();
            panel.ClaimButton.onClick.Invoke();
            Assert.IsFalse(panel.Claim());
            Assert.AreEqual(1, source.ClaimCalls, "exactly one claim intent");
            source.Complete(FacilityBuildResult.Failure("CONSTRUCTION_NOT_FINISHED"));
            Assert.AreEqual("errors.construction_not_finished", panel.MessageKey);
            Assert.AreEqual(Copy(OpsContent.ErrorConstructionNotFinished, 0), panel.MessageText);

            Assert.IsTrue(panel.Claim());
            source.Complete(FacilityBuildResult.Success);
            Assert.AreEqual(2, source.ClaimCalls);
            Assert.IsFalse(panel.MessageVisible);
            source.HasConstruction = false;
            panel.Refresh();
            Assert.IsFalse(panel.ChipVisible);
        }

        [UnityTest]
        public IEnumerator Claim_UnderLiveHold_SaysCommandsAreOffNotGeneric()
        {
            var shell = Shell();
            shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            var panel = shell.BuildPanel;
            var source = Source();
            source.HasConstruction = true;
            source.Construction = new FacilityBuildConstruction("S-3", FacilityBuildTypes.ExtraRamp, 0, true, string.Empty, "LGC", 2);
            panel.Bind(source);
            yield return WaitForCopy(panel);

            Assert.IsTrue(panel.Claim());
            source.Complete(FacilityBuildResult.Failure("LIVE_HOLD"));
            Assert.AreEqual(OpsContent.ErrorLiveHold, panel.MessageKey);
            Assert.AreEqual(Copy(OpsContent.ErrorLiveHold, 0), panel.MessageText);
            Assert.AreNotEqual(Copy(OpsContent.BuildError, 0), panel.MessageText);
            Assert.AreEqual(1, source.ClaimCalls, "never retried");

            // Place and cancel read the same result.MessageKey path (LiveHoldMessageTests covers the key).
        }

        // ---- Keys ----

        [Test]
        public void BuildKeys_ExistInEnglishTurkishAndGerman()
        {
            MapSceneSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.IsNotNull(collection);
            for (var k = 0; k < BuildKeys.Length; k++)
            {
                var key = BuildKeys[k];
                CollectionAssert.Contains(OpsContent.Keys, key);
                for (var l = 0; l < Locales.Length; l++)
                {
                    var value = Value(collection, Locales[l], key);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value), key + " " + Locales[l]);
                    Assert.AreNotEqual(key, value, key + " " + Locales[l]);
                    Assert.AreEqual(Copy(key, l), value, key + " " + Locales[l]);
                }
            }

            for (var k = 0; k < TemplateKeys.Length; k++)
            {
                for (var l = 0; l < Locales.Length; l++)
                {
                    var copy = Copy(TemplateKeys[k], l);
                    StringAssert.Contains("{0}", copy, TemplateKeys[k] + " " + Locales[l]);
                    Assert.AreNotEqual(copy, FacilityBuildPanel.Format(copy, "7"), TemplateKeys[k] + " " + Locales[l] + " formats");
                }
            }

            Assert.AreEqual("Yerleştir", Value(collection, LocaleCodes.Turkish, OpsContent.BuildPlace));
            Assert.AreEqual("İptal", Value(collection, LocaleCodes.Turkish, OpsContent.BuildCancel));
            Assert.AreEqual("İnşa", Value(collection, LocaleCodes.Turkish, OpsContent.BuildOpen));
            Assert.AreEqual("Platzieren", Value(collection, LocaleCodes.German, OpsContent.BuildPlace));
        }

        [Test]
        public void StructureAndEffectIds_HaveKeysAndIcons()
        {
            string[] types = { FacilityBuildTypes.ExtraRamp, FacilityBuildTypes.ColdRoom };
            for (var i = 0; i < types.Length; i++)
            {
                StringAssert.StartsWith("ops.build.structure.", FacilityBuildTypes.NameKey(types[i]));
                Assert.IsFalse(string.IsNullOrEmpty(FacilityBuildTypes.Icon(types[i])));
                Assert.IsNotNull(UiIcons.Get(FacilityBuildTypes.Icon(types[i])), types[i] + " icon file");
            }

            Assert.AreEqual("extra_ramp", FacilityBuildTypes.ExtraRamp);
            Assert.AreEqual("cold_room", FacilityBuildTypes.ColdRoom);
            Assert.AreEqual(UiIcons.ColdChain, FacilityBuildTypes.Icon(FacilityBuildTypes.ColdRoom));
            Assert.AreEqual(string.Empty, FacilityBuildTypes.NameKey("castle"));
            Assert.AreEqual(string.Empty, FacilityBuildTypes.NameKey("waiting_area"), "removed in v3");
            Assert.AreEqual(string.Empty, FacilityBuildTypes.NameKey("storage_section"), "removed in v3");
            CollectionAssert.DoesNotContain(OpsContent.Keys, "ops.build.structure.waiting_area");
            CollectionAssert.DoesNotContain(OpsContent.Keys, "ops.build.structure.storage_section");

            Assert.AreEqual("loadingDocks", FacilityBuildTypes.EffectLoadingDocks);
            Assert.AreEqual("queueSlots", FacilityBuildTypes.EffectQueueSlots);
            Assert.AreEqual("coldRoom", FacilityBuildTypes.EffectColdRoom);
            Assert.AreEqual(OpsContent.BuildEffectLoadingDocks, FacilityBuildTypes.EffectKey(FacilityBuildTypes.EffectLoadingDocks));
            Assert.AreEqual(OpsContent.BuildEffectQueueSlots, FacilityBuildTypes.EffectKey(FacilityBuildTypes.EffectQueueSlots));
            Assert.AreEqual(OpsContent.BuildEffectColdRoom, FacilityBuildTypes.EffectKey(FacilityBuildTypes.EffectColdRoom));
            Assert.AreEqual("+1 ramp", FacilityBuildPanel.Format(Copy(OpsContent.BuildEffectLoadingDocks, 0), "1"));
            Assert.AreEqual("+1 waiting spot", FacilityBuildPanel.Format(Copy(OpsContent.BuildEffectQueueSlots, 0), "1"));
            Assert.AreEqual("Cold room", Copy(OpsContent.BuildEffectColdRoom, 0));
            string[] effects =
            {
                FacilityBuildTypes.EffectLoadingDocks, FacilityBuildTypes.EffectQueueSlots, FacilityBuildTypes.EffectColdRoom,
                FacilityBuildTypes.EffectRampLoadsPerHour, FacilityBuildTypes.EffectArrivalPerHour,
                FacilityBuildTypes.EffectStorageUnits, FacilityBuildTypes.EffectFeePerLoadBonus
            };
            for (var i = 0; i < effects.Length; i++)
                StringAssert.StartsWith("ops.build.effect.", FacilityBuildTypes.EffectKey(effects[i]));
            Assert.AreEqual(string.Empty, FacilityBuildTypes.EffectKey("moat"));

            Assert.AreEqual("errors.facility_locked", FacilityBuildResult.Failure("FACILITY_LOCKED").MessageKey);
            Assert.AreEqual(string.Empty, FacilityBuildResult.Success.MessageKey);
            Assert.AreEqual("{x", FacilityBuildPanel.Format("{x", "1"), "a malformed template is shown as is");
            Assert.AreEqual(string.Empty, FacilityBuildPanel.Format(null, "1"));
        }

        // ---- Helpers ----

        FacilityShell Shell()
        {
            var shell = FacilityShell.Ensure(_scene);
            Assert.IsNotNull(shell);
            shell.BuildIfNeeded();
            return shell;
        }

        static IEnumerator WaitForCopy(FacilityBuildPanel panel)
        {
            MapSceneSetup.EnsureLocalization();
            var expected = Copy(OpsContent.BuildOpen, 0);
            for (var frame = 0; frame < 300 && panel.EntryText != expected; frame++)
            {
                if (LocaleService.IsReady)
                    LocaleService.TrySelect(LocaleCodes.English);
                panel.Refresh();
                if (panel.EntryText != expected)
                    yield return null;
            }

            Assert.AreEqual(expected, panel.EntryText, "the Ops table did not load");
        }

        static FakeSource Source()
        {
            var source = new FakeSource();
            source.Options = new[]
            {
                Option(FacilityBuildTypes.ColdRoom, "2480000", 1800000, 4, 0, 0, false, false,
                    Effect(FacilityBuildTypes.EffectColdRoom, "1")),
                Option(FacilityBuildTypes.ExtraRamp, "3100000", 1200000, 6, 0, 0, true, false,
                    Effect(FacilityBuildTypes.EffectLoadingDocks, "1"), Effect(FacilityBuildTypes.EffectQueueSlots, "1"))
            };
            return source;
        }

        static FacilityBuildOption Option(
            string type,
            string price,
            long durationMs,
            int level,
            int w,
            int h,
            bool locked,
            bool limit,
            params FacilityBuildEffect[] effects)
        {
            return new FacilityBuildOption(type, limit ? 0 : 1, price, "LGC", 2, durationMs, level, w, h, locked, limit, effects);
        }

        static FacilityBuildEffect Effect(string id, string value)
        {
            return new FacilityBuildEffect(id, value);
        }

        static void AssertNoRawKeys(FacilityBuildPanel panel)
        {
            var texts = panel.Texts;
            for (var i = 0; i < texts.Length; i++)
            {
                StringAssert.DoesNotContain("ops.", texts[i].text, texts[i].name);
                StringAssert.DoesNotContain("errors.", texts[i].text, texts[i].name);
                StringAssert.DoesNotContain("{0}", texts[i].text, texts[i].name);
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

        /// <summary>A source whose replies the test sends by hand, counting every call.</summary>
        sealed class FakeSource : IFacilityBuildSource
        {
            public bool Ready = true;
            public FacilityBuildOption[] Options = Array.Empty<FacilityBuildOption>();
            public bool HasConstruction;
            public FacilityBuildConstruction Construction;
            public FacilityBuildCancelTerms Terms = new FacilityBuildCancelTerms(5000, 10000, false, 0);
            public FacilityPlacementValidity Validity = FacilityPlacementValidity.Valid;
            public int BeginCalls;
            public int EndCalls;
            public int PlaceCalls;
            public int CancelCalls;
            public int ClaimCalls;
            public string BeganType = string.Empty;
            public bool LastWithAd;
            Action<FacilityBuildResult> _waiting;
            Action<FacilityBuildResult> _last;

            public bool IsDemo => false;
            public bool IsReady => Ready;
            public int OptionCount => Options.Length;
            public FacilityBuildCancelTerms CancelTerms => Terms;
            public FacilityPlacementValidity PlacementValidity => Validity;

            public FacilityBuildOption GetOption(int index)
            {
                return index >= 0 && index < Options.Length ? Options[index] : default;
            }

            public bool TryGetConstruction(out FacilityBuildConstruction construction)
            {
                construction = HasConstruction ? Construction : default;
                return HasConstruction;
            }

            public void BeginPlacement(string structureType)
            {
                BeginCalls++;
                BeganType = structureType;
            }

            public void EndPlacement()
            {
                EndCalls++;
            }

            public void Place(Action<FacilityBuildResult> done)
            {
                PlaceCalls++;
                _waiting = done;
            }

            public void CancelConstruction(bool withAd, Action<FacilityBuildResult> done)
            {
                CancelCalls++;
                LastWithAd = withAd;
                _waiting = done;
            }

            public void ClaimCompletion(Action<FacilityBuildResult> done)
            {
                ClaimCalls++;
                _waiting = done;
            }

            /// <summary>Sends the reply to the waiting intent.</summary>
            public void Complete(FacilityBuildResult result)
            {
                var done = _waiting;
                _waiting = null;
                _last = done;
                Assert.IsNotNull(done, "no intent is waiting");
                done(result);
            }

            /// <summary>Sends the last reply's callback again (a duplicate reply).</summary>
            public void Repeat(FacilityBuildResult result)
            {
                Assert.IsNotNull(_last);
                _last(result);
            }
        }
    }
}
