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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// İ7 sign-in and account deletion (docs/api-contracts/ACCOUNT_CONTRACT.md, docs/release/giris.md): the flag is off
    /// by default and then nothing changes; the request and typed confirmation; one call per tap and no automatic
    /// retry; LIVE_HOLD in the game; the sign-in panel's buttons follow the flag and the token sources; Settings shows
    /// its sign-in row only with the flag on; the editor emulator token is the documented JSON form.
    /// İ9 (owner, 21 Dec): Settings ends with an Account section whose Delete account button shows for every player,
    /// guests included, with the flag on or off; the dialog says the deletion cannot be undone, in every language.
    /// </summary>
    public sealed class AccountTests
    {
        GameObject _root;
        MapCommandShell _shell;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.English);
            LocalizationSettings.StringDatabase.GetTableAsync(ShellContent.Table).WaitForCompletion();
            AccountFeatures.SignIn = false;
            AccountProviders.Clear();
            ClientAccountFunctionsInvoker.ResetForTests();
            _root = new GameObject("AccountRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            _shell = _root.GetComponent<MapCommandShell>();
            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
        }

        [TearDown]
        public void TearDown()
        {
            AccountFeatures.SignIn = false;
            AccountProviders.Clear();
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        // ---- flag and providers ----

        [Test]
        public void Flag_IsOffByDefault_AndProvidersNeedFlagAndSource()
        {
            Assert.IsFalse(AccountFeatures.SignIn);
            Assert.AreEqual("", AccountFeatures.DeletionWebUrl, "owner fills the URL at the live launch");
            AccountProviders.Register(new FakeSource(AccountProvider.Apple));
            Assert.IsFalse(AccountProviders.IsAvailable(AccountProvider.Apple), "flag off hides every provider");
            AccountFeatures.SignIn = true;
            Assert.IsTrue(AccountProviders.IsAvailable(AccountProvider.Apple));
            Assert.IsFalse(AccountProviders.IsAvailable(AccountProvider.Google), "no token source, no button");
            AccountProviders.Clear();
            Assert.IsFalse(AccountProviders.IsAvailable(AccountProvider.Apple));
        }

        [Test]
        public void FirebaseAuthenticator_WithFlagOff_ReportsUnavailableWithoutAskingForAToken()
        {
            var source = new FakeSource(AccountProvider.Google);
            AccountProviders.Register(source);
            var results = new List<AccountSignInResult>();
            new FirebaseAccountAuthenticator(() => null).SignIn(AccountProvider.Google, results.Add);
            Assert.AreEqual(1, results.Count);
            Assert.AreEqual(AccountSignInOutcome.Unavailable, results[0].Outcome);
            Assert.AreEqual(0, source.Requests);
        }

        // ---- request and confirmation ----

        [Test]
        public void Request_IsProtocolVersionAndConfirmationOnly()
        {
            var request = AccountDeletionRequest.Build();
            CollectionAssert.AreEquivalent(new[] { "protocolVersion", "confirmation" }, request.Keys);
            Assert.AreEqual(ClientProtocol.Version, request["protocolVersion"]);
            Assert.AreEqual("DELETE_MY_ACCOUNT", request["confirmation"]);
            Assert.AreEqual("deleteMyAccount", AccountDeletionRequest.Callable);
        }

        [TestCase("DELETE", "DELETE", true)]
        [TestCase(" delete ", "DELETE", true)]
        [TestCase("sil", "SİL", true)]
        [TestCase("SİL", "SİL", true)]
        [TestCase("SIL", "SİL", true)]
        [TestCase("löschen", "LÖSCHEN", true)]
        [TestCase("DELET", "DELETE", false)]
        [TestCase("", "DELETE", false)]
        [TestCase("DELETE", "", false)]
        [TestCase("SİLL", "SİL", false)]
        public void TypedWord_MatchesIgnoringCaseSpacesAndTurkishI(string typed, string word, bool expected)
        {
            Assert.AreEqual(expected, AccountDeletionRequest.Matches(typed, word));
        }

        [Test]
        public void Envelope_DeletedOnlyForResultDeletedTrue()
        {
            Assert.IsTrue(AccountDeletionRequest.IsDeleted(Envelope(true)));
            Assert.IsFalse(AccountDeletionRequest.IsDeleted(Envelope(false)));
            Assert.IsFalse(AccountDeletionRequest.IsDeleted(null));
            Assert.IsFalse(AccountDeletionRequest.IsDeleted(new Dictionary<string, object> { { "protocolVersion", 1 } }));
        }

        [Test]
        public void ErrorCode_UsesTheDetailsCodeOrSafeFallbacks()
        {
            Assert.AreEqual("LIVE_HOLD", AccountDeletionRequest.ErrorCode(new ClientCommandException("LIVE_HOLD")));
            Assert.AreEqual("RETRY_LATER", AccountDeletionRequest.ErrorCode(new TimeoutException()));
            Assert.AreEqual("INTERNAL", AccountDeletionRequest.ErrorCode(new InvalidOperationException("x")));
            Assert.AreEqual("COMMAND_RATE_LIMITED", AccountDeletionRequest.ErrorCode(new AggregateException(new ClientCommandException("COMMAND_RATE_LIMITED"))));
        }

        // ---- session: one call per tap, never retried ----

        [Test]
        public void Session_WrongWordSendsNothing_RightWordSendsOnce_SuccessSignsOut()
        {
            var invoker = new FakeInvoker();
            var signOuts = 0;
            var session = new AccountDeletionSession(invoker.Invoke, () => signOuts++);
            Assert.IsFalse(session.TryStart("DEL", "DELETE"));
            Assert.AreEqual(0, invoker.Calls.Count);

            Assert.IsTrue(session.TryStart("delete", "DELETE"));
            Assert.AreEqual(AccountDeletionState.Busy, session.State);
            Assert.IsFalse(session.TryStart("delete", "DELETE"), "no second call while one is in flight");
            Assert.AreEqual(1, invoker.Calls.Count);
            Assert.AreEqual("deleteMyAccount", invoker.Calls[0]);

            invoker.Complete(Envelope(true));
            Assert.AreEqual(AccountDeletionState.Deleted, session.State);
            Assert.AreEqual(1, signOuts);
            Assert.IsFalse(session.TryStart("delete", "DELETE"), "a deleted account is not deleted again");
            Assert.AreEqual(1, invoker.Calls.Count);
        }

        [Test]
        public void Session_FailureIsNotRetried_ATapAfterwardsSendsAgain()
        {
            var invoker = new FakeInvoker();
            var signOuts = 0;
            var session = new AccountDeletionSession(invoker.Invoke, () => signOuts++);
            session.TryStart("DELETE", "DELETE");
            invoker.Fail(new ClientCommandException("RETRY_LATER"));
            Assert.AreEqual(AccountDeletionState.Failed, session.State);
            Assert.AreEqual("RETRY_LATER", session.ErrorCode);
            Assert.AreEqual(1, invoker.Calls.Count, "no automatic retry");
            Assert.AreEqual(0, signOuts);

            Assert.IsTrue(session.TryStart("DELETE", "DELETE"));
            Assert.AreEqual(2, invoker.Calls.Count);
            invoker.Complete(Envelope(false));
            Assert.AreEqual(AccountDeletionState.Failed, session.State, "an unexpected result is not a deletion");
            Assert.AreEqual(0, signOuts);
        }

        [Test]
        public void GameInvoker_StaysBehindLiveHold()
        {
            Exception failure = null;
            ClientAccountFunctionsInvoker.Invoke(AccountDeletionRequest.Callable, AccountDeletionRequest.Build(), _ => Assert.Fail("no call"), e => failure = e);
            Assert.IsInstanceOf<ClientCommandException>(failure);
            Assert.AreEqual("LIVE_HOLD", ((ClientCommandException)failure).DetailsCode);
            Assert.AreEqual(0, ClientAccountFunctionsInvoker.CallAsyncAttempts);

            ClientAccountFunctionsInvoker.Invoke("acceptContract", AccountDeletionRequest.Build(), _ => Assert.Fail("no call"), e => failure = e);
            Assert.AreEqual("INVALID_ARGUMENT", ((ClientCommandException)failure).DetailsCode);
        }

        // ---- sign-in panel ----

        [Test]
        public void SignInPanel_DoesNotOpenWithTheFlagOff()
        {
            Assert.IsNull(AccountSignInPanel.Open(_shell.transform));
            Assert.IsNull(_root.transform.Find(AccountSignInPanel.ObjectName));
            // İ9 (owner, 21 Dec): the delete dialog is no longer behind the flag; guests can delete too.
            Assert.IsNotNull(AccountDeletePanel.Open(_shell.transform));
        }

        [Test]
        public void SignInPanel_ShowsOnlyAvailableProviders_AndReportsAFailure()
        {
            AccountFeatures.SignIn = true;
            var auth = new FakeAuthenticator();
            var panel = AccountSignInPanel.Open(_shell.transform);
            Assert.IsNotNull(panel);
            panel.UseAuthenticator(auth);
            Assert.IsFalse(panel.AppleButton.gameObject.activeSelf);
            Assert.IsFalse(panel.GoogleButton.gameObject.activeSelf);

            auth.Available.Add(AccountProvider.Google);
            panel.UseAuthenticator(auth);
            Assert.IsFalse(panel.AppleButton.gameObject.activeSelf);
            Assert.IsTrue(panel.GoogleButton.gameObject.activeSelf);
            Assert.AreEqual("Keep your company", panel.TitleText);

            panel.GoogleButton.onClick.Invoke();
            Assert.AreEqual(1, auth.SignIns.Count);
            Assert.IsTrue(panel.Busy);
            panel.GoogleButton.onClick.Invoke();
            Assert.AreEqual(1, auth.SignIns.Count, "one sign-in at a time");
            auth.Finish(AccountSignInOutcome.Failed);
            Assert.AreEqual(ShellContent.SignInFailed, panel.StatusKey);
            Assert.AreEqual("Sign-in did not work. Try again.", panel.StatusText);

            panel.GoogleButton.onClick.Invoke();
            auth.Finish(AccountSignInOutcome.Linked);
            Assert.IsFalse(panel.IsOpen, "a successful sign-in closes the panel");
        }

        // ---- delete dialog ----

        [Test]
        public void DeletePanel_ConfirmWorksOnlyWithTheWord_ThenShowsDone()
        {
            AccountFeatures.SignIn = true;
            var invoker = new FakeInvoker();
            var signOuts = 0;
            var panel = AccountDeletePanel.Open(_shell.transform);
            panel.Use(invoker.Invoke, () => signOuts++);
            panel.SetOpen(true);
            Assert.AreEqual("Type DELETE to confirm", panel.PromptText);
            Assert.IsFalse(panel.WebLineShown, "no web line until the owner sets the URL");
            Assert.IsFalse(panel.ConfirmButton.interactable);

            panel.Input.text = "dele";
            panel.ConfirmButton.onClick.Invoke();
            Assert.AreEqual(0, invoker.Calls.Count);

            panel.Input.text = "delete";
            Assert.IsTrue(panel.ConfirmButton.interactable);
            panel.ConfirmButton.onClick.Invoke();
            Assert.AreEqual(1, invoker.Calls.Count);
            Assert.AreEqual("Deleting…", panel.StatusText);
            Assert.IsFalse(panel.ConfirmButton.interactable);
            invoker.Complete(Envelope(true));
            Assert.AreEqual(1, signOuts);
            Assert.AreEqual("Your account was deleted.", panel.StatusText);
            Assert.IsFalse(panel.ConfirmButton.gameObject.activeSelf);
        }

        [Test]
        public void DeletePanel_TurkishWord_AndWebLineWhenTheUrlIsSet()
        {
            AccountFeatures.SignIn = true;
            LocaleService.TrySelect(LocaleCodes.Turkish);
            LocalizationSettings.StringDatabase.GetTableAsync(ShellContent.Table).WaitForCompletion();
            var invoker = new FakeInvoker();
            var panel = AccountDeletePanel.Open(_shell.transform);
            panel.Use(invoker.Invoke, () => { });
            panel.UseWebUrl("https://example.test/delete");
            panel.SetOpen(true);
            Assert.AreEqual("Onaylamak için SİL yaz", panel.PromptText);
            Assert.IsTrue(panel.WebLineShown);
            StringAssert.Contains("https://example.test/delete", panel.WebText);
            panel.Input.text = "sil";
            Assert.IsTrue(panel.CanConfirm);
            panel.ConfirmButton.onClick.Invoke();
            invoker.Fail(new ClientCommandException("RETRY_LATER"));
            Assert.AreEqual("Silme tamamlanmadı. Tekrar dene.", panel.StatusText);
            Assert.AreEqual(1, invoker.Calls.Count);
        }

        // ---- settings ----

        [Test]
        public void Settings_FlagOff_HidesSignInButShowsDelete()
        {
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            settings.UseAccount(new FakeAuthenticator { SignedIn = true }, new FakeInvoker().Invoke);
            Assert.IsFalse(settings.AccountButton(AppSettingsPanel.AccountSignInRow).gameObject.activeSelf, "sign in keeps its gate");
            Assert.IsNull(settings.AccountSignIn());
            // İ9 (owner, 21 Dec): Delete account no longer follows the flag.
            Assert.IsTrue(settings.AccountButton(AppSettingsPanel.AccountDeleteRow).gameObject.activeSelf);
            Assert.IsNotNull(settings.AccountDelete());
        }

        [Test]
        public void Settings_FlagOn_SignInRowOpensThePanel_DeleteAlwaysShown()
        {
            AccountFeatures.SignIn = true;
            var auth = new FakeAuthenticator();
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            settings.UseAccount(auth, new FakeInvoker().Invoke);
            Assert.IsTrue(settings.AccountButton(AppSettingsPanel.AccountSignInRow).gameObject.activeSelf);
            // İ9: shown before signing in too (a guest, or no session yet).
            Assert.IsTrue(settings.AccountButton(AppSettingsPanel.AccountDeleteRow).gameObject.activeSelf);
            Assert.AreEqual("Sign in", settings.AccountText(AppSettingsPanel.AccountSignInRow));

            settings.AccountButton(AppSettingsPanel.AccountSignInRow).onClick.Invoke();
            var signIn = _root.transform.Find(AccountSignInPanel.ObjectName).GetComponent<AccountSignInPanel>();
            Assert.IsTrue(signIn.IsOpen);

            auth.SignedIn = true;
            settings.UseAccount(auth, new FakeInvoker().Invoke);
            Assert.AreEqual("Sign out", settings.AccountText(AppSettingsPanel.AccountSignInRow));
            Assert.IsTrue(settings.AccountButton(AppSettingsPanel.AccountDeleteRow).gameObject.activeSelf);
            Assert.AreEqual("Delete account", settings.AccountText(AppSettingsPanel.AccountDeleteRow));
            settings.AccountButton(AppSettingsPanel.AccountDeleteRow).onClick.Invoke();
            Assert.IsTrue(_root.transform.Find(AccountDeletePanel.ObjectName).GetComponent<AccountDeletePanel>().IsOpen);

            settings.AccountButton(AppSettingsPanel.AccountSignInRow).onClick.Invoke();
            Assert.AreEqual(1, auth.SignOuts);
            Assert.AreEqual("Sign in", settings.AccountText(AppSettingsPanel.AccountSignInRow));
        }

        [Test]
        public void Settings_AccountRowsSitInTheSoundColumnUnderVibration()
        {
            AccountFeatures.SignIn = true;
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            settings.UseAccount(new FakeAuthenticator { SignedIn = true }, new FakeInvoker().Invoke);
            settings.Fit(1920f, 1080f);
            var vibration = settings.AudioRow(AppSettingsPanel.AudioVibration);
            var signIn = settings.AccountRow(AppSettingsPanel.AccountSignInRow);
            var delete = settings.AccountRow(AppSettingsPanel.AccountDeleteRow);
            var header = settings.AccountSectionRect;
            Assert.Less(signIn.offsetMax.y, vibration.offsetMin.y, "below Vibration");
            // İ9 fix: sign in sits after the Account header in the guide row's band, so delete keeps the whole
            // effects band (half of it was too narrow for "Konto löschen").
            Assert.AreEqual(settings.GuideRow.offsetMin.y, signIn.offsetMin.y, 0.01f, "level with the guide row");
            Assert.AreEqual(vibration.offsetMax.x, signIn.offsetMax.x, 0.01f, "to the column's right edge");
            Assert.GreaterOrEqual(signIn.offsetMin.x, header.offsetMin.x + settings.AccountSectionLabel.preferredWidth, "after the header's text");
            Assert.AreEqual(vibration.offsetMin.x, delete.offsetMin.x, 0.01f, "delete from the column's left edge");
            Assert.AreEqual(vibration.offsetMax.x, delete.offsetMax.x, 0.01f, "to its right edge");
            Assert.LessOrEqual(delete.offsetMax.y, signIn.offsetMin.y + 0.01f, "delete under sign in");
            Assert.AreEqual(settings.EffectsRow.offsetMin.y, delete.offsetMin.y, 0.01f, "level with the effects row");
            // The rows are placed from the top of the card's scrolled content (owner, 21 Dec: the card keeps to its
            // frame and its rows scroll), so "inside" is inside that content.
            Assert.LessOrEqual(-delete.offsetMin.y, settings.ContentRect.rect.height, "inside the card's rows");
        }

        // ---- İ9 account section (owner, 21 Dec) ----

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void AccountSection_HeaderAndDeleteShowForEveryPlayer(bool flag, bool signedIn)
        {
            AccountFeatures.SignIn = flag;
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            settings.UseAccount(new FakeAuthenticator { SignedIn = signedIn }, new FakeInvoker().Invoke);
            Assert.AreEqual("Account", settings.AccountSectionText);
            Assert.IsTrue(settings.AccountSectionRect.gameObject.activeInHierarchy);
            var delete = settings.AccountButton(AppSettingsPanel.AccountDeleteRow);
            Assert.IsTrue(delete.gameObject.activeInHierarchy);
            Assert.IsTrue(delete.interactable);
            Assert.AreEqual("Delete account", settings.AccountText(AppSettingsPanel.AccountDeleteRow));
            Assert.AreEqual(flag, settings.AccountButton(AppSettingsPanel.AccountSignInRow).gameObject.activeSelf, "sign in keeps its gate");
        }

        [Test]
        public void AccountSection_IsTheLastSection()
        {
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            settings.UseAccount(new FakeAuthenticator(), new FakeInvoker().Invoke);
            settings.Fit(1920f, 1080f);
            var header = settings.AccountSectionRect;
            var delete = settings.AccountRow(AppSettingsPanel.AccountDeleteRow);
            Assert.Less(header.offsetMax.y, settings.SoundSectionRect.offsetMin.y, "under the Sound header");
            Assert.Less(header.offsetMax.y, settings.AudioRow(AppSettingsPanel.AudioVibration).offsetMin.y, "under Vibration");
            Assert.LessOrEqual(delete.offsetMax.y, header.offsetMin.y, "the button under its header");
            var rows = new[]
            {
                settings.LanguageRow(0), settings.LanguageRow(1), settings.LanguageRow(2), settings.GuideRow, settings.EffectsRow,
                settings.AudioRow(AppSettingsPanel.AudioMusic), settings.AudioRow(AppSettingsPanel.AudioSfx),
                settings.AudioRow(AppSettingsPanel.AudioVibration)
            };
            for (var i = 0; i < rows.Length; i++)
                Assert.LessOrEqual(delete.offsetMin.y, rows[i].offsetMin.y + 0.01f, rows[i].name + " is not under Delete account");
        }

        [Test]
        public void AccountSection_DeleteUsesTheButtonKitsIrreversibleStyle()
        {
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            var face = settings.AccountButton(AppSettingsPanel.AccountDeleteRow).GetComponent<UiButtonFace>();
            Assert.IsNotNull(face, "made by UiButtons");
            Assert.AreEqual(UiButtonKind.Secondary, face.Kind);
            Assert.AreEqual(MapHudPalette.Warn, face.Label.color, "the palette's warning colour");
            Assert.AreEqual(MapHudPalette.WarnLine, face.Face.Find("Line").GetComponent<Image>().color);
        }

        [TestCase(844f, 390f, false)]
        [TestCase(844f, 390f, true)]
        [TestCase(1920f, 1080f, false)]
        [TestCase(1920f, 1080f, true)]
        public void AccountSection_IsNotClipped(float width, float height, bool flag)
        {
            AccountFeatures.SignIn = flag;
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            settings.UseAccount(new FakeAuthenticator(), new FakeInvoker().Invoke);
            settings.Fit(width, height);
            var scale = settings.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
            var card = settings.CardRect.sizeDelta;
            Assert.LessOrEqual(card.x * scale, width, "card fits the screen");
            Assert.LessOrEqual(card.y * scale, height, "card fits the screen");
            // Rows are placed from the top of the card's scrolled content (owner, 21 Dec: the card keeps to its frame
            // between the top band and the tab bar, and its rows scroll), so "inside" is inside that content.
            var rows = settings.ContentRect.rect.height;
            var header = settings.AccountSectionRect;
            Assert.LessOrEqual(-header.offsetMin.y, rows, "header inside the card's rows");
            var delete = settings.AccountRow(AppSettingsPanel.AccountDeleteRow);
            Assert.GreaterOrEqual(-delete.offsetMax.y, 0f);
            Assert.LessOrEqual(-delete.offsetMin.y, rows, "button inside the card's rows");
            Assert.GreaterOrEqual(delete.offsetMin.x, 0f);
            Assert.GreaterOrEqual(-delete.offsetMax.x, 0f);
            var buttonWidth = card.x - delete.offsetMin.x + delete.offsetMax.x;
            Assert.Greater(buttonWidth, 0f);
            var codes = new[] { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };
            for (var i = 0; i < codes.Length; i++)
            {
                // The player's tap on the language row. Switching the language lays the map shell out again, and
                // here the shell is the root canvas Settings sits on: every text checked below stays at the size
                // Fit gave it (the shell skips Settings; KeepTextSizes is the panel's own safety net).
                Assert.AreEqual(codes[i], AppSettingsPanel.LanguageCode(i));
                settings.Choose(i);
                Assert.AreEqual(codes[i], LocaleService.CurrentCode);
                AssertFittedTextSizes(settings, codes[i] + " after the switch");
                settings.UseAccount(new FakeAuthenticator(), new FakeInvoker().Invoke);
                AssertFittedTextSizes(settings, codes[i]);
                var label = settings.AccountDeleteLabel;
                Assert.Greater(label.text.Length, 0, codes[i]);
                Assert.AreEqual(settings.EffectsLabel.fontSize, label.fontSize, codes[i] + " same text size as the other rows");
                Assert.LessOrEqual(label.preferredWidth, buttonWidth, codes[i] + " label fits its button");
                if (!flag)
                    continue;

                // With the flag on, sign in (and sign out) fits its row after the header, at the rows' text size.
                // The label is measured at its own size and style (GlyphWidth), not with preferredWidth: see there.
                var signIn = settings.AccountRow(AppSettingsPanel.AccountSignInRow);
                Assert.GreaterOrEqual(signIn.offsetMin.x, header.offsetMin.x + settings.AccountSectionLabel.preferredWidth, codes[i] + " sign in after the header's text");
                var signInLabel = settings.AccountSignInLabel;
                Assert.AreEqual(settings.EffectsLabel.fontSize, signInLabel.fontSize, codes[i] + " sign in at the rows' text size");
                var room = card.x - signIn.offsetMin.x + signIn.offsetMax.x - signInLabel.rectTransform.offsetMin.x + signInLabel.rectTransform.offsetMax.x;
                var signedIn = new FakeAuthenticator { SignedIn = true };
                settings.UseAccount(signedIn, new FakeInvoker().Invoke);
                AssertFittedTextSizes(settings, codes[i] + " signed in");
                Assert.LessOrEqual(GlyphWidth(signInLabel), room, codes[i] + " sign out fits its row" + Measured(signInLabel));
                signedIn.SignedIn = false;
                settings.UseAccount(signedIn, new FakeInvoker().Invoke);
                AssertFittedTextSizes(settings, codes[i] + " signed out");
                Assert.LessOrEqual(GlyphWidth(signInLabel), room, codes[i] + " sign in fits its row" + Measured(signInLabel));
            }
        }

        [Test]
        public void SettingsTexts_KeepTheirSize_WhenTheMapShellLaysOutAgain()
        {
            // The owner's 37 pt (21 Dec): here the shell is the root canvas, so Settings and its dialogs sit under it,
            // and the shell's relayout (Place) used to set their texts to the map's canvas font. Now it skips them
            // (MapCommandShell.OnRootOverlay); KeepTextSizes is not called, so this checks the shell alone.
            AccountFeatures.SignIn = true;
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            settings.UseAccount(new FakeAuthenticator { SignedIn = true }, new FakeInvoker().Invoke);
            settings.Fit(844f, 390f);
            AssertFittedTextSizes(settings, "after Fit");
            var dialog = settings.AccountDelete();
            Assert.IsNotNull(dialog);
            Assert.AreSame(_root.transform, dialog.transform.parent, "the delete dialog on the root canvas, the shell here");
            var dialogTexts = dialog.GetComponentsInChildren<Text>(true);
            Assert.Greater(dialogTexts.Length, 0);
            var dialogSizes = new int[dialogTexts.Length];
            for (var i = 0; i < dialogTexts.Length; i++)
                dialogSizes[i] = dialogTexts[i].fontSize;
            // Guard: a plain text of the shell's own is still set to the canvas font, so the relayout did run.
            var guard = new GameObject("Guard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
            guard.transform.SetParent(_root.transform, false);
            guard.fontSize = 1;

            _shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreNotEqual(1, guard.fontSize, "the shell's relayout re-fonts its own texts (else this test proves nothing)");
            Assert.AreNotEqual(settings.RowTextSize, guard.fontSize, "at a size other than the Settings rows'");
            AssertFittedTextSizes(settings, "after the shell's relayout");
            for (var i = 0; i < dialogTexts.Length; i++)
                Assert.AreEqual(dialogSizes[i], dialogTexts[i].fontSize, dialogTexts[i].name + " of the delete dialog keeps its size");
        }

        [Test]
        public void SettingsTexts_KeepTextSizes_PutsTheFittedSizesBack()
        {
            // The safety net (Paint and LateUpdate): whatever resizes the panel's texts from outside, the next frame
            // puts the sizes of the last Fit back and places the sign-in row after the header measured at its own size.
            AccountFeatures.SignIn = true;
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            settings.UseAccount(new FakeAuthenticator { SignedIn = true }, new FakeInvoker().Invoke);
            settings.Fit(844f, 390f);
            var signIn = settings.AccountRow(AppSettingsPanel.AccountSignInRow);
            var signInLeft = signIn.offsetMin.x;
            var texts = settings.GetComponentsInChildren<Text>(true);
            for (var i = 0; i < texts.Length; i++)
                texts[i].fontSize = 37;

            settings.KeepTextSizes();
            AssertFittedTextSizes(settings, "after an outside resize");
            Assert.AreEqual(signInLeft, signIn.offsetMin.x, 0.01f, "sign in after the header measured at its own size");
        }

        /// <summary>
        /// Every text of the panel is at the size of its last Fit: the title, the three section headers ("Hesap" among
        /// them), and the rows' labels and values, the sign-in/out row and the delete button ("Konto löschen") included.
        /// The delete button's hidden reason line (the kit's "Reason" label) is the one text at its own designed size,
        /// UiType.Reason at the button's unit, and is checked against exactly that.
        /// </summary>
        static void AssertFittedTextSizes(AppSettingsPanel settings, string context)
        {
            var row = settings.RowTextSize;
            var section = settings.SectionTextSize;
            Assert.Greater(row, 0, context + ": fitted");
            Assert.Greater(section, 0, context + ": fitted");
            Assert.Greater(settings.TitleTextSize, 0, context + ": fitted");
            Assert.AreEqual(row, settings.EffectsLabel.fontSize, context + ": effects row");
            Assert.AreEqual(row, settings.AccountDeleteLabel.fontSize, context + ": delete account at the rows' size ('" + settings.AccountDeleteLabel.text + "')");
            Assert.AreEqual(row, settings.AccountSignInLabel.fontSize, context + ": sign in/out at the rows' size ('" + settings.AccountSignInLabel.text + "')");
            Assert.AreEqual(section, settings.AccountSectionLabel.fontSize, context + ": Account header at the headers' size ('" + settings.AccountSectionLabel.text + "')");
            var reason = settings.AccountDeleteReason;
            Assert.IsNotNull(reason, context + ": the delete button's reason line");
            Assert.AreEqual(UiType.Reason.FontSize(AppSettingsPanel.DeleteButtonUnit(row)), settings.ReasonTextSize, context + ": reason size is UiType.Reason at the delete button's unit");
            Assert.AreEqual(settings.ReasonTextSize, reason.fontSize, context + ": the delete button's reason line at its designed size");
            var texts = settings.GetComponentsInChildren<Text>(true);
            var titles = 0;
            for (var i = 0; i < texts.Length; i++)
            {
                var size = texts[i].fontSize;
                if (texts[i] == reason)
                    continue;
                if (size == settings.TitleTextSize)
                    titles++;
                Assert.IsTrue(size == row || size == section || size == settings.TitleTextSize,
                    context + ": " + texts[i].name + " ('" + texts[i].text + "') at " + size + " pt, not the fitted " + row + " / " + section + " / " + settings.TitleTextSize);
            }

            Assert.GreaterOrEqual(titles, 1, context + ": the title");
        }

        /// <summary>
        /// The width <paramref name="label"/>'s one line of text takes at the label's own fontSize and fontStyle: the sum
        /// of its font's glyph advances, which is how a legacy Text lays out a line (no kerning; canvas scale 1 here).
        /// The owner's run at 60d092c printed both measures: "Çıkış yap" at 37 pt, glyphs 164 and preferredWidth 164, so
        /// preferredWidth was right and the label's fontSize itself was 37. The map shell's relayout on the language
        /// switch had set it, because these fixtures make the shell the root canvas (MapCommandShell.OnRootOverlay now
        /// skips Settings); AssertFittedTextSizes checks every size.
        /// </summary>
        static float GlyphWidth(Text label)
        {
            var font = label.font;
            Assert.IsNotNull(font, label.name + " has a font");
            var text = label.text;
            font.RequestCharactersInTexture(text, label.fontSize, label.fontStyle);
            var width = 0f;
            for (var i = 0; i < text.Length; i++)
            {
                Assert.IsTrue(font.GetCharacterInfo(text[i], out var glyph, label.fontSize, label.fontStyle), label.name + " has a glyph for '" + text[i] + "'");
                width += glyph.advance;
            }

            return width;
        }

        /// <summary>What a failed width check prints: the text, its size and both measures, so a red run says which was off.</summary>
        static string Measured(Text label)
        {
            return " ('" + label.text + "' at " + label.fontSize + " pt: glyphs " + GlyphWidth(label) + ", preferredWidth " + label.preferredWidth + ")";
        }

        [Test]
        public void AccountSection_GuestTapOpensTheDialog_LiveHoldAnswersAndNothingRetries()
        {
            var settings = AppSettingsPanel.Toggle(_shell.transform);
            // A guest: no flag; the game invoker (null here means the default one), which LIVE_HOLD closes.
            settings.UseAccount(new FakeAuthenticator(), null);
            settings.AccountButton(AppSettingsPanel.AccountDeleteRow).onClick.Invoke();
            var panel = _root.transform.Find(AccountDeletePanel.ObjectName).GetComponent<AccountDeletePanel>();
            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual("Type DELETE to confirm", panel.PromptText, "the typed confirmation stays");
            Assert.IsFalse(panel.ConfirmButton.interactable);

            panel.Input.text = "DELETE";
            panel.ConfirmButton.onClick.Invoke();
            Assert.AreEqual(1, panel.Session.InvokeCount);
            Assert.AreEqual(AccountDeletionState.Failed, panel.Session.State);
            Assert.AreEqual("LIVE_HOLD", panel.Session.ErrorCode);
            Assert.AreEqual(0, ClientAccountFunctionsInvoker.CallAsyncAttempts, "nothing leaves the game");
            Assert.AreEqual("Deletion did not finish. Try again.", panel.StatusText);
            Assert.AreEqual(1, panel.Session.InvokeCount, "no automatic retry");
            panel.ConfirmButton.onClick.Invoke();
            Assert.AreEqual(2, panel.Session.InvokeCount, "a second tap is a second call");
        }

        [TestCase(LocaleCodes.English, "This cannot be undone.", "guest")]
        [TestCase(LocaleCodes.Turkish, "Bu işlem geri alınamaz.", "Misafir")]
        [TestCase(LocaleCodes.German, "Das kann nicht rückgängig gemacht werden.", "Gast")]
        public void DeleteDialog_SaysItCannotBeUndone_AndWarnsGuests(string code, string irreversible, string guest)
        {
            LocaleService.TrySelect(code);
            LocalizationSettings.StringDatabase.GetTableAsync(ShellContent.Table).WaitForCompletion();
            var panel = AccountDeletePanel.Open(_shell.transform);
            panel.Use(new FakeInvoker().Invoke, () => { });
            panel.SetOpen(true);
            StringAssert.Contains(irreversible, panel.BodyText);
            StringAssert.Contains(guest, panel.GuestText);
            StringAssert.Contains(irreversible, Line(ShellContent.DeleteBody, code));
            StringAssert.Contains(guest, Line(ShellContent.DeleteGuest, code));
        }

        static string Line(string key, string code)
        {
            for (var i = 0; i < ShellContent.Lines.Length; i++)
            {
                var line = ShellContent.Lines[i];
                if (line.Key == key)
                    return code == LocaleCodes.Turkish ? line.Turkish : code == LocaleCodes.German ? line.German : line.English;
            }

            Assert.Fail("No line " + key);
            return null;
        }

        // ---- keys and editor emulator token ----

        [Test]
        public void AccountKeys_AreShellKeys()
        {
            var keys = new[]
            {
                ShellContent.AccountSection, ShellContent.AccountSignIn, ShellContent.AccountSignOut, ShellContent.AccountDelete,
                ShellContent.SignInTitle, ShellContent.SignInBody, ShellContent.SignInApple, ShellContent.SignInGoogle,
                ShellContent.SignInBusy, ShellContent.SignInFailed, ShellContent.DeleteTitle, ShellContent.DeleteBody,
                ShellContent.DeletePrompt, ShellContent.DeleteWord, ShellContent.DeleteConfirm, ShellContent.DeleteCancel,
                ShellContent.DeleteBusy, ShellContent.DeleteFailed, ShellContent.DeleteDone, ShellContent.DeleteWeb,
                ShellContent.DeleteGuest
            };
            for (var i = 0; i < keys.Length; i++)
            {
                CollectionAssert.Contains(ShellContent.Keys, keys[i]);
                StringAssert.StartsWith("shell.account.", keys[i]);
            }
        }

        [Test]
        public void EmulatorToken_IsTheDocumentedJsonForm_AppleCarriesTheHashedNonce()
        {
            Assert.AreEqual("{\"sub\":\"s\",\"email\":\"s@example.test\",\"email_verified\":true}", AccountEmulatorTokenSource.Json("s", ""));
            Assert.AreEqual("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", AccountEmulatorTokenSource.Sha256Hex("abc"));
            ProviderToken token = default;
            new AccountEmulatorTokenSource(AccountProvider.Apple, () => true).RequestToken(t => token = t);
            Assert.IsTrue(token.HasToken);
            StringAssert.Contains("\"nonce\":\"" + AccountEmulatorTokenSource.Sha256Hex(token.RawNonce) + "\"", token.IdToken);
            new AccountEmulatorTokenSource(AccountProvider.Google, () => false).RequestToken(t => token = t);
            Assert.IsFalse(token.HasToken, "no token off the emulator");
        }

        static Dictionary<string, object> Envelope(bool deleted)
        {
            return new Dictionary<string, object>
            {
                { "protocolVersion", 1 },
                { "serverTime", "2026-12-12T12:00:00.000Z" },
                { "result", new Dictionary<string, object> { { "deleted", deleted } } }
            };
        }

        sealed class FakeSource : IProviderTokenSource
        {
            public FakeSource(AccountProvider provider) => Provider = provider;
            public AccountProvider Provider { get; }
            public int Requests;
            public void RequestToken(Action<ProviderToken> done)
            {
                Requests++;
                done(new ProviderToken("token", "", ""));
            }
        }

        sealed class FakeInvoker
        {
            public readonly List<string> Calls = new List<string>();
            Action<object> _completed;
            Action<Exception> _failed;

            public void Invoke(string callable, IReadOnlyDictionary<string, object> payload, Action<object> completed, Action<Exception> failed)
            {
                Calls.Add(callable);
                _completed = completed;
                _failed = failed;
            }

            public void Complete(object raw) => _completed(raw);
            public void Fail(Exception error) => _failed(error);
        }

        sealed class FakeAuthenticator : IAccountAuthenticator
        {
            public readonly HashSet<AccountProvider> Available = new HashSet<AccountProvider>();
            public readonly List<AccountProvider> SignIns = new List<AccountProvider>();
            public bool SignedIn;
            public int SignOuts;
            Action<AccountSignInResult> _done;

            public bool IsAvailable(AccountProvider provider) => Available.Contains(provider);
            public bool IsSignedIn => SignedIn;

            public void SignIn(AccountProvider provider, Action<AccountSignInResult> done)
            {
                SignIns.Add(provider);
                _done = done;
            }

            public void Finish(AccountSignInOutcome outcome)
            {
                if (outcome == AccountSignInOutcome.SignedIn || outcome == AccountSignInOutcome.Linked)
                    SignedIn = true;
                _done(new AccountSignInResult(outcome, "uid"));
            }

            public void SignOut()
            {
                SignOuts++;
                SignedIn = false;
            }
        }
    }

    /// <summary>
    /// The İ9 Account section's widths as plain arithmetic (<see cref="AppSettingsPanel.Measure"/>,
    /// <see cref="AppSettingsPanel.AccountLayout"/>), so they also run without Unity; the Text measures in
    /// <see cref="AccountTests"/> need the engine. The delete button gets the whole Sound column with the flag on or
    /// off, and every language's label fits it even at one em per character: Barlow SemiBold, the button kit's font,
    /// has no glyph wider than 0.95 em (Æ). The old half-width slot failed this bound in every language.
    /// </summary>
    public sealed class AccountLayoutTests
    {
        [TestCase(844f, 390f, 1f)]
        [TestCase(932f, 430f, 1f)]
        [TestCase(1920f, 1080f, 1f)]
        [TestCase(2868f, 1320f, 3f)]
        public void Delete_SpansTheWholeSoundColumn_SignInStaysInIt(float width, float height, float scale)
        {
            var measure = AppSettingsPanel.Measure(width, height, scale);
            var left = measure.SoundLeft;
            var right = measure.Pad;
            Assert.AreEqual(measure.ColumnWidth, measure.CardWidth - left - right, 0.01f, "the Sound column");
            // Wherever the header's text ends (it depends on the language), delete keeps the column.
            for (var headerEnd = left; headerEnd <= measure.CardWidth + measure.Row; headerEnd += measure.Row * 0.25f)
            {
                var slots = AppSettingsPanel.AccountLayout(measure.CardWidth, left, right, headerEnd, measure.Gap);
                Assert.AreEqual(left, slots.DeleteLeft, 0.001f, "delete from the column's left edge");
                Assert.AreEqual(right, slots.DeleteRight, 0.001f, "to its right edge");
                Assert.AreEqual(right, slots.SignInRight, 0.001f, "sign in to the column's right edge");
                Assert.GreaterOrEqual(slots.SignInLeft, left, "sign in inside the column");
                Assert.Less(slots.SignInLeft, measure.CardWidth - slots.SignInRight, "sign in keeps a width");
                if (headerEnd + measure.Gap <= measure.CardWidth - right - 1f)
                    Assert.AreEqual(headerEnd + measure.Gap, slots.SignInLeft, 0.001f, "sign in a gap after the header");
            }
        }

        [TestCase(844f, 390f, 1f)]
        [TestCase(932f, 430f, 1f)]
        [TestCase(1920f, 1080f, 1f)]
        [TestCase(2868f, 1320f, 3f)]
        public void DeleteLabel_FitsItsButton_AtOneEmPerCharacter(float width, float height, float scale)
        {
            var measure = AppSettingsPanel.Measure(width, height, scale);
            var slots = AppSettingsPanel.AccountLayout(measure.CardWidth, measure.SoundLeft, measure.Pad, measure.SoundLeft, measure.Gap);
            var button = measure.CardWidth - slots.DeleteLeft - slots.DeleteRight;
            var line = Line(ShellContent.AccountDelete);
            var texts = new[] { line.English, line.Turkish, line.German };
            for (var i = 0; i < texts.Length; i++)
                Assert.LessOrEqual(texts[i].Length * measure.Label, button, texts[i] + " at the rows' text size");
        }

        /// <summary>
        /// Sign in and Sign out (flag on) fit the room the header's band leaves them, in every language and at the
        /// rows' text size. Their label is the built-in LegacyRuntime font (ShellWidgets.Builtin), metric-compatible
        /// with Arial: widths are its glyph advances (<see cref="ArialBold"/> for the bold label,
        /// <see cref="ArialRegular"/> for the header), plus a pixel per glyph for rounding. One em per character is
        /// too coarse here: Arial's widest letter is W at 0.944 em, and at that bound "Sign out" after "Account" would
        /// not fit at 932×430 or 1920×1080, while the real glyphs leave the label more than twice its width ("Sign out"
        /// 80 of 162 at 1920×1080, with the pixel per glyph).
        /// </summary>
        [TestCase(844f, 390f, 1f)]
        [TestCase(932f, 430f, 1f)]
        [TestCase(1920f, 1080f, 1f)]
        [TestCase(2868f, 1320f, 3f)]
        public void SignInLabels_FitTheirRow_AfterTheHeader(float width, float height, float scale)
        {
            var measure = AppSettingsPanel.Measure(width, height, scale);
            var header = Line(ShellContent.AccountSection);
            var signIn = Line(ShellContent.AccountSignIn);
            var signOut = Line(ShellContent.AccountSignOut);
            var headers = new[] { header.English, header.Turkish, header.German };
            var labels = new[] { new[] { signIn.English, signOut.English }, new[] { signIn.Turkish, signOut.Turkish }, new[] { signIn.German, signOut.German } };
            for (var i = 0; i < headers.Length; i++)
            {
                var headerEnd = measure.AccountHeaderLeft + Width(headers[i], ArialRegular, measure.Section);
                var slots = AppSettingsPanel.AccountLayout(measure.CardWidth, measure.SoundLeft, measure.Pad, headerEnd, measure.Gap);
                Assert.AreEqual(headerEnd + measure.Gap, slots.SignInLeft, 0.001f, headers[i] + ": sign in a gap after the header");
                var room = measure.CardWidth - slots.SignInLeft - slots.SignInRight - measure.RowLabelLeft - measure.Pad;
                for (var n = 0; n < labels[i].Length; n++)
                    Assert.LessOrEqual(Width(labels[i][n], ArialBold, measure.Label), room, labels[i][n] + " after " + headers[i]);
            }
        }

        /// <summary>A line's width in <paramref name="advances"/> (units per 2048 em) at <paramref name="size"/>, plus a pixel per glyph.</summary>
        static float Width(string text, Dictionary<char, int> advances, int size)
        {
            var units = 0;
            for (var i = 0; i < text.Length; i++)
            {
                if (!advances.TryGetValue(text[i], out var advance))
                    Assert.Fail("No Arial advance for '" + text[i] + "' in \"" + text + "\": add it from the font's hmtx table");
                units += advance;
            }

            return units * size / 2048f + text.Length;
        }

        /// <summary>Arial Bold advance widths (hmtx, 2048 units per em) for the letters of the sign-in labels.</summary>
        static readonly Dictionary<char, int> ArialBold = new Dictionary<char, int>
        {
            { ' ', 569 }, { 'A', 1479 }, { 'G', 1593 }, { 'S', 1366 }, { 'a', 1139 }, { 'b', 1251 }, { 'd', 1251 },
            { 'e', 1139 }, { 'g', 1251 }, { 'i', 569 }, { 'k', 1139 }, { 'l', 569 }, { 'm', 1821 }, { 'n', 1251 },
            { 'o', 1251 }, { 'p', 1251 }, { 'r', 797 }, { 't', 682 }, { 'u', 1251 }, { 'y', 1139 }, { 'Ç', 1479 },
            { 'ı', 569 }, { 'ş', 1139 }
        };

        /// <summary>Arial (regular) advance widths (hmtx, 2048 units per em) for the letters of the Account header.</summary>
        static readonly Dictionary<char, int> ArialRegular = new Dictionary<char, int>
        {
            { 'A', 1366 }, { 'H', 1479 }, { 'K', 1366 }, { 'a', 1139 }, { 'c', 1024 }, { 'e', 1139 }, { 'n', 1139 },
            { 'o', 1139 }, { 'p', 1139 }, { 's', 1024 }, { 't', 569 }, { 'u', 1139 }
        };

        static ShellContent.Line Line(string key)
        {
            for (var i = 0; i < ShellContent.Lines.Length; i++)
            {
                if (ShellContent.Lines[i].Key == key)
                    return ShellContent.Lines[i];
            }

            Assert.Fail("No line " + key);
            return default;
        }
    }
}
