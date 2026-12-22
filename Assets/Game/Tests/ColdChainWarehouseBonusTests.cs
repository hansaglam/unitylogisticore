using System.Collections;
using System.Collections.Generic;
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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LogistiCore.Tests
{
    /// <summary>
    /// 8 December rules on the client: the backend's "coldChain" flag on contract and delivery rows
    /// (absent = false) shown as a cold cargo mark on contract rows, the contract detail and the
    /// facility shipment card; and the settlement's "warehouseBonusBps"/"warehouseBonus" shown as a
    /// breakdown row on the delivery result card only when present and above zero. The client parses
    /// and shows; it never computes a bonus.
    /// </summary>
    public sealed class ColdChainWarehouseBonusTests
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

        static readonly string[] NewKeys =
        {
            OpsContent.ColdChain,
            OpsContent.ResultWarehouseBonus,
            OpsContent.ResultWarehouseBonusShare,
            OpsContent.BuildStructureColdRoom,
            OpsContent.BuildEffectColdRoom,
            OpsContent.BuildDemo,
            OpsContent.BuildDemoValue
        };

        const string ColdId = "contract_cold";
        const string PlainId = "contract_plain";

        Scene _scene;

        [TearDown]
        public void TearDown()
        {
            MapJobsStore.ClearOverride();
            MapRoadDeliveryStore.ClearOverride();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        // ---- Cold chain parsing ----

        [Test]
        public void Contracts_ReadColdChainAndTreatAbsenceAsFalse()
        {
            var cold = Contract(ColdId);
            cold["coldChain"] = true;
            var off = Contract("contract_off");
            off["coldChain"] = false;
            var absent = Contract(PlainId);
            var nulled = Contract("contract_null");
            nulled["coldChain"] = null;
            var text = Contract("contract_text");
            text["coldChain"] = "true";

            Assert.IsTrue(ClientReadParser.TryContracts(Page(cold, off, absent, nulled, text), out var page));
            Assert.AreEqual(5, page.Items.Length, "a bad flag does not fail the page");
            Assert.IsTrue(page.Items[0].ColdChain);
            Assert.IsFalse(page.Items[1].ColdChain);
            Assert.IsFalse(page.Items[2].ColdChain, "an older backend sends no flag");
            Assert.IsFalse(page.Items[3].ColdChain);
            Assert.IsFalse(page.Items[4].ColdChain, "only a real bool counts");

            var jobs = ClientStoreBridge.Jobs(page);
            Assert.IsTrue(jobs.Items[0].ColdChain, "the bridge carries the flag to the jobs row");
            Assert.IsFalse(jobs.Items[2].ColdChain);
            var withDelivery = jobs.Items[0].WithDelivery("d1", MapJobDeliveryStatus.Active, "", "");
            Assert.IsTrue(withDelivery.ColdChain, "joining the delivery keeps the contract's flag");
        }

        [Test]
        public void Deliveries_ReadColdChainAndCarryItToTheResult()
        {
            var cold = ClientSettlementParserTests.Item("d1", "completed", ClientSettlementParserTests.Settlement());
            cold["coldChain"] = true;
            var plain = ClientSettlementParserTests.Item("d2", "completed", null);
            var bad = ClientSettlementParserTests.Item("d3", "completed", null);
            bad["coldChain"] = 1;

            Assert.IsTrue(ClientReadParser.TryDeliveries(ClientSettlementParserTests.Page(cold, plain, bad), out var page));
            Assert.IsTrue(page.Items[0].ColdChain);
            Assert.IsFalse(page.Items[1].ColdChain);
            Assert.IsFalse(page.Items[2].ColdChain);

            var results = ClientStoreBridge.CompletedResults(page);
            Assert.AreEqual(3, results.Length);
            Assert.IsTrue(results[0].ColdChain);
            Assert.IsFalse(results[1].ColdChain);
        }

        // ---- Warehouse bonus parsing and model ----

        [Test]
        public void Settlement_ReadsTheWarehouseBonusWhenPresent()
        {
            var settlement = ClientSettlementParserTests.Settlement();
            settlement["warehouseBonusBps"] = 2100;
            settlement["warehouseBonus"] = "17700";
            settlement["netReward"] = "135700";
            Assert.IsTrue(ClientReadParser.TryDeliveries(
                ClientSettlementParserTests.Page(ClientSettlementParserTests.Item("d1", "completed", settlement)), out var page));
            var s = page.Items[0].Settlement;
            Assert.IsTrue(s.Present);
            Assert.AreEqual(2100, s.WarehouseBonusBps);
            Assert.AreEqual("17700", s.WarehouseBonus);
            Assert.AreEqual("135700", s.NetReward, "net already includes the bonus; nothing is added");

            var result = ClientStoreBridge.CompletedResults(page)[0];
            Assert.IsTrue(result.HasWarehouseBonus);
            Assert.AreEqual(2100, result.Settlement.WarehouseBonusBps);
            Assert.AreEqual("17700", result.Settlement.WarehouseBonus);

            var numbers = ClientSettlementParserTests.Settlement();
            numbers["warehouseBonusBps"] = 1500L;
            numbers["warehouseBonus"] = 9000L;
            Assert.IsTrue(ClientReadParser.TryDeliveries(
                ClientSettlementParserTests.Page(ClientSettlementParserTests.Item("d2", "completed", numbers)), out page));
            Assert.AreEqual(1500, page.Items[0].Settlement.WarehouseBonusBps);
            Assert.AreEqual("9000", page.Items[0].Settlement.WarehouseBonus);
        }

        [Test]
        public void Settlement_WithoutOrWithABadBonusKeepsTheSettlement()
        {
            var absent = ClientSettlementParserTests.Settlement();
            var bad = ClientSettlementParserTests.Settlement();
            bad["warehouseBonus"] = "12.5";
            bad["warehouseBonusBps"] = "1500";
            var negative = ClientSettlementParserTests.Settlement();
            negative["warehouseBonusBps"] = -200;
            negative["warehouseBonus"] = "-5";
            Assert.IsTrue(ClientReadParser.TryDeliveries(
                ClientSettlementParserTests.Page(
                    ClientSettlementParserTests.Item("d1", "completed", absent),
                    ClientSettlementParserTests.Item("d2", "completed", bad),
                    ClientSettlementParserTests.Item("d3", "completed", negative)),
                out var page));
            for (var i = 0; i < page.Items.Length; i++)
            {
                var s = page.Items[i].Settlement;
                Assert.IsTrue(s.Present, page.Items[i].DeliveryId + " the settlement stays");
                Assert.AreEqual(0, s.WarehouseBonusBps, page.Items[i].DeliveryId);
                Assert.AreEqual("", s.WarehouseBonus, page.Items[i].DeliveryId);
                Assert.AreEqual("118000", s.NetReward);
            }

            var results = ClientStoreBridge.CompletedResults(page);
            for (var i = 0; i < results.Length; i++)
                Assert.IsFalse(results[i].HasWarehouseBonus, results[i].DeliveryId);
        }

        [Test]
        public void Result_ShowsTheBonusOnlyWhenAboveZero()
        {
            var en = CultureInfo.GetCultureInfo("en-US");
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            var withBonus = Result("d1", 1500, "17700");
            Assert.IsTrue(withBonus.HasWarehouseBonus);
            Assert.AreEqual("+177 LGC", withBonus.WarehouseBonusText(en));
            Assert.AreEqual("+15%", withBonus.WarehouseBonusShareText(en));
            Assert.AreEqual("+%15", withBonus.WarehouseBonusShareText(tr));
            Assert.AreEqual("+15\u00A0%", withBonus.WarehouseBonusShareText(CultureInfo.GetCultureInfo("de-DE")));
            Assert.AreEqual("+21%", Result("d1", 2100, "1").WarehouseBonusShareText(en));
            Assert.AreEqual("+12.5%", Result("d1", 1250, "1").WarehouseBonusShareText(en), "an odd share keeps one decimal");

            var amountOnly = Result("d2", 0, "500");
            Assert.IsTrue(amountOnly.HasWarehouseBonus);
            Assert.AreEqual("", amountOnly.WarehouseBonusShareText(en), "no share without the backend's bps");

            Assert.IsFalse(Result("d3", 1500, "0").HasWarehouseBonus, "a zero bonus is hidden");
            Assert.IsFalse(Result("d4", 1500, "").HasWarehouseBonus, "an absent bonus is hidden");
            Assert.AreEqual(LocalizedFormatting.Missing, Result("d4", 1500, "").WarehouseBonusText(en));
            Assert.AreEqual("", Result("d4", 1500, "").WarehouseBonusShareText(en));
            var v1 = new MapDeliveryResult("d5", "c", "izmir", "ankara", "timber", "150000", "LGC", 2, "", "", "");
            Assert.IsFalse(v1.HasWarehouseBonus, "a v1 delivery has no settlement and no bonus");
        }

        // ---- Delivery result card ----

        [Test]
        public void ResultLayout_FitsTheBonusRowInTheBreakdown()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                var viewport = new Rect(Safes[s].x, Safes[s].y + h * 0.12f, Safes[s].width, Safes[s].height * 0.7f);
                var point = MapCommandLayout.PointScale(w, h);
                var plain = MapContractResultLayout.Evaluate(viewport, w, h, true, false);
                var m = MapContractResultLayout.Evaluate(viewport, w, h, true, false, true);
                Assert.IsFalse(plain.HasBonus, label);
                Assert.IsTrue(m.HasBonus, label);
                // A row taller, or as tall as the viewport leaves when that is less.
                var most = viewport.height - MapContractResultLayout.MarginPoints * point * 2f;
                Assert.AreEqual(
                    Mathf.Min(plain.Card.height + MapContractResultLayout.RowPoints * point, most),
                    m.Card.height,
                    0.01f,
                    label + " the card grows by one row");
                Assert.AreEqual(plain.Breakdown.height + m.Card.height - plain.Card.height, m.Breakdown.height, 0.01f, label + " the row goes to the breakdown");
                if (m.Card.height < most - 0.5f)
                    Assert.AreEqual(plain.CostRow(0).height, m.CostRow(0).height, 0.01f, label + " rows keep their height");
                Assert.IsTrue(ShellFrameLayout.Contains(viewport, m.Card), label + " the taller card stays in the viewport");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Card, m.Breakdown), label + " breakdown in the card");
                Assert.IsFalse(m.Breakdown.Overlaps(m.Button), label + " breakdown clear of continue");
                Assert.IsFalse(m.Breakdown.Overlaps(m.Route), label + " breakdown clear of the route");
                var rows = new List<Rect>();
                for (var i = 0; i < MapContractResultLayout.CostRows; i++)
                    rows.Add(m.CostRow(i));
                rows.Add(m.BonusRow);
                for (var i = 0; i < rows.Count; i++)
                {
                    Assert.IsTrue(ShellFrameLayout.Contains(m.Breakdown, rows[i]), label + " row " + i);
                    Assert.GreaterOrEqual(rows[i].height, MapContractResultLayout.RowType * 1.2f * point - 0.5f, label + " row " + i + " holds a line");
                    for (var j = i + 1; j < rows.Count; j++)
                        Assert.IsFalse(rows[i].Overlaps(rows[j]), label + " rows " + i + "/" + j);
                }

                Assert.Less(m.BonusRow.yMax, m.CostRow(3).yMax, label + " the bonus row sits under the toll row");
                Assert.IsFalse(MapContractResultLayout.Evaluate(viewport, w, h, false, false, true).HasBonus, label + " no bonus without a breakdown");
            }
        }

        [Test]
        public void ResultCard_ShowsTheBonusRowWhenPresentAndHidesItOtherwise()
        {
            MapSceneSetup.EnsureLocalization();
            _scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            EditorSceneManager.SetActiveScene(_scene);
            var shell = MapCommandShell.Attach(_scene);
            var canvas = shell.GetComponentInParent<Canvas>();
            var bar = shell.AttachTabBar(canvas.transform as RectTransform);
            var bonus = Result("delivery_bonus", 1500, "17700");
            var none = Result("delivery_none", 0, "");
            var zero = Result("delivery_zero", 1500, "0");
            MapRoadDeliveryStore.Override(MapRoadDeliverySnapshot.Fixture(
                MapRoadDeliveryStatus.Empty, null, "", new[] { bonus, none, zero }));

            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                shell.Apply(w, h, Safes[s]);
                bar.Apply(w, h, Safes[s]);
                var culture = LocaleService.CurrentCulture;

                Assert.IsTrue(shell.ShowDeliveryResult("delivery_bonus"), label);
                var view = shell.Result;
                Assert.IsTrue(view.BreakdownVisible, label);
                Assert.IsTrue(view.BonusVisible, label + " the bonus row shows");
                Assert.AreEqual(bonus.WarehouseBonusText(culture), view.BonusText, label);
                StringAssert.StartsWith("+", view.BonusText, label);
                var share = bonus.WarehouseBonusShareText(culture);
                Assert.AreEqual(Format(Ops(OpsContent.ResultWarehouseBonusShare), share), view.BonusLabelText, label);
                Assert.AreEqual(bonus.HeadlineText(culture), view.HeadlineText, label + " the headline is the backend's net");
                for (var i = 0; i < MapContractResultLayout.CostRows; i++)
                    Assert.AreEqual(bonus.CostText((MapDeliveryCost)i, culture), view.CostText(i), label + " cost " + i);
                var m = view.PlacedMetrics;
                Assert.IsTrue(m.HasBonus, label);
                Assert.IsTrue(ShellFrameLayout.Contains(shell.Viewport, m.Card), label + " card in the viewport");
                Assert.IsTrue(ShellFrameLayout.Contains(Safes[s], m.Card), label + " card in the safe area");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Breakdown, m.BonusRow), label);
                var tabTop = AppTabBarLayout.Evaluate(w, h, Safes[s]).Top;
                Assert.GreaterOrEqual(m.Card.yMin, tabTop - 0.5f, label + " over the tab bar");
                Assert.LessOrEqual(m.Card.yMax, shell.HeaderRect.yMin + 0.5f, label + " under the top bar");
                AssertNoRawKeys(view, label);

                Assert.IsTrue(shell.ShowDeliveryResult("delivery_none"), label);
                Assert.IsTrue(view.BreakdownVisible, label);
                Assert.IsFalse(view.BonusVisible, label + " no bonus row without a bonus");
                Assert.IsFalse(view.PlacedMetrics.HasBonus, label);

                Assert.IsTrue(shell.ShowDeliveryResult("delivery_zero"), label);
                Assert.IsFalse(view.BonusVisible, label + " no bonus row for a zero bonus");
                view.Continue();
            }
        }

        // ---- Contracts panel ----

        [Test]
        public void ContractRowsAndDetail_MarkColdCargo()
        {
            MapSceneSetup.EnsureLocalization();
            _scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            EditorSceneManager.SetActiveScene(_scene);
            var shell = MapCommandShell.Attach(_scene);
            var canvas = shell.GetComponentInParent<Canvas>();
            var bar = shell.AttachTabBar(canvas.transform as RectTransform);
            AppNavigation.BlockSceneLoad = true;
            AppNavigation.SceneAvailableOverride = _ => false;
            MapJobsStore.Override(new MapJobsSnapshot(
                MapJobsStatus.Ready,
                new[] { Job(ColdId, "izmir", "ankara", true), Job(PlainId, "izmir", "istanbul", false) },
                ColdId,
                MapJobCategory.Available,
                synthetic: true));

            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                shell.Apply(w, h, Safes[s]);
                bar.Apply(w, h, Safes[s]);
                bar.TabButton(AppTab.Contracts).onClick.Invoke();
                var jobs = shell.Management.Jobs;
                jobs.SetCategory(MapJobCategory.Available);
                jobs.Select(ColdId);
                var cold = Ops(OpsContent.ColdChain);
                Assert.IsFalse(string.IsNullOrEmpty(cold), label);

                Assert.AreEqual(2, jobs.ActiveRowCount, label);
                Assert.IsTrue(jobs.RowColdVisible(0), label + " the cold row has the icon");
                StringAssert.StartsWith(cold, jobs.RowMetaText(0), label + " the cold row says so");
                Assert.IsFalse(jobs.RowColdVisible(1), label + " a plain row has no icon");
                StringAssert.DoesNotContain(cold, jobs.RowMetaText(1), label);
                Assert.IsFalse(jobs.RowTitleOverlapsMeta(0), label);
                AssertInsideWorld(jobs.RowRect(0), jobs.RowColdRect(0), label + " icon in the row");
                Assert.IsFalse(
                    WorldRect(jobs.RowColdRect(0)).Overlaps(WorldRect(jobs.RowTitleRect(0))),
                    label + " the icon keeps clear of the route title");

                Assert.IsTrue(jobs.DetailVisible, label);
                Assert.AreEqual(cold, jobs.DetailColdText, label);
                Assert.IsTrue(jobs.DetailColdIconVisible, label);
                StringAssert.Contains(cold, jobs.DetailBody, label);
                Assert.IsFalse(jobs.DetailBlocksOverlap(), label);

                jobs.Select(PlainId);
                Assert.AreEqual(string.Empty, jobs.DetailColdText, label + " a plain contract has no cold line");
                Assert.IsFalse(jobs.DetailColdIconVisible, label);
                shell.CloseContext();
            }
        }

        // ---- Facility HUD ----

        [UnityTest]
        public IEnumerator FacilityShipmentCard_MarksColdCargo()
        {
            MapSceneSetup.EnsureLocalization();
            _scene = TestScenes.NewAdditive();
            var shell = FacilityShell.Ensure(_scene);
            shell.BuildIfNeeded();
            var source = new ColdSource
            {
                Shipment = new FacilityHudShipment("C-90", OpsContent.FacilityCargoFood, "", string.Empty, "Ankara", 12, true)
            };
            shell.Hud.Bind(source, null);
            Assert.IsTrue(source.Shipment.ColdChain);
            Assert.IsFalse(default(FacilityHudShipment).ColdChain);
            Assert.IsFalse(new FacilityHudShipment("C", "", "x", "", "y", 1).ColdChain, "absent is not cold");

            for (var s = 0; s < Screens.Length; s++)
            {
                var label = Screens[s].x + "x" + Screens[s].y;
                shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                for (var frame = 0; frame < 300 && shell.Hud.RowLabelText(1).Length == 0; frame++)
                {
                    if (LocaleService.IsReady)
                        LocaleService.TrySelect(LocaleCodes.English);
                    shell.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                    shell.Hud.Refresh();
                    // Visual identity step 7: the card is one summary row; its detail rows show once it is opened.
                    shell.Hud.SetShipmentExpanded(true);
                    if (shell.Hud.RowLabelText(1).Length == 0)
                        yield return null;
                }

                Assert.IsTrue(shell.Hud.ColdIconVisible, label);
                var cold = Ops(OpsContent.ColdChain);
                StringAssert.Contains(Ops(OpsContent.FacilityCargoFood), shell.Hud.RowValueText(1), label);
                StringAssert.EndsWith(cold, shell.Hud.RowValueText(1), label);
                AssertInsideWorld(shell.Hud.CardRect, shell.Hud.ColdIconRect, label + " icon in the card");
                Assert.IsFalse(
                    WorldRect(shell.Hud.ColdIconRect).Overlaps(WorldRect(shell.Hud.CardTitleRect)),
                    label + " icon clear of the title");
                Assert.IsFalse(
                    WorldRect(shell.Hud.ColdIconRect).Overlaps(WorldRect(shell.Hud.CardDemoRect)),
                    label + " icon clear of the demo mark");
            }

            source.Shipment = new FacilityHudShipment("C-91", OpsContent.FacilityCargoFood, "", string.Empty, "Ankara", 12);
            shell.Hud.Refresh();
            Assert.IsFalse(shell.Hud.ColdIconVisible, "a plain shipment has no mark");
            Assert.AreEqual(Ops(OpsContent.FacilityCargoFood), shell.Hud.RowValueText(1));

            var demo = shell.Hud.BindDemo(null, null);
            Assert.IsFalse(demo.ColdChain, "the demo shipment is plain by default");
        }

        // ---- Keys ----

        [Test]
        public void NewKeys_ExistInEnglishTurkishAndGerman()
        {
            MapSceneSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.IsNotNull(collection);
            for (var k = 0; k < NewKeys.Length; k++)
            {
                var key = NewKeys[k];
                CollectionAssert.Contains(OpsContent.Keys, key);
                var line = Line(key);
                string[] copies = { line.English, line.Turkish, line.German };
                for (var l = 0; l < Locales.Length; l++)
                {
                    var value = Value(collection, Locales[l], key);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(value), key + " " + Locales[l]);
                    Assert.AreEqual(copies[l], value, key + " " + Locales[l]);
                }
            }

            StringAssert.Contains("{0}", Line(OpsContent.ResultWarehouseBonusShare).Turkish);
            Assert.AreEqual("Soğuk yük", Value(collection, LocaleCodes.Turkish, OpsContent.ColdChain));
            Assert.AreEqual("Depo bonusu", Value(collection, LocaleCodes.Turkish, OpsContent.ResultWarehouseBonus));
            Assert.AreEqual("Cold cargo", Value(collection, LocaleCodes.English, OpsContent.ColdChain));
            Assert.AreEqual("Warehouse bonus", Value(collection, LocaleCodes.English, OpsContent.ResultWarehouseBonus));
            Assert.IsNull(collection.SharedData.GetEntry("ops.build.structure.waiting_area"), "removed in v3");
            Assert.IsNull(collection.SharedData.GetEntry("ops.build.structure.storage_section"), "removed in v3");
        }

        // ---- Helpers ----

        static MapDeliveryResult Result(string id, int bps, string bonus)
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
                new MapDeliverySettlement("150000", "20000", "8000", "2500", "0", "30500", "135700", "LGC", 2, bps, bonus),
                true);
        }

        static MapJobsItem Job(string id, string origin, string destination, bool cold)
        {
            return new MapJobsItem(
                id,
                MapJobContractStatus.Offered,
                false,
                origin,
                destination,
                "lc_dev_general_freight_v1",
                "12",
                "t",
                "150000",
                "LGC",
                2,
                "",
                MapJobDeliveryStatus.None,
                "",
                "",
                "2026-12-09T12:00:00.000Z",
                coldChain: cold);
        }

        static Dictionary<string, object> Contract(string id)
        {
            return new Dictionary<string, object>
            {
                { "contractId", id },
                { "status", "offered" },
                { "expired", false },
                { "originCityId", "izmir" },
                { "destinationCityId", "ankara" },
                { "routeId", "route_izmir_ankara" },
                { "cargoId", "lc_dev_general_freight_v1" },
                { "quantity", "12" },
                { "unit", "t" },
                { "reward", "150000" },
                { "currency", "LGC" },
                { "scale", 2 },
                { "expiresAt", "2026-12-09T12:00:00.000Z" }
            };
        }

        static Dictionary<string, object> Page(params Dictionary<string, object>[] items)
        {
            var list = new List<object>();
            for (var i = 0; i < items.Length; i++)
                list.Add(items[i]);
            return new Dictionary<string, object> { { "items", list }, { "nextCursor", null } };
        }

        static string Format(string template, string value)
        {
            return string.Format(LocaleService.CurrentCulture, template, value);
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

        static Rect WorldRect(RectTransform rect)
        {
            Assert.IsNotNull(rect);
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        static void AssertInsideWorld(RectTransform outer, RectTransform inner, string label)
        {
            var o = WorldRect(outer);
            var i = WorldRect(inner);
            const float slack = 0.01f;
            Assert.IsTrue(
                i.xMin >= o.xMin - slack && i.xMax <= o.xMax + slack && i.yMin >= o.yMin - slack && i.yMax <= o.yMax + slack,
                label + " " + i + " in " + o);
        }

        static void AssertNoRawKeys(MapContractResultView view, string label)
        {
            var texts = view.Texts;
            for (var i = 0; i < texts.Length; i++)
            {
                StringAssert.DoesNotStartWith("ops.", texts[i].text ?? "", label + " " + texts[i].name);
                StringAssert.DoesNotContain("{0}", texts[i].text ?? "", label + " " + texts[i].name);
            }
        }

        sealed class ColdSource : IFacilityHudSource
        {
            public FacilityHudShipment Shipment;

            public FacilityHudDockState DockState => FacilityHudDockState.Docked;
            public float LoadProgress => 0.5f;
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
