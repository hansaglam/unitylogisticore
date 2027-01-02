using System;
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
    /// The game's short cards (<see cref="MessageDialog"/>): the welcome and the sign-in, the company choice, the
    /// notification question, delete account and "we cannot reach the server", in three languages on a small phone, a
    /// notched one, a large one and full HD: everything is in the safe area, whole, at least 44 pt to touch, and nothing
    /// lies on anything else.
    /// </summary>
    public sealed class MessageDialogTests
    {
        static readonly Vector2[] Screens = { new Vector2(844f, 390f), new Vector2(2532f, 1170f), new Vector2(2868f, 1320f), new Vector2(1920f, 1080f), new Vector2(2048f, 1536f) };

        static readonly Rect[] Safes =
        {
            new Rect(0f, 0f, 844f, 390f), new Rect(141f, 63f, 2250f, 1107f), new Rect(186f, 63f, 2496f, 1257f), new Rect(0f, 0f, 1920f, 1080f), new Rect(0f, 40f, 2048f, 1448f)
        };

        static readonly string[] Codes = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };

        const string CompanyId = "co_4f2a91c07b3e55aa4f2a91c07b3e55aa4f2a91c07b3e55aa4f2a91c07b3e55aa";

        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            foreach (var code in Codes)
            {
                LocaleService.TrySelect(code);
                LocalizationSettings.StringDatabase.GetTableAsync(ShellContent.Table).WaitForCompletion();
                LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
            }

            AccountFeatures.SignIn = true;
            AccountWelcome.ResetForTests();
            MapCompanySetup.ResetForTests();
            MapPackShopStore.Override(MapPackShopFixtures.Sample());
        }

        [TearDown]
        public void TearDown()
        {
            AccountFeatures.SignIn = AccountFeatures.V20Default;
            AccountWelcome.ResetForTests();
            MapCompanySetup.ResetForTests();
            CompanyRename.Reset();
            MapPackShopStore.ClearOverride();
            ConnectionCard.Online = () => true;
            HelpCard.OpenAddress = Application.OpenURL;
            MapCompanyStore.ClearTrusted();
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        [Test]
        public void EveryCard_IsWholeInTheSafeArea_InThreeLanguages()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                foreach (var code in Codes)
                {
                    Assert.IsTrue(LocaleService.TrySelect(code));
                    foreach (var kind in new[] { "welcome", "guest only", "failed", "sign-in", "collision", "notify", "delete", "server", "offline", "help", "help privacy", "reminder", "wait", "rename", "rename paid", "rename refused" })
                    {
                        Root(Screens[s]);
                        var dialog = Make(kind);
                        dialog.Fit(Screens[s].x, Screens[s].y, Safes[s]);
                        Canvas.ForceUpdateCanvases();
                        Check(dialog, Screens[s], Safes[s], kind + " " + code + " " + Screens[s]);
                    }
                }
            }
        }

        [Test]
        public void Welcome_ShowsOnlyTheWaysThisPhoneHas()
        {
            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.English));
            Root(Screens[0]);
            var panel = (AccountSignInPanel)Make("welcome");
            panel.Fit(844f, 390f);
            var tall = panel.CardRect.sizeDelta.y;
            Assert.AreEqual(UiButtonKind.Secondary, panel.GuestButton.GetComponent<UiButtonFace>().Kind, "quiet beside Apple and Google");
            panel.UseAuthenticator(new Ways(false, true));
            Assert.IsFalse(panel.AppleButton.gameObject.activeSelf);
            Assert.Less(panel.CardRect.sizeDelta.y, tall, "no hole where Apple would be");
            Assert.IsTrue(panel.Founder.Root.gameObject.activeSelf, "a way to sign in: a player of the first game is told where the reward is");
            panel.UseAuthenticator(new Ways(false, false));
            Assert.IsFalse(panel.Founder.Root.gameObject.activeSelf, "no way to sign in: nothing to point at");
            Assert.IsTrue(panel.GuestButton.gameObject.activeSelf, "a phone without either still plays");
            Assert.AreEqual(UiButtonKind.Primary, panel.GuestButton.GetComponent<UiButtonFace>().Kind, "the only way in is the card's button");
            panel.GuestButton.onClick.Invoke();
            Assert.IsTrue(panel.Busy);
        }

        [Test]
        public void Help_CopiesTheNumber_AndWritesToUs_WithoutTheUserId()
        {
            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.Turkish));
            Root(Screens[0]);
            var help = (HelpCard)Make("help");
            Assert.IsFalse(help.PrivacyButton.gameObject.activeSelf, "no address yet: no button that goes nowhere");
            var copied = "";
            var opened = "";
            HelpCard.CopyText = text => copied = text;
            HelpCard.OpenAddress = address => opened = address;
            Assert.AreEqual("Kopyala", help.CopyLabel);
            help.CopyButton.onClick.Invoke();
            Assert.AreEqual("4F2A-91C0-7B3E", copied);
            Assert.AreEqual("Kopyalandı", help.CopyLabel);
            help.WriteButton.onClick.Invoke();
            StringAssert.StartsWith("mailto:" + AccountFeatures.SupportEmail + "?subject=LogistiCore&body=", opened);
            StringAssert.Contains("4F2A-91C0-7B3E", opened);
            StringAssert.DoesNotContain(CompanyId.Substring(3), opened, "only the short number");
            help.UsePrivacyUrl("https://example.test/privacy");
            Assert.IsTrue(help.PrivacyButton.gameObject.activeSelf);
            help.PrivacyButton.onClick.Invoke();
            Assert.AreEqual("https://example.test/privacy", opened);
            help.CloseButton.onClick.Invoke();
            Assert.IsFalse(HelpCard.AnyOpen);

            Assert.AreEqual("", HelpCard.PlayerNumber(null));
            Assert.AreEqual("", HelpCard.PlayerNumber("company_1"), "a sample company has no number");
            Assert.AreEqual("", HelpCard.PlayerNumber("co_4F2A91C07B3E"));
            Assert.IsFalse(HelpCard.MailAddress("").Contains("--"));
        }

        [Test]
        public void Reminder_IsForAGuestWithACompanyWorthKeeping_Once()
        {
            Assert.IsFalse(AccountNudge.Due(true, false, 1, 3, true, true), "too early");
            Assert.IsTrue(AccountNudge.Due(true, false, 2, 1, true, true), "the second truck");
            Assert.IsTrue(AccountNudge.Due(true, false, 1, 4, true, true), "or level four");
            Assert.IsFalse(AccountNudge.Due(true, true, 4, 9, true, true), "once");
            Assert.IsFalse(AccountNudge.Due(true, false, 4, 9, false, true), "linked, or nobody signed in");
            Assert.IsFalse(AccountNudge.Due(true, false, 4, 9, true, false), "nothing to link with on this phone");
            Assert.IsFalse(AccountNudge.Due(false, false, 4, 9, true, true));

            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.Turkish));
            Root(Screens[0]);
            var panel = (AccountSignInPanel)Make("reminder");
            Assert.AreEqual("Şirketini koru", panel.TitleText);
            StringAssert.StartsWith("Şirketin büyüyor.", panel.BodyText);
            Assert.IsTrue(panel.CloseButton.gameObject.activeSelf, "closing it is always possible");
            AccountSignInPanel.Open(_root.transform);
            StringAssert.StartsWith("Şirketini her cihazda", panel.BodyText, "from Settings: its own words again");
        }

        [Test]
        public void BatterySaver_HalvesTheFrames_AndGivesThemBack()
        {
            Assert.AreEqual(60, MobileFrameRate.Target(false));
            Assert.AreEqual(30, MobileFrameRate.Target(true));
            var before = Application.targetFrameRate;
            var asked = 0;
            var saving = true;
            var was = MobileFrameRate.BatterySaver;
            MobileFrameRate.BatterySaver = () =>
            {
                asked++;
                return saving;
            };
            try
            {
                MobileFrameRate.Follow(100f);
                Assert.AreEqual(30, Application.targetFrameRate);
                MobileFrameRate.Follow(101f);
                Assert.AreEqual(1, asked, "not every frame");
                saving = false;
                MobileFrameRate.Follow(111f);
                Assert.AreEqual(60, Application.targetFrameRate);
            }
            finally
            {
                MobileFrameRate.BatterySaver = was;
                Application.targetFrameRate = before;
            }
        }

        [Test]
        public void Settings_HasHelpBesideItsCloseButton()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                foreach (var code in Codes)
                {
                    Assert.IsTrue(LocaleService.TrySelect(code));
                    Root(Screens[s]);
                    var settings = AppSettingsPanel.Toggle(_root.transform);
                    settings.Fit(Screens[s].x, Screens[s].y, Safes[s]);
                    Canvas.ForceUpdateCanvases();
                    var where = code + " " + Screens[s];
                    var help = World((RectTransform)settings.HelpButton.transform);
                    var close = World((RectTransform)settings.CloseButton.transform);
                    Assert.Less(help.xMax, close.xMin + 0.5f, where + " left of close");
                    var label = settings.HelpButton.GetComponent<UiButtonFace>().Label;
                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f, where + " '" + label.text + "'");
                    Assert.LessOrEqual(settings.TitleLabel.preferredWidth, settings.TitleLabel.rectTransform.rect.width + 0.5f, where + " title");
                    Assert.GreaterOrEqual(UiButtons.TouchSize(settings.HelpButton).y * settings.transform.lossyScale.y, 44f * UiScale.Factor(Screens[s].y) * 0.99f, where + " touch");
                    settings.HelpButton.onClick.Invoke();
                    Assert.IsTrue(HelpCard.AnyOpen);
                }
            }
        }

        [Test]
        public void Connection_FollowsTheSetup_AndClosesWithTheAnswer()
        {
            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.English));
            Action<ClientSetupReadOutcome> answer = null;
            var reads = 0;
            MapCompanySetup.Read = (callable, done) =>
            {
                reads++;
                answer = done;
            };
            MapCompanySetup.Refresh = () => { };
            MapCompanySetup.HandleAuth("uid-1", new ClientBackendStatus(ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, ""));
            answer(new ClientSetupReadOutcome(ClientCallableFault.NetworkUnavailable, default));
            Assert.IsTrue(MapCompanySetup.OutOfReach);

            Root(Screens[0]);
            var online = true;
            ConnectionCard.Online = () => online;
            var card = ConnectionCard.Open(_root.transform);
            Assert.IsTrue(ConnectionCard.AnyOpen);
            Assert.AreEqual("We cannot reach the server", card.TitleText);
            Assert.AreEqual("Try again", card.RetryText);
            online = false;
            Assert.IsTrue(card.Follow());
            Assert.AreEqual("No internet connection", card.TitleText);

            card.RetryButton.onClick.Invoke();
            Assert.AreEqual(2, reads, "the waiting read goes now");
            Assert.AreEqual("Trying to connect…", card.RetryText);
            Assert.IsFalse(card.RetryButton.interactable, "one at a time");
            Assert.IsTrue(card.Follow(), "it stays while it tries");
            answer(new ClientSetupReadOutcome(ClientCallableFault.NetworkUnavailable, default));
            Assert.IsTrue(card.Follow());
            Assert.AreEqual("Try again", card.RetryText);
            Assert.IsTrue(card.RetryButton.interactable);

            MapCompanySetup.SignOut();
            Assert.IsFalse(card.Follow(), "nothing to wait for");
            Assert.IsFalse(ConnectionCard.AnyOpen);
            Assert.IsFalse(ConnectionCard.Stays(CompanySetupStep.NeedName, true), "the name screen's turn");
            Assert.IsFalse(ConnectionCard.Stays(CompanySetupStep.Done, false));
            Assert.IsTrue(ConnectionCard.Stays(CompanySetupStep.ReadCompany, false));
        }

        [Test]
        public void WaitCard_SaysWhatIsBeingMadeReady_AndHasNoButton()
        {
            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.English));
            Action<ClientSetupReadOutcome> answer = null;
            MapCompanySetup.Read = (callable, done) => answer = done;
            MapCompanySetup.Refresh = () => { };
            Root(Screens[0]);
            var card = SetupWaitCard.Open(_root.transform);
            Assert.IsTrue(SetupWaitCard.AnyOpen);
            Assert.AreEqual("Getting your company ready", card.TitleText);
            Assert.AreEqual("Connecting to the server…", card.StepText);
            Assert.IsEmpty(card.GetComponentsInChildren<Button>(true), "it goes by itself");
            Assert.IsNotNull(card.GetComponentInChildren<UiSpinner>());

            MapCompanySetup.HandleAuth("uid-1", new ClientBackendStatus(ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, ""));
            Assert.IsNotNull(answer);
            card.PaintForTests();
            Assert.AreEqual("Connecting to the server…", card.StepText, "the first read is still the connection");

            SetupWaitCard.Close();
            Assert.IsFalse(SetupWaitCard.AnyOpen);
            Assert.AreEqual(OpsContent.SetupBusy, SetupWaitCard.StepKey(CompanySetupStep.CreateCompany));
            Assert.AreEqual(OpsContent.SetupBusy, SetupWaitCard.StepKey(CompanySetupStep.InitializeEconomy));
            Assert.AreEqual(OpsContent.SetupWaitFleet, SetupWaitCard.StepKey(CompanySetupStep.ProvisionFleet));
            Assert.AreEqual(OpsContent.SetupWaitFacility, SetupWaitCard.StepKey(CompanySetupStep.ProvisionFacility));
            Assert.AreEqual(OpsContent.SetupWaitCities, SetupWaitCard.StepKey(CompanySetupStep.Done));
        }

        MessageDialog Make(string kind)
        {
            var root = _root.transform;
            switch (kind)
            {
                case "welcome":
                case "guest only":
                case "failed":
                    var welcome = AccountSignInPanel.OpenWelcome(root);
                    var ways = new Ways(kind != "guest only", kind != "guest only");
                    welcome.UseAuthenticator(ways);
                    if (kind == "failed")
                    {
                        welcome.GuestButton.onClick.Invoke();
                        ways.Guest(new AccountSignInResult(AccountSignInOutcome.Failed, ""));
                        Assert.IsNotEmpty(welcome.StatusText);
                    }

                    return welcome;
                case "sign-in":
                    var signIn = AccountSignInPanel.Open(root);
                    signIn.UseAuthenticator(new Ways(true, true));
                    return signIn;
                case "collision":
                    return AccountCollisionDialog.Open(root, new AccountSignInResult(AccountSignInOutcome.Collision, "", done => { }), null);
                case "notify":
                    return NotificationPromptDialog.Open(root);
                case "delete":
                    var delete = AccountDeletePanel.Open(root);
                    delete.UseWebUrl("https://example.test/delete-account");
                    return delete;
                case "help":
                case "help privacy":
                    Assert.IsTrue(MapCompanyStore.TryApplyTrusted(new ClientEconomyState(true, true, CompanyId, "1500000", "LGC", 2, 40, 2, "cfg", "rules")));
                    var help = HelpCard.Open(root);
                    help.UsePrivacyUrl(kind == "help" ? "" : "https://example.test/privacy");
                    Assert.AreEqual("4F2A-91C0-7B3E", help.PlayerText);
                    return help;
                case "reminder":
                    var reminder = AccountSignInPanel.OpenReminder(root);
                    reminder.UseAuthenticator(new Ways(true, true));
                    return reminder;
                case "wait":
                    return SetupWaitCard.Open(root);
                case "rename":
                    return CompanyRenameDialog.Open(root, "Şahin Çağrı Nakliyat", new ClientNameChange("0", "1000000", "LGC", 2), null);
                case "rename paid":
                    return CompanyRenameDialog.Open(root, "Şahin Çağrı Nakliyat", new ClientNameChange("1000000", "1000000", "LGC", 2), null);
                case "rename refused":
                    CompanyRename.Reset();
                    CompanyRename.Command = (key, name, done) => done(new ClientCommandOutcome(ClientCallableErrors.FromDetailsCode("COMPANY_NAME_TOO_LONG"), default, "COMPANY_NAME_TOO_LONG", 1));
                    var refused = CompanyRenameDialog.Open(root, "Ay", new ClientNameChange("1000000", "1000000", "LGC", 2), null);
                    refused.Field.text = "Şahin Çağrı Nakliyat ve Lojistik";
                    refused.ChangeButton.onClick.Invoke();
                    Assert.IsNotEmpty(refused.StatusText);
                    return refused;
                default:
                    ConnectionCard.Online = () => kind == "server";
                    return ConnectionCard.Open(root);
            }
        }

        static void Check(MessageDialog dialog, Vector2 screen, Rect safe, string label)
        {
            var scale = dialog.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
            var size = dialog.CardRect.sizeDelta * scale;
            var card = new Rect(screen * 0.5f + dialog.CardRect.anchoredPosition * scale - size * 0.5f, size);
            Assert.GreaterOrEqual(card.xMin, safe.xMin - 0.5f, label + " left");
            Assert.LessOrEqual(card.xMax, safe.xMax + 0.5f, label + " right");
            Assert.GreaterOrEqual(card.yMin, safe.yMin - 0.5f, label + " foot " + card + " " + safe);
            Assert.LessOrEqual(card.yMax, safe.yMax + 0.5f, label + " head " + card + " " + safe);

            var inside = World(dialog.CardRect);
            var rects = new System.Collections.Generic.List<Rect>();
            var names = new System.Collections.Generic.List<string>();
            var written = 0;
            foreach (var text in dialog.GetComponentsInChildren<Text>(false))
            {
                if (text.text.Length == 0)
                    continue;
                written++;
                StringAssert.DoesNotContain("{", text.text, label);
                Assert.LessOrEqual(text.preferredHeight, Mathf.Max(text.rectTransform.rect.height, text.fontSize * 1.3f) + 1.5f, label + " '" + text.text + "' is whole");
                if (text.horizontalOverflow == HorizontalWrapMode.Overflow || text.GetComponentInParent<Button>() != null)
                    Assert.LessOrEqual(text.preferredWidth, text.rectTransform.rect.width + 1f, label + " '" + text.text + "' fits");
                if (text.transform.parent != dialog.CardRect)
                    continue;
                rects.Add(World(text.rectTransform));
                names.Add(text.text);
            }

            Assert.GreaterOrEqual(written, 3, label);
            foreach (var button in dialog.GetComponentsInChildren<Button>(false))
            {
                var rect = World((RectTransform)button.transform);
                var touch = button.GetComponent<UiButtonFace>() != null ? UiButtons.TouchSize(button).y * dialog.transform.lossyScale.y : rect.height;
                Assert.GreaterOrEqual(touch, 44f * UiScale.Factor(screen.y) * 0.99f, label + " " + button.name + " 44 pt");
                rects.Add(rect);
                names.Add(button.name);
            }

            for (var i = 0; i < rects.Count; i++)
            {
                Assert.IsTrue(rects[i].xMin >= inside.xMin - 0.5f && rects[i].xMax <= inside.xMax + 0.5f && rects[i].yMin >= inside.yMin - 0.5f && rects[i].yMax <= inside.yMax + 0.5f,
                    label + " '" + names[i] + "' inside the card");
                for (var j = i + 1; j < rects.Count; j++)
                {
                    var a = rects[i];
                    var b = rects[j];
                    var over = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > 1f && Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) > 1f;
                    Assert.IsFalse(over, label + " '" + names[i] + "' and '" + names[j] + "' overlap");
                }
            }
        }

        void Root(Vector2 screen)
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = new GameObject("DialogRoot", typeof(RectTransform), typeof(Canvas));
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.scaleFactor = MapHudLayout.CanvasScale(screen.x, screen.y);
        }

        static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        sealed class Ways : IAccountAuthenticator
        {
            readonly bool _apple;
            readonly bool _google;
            Action<AccountSignInResult> _done;

            public Ways(bool apple, bool google)
            {
                _apple = apple;
                _google = google;
            }

            public bool IsAvailable(AccountProvider provider) => provider == AccountProvider.Apple ? _apple : _google;
            public bool IsSignedIn => false;
            public AccountLink Link => AccountLink.None;
            public void SignIn(AccountProvider provider, Action<AccountSignInResult> done) => _done = done;
            public void SignInAsGuest(Action<AccountSignInResult> done) => _done = done;
            public void Guest(AccountSignInResult result) => _done(result);

            public void SignOut()
            {
            }
        }
    }
}
