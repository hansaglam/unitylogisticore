using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>G1/G2 without the engine: when the welcome is due, and that only a collision offers the switch.</summary>
    public sealed class AccountFirstRunPureTests
    {
        [Test]
        public void Welcome_OnlyOnceWithTheFlagAProviderAndNoLink()
        {
            Assert.IsTrue(AccountWelcome.Due(true, false, true, false));
            Assert.IsFalse(AccountWelcome.Due(false, false, true, false), "sign-in off");
            Assert.IsFalse(AccountWelcome.Due(true, true, true, false), "seen once already");
            Assert.IsFalse(AccountWelcome.Due(true, false, false, false), "no provider on this device: nothing to offer");
            Assert.IsFalse(AccountWelcome.Due(true, false, true, true), "linked already");
        }

        /// <summary>
        /// Owner, 1 Jan: a player who deleted the account (or signed out) had the welcome "seen" on this device, so nothing
        /// opened any more: an empty map without a company, after a restart too. Seen counts only while somebody is signed in.
        /// </summary>
        [Test]
        public void Welcome_ComesBack_WhenNobodyIsSignedInAnyMore()
        {
            Assert.IsTrue(AccountWelcome.StillOwed(false, false, false), "a new device");
            Assert.IsFalse(AccountWelcome.StillOwed(true, false, false), "a returning player, and while Firebase still reads the session");
            Assert.IsTrue(AccountWelcome.StillOwed(true, true, false), "deleted, signed out, or a phone's backup without its session");
            Assert.IsFalse(AccountWelcome.StillOwed(true, true, true), "the guest's new session is on its way");
        }

        [Test]
        public void GuideStartsOver_OnlyForAPlayerWithoutACompany()
        {
            foreach (CompanySetupStep step in Enum.GetValues(typeof(CompanySetupStep)))
                Assert.AreEqual(step == CompanySetupStep.NeedName, AppMoments.IsNewPlayer(step), step.ToString());
        }

        [Test]
        public void SignedOut_OnlyOnceFirebaseItselfSaysSo()
        {
            ClientJobsRuntime.ResetForTests();
            try
            {
                Assert.IsFalse(ClientJobsRuntime.SignedOut, "not known yet");
                ClientJobsRuntime.NotifyAuth("");
                Assert.IsFalse(ClientJobsRuntime.SignedOut, "the first look at the user comes before the stored session is read");
                ClientJobsRuntime.AuthSaid("uid");
                Assert.IsFalse(ClientJobsRuntime.SignedOut);
                ClientJobsRuntime.AuthSaid("");
                Assert.IsTrue(ClientJobsRuntime.SignedOut, "the account was deleted or signed out");
                ClientJobsRuntime.AuthSaid("uid-2");
                Assert.IsFalse(ClientJobsRuntime.SignedOut, "the next player");
                ClientJobsRuntime.AuthSaid("");
                ClientJobsRuntime.ResetForTests();
                Assert.IsFalse(ClientJobsRuntime.SignedOut);
            }
            finally
            {
                ClientJobsRuntime.ResetForTests();
            }
        }

        [Test]
        public void Guest_PlaysOnEveryPhone_AndInTheEditorOnTheLiveServerOnly()
        {
            Assert.IsTrue(AppMoments.GuestPlays(true, false, ClientConnectionDecision.StayOffline), "a phone always could");
            Assert.IsTrue(AppMoments.GuestPlays(false, true, ClientConnectionDecision.ConnectToProduction), "the owner's live try in the editor");
            Assert.IsFalse(AppMoments.GuestPlays(false, true, ClientConnectionDecision.StayOffline), "the demo in the editor stays as it was");
            Assert.IsFalse(AppMoments.GuestPlays(false, true, ClientConnectionDecision.ConnectToEmulator), "the emulator has its own test sign-in");
            Assert.IsFalse(AppMoments.GuestPlays(false, false, ClientConnectionDecision.ConnectToProduction), "no desktop player");
        }

        [Test]
        public void Switch_IsOfferedOnlyAfterACollision()
        {
            Action<Action<AccountSignInResult>> switchAccount = done => { };
            Assert.IsTrue(new AccountSignInResult(AccountSignInOutcome.Collision, "", switchAccount).CanSwitch);
            Assert.IsFalse(new AccountSignInResult(AccountSignInOutcome.Collision, "").CanSwitch, "no credential, no switch");
            Assert.IsFalse(new AccountSignInResult(AccountSignInOutcome.Failed, "", switchAccount).CanSwitch);
            Assert.IsFalse(new AccountSignInResult(AccountSignInOutcome.Linked, "uid", switchAccount).CanSwitch);
        }

        [Test]
        public void Apple_TokenNonceAndHash()
        {
            Assert.AreEqual("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", AppleNativeTokenSource.Sha256Hex("abc"), "Apple gets the SHA-256 in lowercase hex");
            var nonce = AppleNativeTokenSource.NewNonce(32);
            Assert.AreEqual(32, nonce.Length);
            StringAssert.IsMatch("^[0-9A-Za-z._-]+$", nonce);
            Assert.AreNotEqual(nonce, AppleNativeTokenSource.NewNonce(32), "fresh each time");

            var token = AppleNativeTokenSource.TokenOf(AppleNativeTokenSource.StatusToken, "id-token", nonce);
            Assert.IsTrue(token.HasToken);
            Assert.AreEqual(nonce, token.RawNonce, "Firebase gets the raw nonce");
            Assert.IsTrue(AppleNativeTokenSource.TokenOf(AppleNativeTokenSource.StatusCancelled, "", nonce).Cancelled);
            Assert.IsFalse(AppleNativeTokenSource.TokenOf(AppleNativeTokenSource.StatusFailed, "", nonce).HasToken);
            Assert.IsFalse(AppleNativeTokenSource.TokenOf(AppleNativeTokenSource.StatusToken, "", nonce).HasToken, "no token is a failure");
            Assert.IsFalse(AppleNativeTokenSource.TokenOf(AppleNativeTokenSource.StatusUnavailable, "", nonce).Cancelled);
        }

        [Test]
        public void Providers_NeedAFirebaseAppThisBuildMayUse()
        {
            var before = AccountFeatures.SignIn;
            try
            {
                AccountFeatures.SignIn = true;
                AccountProviders.Register(new AppleNativeTokenSource());
                Assert.IsTrue(AccountProviders.IsAvailable(AccountProvider.Apple));
                Assert.IsFalse(new FirebaseAccountAuthenticator(() => null).IsAvailable(AccountProvider.Apple), "no Firebase app: no Apple button, no native sheet");
            }
            finally
            {
                AccountFeatures.SignIn = before;
                AccountProviders.Clear();
            }
        }

        [Test]
        public void FirstRun_TheWelcomeComesBeforeTheHeadquarters()
        {
            Assert.AreEqual(FirstRunStep.Welcome, AppFirstRun.Next(true, false, true, true, false, true, 0f));
            Assert.AreEqual(FirstRunStep.None, AppFirstRun.Next(true, true, true, true, false, true, 0f), "the welcome is open: nothing over it");
        }
    }

    /// <summary>G1 welcome and G2 collision choice in the engine, with a fake authenticator; nothing reaches Firebase.</summary>
    public sealed class AccountFirstRunTests
    {
        GameObject _root;
        Fake _auth;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.English);
            LocalizationSettings.StringDatabase.GetTableAsync(ShellContent.Table).WaitForCompletion();
            AccountFeatures.SignIn = true;
            AccountWelcome.ResetForTests();
            _root = new GameObject("WelcomeRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(844f, 390f);
            _auth = new Fake();
            _auth.Available.Add(AccountProvider.Apple);
            _auth.Available.Add(AccountProvider.Google);
        }

        [TearDown]
        public void TearDown()
        {
            AccountFeatures.SignIn = false;
            AccountWelcome.ResetForTests();
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        AccountSignInPanel Welcome()
        {
            var panel = AccountSignInPanel.OpenWelcome(_root.transform);
            Assert.IsNotNull(panel);
            panel.UseAuthenticator(_auth);
            return panel;
        }

        [Test]
        public void Welcome_HasAppleGoogleAndGuest_AndNoClose()
        {
            var panel = Welcome();
            Assert.IsTrue(panel.Welcome);
            Assert.AreEqual("Welcome to LogistiCore", panel.TitleText);
            Assert.IsTrue(panel.AppleButton.gameObject.activeSelf);
            Assert.IsTrue(panel.GoogleButton.gameObject.activeSelf);
            Assert.IsTrue(panel.GuestButton.gameObject.activeSelf);
            Assert.IsFalse(panel.CloseButton.gameObject.activeSelf, "a choice, not a dismissal");
            Assert.IsTrue(AccountSignInPanel.AnyOpen);

            // Owner, 22 Dec: the guest gets an anonymous session; no provider sheet opens.
            panel.GuestButton.onClick.Invoke();
            Assert.AreEqual(1, _auth.Guests, "one anonymous sign-in");
            Assert.AreEqual(0, _auth.SignIns.Count, "no provider sign-in");
            Assert.IsTrue(panel.Busy, "waits for the session");
            panel.GuestButton.onClick.Invoke();
            Assert.AreEqual(1, _auth.Guests, "one at a time");
            _auth.ReplyGuest(new AccountSignInResult(AccountSignInOutcome.SignedIn, "uid"));
            Assert.IsFalse(panel.IsOpen);
            Assert.IsTrue(AccountWelcome.Seen, "once: the guest is not asked again");

            // Settings opens the same panel without the welcome.
            var settings = AccountSignInPanel.Open(_root.transform);
            Assert.IsFalse(settings.Welcome);
            Assert.IsFalse(settings.GuestButton.gameObject.activeSelf);
            Assert.IsTrue(settings.CloseButton.gameObject.activeSelf);
        }

        [Test]
        public void Welcome_AGuestWithoutABackendStillPlaysOn()
        {
            var panel = Welcome();
            panel.GuestButton.onClick.Invoke();
            _auth.ReplyGuest(new AccountSignInResult(AccountSignInOutcome.Unavailable, ""));
            Assert.IsFalse(panel.IsOpen, "the demo: closes as before");
            Assert.IsTrue(AccountWelcome.Seen);
            Assert.IsFalse(panel.Busy);
        }

        /// <summary>
        /// Owner's run of 36ee2fe: the anonymous sign-in did not happen, yet the welcome closed as seen and the guide
        /// came. A failed guest sign-in keeps the welcome, unseen, with the retry line; a second tap tries again.
        /// </summary>
        [Test]
        public void Welcome_AFailedGuestSignIn_StaysWithTheRetryLine_AndTriesAgain()
        {
            var panel = Welcome();
            panel.GuestButton.onClick.Invoke();
            _auth.ReplyGuest(new AccountSignInResult(AccountSignInOutcome.Failed, ""));
            Assert.IsTrue(panel.IsOpen, "back on the welcome, not the guide");
            Assert.IsFalse(AccountWelcome.Seen, "the welcome comes back until a sign-in works");
            Assert.IsFalse(AccountWelcome.AwaitingSession, "no session is coming");
            Assert.IsFalse(panel.Busy);
            Assert.AreEqual("Sign-in did not work. Try again.", panel.StatusText);
            Assert.IsTrue(panel.GuestButton.interactable);

            panel.GuestButton.onClick.Invoke();
            Assert.AreEqual(2, _auth.Guests, "a tap tries again (never automatically)");
            _auth.ReplyGuest(new AccountSignInResult(AccountSignInOutcome.SignedIn, "uid"));
            Assert.IsFalse(panel.IsOpen);
            Assert.IsTrue(AccountWelcome.Seen);
            Assert.IsTrue(AccountWelcome.AwaitingSession, "the first run now waits for the session");
        }

        [Test]
        public void Guest_LaterSignsInFromSettings_TheProviderTapReachesTheAuthenticator()
        {
            // Owner, 22 Dec (item 4): the guest's anonymous user is what the Apple/Google sign-in links to
            // (FirebaseAccountAuthenticator.LinksToCurrentUser); here the guest path reaches that sign-in.
            var welcome = Welcome();
            welcome.GuestButton.onClick.Invoke();
            _auth.ReplyGuest(new AccountSignInResult(AccountSignInOutcome.SignedIn, "uid"));
            Assert.IsFalse(welcome.IsOpen);

            var settings = AccountSignInPanel.Open(_root.transform);
            settings.UseAuthenticator(_auth);
            Assert.IsTrue(settings.AppleButton.gameObject.activeSelf, "a guest (no link) is offered Apple");
            Assert.IsTrue(settings.GoogleButton.gameObject.activeSelf, "and Google");
            settings.AppleButton.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { AccountProvider.Apple }, _auth.SignIns);
            Assert.AreEqual(1, _auth.Guests, "no second guest session");
            _auth.Reply(new AccountSignInResult(AccountSignInOutcome.Linked, "uid"));
            Assert.IsFalse(settings.IsOpen);
        }

        [Test]
        public void Welcome_ASignInMarksItSeen()
        {
            var panel = Welcome();
            panel.AppleButton.onClick.Invoke();
            _auth.Reply(new AccountSignInResult(AccountSignInOutcome.Linked, "uid"));
            Assert.IsFalse(panel.IsOpen);
            Assert.IsTrue(AccountWelcome.Seen);
        }

        [Test]
        public void Collision_AsksWhichCompany_KeepSendsNothing()
        {
            var panel = Welcome();
            panel.GoogleButton.onClick.Invoke();
            var switches = 0;
            _auth.Reply(new AccountSignInResult(AccountSignInOutcome.Collision, "", done => switches++));
            var dialog = _root.transform.Find(AccountCollisionDialog.ObjectName).GetComponent<AccountCollisionDialog>();
            Assert.IsTrue(dialog.IsOpen);
            Assert.AreEqual("We know this account", dialog.TitleText);
            StringAssert.Contains("not deleted", dialog.BodyText, "the guest company is never deleted silently");
            Assert.AreEqual("Stay with the guest company", dialog.KeepText);
            Assert.AreEqual("Switch to my account", dialog.SwitchText);
            Assert.AreEqual(UiButtonKind.Primary, dialog.SwitchButton.GetComponent<UiButtonFace>().Kind, "the way to the Founder reward is the main button");
            Assert.AreEqual(UiButtonKind.Secondary, dialog.KeepButton.GetComponent<UiButtonFace>().Kind);
            Assert.AreEqual("Did you play the first game?", dialog.Founder.AskText);

            dialog.KeepButton.onClick.Invoke();
            Assert.AreEqual(0, switches, "keep: no sign-in");
            Assert.IsFalse(dialog.IsOpen);
            Assert.IsFalse(panel.IsOpen);
            Assert.IsTrue(AccountWelcome.Seen);
        }

        [Test]
        public void Collision_SwitchSignsInOnce_AndAFailureKeepsTheChoice()
        {
            var panel = Welcome();
            panel.AppleButton.onClick.Invoke();
            Action<AccountSignInResult> pending = null;
            var switches = 0;
            _auth.Reply(new AccountSignInResult(AccountSignInOutcome.Collision, "", done =>
            {
                switches++;
                pending = done;
            }));
            var dialog = _root.transform.Find(AccountCollisionDialog.ObjectName).GetComponent<AccountCollisionDialog>();
            dialog.SwitchButton.onClick.Invoke();
            dialog.SwitchButton.onClick.Invoke();
            Assert.AreEqual(1, switches, "one sign-in however often it is tapped");
            pending(new AccountSignInResult(AccountSignInOutcome.Failed, ""));
            Assert.IsTrue(dialog.IsOpen);
            Assert.AreEqual("Sign-in did not work. Try again.", dialog.StatusText);

            dialog.SwitchButton.onClick.Invoke();
            Assert.AreEqual(2, switches);
            pending(new AccountSignInResult(AccountSignInOutcome.SignedIn, "uid"));
            Assert.IsFalse(dialog.IsOpen);
            Assert.IsFalse(panel.IsOpen);
        }

        [TestCase(LocaleCodes.Turkish, "LogistiCore'a hoş geldin", "Misafir olarak devam et")]
        [TestCase(LocaleCodes.German, "Willkommen bei LogistiCore", "Als Gast fortfahren")]
        public void Welcome_Copy(string code, string title, string guest)
        {
            Assert.IsTrue(LocaleService.TrySelect(code));
            LocalizationSettings.StringDatabase.GetTableAsync(ShellContent.Table).WaitForCompletion();
            var panel = Welcome();
            panel.SetOpen(true);
            Assert.AreEqual(title, panel.TitleText);
            Assert.AreEqual(guest, panel.GuestButton.GetComponentInChildren<UnityEngine.UI.Text>(true).text);
        }

        sealed class Fake : IAccountAuthenticator
        {
            public readonly HashSet<AccountProvider> Available = new HashSet<AccountProvider>();
            public readonly List<AccountProvider> SignIns = new List<AccountProvider>();
            Action<AccountSignInResult> _done;

            public bool IsAvailable(AccountProvider provider) => Available.Contains(provider);
            public bool IsSignedIn => false;
            public AccountLink Link => AccountLink.None;

            public void SignIn(AccountProvider provider, Action<AccountSignInResult> done)
            {
                SignIns.Add(provider);
                _done = done;
            }

            public void Reply(AccountSignInResult result) => _done(result);

            public int Guests;
            Action<AccountSignInResult> _guest;

            public void SignInAsGuest(Action<AccountSignInResult> done)
            {
                Guests++;
                _guest = done;
            }

            public void ReplyGuest(AccountSignInResult result) => _guest(result);

            public void SignOut()
            {
            }
        }
    }
}
