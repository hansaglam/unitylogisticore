using System;
using System.Collections;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Rewarded ads (AD_REWARD_CONTRACT): the phone's own "watched" gives nothing, the server's word does; nothing is asked or
    /// shown without an ad front; no command goes twice by itself; every amount on a button is the server's.
    /// </summary>
    public sealed class RewardedAdTests
    {
        const string Id = "0123456789abcdef0123456789abcdef";
        const string City = ClientAdPlacements.CityHalfPrice;
        const string Login = ClientAdPlacements.LoginDouble;
        const string Offline = ClientAdPlacements.OfflineDouble;

        sealed class Front : IRewardedAdFront
        {
            public bool Loaded = true;
            public bool Opens = true;
            public int Asked;
            public readonly List<string> Shown = new List<string>();
            public Action<RewardedAdEnd> End;

            public bool Ready => Loaded;
            public event Action Changed;

            public void Prepare() => Asked++;

            public bool Show(string adRewardId, Action<RewardedAdEnd> ended)
            {
                if (!Opens)
                    return false;
                Shown.Add(adRewardId);
                End = ended;
                return true;
            }

            public void Load(bool loaded)
            {
                Loaded = loaded;
                Changed?.Invoke();
            }
        }

        readonly List<KeyValuePair<string, IReadOnlyDictionary<string, object>>> _sent = new List<KeyValuePair<string, IReadOnlyDictionary<string, object>>>();
        readonly List<ClientAdReceipt> _paid = new List<ClientAdReceipt>();
        readonly Dictionary<string, Dictionary<string, object>> _places = new Dictionary<string, Dictionary<string, object>>();
        ClientEnvironmentSettings _settings;
        Front _front;
        GameObject _root;
        Action<object> _answer;
        Action<Exception> _fail;
        double _now;
        int _reads;
        bool _readFails;

        [SetUp]
        public void SetUp()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            ClientConnectionAuthorization.ApproveForTests();
            _settings = OfflineEarningsTests.BindEmulator();
            AdRewards.ResetForTests();
            RewardedAdFronts.ResetForTests();
            _sent.Clear();
            _paid.Clear();
            _now = 100d;
            _reads = 0;
            _readFails = false;
            _answer = null;
            _fail = null;
            _places[City] = Place(City, 1, null);
            _places[Login] = Place(Login, 1, "100000");
            _places[Offline] = Place(Offline, 1, "500000");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root);
            _root = null;
            MapCityStore.ClearOverride();
            MapPackShopStore.ClearOverride();
            LocaleService.TrySelect(LocaleCodes.English);
            AdRewards.ResetForTests();
            RewardedAdFronts.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            FirebaseClient.ResetForTests();
            UnityEngine.Object.DestroyImmediate(_settings);
        }

        static Dictionary<string, object> Place(string placement, int remaining, string offer, string status = null, string amount = null)
        {
            return OfflineEarningsTests.Map(
                "placement", placement,
                "remainingToday", remaining,
                "priceBps", placement == City ? (object)5000 : null,
                "offer", offer == null ? null : OfflineEarningsTests.Map("amount", offer),
                "session", status == null ? null : OfflineEarningsTests.Map("adRewardId", Id, "status", status, "amount", amount));
        }

        Dictionary<string, object> State()
        {
            return OfflineEarningsTests.Map(
                "hasCompany", true, "economyReady", true, "rulesVersion", "ad_rewards_v1", "dayKey", "2026-12-29",
                "nextResetAt", "2099-12-29T21:00:00.000Z", "currency", "LGC", "scale", 2,
                "places", new List<object> { _places[City], _places[Login], _places[Offline] });
        }

        void SignIn(bool front = true)
        {
            AdRewards.Clock = () => _now;
            if (front)
                RewardedAdFronts.Register(_front = new Front());
            var session = new ClientStaffSession(ClientAdRequests.TryValidateCommandRequest);
            session.SetInvokers((name, payload, ok, fail) =>
            {
                Assert.AreEqual(ClientAdCallables.GetMyAdRewards, name);
                _reads++;
                if (_readFails)
                    fail(new TimeoutException());
                else
                    ok(OfflineEarningsTests.Envelope(State()));
            }, (name, request, ok, fail) =>
            {
                _sent.Add(new KeyValuePair<string, IReadOnlyDictionary<string, object>>(name, request));
                _answer = ok;
                _fail = fail;
            });
            AdRewards.HandleAuth("uid-a", OfflineEarningsTests.Ready(), session);
            AdRewards.Paid += receipt => _paid.Add(receipt);
        }

        void Begun(string placement, string status = "open")
        {
            _answer(OfflineEarningsTests.Envelope(OfflineEarningsTests.Map("placement", placement, "adRewardId", Id, "status", status, "amount", null, "currency", "LGC", "scale", 2)));
        }

        void Claimed(string placement, string amount)
        {
            _answer(OfflineEarningsTests.Envelope(OfflineEarningsTests.Map("placement", placement, "amount", amount, "balance", "9900000", "currency", "LGC", "scale", 2, "operationId", "op")));
        }

        void Pass(double seconds)
        {
            _now += seconds;
            AdRewards.Tick();
        }

        static object Payload(IReadOnlyDictionary<string, object> request, string field)
        {
            return ((IDictionary)request["payload"])[field];
        }

        [Test]
        public void WithoutAnAdFront_NothingIsAskedAndNothingIsOffered()
        {
            Assert.IsFalse(ClientLaunchSwitches.RewardedAds, "the owner opens ads with the live launch");
            Assert.IsFalse(AdMobFront.Serves(ClientLaunchSwitches.RewardedAds, RuntimePlatform.Android));
            Assert.IsFalse(AdMobFront.Serves(true, RuntimePlatform.WindowsEditor), "never in the Editor");
            Assert.IsTrue(AdMobFront.Serves(true, RuntimePlatform.IPhonePlayer));
            SignIn(false);
            Pass(1000d);
            Assert.AreEqual(0, _reads);
            Assert.IsFalse(AdRewards.TryOffer(Login, out _));
            Assert.IsFalse(AdRewards.Start(Login));
            Assert.IsEmpty(_sent);
        }

        [Test]
        public void AnOffer_NeedsALoadedAd_TodaysRight_AndSomethingToWin()
        {
            _places[Offline] = Place(Offline, 0, null);
            SignIn();
            Assert.AreEqual(1, _front.Asked, "an ad is asked for once the server says one can be watched");
            Assert.IsTrue(AdRewards.TryOffer(Login, out var offer));
            Assert.AreEqual("100000", offer.AmountMinor);
            Assert.IsTrue(AdRewards.TryOffer(City, out offer));
            Assert.IsEmpty(offer.AmountMinor, "the city's price is the city row's");
            Assert.IsFalse(AdRewards.TryOffer(Offline, out _), "used today");
            _front.Load(false);
            Assert.IsFalse(AdRewards.TryOffer(Login, out _), "no ad is loaded");
            _front.Load(true);
            _places[Login] = Place(Login, 1, null);
            AdRewards.Refresh();
            Assert.IsFalse(AdRewards.TryOffer(Login, out _), "nothing collected yet: nothing to double");
        }

        [Test]
        public void AWatchedAd_WaitsForTheServersWord_ThenTakesTheRewardOnce()
        {
            SignIn();
            Assert.IsTrue(AdRewards.Start(Login));
            Assert.IsFalse(AdRewards.Start(Login), "one at a time");
            Assert.AreEqual(ClientAdCallables.BeginAdReward, _sent[0].Key);
            Assert.AreEqual(1, ((IDictionary)_sent[0].Value["payload"]).Count, "only the place: no amount, no word of the phone's own");
            Begun(Login);
            CollectionAssert.AreEqual(new[] { Id }, _front.Shown, "the server's number goes with the ad");
            _places[Login] = Place(Login, 1, "100000", "open", "100000");
            _front.End(RewardedAdEnd.Watched);
            Assert.AreEqual(1, _sent.Count, "the phone's word alone takes nothing");
            Assert.AreEqual(OpsContent.AdConfirming, AdRewards.BusyKey);
            Pass(1.1d);
            Assert.AreEqual(1, _sent.Count, "the server has not heard from the ad network yet");
            _places[Login] = Place(Login, 1, "100000", "watched", "100000");
            Pass(2.1d);
            Assert.AreEqual(2, _sent.Count);
            Assert.AreEqual(ClientAdCallables.ClaimAdReward, _sent[1].Key);
            Assert.AreEqual(Id, Payload(_sent[1].Value, "adRewardId"));
            _places[Login] = Place(Login, 0, null);
            Claimed(Login, "100000");
            Assert.AreEqual(1, _paid.Count);
            Assert.AreEqual("100000", _paid[0].AmountMinor);
            Assert.IsFalse(AdRewards.Busy);
            Assert.IsFalse(AdRewards.TryOffer(Login, out _));
            _front.End(RewardedAdEnd.Watched);
            Pass(500d);
            Assert.AreEqual(2, _sent.Count, "a second word from the ad changes nothing");
        }

        [TestCase(RewardedAdEnd.Stopped, OpsContent.AdStopped)]
        [TestCase(RewardedAdEnd.Failed, OpsContent.AdFailed)]
        public void AnAdThatWasNotFinished_TakesNothing_AndCanBeTriedAgain(RewardedAdEnd end, string message)
        {
            SignIn();
            AdRewards.Start(Login);
            Begun(Login);
            _front.End(end);
            Assert.AreEqual(message, AdRewards.MessageFor(Login));
            Assert.IsEmpty(AdRewards.MessageFor(Offline));
            Assert.IsTrue(AdRewards.TryOffer(Login, out _), "the day's right is still there");
            Pass(500d);
            Assert.AreEqual(1, _sent.Count);
        }

        [Test]
        public void AnAdThatDoesNotOpen_OrARefusal_SaysSo()
        {
            SignIn();
            _front.Opens = false;
            AdRewards.Start(Login);
            Begun(Login);
            Assert.AreEqual(OpsContent.AdFailed, AdRewards.MessageFor(Login));
            AdRewards.Start(Login);
            _fail(new ClientCommandException("AD_REWARD_LIMIT_REACHED"));
            Assert.IsFalse(AdRewards.Busy);
            Assert.IsNotEmpty(AdRewards.MessageFor(Login));
            Assert.IsEmpty(_front.Shown);
        }

        [Test]
        public void AWordThatComesLate_KeepsTheReward_ForTheNextTapWithoutAnotherAd()
        {
            SignIn();
            AdRewards.Start(Login);
            Begun(Login);
            _places[Login] = Place(Login, 1, "100000", "open", "100000");
            _front.End(RewardedAdEnd.Watched);
            for (var i = 0; i < 25; i++)
                Pass(1d);
            Assert.IsFalse(AdRewards.Busy, "the player does not wait for ever");
            Assert.AreEqual(OpsContent.AdLate, AdRewards.MessageFor(Login));
            Assert.IsFalse(AdRewards.TryOffer(Login, out _), "no second ad for the same reward");
            _places[Login] = Place(Login, 1, "100000", "watched", "100000");
            Pass(60d);
            Assert.AreEqual(1, _sent.Count, "nothing is taken without a tap once the player went on");
            Assert.IsEmpty(AdRewards.MessageFor(Login));
            Assert.IsTrue(AdRewards.TryOffer(Login, out var offer));
            Assert.IsTrue(offer.Watched);
            _front.Load(false);
            Assert.IsTrue(AdRewards.Start(Login), "also without a loaded ad");
            Begun(Login, "watched");
            Assert.AreEqual(1, _front.Shown.Count, "not shown again");
            Assert.AreEqual(ClientAdCallables.ClaimAdReward, _sent[2].Key);
        }

        [Test]
        public void ALostClaim_IsDecidedByTheServer_AndTheNextTapCarriesTheSameKey()
        {
            _places[Offline] = Place(Offline, 0, null, "watched", "500000");
            SignIn();
            AdRewards.Start(Offline);
            Begun(Offline, "watched");
            _fail(new TimeoutException());
            Assert.AreEqual(OpsContent.ClaimLost, AdRewards.MessageFor(Offline));
            Assert.AreEqual(2, _sent.Count, "not sent again by itself");
            AdRewards.Start(Offline);
            Begun(Offline, "watched");
            Assert.AreEqual(_sent[1].Value["idempotencyKey"], _sent[3].Value["idempotencyKey"]);
            _places[Offline] = Place(Offline, 0, null);
            _fail(new TimeoutException());
            Assert.IsFalse(AdRewards.Busy);
            Assert.IsEmpty(AdRewards.MessageFor(Offline), "the server paid the lost one");
            Assert.IsEmpty(_paid, "and no amount is made up for it");
        }

        [Test]
        public void TheCity_GetsTheNumber_AndUnlockCityCarriesIt()
        {
            SignIn();
            var number = "none";
            Assert.IsTrue(AdRewards.Start(City, "tr-35-izmir", id => number = id));
            Assert.AreEqual("tr-35-izmir", Payload(_sent[0].Value, "cityId"));
            Begun(City);
            _places[City] = Place(City, 1, null, "watched");
            _front.End(RewardedAdEnd.Watched);
            Pass(1.1d);
            Assert.AreEqual(Id, number);
            Assert.AreEqual(1, _sent.Count, "unlockCity spends it, not claimAdReward");

            var unlock = ClientValue.CommandRequest(ClientValue.NewIdempotencyKey(), ClientCityRequests.AdPayload("tr-35-izmir", Id));
            Assert.IsTrue(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.UnlockCity, unlock));
            Assert.IsFalse(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.SelectHeadquarters, unlock));
            var both = new Dictionary<string, object>(ClientCityRequests.AdPayload("tr-35-izmir", Id)) { { "payWith", "gold" } };
            Assert.IsFalse(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.UnlockCity, ClientValue.CommandRequest(ClientValue.NewIdempotencyKey(), both)));
            Assert.IsFalse(ClientCityRequests.TryValidateCommandRequest(ClientCityCallables.UnlockCity, ClientValue.CommandRequest(ClientValue.NewIdempotencyKey(), ClientCityRequests.AdPayload("tr-35-izmir", "x"))));
        }

        [Test]
        public void SignOut_ForgetsTheAd_AndANewDayIsReadByItself()
        {
            SignIn();
            AdRewards.Start(Login);
            Begun(Login);
            var end = _front.End;
            Assert.IsTrue(AdRewards.Watching, "the pause under an ad is no time away");
            AdRewards.SignOut();
            Assert.IsFalse(AdRewards.Watching);
            end(RewardedAdEnd.Watched);
            Pass(100d);
            Assert.AreEqual(1, _sent.Count);
            Assert.IsFalse(AdRewards.TryOffer(Login, out _));
        }

        [Test]
        public void AStateThatIsNotUnderstood_OffersNothing_AndAnUnknownPlaceIsLeftOut()
        {
            Assert.IsTrue(ClientAdParser.TryState(OfflineEarningsTests.Map("hasCompany", false, "economyReady", false), out var state));
            Assert.IsFalse(state.Ready);
            var good = State();
            ((List<object>)good["places"]).Add(OfflineEarningsTests.Map("placement", "delivery_bonus", "remainingToday", 3));
            Assert.IsTrue(ClientAdParser.TryState(good, out state));
            Assert.AreEqual(3, state.Places.Length);
            _places[Login] = Place(Login, 1, "12.5");
            Assert.IsFalse(ClientAdParser.TryState(State(), out _), "money is whole minor units");
            _places[Login] = Place(Login, 1, "100000", "paid", "100000");
            Assert.IsFalse(ClientAdParser.TryState(State(), out _));
        }

        [Test]
        public void TheAdMobIds_AreTheOwners_OrGooglesSamplesInADevelopmentBuild()
        {
            var own = AdMobConfig.Parse("{\"androidAppId\":\"ca-app-pub-1234567890123456~1234567890\",\"androidUnitId\":\"ca-app-pub-1234567890123456/1234567890\"}");
            Assert.IsTrue(AdMobConfig.Complete(own, false));
            Assert.IsFalse(AdMobConfig.Complete(own, true));
            Assert.AreEqual(own.androidUnitId, AdMobConfig.UnitFor(own, false, false));
            Assert.IsEmpty(AdMobConfig.UnitFor(own, true, false), "a release build never shows sample ads");
            Assert.IsTrue(AdMobConfig.IsUnitId(AdMobConfig.UnitFor(null, true, true)));
            Assert.IsFalse(AdMobConfig.IsUnitId("ca-app-pub-1234567890123456~1234567890"), "an app id is no ad unit");
            Assert.IsNull(AdMobConfig.Parse("not json"));
            Assert.IsTrue(AdMobLocalConfig.Missing(true, false, false));
            Assert.IsFalse(AdMobLocalConfig.Missing(false, false, false));
            var settings = Resources.Load<ScriptableObject>("GoogleMobileAdsSettings");
            Assert.IsNotNull(settings, "without its settings the ad library stops the app at start");
            var written = new UnityEditor.SerializedObject(settings);
            Assert.AreEqual(AdMobConfig.SampleAndroidApp, written.FindProperty("adMobAndroidAppId").stringValue, "no live id in the repo");
            Assert.AreEqual(AdMobConfig.SampleIosApp, written.FindProperty("adMobIOSAppId").stringValue);
            Assert.IsEmpty(written.FindProperty("userTrackingUsageDescription").stringValue, "no tracking question");
        }

        // ---------------------------------------------------------------- the three buttons

        IEnumerator Words(string code)
        {
            MapSceneSetup.EnsureLocalization();
            LocaleService.TrySelect(code);
            for (var i = 0; i < 300 && FacilityHud.Lookup(OpsContent.Table, OpsContent.AdWatch).Length == 0; i++)
                yield return null;
            _root = new GameObject("Root", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(844f, 390f);
        }

        static string Text(string key, string value) => string.Format(FacilityHud.Lookup(OpsContent.Table, key), value);

        /// <summary>The turning mark stands left of the words, never on them.</summary>
        static void AssertWaits(Button button)
        {
            var face = button.GetComponent<UiButtonFace>();
            Assert.AreEqual(UiButtonState.Loading, face.State);
            var mark = (RectTransform)face.Spinner.transform;
            var words = face.Label.rectTransform;
            var parent = (RectTransform)words.parent;
            var left = parent.InverseTransformPoint(words.TransformPoint(words.rect.center)).x - face.Label.preferredWidth * 0.5f;
            var right = parent.InverseTransformPoint(mark.TransformPoint(mark.rect.center)).x + mark.rect.width * 0.5f;
            Assert.LessOrEqual(right, left, face.Label.text);
        }

        static void AssertFits(Button button, string label)
        {
            var text = button.GetComponent<UiButtonFace>().Label;
            Assert.IsNotEmpty(text.text, label);
            StringAssert.DoesNotContain("ops.", text.text);
            StringAssert.DoesNotContain("{0}", text.text);
            Assert.LessOrEqual(text.preferredWidth, ((RectTransform)button.transform).rect.width - 8f, label + ": " + text.text);
        }

        [UnityTest]
        public IEnumerator TheCityDialog_ShowsBothPrices_AndOpensWithTheAdsNumber([Values("en", "tr", "de")] string code)
        {
            yield return Words(code);
            MapCityBanners.DisableForTests();
            MapCityStore.Override(MapCitySnapshot.Fixture(new ClientCityState("tr-06-ankara", "city_unlock_v1", "LGC", 2, new[]
            {
                new ClientCityTerms("tr-06-ankara", true, 0, "", 0, false, "", false),
                new ClientCityTerms("tr-35-izmir", false, 4, "2480000", 4, false, "620000", false, adPriceMinor: "1240000")
            })));
            var without = MapCityUnlockDialog.Open(_root.transform, "tr-35-izmir");
            Assert.IsEmpty(without.AdText, "no ad front: the dialog is as it was");
            without.Close();

            SignIn();
            var dialog = MapCityUnlockDialog.Open(_root.transform, "tr-35-izmir");
            var sent = new List<string>();
            Action<MapCityCommandOutcome> reply = null;
            dialog.SendAd = (city, number, done) =>
            {
                sent.Add(city + " " + number);
                reply = done;
            };
            var culture = LocaleService.CurrentCulture;
            Assert.AreEqual(Text(OpsContent.AdCity, MapDispatchCopy.Money("1240000", "LGC", 2, culture)), dialog.AdText);
            Assert.AreEqual(Text(OpsContent.AdCityTake, MapDispatchCopy.Money("2480000", "LGC", 2, culture)), dialog.YesText);
            foreach (var size in new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f) })
            {
                dialog.Fit(size.x, size.y);
                Assert.LessOrEqual(dialog.CardRect.rect.height, size.y);
                AssertFits(dialog.Ad, code);
                AssertFits(dialog.Yes, code);
                var ad = (RectTransform)dialog.Ad.transform;
                var yes = (RectTransform)dialog.Yes.transform;
                Assert.LessOrEqual(yes.anchoredPosition.y, ad.anchoredPosition.y - ad.rect.height, "one under the other");
            }

            dialog.Ad.onClick.Invoke();
            Assert.AreEqual(MapCityUnlockDialog.Phase.Sending, dialog.Current);
            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.AdOpening), dialog.AdText, "the wait shows on the tapped button");
            Assert.IsEmpty(dialog.StatusText, "and not as a refusal");
            AssertWaits(dialog.Ad);
            Assert.AreEqual(UiButtonState.Disabled, dialog.Yes.GetComponent<UiButtonFace>().State);
            Begun(City);
            _places[City] = Place(City, 1, null, "watched");
            _front.End(RewardedAdEnd.Watched);
            Assert.IsEmpty(sent);
            Pass(1.1d);
            CollectionAssert.AreEqual(new[] { "tr-35-izmir " + Id }, sent);
            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.CityUnlockBusy), dialog.AdText, "still that button while the city opens");
            reply(new MapCityCommandOutcome(ClientCallableFault.NonRetryableCommand, "INSUFFICIENT_FUNDS", 1, null, null));
            Assert.AreEqual(MapCityUnlockDialog.Phase.Confirming, dialog.Current);
            Assert.AreEqual(Text(OpsContent.AdCityTake, MapDispatchCopy.Money("1240000", "LGC", 2, culture)), dialog.AdText, "the watched ad is not lost");
            MapCityBanners.ResetForTests();
        }

        [UnityTest]
        public IEnumerator TheEarningsCard_StaysOpenForTheOffer_AndPaysItOnce([Values("en", "tr", "de")] string code)
        {
            yield return Words(code);
            // The most an ad can bring here.
            _places[Offline] = Place(Offline, 1, "1000000");
            SignIn();
            OfflineEarnings.ShowFullDemoForTests();
            var card = OfflineEarningsCard.Open((RectTransform)_root.transform);
            card.Fit(844f, 390f);
            card.Paint();
            // The server's payment, not the demo's.
            OfflineEarnings.ResetForTests();
            card.OnCollected(new ClientOfflineReceipt(3, "500000", "LGC", 2));
            Assert.IsFalse(card.CollectButton.gameObject.activeSelf, "paid: nothing left to press");
            card.Tick(0.1f);
            var amount = MapDeliveryResult.MoneyText("1000000", "LGC", 2, LocaleService.CurrentCulture);
            Assert.AreEqual(Text(OpsContent.AdWatch, amount), card.CollectButton.GetComponent<UiButtonFace>().Label.text);
            AssertFits(card.CollectButton, code);
            AssertFits(card.LaterButton, code);
            card.Tick(60f);
            Assert.IsTrue(OfflineEarningsCard.AnyOpen, "the player decides");

            // A folding phone or a split screen builds the card anew: what was collected is still on it.
            var got = card.AmountText;
            var since = card.RowText(3);
            card.Fit(1920f, 1080f);
            card.Tick(0.1f);
            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.OfflineCollected), card.TitleText);
            Assert.AreEqual(got, card.AmountText);
            Assert.IsNotEmpty(since);
            Assert.AreEqual(since, card.RowText(3));
            Assert.AreEqual(Text(OpsContent.AdWatch, amount), card.CollectButton.GetComponent<UiButtonFace>().Label.text);
            AssertFits(card.CollectButton, code);
            card.Fit(844f, 390f);
            card.Tick(0.1f);
            card.CollectButton.onClick.Invoke();
            Assert.AreEqual(1, _sent.Count);
            Begun(Offline);
            _front.End(RewardedAdEnd.Stopped);
            card.PaintOffer();
            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.AdStopped), card.NoteText);
            foreach (var text in card.Texts)
            {
                if (text.text.Length > 0)
                    Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 0.5f, code + " " + text.name + ": " + text.text);
            }

            card.LaterButton.onClick.Invoke();
            Assert.IsFalse(OfflineEarningsCard.AnyOpen);
        }

        [UnityTest]
        public IEnumerator TheDailyScreen_OffersTheAdOnlyAfterTheReward([Values("en", "tr", "de")] string code)
        {
            yield return Words(code);
            SignIn();
            var item = new GameObject("Daily", typeof(RectTransform));
            item.transform.SetParent(_root.transform, false);
            var panel = item.AddComponent<DailyPanel>();
            var source = new Collected();
            panel.Bind(source);
            var safe = new Rect(47f, 21f, 750f, 369f);
            panel.Apply(844f, 390f, safe);
            panel.Open();
            panel.Apply(844f, 390f, safe);
            var amount = DailyMoney("100000");
            Assert.AreEqual(Text(OpsContent.AdWatch, amount), panel.ClaimButton.GetComponent<UiButtonFace>().Label.text);
            Assert.IsTrue(panel.ClaimInteractable);
            AssertFits(panel.ClaimButton, code);
            Assert.IsTrue(panel.TapLogin());
            Assert.AreEqual(0, source.Claims, "the reward itself is not asked for again");
            Assert.AreEqual(ClientAdCallables.BeginAdReward, _sent[0].Key);
            panel.Apply(844f, 390f, safe);
            Assert.IsFalse(panel.ClaimInteractable, "busy");
            AssertWaits(panel.ClaimButton);

            AdRewards.SignOut();
            panel.Apply(844f, 390f, safe);
            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.DailyLoginClaimed), panel.ClaimButton.GetComponent<UiButtonFace>().Label.text);
        }

        static string DailyMoney(string minor) => MapDispatchCopy.Money(minor, "LGC", 2, LocaleService.CurrentCulture);

        /// <summary>Today's login reward is collected.</summary>
        sealed class Collected : IDailySource
        {
            readonly ClientDailyState _state;
            public int Claims;

            public Collected()
            {
                var s = DailyDemoSource.BuildState();
                var login = new ClientDailyLogin(4, true, false, 4, s.Login.TodayRewardMinor, s.Login.Rewards);
                _state = new ClientDailyState(s.DayKey, "2026-12-10T21:00:00.000Z", s.NextResetAt, "lc_dev_daily_quests_v1", 3, s.Quests, login, s.Currency, s.Scale);
            }

            public bool IsDemo => false;
            public bool Loading => false;
            public bool Failed => false;

            public bool TryGetState(out ClientDailyState state)
            {
                state = _state;
                return true;
            }

            public double ResetSeconds(float realtime) => 3600d;

            public void Refresh()
            {
            }

            public void ClaimLogin(Action<DailyClaimResult> done) => Claims++;

            public void ClaimQuest(string slot, Action<DailyClaimResult> done) => Claims++;
        }
    }
}
