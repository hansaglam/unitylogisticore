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
    /// The company name screen without the engine (owner, 22 Dec, second round): its layout at 844×390 and 1920×1080,
    /// the backend's reasons in the player's language, what the card shows, and that every suggestion is a name the
    /// backend accepts (3–20 letters, digits and spaces).
    /// </summary>
    public sealed class CompanyNamePureTests
    {
        [TestCase(844f, 390f)]
        [TestCase(852f, 393f)]
        [TestCase(1920f, 1080f)]
        [TestCase(2868f, 1320f)]
        public void Layout_EverythingFitsTheCard(float width, float height)
        {
            var layout = CompanyNameLayout.Evaluate(width, height, new Rect(0f, 0f, width, height), UiScale.Factor(height));
            var frame = MapHeadquartersLayout.Evaluate(width, height, new Rect(0f, 0f, width, height), UiScale.Factor(height)).Card;
            var label = width + "x" + height;
            Assert.Greater(layout.Card.width, 0f, label);
            Assert.LessOrEqual(layout.Card.xMax, width + 0.5f, label + " inside the screen");
            Assert.GreaterOrEqual(layout.Card.yMin, frame.yMin - 0.5f, label + " inside the side frame");
            Assert.AreEqual(frame.yMax, layout.Card.yMax, 0.5f, label + " top-aligned with the headquarters card");
            Assert.LessOrEqual(layout.Bottom, layout.Height + 0.01f, label + " the button inside the card");
            Assert.Less(layout.TitleTop, layout.FieldTop);
            Assert.LessOrEqual(layout.FieldTop + CompanyNameLayout.FieldHeight, layout.ChipTop);
            // 2 Jan 2027: the field stands right under the title, above a phone's keyboard; the line about the sign comes last.
            Assert.LessOrEqual(layout.FieldTop, layout.TitleTop + CompanyNameLayout.TitleHeight + CompanyNameLayout.Gap + 0.01f);
            Assert.LessOrEqual(layout.ChipTop + CompanyNameLayout.ChipHeight, layout.BodyTop);
            Assert.LessOrEqual(layout.BodyTop + (layout.ShowsBody ? CompanyNameLayout.BodyHeight : 0f), layout.StatusTop + 0.01f);
            Assert.LessOrEqual(layout.StatusTop + CompanyNameLayout.StatusHeight, layout.ButtonTop);
            Assert.GreaterOrEqual(CompanyNameLayout.ButtonHeight, UiMetrics.MinTouch - 1f, "a touch target");
            Assert.GreaterOrEqual(CompanyNameLayout.FieldHeight, UiMetrics.SecondaryHeight - 0.01f, "the field is tappable");
            // The longest name (20 characters) and the longest button label fit at their sizes (0.62 em a character).
            Assert.LessOrEqual(20 * UiType.Body.Size * 0.62f, layout.Inner - UiMetrics.IconRow - CompanyNameLayout.Pad * 2f, label + " a 20-character name");
            Assert.LessOrEqual("Erneut versuchen".Length * UiType.ButtonPrimary.Size * 0.62f, layout.Inner, label + " the longest label");
        }

        [Test]
        public void Layout_TheCopyUnderTheTitleShowsOnBothReferenceScreens()
        {
            Assert.IsTrue(CompanyNameLayout.Evaluate(844f, 390f, new Rect(0f, 0f, 844f, 390f), UiScale.Factor(390f)).ShowsBody);
            Assert.IsTrue(CompanyNameLayout.Evaluate(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f), UiScale.Factor(1080f)).ShowsBody);
            Assert.IsFalse(CompanyNameLayout.Evaluate(800f, 260f, new Rect(0f, 0f, 800f, 260f), 1f).ShowsBody, "a very short screen drops it first");
        }

        [Test]
        public void Reasons_EveryBackendCodeHasItsLine()
        {
            Assert.AreEqual(OpsContent.SetupNameTooShort, CompanyNamePanel.StatusKey("COMPANY_NAME_TOO_SHORT"));
            Assert.AreEqual(OpsContent.SetupNameTooLong, CompanyNamePanel.StatusKey("COMPANY_NAME_TOO_LONG"));
            Assert.AreEqual(OpsContent.SetupNameInvalidCharacters, CompanyNamePanel.StatusKey("COMPANY_NAME_INVALID_CHARACTERS"));
            Assert.AreEqual(OpsContent.SetupNameBlocked, CompanyNamePanel.StatusKey("COMPANY_NAME_BLOCKED"));
            Assert.AreEqual(OpsContent.ErrorLiveHold, CompanyNamePanel.StatusKey("LIVE_HOLD"));
            Assert.AreEqual("", CompanyNamePanel.StatusKey(""));
            Assert.AreEqual("", CompanyNamePanel.StatusKey("SOMETHING_NEW"), "an unknown code shows no reason (never a raw code)");
            foreach (var code in new[] { "COMPANY_NAME_TOO_SHORT", "COMPANY_NAME_TOO_LONG", "COMPANY_NAME_INVALID_CHARACTERS", "COMPANY_NAME_BLOCKED" })
                Assert.IsTrue(MapCompanySetupPlan.IsNameRejection(code), code + " goes back to the name screen");
        }

        [Test]
        public void Keys_AreInEveryLanguage()
        {
            var keys = new[]
            {
                OpsContent.SetupTitle, OpsContent.SetupBody, OpsContent.SetupHint, OpsContent.SetupSuggestion, OpsContent.SetupSuggestionB,
                OpsContent.SetupSuggestionC, OpsContent.SetupSuggestionD, OpsContent.SetupSuggestionE, OpsContent.SetupSuggestionF, OpsContent.SetupContinue,
                OpsContent.SetupBusy, OpsContent.SetupFailedTitle, OpsContent.SetupFailed, OpsContent.SetupRetry,
                OpsContent.SetupWaitTitle, OpsContent.SetupWaitBody, OpsContent.SetupWaitConnect, OpsContent.SetupWaitFleet,
                OpsContent.SetupWaitFacility, OpsContent.SetupWaitCities,
                OpsContent.SetupNameTooShort, OpsContent.SetupNameTooLong, OpsContent.SetupNameInvalidCharacters, OpsContent.SetupNameBlocked
            };
            foreach (var key in keys)
            {
                CollectionAssert.Contains(OpsContent.Keys, key);
                var line = Line(key);
                Assert.IsNotEmpty(line.English, key);
                Assert.IsNotEmpty(line.Turkish, key);
                Assert.IsNotEmpty(line.German, key);
            }

            Assert.AreEqual("Yıldız Lojistik", Line(OpsContent.SetupSuggestion).Turkish, "the owner's example");
        }

        [Test]
        public void Suggestions_AreNamesTheBackendAccepts()
        {
            foreach (var key in CompanyNamePanel.Suggestions)
                AssertAccepted(Line(key));
        }

        static void AssertAccepted(OpsContent.Line line)
        {
            foreach (var name in new[] { line.English, line.Turkish, line.German })
            {
                Assert.AreEqual(name.Trim(), name, name);
                Assert.GreaterOrEqual(name.Length, 3, name);
                Assert.LessOrEqual(name.Length, 20, name);
                Assert.IsFalse(name.Contains("  "), name);
                foreach (var c in name)
                    Assert.IsTrue(char.IsLetterOrDigit(c) || c == ' ', name + ": '" + c + "'");
            }
        }

        /// <summary>
        /// The Ops table keeps no digits outside "{n}" placeholders (MapFleetPanelTests, MapJobsPanelTests and
        /// MapWarehousePanelTests scan every Ops key). The length reasons get the contract's 3 and 20 as an argument.
        /// </summary>
        [Test]
        public void LengthReasons_TakeTheLimitAsAnArgument_AndTheCopyHasNoDigits()
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var shortLine = Line(OpsContent.SetupNameTooShort);
            var longLine = Line(OpsContent.SetupNameTooLong);
            Assert.AreEqual("Ad en az 3 karakter olmalı.", CompanyNamePanel.ReasonText(OpsContent.SetupNameTooShort, shortLine.Turkish, culture), "the owner's wording");
            Assert.AreEqual("Ad en fazla 20 karakter olabilir.", CompanyNamePanel.ReasonText(OpsContent.SetupNameTooLong, longLine.Turkish, culture));
            Assert.AreEqual("The name needs at least 3 characters.", CompanyNamePanel.ReasonText(OpsContent.SetupNameTooShort, shortLine.English, culture));
            Assert.AreEqual("Der Name darf höchstens 20 Zeichen haben.", CompanyNamePanel.ReasonText(OpsContent.SetupNameTooLong, longLine.German, culture));
            Assert.AreEqual("Bu ad kullanılamaz.", CompanyNamePanel.ReasonText(OpsContent.SetupNameBlocked, Line(OpsContent.SetupNameBlocked).Turkish, culture));

            foreach (var line in OpsContent.Lines)
            {
                if (!line.Key.StartsWith("ops.setup.", StringComparison.Ordinal))
                    continue;
                foreach (var text in new[] { line.English, line.Turkish, line.German })
                {
                    var inPlaceholder = false;
                    foreach (var c in text)
                    {
                        if (c == '{')
                            inPlaceholder = true;
                        else if (c == '}')
                            inPlaceholder = false;
                        else if (!inPlaceholder)
                            Assert.IsFalse(char.IsDigit(c), line.Key + ": " + text);
                    }
                }
            }
        }

        /// <summary>
        /// Owner decision 6: a reason such as "Ad en fazla 20 karakter olabilir." stayed until the corrected name was
        /// sent. It belongs to the name that was sent: any change to the field removes it; the same text brings it back.
        /// </summary>
        [Test]
        public void Reason_ShowsOnlyWhileTheFieldHoldsTheSentName()
        {
            Assert.IsTrue(CompanyNamePanel.ShowsReason("Ab", "Ab"), "the rejected name, unchanged");
            Assert.IsFalse(CompanyNamePanel.ShowsReason("Ab", "Abc"), "one more letter: the reason goes");
            Assert.IsFalse(CompanyNamePanel.ShowsReason("Ab", "A"), "a letter less too");
            Assert.IsFalse(CompanyNamePanel.ShowsReason("Ab", ""), "cleared");
            Assert.IsFalse(CompanyNamePanel.ShowsReason("Ab", "Ab "), "any change counts, even a space");
            Assert.IsTrue(CompanyNamePanel.ShowsReason(null, "Ab"), "nothing sent from this screen: the backend's reason shows");
        }

        [Test]
        public void Mode_FollowsTheSetup()
        {
            Assert.AreEqual(CompanyNamePanel.Mode.Name, CompanyNamePanel.ModeFor(false, CompanySetupStep.NeedName, false));
            Assert.AreEqual(CompanyNamePanel.Mode.Busy, CompanyNamePanel.ModeFor(false, CompanySetupStep.CreateCompany, true));
            Assert.AreEqual(CompanyNamePanel.Mode.Busy, CompanyNamePanel.ModeFor(false, CompanySetupStep.ProvisionFleet, true));
            Assert.AreEqual(CompanyNamePanel.Mode.Failed, CompanyNamePanel.ModeFor(true, CompanySetupStep.InitializeEconomy, false));

            Assert.IsTrue(CompanyNamePanel.ShouldShow(CompanySetupStep.NeedName, true, false));
            Assert.IsTrue(CompanyNamePanel.ShouldShow(CompanySetupStep.ProvisionFacility, false, true), "working after Continue");
            Assert.IsFalse(CompanyNamePanel.ShouldShow(CompanySetupStep.Done, false, true), "done: the headquarters comes next");
            Assert.IsFalse(CompanyNamePanel.ShouldShow(CompanySetupStep.Idle, false, true), "signed out");
            Assert.IsFalse(CompanyNamePanel.ShouldShow(CompanySetupStep.ReadFleet, false, false), "an existing company: never shown");
        }

        static OpsContent.Line Line(string key)
        {
            foreach (var line in OpsContent.Lines)
            {
                if (line.Key == key)
                    return line;
            }

            Assert.Fail("no line " + key);
            return default;
        }
    }

    /// <summary>The company name screen in the engine, driven by the real first setup over fake backend calls.</summary>
    public sealed class CompanyNamePanelTests
    {
        static readonly ClientBackendStatus Ready = new ClientBackendStatus(
            ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, "");

        GameObject _root;
        MapCommandShell _shell;
        CompanyNamePanel _panel;
        readonly List<string> _names = new List<string>();
        readonly Queue<Action<ClientCommandOutcome>> _commands = new Queue<Action<ClientCommandOutcome>>();

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.English);
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();

            MapCompanySetup.ResetForTests();
            _names.Clear();
            _commands.Clear();
            MapCompanySetup.Read = (callable, done) =>
            {
                Assert.AreEqual("getMyStart", callable);
                object result = new Dictionary<string, object>
                {
                    { "identity", new Dictionary<string, object> { { "playerId", "uid-1" }, { "schemaVersion", 1L }, { "identityStatus", "active" } } },
                    { "company", new Dictionary<string, object> { { "hasCompany", false } } }, { "fleet", null }, { "facility", null }
                };
                done(new ClientSetupReadOutcome(ClientCallableFault.None, new ClientEnvelope(1, "2026-12-22T10:00:00.000Z", result)));
            };
            MapCompanySetup.Command = (callable, key, name, done) =>
            {
                _names.Add(callable + ":" + name);
                _commands.Enqueue(done);
            };
            MapCompanySetup.HandleAuth("uid-1", Ready);
            Assert.AreEqual(CompanySetupStep.NeedName, MapCompanySetup.Step);

            _root = new GameObject("NameRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            _shell = _root.GetComponent<MapCommandShell>();
            _shell.Apply(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            _panel = CompanyNamePanel.Open(_shell.transform);
            _panel.Fit(844f, 390f, new Rect(0f, 0f, 844f, 390f));
            _panel.PaintForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            MapCompanySetup.ResetForTests();
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        static ClientCommandOutcome Ok(object result = null)
        {
            return new ClientCommandOutcome(ClientCallableFault.None,
                new ClientEnvelope(1, "2026-12-22T10:00:00.000Z", result ?? new Dictionary<string, object>()), "", 1);
        }

        [Test]
        public void Opens_Empty_AndASuggestionIsOneTapAway()
        {
            Assert.IsTrue(_panel.IsOpen);
            Assert.IsTrue(CompanyNamePanel.AnyOpen);
            Assert.AreEqual(CompanyNamePanel.Mode.Name, _panel.Current);
            Assert.AreEqual("Name your company", _panel.TitleText);
            Assert.AreEqual("", _panel.Field.text, "the player's own decision (2 Jan 2027)");
            Assert.AreEqual("Continue", _panel.ContinueText);
            Assert.IsFalse(_panel.ContinueButton.interactable, "nothing typed yet");
            Assert.AreEqual("Star Logistics", _panel.Chip(0).GetComponent<UiButtonFace>().Label.text, "the owner's example first");
            _panel.Chip(0).onClick.Invoke();
            Assert.AreEqual("Star Logistics", _panel.Field.text);
            Assert.AreEqual(0, _names.Count, "a suggestion sends nothing");
            Assert.IsTrue(_panel.ContinueButton.interactable);
            Assert.AreEqual("", _panel.StatusText);
            Assert.IsNull(_root.transform.Find(CompanyNamePanel.ObjectName).Find("Close"), "no way out but a name");

            _panel.ContinueButton.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "createCompany:Star Logistics" }, _names, "one tap, one createCompany");
            Assert.AreEqual(CompanyNamePanel.Mode.Busy, _panel.Current);
            Assert.IsFalse(_panel.ContinueButton.interactable, "no second tap while it works");
            Assert.IsFalse(_panel.Field.interactable);
            Assert.AreEqual("Setting up your company…", _panel.StatusText);
            Assert.AreEqual(UiButtonState.Loading, _panel.ContinueButton.GetComponent<UiButtonFace>().State, "it shows that it is working");
            _panel.ContinueButton.onClick.Invoke();
            Assert.AreEqual(1, _names.Count);
        }

        /// <summary>2 Jan 2027: three names stand under the field, whole and apart in every language, and only fill it.</summary>
        [TestCase(844f, 390f, 0f)]
        [TestCase(852f, 393f, 59f)]
        [TestCase(1920f, 1080f, 0f)]
        public void Suggestions_StandUnderTheField_WholeAndApart(float width, float height, float notch)
        {
            foreach (var code in new[] { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German })
            {
                Assert.IsTrue(LocaleService.TrySelect(code));
                LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
                _shell.Apply(width, height, new Rect(notch, 0f, width - notch * 2f, height));
                _panel.Fit(width, height, new Rect(notch, 0f, width - notch * 2f, height));
                _panel.PaintForTests();
                var card = ScreenRect((RectTransform)_panel.Field.transform.parent);
                var field = ScreenRect((RectTransform)_panel.Field.transform);
                var before = new HashSet<string>();
                var right = card.xMin;
                for (var i = 0; i < CompanyNamePanel.ChipCount; i++)
                {
                    var chip = _panel.Chip(i);
                    var label = chip.GetComponent<UiButtonFace>().Label;
                    var rect = ScreenRect((RectTransform)chip.transform);
                    var what = code + " " + width + " '" + label.text + "'";
                    Assert.IsTrue(before.Add(label.text), what + " is another name");
                    Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width + 0.5f, what + " whole");
                    Assert.Greater(rect.xMin, right - 0.5f, what + " beside the last one");
                    Assert.LessOrEqual(rect.xMax, card.xMax + 0.5f, what + " in the card");
                    Assert.LessOrEqual(rect.yMax, field.yMin + 0.5f, what + " under the field");
                    Assert.GreaterOrEqual(UiButtons.TouchSize(chip).y * chip.transform.lossyScale.y, 44f * UiScale.Factor(height) * 0.99f, what + " touch");
                    right = rect.xMax;
                    chip.onClick.Invoke();
                    Assert.AreEqual(label.text, _panel.Field.text);
                }
            }

            Assert.AreEqual(0, _names.Count, "nothing sent");
        }

        [Test]
        public void TheTypedName_IsTrimmedOnly()
        {
            _panel.Field.text = "  ab@c  ";
            _panel.ContinueButton.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "createCompany:ab@c" }, _names, "the backend validates; the client only trims");
        }

        [TestCase("COMPANY_NAME_TOO_SHORT", "The name needs at least 3 characters.")]
        [TestCase("COMPANY_NAME_TOO_LONG", "The name can have at most 20 characters.")]
        [TestCase("COMPANY_NAME_INVALID_CHARACTERS", "Letters, digits and spaces only.")]
        [TestCase("COMPANY_NAME_BLOCKED", "This name can't be used.")]
        public void Rejection_ShowsTheBackendsReason_AndKeepsTheName(string code, string line)
        {
            _panel.Field.text = "Ab";
            _panel.ContinueButton.onClick.Invoke();
            _commands.Dequeue()(new ClientCommandOutcome(ClientCallableErrors.FromDetailsCode(code), default, code, 1));
            _panel.PaintForTests();
            Assert.AreEqual(CompanyNamePanel.Mode.Name, _panel.Current);
            Assert.AreEqual(line, _panel.StatusText);
            Assert.AreEqual("Ab", _panel.Field.text, "the player's text stays to correct");
            Assert.IsTrue(_panel.ContinueButton.interactable);
            _panel.Field.text = "Abc Lojistik";
            _panel.ContinueButton.onClick.Invoke();
            Assert.AreEqual("createCompany:Abc Lojistik", _names[1]);
        }

        /// <summary>Owner decision 6: the reason goes as soon as the field changes, before Continue.</summary>
        [TestCase("COMPANY_NAME_TOO_LONG")]
        [TestCase("COMPANY_NAME_BLOCKED")]
        public void Rejection_TheReasonGoesWhenTheFieldChanges(string code)
        {
            _panel.Field.text = "Ab";
            _panel.ContinueButton.onClick.Invoke();
            _commands.Dequeue()(new ClientCommandOutcome(ClientCallableErrors.FromDetailsCode(code), default, code, 1));
            _panel.PaintForTests();
            Assert.IsNotEmpty(_panel.StatusText, "the reason first");

            _panel.Field.text = "Abc";
            _panel.PaintForTests();
            Assert.AreEqual(string.Empty, _panel.StatusText, "the field changed: no reason left");
            Assert.AreEqual(1, _names.Count, "nothing sent by the edit");

            _panel.Field.text = "Ab";
            _panel.PaintForTests();
            Assert.IsNotEmpty(_panel.StatusText, "the same rejected name again: its reason again");
        }

        [Test]
        public void Failure_OffersTryAgain_AndTheScreenGoesWhenSetupIsDone()
        {
            _panel.Field.text = "Star Logistics";
            _panel.ContinueButton.onClick.Invoke();
            _commands.Dequeue()(Ok(new Dictionary<string, object> { { "name", "Star Logistics" } }));
            Assert.AreEqual("initializeCompanyEconomy:", _names[1]);
            _commands.Dequeue()(new ClientCommandOutcome(ClientCallableFault.Timeout, default, "", 1));
            _panel.PaintForTests();
            Assert.AreEqual(CompanyNamePanel.Mode.Failed, _panel.Current);
            Assert.AreEqual("Setup didn't finish. Check your connection and try again.", _panel.StatusText);
            Assert.AreEqual("Try again", _panel.ContinueText);
            Assert.IsFalse(_panel.Field.gameObject.activeSelf, "the name is taken; nothing to type");

            // Try again reads the company again (now it exists, the economy not yet) and re-sends initialize.
            MapCompanySetup.Read = (callable, done) => done(new ClientSetupReadOutcome(ClientCallableFault.None,
                new ClientEnvelope(1, "2026-12-22T10:00:00.000Z", new Dictionary<string, object>
                {
                    { "hasCompany", true }, { "companyId", "co_1" }, { "name", "Star Logistics" },
                    { "bootstrapStatus", "foundation_pending_economy" }, { "economyReady", false },
                    { "starterFleetReady", false }, { "facilityReady", false }
                })));
            _panel.ContinueButton.onClick.Invoke();
            Assert.AreEqual("initializeCompanyEconomy:", _names[2]);
            _commands.Dequeue()(Ok());
            Assert.AreEqual("provisionCompanyStarterFleet:", _names[3], "after Try again the fleet is read, then provisioned");
            _commands.Dequeue()(Ok());
            Assert.AreEqual("provisionCompanyStarterFacility:", _names[4]);
            _commands.Dequeue()(Ok());
            Assert.IsTrue(MapCompanySetup.Done);
            Assert.IsFalse(CompanyNamePanel.ShouldShow(MapCompanySetup.Step, MapCompanySetup.NeedsPlayer, true));
        }

        [Test]
        public void LiveHold_HasItsOwnLine()
        {
            _panel.Field.text = "Star Logistics";
            _panel.ContinueButton.onClick.Invoke();
            _commands.Dequeue()(new ClientCommandOutcome(ClientCallableFault.ConnectionHold, default, "LIVE_HOLD", 1));
            _panel.PaintForTests();
            Assert.AreEqual(CompanyNamePanel.Mode.Failed, _panel.Current);
            Assert.AreEqual(FacilityHud.Lookup(OpsContent.Table, OpsContent.ErrorLiveHold), _panel.StatusText);
        }

        [TestCase(LocaleCodes.Turkish, "Şirketine bir ad ver", "Yıldız Lojistik", "Devam")]
        [TestCase(LocaleCodes.German, "Gib deinem Unternehmen einen Namen", "Stern Logistik", "Weiter")]
        public void Copy_AndSuggestion_FollowTheLanguage(string code, string title, string suggestion, string continueText)
        {
            Assert.IsTrue(LocaleService.TrySelect(code));
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
            _panel.PaintForTests();
            Assert.AreEqual(title, _panel.TitleText);
            Assert.AreEqual(suggestion, _panel.Chip(0).GetComponent<UiButtonFace>().Label.text, "the suggestions follow the language");
            Assert.AreEqual("", _panel.Field.text);
            Assert.AreEqual(continueText, _panel.ContinueText);

            _panel.Field.text = "Kendi Adım";
            Assert.IsTrue(LocaleService.TrySelect(LocaleCodes.English));
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
            _panel.PaintForTests();
            Assert.AreEqual("Kendi Adım", _panel.Field.text, "a typed name is never replaced");
        }

        /// <summary>
        /// iOS run of d80225b: a tap on the field showed no on-screen keyboard. The simulator log shows the app took
        /// keyboard focus on the tap (KeyboardArbiter "focusApplication stealKB:Y", 03:08:26) and a hardware keyboard
        /// attached (GCKeyboard "Generic Keyboard", 03:08:28): Simulator's "Connect Hardware Keyboard" hides the
        /// software keyboard. This pins the field's side: it takes focus and asks for the default keyboard, and nothing
        /// drawn after it covers it.
        /// </summary>
        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        public void Field_TakesTapsAndAsksForTheKeyboard(float width, float height)
        {
            _shell.Apply(width, height, new Rect(0f, 0f, width, height));
            _panel.Fit(width, height, new Rect(0f, 0f, width, height));
            _panel.PaintForTests();
            var field = _panel.Field;
            Assert.IsTrue(field.gameObject.activeInHierarchy);
            Assert.IsTrue(field.interactable, "the name mode takes typing");
            Assert.IsFalse(field.readOnly);
            // The stored setting, which is what iOS/Android read: uGUI's shouldHideMobileInput getter returns true on
            // every other platform (the editor included) whatever is stored, so the property cannot be asserted here.
            // It never blocks the keyboard: ActivateInputFieldInternal opens TouchScreenKeyboard either way and only
            // passes it on as TouchScreenKeyboard.hideInput (the text row above the keyboard).
            var stored = new UnityEditor.SerializedObject(field).FindProperty("m_HideMobileInput");
            Assert.IsNotNull(stored, "uGUI's stored hide-mobile-input setting");
            Assert.IsFalse(stored.boolValue, "on iOS/Android the keyboard shows its own text row");
            Assert.AreEqual(TouchScreenKeyboardType.Default, field.keyboardType);
            Assert.AreEqual(InputField.LineType.SingleLine, field.lineType);
            Assert.IsNotNull(field.targetGraphic);
            Assert.IsTrue(field.targetGraphic.raycastTarget, "a tap lands on the field");
            Assert.AreEqual(CompanyNamePanel.FieldCharacterLimit, field.characterLimit);

            // No raycast target drawn after the field (outside it) overlaps it.
            var fieldRect = ScreenRect((RectTransform)field.transform);
            var after = false;
            foreach (var graphic in _panel.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic == field.targetGraphic)
                {
                    after = true;
                    continue;
                }

                if (!after || !graphic.raycastTarget || !graphic.gameObject.activeInHierarchy || graphic.transform.IsChildOf(field.transform))
                    continue;
                Assert.IsFalse(ScreenRect(graphic.rectTransform).Overlaps(fieldRect), graphic.name + " covers the field");
            }
        }

        static Rect ScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [Test]
        public void Title_StaysInTheCard_OnANotchedPhone_InThreeLanguages()
        {
            foreach (var locale in new[] { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German })
            {
                Assert.IsTrue(LocaleService.TrySelect(locale));
                foreach (var safe in new[] { new Rect(59f, 21f, 734f, 372f), new Rect(0f, 0f, 852f, 393f) })
                {
                    _panel.Fit(852f, 393f, safe);
                    _panel.SetOpen(true);
                    _panel.Fit(852f, 393f, safe);
                    var title = _panel.TitleLabel;
                    Assert.Greater(title.rectTransform.rect.width, 0f);
                    Assert.LessOrEqual(title.preferredWidth, title.rectTransform.rect.width + 0.5f, locale + " " + title.text);
                }
            }
        }

        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        public void Card_EverythingSitsInsideAndTheButtonIsATouchTarget(float width, float height)
        {
            _shell.Apply(width, height, new Rect(0f, 0f, width, height));
            _panel.Fit(width, height, new Rect(0f, 0f, width, height));
            var card = _panel.CardRect.rect;
            var button = (RectTransform)_panel.ContinueButton.transform;
            var field = (RectTransform)_panel.Field.transform;
            Assert.LessOrEqual(-button.offsetMin.y, card.height + 0.5f, "the button inside the card");
            Assert.LessOrEqual(-field.offsetMin.y, -button.offsetMax.y + 0.5f, "the field above the button");
            var scale = _panel.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
            Assert.GreaterOrEqual(button.rect.height * scale, UiMetrics.MinTouch - 1f, "a touch target");
            Assert.IsNotEmpty(_panel.BodyText, "the line under the title fits");
        }
    }
}
