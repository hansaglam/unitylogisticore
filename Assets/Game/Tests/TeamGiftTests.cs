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
    /// <summary>
    /// The second truck, a gift (2 Jan 2027, phone notes 2.4; FLEET_CONTRACT "İkinci tır hediyesi"): the server says when it waits,
    /// one command per tap, a tap after a lost answer keeps its key, and the card shows the fleet's own plate and name.
    /// </summary>
    public sealed class TeamGiftTests
    {
        readonly List<string> _keys = new List<string>();
        Action<ClientCommandOutcome> _answer;
        Scene _scene;
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            MapCompanySetup.ResetForTests();
            MapFleetStateRead.ResetForTests();
            MapCompanyStore.ClearTrusted();
            TeamGift.Reset();
            _keys.Clear();
            _answer = null;
            TeamGift.Command = (key, done) =>
            {
                _keys.Add(key);
                _answer = done;
            };
        }

        [TearDown]
        public void TearDown()
        {
            TeamGift.Reset();
            MapFleetStateRead.ResetForTests();
            MapCompanySetup.ResetForTests();
            MapCompanyStore.ClearTrusted();
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
            if (_root != null)
                Object.DestroyImmediate(_root);
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        static Dictionary<string, object> Company(string status, object level = null)
        {
            var company = CompanyScoreParserTests.Company();
            company["teamGift"] = new Dictionary<string, object> { { "status", status }, { "requiredLevel", level ?? 2L } };
            return company;
        }

        static ClientCommandOutcome Given()
        {
            return new ClientCommandOutcome(ClientCallableFault.None, new ClientEnvelope(1, "2027-01-02T09:00:00.000Z", new Dictionary<string, object>
            {
                { "companyId", "c1" }, { "truckId", "gift_truck" }, { "driverId", "gift_driver" }
            }), "", 1);
        }

        static void Fleet(string plate, string driver)
        {
            Assert.IsTrue(MapFleetStore.TryApplyTrusted(new MapFleetSnapshot(MapFleetStatus.Ready, new[]
            {
                new MapFleetAsset("gift_truck", MapFleetKind.Truck, "truck", MapFleetAssetStatus.Operational, true, "", "", "", false, 0d, false, 0d, plate, "", "TR"),
                new MapFleetAsset("gift_driver", MapFleetKind.Driver, "driver", MapFleetAssetStatus.Operational, true, "", "", "", false, 0d, false, 0d, "", driver)
            }, "", false)));
        }

        static void Level(int level)
        {
            Assert.IsTrue(MapCompanyStore.TryApplyTrusted(new ClientEconomyState(true, true, "co_test", "2500000", "LGC", 2, 120, level, "cfg", "rules")));
        }

        [Test]
        public void Waits_WhenTheServerSaysSo_OrItsLevelIsReached()
        {
            TeamGift.Take(CompanyScoreParserTests.Company());
            Level(9);
            Assert.IsFalse(TeamGift.Waits, "an older server names no gift");

            TeamGift.Take(Company("ready"));
            Assert.IsTrue(TeamGift.Waits);

            MapCompanyStore.ClearTrusted();
            TeamGift.Take(Company("locked"));
            Assert.IsFalse(TeamGift.Waits, "no level known");
            Level(1);
            Assert.IsFalse(TeamGift.Waits);
            Level(2);
            Assert.IsTrue(TeamGift.Waits, "reached while playing");
            Assert.AreEqual(2, TeamGift.Level);

            foreach (var over in new[] { "taken", "fleet_full", "anything" })
            {
                TeamGift.Take(Company(over));
                Assert.IsFalse(TeamGift.Waits, over);
            }

            TeamGift.Take(Company("ready", "two"));
            Assert.IsFalse(TeamGift.Waits, "unreadable");
        }

        /// <summary>Owner, 2 Jan 2027: the level-up and the gift it brings are one card, not two in a row.</summary>
        [Test]
        public void TheLevelThatBringsTheGift_IsSaidByTheGiftsCard_AndNoOtherPopupOpens()
        {
            _root = new GameObject("Root", typeof(RectTransform), typeof(Canvas));
            var bar = new GameObject("Bar", typeof(RectTransform)).AddComponent<AppTabBar>();
            bar.transform.SetParent(_root.transform, false);
            var moments = AppMoments.Attach(bar);
            TeamGift.Take(Company("locked"));
            Level(1);
            Assert.IsFalse(moments.WatchLevel(true, "co_test", 1), "the baseline");
            Level(2);
            Assert.IsFalse(moments.WatchLevel(true, "co_test", 2), "the gift's card says it");
            Assert.AreEqual(2, TeamGift.ReachedLevel);
            Assert.IsNull(_root.transform.Find(RewardOverlay.ObjectName));
            var card = TeamGiftCard.Open((RectTransform)_root.transform);
            Assert.IsNotNull(card.CardRect.Find("Level"));
            TeamGift.Claim();
            _answer(Given());
            Assert.AreEqual(0, TeamGift.ReachedLevel);
            card.Fit(844f, 390f);
            Assert.IsNull(card.CardRect.Find("Level"), "said once");

            // Every other level has its own popup, and so has this one when the gift is put off.
            Level(3);
            Assert.IsTrue(moments.WatchLevel(true, "co_test", 3));
            TeamGift.Clear();
            TeamGift.Take(Company("ready"));
            Assert.IsFalse(TeamGift.TakeLevelUp(2, 3), "past the gift's level already");
            TeamGift.PutOff();
            Assert.IsFalse(TeamGift.TakeLevelUp(1, 2));
        }

        [Test]
        public void Claim_SendsOneCommand_AndShowsWhatTheFleetHas()
        {
            Assert.IsFalse(TeamGift.Claim(), "nothing waits");
            TeamGift.Take(Company("ready"));
            Assert.IsTrue(TeamGift.Claim());
            Assert.IsFalse(TeamGift.Claim(), "one at a time");
            Assert.AreEqual(1, _keys.Count);
            Assert.IsTrue(TeamGift.Busy);

            Fleet("06 LC 02", "Elif S.");
            _answer(Given());
            Assert.IsFalse(TeamGift.Busy);
            Assert.IsFalse(TeamGift.Waits, "given once");
            Assert.IsTrue(TeamGift.TryReceipt(out var came));
            Assert.AreEqual("06 LC 02", came.Plate);
            Assert.AreEqual("TR", came.PlateCountry);
            Assert.AreEqual("Elif S.", came.DriverName);
            Assert.IsFalse(TeamGift.Claim(), "the card shows it");
            TeamGift.Dismiss();
            Assert.IsFalse(TeamGift.TryReceipt(out _));
            Assert.IsFalse(TeamGift.Claim());
            Assert.AreEqual(1, _keys.Count);
        }

        [Test]
        public void ALostAnswer_KeepsItsKey_AndARefusalEndsIt()
        {
            TeamGift.Take(Company("ready"));
            TeamGift.Claim();
            _answer(new ClientCommandOutcome(ClientCallableFault.ServerUnavailable, default, "", 1));
            Assert.AreEqual(OpsContent.TeamGiftFailed, TeamGift.MessageKey);
            Assert.IsTrue(TeamGift.Waits);
            Assert.AreEqual(1, _keys.Count, "never again by itself");
            Assert.IsTrue(TeamGift.Claim());
            Assert.AreEqual(_keys[0], _keys[1], "the same try");
            Assert.AreEqual("", TeamGift.MessageKey);

            _answer(new ClientCommandOutcome(ClientCallableFault.NonRetryableCommand, default, "TEAM_GIFT_TAKEN", 1));
            Assert.IsFalse(TeamGift.Waits, "another device has it");
            Assert.IsFalse(TeamGift.Busy);
            Assert.AreEqual("", TeamGift.MessageKey);

            // Signed out meanwhile: a late answer changes nothing.
            TeamGift.Take(Company("ready"));
            TeamGift.Claim();
            Assert.AreNotEqual(_keys[1], _keys[2]);
            TeamGift.Clear();
            _answer(Given());
            Assert.IsFalse(TeamGift.TryReceipt(out _));
        }

        [Test]
        public void TheRequest_CarriesNothing()
        {
            var request = ClientSetupRequests.CommandRequest(ClientSetupCallables.ClaimTeamGift, ClientValue.NewIdempotencyKey(), "a name");
            Assert.IsTrue(ClientSetupRequests.TryValidateCommandRequest(ClientSetupCallables.ClaimTeamGift, request));
            Assert.AreEqual(0, ((Dictionary<string, object>)request["payload"]).Count);
        }

        [UnityTest]
        public IEnumerator Card_Fits_InEveryLanguage([Values("en", "tr", "de")] string code)
        {
            _scene = TestScenes.NewAdditive();
            MapSceneSetup.EnsureLocalization();
            LocaleService.TrySelect(code);
            for (var i = 0; i < 300 && FacilityHud.Lookup(OpsContent.Table, OpsContent.TeamGiftTitle).Length == 0; i++)
                yield return null;

            _root = new GameObject("Root", typeof(RectTransform), typeof(Canvas));
            Assert.IsNull(TeamGiftCard.Open((RectTransform)_root.transform), "no gift: no card");
            TeamGift.Take(Company("ready"));
            var card = TeamGiftCard.Open((RectTransform)_root.transform);
            Check(card, code + " waits");
            StringAssert.Contains("2", card.BodyText);
            Assert.IsNotNull(card.TakeButton);
            Assert.IsNull(card.FindJobButton);
            Assert.IsNull(card.LaterButton);
            Assert.AreEqual("", card.LevelText);
            Assert.IsTrue(TeamGift.TakeLevelUp(1, 2));
            card = TeamGiftCard.Open((RectTransform)_root.transform);
            Check(card, code + " level reached");
            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.LevelUpTitle), card.LevelText);
            card.TakeButton.onClick.Invoke();
            _answer(new ClientCommandOutcome(ClientCallableFault.Timeout, default, "", 1));
            Check(card, code + " no answer");
            card.LaterButton.onClick.Invoke();
            Assert.IsFalse(card.gameObject.activeSelf, "nobody is held at the card");
            Assert.IsTrue(TeamGift.IsPutOff);
            Assert.IsTrue(TeamGift.Waits, "the gift stays");
            card = TeamGiftCard.Open((RectTransform)_root.transform);

            Fleet("34 WWW 888", "Maximilian-Alexander W.");
            card.TakeButton.onClick.Invoke();
            _answer(Given());
            Check(card, code + " came");
            Assert.AreEqual("34 WWW 888", card.PlateText);
            Assert.AreEqual("Maximilian-Alexander W.", card.DriverText);
            Assert.IsNull(card.TakeButton);
            Assert.IsNotNull(card.FindJobButton);
            Assert.IsNotNull(card.SeeFleetButton);
        }

        static void Check(TeamGiftCard card, string what)
        {
            foreach (var size in new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f), new Vector2(2532f, 1170f) })
            {
                card.Fit(size.x, size.y);
                var scale = MapHudLayout.CanvasScale(size.x, size.y);
                Assert.LessOrEqual(card.CardRect.rect.height * scale, size.y * 0.9f, what + " inside the screen");
                foreach (var text in card.CardRect.GetComponentsInChildren<Text>(true))
                {
                    if (text.text.Length == 0)
                        continue;
                    StringAssert.DoesNotContain("ops.", text.text);
                    var room = text.rectTransform.rect;
                    if (text.horizontalOverflow == HorizontalWrapMode.Wrap && text.name == "Body")
                        Assert.LessOrEqual(text.preferredHeight, room.height + 0.5f, what + " body");
                    else
                        Assert.LessOrEqual(text.preferredWidth, room.width + 0.5f, what + " " + text.name + ": " + text.text);
                    var right = card.CardRect.InverseTransformPoint(text.transform.TransformPoint(new Vector3(room.xMax, 0f, 0f))).x;
                    Assert.LessOrEqual(right, card.CardRect.rect.xMax + 0.5f, what + " " + text.name + " inside the card");
                }

                foreach (var button in card.CardRect.GetComponentsInChildren<Button>(true))
                {
                    var hit = button.targetGraphic.rectTransform.rect.height;
                    Assert.Greater(hit, 0f, what + " " + button.name);
                }
            }
        }
    }
}
