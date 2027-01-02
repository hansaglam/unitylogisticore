using System.Collections;
using System.Collections.Generic;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LogistiCore.Tests
{
    /// <summary>
    /// A tap on the facility: which ramp, ramp place or building it means (<see cref="FacilityPicker"/>), and the info card
    /// it opens (<see cref="FacilityInfoCard"/>), on the phones and tablets the opening view is checked on.
    /// </summary>
    public class FacilityInfoCardTests
    {
        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        /// <summary>Width, height, the safe area's left inset (right the same) and bottom inset; tablets have their density.</summary>
        static readonly Vector4[] Screens =
        {
            new Vector4(844f, 390f, 0f, 0f),
            new Vector4(844f, 390f, 47f, 21f),
            new Vector4(2868f, 1320f, 177f, 63f),
            new Vector4(1920f, 1080f, 0f, 0f),
            new Vector4(1334f, 750f, 0f, 0f),
            new Vector4(2048f, 1536f, 0f, 0f)
        };

        static FacilityYardRoutes _routes;
        Scene _scene;
        Camera _camera;

        [OneTimeSetUp]
        public void PlanOnce()
        {
            // Plans every path: about a second, so once for all tests.
            _routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
        }

        [SetUp]
        public void SetUp()
        {
            _scene = TestScenes.NewAdditive();
            OfflineEarnings.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            UiScale.TestDpi = 0f;
            OfflineEarnings.ResetForTests();
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        static Rect Safe(Vector4 screen)
        {
            return new Rect(screen.z, screen.w, screen.x - 2f * screen.z, screen.y - screen.w);
        }

        /// <summary>The scene's camera where the facility opens on this screen with this many ramps.</summary>
        Camera Opening(Vector4 screen, int ramps)
        {
            UiScale.TestDpi = screen.x / screen.y < 1.7f ? 264f : 0f;
            Assert.IsTrue(FacilityOpeningView.TryEvaluate(
                screen.x, screen.y, Safe(screen), ramps, _routes, FacilitySceneSetup.CameraPitch, FacilitySceneSetup.CameraYaw, out var focus, out var size));
            if (_camera == null)
            {
                var item = new GameObject("Camera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(item, _scene);
                _camera = item.GetComponent<Camera>();
            }

            _camera.orthographic = true;
            _camera.orthographicSize = size;
            _camera.aspect = screen.x / screen.y;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 500f;
            _camera.transform.rotation = Quaternion.Euler(FacilitySceneSetup.CameraPitch, FacilitySceneSetup.CameraYaw, 0f);
            _camera.transform.position = new Vector3(focus.x, 0f, focus.y) - _camera.transform.forward * 150f;
            return _camera;
        }

        FacilityShell Shell(Vector4 screen, int ramps, Source source)
        {
            var camera = Opening(screen, ramps);
            var shell = FacilityShell.Ensure(_scene);
            shell.BuildIfNeeded();
            shell.Apply(screen.x, screen.y, Safe(screen));
            source.Count = ramps;
            source.Doors(_routes);
            shell.Hud.Bind(source, camera);
            if (shell.BuildPanel.Demo == null)
                shell.BuildPanel.BindDemo();
            if (shell.StaffPanel.Source == null)
                shell.StaffPanel.BindDemo();
            shell.SyncHud();
            shell.Hud.Refresh();
            return shell;
        }

        static IEnumerator Select(string code)
        {
            for (var frame = 0; frame < 300; frame++)
            {
                if (LocaleService.IsReady && LocaleService.TrySelect(code) && LocaleService.CurrentCode == code
                    && FacilityHud.Lookup(OpsContent.Table, OpsContent.FacilityInfoBuilding).Length > 0
                    && FacilityHud.Lookup(MapContent.Table, MapContent.CityKey("izmir")).Length > 0)
                    yield break;
                yield return null;
            }

            Assert.Fail("the tables of " + code + " did not load");
        }

        static Vector2 At(Camera camera, Vector3 world, Vector4 screen)
        {
            return FacilityHud.Project(camera, world, screen.x, screen.y);
        }

        static Vector3 Roof => FacilityPlotLayout.Default.RectCenter(FacilityV3Layout.Building) + Vector3.up * FacilityStructureModels.WarehouseHeight;

        // ----- What a tap means -----

        [Test]
        public void EveryRampAndPlace_AnswersInAWholeTouchTarget_AndTheBuildingOnItsRoof()
        {
            foreach (var screen in Screens)
            {
                for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps++)
                {
                    var camera = Opening(screen, ramps);
                    var point = UiScale.Screen(screen.y);
                    var scene = new FacilityPickScene { Layout = FacilityPlotLayout.Default, Ramps = ramps, Trucks = 1 };
                    for (var slot = 1; slot <= FacilityV3Layout.MaxRamps; slot++)
                    {
                        var want = new FacilityPick(slot <= ramps ? FacilityPickKind.Ramp : FacilityPickKind.RampPlace, slot);
                        var middle = At(camera, FacilityPicker.BayMiddle(scene.Layout, slot), screen);
                        for (var degrees = 0; degrees < 360; degrees += 30)
                        {
                            var a = degrees * Mathf.Deg2Rad;
                            var tap = middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (UiMetrics.MinTouch * 0.5f - 0.1f) * point;
                            Assert.AreEqual(want, FacilityPicker.At(camera, tap, screen.x, screen.y, point, scene), ramps + " ramps at " + screen + ", " + degrees + "° beside slot " + slot);
                        }
                    }

                    var building = new FacilityPick(FacilityPickKind.Building, 0);
                    Assert.AreEqual(building, FacilityPicker.At(camera, At(camera, Roof, screen), screen.x, screen.y, point, scene), "the roof");
                    Assert.AreEqual(default(FacilityPick), FacilityPicker.At(camera, At(camera, _routes.ToWorld(new Vector2(24f, _routes.ExitLaneY)), screen), screen.x, screen.y, point, scene), "the lane is nothing");
                }
            }
        }

        [Test]
        public void ADoor_ATruckAndALabel_BelongToTheirRamp()
        {
            var screen = Screens[3];
            var source = new Source();
            var shell = Shell(screen, 5, source);
            var camera = shell.Hud.BoundCamera;
            for (var r = 0; r < 5; r++)
            {
                var ramp = new FacilityPick(FacilityPickKind.Ramp, r + 1);
                Assert.AreEqual(ramp, shell.PickAt(At(camera, _routes.Door(r) + Vector3.down, screen)), "the door of ramp " + (r + 1));
                if (shell.Hud.GaugeVisible(r))
                    Assert.AreEqual(ramp, shell.PickAt(shell.Hud.GaugeScreenRect(r).center), "the label of ramp " + (r + 1));
            }

            // The top of the trailer, over the ground of the next bay.
            var bay = FacilityPlotLayout.Default.RectCenter(FacilityV3Layout.Bay(1));
            Assert.AreEqual(new FacilityPick(FacilityPickKind.Ramp, 1), shell.PickAt(At(camera, bay + Vector3.up * 3.9f, screen)));
        }

        // ----- The card -----

        [UnityTest]
        public IEnumerator TheCard_FitsEveryScreen_InEveryLanguage_ClearOfButtonsAndPanels()
        {
            OfflineEarnings.ShowFullDemoForTests();
            foreach (var locale in Locales)
            {
                yield return Select(locale);
                foreach (var screen in Screens)
                {
                    for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps += 3)
                    {
                        var source = new Source { LongCargo = true, Loading = true };
                        var shell = Shell(screen, ramps, source);
                        var build = shell.BuildPanel.BindDemo();
                        // Then once more with a construction running: its chip stands at the same side as the buttons.
                        for (var site = 0; site < 2; site++)
                        {
                            shell.InfoCard.Close();
                            if (site == 1)
                            {
                                build.BeginPlacement(FacilityBuildTypes.ExtraRamp);
                                build.Place(_ => { });
                                build.EndPlacement();
                                shell.BuildPanel.Tick(1f);
                                Assert.IsTrue(shell.BuildPanel.ChipVisible);
                            }

                            for (var slot = 0; slot <= FacilityV3Layout.MaxRamps; slot++)
                            {
                                var what = locale + ", " + ramps + " ramps at " + screen + ", " + (slot == 0 ? "building" : "slot " + slot) + (site == 1 ? ", under construction" : "");
                                var tap = slot == 0 ? At(_camera, Roof, screen) : At(_camera, FacilityPicker.BayMiddle(FacilityPlotLayout.Default, slot), screen);
                                shell.OnSceneTap(tap);
                                AssertCard(shell, what);
                            }
                        }
                    }
                }
            }
        }

        static void AssertCard(FacilityShell shell, string what)
        {
            var card = shell.InfoCard;
            Assert.IsTrue(card.IsOpen, what);
            Assert.Greater(card.TitleText.Length, 0, what);
            var rect = card.ScreenRect;
            Assert.IsTrue(ShellFrameLayout.Contains(shell.Hud.Metrics.Frame, rect), what + ": the card " + rect + " between the bars, inside the safe area");
            Assert.IsFalse(rect.Overlaps(shell.Hud.CardScreenRect), what + ": the card over the shipment row");
            Assert.IsFalse(rect.Overlaps(shell.Hud.RampScreenRect), what + ": the card over the ramp summary");
            var buttons = new Rect[FacilityHud.MaxAvoidRects];
            var count = shell.StaffPanel.CollectSurfaces(buttons, shell.BuildPanel.CollectSurfaces(buttons));
            for (var i = 0; i < count; i++)
                Assert.IsFalse(rect.Overlaps(buttons[i]), what + ": the card " + rect + " over a button " + buttons[i]);

            shell.SyncHud();
            shell.Hud.Refresh();
            for (var r = 0; r < FacilityHud.MaxRamps; r++)
                Assert.IsFalse(shell.Hud.GaugeVisible(r) && shell.Hud.GaugeScreenRect(r).Overlaps(rect), what + ": ramp label " + (r + 1) + " under the card");

            foreach (var text in card.GetComponentsInChildren<UnityEngine.UI.Text>(false))
            {
                StringAssert.DoesNotContain("ops.", text.text, what);
                StringAssert.DoesNotContain("…", text.text, what + ": cut text");
                if (text.horizontalOverflow == HorizontalWrapMode.Overflow && text.text.Length > 0)
                    Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 1.5f, what + ": '" + text.text + "' is wider than its room");
                if (text.horizontalOverflow == HorizontalWrapMode.Wrap && text.text.Length > 0)
                    Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1.5f, what + ": '" + text.text + "' is taller than its room");
            }

            Assert.GreaterOrEqual(TouchSize(card.CloseButton) + 0.5f, UiMetrics.MinTouch * shell.Hud.Metrics.Point, what + ": the close button's touch area");
        }

        static float TouchSize(UnityEngine.UI.Button button)
        {
            var hit = button.GetComponent<UiButtonFace>().Hit;
            var corners = new Vector3[4];
            hit.GetWorldCorners(corners);
            var size = Mathf.Min(corners[2].x - corners[0].x, corners[2].y - corners[0].y);
            // The overlay canvas has no scale in Edit Mode: its units are the canvas's.
            var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
            var metrics = canvas.GetComponent<FacilityShell>().Hud.Metrics;
            return size / canvas.transform.lossyScale.x * metrics.CanvasScale;
        }

        [UnityTest]
        public IEnumerator ARamp_SaysWhatItDoes_AndTheLoad_WithDemoOnlyOnDemoLoads()
        {
            yield return Select(LocaleCodes.Turkish);
            var screen = Screens[3];
            var source = new Source { Demo = true };
            var shell = Shell(screen, 2, source);
            var card = shell.InfoCard;
            shell.OnSceneTap(At(_camera, FacilityPicker.BayMiddle(FacilityPlotLayout.Default, 1), screen));
            Assert.AreEqual("Rampa 1", card.TitleText);
            Assert.AreEqual("Yükleniyor · %60", card.StatusText);
            Assert.AreEqual(3, card.RowCount);
            Assert.AreEqual("Gıda · Soğuk yük", card.RowValue(0));
            Assert.AreEqual("İzmir", card.RowValue(1));
            Assert.AreEqual("24 birim", card.RowValue(2));
            Assert.IsTrue(card.DemoShown, "a demo load says so");

            // One of the player's own contracts.
            source.Demo = false;
            shell.SyncInfo();
            Assert.IsFalse(card.DemoShown);

            shell.OnSceneTap(At(_camera, FacilityPicker.BayMiddle(FacilityPlotLayout.Default, 2), screen));
            Assert.AreEqual("Rampa 2", card.TitleText);
            Assert.AreEqual("Boş", card.StatusText);
            Assert.AreEqual(0, card.RowCount);
            Assert.AreEqual("Şu an bu rampada tır yok.", card.NoteText);
            Assert.IsFalse(card.DemoShown);
        }

        /// <summary>While a truck is being loaded the ramp's card offers to hurry it; the button hurries that ramp and opens nothing.</summary>
        [UnityTest]
        public IEnumerator ALoadingRamp_CanBeHurried()
        {
            yield return Select(LocaleCodes.Turkish);
            var screen = Screens[3];
            var source = new Source { Loading = true, AllDocked = true };
            var shell = Shell(screen, 2, source);
            var card = shell.InfoCard;
            var built = false;
            card.BuildAsked += () => built = true;
            shell.OnSceneTap(At(_camera, FacilityPicker.BayMiddle(FacilityPlotLayout.Default, 2), screen));
            Assert.AreEqual("Rampa daha erken boşalır.", card.NoteText);
            Assert.IsTrue(System.Array.Exists(card.ActionButton.GetComponentsInChildren<UnityEngine.UI.Text>(), text => text.text == "Hızlandır"));
            card.ActionButton.onClick.Invoke();
            Assert.AreEqual(2, source.Hurried);
            Assert.IsFalse(built);
            Assert.IsTrue(card.IsOpen, "it can be tapped again");

            source.Loading = false;
            shell.SyncInfo();
            Assert.IsNull(card.ActionButton, "the truck is full");
        }

        /// <summary>A truck of the player's that waits: the card says so and its one button finds it a job.</summary>
        [UnityTest]
        public IEnumerator AWaitingTruck_IsOfferedAJob_OnEveryScreen()
        {
            foreach (var locale in Locales)
            {
                yield return Select(locale);
                foreach (var screen in Screens)
                {
                    for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps += 3)
                    {
                        var source = new Source { Waits = true, AllDocked = true };
                        var shell = Shell(screen, ramps, source);
                        var card = shell.InfoCard;
                        var asked = 0;
                        card.JobsAsked = () => asked++;
                        for (var slot = 1; slot <= ramps; slot++)
                        {
                            var what = locale + ", ramp " + slot + " of " + ramps + " at " + screen;
                            shell.OnSceneTap(At(_camera, FacilityPicker.BayMiddle(FacilityPlotLayout.Default, slot), screen));
                            AssertCard(shell, what);
                            Assert.AreEqual(0, card.RowCount, what + ": no load to show");
                            var button = (RectTransform)card.ActionButton.transform;
                            foreach (var text in card.ActionButton.GetComponentsInChildren<UnityEngine.UI.Text>())
                                Assert.LessOrEqual(text.rectTransform.anchoredPosition.x + text.preferredWidth, button.rect.width * 0.5f - 4f, what + ": the words stay on the button");
                            Assert.GreaterOrEqual(TouchSize(card.ActionButton) + 0.5f, UiMetrics.MinTouch * shell.Hud.Metrics.Point, what + ": the button's touch area");
                            card.ActionButton.onClick.Invoke();
                            Assert.AreEqual(slot, asked, what);
                            Assert.AreEqual(0, source.Hurried, what);
                        }

                        if (locale != LocaleCodes.Turkish)
                            continue;
                        Assert.AreEqual("Tırın seni bekliyor", card.StatusText);
                        Assert.AreEqual("Ona bir iş bul, buradan yola çıksın.", card.NoteText);
                        Assert.IsTrue(System.Array.Exists(card.ActionButton.GetComponentsInChildren<UnityEngine.UI.Text>(), text => text.text == "İş bul"));
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator APlace_SaysWhatBuildingItTakes_ThenHowFarItIs_ThenIsARamp()
        {
            yield return Select(LocaleCodes.Turkish);
            var screen = Screens[3];
            var source = new Source();
            var shell = Shell(screen, 2, source);
            var card = shell.InfoCard;
            var build = shell.BuildPanel.Demo;
            shell.OnSceneTap(At(_camera, FacilityPicker.BayMiddle(FacilityPlotLayout.Default, 3), screen));
            Assert.AreEqual("Rampa yeri 3", card.TitleText);
            Assert.AreEqual("Fiyat · İnşaat süresi", card.RowLabel(0));
            Assert.AreEqual("15.500 LGC · 3dk", card.RowValue(0));
            Assert.AreEqual("3", card.RowValue(1));
            Assert.AreEqual("+1 rampa · +1 bekleme yeri", card.RowValue(2));
            // The same two bonuses as the build card, from the same field, and which loads they are for.
            Assert.AreEqual("Depo bonusu", card.RowLabel(3));
            Assert.AreEqual("%15 → %17", card.RowValue(3));
            Assert.AreEqual("Soğuk yük bonusu", card.RowLabel(4));
            Assert.AreEqual("%5 → %7", card.RowValue(4));
            Assert.AreEqual("Yalnız merkez şehrinden çıkan yüklerde", card.NoteText);
            Assert.IsTrue(card.DemoShown, "the demo's prices say so");
            Assert.IsNotNull(card.ActionButton);

            shell.OnSceneTap(At(_camera, FacilityPicker.BayMiddle(FacilityPlotLayout.Default, 5), screen));
            Assert.AreEqual("Önce 3. rampa yapılır.", card.NoteText);
            Assert.IsNull(card.ActionButton);

            build.BeginPlacement(FacilityBuildTypes.ExtraRamp);
            build.Place(_ => { });
            build.EndPlacement();
            build.Advance(75f);
            shell.OnSceneTap(At(_camera, FacilityPicker.BayMiddle(FacilityPlotLayout.Default, 3), screen));
            Assert.AreEqual("İnşaat · %41", card.StatusText);
            StringAssert.Contains("kaldı", card.NoteText);
            Assert.IsNull(card.ActionButton);

            build.Advance(600f);
            shell.SyncInfo();
            Assert.AreEqual("İnşaat bitti", card.StatusText);
            build.ClaimCompletion(_ => { });
            source.Count = 3;
            source.Doors(_routes);
            shell.SyncInfo();
            Assert.AreEqual("Rampa 3", card.TitleText);
        }

        [UnityTest]
        public IEnumerator TheBuilding_SaysItsStaffEarningsAndNextUpgrades()
        {
            yield return Select(LocaleCodes.Turkish);
            OfflineEarnings.ShowFullDemoForTests();
            var screen = Screens[3];
            var shell = Shell(screen, 2, new Source());
            var card = shell.InfoCard;
            shell.OnSceneTap(At(_camera, Roof, screen));
            Assert.AreEqual("Depo binası", card.TitleText);
            Assert.AreEqual("Rampalar · 2", card.StatusText);
            var rows = new List<string>();
            for (var i = 0; i < card.RowCount; i++)
                rows.Add(card.RowLabel(i) + ": " + card.RowValue(i));
            CollectionAssert.AreEqual(new[]
            {
                "Personel: 2 / 16",
                "Maaşlar: Saatte 750 LGC",
                "Biriken kazanç: 5.000 LGC",
                "Ek rampa: Seviye 3 · 15.500 LGC",
                "Soğuk oda: Seviye 4 · 24.800 LGC"
            }, rows);
            Assert.IsTrue(card.DemoShown);
        }

        [UnityTest]
        public IEnumerator TheCard_ClosesOnTheSameThing_OnTheGroundAndUnderAPanel_AndIsNotRewrittenEveryFrame()
        {
            yield return Select(LocaleCodes.English);
            var screen = Screens[0];
            var shell = Shell(screen, 2, new Source());
            var card = shell.InfoCard;
            var ramp = At(_camera, FacilityPicker.BayMiddle(FacilityPlotLayout.Default, 1), screen);
            shell.OnSceneTap(ramp);
            Assert.IsTrue(card.IsOpen);
            var writes = card.Writes;
            for (var i = 0; i < 20; i++)
                shell.SyncInfo();
            Assert.AreEqual(writes, card.Writes, "nothing changed");
            shell.OnSceneTap(ramp);
            Assert.IsFalse(card.IsOpen, "the same ramp again");

            shell.OnSceneTap(ramp);
            shell.OnSceneTap(At(_camera, _routes.ToWorld(new Vector2(24f, _routes.ExitLaneY)), screen));
            Assert.IsFalse(card.IsOpen, "the ground");

            shell.OnSceneTap(ramp);
            shell.Hud.SetShipmentExpanded(true);
            shell.SyncInfo();
            Assert.IsFalse(card.IsOpen, "the open shipment card has the place");
            shell.OnSceneTap(ramp);
            Assert.IsTrue(card.IsOpen);
            Assert.IsFalse(shell.Hud.ShipmentExpanded);

            shell.OnSceneTap(At(_camera, FacilityPicker.BayMiddle(FacilityPlotLayout.Default, 3), screen));
            card.ActionButton.onClick.Invoke();
            Assert.AreEqual(FacilityBuildPanelMode.List, shell.BuildPanel.Mode, "Build opens the tray");
            shell.SyncInfo();
            Assert.IsFalse(card.IsOpen, "a panel has the screen");
            shell.OnSceneTap(ramp);
            Assert.IsFalse(card.IsOpen, "taps under a panel do nothing");
        }

        // ----- The construction chip -----

        /// <summary>The owner saw the chip lie over the gate and the truck driving in: it keeps clear of the whole way to the ramps.</summary>
        [Test]
        public void TheConstructionChip_LeavesTheGateAndTheTrucksWayToTheRampsClear()
        {
            foreach (var screen in Screens)
            {
                for (var ramps = FacilityV3Layout.FixedRamps; ramps <= FacilityV3Layout.MaxRamps; ramps++)
                {
                    var camera = Opening(screen, ramps);
                    var chip = FacilityBuildLayout.Evaluate(screen.x, screen.y, Safe(screen)).Chip;
                    for (var bay = 0; bay < ramps; bay++)
                    {
                        var move = _routes.GateToBay(bay);
                        for (var t = 0f; t <= move.Duration; t += 0.5f)
                        {
                            // The trailer and the cab each where they are drawn: in a turn the cab points up to 58° off the trailer.
                            move.Path.SampleSeconds(t, out var root, out var heading, out var cab);
                            FacilityYardBox.Trailer(root, heading).Corners(out var a, out var b, out var c, out var d);
                            FacilityYardBox.Cab(root, heading, cab).Corners(out var e, out var f, out var g, out var h);
                            foreach (var corner in new[] { a, b, c, d, e, f, g, h })
                            {
                                for (var height = 0f; height <= FacilityCameraFraming.TruckHeight; height += FacilityCameraFraming.TruckHeight)
                                    Assert.IsFalse(chip.Contains(At(camera, _routes.ToWorld(corner, height), screen)), "chip over the truck to ramp " + (bay + 1) + " after " + t + " s, " + ramps + " ramps at " + screen);
                            }
                        }
                    }
                }
            }
        }

        // ----- The construction label -----

        [UnityTest]
        public IEnumerator TheConstructionLabel_NeverLiesOnATruckOfAnotherRamp()
        {
            foreach (var locale in Locales)
            {
                yield return Select(locale);
                foreach (var screen in Screens)
                {
                    for (var ramps = FacilityV3Layout.FixedRamps; ramps < FacilityV3Layout.MaxRamps; ramps++)
                    {
                        var what = locale + ", " + ramps + " ramps at " + screen;
                        var shell = Shell(screen, ramps, new Source { AllDocked = true });
                        shell.InfoCard.Close();
                        var build = shell.BuildPanel.BindDemo();
                        FacilityV3Layout.TryGetWing(ramps + 1, out var wing);
                        var slot = FacilityV3Layout.Ramp(ramps + 1);
                        var site = new LogistiCore.Backend.ClientFacilityRect(wing.X, wing.Y, wing.W, slot.YMax - wing.Y);
                        build.Anchor = FacilityPlotLayout.Default.RectCenter(site)
                            + Vector3.up * FacilityStructureModels.LabelHeight(FacilityBuildTypes.ExtraRamp);
                        build.BeginPlacement(FacilityBuildTypes.ExtraRamp);
                        build.Place(_ => { });
                        build.EndPlacement();
                        build.Advance(75f);
                        shell.SyncHud();
                        shell.Hud.Tick(FacilityHud.ConstructionRefreshSeconds);
                        if (!shell.Hud.ConstructionVisible)
                            continue;

                        var label = shell.Hud.ConstructionScreenRect;
                        Assert.IsTrue(ShellFrameLayout.Contains(shell.Hud.Metrics.Frame, label), what);
                        for (var r = 0; r < ramps; r++)
                        {
                            Assert.IsFalse(shell.Hud.GaugeVisible(r) && shell.Hud.GaugeScreenRect(r).Overlaps(label), what + ": over label " + (r + 1));
                            var bay = FacilityV3Layout.Bay(r + 1);
                            for (var y = bay.Y * 2f; y <= bay.YMax * 2f; y += 1f)
                            {
                                for (var x = bay.X * 2f + 0.7f; x <= bay.XMax * 2f - 0.7f; x += 0.65f)
                                    Assert.IsFalse(label.Contains(At(_camera, _routes.ToWorld(new Vector2(x, y), FacilityCameraFraming.TruckHeight), screen)), what + ": the label " + label + " on the truck of ramp " + (r + 1) + " at " + At(_camera, _routes.ToWorld(new Vector2(x, y), FacilityCameraFraming.TruckHeight), screen) + ", site " + At(_camera, build.Anchor, screen) + ", frame " + shell.Hud.Metrics.Frame);
                            }
                        }
                    }
                }
            }

            // At the size the owner saw it on the truck, it still shows.
            var full = Shell(Screens[3], 2, new Source { AllDocked = true });
            var demo = full.BuildPanel.BindDemo();
            FacilityV3Layout.TryGetWing(3, out var third);
            demo.Anchor = FacilityPlotLayout.Default.RectCenter(new LogistiCore.Backend.ClientFacilityRect(third.X, third.Y, third.W, 8))
                + Vector3.up * FacilityStructureModels.LabelHeight(FacilityBuildTypes.ExtraRamp);
            demo.BeginPlacement(FacilityBuildTypes.ExtraRamp);
            demo.Place(_ => { });
            demo.EndPlacement();
            full.SyncHud();
            full.Hud.Tick(FacilityHud.ConstructionRefreshSeconds);
            Assert.IsTrue(full.Hud.ConstructionVisible);
        }

        /// <summary>Ramp 1 loads at 60 %, the others are free (or all are full with <see cref="AllDocked"/>).</summary>
        sealed class Source : IFacilityHudSource
        {
            readonly Vector3[] _doors = new Vector3[FacilityHud.MaxRamps];
            public int Count = 2;
            public bool Demo;
            public bool AllDocked;
            public bool Loading;
            public int Hurried;
            public bool LongCargo;

            /// <summary>The player's own truck stands at every ramp with a truck and waits for work.</summary>
            public bool Waits;

            public void Doors(FacilityYardRoutes routes)
            {
                for (var r = 0; r < Count; r++)
                    _doors[r] = routes.Door(r);
            }

            public FacilityHudDockState DockState => FacilityHudDockState.Docked;
            public float LoadProgress => 0.6f;
            public Transform Truck => null;
            public bool IsDemo => Demo;
            public int RampCount => Count;

            public bool CanHurry(int index) => Loading && index < Count && (index == 0 || AllDocked);

            public bool Hurry(int index)
            {
                Hurried = index + 1;
                return CanHurry(index);
            }

            FacilityHudShipment Load => new FacilityHudShipment(
                "c_1",
                LongCargo ? OpsContent.JobsCargoGeneralFreight : OpsContent.FacilityCargoFood,
                string.Empty,
                MapContent.CityKey("izmir"),
                "İzmir",
                24,
                true);

            public bool TryGetShipment(out FacilityHudShipment shipment)
            {
                shipment = Load;
                return true;
            }

            public bool TryGetRamp(int index, out FacilityHudRamp ramp)
            {
                var known = index >= 0 && index < Count;
                var truck = known && (index == 0 || AllDocked);
                ramp = known ? new FacilityHudRamp(index + 1, _doors[index], truck, truck && !Waits ? 0.6f : 0f, false, truck && Waits) : default;
                return known;
            }

            public bool TryGetRampShipment(int index, out FacilityHudShipment shipment, out bool demo)
            {
                demo = Demo;
                shipment = Load;
                return index >= 0 && index < Count && (index == 0 || AllDocked);
            }
        }
    }
}
