using System;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The delivery result card: values only from the backend's completed getMyDeliveries row,
    /// "—" for what the backend does not send (score), inside the map viewport between the map
    /// header and the tab bar at 2868x1320, 1920x1080 and 932x430, and reachable from the
    /// Contracts panel for a completed contract.
    /// </summary>
    public sealed class MapContractResultTests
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

        static readonly string[] ResultKeys =
        {
            OpsContent.ResultTitle,
            OpsContent.ResultReward,
            OpsContent.ResultDuration,
            OpsContent.ResultCompanyScore,
            OpsContent.ResultNet,
            OpsContent.ResultGross,
            OpsContent.ResultFuel,
            OpsContent.ResultDriver,
            OpsContent.ResultMaintenance,
            OpsContent.ResultToll,
            OpsContent.ResultContinue,
            OpsContent.JobsResult
        };

        const string DoneDelivery = "delivery_antalya_adana";

        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            MapRoadDeliveryStore.ClearOverride();
            MapJobsStore.ClearOverride();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            if (_root != null)
                Object.DestroyImmediate(_root);
        }

        [Test]
        public void Result_ValuesComeFromTheBackendRow()
        {
            var culture = CultureInfo.GetCultureInfo("en-US");
            var result = Done(DoneDelivery, "150000", "LGC", 2, "2026-10-20T12:00:00.000Z", "2026-10-20T14:30:00.000Z");
            Assert.IsTrue(result.TryRewardAmount(out var amount));
            Assert.AreEqual(1500.00m, amount, "minor units moved two places, nothing else");
            Assert.AreEqual(LocalizedFormatting.Money(1500.00m, "LGC", culture), result.RewardText(culture));
            Assert.AreEqual("1,500 LGC", result.RewardText(culture), "whole LGC, no decimals (12 Dec)");
            Assert.IsTrue(result.TryTripTime(out var trip));
            Assert.AreEqual(TimeSpan.FromMinutes(150), trip);
            Assert.AreEqual(LocalizedFormatting.Duration(TimeSpan.FromMinutes(150), culture), result.TripTimeText(culture));
            Assert.AreEqual("1.500 LGC", result.RewardText(CultureInfo.GetCultureInfo("tr-TR")));

            // The currency is the backend's, never the locale's.
            var synthetic = Done(DoneDelivery, "8", "TST", 2, "", "");
            Assert.AreEqual("0 TST", synthetic.RewardText(culture), "a fraction is dropped toward zero");
        }

        [Test]
        public void Result_MissingFieldsShowADash()
        {
            var culture = CultureInfo.GetCultureInfo("en-US");
            var dash = LocalizedFormatting.Missing;
            Assert.AreEqual("—", dash);

            var result = Done(DoneDelivery, "150000", "LGC", 2, "2026-10-20T12:00:00.000Z", "2026-10-20T14:30:00.000Z");
            Assert.IsFalse(result.HasCompanyScore, "a row without companyScoreDelta has no score");
            Assert.AreEqual(dash, result.CompanyScoreText(culture));
            Assert.IsFalse(result.HasSettlement, "a v1 row has no settlement");
            Assert.AreEqual(result.RewardText(culture), result.HeadlineText(culture), "v1 falls back to the gross reward");
            Assert.AreEqual(dash, result.GrossText(culture));
            Assert.AreEqual(dash, result.CostText(MapDeliveryCost.Fuel, culture));

            Assert.AreEqual(dash, Done(DoneDelivery, "", "LGC", 2, "", "").RewardText(culture), "no reward");
            Assert.AreEqual(dash, Done(DoneDelivery, "1.5", "LGC", 2, "", "").RewardText(culture), "not minor units");
            Assert.AreEqual(dash, Done(DoneDelivery, "-5", "LGC", 2, "", "").RewardText(culture), "negative");
            Assert.AreEqual(dash, Done(DoneDelivery, "100", "", 2, "", "").RewardText(culture), "no currency");
            Assert.AreEqual(dash, Done(DoneDelivery, "100", "LGC", 6, "", "").RewardText(culture), "scale not shown exactly");
            Assert.AreEqual(dash, Done(DoneDelivery, "100", "LGC", -1, "", "").RewardText(culture), "bad scale");

            Assert.AreEqual(dash, Done(DoneDelivery, "1", "LGC", 2, "", "2026-10-20T14:30:00.000Z").TripTimeText(culture), "no start");
            Assert.AreEqual(dash, Done(DoneDelivery, "1", "LGC", 2, "2026-10-20T12:00:00.000Z", "").TripTimeText(culture), "no arrival");
            Assert.AreEqual(dash, Done(DoneDelivery, "1", "LGC", 2, "not a time", "2026-10-20T14:30:00.000Z").TripTimeText(culture));
            Assert.AreEqual(
                dash,
                Done(DoneDelivery, "1", "LGC", 2, "2026-10-20T14:30:00.000Z", "2026-10-20T12:00:00.000Z").TripTimeText(culture),
                "arrival before start");
        }

        [Test]
        public void Settlement_ShowsNetWithTheFourCostsFromTheModel()
        {
            var culture = CultureInfo.GetCultureInfo("en-US");
            var result = Net(DoneDelivery);
            Assert.IsTrue(result.HasSettlement);
            Assert.AreEqual("1,180 LGC", result.HeadlineText(culture), "the headline is the backend's net reward");
            Assert.AreEqual(LocalizedFormatting.Money(1180.00m, "LGC", culture), result.HeadlineText(culture));
            Assert.AreEqual("1,500 LGC", result.GrossText(culture));
            Assert.AreEqual("\u2212200 LGC", result.CostText(MapDeliveryCost.Fuel, culture));
            Assert.AreEqual("\u221280 LGC", result.CostText(MapDeliveryCost.Driver, culture));
            Assert.AreEqual("\u221225 LGC", result.CostText(MapDeliveryCost.Maintenance, culture));
            Assert.AreEqual("0 LGC", result.CostText(MapDeliveryCost.Toll, culture), "a zero cost has no minus sign");
            Assert.AreEqual("1.180 LGC", result.HeadlineText(CultureInfo.GetCultureInfo("tr-TR")));

            // The client shows the backend's amounts; it does not recompute net from gross and costs.
            var odd = new MapDeliveryResult(
                DoneDelivery, "c", "antalya", "adana", "timber", "150000", "LGC", 2, "", "", "",
                new MapDeliverySettlement("150000", "1", "1", "1", "1", "4", "99", "LGC", 2));
            Assert.AreEqual("0 LGC", odd.HeadlineText(culture), "0.99 shows as 0: never rounded up");

            // Amounts that cannot be shown appear as the dash, never as a guess.
            var broken = new MapDeliveryResult(
                DoneDelivery, "c", "antalya", "adana", "timber", "150000", "LGC", 2, "", "", "",
                new MapDeliverySettlement("150000", "x", "1", "1", "1", "4", "", "LGC", 2));
            Assert.AreEqual(LocalizedFormatting.Missing, broken.HeadlineText(culture));
            Assert.AreEqual(LocalizedFormatting.Missing, broken.CostText(MapDeliveryCost.Fuel, culture));
        }

        [Test]
        public void Bridge_KeepsCompletedRowsBesideTheActiveRoadList()
        {
            var page = new ClientDeliveryPage(
                new[]
                {
                    Row("delivery_active", "contract_active", "active", "izmir", "istanbul", "6", "", ""),
                    Row(DoneDelivery, "contract_done", "completed", "antalya", "adana", "150000", "2026-10-20T12:00:00.000Z", "2026-10-20T14:30:00.000Z"),
                    Row("", "contract_broken", "completed", "antalya", "adana", "1", "", "")
                },
                "");
            var snapshot = ClientStoreBridge.Road(page);
            Assert.AreEqual(MapRoadDeliveryStatus.Ready, snapshot.Status);
            Assert.AreEqual(1, snapshot.Items.Length, "road traffic stays active-only");
            Assert.AreEqual("delivery_active", snapshot.Items[0].DeliveryId);
            Assert.AreEqual(1, snapshot.Completed.Length, "a row without an id is dropped");
            Assert.IsTrue(snapshot.TryGetCompleted(DoneDelivery, out var done));
            Assert.AreEqual("contract_done", done.ContractId);
            Assert.AreEqual("150000", done.Reward);
            Assert.AreEqual("LGC", done.Currency);
            Assert.AreEqual(2, done.Scale);
            Assert.AreEqual("2026-10-20T12:00:00.000Z", done.StartedAt);
            Assert.AreEqual("2026-10-20T14:30:00.000Z", done.ExpectedArrivalAt);
            Assert.IsFalse(snapshot.TryGetCompleted("delivery_active", out _));
            Assert.IsTrue(snapshot.WithSelected("delivery_active").TryGetCompleted(DoneDelivery, out _), "selection keeps the results");
            Assert.IsFalse(default(MapRoadDeliverySnapshot).TryGetCompleted(DoneDelivery, out _));
        }

        [Test]
        public void Bridge_CarriesTheSettlementToTheResult()
        {
            Assert.IsTrue(ClientReadParser.TryDeliveries(
                ClientSettlementParserTests.Page(ClientSettlementParserTests.Item("d1", "completed", ClientSettlementParserTests.Settlement()), ClientSettlementParserTests.Item("d2", "completed", null)),
                out var page));
            var snapshot = ClientStoreBridge.Road(page);
            Assert.IsTrue(snapshot.TryGetCompleted("d1", out var net));
            Assert.IsTrue(net.HasSettlement);
            Assert.AreEqual("118000", net.Settlement.NetReward);
            Assert.AreEqual("20000", net.Settlement.Cost(MapDeliveryCost.Fuel));
            Assert.AreEqual("8000", net.Settlement.Cost(MapDeliveryCost.Driver));
            Assert.AreEqual("2500", net.Settlement.Cost(MapDeliveryCost.Maintenance));
            Assert.AreEqual("0", net.Settlement.Cost(MapDeliveryCost.Toll));
            Assert.IsTrue(snapshot.TryGetCompleted("d2", out var v1));
            Assert.IsFalse(v1.HasSettlement);
        }

        [Test]
        public void Watch_OpensOnlyForDeliveriesCompletedDuringTheSession()
        {
            MapSceneSetup.EnsureLocalization();
            var view = Standalone();
            var history = Done("delivery_old", "100", "LGC", 2, "", "");
            view.Observe(Snapshot(history));
            Assert.IsFalse(view.IsOpen, "the first snapshot is only a baseline");

            var first = Done("delivery_first", "150000", "LGC", 2, "2026-10-20T12:00:00.000Z", "2026-10-20T14:30:00.000Z");
            var second = Done("delivery_second", "2500", "LGC", 2, "", "");
            view.Observe(Snapshot(history, first, second));
            Assert.IsTrue(view.IsOpen);
            Assert.AreEqual("delivery_first", view.Shown.DeliveryId);
            Assert.AreEqual(1, view.PendingCount, "the second waits behind the first");

            view.Observe(Snapshot(history, first, second));
            Assert.AreEqual("delivery_first", view.Shown.DeliveryId, "a repeated read changes nothing");
            Assert.AreEqual(1, view.PendingCount);

            view.Continue();
            Assert.IsTrue(view.IsOpen);
            Assert.AreEqual("delivery_second", view.Shown.DeliveryId);
            view.Continue();
            Assert.IsFalse(view.IsOpen);
            Assert.AreEqual(0, view.PendingCount);

            view.Observe(MapRoadDeliverySnapshot.Loading());
            Assert.IsFalse(view.IsOpen, "loading is ignored");

            // Sign-out resets the baseline: the next user's history does not pop up.
            view.Observe(MapRoadDeliverySnapshot.Unconfigured());
            view.Observe(Snapshot(history, first, second, Done("delivery_other", "1", "LGC", 2, "", "")));
            Assert.IsFalse(view.IsOpen);
        }

        [Test]
        public void FirstVisit_ShowsTheCityOnce_AfterTheMoneyIsCollected()
        {
            MapSceneSetup.EnsureLocalization();
            var view = Standalone();
            Assert.IsTrue(view.ShowClaimed(Scored("delivery_first_visit", 10, "tr-65-van")));
            Assert.IsNull(Visit(view), "not before the money");
            view.Continue();
            var overlay = Visit(view);
            Assert.IsNotNull(overlay);
            Assert.IsTrue(overlay.IsOpen);
            Assert.AreEqual(RewardSource.City, overlay.Current.Source);
            Assert.AreEqual("tr-65-van", overlay.Current.CityId);
            Assert.AreEqual(15, overlay.Current.Xp);
            overlay.Skip();
            overlay.Skip();
            Assert.IsFalse(overlay.IsOpen);

            // A city the company knows already: the card only closes.
            Assert.IsTrue(view.ShowClaimed(Scored("delivery_again", 10)));
            view.Continue();
            Assert.IsFalse(overlay.IsOpen);
        }

        static RewardOverlay Visit(MapContractResultView view)
        {
            return view.GetComponentInParent<Canvas>().rootCanvas.GetComponentInChildren<RewardOverlay>(true);
        }

        [Test]
        public void Picture_ShowsTheArrivalCity_BesideTheHeadsWords_AndTakesNoRoom()
        {
            MapSceneSetup.EnsureLocalization();
            var view = Standalone();
            view.Place(new Rect(0f, 0f, 1920f, 1000f), 1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.IsTrue(view.Show(Done(DoneDelivery, "150000", "LGC", 2, "", "")));
            var bare = MapContractResultLayout.Evaluate(new Rect(0f, 0f, 1920f, 1000f), 1920f, 1080f, view.BreakdownVisible, view.ScoreVisible);
            Assert.AreEqual(bare.Card, view.PlacedMetrics.Card, "the card is as large as without a picture");
            Assert.IsTrue(view.Picture.gameObject.activeInHierarchy, "the arrival city's picture");
            Assert.AreSame(MapCityBanners.Get(view.Shown.DestinationCityId), view.Picture.texture);
            Assert.IsFalse(view.Picture.raycastTarget);
            var picture = view.Picture.rectTransform.rect;
            Assert.Greater(picture.width, 100f);
            Assert.Less(picture.height, view.PlacedMetrics.Card.height * 0.6f, "only the head");
        }

        [Test]
        public void RewardMoment_ScalesAndFadesTheReward()
        {
            MapSceneSetup.EnsureLocalization();
            var view = Standalone();
            view.Place(new Rect(0f, 0f, 1920f, 1000f), 1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.IsTrue(view.Show(Done(DoneDelivery, "150000", "LGC", 2, "", "")));
            Assert.AreEqual(1f, view.RewardScale, 0.0001f, "edit mode shows the end state");
            view.RestartRewardMoment();
            Assert.IsTrue(view.RewardMomentRunning);
            Assert.Less(view.RewardScale, 1f);
            Assert.AreEqual(0f, view.RewardAlpha, 0.0001f);
            view.Tick(MapContractResultView.RewardMomentSeconds * 0.5f);
            Assert.Greater(view.RewardAlpha, 0f);
            Assert.Less(view.RewardAlpha, 1f);
            view.Tick(float.NaN);
            view.Tick(MapContractResultView.RewardMomentSeconds);
            Assert.IsFalse(view.RewardMomentRunning);
            Assert.AreEqual(1f, view.RewardScale, 0.0001f);
            Assert.AreEqual(1f, view.RewardAlpha, 0.0001f);
        }

        [Test]
        public void ResultCard_StaysBetweenTheBarsWithBackendValues()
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
                var done = Done(DoneDelivery, "150000", "LGC", 2, "2026-10-20T12:00:00.000Z", "2026-10-20T14:30:00.000Z");
                var noTimes = Done("delivery_no_times", "2500", "LGC", 2, "", "");
                var net = Net("delivery_net");
                var scored = Scored("delivery_scored", 1174);
                MapRoadDeliveryStore.Override(MapRoadDeliverySnapshot.Fixture(
                    MapRoadDeliveryStatus.Empty,
                    null,
                    "",
                    new[] { done, noTimes, net, scored }));

                for (var s = 0; s < Screens.Length; s++)
                {
                    var w = Screens[s].x;
                    var h = Screens[s].y;
                    var safe = Safes[s];
                    var label = w + "x" + h;
                    shell.Apply(w, h, safe);
                    bar.Apply(w, h, safe);
                    Assert.IsTrue(shell.ShowDeliveryResult(DoneDelivery), label);
                    var view = shell.Result;
                    Assert.IsNotNull(view, label);
                    Assert.IsTrue(view.IsOpen, label);

                    // v1: the gross reward labelled as reward, no breakdown, no score tile.
                    var culture = LocaleService.CurrentCulture;
                    Assert.AreEqual(done.RewardText(culture), view.HeadlineText, label);
                    Assert.AreEqual(Ops(OpsContent.ResultReward), view.HeadlineLabelText, label);
                    Assert.IsFalse(view.BreakdownVisible, label + " v1 has no breakdown");
                    Assert.IsFalse(view.GrossVisible, label);
                    Assert.IsFalse(view.ScoreVisible, label + " the Company Score tile is hidden");
                    Assert.AreEqual(done.TripTimeText(culture), view.DurationText, label);
                    Assert.IsFalse(string.IsNullOrEmpty(view.TitleText), label);
                    Assert.IsFalse(string.IsNullOrEmpty(view.ContinueText), label);
                    StringAssert.Contains("→", view.RouteText, label);
                    AssertNoRawKeys(view, label);

                    var m = view.PlacedMetrics;
                    var viewport = shell.Viewport;
                    var tabTop = AppTabBarLayout.Evaluate(w, h, safe).Top;
                    Assert.GreaterOrEqual(viewport.yMin, tabTop - 0.5f, label + " viewport over the tab bar");
                    Assert.LessOrEqual(viewport.yMax, shell.HeaderRect.yMin + 0.5f, label + " viewport under the top bar");
                    Assert.AreEqual(viewport, view.BlockerScreenRect, label + " the blocker covers only the viewport");
                    AssertInside(viewport, m.Card, label + " card");
                    AssertInside(safe, m.Card, label + " card in safe area");
                    var point = MapCommandLayout.PointScale(w, h);
                    Assert.GreaterOrEqual(
                        m.Card.height,
                        MapContractResultLayout.NeededPoints(44f) * point - 0.5f,
                        label + " the whole card fits");
                    AssertInside(m.Card, m.Icon, label + " icon");
                    AssertInside(m.Card, m.Title, label + " title");
                    AssertInside(m.Card, m.Route, label + " route");
                    AssertInside(m.Card, m.Button, label + " continue");
                    AssertBody(m, label + " v1");
                    Assert.IsFalse(m.HasBreakdown, label);
                    Assert.IsFalse(m.HasScore, label);

                    var touch = MapCommandLayout.TouchPixels(w, h) - 0.5f;
                    Assert.GreaterOrEqual(m.Button.height, touch, label + " continue height");
                    Assert.GreaterOrEqual(m.Button.width, touch, label + " continue width");
                    AssertReadable(view, w, h, label);

                    // v2: net headline, gross line and the four costs, still between the bars.
                    Assert.IsTrue(shell.ShowDeliveryResult("delivery_net"), label);
                    Assert.AreEqual(net.HeadlineText(culture), view.HeadlineText, label);
                    Assert.AreEqual(Ops(OpsContent.ResultNet), view.HeadlineLabelText, label);
                    Assert.IsTrue(view.GrossVisible, label);
                    StringAssert.Contains(net.GrossText(culture), view.GrossText, label);
                    Assert.IsTrue(view.BreakdownVisible, label);
                    for (var i = 0; i < MapContractResultLayout.CostRows; i++)
                    {
                        Assert.AreEqual(net.CostText((MapDeliveryCost)i, culture), view.CostText(i), label + " cost " + i);
                        Assert.IsFalse(string.IsNullOrEmpty(view.CostLabelText(i)), label + " cost label " + i);
                    }

                    Assert.AreEqual(Ops(OpsContent.ResultFuel), view.CostLabelText(0), label);
                    Assert.AreEqual(Ops(OpsContent.ResultToll), view.CostLabelText(3), label);
                    Assert.IsFalse(view.ScoreVisible, label);
                    Assert.IsFalse(view.XpChip.gameObject.activeSelf, label + " no XP named by the server: no chip");
                    m = view.PlacedMetrics;
                    Assert.IsTrue(m.HasBreakdown, label);
                    AssertInside(viewport, m.Card, label + " v2 card");
                    AssertInside(m.Card, m.Button, label + " v2 continue");
                    AssertBody(m, label + " v2");
                    Assert.GreaterOrEqual(m.Button.height, touch, label + " v2 continue height");
                    AssertNoRawKeys(view, label + " v2");
                    AssertReadable(view, w, h, label + " v2");

                    // Day 7: the backend's companyScoreDelta fills the "Puan" tile, next to the bonus.
                    Assert.IsTrue(shell.ShowDeliveryResult("delivery_scored"), label);
                    Assert.IsTrue(view.ScoreVisible, label + " the Company Score tile shows");
                    Assert.AreEqual(scored.CompanyScoreText(culture), view.ScoreText, label);
                    StringAssert.StartsWith("+", view.ScoreText, label);
                    Assert.AreEqual(Ops(OpsContent.ResultCompanyScore), view.ScoreLabelText, label);
                    m = view.PlacedMetrics;
                    Assert.IsTrue(m.HasScore, label);
                    Assert.IsTrue(m.HasBreakdown, label);
                    AssertInside(viewport, m.Card, label + " scored card");
                    AssertInside(safe, m.Card, label + " scored card in safe area");
                    AssertBody(m, label + " scored");

                    // 2 Jan 2027: the XP the job gave stands at the right end of the money's line, whole and clear of it.
                    Assert.IsTrue(view.XpChip.gameObject.activeSelf, label + " the XP chip");
                    Assert.AreEqual("+14 XP", view.XpText, label);
                    var xpLabel = view.XpChip.GetComponentInChildren<UnityEngine.UI.Text>();
                    Assert.LessOrEqual(xpLabel.preferredWidth, xpLabel.rectTransform.rect.width + 0.5f, label + " whole");
                    var chip = Drawn(view.XpChip);
                    var line = Drawn((RectTransform)view.XpChip.parent);
                    Assert.IsTrue(line.xMin <= chip.xMin && chip.xMax <= line.xMax + 0.5f && line.yMin <= chip.yMin && chip.yMax <= line.yMax, label + " the chip inside the money's plate " + chip + " " + line);
                    Assert.LessOrEqual(Drawn(view.HeadlineRect).xMax, chip.xMin + 0.5f, label + " the money ends before the chip");
                    Assert.GreaterOrEqual(m.Button.height, touch, label + " scored continue height");
                    AssertNoRawKeys(view, label + " scored");
                    AssertReadable(view, w, h, label + " scored");

                    // A missing duration shows the dash; continue closes the card.
                    Assert.IsTrue(shell.ShowDeliveryResult("delivery_no_times"), label);
                    Assert.AreEqual(LocalizedFormatting.Missing, view.DurationText, label);
                    Assert.AreEqual(noTimes.RewardText(culture), view.HeadlineText, label);
                    view.ContinueButton.onClick.Invoke();
                    Assert.IsFalse(view.IsOpen, label);
                    Assert.IsFalse(shell.ShowDeliveryResult("delivery_unknown"), label + " only backend results open");
                    Assert.IsFalse(view.IsOpen, label);
                }
            }
            finally
            {
                MapRoadDeliveryStore.ClearOverride();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void ContractsPanel_OpensTheResultOfACompletedContract()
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
                MapJobsStore.Override(MapJobsFixtures.HistorySelected());
                MapRoadDeliveryStore.Override(MapRoadDeliverySnapshot.Fixture(
                    MapRoadDeliveryStatus.Empty,
                    null,
                    "",
                    new[] { Done(DoneDelivery, "800", "TST", 2, "2026-11-05T18:00:00.000Z", "2026-11-05T20:00:00.000Z") }));

                for (var s = 0; s < Screens.Length; s++)
                {
                    var w = Screens[s].x;
                    var h = Screens[s].y;
                    var label = w + "x" + h;
                    shell.Apply(w, h, Safes[s]);
                    bar.Apply(w, h, Safes[s]);
                    bar.TabButton(AppTab.Contracts).onClick.Invoke();
                    var jobs = shell.Management.Jobs;
                    jobs.SetCategory(MapJobCategory.History);
                    jobs.Select("done_antalya_adana");
                    Assert.IsTrue(jobs.DetailVisible, label);
                    Assert.IsFalse(jobs.AcceptVisible, label);
                    Assert.IsTrue(jobs.ResultVisible, label + " a completed contract offers its result");
                    var hit = jobs.ResultHitPixels();
                    var touch = MapCommandLayout.TouchPixels(w, h) - 0.5f;
                    Assert.GreaterOrEqual(hit.height, touch, label);
                    Assert.GreaterOrEqual(hit.width, touch, label);
                    Assert.IsFalse(jobs.ActionsOverlap(), label);

                    Assert.IsTrue(jobs.TryShowResult(), label);
                    Assert.IsTrue(shell.Result.IsOpen, label);
                    Assert.AreEqual(DoneDelivery, shell.Result.Shown.DeliveryId, label);
                    shell.Result.Continue();
                    Assert.IsFalse(shell.Result.IsOpen, label);

                    // An open contract has no result to show.
                    jobs.SetCategory(MapJobCategory.Available);
                    Assert.IsFalse(jobs.ResultVisible, label);
                    Assert.IsFalse(jobs.TryShowResult(), label);
                    shell.CloseContext();
                }

                // Without the backend's completed row, the action stays hidden.
                MapRoadDeliveryStore.Override(MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Empty, null));
                shell.Apply(1920f, 1080f, Safes[1]);
                bar.TabButton(AppTab.Contracts).onClick.Invoke();
                shell.Management.Jobs.SetCategory(MapJobCategory.History);
                shell.Management.Jobs.Select("done_antalya_adana");
                Assert.IsFalse(shell.Management.Jobs.ResultVisible);
            }
            finally
            {
                MapJobsStore.ClearOverride();
                MapRoadDeliveryStore.ClearOverride();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void ResultKeys_ExistInEnglishTurkishAndGerman()
        {
            MapSceneSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.IsNotNull(collection);
            for (var k = 0; k < ResultKeys.Length; k++)
            {
                var key = ResultKeys[k];
                CollectionAssert.Contains(OpsContent.Keys, key);
                var line = Line(key);
                for (var l = 0; l < Locales.Length; l++)
                {
                    var value = Value(collection, Locales[l], key);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value), key + " " + Locales[l]);
                    var expected = l == 0 ? line.English : l == 1 ? line.Turkish : line.German;
                    Assert.AreEqual(expected, value, key + " " + Locales[l]);
                }
            }

            Assert.AreEqual("Teslimat tamamlandı", Value(collection, LocaleCodes.Turkish, OpsContent.ResultTitle));
            Assert.AreEqual("Ödül", Value(collection, LocaleCodes.Turkish, OpsContent.ResultReward));
            Assert.AreEqual("Vergütung", Value(collection, LocaleCodes.German, OpsContent.ResultReward));
            Assert.AreEqual("Şirket Puanı", Value(collection, LocaleCodes.Turkish, OpsContent.ResultCompanyScore));
            Assert.AreEqual("Firmenpunkte", Value(collection, LocaleCodes.German, OpsContent.ResultCompanyScore));
            Assert.AreEqual("Company Score", Value(collection, LocaleCodes.English, OpsContent.ResultCompanyScore));
            Assert.AreEqual("Otoyol", Value(collection, LocaleCodes.Turkish, OpsContent.ResultToll));
        }

        MapContractResultView Standalone()
        {
            _root = new GameObject("ResultRoot", typeof(RectTransform), typeof(Canvas));
            var item = new GameObject(MapContractResultView.RootName, typeof(RectTransform));
            item.transform.SetParent(_root.transform, false);
            return item.AddComponent<MapContractResultView>();
        }

        static MapDeliveryResult Done(string id, string reward, string currency, int scale, string started, string arrival)
        {
            return new MapDeliveryResult(
                id,
                "contract_" + id,
                "antalya",
                "adana",
                "timber",
                reward,
                currency,
                scale,
                started,
                arrival,
                string.IsNullOrEmpty(arrival) ? "" : arrival);
        }

        /// <summary>A v2 delivery: gross 1500.00, costs 200 + 80 + 25 + 0, net 1180.00 LGC (backend values).</summary>
        static MapDeliveryResult Net(string id)
        {
            return new MapDeliveryResult(
                id,
                "contract_" + id,
                "izmir",
                "ankara",
                "timber",
                "150000",
                "LGC",
                2,
                "2026-10-20T12:00:00.000Z",
                "2026-10-20T15:00:00.000Z",
                "2026-10-20T15:00:00.000Z",
                new MapDeliverySettlement("150000", "20000", "8000", "2500", "0", "30500", "118000", "LGC", 2));
        }

        /// <summary>A v2 delivery with a warehouse bonus and the backend's Company Score contribution.</summary>
        static MapDeliveryResult Scored(string id, int delta, string visited = "")
        {
            return new MapDeliveryResult(
                id,
                "contract_" + id,
                "ankara",
                "bursa",
                "timber",
                "150000",
                "LGC",
                2,
                "2026-12-11T09:00:00.000Z",
                "2026-12-11T13:00:00.000Z",
                "2026-12-11T13:00:00.000Z",
                new MapDeliverySettlement("150000", "20000", "8000", "2500", "0", "30500", "135700", "LGC", 2, 1500, "17700"),
                false,
                delta,
                xpGained: 14,
                visitCityId: visited,
                visitXp: visited.Length > 0 ? 15 : 0);
        }

        static Rect Drawn(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        static string Ops(string key)
        {
            var table = UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase.GetTable(
                OpsContent.Table,
                UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale) as UnityEngine.Localization.Tables.StringTable;
            var entry = table != null ? table.GetEntry(key) : null;
            Assert.IsNotNull(entry, key);
            return entry.GetLocalizedString();
        }

        /// <summary>Every body block sits inside the card, clear of the route and the button and of each other.</summary>
        static void AssertBody(MapContractResultLayout.Metrics m, string label)
        {
            var blocks = new System.Collections.Generic.List<Rect> { m.Earnings, m.Duration };
            if (m.HasBreakdown)
                blocks.Add(m.Breakdown);
            if (m.HasScore)
                blocks.Add(m.Score);
            for (var i = 0; i < blocks.Count; i++)
            {
                AssertInside(m.Card, blocks[i], label + " block " + i);
                Assert.IsFalse(blocks[i].Overlaps(m.Button), label + " block " + i + " over continue");
                Assert.IsFalse(blocks[i].Overlaps(m.Route), label + " block " + i + " over route");
                for (var j = i + 1; j < blocks.Count; j++)
                    Assert.IsFalse(blocks[i].Overlaps(blocks[j]), label + " blocks " + i + "/" + j);
            }

            if (!m.HasBreakdown)
                return;
            for (var i = 0; i < MapContractResultLayout.CostRows; i++)
            {
                AssertInside(m.Breakdown, m.CostRow(i), label + " cost row " + i);
                for (var j = i + 1; j < MapContractResultLayout.CostRows; j++)
                    Assert.IsFalse(m.CostRow(i).Overlaps(m.CostRow(j)), label + " cost rows " + i + "/" + j);
            }
        }

        static MapRoadDeliverySnapshot Snapshot(params MapDeliveryResult[] completed)
        {
            return MapRoadDeliverySnapshot.Fixture(MapRoadDeliveryStatus.Empty, null, "", completed);
        }

        static ClientDeliveryRow Row(
            string id,
            string contractId,
            string status,
            string origin,
            string destination,
            string reward,
            string started,
            string arrival)
        {
            return new ClientDeliveryRow(
                id,
                contractId,
                status,
                origin,
                destination,
                "route",
                "timber",
                new[] { new ClientDeliveryAsset("starter_truck", "truck"), new ClientDeliveryAsset("starter_driver", "driver") },
                started,
                arrival,
                false,
                status == "completed" ? arrival : "",
                reward,
                "LGC",
                2);
        }

        static OpsContent.Line Line(string key)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                if (OpsContent.Lines[i].Key == key)
                    return OpsContent.Lines[i];
            }

            Assert.Fail(key);
            return default;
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

        static void AssertInside(Rect outer, Rect inner, string label)
        {
            Assert.IsTrue(ShellFrameLayout.Contains(outer, inner), label + " " + inner + " in " + outer);
        }

        static void AssertNoRawKeys(MapContractResultView view, string label)
        {
            var texts = view.Texts;
            for (var i = 0; i < texts.Length; i++)
                StringAssert.DoesNotStartWith("ops.", texts[i].text ?? "", label + " " + texts[i].name);
        }

        static void AssertReadable(MapContractResultView view, float w, float h, string label)
        {
            var scale = MapHudLayout.CanvasScale(w, h);
            var point = MapCommandLayout.PointScale(w, h);
            var texts = view.Texts;
            var checkedAny = false;
            for (var i = 0; i < texts.Length; i++)
            {
                if (!texts[i].enabled || string.IsNullOrEmpty(texts[i].text))
                    continue;

                checkedAny = true;
                var points = texts[i].fontSize * scale / point;
                Assert.GreaterOrEqual(points, MapContractResultLayout.MinReadablePoints * 0.95f, label + " " + texts[i].name + " " + points + " pt");
            }

            Assert.IsTrue(checkedAny, label);
        }
    }
}
