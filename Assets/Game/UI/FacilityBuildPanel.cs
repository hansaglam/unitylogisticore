using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>What the build panel shows: only the Build button (and the construction chip), the structure tray, the placement bar, or the cancel confirm.</summary>
    public enum FacilityBuildPanelMode
    {
        Closed = 0,
        List = 1,
        Placing = 2,
        Confirm = 3
    }

    /// <summary>
    /// Facility build panel (İnşa paneli) in the facility shell's overlay canvas, in the band between
    /// the top bar and the tab bar: a Build button; the "Build" half of the panel it shares with the staff
    /// (<see cref="FacilityPanelHeader"/>), one card per structure with its picture, build time, what it brings
    /// and one button that carries the price (or the level that opens it, or the limit); a placement bar (status, Cancel,
    /// Place; no Rotate: the server assigns the place), the active construction with its remaining time and a Claim button, and a
    /// cancel confirm with the refund share and the rewarded-ad option, greyed out while ad
    /// verification is unavailable. It reads an <see cref="IFacilityBuildSource"/> and sends intents
    /// through it, one per tap; while one is pending every intent button is disabled, and nothing is
    /// retried. Backend error codes are shown through their errors.* keys in the Ops table; the busy
    /// queue line (errors.facility_queue_busy) carries the active construction's remaining time and is
    /// also shown, as information, in the tray while a construction runs. Prices,
    /// times, levels, effects and refund shares are the source's numbers, only formatted here.
    /// In play only what the closed panel shows is made with the screen (the Build button, the construction chip,
    /// the message strip); the tray, the placement bar and the cancel confirm are made the first time the panel
    /// leaves <see cref="FacilityBuildPanelMode.Closed"/>, in the same frame. In Edit Mode everything is made at once.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityBuildPanel : MonoBehaviour
    {
        public const string ObjectName = "FacilityBuildPanel";
        public const string EntryName = "FacilityBuildEntry";
        public const string ChipName = "FacilityBuildConstruction";
        public const string TrayName = "FacilityBuildTray";
        public const string BarName = "FacilityBuildPlacement";
        public const string ConfirmName = "FacilityBuildConfirm";
        public const string MessageName = "FacilityBuildMessage";

        /// <summary>How long an error line stays, in seconds.</summary>
        public const float MessageSeconds = 4f;

        const int IntentPlace = 1;
        const int IntentCancel = 2;
        const int IntentClaim = 3;

        /// <summary>How long after the building has risen a claim's reward card opens.</summary>
        const float RewardLeadSeconds = 0.15f;

        /// <summary>The most lines a card has under its name: what it adds, then what the two depot bonuses become.</summary>
        const int CardLines = 3;
        const float CardFadeFrom = 0.72f;

        sealed class Card
        {
            public FacilityPictureCard View;
            public RectTransform Rect;
            public FacilityPriceButton Button;
            public Image TimePlate;
            public Image TimeIcon;
            public Text Time;
            public Image DemoPlate;
            public Text Demo;
            public Text Name;
            public Image ChipPlate;
            public Text Chip;
            public Text Level;
            public UiLevelTag LevelTag;
            public readonly Image[] LineIcons = new Image[CardLines];
            public readonly Text[] Lines = new Text[CardLines];

            // What the card says, whole; the labels show it as far as it fits.
            public string NameText = string.Empty;
            public string FootprintText = string.Empty;
            public string PriceText = string.Empty;
            public string TimeText = string.Empty;
            public string StatusText = string.Empty;
            public string ChipText = string.Empty;
            public readonly string[] LineTexts = new string[CardLines];
            public readonly string[] LineRich = new string[CardLines];
            public readonly string[] LineIconNames = new string[CardLines];
            public int LineCount;
            public bool Locked;
            public bool Has;
            public FacilityBuildOption Shown;
        }

        // _bound is what Bind was given; _source is what the panel shows and drives: the bound source,
        // or the demo fallback while a bound real source has not been ready yet.
        IFacilityBuildSource _bound;
        IFacilityBuildSource _source;
        FacilityDemoBuildSource _demo;
        FacilityDemoBuildSource _fallback;
        bool _demoUntilReady;
        bool _boundWasReady;
        FacilityBuildLayout.Metrics _metrics;
        bool _built;
        bool _surfacesBuilt;
        float _unit;
        float _builtUnit;
        bool _entryHidden;
        FacilityEffectsSettings _effects;
        FacilityBuildResult _rewardResult;
        float _rewardWait;
        bool _rewardWaiting;
        bool _placed;
        bool _listening;
        bool _copyDirty = true;
        bool _dirty = true;

        FacilityBuildPanelMode _mode;
        FacilityBuildPanelMode _messageMode = (FacilityBuildPanelMode)(-1);
        bool _pending;
        int _request;
        string _selectedType = string.Empty;
        string _errorKey = string.Empty;
        float _errorSeconds;
        string _messageKey = string.Empty;
        string _writtenKey = string.Empty;
        long _writtenSeconds = -1;
        FacilityBuildResult _lastResult;

        bool _shownConstruction;
        FacilityBuildConstruction _construction;
        long _shownSeconds = -1;
        bool _shownFinished;
        FacilityPlacementValidity _shownValidity = (FacilityPlacementValidity)(-1);
        FacilityBuildCancelTerms _shownTerms;

        Button _entry;
        Text _entryLabel;
        Image _entryIcon;

        RectTransform _chip;
        Image _chipIcon;
        Text _chipTitle;
        Text _chipValue;
        Button _chipCancel;
        Text _chipCancelLabel;
        Button _chipClaim;
        Text _chipClaimLabel;

        RectTransform _tray;
        UiPanelFade _trayFade;
        FacilityPanelHeader _header;
        Text _trayEmpty;
        bool _bonusShown;
        int _mainCard = -1;
        readonly Card[] _cards = new Card[FacilityBuildLayout.Columns];

        RectTransform _bar;
        Image _barPip;
        Text _barName;
        Text _barValidity;
        Button _cancel;
        Text _cancelLabel;
        Button _place;
        Text _placeLabel;

        RectTransform _blocker;
        RectTransform _confirm;
        Text _confirmTitle;
        Text _confirmBody;
        Button _confirmAd;
        Text _confirmAdLabel;
        Text _confirmNote;
        Button _confirmKeep;
        Text _confirmKeepLabel;
        Button _confirmCancel;
        Text _confirmCancelLabel;

        RectTransform _message;
        Text _messageLine;

        /// <summary>The source given to <see cref="Bind"/> (the adapter, or the demo).</summary>
        public IFacilityBuildSource Source => _bound;

        /// <summary>The source the panel shows and drives now: the bound one, or the demo standing in for it.</summary>
        public IFacilityBuildSource Shown => _source;

        /// <summary>The demo the panel shows now (bound, or standing in for a real source not yet ready); null otherwise.</summary>
        public FacilityDemoBuildSource Demo => _demo;

        /// <summary>True while the panel shows demo data: a bound demo, or the demo fallback.</summary>
        public bool ShowsDemo => _source != null && _source.IsDemo;

        /// <summary>True while the demo stands in for a bound real source that has not been ready yet.</summary>
        public bool ShowsDemoFallback => _source != null && ReferenceEquals(_source, _fallback) && !ReferenceEquals(_bound, _fallback);
        public FacilityBuildLayout.Metrics Metrics => _metrics;
        public FacilityBuildPanelMode Mode => _mode;
        public bool Pending => _pending;
        public string SelectedType => _selectedType;
        public FacilityBuildResult LastResult => _lastResult;

        /// <summary>True while the tray, the bar or the confirm covers the frame (the HUD hides its shipment card).</summary>
        public bool CoversHud => _mode != FacilityBuildPanelMode.Closed;

        /// <summary>The player tapped the "Staff" tab: the screen opens the staff's half and closes this one.</summary>
        public event Action StaffAsked;

        /// <summary>
        /// Hides the Build button and the construction chip while the staff's half of the panel is open over them (it has
        /// its own close button).
        /// </summary>
        public void SetEntryHidden(bool hidden)
        {
            if (_entryHidden == hidden)
                return;

            _entryHidden = hidden;
            Show(_entry != null ? _entry.gameObject : null, _source != null && _mode == FacilityBuildPanelMode.Closed && !_entryHidden);
            Show(_chip != null ? _chip.gameObject : null, _shownConstruction && _mode == FacilityBuildPanelMode.Closed && !_entryHidden);
        }

        /// <summary>The key of the line shown in the message strip (an errors.* key, or the working line); empty when none.</summary>
        public string MessageKey => _messageKey;
        public string MessageText => _message != null && _message.gameObject.activeSelf ? _messageLine.text : string.Empty;
        public bool MessageVisible => _message != null && _message.gameObject.activeSelf;

        public bool EntryVisible => Active(_entry);
        public bool ChipVisible => _chip != null && _chip.gameObject.activeSelf;
        public bool TrayVisible => _tray != null && _tray.gameObject.activeSelf;
        public bool BarVisible => _bar != null && _bar.gameObject.activeSelf;
        public bool ConfirmVisible => _confirm != null && _confirm.gameObject.activeSelf;
        public bool ClaimVisible => Active(_chipClaim);
        public bool ChipCancelVisible => Active(_chipCancel);
        public bool TrayEmptyVisible => _trayEmpty != null && _trayEmpty.gameObject.activeSelf;

        public string EntryText => TextOf(_entryLabel);
        /// <summary>The name of the panel's open half ("Build").</summary>
        public string TrayTitleText => _header != null ? TextOf(_header.BuildLabel) : string.Empty;
        /// <summary>The line beside the tabs: which loads the bonus applies to; empty while no card shows a bonus.</summary>
        public string TrayNoteText => _header != null && _header.Info.gameObject.activeSelf ? _header.Info.text : string.Empty;
        public string DemoText => _header != null && _header.Demo.transform.parent.gameObject.activeSelf ? _header.Demo.text : string.Empty;
        public string ChipTitleText => TextOf(_chipTitle);
        public string ChipValueText => TextOf(_chipValue);
        public string ValidityText => TextOf(_barValidity);
        public Color ValidityColor => _barValidity != null ? _barValidity.color : Color.clear;
        public FacilityPlacementValidity ShownValidity => _shownValidity;
        public string BarNameText => TextOf(_barName);
        public string ConfirmTitleText => TextOf(_confirmTitle);
        public string ConfirmBodyText => TextOf(_confirmBody);
        public string ConfirmAdText => TextOf(_confirmAdLabel);
        public string ConfirmNoteText => TextOf(_confirmNote);
        public string ConfirmCancelText => TextOf(_confirmCancelLabel);
        public string ConfirmKeepText => TextOf(_confirmKeepLabel);
        public bool AdInteractable => _confirmAd != null && _confirmAd.gameObject.activeSelf && _confirmAd.interactable;

        /// <summary>True while the cancel confirm shows the rewarded-ad option (hidden in v2.0).</summary>
        public bool AdVisible => _confirmAd != null && _confirmAd.gameObject.activeInHierarchy;
        public bool PlaceInteractable => _place != null && _place.interactable;

        internal Button EntryButton => _entry;
        internal Button ChipCancelButton => _chipCancel;
        internal Button ClaimButton => _chipClaim;
        internal Button TrayCloseButton => WithSurfaces()._header.Close;
        internal Button StaffTabButton => WithSurfaces()._header.StaffTab;
        internal Button CancelButton => WithSurfaces()._cancel;
        internal Button PlaceButton => WithSurfaces()._place;
        internal Button ConfirmAdButton => WithSurfaces()._confirmAd;
        internal Button ConfirmKeepButton => WithSurfaces()._confirmKeep;
        internal Button ConfirmCancelButton => WithSurfaces()._confirmCancel;

        /// <summary>The one button of a card, with the price on it.</summary>
        internal Button CardButton(int index)
        {
            return index >= 0 && index < _cards.Length && WithSurfaces()._cards[index] != null ? _cards[index].Button.Button : null;
        }

        /// <summary>Every text the panel draws, for the minimum-size and no-key checks (the tray, bar and confirm are made for it).</summary>
        public Text[] Texts => WithSurfaces().GetComponentsInChildren<Text>(true);

        /// <summary>True in play: the tray, bar and confirm are made when first needed. False in Edit Mode: made with the panel.</summary>
        static bool MakesSurfacesOnDemand => Application.isPlaying;

        /// <summary>True once the tray, the placement bar and the cancel confirm exist.</summary>
        internal bool SurfacesBuilt => _surfacesBuilt;

        /// <summary>This panel, with its tray, bar and confirm made.</summary>
        FacilityBuildPanel WithSurfaces()
        {
            EnsureSurfaces();
            return this;
        }

        /// <summary>Cards shown in the tray.</summary>
        public int CardCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _cards.Length; i++)
                {
                    if (_cards[i] != null && _cards[i].Rect.gameObject.activeSelf)
                        count++;
                }

                return count;
            }
        }

        public bool CardInteractable(int index)
        {
            var button = CardButton(index);
            return button != null && button.interactable;
        }

        public string CardName(int index) => CardText(index, c => c.NameText);
        public string CardFootprint(int index) => CardText(index, c => c.FootprintText);
        public string CardPrice(int index) => CardText(index, c => c.PriceText);

        /// <summary>How long it builds ("3 min"), beside the clock on the picture.</summary>
        public string CardTime(int index) => CardText(index, c => c.TimeText);

        /// <summary>One of the lines a card shows under its name; empty past the last.</summary>
        public string CardEffect(int index, int line) => CardText(index, c => line >= 0 && line < c.LineCount ? c.LineTexts[line] : string.Empty);

        /// <summary>The level that opens it, the limit reached, or the demo mark; empty for a structure that can be built.</summary>
        public string CardStatus(int index) => CardText(index, c => c.StatusText);

        /// <summary>Which ramp the next extra ramp becomes ("Ramp 3"), as the backend states it.</summary>
        public string CardRampNumber(int index) => CardText(index, c => c.ChipText);
        public string CardButtonText(int index) => CardText(index, c => c.Button.Text);
        internal bool CardHasPicture(int index) => index >= 0 && index < _cards.Length && _cards[index] != null && _cards[index].View.HasPicture;

        public bool CardLockShown(int index)
        {
            return index >= 0 && index < _cards.Length && _cards[index] != null && _cards[index].Locked;
        }

        public static FacilityBuildPanel Attach(RectTransform root, Font font)
        {
            if (root == null)
                return null;

            var existing = root.GetComponentInChildren<FacilityBuildPanel>(true);
            if (existing != null)
                return existing;

            var item = new GameObject(ObjectName, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(root, false);
            var rect = (RectTransform)item.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var panel = item.AddComponent<FacilityBuildPanel>();
            panel.Build();
            return panel;
        }

        /// <summary>
        /// Points the panel at a source. A later call replaces it (how the build controller's adapter
        /// takes over from the demo): the panel closes, and a reply still on its way from the old
        /// source is ignored. With <paramref name="demoUntilReady"/> the panel shows a local
        /// <see cref="FacilityDemoBuildSource"/>, marked Demo, until <paramref name="source"/> is ready
        /// for the first time (no emulator: it never is), then switches to it for good.
        /// </summary>
        public void Bind(IFacilityBuildSource source, bool demoUntilReady = false)
        {
            var untilReady = demoUntilReady && source != null && !source.IsDemo;
            if (ReferenceEquals(source, _bound) && untilReady == _demoUntilReady)
                return;

            _bound = source;
            _demoUntilReady = untilReady;
            _boundWasReady = false;
            Activate(Wanted());
        }

        /// <summary>The source to show: the bound one, or the demo fallback until the bound one is first ready.</summary>
        IFacilityBuildSource Wanted()
        {
            if (_bound == null || !_demoUntilReady)
                return _bound;
            if (!_boundWasReady && _bound.IsReady)
                _boundWasReady = true;
            if (_boundWasReady)
                return _bound;
            if (_fallback == null)
                _fallback = new FacilityDemoBuildSource();
            return _fallback;
        }

        /// <summary>Switches to the real source once it is ready; never while an intent is pending.</summary>
        void FollowBound()
        {
            if (!_demoUntilReady || _pending)
                return;

            var wanted = Wanted();
            if (!ReferenceEquals(wanted, _source))
                Activate(wanted);
        }

        void Activate(IFacilityBuildSource source)
        {
            if (ReferenceEquals(source, _source))
            {
                _copyDirty = true;
                _dirty = true;
                return;
            }

            if (_source != null && _mode == FacilityBuildPanelMode.Placing)
                _source.EndPlacement();
            _source = source;
            _demo = source as FacilityDemoBuildSource;
            _request++;
            _pending = false;
            _mode = FacilityBuildPanelMode.Closed;
            _selectedType = string.Empty;
            _errorKey = string.Empty;
            _errorSeconds = 0f;
            _copyDirty = true;
            _dirty = true;
            Refresh();
        }

        public FacilityDemoBuildSource BindDemo()
        {
            var demo = new FacilityDemoBuildSource();
            Bind(demo);
            return demo;
        }

        void Awake()
        {
            Build();
        }

        void OnEnable()
        {
            Listen();
            _copyDirty = true;
            _dirty = true;
        }

        void OnDisable()
        {
            Unlisten();
            // A reward still waiting for its moment is shown now, while the screen is still there.
            if (_rewardWaiting && gameObject.scene.isLoaded)
                ShowWaitingReward();
            _rewardWaiting = false;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            Tick(Time.unscaledDeltaTime);
        }

        /// <summary>One frame: advances the demo if it is bound, ages the error line, then refreshes.</summary>
        public void Tick(float deltaTime)
        {
            if (_demo != null && ReferenceEquals(_source, _demo))
                _demo.Advance(deltaTime);
            if (_errorKey.Length > 0 && !_pending && deltaTime > 0f && !float.IsInfinity(deltaTime))
            {
                _errorSeconds -= deltaTime;
                if (_errorSeconds <= 0f)
                    _errorKey = string.Empty;
            }

            if (_rewardWaiting && deltaTime > 0f && !float.IsInfinity(deltaTime))
            {
                _rewardWait -= deltaTime;
                if (_rewardWait <= 0f)
                    ShowWaitingReward();
            }

            Refresh();
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            _metrics = FacilityBuildLayout.Evaluate(screenWidth, screenHeight, safeArea, UiFeatures.RewardedAds);
            var unit = Mathf.Max(0.01f, _metrics.Canvas(1f));
            var remake = _built && Mathf.Abs(unit - _builtUnit) > 0.0005f;
            _unit = unit;
            if (remake)
                Rebuild();
            else
                Build();
            _placed = true;
            PlaceAll();
            _messageMode = (FacilityBuildPanelMode)(-1);
            // Lines clipped for the old size are written again at full length, then clipped anew.
            _copyDirty = true;
            _dirty = true;
            Refresh();
        }

        // ---- Player actions. Each returns false when it does nothing in the current state. ----

        public bool OpenList()
        {
            return OpenList(false);
        }

        /// <param name="quiet">True when it takes the place of the staff's half: the panel stays open for the player, so nothing fades or sounds.</param>
        internal bool OpenList(bool quiet)
        {
            if (_source == null || _pending || _mode != FacilityBuildPanelMode.Closed)
                return false;

            EnsureSurfaces();
            Turn(FacilityBuildPanelMode.List, quiet);
            return true;
        }

        public bool CloseList()
        {
            return CloseList(false);
        }

        internal bool CloseList(bool quiet)
        {
            if (_mode != FacilityBuildPanelMode.List)
                return false;

            Turn(FacilityBuildPanelMode.Closed, quiet);
            return true;
        }

        void Turn(FacilityBuildPanelMode mode, bool quiet)
        {
            if (_trayFade != null)
                _trayFade.Quiet = quiet;
            SetMode(mode);
            if (_trayFade != null)
                _trayFade.Quiet = false;
        }

        /// <summary>Picks the structure on card <paramref name="index"/> and starts placing it (locked or full ones cannot be picked).</summary>
        public bool Select(int index)
        {
            if (_source == null || _pending || _mode != FacilityBuildPanelMode.List || !_source.IsReady)
                return false;
            if (index < 0 || index >= Mathf.Min(_source.OptionCount, _cards.Length))
                return false;

            var option = _source.GetOption(index);
            if (!option.CanSelect)
                return false;

            _selectedType = option.StructureType;
            _source.BeginPlacement(option.StructureType);
            SetMode(FacilityBuildPanelMode.Placing);
            return true;
        }

        /// <summary>Leaves placement (İptal) and goes back to the tray. Sends nothing.</summary>
        public bool CancelPlacement()
        {
            if (_source == null || _pending || _mode != FacilityBuildPanelMode.Placing)
                return false;

            _source.EndPlacement();
            _selectedType = string.Empty;
            SetMode(FacilityBuildPanelMode.List);
            return true;
        }

        /// <summary>Sends the placement intent (Yerleştir) once, only while the ghost stands on a valid spot.</summary>
        public bool ConfirmPlacement()
        {
            if (_source == null || _pending || _mode != FacilityBuildPanelMode.Placing)
                return false;
            if (_source.PlacementValidity != FacilityPlacementValidity.Valid)
                return false;

            // Read before sending: a demo source answers at once and clears the selection.
            var structureType = _selectedType;
            var demo = _source.IsDemo;
            Send(IntentPlace, false);
            AppAnalytics.Events.BuildPlaceIntent(structureType, demo);
            return true;
        }

        public bool OpenCancelConfirm()
        {
            if (_source == null || _pending || _mode != FacilityBuildPanelMode.Closed)
                return false;
            if (!_source.TryGetConstruction(out var construction) || construction.IsEmpty || construction.IsFinished)
                return false;

            SetMode(FacilityBuildPanelMode.Confirm);
            return true;
        }

        public bool KeepBuilding()
        {
            if (_pending || _mode != FacilityBuildPanelMode.Confirm)
                return false;

            SetMode(FacilityBuildPanelMode.Closed);
            return true;
        }

        /// <summary>Sends the cancel intent without an ad (the refund share the backend states).</summary>
        public bool ConfirmCancel()
        {
            if (_source == null || _pending || _mode != FacilityBuildPanelMode.Confirm)
                return false;

            Send(IntentCancel, false);
            return true;
        }

        /// <summary>
        /// Sends the cancel intent with a rewarded ad; only while rewarded-ad options are shown
        /// (<see cref="UiFeatures.RewardedAds"/>, hidden in v2.0) and the backend says ad refunds are usable.
        /// </summary>
        public bool ConfirmCancelWithAd()
        {
            if (!UiFeatures.RewardedAds || _source == null || _pending || _mode != FacilityBuildPanelMode.Confirm)
                return false;
            if (!_source.CancelTerms.AdUsable)
                return false;

            Send(IntentCancel, true);
            return true;
        }

        public bool Claim()
        {
            if (_source == null || _pending || _mode != FacilityBuildPanelMode.Closed)
                return false;
            if (!_source.TryGetConstruction(out var construction) || construction.IsEmpty || !construction.Claimable)
                return false;

            Send(IntentClaim, false);
            return true;
        }

        void Send(int intent, bool withAd)
        {
            var source = _source;
            var id = ++_request;
            _pending = true;
            _errorKey = string.Empty;
            _dirty = true;
            Action<FacilityBuildResult> done = result => OnResult(id, intent, result);
            switch (intent)
            {
                case IntentPlace:
                    source.Place(done);
                    break;
                case IntentCancel:
                    source.CancelConstruction(withAd, done);
                    break;
                default:
                    source.ClaimCompletion(done);
                    break;
            }

            if (this != null)
                Refresh();
        }

        void OnResult(int id, int intent, FacilityBuildResult result)
        {
            // A reply for an older request, a second reply, or a reply after the panel is gone.
            if (this == null || id != _request || !_pending)
                return;

            _pending = false;
            _lastResult = result;
            _dirty = true;
            if (result.Ok)
            {
                _errorKey = string.Empty;
                if (intent == IntentPlace)
                {
                    if (_source != null)
                        _source.EndPlacement();
                    _selectedType = string.Empty;
                    SetMode(FacilityBuildPanelMode.Closed);
                }
                else if (intent == IntentCancel)
                {
                    SetMode(FacilityBuildPanelMode.Closed);
                }
                else if (result.HasClaimReward)
                {
                    UiSoundPlayer.Pulse(this, UiHapticMoment.Claim);
                    // The building rises first (well under a second), then the reward card comes: the card opens on
                    // the middle of the screen and would cover the moment. Nothing is blocked while it waits. Where
                    // nothing rises (Low effects quality, Edit Mode) the card comes at once.
                    var rises = Application.isPlaying && FacilityEffectsLevels.AppearAnimation(UiFeel.Read(ref _effects));
                    if (rises)
                    {
                        _rewardResult = result;
                        _rewardWait = FacilityAppearCurves.Duration + RewardLeadSeconds;
                        _rewardWaiting = true;
                    }
                    else
                    {
                        ShowClaimReward(result);
                    }
                }
            }
            else
            {
                // A failed placement keeps the ghost so the player can move it and try again by hand.
                if (intent == IntentCancel)
                    SetMode(FacilityBuildPanelMode.Closed);
                _errorKey = result.MessageKey;
                _errorSeconds = MessageSeconds;
                // The closed live switch is not the player's mistake: no error sound for it.
                if (result.ErrorCode != "LIVE_HOLD")
                    UiSoundPlayer.Play(this, UiSoundCue.Error);
            }

            Refresh();
        }

        /// <summary>
        /// "Construction complete" with the claim's XP, then a level-up listing the build options whose backend
        /// requiredLevel the new level reached.
        /// </summary>
        /// <summary>True while a claim's reward card waits for the building to finish rising.</summary>
        internal bool RewardWaiting => _rewardWaiting;

        void ShowWaitingReward()
        {
            if (!_rewardWaiting)
                return;

            _rewardWaiting = false;
            var result = _rewardResult;
            _rewardResult = default;
            ShowClaimReward(result);
        }

        void ShowClaimReward(FacilityBuildResult result)
        {
            var options = new List<FacilityBuildOption>(_source != null ? _source.OptionCount : 0);
            for (var i = 0; _source != null && i < _source.OptionCount; i++)
                options.Add(_source.GetOption(i));
            var moments = new List<RewardMoment>(2);
            var shown = RewardMoments.FromConstruction(result.XpGained, result.LevelBefore, result.LevelAfter, options, moments);
            // The screen root the panel and the tab bar share (the Facility shell).
            var root = transform.parent as RectTransform;
            // The tab bar's level watch must not celebrate the same level again when the top bar's next read sees it.
            if (shown > 1 && root != null)
            {
                var watch = root.GetComponentInChildren<AppMoments>(true);
                if (watch != null)
                    watch.NoteLevelShown(result.LevelAfter);
            }
            var overlay = RewardOverlay.Attach(root);
            if (overlay != null)
                overlay.ShowAll(moments);
        }

        void SetMode(FacilityBuildPanelMode mode)
        {
            if (_mode == mode)
                return;

            if (mode != FacilityBuildPanelMode.Closed)
                EnsureSurfaces();
            _mode = mode;
            _dirty = true;
            Refresh();
        }

        // ---- Presentation ----

        public void Refresh()
        {
            if (!_built)
                return;

            FollowBound();

            var construction = default(FacilityBuildConstruction);
            var hasConstruction = _source != null && _source.TryGetConstruction(out construction) && !construction.IsEmpty;
            if (_mode == FacilityBuildPanelMode.Confirm && !_pending && (!hasConstruction || construction.IsFinished))
            {
                _mode = FacilityBuildPanelMode.Closed;
                _dirty = true;
            }

            if (_source == null && _mode != FacilityBuildPanelMode.Closed)
            {
                _mode = FacilityBuildPanelMode.Closed;
                _dirty = true;
            }

            if (_copyDirty)
            {
                _copyDirty = !PresentCopy();
                _dirty = true;
            }

            var dirty = _dirty;
            _dirty = false;

            Show(_entry != null ? _entry.gameObject : null, _source != null && _mode == FacilityBuildPanelMode.Closed && !_entryHidden);
            Show(_chip != null ? _chip.gameObject : null, hasConstruction && _mode == FacilityBuildPanelMode.Closed && !_entryHidden);
            Show(_tray != null ? _tray.gameObject : null, _mode == FacilityBuildPanelMode.List);
            Show(_bar != null ? _bar.gameObject : null, _mode == FacilityBuildPanelMode.Placing);
            Show(_confirm != null ? _confirm.gameObject : null, _mode == FacilityBuildPanelMode.Confirm);
            Show(_blocker != null ? _blocker.gameObject : null, _mode == FacilityBuildPanelMode.Confirm);

            var chipChanged = hasConstruction && PresentConstruction(construction, dirty || !_shownConstruction);
            _shownConstruction = hasConstruction;
            if (!hasConstruction)
                _construction = default;

            if (_mode == FacilityBuildPanelMode.List)
                PresentCards(dirty);
            if (_mode == FacilityBuildPanelMode.Placing)
                PresentBar(dirty);
            if (_mode == FacilityBuildPanelMode.Confirm)
                PresentConfirm(dirty);
            if (dirty || chipChanged)
                PresentInteractable(hasConstruction ? construction : default);
            PresentMessage(dirty);
        }

        /// <summary>Writes every fixed label. False while the tables are not loaded yet.</summary>
        bool PresentCopy()
        {
            var open = Lookup(OpsContent.BuildOpen);
            _entryLabel.text = open;
            CentreIconLabel(_entryIcon, _entryLabel, _unit);
            _chipCancelLabel.text = Lookup(OpsContent.BuildCancel);
            _chipClaimLabel.text = Lookup(OpsContent.BuildClaim);
            ClipLine(_chipCancelLabel);
            ClipLine(_chipClaimLabel);
            if (!_surfacesBuilt)
                return open.Length > 0;

            _trayEmpty.text = Lookup(OpsContent.BuildEmpty);
            _cancelLabel.text = Lookup(OpsContent.BuildCancel);
            _placeLabel.text = Lookup(OpsContent.BuildPlace);
            _confirmTitle.text = Lookup(OpsContent.BuildConfirmTitle);
            _confirmKeepLabel.text = Lookup(OpsContent.BuildConfirmKeep);
            var demo = _source != null && _source.IsDemo;
            _header.Write(Lookup(OpsContent.BuildTab), Lookup(OpsContent.StaffTitle), demo ? Lookup(OpsContent.BuildDemo) : string.Empty);
            _header.Say(_bonusShown ? Lookup(OpsContent.BuildDepotBonusNote) : string.Empty, string.Empty, MapHudPalette.InkSecondary);
            ClipLine(_cancelLabel);
            ClipLine(_placeLabel);
            ClipLine(_confirmTitle);
            ClipLine(_confirmKeepLabel);
            return open.Length > 0;
        }

        /// <summary>True when the chip's buttons changed (finished, claimable or a new construction).</summary>
        bool PresentConstruction(FacilityBuildConstruction construction, bool force)
        {
            var seconds = construction.RemainingMs <= 0 ? 0 : (construction.RemainingMs + 999) / 1000;
            var finished = construction.IsFinished;
            var same = !force
                && seconds == _shownSeconds
                && finished == _shownFinished
                && construction.Claimable == _construction.Claimable
                && string.Equals(construction.StructureId, _construction.StructureId, StringComparison.Ordinal)
                && string.Equals(construction.StructureType, _construction.StructureType, StringComparison.Ordinal);
            var previous = _construction;
            // Kept even when nothing shown changes: the confirm reads the refund amount from it.
            _construction = construction;
            if (same)
                return false;

            var typeChanged = force || !string.Equals(construction.StructureType, previous.StructureType, StringComparison.Ordinal);
            var stateChanged = force || finished != _shownFinished || construction.Claimable != previous.Claimable;
            _shownSeconds = seconds;
            _shownFinished = finished;

            if (typeChanged)
            {
                _chipIcon.sprite = UiIcons.Get(FacilityBuildTypes.Icon(construction.StructureType));
                _chipIcon.enabled = _chipIcon.sprite != null;
                _chipTitle.text = StructureName(construction.StructureType);
                ClipLine(_chipTitle);
            }

            if (finished)
            {
                _chipValue.text = Lookup(OpsContent.BuildFinished);
                _chipValue.color = MapHudPalette.Cyan;
            }
            else
            {
                var culture = LocaleService.CurrentCulture;
                _chipValue.text = Format(Lookup(OpsContent.BuildRemaining), LocalizedFormatting.Duration(TimeSpan.FromSeconds(seconds), culture));
                _chipValue.color = MapHudPalette.Ink;
            }

            ClipLine(_chipValue);
            if (stateChanged)
            {
                Show(_chipClaim.gameObject, finished && construction.Claimable);
                Show(_chipCancel.gameObject, !finished);
            }

            return stateChanged;
        }

        void PresentCards(bool force)
        {
            var ready = _source != null && _source.IsReady;
            var count = ready ? Mathf.Min(_source.OptionCount, _cards.Length) : 0;
            Show(_trayEmpty.gameObject, count == 0);
            var bonus = false;
            for (var i = 0; i < count; i++)
                bonus |= ShowsBonus(_source.GetOption(i).DepotBonus);
            if (_bonusShown != bonus)
            {
                _bonusShown = bonus;
                _header.Say(bonus ? Lookup(OpsContent.BuildDepotBonusNote) : string.Empty, string.Empty, MapHudPalette.InkSecondary);
            }

            var changed = false;
            var main = -1;
            for (var i = count - 1; i >= 0; i--)
                main = _source.GetOption(i).CanSelect ? i : main;
            force |= main != _mainCard;
            _mainCard = main;
            for (var i = 0; i < _cards.Length; i++)
            {
                var card = _cards[i];
                var on = i < count;
                Show(card.Rect.gameObject, on);
                if (!on)
                {
                    card.Has = false;
                    continue;
                }

                var option = _source.GetOption(i);
                if (!force && card.Has && Same(option, card.Shown))
                    continue;

                card.Has = true;
                card.Shown = option;
                PresentCard(card, option, i == main);
                changed = true;
            }

            if (changed)
                PresentInteractable(_construction);
        }

        /// <param name="main">True for the panel's one amber button: the first structure that can be built now.</param>
        void PresentCard(Card card, FacilityBuildOption option, bool main)
        {
            var culture = LocaleService.CurrentCulture;
            card.View.Show(FacilityPictures.OfStructure(option.StructureType), FacilityBuildTypes.Icon(option.StructureType), !option.Locked);
            card.NameText = StructureName(option.StructureType);
            card.FootprintText = option.Width > 0 && option.Height > 0
                ? option.Width.ToString(CultureInfo.InvariantCulture) + "×" + option.Height.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
            card.PriceText = option.LimitReached
                ? LocalizedFormatting.Missing
                : MapDeliveryResult.MoneyText(option.PriceMinor, option.Currency, option.Scale, culture);
            card.TimeText = !option.LimitReached && option.DurationMs > 0
                ? LocalizedFormatting.Duration(TimeSpan.FromMilliseconds(option.DurationMs), culture)
                : string.Empty;
            PresentLines(card, option, culture);

            card.Locked = option.Locked && !option.LimitReached;
            card.ChipText = card.Locked || option.LimitReached || option.Slot <= 0
                ? string.Empty
                : Format(Lookup(OpsContent.BuildRampNumber), option.Slot.ToString("N0", culture));
            var demo = false;
            if (option.LimitReached)
            {
                card.StatusText = Lookup(OpsContent.BuildLimitReached);
            }
            else if (option.Locked)
            {
                // Not a button that is off without a word: a lock and the level that opens it, the price still on the button.
                card.StatusText = Format(Lookup(OpsContent.BuildLocked), option.RequiredLevel.ToString("N0", culture));
            }
            else
            {
                // Demo numbers are placeholders, not the server catalog: every demo card says so.
                demo = _source != null && _source.IsDemo;
                card.StatusText = demo ? Lookup(OpsContent.BuildDemoValue) : string.Empty;
            }

            card.Demo.text = demo ? card.StatusText : string.Empty;
            var text = option.LimitReached
                ? card.StatusText
                : card.Locked ? card.PriceText : Lookup(OpsContent.BuildTitle) + " · " + card.PriceText;
            card.Button.Show(text, main, option.CanSelect, !_pending);
            LayoutCardTexts(card);
        }

        /// <summary>
        /// The lines under a card's name: what it adds, then what each depot bonus becomes (one it leaves alone has no line).
        /// The cold room's own line would only repeat its name, so it is there only when nothing else is.
        /// </summary>
        static void PresentLines(Card card, FacilityBuildOption option, CultureInfo culture)
        {
            card.LineCount = 0;
            var bonus = option.DepotBonus;
            var bonuses = ShowsBonus(bonus);
            var effects = option.Effects;
            var adds = string.Empty;
            for (var i = 0; effects != null && i < effects.Length && i < 2; i++)
            {
                if (bonuses && effects[i].Id == FacilityBuildTypes.EffectColdRoom)
                    continue;
                var text = EffectText(effects[i], option, culture);
                if (text.Length == 0)
                    continue;
                if (bonuses)
                    adds = adds.Length == 0 ? text : adds + " · " + text;
                else
                    AddLine(card, null, text, text);
            }

            if (adds.Length > 0)
                AddLine(card, null, adds, adds);
            if (!bonuses)
                return;
            AddBonus(card, UiIcons.Market, OpsContent.BuildDepotBonus, bonus.StandardFrom, bonus.StandardTo, culture);
            AddBonus(card, UiIcons.ColdChain, OpsContent.BuildDepotBonusCold, bonus.ColdFrom, bonus.ColdTo, culture);
        }

        /// <summary>"Depot bonus 15% → 17%", with today's value quiet and the new one bright.</summary>
        static void AddBonus(Card card, string icon, string key, int fromBps, int toBps, CultureInfo culture)
        {
            var plain = BonusText(key, fromBps, toBps, culture);
            if (plain.Length == 0)
                return;
            var rich = Format(Lookup(key),
                Tint(BonusPercent(fromBps, culture) + " → ", MapHudPalette.InkMuted) + Tint(BonusPercent(toBps, culture), MapHudPalette.Ink));
            AddLine(card, icon, plain, rich);
        }

        static string Tint(string text, Color color)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";
        }

        static void AddLine(Card card, string icon, string plain, string rich)
        {
            if (card.LineCount >= CardLines)
                return;
            card.LineIconNames[card.LineCount] = icon;
            card.LineTexts[card.LineCount] = plain;
            card.LineRich[card.LineCount] = rich;
            card.LineCount++;
        }

        void PresentBar(bool force)
        {
            var validity = _source != null ? _source.PlacementValidity : FacilityPlacementValidity.Unknown;
            if (!force && validity == _shownValidity)
                return;

            _shownValidity = validity;
            _barName.text = StructureName(_selectedType);
            ClipLine(_barName);
            // The same two colours as the plot: cyan where it can go, warning pink where it cannot.
            Color color;
            switch (validity)
            {
                case FacilityPlacementValidity.Valid:
                    _barValidity.text = Lookup(OpsContent.BuildValid);
                    color = MapHudPalette.Cyan;
                    break;
                case FacilityPlacementValidity.Invalid:
                    _barValidity.text = Lookup(OpsContent.BuildInvalid);
                    color = MapHudPalette.Warn;
                    break;
                default:
                    _barValidity.text = Lookup(OpsContent.BuildChooseSpot);
                    color = MapHudPalette.InkMuted;
                    break;
            }

            _barValidity.color = validity == FacilityPlacementValidity.Unknown ? MapHudPalette.InkSecondary : color;
            _barPip.color = color;
            ClipLine(_barValidity);
            PresentInteractable(_construction);
        }

        void PresentConfirm(bool force)
        {
            var terms = _source != null ? _source.CancelTerms : default;
            if (!force
                && terms.RefundBps == _shownTerms.RefundBps
                && terms.AdRefundBps == _shownTerms.AdRefundBps
                && terms.AdAvailable == _shownTerms.AdAvailable
                && terms.AdRemainingToday == _shownTerms.AdRemainingToday)
                return;

            _shownTerms = terms;
            var culture = LocaleService.CurrentCulture;
            var share = Percent(terms.RefundBps, culture);
            var construction = _construction;
            var amount = !string.IsNullOrEmpty(construction.RefundMinor)
                ? MapDeliveryResult.MoneyText(construction.RefundMinor, construction.Currency, construction.Scale, culture)
                : string.Empty;
            var body = Format(Lookup(OpsContent.BuildConfirmRefund), share);
            if (amount.Length > 0 && amount != LocalizedFormatting.Missing)
            {
                var line = Format(Lookup(OpsContent.BuildConfirmRefundAmount), amount);
                if (line.Length > 0)
                    body = body.Length > 0 ? body + "\n" + line : line;
            }

            _confirmBody.text = body;
            _confirmCancelLabel.text = Format(Lookup(OpsContent.BuildConfirmCancel), share);
            // Rewarded ads are hidden in v2.0: no ad button, no ad note (UiFeatures.RewardedAds).
            var ads = UiFeatures.RewardedAds;
            _confirmAd.gameObject.SetActive(ads);
            _confirmNote.gameObject.SetActive(ads);
            _confirmAdLabel.text = ads ? Format(Lookup(OpsContent.BuildConfirmAd), Percent(terms.AdRefundBps, culture)) : string.Empty;
            _confirmNote.text = !ads
                ? string.Empty
                : terms.AdAvailable
                    ? Format(Lookup(OpsContent.BuildConfirmAdRemaining), terms.AdRemainingToday.ToString("N0", culture))
                    : Lookup(OpsContent.BuildConfirmAdUnavailable);
            ClipLine(_confirmCancelLabel);
            ClipLine(_confirmAdLabel);
            ClipLine(_confirmNote);
            PresentInteractable(_construction);
        }

        void PresentInteractable(FacilityBuildConstruction construction)
        {
            var idle = !_pending && _source != null;
            SetInteractable(_entry, idle);
            SetInteractable(_chipCancel, idle && !construction.IsEmpty && !construction.IsFinished);
            SetInteractable(_chipClaim, idle && construction.Claimable);
            if (!_surfacesBuilt)
                return;

            SetInteractable(_header.Close, idle);
            for (var i = 0; i < _cards.Length; i++)
            {
                var card = _cards[i];
                card.Button.SetOn(idle && card.Has && card.Shown.CanSelect);
            }

            var valid = _source != null && _source.PlacementValidity == FacilityPlacementValidity.Valid;
            SetInteractable(_cancel, idle);
            SetInteractable(_place, idle && valid);
            var adUsable = UiFeatures.RewardedAds && _source != null && _source.CancelTerms.AdUsable;
            SetInteractable(_confirmAd, idle && adUsable);
            SetInteractable(_confirmKeep, idle);
            SetInteractable(_confirmCancel, idle);
        }

        void PresentMessage(bool force)
        {
            // Working…, then the last error; with neither, the tray says why a new build must wait.
            var info = false;
            string key;
            if (_pending)
                key = OpsContent.BuildBusy;
            else if (_errorKey.Length > 0)
                key = _errorKey;
            else if (_mode == FacilityBuildPanelMode.List && _shownConstruction && !_construction.IsEmpty && !_construction.IsFinished)
            {
                key = OpsContent.ErrorFacilityQueueBusy;
                info = true;
            }
            else
                key = string.Empty;

            _messageKey = key;
            var show = key.Length > 0 && _mode != FacilityBuildPanelMode.Confirm;
            if (!show)
            {
                _writtenKey = string.Empty;
                _writtenSeconds = -1;
                Show(_message.gameObject, false);
                return;
            }

            if (_mode != _messageMode && _placed)
            {
                _messageMode = _mode;
                Rect rect;
                switch (_mode)
                {
                    case FacilityBuildPanelMode.List:
                        rect = _metrics.TrayMessage;
                        break;
                    case FacilityBuildPanelMode.Placing:
                        rect = _metrics.MessageOverBar;
                        break;
                    default:
                        rect = _metrics.MessageOverBottom;
                        break;
                }

                Place(_message, rect);
                force = true;
            }

            var queueBusy = string.Equals(key, OpsContent.ErrorFacilityQueueBusy, StringComparison.Ordinal);
            var seconds = queueBusy ? QueueSeconds() : -1;
            if (force || seconds != _writtenSeconds || !string.Equals(key, _writtenKey, StringComparison.Ordinal))
            {
                _writtenKey = key;
                _writtenSeconds = seconds;
                _messageLine.text = MessageLine(key, seconds);
                _messageLine.color = _pending || info ? MapHudPalette.InkSecondary : MapHudPalette.Warn;
            }

            Show(_message.gameObject, true);
        }

        /// <summary>Whole seconds left on the active construction; 0 when none is running or the time is unknown.</summary>
        long QueueSeconds()
        {
            if (!_shownConstruction || _construction.IsEmpty || _construction.IsFinished)
                return 0;
            return (_construction.RemainingMs + 999) / 1000;
        }

        /// <summary>
        /// The message line for a key: its copy (the generic build error when it has none), with the
        /// queue-busy line's {0} filled with the active construction's remaining time ("—" when unknown).
        /// </summary>
        internal string MessageLine(string key, long seconds)
        {
            var text = Lookup(key);
            if (text.Length == 0 && !_pending)
                return Lookup(OpsContent.BuildError);
            if (!string.Equals(key, OpsContent.ErrorFacilityQueueBusy, StringComparison.Ordinal))
                return text;

            var time = seconds > 0
                ? LocalizedFormatting.Duration(TimeSpan.FromSeconds(seconds), LocaleService.CurrentCulture)
                : LocalizedFormatting.Missing;
            return Format(text, time);
        }

        /// <summary>
        /// Writes the screen rects (pixels) of the panel's visible surfaces (Build button, construction
        /// chip, tray with its close button, placement bar, cancel confirm, message strip) into
        /// <paramref name="into"/> and returns how many. The HUD keeps its world labels clear of them.
        /// Allocates nothing.
        /// </summary>
        public int CollectSurfaces(Rect[] into)
        {
            if (into == null || !_placed)
                return 0;

            var n = 0;
            // The Build button counts with its whole touch area, not only its plate.
            if (_entry != null && _entry.gameObject.activeSelf && n < into.Length)
                into[n++] = _metrics.Entry;
            n = AddSurface(into, n, _chip);
            n = AddSurface(into, n, _tray);
            n = AddSurface(into, n, _bar);
            n = AddSurface(into, n, _confirm);
            n = AddSurface(into, n, _message);
            return n;
        }

        int AddSurface(Rect[] into, int n, RectTransform rect)
        {
            if (n >= into.Length || rect == null || !rect.gameObject.activeSelf)
                return n;

            into[n] = ScreenRect(rect);
            return n + 1;
        }

        /// <summary>"Depot bonus 15% → 17%", both as the backend states them; empty when the structure leaves it alone.</summary>
        internal static string BonusText(string key, int fromBps, int toBps, CultureInfo culture)
        {
            var template = Lookup(key);
            var change = BonusChange(fromBps, toBps, culture);
            return change.Length == 0 || template.Length == 0 ? string.Empty : Format(template, change);
        }

        /// <summary>Whether a structure changes the bonus at all, so its card has a bonus line.</summary>
        internal static bool ShowsBonus(FacilityBuildDepotBonus bonus)
        {
            return bonus.HasValue && (bonus.StandardFrom != bonus.StandardTo || bonus.ColdFrom != bonus.ColdTo);
        }

        /// <summary>"15% → 17%"; empty when the structure leaves this bonus alone.</summary>
        internal static string BonusChange(int fromBps, int toBps, CultureInfo culture)
        {
            return fromBps == toBps ? string.Empty : BonusPercent(fromBps, culture) + " → " + BonusPercent(toBps, culture);
        }

        /// <summary>A whole percent without decimals, anything finer with the two it needs: never rounded to another bonus.</summary>
        static string BonusPercent(int bps, CultureInfo culture)
        {
            return LocalizedFormatting.Percent(bps / 10000.0, culture, bps % 100 == 0 ? 0 : 2);
        }

        internal static string EffectText(FacilityBuildEffect effect, FacilityBuildOption option, CultureInfo culture)
        {
            var template = Lookup(FacilityBuildTypes.EffectKey(effect.Id));
            if (template.Length == 0)
                return string.Empty;
            // A yes/no effect ("Cold room"): the line has no number.
            if (effect.Id == FacilityBuildTypes.EffectColdRoom)
                return template;

            string value;
            if (effect.Id == FacilityBuildTypes.EffectFeePerLoadBonus)
                value = MapDeliveryResult.MoneyText(effect.Value, option.Currency, option.Scale, culture);
            else
                value = long.TryParse(effect.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var count)
                    ? count.ToString("N0", culture)
                    : LocalizedFormatting.Missing;
            return Format(template, value);
        }

        static string StructureName(string structureType)
        {
            var key = FacilityBuildTypes.NameKey(structureType);
            var text = key.Length > 0 ? Lookup(key) : string.Empty;
            return text.Length > 0 ? text : LocalizedFormatting.Missing;
        }

        /// <summary>A share in basis points as a whole percent ("50%", "%50", "50 %"); display only.</summary>
        internal static string Percent(int basisPoints, CultureInfo culture)
        {
            var bps = Mathf.Clamp(basisPoints, 0, 10000);
            return LocalizedFormatting.Percent(bps / 10000.0, culture, 0);
        }

        /// <summary>The template with its one {0} filled in; the template unchanged if it is malformed.</summary>
        internal static string Format(string template, string value)
        {
            if (string.IsNullOrEmpty(template))
                return string.Empty;

            try
            {
                return string.Format(LocaleService.CurrentCulture, template, value ?? string.Empty);
            }
            catch (FormatException)
            {
                return template;
            }
        }

        static string Lookup(string key)
        {
            return FacilityHud.Lookup(OpsContent.Table, key);
        }

        static bool Same(FacilityBuildOption a, FacilityBuildOption b)
        {
            if (a.NextOrdinal != b.NextOrdinal
                || a.Scale != b.Scale
                || a.DurationMs != b.DurationMs
                || a.RequiredLevel != b.RequiredLevel
                || a.Width != b.Width
                || a.Height != b.Height
                || a.Locked != b.Locked
                || a.LimitReached != b.LimitReached
                || !a.DepotBonus.Equals(b.DepotBonus)
                || !string.Equals(a.StructureType, b.StructureType, StringComparison.Ordinal)
                || !string.Equals(a.PriceMinor, b.PriceMinor, StringComparison.Ordinal)
                || !string.Equals(a.Currency, b.Currency, StringComparison.Ordinal))
                return false;

            var ea = a.Effects;
            var eb = b.Effects;
            var na = ea != null ? ea.Length : 0;
            var nb = eb != null ? eb.Length : 0;
            if (na != nb)
                return false;
            for (var i = 0; i < na; i++)
            {
                if (!string.Equals(ea[i].Id, eb[i].Id, StringComparison.Ordinal)
                    || !string.Equals(ea[i].Value, eb[i].Value, StringComparison.Ordinal))
                    return false;
            }

            return true;
        }

        // ---- Building ----

        /// <summary>Canvas units per point on the screen the game runs on, before the first <see cref="Apply"/>.</summary>
        internal static float ScreenUnit()
        {
            var scale = ShellFrameLayout.CanvasScale(Screen.width, Screen.height);
            return Mathf.Max(0.01f, UiScale.Unit(Screen.height, scale < 0.0001f ? 1f : scale));
        }

        void Build()
        {
            if (_built)
                return;

            _built = true;
            if (_unit <= 0f)
                _unit = ScreenUnit();
            var u = _unit;
            _builtUnit = u;
            var root = (RectTransform)transform;

            // No primary button on the Facility screen: Build is a secondary button, the primary one is "Place".
            _entry = UiButtons.Secondary(root, EntryName, u);
            AddIconLabel(_entry, UiIcons.Add, u, out _entryIcon, out _entryLabel);
            _entry.onClick.AddListener(() => OpenList());

            _chip = Glass(root, ChipName, u, UiMetrics.RadiusChip, false);
            _chipIcon = Icon(_chip, "Icon", UiIcons.Warehouse, UiMetrics.IconRow, MapHudPalette.InkSecondary, u);
            _chipTitle = Line(_chip, "Title", UiType.Label, u);
            _chipValue = Line(_chip, "Value", UiType.Body, u);
            _chipCancel = UiButtons.Secondary(_chip, "Cancel", u);
            _chipCancelLabel = ButtonLabel(_chipCancel);
            _chipCancel.onClick.AddListener(() => OpenCancelConfirm());
            // Claiming a finished build is the one real main action here, so it gets the amber button.
            _chipClaim = UiButtons.Primary(_chip, "Claim", u);
            _chipClaimLabel = ButtonLabel(_chipClaim);
            _chipClaim.onClick.AddListener(() => Claim());
            _chipClaim.gameObject.SetActive(false);

            // The strip's glass is a child, so the strip's own "Line" is its text.
            _message = OverlayWidgets.Node(root, MessageName);
            var messageGlass = UiGlass.Chip(_message, "Glass", u, UiMetrics.RadiusStatus, out var messageFill);
            messageFill.raycastTarget = false;
            OverlayWidgets.Stretch(messageGlass);
            _messageLine = Line(_message, "Line", UiType.Secondary, u);
            _messageLine.alignment = TextAnchor.MiddleCenter;
            // The busy line with its remaining time can take two lines.
            _messageLine.horizontalOverflow = HorizontalWrapMode.Wrap;
            _messageLine.verticalOverflow = VerticalWrapMode.Truncate;

            _entry.gameObject.SetActive(false);
            _chip.gameObject.SetActive(false);
            _message.gameObject.SetActive(false);
            if (!MakesSurfacesOnDemand)
                EnsureSurfaces();
        }

        /// <summary>
        /// The button kit takes its sizes when a button is made, so everything is made again when the screen's
        /// scale changes (a resize; never during play on a phone). What the panel shows is kept.
        /// </summary>
        void Rebuild()
        {
            var surfaces = _surfacesBuilt;
            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    child.transform.SetParent(null, false);
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }

            for (var i = 0; i < _cards.Length; i++)
                _cards[i] = null;
            _built = false;
            _surfacesBuilt = false;
            _shownConstruction = false;
            _shownSeconds = -1;
            _shownValidity = (FacilityPlacementValidity)(-1);
            _messageMode = (FacilityBuildPanelMode)(-1);
            _writtenKey = string.Empty;
            _writtenSeconds = -1;
            Build();
            if (surfaces)
                EnsureSurfaces();
        }

        /// <summary>
        /// Makes the tray, the placement bar and the cancel confirm (once), under the message strip, laid out for
        /// the current screen. Their labels are written by the next refresh.
        /// </summary>
        void EnsureSurfaces()
        {
            if (_surfacesBuilt || !_built)
                return;

            _surfacesBuilt = true;
            var root = (RectTransform)transform;
            var u = _unit;

            _tray = Glass(root, TrayName, u, UiMetrics.RadiusPanel, true);
            _header = new FacilityPanelHeader(_tray, false, u);
            _header.Close.onClick.AddListener(() => CloseList());
            _header.StaffTab.onClick.AddListener(() => StaffAsked?.Invoke());
            _trayEmpty = Line(_tray, "Empty", UiType.Secondary, u);
            _trayEmpty.alignment = TextAnchor.MiddleCenter;
            for (var i = 0; i < _cards.Length; i++)
            {
                var index = i;
                _cards[i] = MakeCard(_tray, "Card" + i, u, () => Select(index));
            }

            _bar = Glass(root, BarName, u, UiMetrics.RadiusPanel, false);
            _barPip = Dot(_bar, "Pip", MapHudPalette.InkMuted, u);
            _barName = Line(_bar, "Name", UiType.Label, u);
            _barValidity = Line(_bar, "Validity", UiType.Body, u);
            _cancel = UiButtons.Secondary(_bar, "Cancel", u);
            _cancelLabel = ButtonLabel(_cancel);
            _cancel.onClick.AddListener(() => CancelPlacement());
            _place = UiButtons.Primary(_bar, "Place", u);
            _placeLabel = ButtonLabel(_place);
            _place.onClick.AddListener(() => ConfirmPlacement());

            var blocker = OverlayWidgets.Image(root, "ConfirmBlocker", MapHudPalette.Veil, false, true);
            _blocker = blocker.rectTransform;
            _confirm = Glass(root, ConfirmName, u, UiMetrics.RadiusPanel, true);
            // Nothing of the yard shows through the question.
            var confirmBack = MapHudPalette.Glass;
            confirmBack.a = 1f;
            UiGlass.Plate(_confirm, "Back", confirmBack, UiMetrics.RadiusPanel, u, false).transform.SetSiblingIndex(1);
            _confirmTitle = Line(_confirm, "Title", UiType.PanelTitle, u);
            _confirmBody = Line(_confirm, "Body", UiType.Secondary, u);
            _confirmBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _confirmBody.verticalOverflow = VerticalWrapMode.Truncate;
            _confirmBody.alignment = TextAnchor.UpperLeft;
            _confirmAd = UiButtons.Secondary(_confirm, "Ad", u);
            _confirmAdLabel = ButtonLabel(_confirmAd);
            _confirmAd.onClick.AddListener(() => ConfirmCancelWithAd());
            _confirmNote = Line(_confirm, "Note", UiType.Label, u);
            _confirmAd.gameObject.SetActive(UiFeatures.RewardedAds);
            _confirmNote.gameObject.SetActive(UiFeatures.RewardedAds);
            _confirmKeep = UiButtons.Secondary(_confirm, "Keep", u);
            _confirmKeepLabel = ButtonLabel(_confirmKeep);
            _confirmKeep.onClick.AddListener(() => KeepBuilding());
            // Cancelling a construction cannot be taken back: the kit's irreversible secondary button.
            _confirmCancel = UiButtons.Secondary(_confirm, "Cancel", u, true);
            _confirmCancelLabel = ButtonLabel(_confirmCancel);
            _confirmCancel.onClick.AddListener(() => ConfirmCancel());

            _tray.gameObject.SetActive(false);
            // Opens like the staff's half (Effects quality Low: at once). Added while hidden: making it is not opening it.
            _trayFade = UiPanelFade.Attach(_tray.gameObject);
            _bar.gameObject.SetActive(false);
            _blocker.gameObject.SetActive(false);
            _confirm.gameObject.SetActive(false);
            // The message strip stays the last child: it shows over the tray and the bar.
            _message.SetAsLastSibling();
            PlaceSurfaces();
            _messageMode = (FacilityBuildPanelMode)(-1);
            _copyDirty = true;
            _dirty = true;
        }

        static Card MakeCard(Transform parent, string name, float unit, Action onTap)
        {
            var card = new Card { View = new FacilityPictureCard(parent, name, unit) };
            card.Rect = card.View.Rect;
            card.DemoPlate = FacilityPictureCard.Plate(card.Rect, "DemoPlate", unit);
            card.Demo = Line(card.DemoPlate.transform, "Demo", UiType.Badge, unit);
            card.Demo.alignment = TextAnchor.MiddleCenter;
            card.TimePlate = FacilityPictureCard.Plate(card.Rect, "TimePlate", unit);
            card.TimeIcon = Icon(card.TimePlate.transform, "Clock", UiIcons.Duration, UiMetrics.IconInline, MapHudPalette.InkSecondary, unit);
            card.Time = Line(card.TimePlate.transform, "Time", UiType.BadgeStrong, unit);
            card.Name = Line(card.Rect, "Name", UiType.CardTitleStrong, unit);
            card.ChipPlate = OverlayWidgets.Image(card.Rect, "NumberPlate", MapHudPalette.CyanFill, false, false);
            UiShapes.Round(card.ChipPlate, UiShapes.Fill(), UiMetrics.RadiusBadge * unit);
            card.Chip = Line(card.ChipPlate.transform, "Number", UiType.BadgeStrong, unit);
            card.Chip.color = MapHudPalette.Cyan;
            card.Chip.alignment = TextAnchor.MiddleCenter;
            card.Level = Line(card.Rect, "Level", UiType.Label, unit);
            card.LevelTag = UiLevelTag.For(card.Level);
            for (var i = 0; i < CardLines; i++)
            {
                card.LineIcons[i] = Icon(card.Rect, "EffectIcon" + i, UiIcons.Market, UiMetrics.IconInline, MapHudPalette.Cyan, unit);
                card.Lines[i] = Line(card.Rect, "Effect" + i, UiType.Secondary, unit);
            }

            // The price is a cost, never a reward: it stands on the one button that spends it.
            card.Button = new FacilityPriceButton(card.Rect, "Build", unit, onTap);
            card.Rect.gameObject.SetActive(false);
            return card;
        }

        // ---- Placement ----

        void PlaceAll()
        {
            if (!_placed)
                return;

            var m = _metrics;
            var u = _unit;
            var scale = m.CanvasScale;
            var pad = UiMetrics.PanelPad * u;

            FitButton(_entry, m.Entry, default);
            CentreIconLabel(_entryIcon, _entryLabel, u);

            // Construction chip.
            Place(_chip, m.Chip);
            FitButton(_chipCancel, m.ChipButton, m.Chip);
            FitButton(_chipClaim, m.ChipButton, m.Chip);
            var chipH = m.Chip.height / scale;
            var chipIcon = UiMetrics.IconRow * u;
            Box(_chipIcon.rectTransform, pad, (chipH - chipIcon) * 0.5f, chipIcon, chipIcon);
            var chipLeft = pad + chipIcon + UiMetrics.GapCards * u;
            var chipRight = (m.Chip.xMax - m.ChipButton.xMin) / scale + UiMetrics.GapCards * u;
            var titleH = UiType.Label.LineHeight(u);
            var valueH = UiType.Body.LineHeight(u);
            var chipTop = Mathf.Max(0f, (chipH - titleH - valueH) * 0.5f);
            Row(_chipTitle.rectTransform, chipLeft, chipRight, chipTop, titleH);
            Row(_chipValue.rectTransform, chipLeft, chipRight, chipTop + titleH, valueH);

            // Message strip (moved per mode in PresentMessage).
            Place(_message, m.MessageOverBottom);
            var line = _messageLine.rectTransform;
            line.anchorMin = Vector2.zero;
            line.anchorMax = Vector2.one;
            line.pivot = new Vector2(0.5f, 0.5f);
            line.offsetMin = new Vector2(pad, 0f);
            line.offsetMax = new Vector2(-pad, 0f);

            PlaceSurfaces();
        }

        /// <summary>Lays out the tray, the placement bar and the cancel confirm, once they exist.</summary>
        void PlaceSurfaces()
        {
            if (!_placed || !_surfacesBuilt)
                return;

            var m = _metrics;
            var u = _unit;
            var scale = m.CanvasScale;

            // Tray.
            Place(_tray, m.Tray);
            _header.Layout(m.Shared, scale);
            PlaceIn(_trayEmpty.rectTransform, m.CardArea, m.Tray);
            for (var i = 0; i < _cards.Length; i++)
                LayoutCard(_cards[i], m.Card(i));

            // Placement bar: a status dot, the structure's name over where it can go, then the two buttons.
            Place(_bar, m.Bar);
            var status = m.BarStatus;
            var dot = UiMetrics.StatusDot * u;
            var statusX = (status.x - m.Bar.x) / scale + UiMetrics.GapIcon * u;
            var statusY = (status.y - m.Bar.y) / scale;
            var statusH = status.height / scale;
            var nameH = UiType.Label.LineHeight(u);
            var validityH = UiType.Body.LineHeight(u);
            var blockY = statusY + (statusH - nameH - validityH) * 0.5f;
            var textX = statusX + dot + UiMetrics.GapCards * u;
            var textW = Mathf.Max(0f, (status.xMax - m.Bar.x) / scale - textX);
            Box(_barName.rectTransform, textX, blockY + validityH, textW, nameH);
            Box(_barValidity.rectTransform, textX, blockY, textW, validityH);
            Box(_barPip.rectTransform, statusX, blockY + (validityH - dot) * 0.5f, dot, dot);
            FitButton(_cancel, m.BarCancel, m.Bar);
            FitButton(_place, m.BarPlace, m.Bar);

            // Confirm.
            Place(_blocker, m.Frame);
            Place(_confirm, m.Confirm);
            PlaceIn(_confirmTitle.rectTransform, m.ConfirmTitle, m.Confirm);
            PlaceIn(_confirmBody.rectTransform, m.ConfirmBody, m.Confirm);
            FitButton(_confirmAd, m.ConfirmAd, m.Confirm);
            PlaceIn(_confirmNote.rectTransform, m.ConfirmNote, m.Confirm);
            FitButton(_confirmKeep, m.ConfirmKeep, m.Confirm);
            FitButton(_confirmCancel, m.ConfirmCancel, m.Confirm);
        }

        void LayoutCard(Card card, Rect screen)
        {
            var m = _metrics;
            var u = _unit;
            PlaceCentred(card.Rect, screen, m.Tray);
            var width = screen.width / m.CanvasScale / u;
            var height = screen.height / m.CanvasScale / u;
            card.View.Layout(Mathf.Min(FacilityBuildLayout.CardPicturePoints, width), height, true, CardFadeFrom);

            // The button fills the card's foot beside the picture; its touch area is 44 pt high.
            var left = FacilityBuildLayout.CardTextPoints;
            card.Button.Layout(left, FacilityBuildLayout.CardPadPoints, width - left - FacilityBuildLayout.CardRightPoints);
            LayoutCardTexts(card);
        }

        /// <summary>Writes a card's words into their places; run again whenever they change, as the badges hug them.</summary>
        void LayoutCardTexts(Card card)
        {
            if (!_placed || !card.Has)
                return;

            var u = _unit;
            var size = card.Rect.sizeDelta;
            var height = size.y;
            var pad = FacilityBuildLayout.CardPadPoints;
            var left = FacilityBuildLayout.CardTextPoints;
            var right = size.x / u - FacilityBuildLayout.CardRightPoints;
            var room = right - left;
            const float inset = 6f;

            // On the picture: the demo mark at its top, the build time at its foot.
            var most = FacilityBuildLayout.CardPicturePoints - pad;
            Show(card.DemoPlate.gameObject, card.Demo.text.Length > 0);
            if (card.Demo.text.Length > 0)
            {
                var w = Mathf.Min(most, MapTextFit.Width(card.Demo, card.Demo.text) / u + inset * 2f + 1f);
                FacilityPictureCard.Put(card.DemoPlate.rectTransform, height, pad, pad, w, UiMetrics.BadgeHeight, u);
                OverlayWidgets.Stretch(card.Demo.rectTransform);
            }

            Show(card.TimePlate.gameObject, card.TimeText.Length > 0);
            if (card.TimeText.Length > 0)
            {
                var h = FacilityBuildLayout.CardTimePoints;
                var icon = UiMetrics.IconInline;
                var text = Mathf.Min(most - inset * 2f - icon - UiMetrics.GapIcon, MapTextFit.Width(card.Time, card.TimeText) / u + 1f);
                FacilityPictureCard.Put(card.TimePlate.rectTransform, height, pad, height / u - pad - h, text + inset * 2f + icon + UiMetrics.GapIcon, h, u);
                Box(card.TimeIcon.rectTransform, inset * u, (h - icon) * 0.5f * u, icon * u, icon * u);
                Box(card.Time.rectTransform, (inset + icon + UiMetrics.GapIcon) * u, 0f, text * u, h * u);
                Fit(card.Time, card.TimeText, UiType.BadgeStrong);
            }

            // The name, and at its right which ramp it becomes or the level that opens it.
            var title = FacilityBuildLayout.CardTitlePoints;
            var end = right;
            Show(card.ChipPlate.gameObject, card.ChipText.Length > 0);
            Show(card.Level.gameObject, card.Locked);
            if (card.Locked)
            {
                var w = Mathf.Min(room, card.LevelTag.Width(card.StatusText, u) / u);
                card.LevelTag.Place(card.StatusText, (right - w) * u, pad * u, title * u, w * u, u);
                end = right - w - UiMetrics.GapCards;
            }
            else
            {
                card.LevelTag.Hide();
                if (card.ChipText.Length > 0)
                {
                    card.Chip.text = card.ChipText;
                    var w = Mathf.Min(room * 0.5f, MapTextFit.Width(card.Chip, card.ChipText) / u + inset * 2f + 1f);
                    FacilityPictureCard.Put(card.ChipPlate.rectTransform, height, right - w, pad + (title - UiMetrics.BadgeHeight) * 0.5f, w, UiMetrics.BadgeHeight, u);
                    OverlayWidgets.Stretch(card.Chip.rectTransform);
                    end = right - w - UiMetrics.GapCards;
                }
            }

            FacilityPictureCard.Put(card.Name.rectTransform, height, left, pad, Mathf.Max(0f, end - left), title, u);
            Fit(card.Name, card.FootprintText.Length == 0 ? card.NameText : card.NameText + " " + card.FootprintText, UiType.CardTitleStrong);

            var row = FacilityBuildLayout.CardRowPoints;
            var top = pad + title + 1f;
            for (var i = 0; i < CardLines; i++)
            {
                var on = i < card.LineCount;
                var icon = on ? card.LineIconNames[i] : null;
                Show(card.Lines[i].gameObject, on);
                Show(card.LineIcons[i].gameObject, icon != null);
                if (!on)
                    continue;
                var x = left;
                if (icon != null)
                {
                    card.LineIcons[i].sprite = UiIcons.Get(icon);
                    card.LineIcons[i].enabled = card.LineIcons[i].sprite != null;
                    FacilityPictureCard.Put(card.LineIcons[i].rectTransform, height, x, top + (row - UiMetrics.IconInline) * 0.5f, UiMetrics.IconInline, UiMetrics.IconInline, u);
                    x += UiMetrics.IconInline + UiMetrics.GapCards;
                }

                FacilityPictureCard.Put(card.Lines[i].rectTransform, height, x, top, right - x, row, u);
                Fit(card.Lines[i], card.LineRich[i], UiType.Secondary);
                // Colours are marks inside the text: a line that has to be cut is cut without them.
                if (card.Lines[i].text != card.LineRich[i])
                    Fit(card.Lines[i], card.LineTexts[i], UiType.Secondary);
                top += row;
            }
        }

        /// <summary>One line at its own size, a little smaller where the room is short, cut only when even that is too long.</summary>
        void Fit(Text label, string text, UiTextStyle style)
        {
            MapTextFit.Line(label, text, style.FontSize(_unit), Mathf.RoundToInt(UiType.MinPoints * _unit));
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>
        /// Puts a kit button on the rect the layout gives it. That rect is the touch area (44 pt or more);
        /// the button's plate keeps the kit's own height (36 pt secondary, 43 pt primary, 30 pt icon box),
        /// centred in it, and its invisible touch area fills the rest.
        /// </summary>
        void FitButton(Button button, Rect screen, Rect parent)
        {
            var scale = _metrics.CanvasScale;
            var u = _unit;
            var face = button.GetComponent<UiButtonFace>();
            var width = screen.width / scale;
            float height;
            switch (face.Kind)
            {
                case UiButtonKind.Primary:
                    height = UiMetrics.PrimaryHeight * u;
                    break;
                case UiButtonKind.Icon:
                    height = UiMetrics.IconButtonBox * u;
                    width = height;
                    break;
                default:
                    height = UiMetrics.SecondaryHeight * u;
                    break;
            }

            var rect = (RectTransform)button.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, Mathf.Min(height, screen.height / scale));
            rect.anchoredPosition = new Vector2((screen.center.x - parent.x) / scale, (screen.center.y - parent.y) / scale);
            face.FitTouch();
        }

        /// <summary>Places a child by its screen rect about its middle, so a press can shrink it in place.</summary>
        void PlaceCentred(RectTransform rect, Rect screen, Rect parent)
        {
            var scale = _metrics.CanvasScale;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2((screen.center.x - parent.x) / scale, (screen.center.y - parent.y) / scale);
            rect.sizeDelta = new Vector2(screen.width / scale, screen.height / scale);
        }

        static void Box(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, width), Mathf.Max(0f, height));
        }

        void Place(RectTransform rect, Rect screen)
        {
            var scale = _metrics.CanvasScale;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(screen.x / scale, screen.y / scale);
            rect.sizeDelta = new Vector2(screen.width / scale, screen.height / scale);
        }

        /// <summary>Places a child by its screen rect, relative to its parent's screen rect.</summary>
        void PlaceIn(RectTransform rect, Rect screen, Rect parent)
        {
            var scale = _metrics.CanvasScale;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2((screen.x - parent.x) / scale, (screen.y - parent.y) / scale);
            rect.sizeDelta = new Vector2(screen.width / scale, screen.height / scale);
        }

        /// <summary>
        /// The screen rect of one of the panel's placed rects (each is anchored at its parent's
        /// bottom left), for the layout and touch-target checks.
        /// </summary>
        internal Rect ScreenRect(RectTransform rect)
        {
            if (rect == null || !_placed)
                return default;

            var scale = _metrics.CanvasScale;
            var position = Vector2.zero;
            var item = rect;
            while (item != null && item != transform)
            {
                position += item.anchoredPosition - Vector2.Scale(item.pivot, item.sizeDelta);
                item = item.parent as RectTransform;
            }

            return new Rect(position.x * scale, position.y * scale, rect.sizeDelta.x * scale, rect.sizeDelta.y * scale);
        }

        /// <summary>The screen rect that takes a kit button's touches: its plate grown to 44 pt each way.</summary>
        internal Rect TouchRect(Button button)
        {
            if (button == null || !_placed)
                return default;

            var rect = ScreenRect((RectTransform)button.transform);
            var touch = UiButtons.TouchSize(button) * _metrics.CanvasScale;
            return new Rect(rect.center.x - touch.x * 0.5f, rect.center.y - touch.y * 0.5f, touch.x, touch.y);
        }

        // ---- Small helpers ----

        static void Show(GameObject item, bool on)
        {
            if (item != null && item.activeSelf != on)
                item.SetActive(on);
        }

        static bool Active(Component item)
        {
            return item != null && item.gameObject.activeSelf;
        }

        static string TextOf(Text text)
        {
            return text != null && text.gameObject.activeInHierarchy ? text.text : string.Empty;
        }

        string CardText(int index, Func<Card, string> pick)
        {
            if (index < 0 || index >= _cards.Length || _cards[index] == null || !_cards[index].Rect.gameObject.activeSelf)
                return string.Empty;

            return pick(_cards[index]) ?? string.Empty;
        }

        /// <summary>A kit button on or off (off: dimmed, takes no tap).</summary>
        static void SetInteractable(Button button, bool on)
        {
            if (button == null)
                return;

            if (!button.TryGetComponent<UiButtonFace>(out var face))
            {
                if (button.interactable != on)
                    button.interactable = on;
                return;
            }

            if (on && face.State != UiButtonState.Normal)
                face.Enable();
            else if (!on && face.State != UiButtonState.Disabled)
                face.Disable(null);
        }

        internal static void ClipLine(Text text)
        {
            if (text == null || string.IsNullOrEmpty(text.text))
                return;

            var width = text.rectTransform.rect.width;
            if (width > 8f)
                text.text = MapManagementLayout.ClipLine(text, text.text, width);
        }

        void Listen()
        {
            if (_listening)
                return;

            LocalizationSettings.SelectedLocaleChanged += OnLocale;
            _listening = true;
        }

        void Unlisten()
        {
            if (!_listening)
                return;

            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
            _listening = false;
        }

        void OnLocale(Locale locale)
        {
            _copyDirty = true;
            _dirty = true;
            _writtenKey = string.Empty;
            if (this != null && isActiveAndEnabled)
                Refresh();
        }

        static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        /// <summary>A full-width row placed from the top of its parent, with left and right insets.</summary>
        static void Row(RectTransform rect, float left, float right, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.offsetMin = new Vector2(left, -(top + height));
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>
        /// A glass surface that takes touches, so taps on it never reach the facility gestures: the panel's own
        /// (tray, confirm) or the lighter chip (construction chip, placement bar, message).
        /// </summary>
        static RectTransform Glass(Transform parent, string name, float unit, float radiusPoints, bool panel)
        {
            var rect = panel
                ? UiGlass.Panel(parent, name, unit, radiusPoints, out var fill)
                : UiGlass.Chip(parent, name, unit, radiusPoints, out fill);
            // As full as the staff panel beside it: the yard's trucks and arrows do not show through the text.
            if (panel)
                fill.color = FacilityStaffPanel.PanelGlass;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            return rect;
        }

        static Text ButtonLabel(Button button)
        {
            return button.GetComponent<UiButtonFace>().Label;
        }

        /// <summary>
        /// An icon and a label inside a secondary button's face, kept centred as one group by
        /// <see cref="CentreIconLabel"/>. The face dims them with itself when the button is off.
        /// </summary>
        internal static void AddIconLabel(Button button, string icon, float unit, out Image glyph, out Text label)
        {
            var face = button.GetComponent<UiButtonFace>().Face;
            glyph = UiGlass.Icon(face, "Icon", icon, UiMetrics.IconRow, MapHudPalette.Ink, unit);
            glyph.enabled = glyph.sprite != null;
            label = UiGlass.Label(face, "Label", UiType.ButtonSecondary, unit);
        }

        internal static void CentreIconLabel(Image glyph, Text label, float unit)
        {
            if (glyph == null || label == null)
                return;

            var icon = glyph.enabled ? UiMetrics.IconRow * unit : 0f;
            var gap = glyph.enabled ? UiMetrics.GapIcon * unit : 0f;
            var width = label.preferredWidth;
            var start = -(icon + gap + width) * 0.5f;
            var centre = new Vector2(0.5f, 0.5f);
            var glyphRect = glyph.rectTransform;
            glyphRect.anchorMin = centre;
            glyphRect.anchorMax = centre;
            glyphRect.pivot = new Vector2(0f, 0.5f);
            glyphRect.anchoredPosition = new Vector2(start, 0f);
            var rect = label.rectTransform;
            rect.anchorMin = centre;
            rect.anchorMax = centre;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, UiType.ButtonSecondary.LineHeight(unit));
            rect.anchoredPosition = new Vector2(start + icon + gap, 0f);
        }

        static Image Icon(Transform parent, string name, string icon, float sizePoints, Color color, float unit)
        {
            var image = UiGlass.Icon(parent, name, icon, sizePoints, color, unit);
            image.enabled = image.sprite != null;
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            return image;
        }

        /// <summary>The 6 pt status dot.</summary>
        static Image Dot(Transform parent, string name, Color color, float unit)
        {
            var image = OverlayWidgets.Image(parent, name, color, false, false);
            UiShapes.Round(image, UiShapes.Fill(), UiMetrics.StatusDot * 0.5f * unit);
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            return image;
        }

        static Text Line(Transform parent, string name, UiTextStyle style, float unit)
        {
            var text = UiGlass.Label(parent, name, style, unit);
            text.resizeTextForBestFit = false;
            return text;
        }
    }
}
