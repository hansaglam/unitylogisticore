using System;
using System.Collections.Generic;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ6 views: the job card's single preselected route and its speed premium line, the delivery result card's
    /// premium row at three landscape resolutions, and the new keys in the en/tr/de tables. Display only.
    /// </summary>
    public sealed class MapSpeedPremiumViewTests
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

        static readonly string[] NewKeys =
        {
            OpsContent.RouteSpeedPremium,
            OpsContent.RouteOnly,
            OpsContent.ResultSpeedPremium,
            OpsContent.ResultSpeedPremiumShare
        };

        static readonly DateTime Start = new DateTime(2026, 12, 12, 9, 0, 0, DateTimeKind.Utc);

        GameObject _root;
        Scene _scene;
        DateTime _now;
        Func<string, string> _resolve;

        [SetUp]
        public void SetUp()
        {
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            _resolve = MapDispatchCard.Resolve;
            _now = Start;
            MapDispatchDemo.UseClockForTests(() => _now);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            MapDispatchCard.Resolve = _resolve;
            MapDispatch.ResetForTests();
            MapDispatchDemo.UseClockForTests(null);
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
            MapRoadEventsStore.ClearDemo();
            MapRoadDeliveryStore.ClearOverride();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        // --- job card ------------------------------------------------------------------------------------------

        [Test]
        public void Card_ShowsTheSingleRoutePreselectedWithoutAnEmptyState()
        {
            MapDispatchCard.Resolve = key => key;
            MapDispatchDemo.Begin();
            var card = Card();
            card.Present(Job(MapDispatchDemo.JobCankiri), MapDispatch.Road, true);
            Assert.IsTrue(card.Visible);
            Assert.AreEqual(1, card.OptionCount);
            Assert.IsTrue(card.OptionSelected(0), "the only route is highlighted");
            StringAssert.Contains(OpsContent.RouteOnly, card.OptionTitle(0));
            StringAssert.Contains(OpsContent.RouteNet, card.OptionFacts(0));
            Assert.AreEqual("", card.OptionTitle(1));
            Assert.AreEqual(1, MapRoutePreview.Count);
            Assert.AreEqual(0, MapRoutePreview.Picked);
            Assert.AreNotEqual(OpsContent.RouteChooseFirst, MapDispatch.MessageFor(MapDispatchDemo.JobCankiri));
        }

        [Test]
        public void Card_ShowsTheSpeedPremiumLineOnTheOptionThatHasOne()
        {
            MapDispatchCard.Resolve = key => key;
            MapDispatchDemo.Begin();
            var card = Card();
            card.Present(Job(MapDispatchDemo.JobKayseri), MapDispatch.Road, true);
            Assert.AreEqual(2, card.OptionCount);
            StringAssert.DoesNotContain(OpsContent.RouteSpeedPremium, card.OptionFacts(0));
            StringAssert.Contains(OpsContent.RouteSpeedPremium, card.OptionFacts(1));
        }

        // --- result card ---------------------------------------------------------------------------------------

        [Test]
        public void ResultCard_ShowsThePremiumRowWhenPresentAndHidesItOtherwise()
        {
            MapSceneSetup.EnsureLocalization();
            _scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            EditorSceneManager.SetActiveScene(_scene);
            var shell = MapCommandShell.Attach(_scene);
            var canvas = shell.GetComponentInParent<Canvas>();
            var bar = shell.AttachTabBar(canvas.transform as RectTransform);
            var premium = Result("delivery_premium", 978, "29144");
            var both = Result("delivery_both", 978, "29144", 1500, "17700");
            var none = Result("delivery_none", 0, "");
            MapRoadDeliveryStore.Override(MapRoadDeliverySnapshot.Fixture(
                MapRoadDeliveryStatus.Empty, null, "", new[] { premium, both, none }));

            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                shell.Apply(w, h, Safes[s]);
                bar.Apply(w, h, Safes[s]);
                var culture = LocaleService.CurrentCulture;

                Assert.IsTrue(shell.ShowDeliveryResult("delivery_premium"), label);
                var view = shell.Result;
                Assert.IsTrue(view.PremiumVisible, label + " the premium row shows");
                Assert.IsFalse(view.BonusVisible, label);
                Assert.AreEqual(premium.SpeedPremiumText(culture), view.PremiumText, label);
                StringAssert.StartsWith("+", view.PremiumText, label);
                StringAssert.StartsWith(Ops(OpsContent.ResultSpeedPremium), view.PremiumLabelText, label);
                Assert.AreEqual(premium.HeadlineText(culture), view.HeadlineText, label + " the headline is the backend's net");
                var m = view.PlacedMetrics;
                Assert.IsTrue(ShellFrameLayout.Contains(shell.Viewport, m.Card), label + " card in the viewport");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Breakdown, m.PremiumRow), label);
                AssertNoRawKeys(view, label);

                Assert.IsTrue(shell.ShowDeliveryResult("delivery_both"), label);
                Assert.IsTrue(view.PremiumVisible && view.BonusVisible, label + " both rows");
                m = view.PlacedMetrics;
                Assert.IsTrue(ShellFrameLayout.Contains(shell.Viewport, m.Card), label + " the taller card stays in the viewport");
                Assert.IsTrue(ShellFrameLayout.Contains(Safes[s], m.Card), label + " card in the safe area");
                Assert.LessOrEqual(m.Card.yMax, shell.HeaderRect.yMin + 0.5f, label + " under the top bar");
                Assert.GreaterOrEqual(m.Card.yMin, AppTabBarLayout.Evaluate(w, h, Safes[s]).Top - 0.5f, label + " over the tab bar");
                AssertNoRawKeys(view, label);

                Assert.IsTrue(shell.ShowDeliveryResult("delivery_none"), label);
                Assert.IsFalse(view.PremiumVisible, label + " no premium row on older terms");
                view.Continue();
            }
        }

        [Test]
        public void Keys_HaveEnglishTurkishAndGermanInCodeAndInTheTables()
        {
            for (var i = 0; i < NewKeys.Length; i++)
            {
                CollectionAssert.Contains(OpsContent.Keys, NewKeys[i]);
                var line = Line(NewKeys[i]);
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.English), NewKeys[i]);
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.Turkish), NewKeys[i]);
                Assert.IsFalse(string.IsNullOrWhiteSpace(line.German), NewKeys[i]);
            }

            Assert.AreEqual("Hız primi {0}", Line(OpsContent.RouteSpeedPremium).Turkish);
            Assert.AreEqual("Tek rota", Line(OpsContent.RouteOnly).Turkish);

            MapSceneSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.IsNotNull(collection);
            for (var k = 0; k < NewKeys.Length; k++)
            {
                var line = Line(NewKeys[k]);
                string[] copies = { line.English, line.Turkish, line.German };
                for (var l = 0; l < Locales.Length; l++)
                    Assert.AreEqual(copies[l], Value(collection, Locales[l], NewKeys[k]), NewKeys[k] + " " + Locales[l]);
            }
        }

        // --- helpers -------------------------------------------------------------------------------------------

        MapDispatchCard Card()
        {
            _root = new GameObject("PremiumCardRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(640f, 900f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return MapDispatchCard.Create(_root.transform, font, null);
        }

        static MapJobsItem Job(string id)
        {
            Assert.IsTrue(MapDispatch.Jobs.TryGet(id, out var item), id);
            return item;
        }

        static MapDeliveryResult Result(string id, int premiumBps, string premium, int bonusBps = 0, string bonus = "")
        {
            return new MapDeliveryResult(
                id,
                "contract_" + id,
                "tr-06-ankara",
                "tr-38-kayseri",
                "lc_dev_general_freight_v1",
                "298000",
                "LGC",
                2,
                "2026-12-12T09:00:00.000Z",
                "2026-12-12T09:03:00.000Z",
                "2026-12-12T09:03:00.000Z",
                new MapDeliverySettlement("298000", "86500", "46000", "19000", "45800", "197300", "164844", "LGC", 2, bonusBps, bonus, premiumBps, premium));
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

        static string Ops(string key)
        {
            var table = UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase.GetTable(
                OpsContent.Table,
                UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale) as UnityEngine.Localization.Tables.StringTable;
            var entry = table != null ? table.GetEntry(key) : null;
            Assert.IsNotNull(entry, key);
            return entry.GetLocalizedString();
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
    }
}
