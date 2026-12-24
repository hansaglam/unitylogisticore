using System;
using System.Collections;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The facility's growth (24 December): five stages at 3, 10, 25, 60 and 150 deliveries of the server's lifetime count,
    /// shown once with one message, never without that count, never worth money; and the places they stand in.
    /// </summary>
    public sealed class FacilityGrowthTests
    {
        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        static readonly Vector4[] Screens =
        {
            new Vector4(844f, 390f, 0f, 0f),
            new Vector4(844f, 390f, 47f, 21f),
            new Vector4(2868f, 1320f, 177f, 63f),
            new Vector4(1920f, 1080f, 0f, 0f),
            new Vector4(1334f, 750f, 0f, 0f),
            new Vector4(2048f, 1536f, 0f, 0f)
        };

        readonly List<Object> _made = new List<Object>();
        Scene _scene;

        [SetUp]
        public void SetUp()
        {
            FacilityGrowth.ResetForTests();
            Forget();
        }

        [TearDown]
        public void TearDown()
        {
            FacilityGrowth.ResetForTests();
            Forget();
            UiScale.TestDpi = 0f;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
            foreach (var item in _made)
            {
                if (item != null)
                    Object.DestroyImmediate(item);
            }

            _made.Clear();
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        static void Forget()
        {
            foreach (var id in new[] { "company_1", "company_2", "" })
                PlayerPrefs.DeleteKey(FacilityGrowth.SeenKeyFor(id));
        }

        static Dictionary<string, object> Company(object deliveries, string id = "company_1")
        {
            var company = CompanyScoreParserTests.Company();
            company["companyId"] = id;
            var score = CompanyScoreParserTests.Score(1174, 0);
            score.Remove("deliveries");
            if (deliveries != null)
                score["deliveries"] = deliveries;
            company["companyScore"] = score;
            return company;
        }

        // ----- The count -----

        [Test]
        public void TheCount_IsTheServersOnly_AndWithoutItThereIsNoStageAndNoProgress()
        {
            Assert.IsFalse(FacilityGrowth.Known, "nothing read yet");
            Assert.AreEqual(0, FacilityGrowth.Stages);
            Assert.IsFalse(FacilityGrowth.TryNext(out _));

            foreach (var bad in new object[] { null, "12", 2.5d, -1L })
            {
                FacilityGrowth.Take(Company(12L));
                Assert.IsTrue(FacilityGrowth.Known);
                FacilityGrowth.Take(Company(bad));
                Assert.IsFalse(FacilityGrowth.Known, "deliveries " + (bad ?? "absent"));
                Assert.AreEqual(0, FacilityGrowth.Stages);
                Assert.IsFalse(FacilityGrowth.Unseen);
                Assert.IsFalse(FacilityGrowth.TryNext(out _));
                Assert.IsTrue(ClientReadParser.TryCompany(Company(bad), out var company));
                Assert.IsTrue(company.CompanyScore.Present, "the score itself still shows");
            }

            FacilityGrowth.Take(Company(0L));
            Assert.IsTrue(FacilityGrowth.Known, "a new player has 0 deliveries");
            Assert.IsTrue(FacilityGrowth.TryNext(out var next));
            Assert.AreEqual(1, next);
            FacilityGrowth.Take(CompanyScoreParserTests.Company());
            Assert.IsFalse(FacilityGrowth.Known, "no company score at all");
            Assert.AreEqual(ClientCompanyScore.NoDeliveries, default(ClientCompanyScore).Deliveries);
        }

        [Test]
        public void Stages_OpenAt3_10_25_60_And150()
        {
            var opensAt = new[] { 3, 10, 25, 60, 150 };
            Assert.AreEqual(opensAt.Length, FacilityGrowth.StageCount);
            for (var stage = 1; stage <= opensAt.Length; stage++)
            {
                Assert.AreEqual(opensAt[stage - 1], FacilityGrowth.Need(stage));
                Assert.AreEqual(stage - 1, FacilityGrowth.StagesFor(opensAt[stage - 1] - 1));
                Assert.AreEqual(stage, FacilityGrowth.StagesFor(opensAt[stage - 1]));
            }

            Assert.AreEqual(5, FacilityGrowth.StagesFor(int.MaxValue));
            FacilityGrowth.Take(Company(150L));
            Assert.IsFalse(FacilityGrowth.TryNext(out _), "all open: nothing next");
        }

        [Test]
        public void Seen_IsKeptPerCompany_UnderAKeyThatNamesNobody()
        {
            FacilityGrowth.Take(Company(12L));
            Assert.AreEqual(2, FacilityGrowth.Stages);
            Assert.IsTrue(FacilityGrowth.Unseen);
            FacilityGrowth.MarkSeen();
            Assert.IsFalse(FacilityGrowth.Unseen);

            FacilityGrowth.Clear();
            Assert.IsFalse(FacilityGrowth.Unseen, "signed out");
            FacilityGrowth.Take(Company(12L));
            Assert.IsFalse(FacilityGrowth.Unseen, "the next start: seen on this device");
            FacilityGrowth.Take(Company(26L));
            Assert.AreEqual(2, FacilityGrowth.Seen);
            Assert.IsTrue(FacilityGrowth.Unseen, "only the new one");

            FacilityGrowth.Take(Company(3L, "company_2"));
            Assert.AreEqual(0, FacilityGrowth.Seen, "another player");
            Assert.IsTrue(FacilityGrowth.Unseen);
            StringAssert.DoesNotContain("company", FacilityGrowth.SeenKeyFor("company_1"));
            Assert.AreNotEqual(FacilityGrowth.SeenKeyFor("company_1"), FacilityGrowth.SeenKeyFor("company_2"));
        }

        [Test]
        public void Refresh_ReadsOnceAtATime_AndForgetsAnAnswerForAnotherPlayer()
        {
            var answers = new List<Action<ClientReadOutcome>>();
            FacilityGrowth.Reader = done =>
            {
                answers.Add(done);
                return true;
            };
            FacilityGrowth.Refresh();
            FacilityGrowth.Refresh();
            FacilityGrowth.Refresh();
            Assert.AreEqual(1, answers.Count, "one read in flight");
            answers[0](Answer(Company(2L)));
            Assert.AreEqual(2, answers.Count, "a delivery was collected meanwhile: one more");
            answers[1](Answer(Company(3L)));
            Assert.AreEqual(3, FacilityGrowth.Deliveries);
            Assert.AreEqual(2, answers.Count);
            FacilityGrowth.EnsureFresh();
            Assert.AreEqual(2, answers.Count, "known and fresh: opening the Facility reads nothing");

            FacilityGrowth.Refresh();
            FacilityGrowth.Clear();
            answers[2](Answer(Company(150L)));
            Assert.IsFalse(FacilityGrowth.Known, "the answer was for the player who left");

            FacilityGrowth.Take(Company(4L));
            FacilityGrowth.Refresh();
            answers[3](new ClientReadOutcome(ClientCallableFault.ServerUnavailable, default, 1));
            Assert.AreEqual(4, FacilityGrowth.Deliveries, "a failed read takes nothing away");
            FacilityGrowth.EnsureFresh();
            Assert.AreEqual(5, answers.Count, "tried again when the Facility opens");
        }

        static ClientReadOutcome Answer(object result)
        {
            return new ClientReadOutcome(ClientCallableFault.None, new ClientEnvelope(1, "2026-12-24T10:00:00.000Z", result), 1);
        }

        // ----- The view -----

        sealed class Bursts : IFacilityAppearBursts
        {
            public int Dust;
            public Vector2 Half;

            public void AppearDust(Vector3 center, Vector2 halfSize)
            {
                Dust++;
                Half = Vector2.Max(Half, halfSize);
            }

            public void AppearFlash(Vector3 top, float size)
            {
            }
        }

        sealed class Preferences : IFacilityEffectsPreferences
        {
            public int Value;

            public bool TryRead(out int value)
            {
                value = Value;
                return true;
            }

            public void Write(int value) => Value = value;

            public void Clear()
            {
            }
        }

        FacilityGrowthView View(FacilityEffectsQuality quality, Bursts bursts, Scene scene = default)
        {
            var item = new GameObject(FacilityGrowthView.ObjectName);
            if (scene.IsValid())
                SceneManager.MoveGameObjectToScene(item, scene);
            _made.Add(item);
            var stages = new Transform[FacilityGrowth.StageCount];
            for (var i = 0; i < stages.Length; i++)
            {
                stages[i] = new GameObject("Stage " + (i + 1)).transform;
                stages[i].SetParent(item.transform, false);
                stages[i].gameObject.SetActive(false);
            }

            var view = item.AddComponent<FacilityGrowthView>();
            view.Configure(stages);
            view.Rising = new FacilityStructureAppear(new FacilityEffectsSettings(new Preferences { Value = (int)quality }, new FacilityDeviceCapability(4096, 4, 45))) { Bursts = bursts };
            return view;
        }

        static int Standing(FacilityGrowthView view)
        {
            var on = 0;
            for (var stage = 1; stage <= view.StageCount; stage++)
                on += view.Stage(stage).gameObject.activeSelf ? 1 : 0;
            return on;
        }

        [Test]
        public void NewStages_RiseOneAfterAnother_AndEndInTheirBuiltSize()
        {
            var bursts = new Bursts();
            var view = View(FacilityEffectsQuality.High, bursts);
            view.Show(1);
            Assert.AreEqual(1, Standing(view), "what the player knows just stands there");
            view.Appear(4);
            view.Step(0.02f);
            Assert.AreEqual(2, Standing(view), "the first new one at once");
            Assert.Less(view.Stage(2).localScale.y, 1f, "rising");
            Assert.AreEqual(Vector3.one, view.Stage(1).localScale);
            for (var i = 0; i < 200; i++)
                view.Step(0.02f);
            Assert.AreEqual(4, Standing(view));
            Assert.AreEqual(3, bursts.Dust, "each new one with its own dust");
            Assert.LessOrEqual(Mathf.Max(bursts.Half.x, bursts.Half.y), 5f, "a puff, not a storm along the whole fence");
            for (var stage = 1; stage <= 4; stage++)
                Assert.AreEqual(Vector3.one, view.Stage(stage).localScale, "stage " + stage);

            view.Show(0);
            Assert.AreEqual(0, Standing(view), "signed out");
        }

        [Test]
        public void OnLowQuality_NewStagesAreSimplyThere()
        {
            var view = View(FacilityEffectsQuality.Low, new Bursts());
            view.Appear(5);
            for (var i = 0; i < 200; i++)
            {
                view.Step(0.02f);
                for (var stage = 1; stage <= 5; stage++)
                    Assert.AreEqual(Vector3.one, view.Stage(stage).localScale);
            }

            Assert.AreEqual(5, Standing(view));
        }

        // ----- The screen -----

        static Rect Safe(Vector4 screen)
        {
            return new Rect(screen.z, screen.w, screen.x - 2f * screen.z, screen.y - screen.w);
        }

        static IEnumerator Select(string code)
        {
            for (var frame = 0; frame < 300; frame++)
            {
                if (LocaleService.IsReady && LocaleService.TrySelect(code) && LocaleService.CurrentCode == code
                    && FacilityHud.Lookup(OpsContent.Table, OpsContent.FacilityGrowthOpened).Length > 0)
                    yield break;
                yield return null;
            }

            Assert.Fail("the tables of " + code + " did not load");
        }

        FacilityShell Shell(Vector4 screen, out FacilityGrowthView view)
        {
            if (!_scene.IsValid() || !_scene.isLoaded)
                _scene = TestScenes.NewAdditive();
            UiScale.TestDpi = screen.x / screen.y < 1.7f ? 264f : 0f;
            view = FacilityShell.FindGrowth(_scene);
            if (view == null)
                view = View(FacilityEffectsQuality.Low, new Bursts(), _scene);
            var shell = FacilityShell.Ensure(_scene);
            shell.BuildIfNeeded();
            shell.Apply(screen.x, screen.y, Safe(screen));
            shell.BindSourceIfUnbound();
            Assert.AreSame(view, shell.Growth);
            return shell;
        }

        [UnityTest]
        public IEnumerator SeveralNewStages_GiveOneMessage_Once()
        {
            yield return Select(LocaleCodes.Turkish);
            var shell = Shell(Screens[0], out var view);
            shell.SyncGrowth(0.02f);
            Assert.IsFalse(shell.GrowthNote.Visible, "no count: nothing");
            Assert.AreEqual(0, view.Shown);

            FacilityGrowth.Take(Company(26L));
            shell.SyncGrowth(0.02f);
            Assert.AreEqual("Tesisin gelişti: Bayrak, Bahçe, Işıklı giriş", shell.GrowthNote.Message);
            Assert.AreEqual(3, view.Shown);
            Assert.IsFalse(FacilityGrowth.Unseen, "shown: the tab's dot goes");
            for (var t = 0f; t < FacilityGrowthNote.ShowSeconds + 0.5f; t += 0.1f)
                shell.SyncGrowth(0.1f);
            Assert.IsFalse(shell.GrowthNote.Visible, "it leaves by itself");

            // The next visit, and the next start of the game.
            FacilityGrowth.Clear();
            shell.SyncGrowth(0.02f);
            Assert.AreEqual(0, view.Shown);
            FacilityGrowth.Take(Company(27L));
            shell.SyncGrowth(0.02f);
            Assert.AreEqual(3, view.Shown, "the parts stand there");
            Assert.IsFalse(shell.GrowthNote.Visible, "and are not celebrated again");

            FacilityGrowth.Take(Company(60L));
            shell.SyncGrowth(0.02f);
            Assert.AreEqual("Tesisin gelişti: Dinlenme köşesi", shell.GrowthNote.Message, "only the new one");
        }

        [UnityTest]
        public IEnumerator WhileAPanelCoversTheYard_TheMessageWaits_ButTheDotIsGone()
        {
            yield return Select(LocaleCodes.English);
            var shell = Shell(Screens[3], out var view);
            shell.StaffPanel.Open();
            FacilityGrowth.Take(Company(3L));
            shell.SyncGrowth(0.02f);
            Assert.IsFalse(FacilityGrowth.Unseen);
            Assert.IsFalse(shell.GrowthNote.Visible);
            Assert.AreEqual(0, view.Shown);
            shell.StaffPanel.Close();
            shell.SyncGrowth(0.02f);
            Assert.AreEqual("Your facility grew: Flag", shell.GrowthNote.Message);
            Assert.AreEqual(1, view.Shown);
        }

        [UnityTest]
        public IEnumerator TheLongestMessage_FitsEveryScreen_InEveryLanguage()
        {
            foreach (var locale in Locales)
            {
                yield return Select(locale);
                foreach (var screen in Screens)
                {
                    var what = locale + " at " + screen;
                    var shell = Shell(screen, out _);
                    shell.GrowthNote.Hide();
                    shell.GrowthNote.Show(FacilityGrowthNote.TextFor(0, FacilityGrowth.StageCount));
                    shell.GrowthNote.Sync(shell.Hud.RampScreenRect, shell.Hud.CardScreenRect, 0.02f);
                    var rect = shell.GrowthNote.ScreenRect;
                    Assert.IsTrue(ShellFrameLayout.Contains(shell.Hud.Metrics.Frame, rect), what + ": " + rect);
                    Assert.IsFalse(rect.Overlaps(shell.Hud.RampScreenRect), what + ": over the ramp summary");
                    Assert.IsFalse(rect.Overlaps(shell.Hud.CardScreenRect), what + ": over the shipment row");
                    var label = shell.GrowthNote.Label;
                    StringAssert.DoesNotContain("ops.", label.text, what);
                    Canvas.ForceUpdateCanvases();
                    Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height + 1.5f, what + ": '" + label.text + "' is taller than its plate");
                }
            }
        }

        [UnityTest]
        public IEnumerator TheBuildingsCard_SaysWhatComesNext_OnlyWithTheServersCount()
        {
            yield return Select(LocaleCodes.Turkish);
            var shell = Shell(Screens[3], out _);
            var pick = new FacilityPick(FacilityPickKind.Building, 0);
            shell.InfoCard.Show(pick, Vector2.zero);
            shell.SyncInfo();
            Assert.AreEqual(string.Empty, shell.InfoCard.NoteText, "no count, no progress");
            FacilityGrowth.Take(Company(7L));
            shell.SyncInfo();
            Assert.AreEqual("Sıradaki: Bahçe · 7/10 teslimat", shell.InfoCard.NoteText);
            FacilityGrowth.Take(Company(1500L));
            shell.SyncInfo();
            Assert.AreEqual(string.Empty, shell.InfoCard.NoteText, "everything is open");
        }

        /// <summary>The widest progress line on every screen, with every row of the card in use.</summary>
        [UnityTest]
        public IEnumerator TheBuildingsCard_KeepsItsPlace_WithTheLongestProgressLine()
        {
            LogistiCore.Map.OfflineEarnings.ResetForTests();
            LogistiCore.Map.OfflineEarnings.ShowFullDemoForTests();
            FacilityGrowth.Take(Company(59L));
            try
            {
                foreach (var locale in Locales)
                {
                    yield return Select(locale);
                    foreach (var screen in Screens)
                    {
                        var what = locale + " at " + screen;
                        var shell = Shell(screen, out _);
                        shell.InfoCard.Close();
                        shell.InfoCard.Show(new FacilityPick(FacilityPickKind.Building, 0), new Vector2(screen.x * 0.4f, screen.y * 0.8f));
                        shell.SyncInfo();
                        Assert.AreEqual(FacilityInfoCard.MaxRows, shell.InfoCard.RowCount, what);
                        Assert.Greater(shell.InfoCard.NoteText.Length, 0, what);
                        Assert.IsTrue(ShellFrameLayout.Contains(shell.Hud.Metrics.Frame, shell.InfoCard.ScreenRect), what + ": " + shell.InfoCard.ScreenRect);
                        foreach (var text in shell.InfoCard.GetComponentsInChildren<UnityEngine.UI.Text>(false))
                        {
                            StringAssert.DoesNotContain("…", text.text, what + ": cut text");
                            if (text.horizontalOverflow == HorizontalWrapMode.Wrap && text.text.Length > 0)
                                Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1.5f, what + ": '" + text.text + "'");
                        }
                    }
                }
            }
            finally
            {
                LogistiCore.Map.OfflineEarnings.ResetForTests();
            }
        }

        [Test]
        public void TheFacilityTab_WearsADot_UntilTheFacilityIsOpened()
        {
            _scene = TestScenes.NewAdditive();
            var root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(root, _scene);
            _made.Add(root);
            var bar = AppTabBar.Attach((RectTransform)root.transform);
            bar.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            bar.SetActive(AppTab.WorldMap);
            Assert.IsFalse(bar.GrowthDot);

            FacilityGrowth.Take(Company(3L));
            bar.PaintGrowthDot();
            Assert.IsTrue(bar.GrowthDot);
            bar.SetActive(AppTab.Facility);
            bar.PaintGrowthDot();
            Assert.IsFalse(bar.GrowthDot, "not on the Facility itself");
            bar.SetActive(AppTab.Company);
            bar.PaintGrowthDot();
            Assert.IsTrue(bar.GrowthDot);
            FacilityGrowth.MarkSeen();
            bar.PaintGrowthDot();
            Assert.IsFalse(bar.GrowthDot);
        }

        // ----- Where they stand -----

        static FacilityYardBox Box(Vector2 center, Vector2 half)
        {
            return FacilityYardBox.Rect(center - half, center + half);
        }

        [Test]
        public void EveryStage_StandsClearOfTheTrucksAndThePlaces()
        {
            var routes = new FacilityYardRoutes(FacilityPlotLayout.Default);
            var boxes = new List<(string, FacilityYardBox)>
            {
                ("the flag pole", Box(FacilityGrowthLayout.FlagFoot, Vector2.one * 0.35f)),
                ("the gate's north post", Box(new Vector2(0f, FacilityGrowthLayout.FrameNorth), Vector2.one * 0.25f)),
                ("the gate's south post", Box(new Vector2(0f, FacilityGrowthLayout.FrameSouth), Vector2.one * 0.25f)),
                ("the rest corner", FacilityYardBox.Rect(FacilityGrowthLayout.RestMin, FacilityGrowthLayout.RestMax))
            };
            for (var i = 0; i < FacilityGrowthLayout.LaneLamps; i++)
                boxes.Add(("lane lamp " + i, Box(FacilityGrowthLayout.LaneLamp(i), Vector2.one * 0.15f)));
            for (var i = 0; i < FacilityGrowthLayout.Shrubs; i++)
                boxes.Add(("shrub " + i, Box(FacilityGrowthLayout.Shrub(i), Vector2.one * 0.7f)));

            foreach (var (what, box) in boxes)
            {
                foreach (var truck in FacilityYardDecorTests.Footprints)
                    Assert.GreaterOrEqual(truck.Gap(box), FacilityYardDecorTests.MoveClearance, what + " is in a truck's path near " + truck.Center);
                for (var i = 0; i < FacilityYardDecor.PalletStackCount; i++)
                    Assert.Greater(FacilityYardDecor.PalletStack(i).Box.Gap(box), 0f, what + " in pallet stack " + i);
            }

            for (var loop = 0; loop < FacilityYardDecor.LoopCount; loop++)
            {
                var corners = FacilityYardDecor.WorkerLoop(loop);
                for (var c = 0; c < corners.Length; c++)
                {
                    for (var t = 0f; t < 1f; t += 0.02f)
                    {
                        var walker = Box(Vector2.Lerp(corners[c], corners[(c + 1) % corners.Length], t), Vector2.one * 0.3f);
                        foreach (var (what, box) in boxes)
                            Assert.Greater(walker.Gap(box), 0f, what + " on a worker's way at " + walker.Center);
                    }
                }
            }

            Assert.Greater(FacilityGrowthLayout.FrameClear, FacilityCameraFraming.TruckHeight + 1f, "every truck passes under the frame");
            Assert.Less(FacilityGrowthLayout.FrameNorth, routes.EntryLaneY - 2f);
            Assert.Greater(FacilityGrowthLayout.FrameSouth, routes.ExitLaneY + 2f);
            Assert.Greater(FacilityGrowthLayout.GardenY - 0.8f, routes.PlotHeight, "the garden is outside the fence");
            Assert.Less(FacilityGrowthLayout.GardenY + 0.8f, FacilitySurroundings.StreetNorth - FacilitySurroundings.FootwayWidth, "and beside the street, not on it");
        }

        [Test]
        public void TheScene_HoldsEveryStage_Off_SmallAndWithoutShadows()
        {
            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && active.isDirty && !Application.isBatchMode)
                Assert.Ignore("Save the open scene to run the facility scene test.");
            var scene = EditorSceneManager.OpenScene(FacilitySceneSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = FacilityShell.FindGrowth(scene);
                Assert.IsNotNull(view);
                Assert.AreEqual(FacilityGrowth.StageCount, view.StageCount);
                var triangles = 0;
                for (var stage = 1; stage <= view.StageCount; stage++)
                {
                    var part = view.Stage(stage);
                    Assert.IsFalse(part.gameObject.activeSelf, "stage " + stage + " is off until the server's count opens it");
                    var renderers = part.GetComponentsInChildren<MeshRenderer>(true);
                    Assert.That(renderers.Length, Is.InRange(1, 8), "stage " + stage + ": one renderer per material");
                    foreach (var renderer in renderers)
                    {
                        Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, renderer.shadowCastingMode, renderer.name);
                        Assert.IsFalse(renderer.gameObject.isStatic, renderer.name + " rises with its stage");
                        var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                        for (var sub = 0; sub < mesh.subMeshCount; sub++)
                            triangles += (int)(mesh.GetIndexCount(sub) / 3);
                    }
                }

                Assert.LessOrEqual(triangles, 900, "all five together");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
