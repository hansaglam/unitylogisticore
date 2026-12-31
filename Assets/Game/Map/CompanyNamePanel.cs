using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The company name card's layout in design points (owner, 22 Dec, second round): Fleet's glass side card over the
    /// map's right side, the same frame as the headquarters screen (<see cref="MapHeadquartersLayout"/>), only as tall
    /// as its content. On a short screen the line under the title gives way first.
    /// </summary>
    public readonly struct CompanyNameLayout
    {
        public const float Pad = MapHeadquartersLayout.Pad;
        public const float Gap = MapHeadquartersLayout.Gap;
        public const float TitleHeight = MapHeadquartersLayout.TitleHeight;
        public const float BodyHeight = MapHeadquartersLayout.BodyHeight;
        public const float FieldHeight = UiMetrics.SecondaryHeight;

        /// <summary>Two lines of the status (a localized reason or the busy line).</summary>
        public const float StatusHeight = 32f;

        public const float ButtonHeight = MapHeadquartersLayout.ButtonHeight;

        CompanyNameLayout(Rect card, float pointPixels, bool body)
        {
            Card = card;
            PointPixels = pointPixels;
            ShowsBody = body;
        }

        /// <summary>The card in screen pixels (y up).</summary>
        public Rect Card { get; }

        public float PointPixels { get; }
        public float Width => Card.width / PointPixels;
        public float Height => Card.height / PointPixels;
        public bool ShowsBody { get; }

        public float TitleTop => Pad;
        public float BodyTop => TitleTop + TitleHeight;
        public float FieldTop => ShowsBody ? BodyTop + BodyHeight + Gap : BodyTop + Gap;
        public float StatusTop => FieldTop + FieldHeight + Gap;
        public float ButtonTop => StatusTop + StatusHeight + Gap;
        public float Bottom => ButtonTop + ButtonHeight + Pad;
        public float Inner => Width - Pad * 2f;

        /// <summary>The whole card's height with the line under the title.</summary>
        public static float FullHeight => Pad + TitleHeight + BodyHeight + Gap + FieldHeight + Gap + StatusHeight + Gap + ButtonHeight + Pad;

        public static CompanyNameLayout Evaluate(float screenWidth, float screenHeight, Rect safeArea, float pointPixels)
        {
            var point = pointPixels > 0.0001f ? pointPixels : 1f;
            var frame = MapHeadquartersLayout.Evaluate(screenWidth, screenHeight, safeArea, point).Card;
            var body = frame.height / point >= FullHeight;
            var height = Mathf.Min(frame.height, (body ? FullHeight : FullHeight - BodyHeight) * point);
            var card = new Rect(frame.x, frame.yMax - height, frame.width, height);
            return new CompanyNameLayout(card, point, body);
        }
    }

    /// <summary>
    /// The company name screen (owner, 22 Dec, second round): first setup's one question, before the headquarters.
    /// The field holds a localized suggestion ("Yıldız Lojistik"), so one tap on Continue goes on. The client only
    /// trims the name: the backend validates it (3–20 letters, digits and spaces; a blocked-word list) and a rejection
    /// comes back here with its reason in the player's language. While setup runs (createCompany, the economy, the
    /// starter fleet and facility, <see cref="MapCompanySetup"/>) the card shows that it is working; a failed step
    /// offers "Try again". The name cannot be changed in v2.0. There is no close button: the screen comes back on the
    /// map until the company exists.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CompanyNamePanel : MonoBehaviour
    {
        public const string ObjectName = "CompanyNamePanel";
        public const string CardName = "CompanyNameCard";
        public const string FieldName = "CompanyNameField";
        public const string ContinueName = "CompanyNameContinue";

        /// <summary>
        /// The field's typing bound: well above the backend's 20 code points (so its own reason shows) and far below
        /// its 512-byte request bound. Not a rule: the backend decides what a valid name is.
        /// </summary>
        public const int FieldCharacterLimit = 64;

        /// <summary>
        /// COMPANY_CONTRACT's fixed name length (3–20 code points, feature/sirket-adi), shown in the too-short and
        /// too-long reasons. Display only: the backend does not send the limits, the copy keeps no digits (the Ops
        /// table's rule) and the backend alone decides whether a name is valid.
        /// </summary>
        public const int ContractMinLength = 3;
        public const int ContractMaxLength = 20;

        public enum Mode
        {
            Name = 0,
            Busy = 1,
            Failed = 2
        }

        static CompanyNamePanel _open;

        /// <summary>True while the name screen is open.</summary>
        public static bool AnyOpen => _open != null && _open.isActiveAndEnabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _open = null;
        }

        bool _built;
        bool _edited;

        /// <summary>Names to begin with; the owner's example is the first.</summary>
        internal static readonly string[] Suggestions =
        {
            OpsContent.SetupSuggestion, OpsContent.SetupSuggestionB, OpsContent.SetupSuggestionC,
            OpsContent.SetupSuggestionD, OpsContent.SetupSuggestionE, OpsContent.SetupSuggestionF
        };

        public const string AnotherName = "AnotherCompanyName";
        int _suggestion;
        Button _another;
        RectTransform _anotherIcon;
        internal Button AnotherButton => _another;

        /// <summary>The next suggestion in the field; it follows the language again until the player types.</summary>
        void SuggestAnother()
        {
            if (_mode != Mode.Name)
                return;
            _suggestion = (_suggestion + 1) % Suggestions.Length;
            _edited = false;
            _filling = true;
            _field.SetTextWithoutNotify(Lookup(Suggestions[_suggestion]));
            _filling = false;
            Paint();
        }


        /// <summary>The field's text when Continue sent it (null before): the backend's reason is about this name.</summary>
        string _sent;
        bool _filling;
        bool _submitted;
        string _painted;
        int _setupVersion = -1;
        Vector2Int _fittedScreen;
        Rect _fittedSafe;
        CompanyNameLayout _layout;
        float _unit = 1f;
        Mode _mode;

        RectTransform _card;
        Text _title;
        Text _body;
        InputField _field;
        Text _fieldText;
        Text _fieldHint;
        Text _status;
        Button _continue;
        Text _continueLabel;

        public bool IsOpen => gameObject.activeSelf;
        public Mode Current => _mode;
        public InputField Field => _field;
        public Button ContinueButton => _continue;
        public string TitleText => _title != null ? _title.text : string.Empty;
        public string BodyText => _body != null && _body.gameObject.activeSelf ? _body.text : string.Empty;
        public string StatusText => _status != null ? _status.text : string.Empty;
        public string ContinueText => _continueLabel != null ? _continueLabel.text : string.Empty;
        internal RectTransform CardRect => _card;
        internal Text TitleLabel => _title;
        internal CompanyNameLayout Layout => _layout;

        /// <summary>Opens the screen on the root canvas above <paramref name="anchor"/>.</summary>
        public static CompanyNamePanel Open(Transform anchor)
        {
            var panel = AccountOverlay.FindOrCreate<CompanyNamePanel>(anchor, ObjectName);
            if (panel != null)
                panel.SetOpen(true);
            return panel;
        }

        public void SetOpen(bool open)
        {
            BuildIfNeeded();
            if (open)
            {
                transform.SetAsLastSibling();
                _open = this;
                _submitted = false;
                Fit(Screen.width, Screen.height, Screen.safeArea);
                Paint();
            }
            else if (_open == this)
            {
                _open = null;
            }

            if (gameObject.activeSelf != open)
                gameObject.SetActive(open);
        }

        void OnDestroy()
        {
            if (_open == this)
                _open = null;
        }

        /// <summary>
        /// Pure: the screen stays while setup needs the player, and after a Continue until setup is done (it shows
        /// that it is working, so nothing else opens over a company being made).
        /// </summary>
        internal static bool ShouldShow(CompanySetupStep step, bool needsPlayer, bool submitted)
        {
            return needsPlayer || (submitted && step != CompanySetupStep.Done && step != CompanySetupStep.Idle);
        }

        /// <summary>Pure: the localized line for a backend code ("" for none). A LIVE_HOLD has its own line.</summary>
        internal static string StatusKey(string code)
        {
            switch (code)
            {
                case "COMPANY_NAME_TOO_SHORT": return OpsContent.SetupNameTooShort;
                case "COMPANY_NAME_TOO_LONG": return OpsContent.SetupNameTooLong;
                case "COMPANY_NAME_INVALID_CHARACTERS": return OpsContent.SetupNameInvalidCharacters;
                case "COMPANY_NAME_BLOCKED": return OpsContent.SetupNameBlocked;
                case "LIVE_HOLD": return OpsContent.ErrorLiveHold;
                default: return string.Empty;
            }
        }

        /// <summary>
        /// Pure (owner decision 6): the backend's reason belongs to the name that was sent (<paramref name="sent"/>,
        /// null when this screen sent none); it shows while the field still holds that name.
        /// </summary>
        internal static bool ShowsReason(string sent, string current)
        {
            return sent == null || sent == current;
        }

        /// <summary>Pure: a reason's line from its template; the two length reasons get the contract's limit.</summary>
        internal static string ReasonText(string key, string template, System.Globalization.CultureInfo culture)
        {
            // Pure (no OverlayWidgets: its colours need the engine); the same "{0}" fill as OverlayWidgets.Format.
            if (string.IsNullOrEmpty(template))
                return string.Empty;
            if (key == OpsContent.SetupNameTooShort)
                return template.Replace("{0}", ContractMinLength.ToString("N0", culture));
            if (key == OpsContent.SetupNameTooLong)
                return template.Replace("{0}", ContractMaxLength.ToString("N0", culture));
            return template;
        }

        /// <summary>Pure: what the card shows for the setup's state.</summary>
        internal static Mode ModeFor(bool failed, CompanySetupStep step, bool inFlight)
        {
            if (failed)
                return Mode.Failed;
            return step == CompanySetupStep.NeedName && !inFlight ? Mode.Name : Mode.Busy;
        }

        /// <summary>Continue (the trimmed field goes to createCompany) or, after a failure, Try again.</summary>
        void Continue()
        {
            if (_mode == Mode.Failed)
            {
                if (MapCompanySetup.Retry())
                    _submitted = true;
            }
            else if (_mode == Mode.Name)
            {
                var text = _field.text;
                if (MapCompanySetup.SubmitName(text))
                {
                    _submitted = true;
                    _sent = text;
                }
            }

            Paint();
        }

        void OnEdit(string value)
        {
            if (_filling)
                return;
            _edited = true;
            // Owner decision 6: a reason about the sent name goes as soon as the field changes (a typed letter, not
            // a frame: the status line repaints here).
            if (_built && _mode == Mode.Name && StatusKey(MapCompanySetup.ErrorCode).Length > 0)
                Paint();
        }

        void LateUpdate()
        {
            if (!_built)
                return;
            if (!ShouldShow(MapCompanySetup.Step, MapCompanySetup.NeedsPlayer, _submitted))
            {
                SetOpen(false);
                return;
            }

            if (_fittedScreen.x != Screen.width || _fittedScreen.y != Screen.height || _fittedSafe != Screen.safeArea)
                Fit(Screen.width, Screen.height, Screen.safeArea);
            if (_painted != LocaleService.CurrentCode || _setupVersion != MapCompanySetup.Version || (!_edited && _field.text.Length == 0))
                Paint();
        }

        static string Lookup(string key) => FacilityHud.Lookup(OpsContent.Table, key);

        /// <summary>What LateUpdate does when the setup or the language changes; edit mode tests call it.</summary>
        internal void PaintForTests() => Paint();

        void Paint()
        {
            if (!_built)
                return;
            var languageChanged = _painted != LocaleService.CurrentCode;
            _painted = LocaleService.LoadedCode(OpsContent.Table);
            _setupVersion = MapCompanySetup.Version;
            _mode = ModeFor(MapCompanySetup.Failed, MapCompanySetup.Step, MapCompanySetup.InFlight);
            var failed = _mode == Mode.Failed;

            // The suggestion follows the language until the player types; one tap on Continue takes it.
            if (!_edited && (languageChanged || _field.text.Length == 0))
            {
                _filling = true;
                _field.SetTextWithoutNotify(Lookup(Suggestions[_suggestion]));
                _filling = false;
            }

            _title.text = Lookup(failed ? OpsContent.SetupFailedTitle : OpsContent.SetupTitle);
            FitTitle();
            _body.text = failed ? string.Empty : Lookup(OpsContent.SetupBody);
            SetActive(_body.gameObject, _layout.ShowsBody && !failed);
            _fieldHint.text = Lookup(OpsContent.SetupHint);
            SetActive(_field.gameObject, !failed);
            _another.interactable = _mode == Mode.Name;
            _field.interactable = _mode == Mode.Name;

            var code = MapCompanySetup.ErrorCode;
            var reason = StatusKey(code);
            if (failed)
            {
                _status.text = Lookup(code == "LIVE_HOLD" ? OpsContent.ErrorLiveHold : OpsContent.SetupFailed);
                _status.color = MapHudPalette.Warn;
            }
            else if (_mode == Mode.Busy)
            {
                _status.text = Lookup(SetupWaitCard.StepKey(MapCompanySetup.Step));
                _status.color = MapHudPalette.InkMuted;
            }
            else
            {
                _status.text = reason.Length > 0 && ShowsReason(_sent, _field.text)
                    ? ReasonText(reason, Lookup(reason), LocaleService.CurrentCulture)
                    : string.Empty;
                _status.color = MapHudPalette.Warn;
            }

            // Setup is four commands long: the button turns its mark until the last answer, so the card never looks stuck.
            var face = _continue.GetComponent<UiButtonFace>();
            face.Enable();
            _continueLabel.text = Lookup(failed ? OpsContent.SetupRetry : OpsContent.SetupContinue);
            if (_mode == Mode.Busy)
                face.Load(null);
        }

        /// <summary>The German title is wider than the card of a notched phone: it gets smaller by as much as it needs.</summary>
        void FitTitle() => MapHeadquartersPanel.FitWidth(_title, UiType.PanelTitle.FontSize(_unit), _unit);

        /// <summary>Lays the card out for the screen (the game calls it on open and when the screen changes; tests call it).</summary>
        public void Fit(float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            _fittedScreen = new Vector2Int(Mathf.RoundToInt(screenWidth), Mathf.RoundToInt(screenHeight));
            _fittedSafe = safeArea;
            var canvas = GetComponentInParent<Canvas>();
            var scale = canvas != null && canvas.rootCanvas.scaleFactor > 0.0001f ? canvas.rootCanvas.scaleFactor : 1f;
            var point = Application.isPlaying ? UiScale.Screen(screenHeight) : UiScale.Factor(screenHeight);
            _layout = CompanyNameLayout.Evaluate(screenWidth, screenHeight, safeArea, point);
            _unit = point / scale;
            var u = _unit;

            var card = _layout.Card;
            _card.anchorMin = new Vector2(0.5f, 0.5f);
            _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.pivot = new Vector2(0.5f, 0.5f);
            _card.sizeDelta = card.size / scale;
            _card.anchoredPosition = (card.center - new Vector2(screenWidth, screenHeight) * 0.5f) / scale;
            UiGlass.Refit(_card, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, u);

            var pad = CompanyNameLayout.Pad;
            Top(_title.rectTransform, pad, _layout.TitleTop, CompanyNameLayout.TitleHeight);
            FitTitle();
            Top(_body.rectTransform, pad, _layout.BodyTop, CompanyNameLayout.BodyHeight);
            _body.fontSize = UiType.Label.FontSize(u);
            Top((RectTransform)_field.transform, pad, _layout.FieldTop, CompanyNameLayout.FieldHeight);
            _fieldText.fontSize = UiType.Body.FontSize(u);
            _fieldHint.fontSize = UiType.Body.FontSize(u);
            var icon = (RectTransform)_field.transform.Find("Icon");
            if (icon != null)
            {
                icon.sizeDelta = new Vector2(UiMetrics.IconRow * u, UiMetrics.IconRow * u);
                icon.anchoredPosition = new Vector2(pad * u, 0f);
            }

            // Another name stands at the field's right end, in a square as high as the field.
            var room = CompanyNameLayout.FieldHeight;
            Inset(_fieldText.rectTransform, (pad * 2f + UiMetrics.IconRow) * u, room * u);
            Inset(_fieldHint.rectTransform, (pad * 2f + UiMetrics.IconRow) * u, room * u);
            var another = (RectTransform)_another.transform;
            another.anchorMin = another.anchorMax = another.pivot = new Vector2(1f, 0.5f);
            another.sizeDelta = new Vector2(Mathf.Max(room, UiMetrics.MinTouch) * u, Mathf.Max(room, UiMetrics.MinTouch) * u);
            another.anchoredPosition = Vector2.zero;
            _anotherIcon.sizeDelta = new Vector2(UiMetrics.IconNav * u, UiMetrics.IconNav * u);
            Top(_status.rectTransform, pad, _layout.StatusTop, CompanyNameLayout.StatusHeight);
            _status.fontSize = UiType.Label.FontSize(u);
            // The button's face is drawn at the unit it is built with: build it at this layout's unit.
            _continue = UiButtons.AtUnit(_continue, u);
            _continueLabel = _continue.GetComponent<UiButtonFace>().Label;
            Top((RectTransform)_continue.transform, pad, _layout.ButtonTop, CompanyNameLayout.ButtonHeight);
            UiButtons.FillHeight(_continue);
            SetActive(_body.gameObject, _layout.ShowsBody && _mode != Mode.Failed);
        }

        void Top(RectTransform rect, float pad, float top, float height)
        {
            var u = _unit;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(pad * u, -(top + height) * u);
            rect.offsetMax = new Vector2(-pad * u, -top * u);
        }

        static void Inset(RectTransform rect, float left, float right)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, 0f);
            rect.offsetMax = new Vector2(-right, 0f);
        }

        static void SetActive(GameObject item, bool active)
        {
            if (item.activeSelf != active)
                item.SetActive(active);
        }

        void BuildIfNeeded()
        {
            if (_built)
                return;
            _built = true;
            var root = (RectTransform)transform;
            OverlayWidgets.Stretch(root);
            // The map stays in view, dimmed a little; only the card takes touches.
            var backdrop = GetComponent<Image>();
            if (backdrop != null)
            {
                backdrop.color = OverlayWidgets.Clear;
                backdrop.raycastTarget = true;
            }

            const float u = 1f;
            _card = UiGlass.Panel(root, CardName, u, out var fill);
            MapPanelCover.Mark(_card);
            fill.raycastTarget = true;
            fill.color = OverlayWidgets.OpaqueCard;
            _title = UiGlass.Label(_card, "Title", UiType.PanelTitle, u);
            _body = UiGlass.Label(_card, "Body", UiType.Label, u);
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.verticalOverflow = VerticalWrapMode.Truncate;
            _body.alignment = TextAnchor.UpperLeft;

            var face = UiGlass.Card(_card, FieldName, u, out var faceFill);
            faceFill.raycastTarget = true;
            _fieldText = UiGlass.Label(face, "Text", UiType.Body, u);
            _fieldText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _fieldHint = UiGlass.Label(face, "Hint", UiType.Body, u);
            _fieldHint.color = MapHudPalette.InkMuted;
            var icon = UiGlass.Icon(face, "Icon", UiIcons.Company, UiMetrics.IconRow, MapHudPalette.InkMuted, u);
            var iconRect = (RectTransform)icon.transform;
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(8f, 0f);
            Inset(_fieldText.rectTransform, 34f, 8f);
            Inset(_fieldHint.rectTransform, 34f, 8f);
            _field = face.gameObject.AddComponent<InputField>();
            _field.targetGraphic = faceFill;
            _field.textComponent = _fieldText;
            _field.placeholder = _fieldHint;
            _field.lineType = InputField.LineType.SingleLine;
            _field.characterLimit = FieldCharacterLimit;
            _field.contentType = InputField.ContentType.Standard;
            _field.keyboardType = TouchScreenKeyboardType.Default;
            _field.onValueChanged.AddListener(OnEdit);

            var hit = OverlayWidgets.Image(face, AnotherName, OverlayWidgets.Clear, false, true);
            _another = hit.gameObject.AddComponent<Button>();
            _another.transition = Selectable.Transition.None;
            _another.targetGraphic = hit;
            _another.onClick.AddListener(SuggestAnother);
            UiPressFeel.Add(_another);
            var sign = UiGlass.Icon(_another.transform, "Icon", UiIcons.Restore, UiMetrics.IconNav, MapHudPalette.Cyan, u);
            _anotherIcon = (RectTransform)sign.transform;
            _anotherIcon.anchorMin = _anotherIcon.anchorMax = _anotherIcon.pivot = new Vector2(0.5f, 0.5f);
            _anotherIcon.anchoredPosition = Vector2.zero;
            // Every player started as the same company (31 Dec): a new one begins somewhere else in the list.
            _suggestion = Application.isPlaying ? UnityEngine.Random.Range(0, Suggestions.Length) : 0;

            _status = UiGlass.Label(_card, "Status", UiType.Label, u);
            _status.color = MapHudPalette.Warn;
            _status.horizontalOverflow = HorizontalWrapMode.Wrap;
            _status.verticalOverflow = VerticalWrapMode.Truncate;
            _status.alignment = TextAnchor.UpperLeft;
            _continue = UiButtons.Primary(_card, ContinueName, u);
            _continue.onClick.AddListener(Continue);
            _continueLabel = _continue.GetComponent<UiButtonFace>().Label;

            UiPanelFade.Attach(gameObject);
        }
    }
}
