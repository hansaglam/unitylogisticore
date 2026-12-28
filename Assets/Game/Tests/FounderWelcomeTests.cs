using System;
using System.Collections;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>The Founder reward on the client: read from getMyCompanyState only, welcomed once, a badge by the name.</summary>
    public sealed class FounderWelcomeTests
    {
        const string GrantedAt = "2026-12-31T09:30:00.000Z";
        Scene _scene;
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            FounderWelcome.ResetForTests();
            MapCompanySetup.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            FounderWelcome.ResetForTests();
            MapCompanySetup.ResetForTests();
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
            if (_root != null)
                Object.DestroyImmediate(_root);
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        static Dictionary<string, object> Company(object amount, string currency = "LGC", string grantedAt = GrantedAt)
        {
            var company = CompanyScoreParserTests.Company();
            company["founder"] = new Dictionary<string, object>
            {
                { "grantedAt", grantedAt }, { "amountMinor", amount }, { "currency", currency }, { "scale", 2 }
            };
            return company;
        }

        [Test]
        public void Parser_TakesTheServersFounder_AndNothingElse()
        {
            Assert.IsTrue(ClientReadParser.TryCompany(Company("1500000"), out var state));
            Assert.IsTrue(state.Founder.Present);
            Assert.AreEqual("1500000", state.Founder.AmountMinor);
            Assert.AreEqual(GrantedAt, state.Founder.GrantedAt);

            Assert.IsTrue(ClientReadParser.TryCompany(CompanyScoreParserTests.Company(), out state));
            Assert.IsFalse(state.Founder.Present, "no field: no founder");
            foreach (var bad in new object[] { "", "-5", "0", "15.5", 1500000, null })
            {
                Assert.IsTrue(ClientReadParser.TryCompany(Company(bad), out state), "the company still parses");
                Assert.IsFalse(state.Founder.Present, "amount " + bad);
            }

            Assert.IsTrue(ClientReadParser.TryCompany(Company("1500000", ""), out state));
            Assert.IsFalse(state.Founder.Present, "no currency");
            Assert.IsTrue(ClientReadParser.TryCompany(Company("1500000", "LGC", "yesterday"), out state));
            Assert.IsFalse(state.Founder.Present, "no time");
        }

        [Test]
        public void Welcome_IsDueOnce_AndNeverWithoutTheField()
        {
            FounderWelcome.Take(CompanyScoreParserTests.Company());
            Assert.IsFalse(FounderWelcome.Due);
            FounderWelcome.Take(Company("1500000"));
            Assert.IsTrue(FounderWelcome.Due);
            FounderWelcome.MarkSeen();
            Assert.IsFalse(FounderWelcome.Due);
            FounderWelcome.Clear();
            FounderWelcome.Take(Company("1500000"));
            Assert.IsFalse(FounderWelcome.Due, "the next start: seen on this device");
            FounderWelcome.Clear();
            Assert.IsFalse(FounderWelcome.TryGet(out _), "signed out");

            FounderWelcome.BeginDemo();
            Assert.IsTrue(FounderWelcome.TryGet(out _));
            Assert.IsFalse(FounderWelcome.Due, "the demo never opens by itself");
        }

        [Test]
        public void FirstRun_FounderComesAfterSetup_BeforeHeadquartersAndGuide()
        {
            var facts = new AppFirstRunFacts { OnMap = true, FounderDue = true, HeadquartersDue = true, GuideDue = true };
            Assert.AreEqual(FirstRunStep.Founder, AppFirstRun.Next(facts));
            Assert.IsTrue(AppFirstRun.OpensCard(FirstRunStep.Founder));
            facts.CompanyDue = true;
            Assert.AreEqual(FirstRunStep.Company, AppFirstRun.Next(facts));
            facts.CompanyDue = false;
            facts.OverlayOpen = true;
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(facts));
            facts.OverlayOpen = false;
            facts.FounderDue = false;
            facts.FounderPending = true;
            Assert.AreEqual(FirstRunStep.WaitSetup, AppFirstRun.Next(facts), "the read after setup is on its way");
            facts.SetupHeldSeconds = AppFirstRun.SetupHoldSeconds;
            Assert.AreEqual(FirstRunStep.Headquarters, AppFirstRun.Next(facts), "it never holds the game for long");
            facts.FounderPending = false;
            Assert.AreEqual(FirstRunStep.Headquarters, AppFirstRun.Next(facts), "everyone else");
        }

        [Test]
        public void Setup_ReadsTheCompanyAgain_OnlyAfterItMadeTheEconomy()
        {
            Action<ClientSetupReadOutcome> answer = null;
            var calls = 0;
            MapCompanySetup.Read = (callable, done) =>
            {
                Assert.AreEqual(ClientCallableCatalog.GetMyCompanyState, callable);
                calls++;
                answer = done;
            };
            MapCompanySetup.ReadFounder();
            Assert.AreEqual(0, calls, "an existing company was read already");

            MapCompanySetup.MarkEconomyMadeForTests();
            MapCompanySetup.ReadFounder();
            MapCompanySetup.ReadFounder();
            Assert.AreEqual(1, calls);
            Assert.IsTrue(MapCompanySetup.FounderPending);
            answer(CompanyAnswer(Company("1500000")));
            Assert.IsFalse(MapCompanySetup.FounderPending);
            Assert.IsTrue(FounderWelcome.Due);
        }

        static ClientSetupReadOutcome CompanyAnswer(object result)
        {
            return new ClientSetupReadOutcome(ClientCallableFault.None, new ClientEnvelope(1, GrantedAt, result));
        }

        [UnityTest]
        public IEnumerator Card_Fits_InEveryLanguage([Values("en", "tr", "de")] string code)
        {
            _scene = TestScenes.NewAdditive();
            MapSceneSetup.EnsureLocalization();
            LocaleService.TrySelect(code);
            for (var i = 0; i < 300 && FacilityHud.Lookup(OpsContent.Table, OpsContent.FounderTitle).Length == 0; i++)
                yield return null;

            _root = new GameObject("Root", typeof(RectTransform), typeof(Canvas));
            Assert.IsNull(FounderWelcomeCard.Open((RectTransform)_root.transform), "no founder: no card");
            FounderWelcome.BeginDemo();
            var card = FounderWelcomeCard.Open((RectTransform)_root.transform);
            foreach (var size in new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f), new Vector2(2532f, 1170f) })
            {
                card.Fit(size.x, size.y);
                card.Paint();
                var scale = MapHudLayout.CanvasScale(size.x, size.y);
                Assert.LessOrEqual(card.CardRect.rect.height * scale, size.y * 0.9f, code + " inside the screen");
                foreach (var text in card.Texts)
                {
                    if (text.text.Length == 0)
                        continue;
                    StringAssert.DoesNotContain("ops.", text.text);
                    if (text == card.Body)
                        Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 0.5f, code + " body");
                    else
                        Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 0.5f, code + " " + text.name + ": " + text.text);
                }

                Assert.GreaterOrEqual(((RectTransform)card.StartButton.transform).rect.height * scale / UiScale.Factor(size.y), UiMetrics.MinTouch - 0.5f);
            }

            StringAssert.Contains(card.AmountText, card.BodyText, "the server's amount");
            Assert.IsNotEmpty(card.GoldText);
            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.FounderGold), card.GoldNoteText, "what the Gold is for");
            StringAssert.Contains("000", card.AmountText);
            card.StartButton.onClick.Invoke();
            Assert.IsFalse(card.gameObject.activeSelf);
        }

        /// <summary>The badges stand over the name: clear of "Company", of the name, of each other and of the board, in the words' column.</summary>
        static void AssertClear(CompanyShell shell, string label, params RectTransform[] badges)
        {
            for (var i = 0; i < badges.Length; i++)
            {
                var badge = World(badges[i]);
                Assert.IsFalse(badge.Overlaps(World(shell.NameLabel.rectTransform)), label + " never over the name");
                Assert.IsFalse(badge.Overlaps(World(shell.BoardLabel.rectTransform)), label + " never over the board");
                var title = World(shell.Title.rectTransform);
                title.width *= shell.Title.preferredWidth / shell.Title.rectTransform.rect.width;
                Assert.IsFalse(badge.Overlaps(title), label + " never over the title");
                Assert.LessOrEqual(badge.xMax, World(shell.NameLabel.rectTransform).xMax + 0.5f, label + " in the words' column");
                for (var j = i + 1; j < badges.Length; j++)
                    Assert.IsFalse(badge.Overlaps(World(badges[j])), label + " never over each other");
            }
        }

        static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [UnityTest]
        public IEnumerator Badge_ShowsOnlyForAFounder_BesideTheName([Values("en", "tr", "de")] string code)
        {
            MapSceneSetup.EnsureLocalization();
            LocaleService.TrySelect(code);
            for (var i = 0; i < 300 && FacilityHud.Lookup(OpsContent.Table, OpsContent.FounderBadge).Length == 0; i++)
                yield return null;

            _scene = EditorSceneManager.OpenScene(AppNavigation.CompanyScenePath, OpenSceneMode.Additive);
            EditorSceneManager.SetActiveScene(_scene);
            CompanyShell shell = null;
            foreach (var root in _scene.GetRootGameObjects())
                shell = shell != null ? shell : root.GetComponentInChildren<CompanyShell>(true);
            shell.BuildIfNeeded();
            var source = CompanyScoreSource.Live(new ClientReadSession());
            Assert.IsTrue(source.ApplyResult(CompanyScoreParserTests.Company()));
            shell.BindScore(source);
            shell.Apply(844f, 390f, new Rect(47f, 21f, 750f, 369f));
            Assert.IsFalse(shell.FounderVisible);

            foreach (var name in new[] { "Yıldız", "WWWWWWWWWWWWWWWWWWWW" })
            {
                var founder = Company("1500000");
                founder["name"] = name;
                Assert.IsTrue(source.ApplyResult(founder));
                shell.PresentScore();
                Assert.IsTrue(shell.FounderVisible, code);
                Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.FounderBadge), shell.FounderText);
                Assert.AreEqual(name, shell.CompanyNameText, "the whole name");
                var label = shell.NameLabel;
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f, code + " " + name);
                AssertClear(shell, code + " " + name, shell.FounderPlate);
            }

            foreach (var name in new[] { "Yıldız", "WWWWWWWWWWWWWWWWWWWW" })
            {
                var both = Company("1500000");
                both["name"] = name;
                both["packBadge"] = new Dictionary<string, object> { { "badgeId", "anatolian_line" }, { "grantedAt", GrantedAt } };
                Assert.IsTrue(source.ApplyResult(both));
                shell.PresentScore();
                Assert.IsTrue(shell.FounderVisible && shell.PackBadgeVisible, code + " side by side");
                Assert.AreEqual(MapPackCopy.Name("anadolu_hatti_v1"), shell.PackBadgeText);
                AssertClear(shell, code + " " + name, shell.FounderPlate, shell.PackPlate);
            }

            var unknown = Company("1500000");
            unknown["packBadge"] = new Dictionary<string, object> { { "badgeId", "moon_line" }, { "grantedAt", GrantedAt } };
            Assert.IsTrue(source.ApplyResult(unknown));
            shell.PresentScore();
            Assert.IsFalse(shell.PackBadgeVisible, "a badge this version does not know");

            Assert.IsTrue(source.ApplyResult(CompanyScoreParserTests.Company()));
            shell.PresentScore();
            Assert.IsFalse(shell.FounderVisible, "the field is gone: so is the badge");
        }
    }
}
