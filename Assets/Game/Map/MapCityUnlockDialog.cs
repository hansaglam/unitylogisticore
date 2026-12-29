using System;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>What the unlock dialog says after a refusal; pure, so the outcome's copy is tested without the engine.</summary>
    public enum MapCityUnlockRefusal
    {
        /// <summary>The city is open after all (another device, an earlier tap): read the state again and close.</summary>
        AlreadyOpen = 0,
        Level = 1,
        Funds = 2,
        Offline = 3,
        Failed = 4,
        Gold = 5
    }

    public static class MapCityUnlockCopy
    {
        /// <summary>The backend's refusal as the dialog's one line; the backend decided, the client only names it.</summary>
        public static MapCityUnlockRefusal Refusal(MapCityCommandOutcome outcome)
        {
            switch (outcome.DetailsCode)
            {
                case "CITY_ALREADY_OPEN":
                    return MapCityUnlockRefusal.AlreadyOpen;
                case "LEVEL_TOO_LOW":
                    return MapCityUnlockRefusal.Level;
                case "INSUFFICIENT_FUNDS":
                    return MapCityUnlockRefusal.Funds;
                case "INSUFFICIENT_GOLD":
                    return MapCityUnlockRefusal.Gold;
            }

            return outcome.LiveHold || outcome.Fault == ClientCallableFault.NetworkUnavailable
                || outcome.Fault == ClientCallableFault.Timeout || outcome.Fault == ClientCallableFault.ServerUnavailable
                ? MapCityUnlockRefusal.Offline
                : MapCityUnlockRefusal.Failed;
        }

        /// <summary>
        /// A locked city on the city panel: true only when the backend's city state has arrived and says the city is
        /// not open. No read, a fixture with the city open, or an unknown city leave the panel as before.
        /// </summary>
        public static bool IsLocked(MapCitySnapshot cities, string cityId, out ClientCityTerms terms)
        {
            terms = default;
            return !string.IsNullOrEmpty(cityId) && cities.TryGet(cityId, out terms) && !terms.Open;
        }

        /// <summary>
        /// Plan "Arayüz" (yil-sonu-plani.md): below the city's level the panel shows the disabled "opens at level N"
        /// instead of "Unlock", and no dialog. Only with the backend's trusted level: no read (or a level of 0) leaves
        /// "Unlock", and the backend still refuses LEVEL_TOO_LOW. Both numbers are the backend's.
        /// </summary>
        public static bool BelowLevel(bool trustedEconomy, int playerLevel, int requiredLevel)
        {
            return trustedEconomy && playerLevel > 0 && requiredLevel > playerLevel;
        }

        /// <summary>
        /// Ş11 (contract §9): the first-delivery bonus a job's card names: the destination's only (owner decision,
        /// 21 Dec: the backend pays it for delivering into the city, never for leaving it), when the backend's city
        /// state lists an amount for an open city that has not been paid yet. The amount is the read's; whether it is
        /// paid is the backend's decision at the claim (a legacy offer gets none), so the card says "first delivery
        /// only". False when there is nothing to name: a job that only leaves a bonus city has no line and no mark.
        /// </summary>
        public static bool FirstDeliveryBonus(MapCitySnapshot cities, string destinationCityId, out string cityId, out string bonusMinor)
        {
            if (Unpaid(cities, destinationCityId, out bonusMinor))
            {
                cityId = MapCities.Canonical(destinationCityId);
                return true;
            }

            cityId = string.Empty;
            return false;
        }

        static bool Unpaid(MapCitySnapshot cities, string id, out string bonusMinor)
        {
            bonusMinor = string.Empty;
            if (string.IsNullOrEmpty(id) || !cities.TryGet(id, out var terms))
                return false;
            if (!terms.Open || !terms.HasFirstDeliveryBonus || terms.FirstDeliveryBonusPaid)
                return false;
            bonusMinor = terms.FirstDeliveryBonusMinor;
            return true;
        }
    }

    /// <summary>
    /// Ş10 city unlock: the confirmation (price from the backend's city state, the first-delivery bonus when it has
    /// one), one <c>unlockCity</c> per Confirm (<see cref="MapCityCommands"/>: never retried, behind LIVE_HOLD), and
    /// the celebration card. After an unlock the city state and the balance are read again: the client never opens
    /// a city or subtracts a price itself. A refusal keeps the dialog open with one line.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapCityUnlockDialog : MonoBehaviour
    {
        public const string ObjectName = "CityUnlockDialog";
        public const string YesName = "CityUnlockYes";
        public const string NoName = "CityUnlockNo";
        public const string AdName = "CityUnlockAd";

        public enum Phase
        {
            Confirming = 0,
            Sending = 1,
            Done = 2
        }

        const float Pad = 10f;
        const float TitleHeight = 26f;
        const float BodyLeast = 20f;
        const float StatusHeight = 18f;
        const float Gap = 6f;
        const float BadgeSize = 40f;

        /// <summary>The done card's picture of the city, along its top; the badge stands in its faded foot.</summary>
        const float PictureHeight = 136f;
        const float PictureFade = 64f;
        const float DoneLead = PictureHeight + 12f;

        /// <summary>Test seam: the command. The game sends <see cref="MapCityCommands.UnlockCity"/>.</summary>
        internal Action<string, Action<MapCityCommandOutcome>> Send = MapCityCommands.UnlockCity;

        /// <summary>
        /// Test seam: opening with Gold (unlockCity <c>payWith:"gold"</c>). The game sends <see cref="MapCityCommands.UnlockCityWithGold"/>;
        /// without a Gold wallet the dialog never opens for Gold.
        /// </summary>
        internal Action<string, Action<MapCityCommandOutcome>> SendGold = MapCityCommands.UnlockCityWithGold;

        /// <summary>Test seam: opening at half price with the number of a watched ad. The game sends <see cref="MapCityCommands.UnlockCityWithAd"/>.</summary>
        internal Action<string, string, Action<MapCityCommandOutcome>> SendAd = MapCityCommands.UnlockCityWithAd;

        /// <summary>Test seam: the Effects quality the celebration reads (the game: Settings → Effects).</summary>
        internal Func<FacilityEffectsQuality> Quality;

        RectTransform _card;
        Text _title;
        Text _body;
        Text _status;
        UiLevelTag _statusTag;
        bool _levelRefused;
        Button _yes;
        Image _cardFill;
        Image _badge;
        RectTransform _picture;
        string _pictured = string.Empty;
        UiCelebration _celebration;
        FacilityEffectsSettings _effects;
        Button _no;
        Button _ad;
        bool _adRunning;
        // From the tap on the ad's button until its answer: the wait shows on that button.
        bool _adWay;
        bool _built;
        Phase _phase;
        string _cityId = string.Empty;
        ClientCityTerms _terms;
        bool _byGold;
        string _currency = "LGC";
        int _scale = 2;
        string _statusLine = string.Empty;
        string _painted = string.Empty;
        Vector2Int _fitted;

        public Phase Current => _phase;
        public bool IsOpen => gameObject.activeSelf;
        public string CityId => _cityId;
        public string TitleText => _title != null ? _title.text : string.Empty;
        public string BodyText => _body != null ? _body.text : string.Empty;
        public string StatusText => _status != null ? _status.text : string.Empty;
        public string YesText => Label(_yes);
        public string NoText => Label(_no);
        public Button Yes => _yes;
        public Button No => _no;

        /// <summary>"Watch an ad: open for half": only while an ad can be watched, or one watched before still waits.</summary>
        public Button Ad => _ad;
        public string AdText => _ad != null && _ad.gameObject.activeSelf ? Label(_ad) : string.Empty;
        internal RectTransform CardRect => _card;
        internal Image CardFill => _cardFill;
        internal Image Badge => _badge;

        /// <summary>The opened city's own picture on the done card; null when the city has none.</summary>
        internal RectTransform Picture => _picture;
        internal UiCelebration Celebration => _celebration;

        /// <summary>Opens the confirmation for a locked city of the backend's city state; false when it is not locked.</summary>
        public static MapCityUnlockDialog Open(Transform anchor, string cityId, bool byGold = false)
        {
            var cities = MapCityStore.Current;
            if (!MapCityUnlockCopy.IsLocked(cities, cityId, out var terms) || !terms.HasPrice)
                return null;
            // The level is the LGC price's alone (CITY_UNLOCK_CONTRACT).
            if (byGold ? !MapPackShopStore.Current.SellsCities : MapCityUnlockCopy.BelowLevel(MapCompanyStore.HasTrusted, MapCompanyStore.Economy.Level, terms.RequiredLevel))
                return null;
            var dialog = AccountOverlay.FindOrCreate<MapCityUnlockDialog>(anchor, ObjectName);
            if (dialog == null)
                return null;
            dialog._cityId = cityId;
            dialog._byGold = byGold;
            dialog._terms = terms;
            dialog._currency = cities.State != null ? cities.State.Currency : "LGC";
            dialog._scale = cities.State != null ? cities.State.Scale : 2;
            dialog.Show();
            return dialog;
        }

        void Show()
        {
            BuildIfNeeded();
            _phase = Phase.Confirming;
            _adRunning = false;
            _adWay = false;
            _statusLine = string.Empty;
            _celebration.Stop();
            transform.SetAsLastSibling();
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
            Fit(Screen.width, Screen.height);
            Paint();
        }

        public void Close()
        {
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        /// <summary>Back: nothing is sent.</summary>
        public void Back()
        {
            if (_phase == Phase.Confirming)
                Close();
        }

        /// <summary>Confirm: one unlockCity; in the done card it closes.</summary>
        public void Confirm()
        {
            if (_phase == Phase.Done)
            {
                Close();
                return;
            }

            var send = _byGold ? SendGold : Send;
            if (_phase != Phase.Confirming || send == null)
                return;
            _phase = Phase.Sending;
            _statusLine = string.Empty;
            Paint();
            var cityId = _cityId;
            var terms = _terms;
            send(cityId, outcome => OnSent(cityId, terms, outcome));
        }

        void OnEnable()
        {
            AdRewards.Changed -= OnAds;
            AdRewards.Changed += OnAds;
        }

        void OnDisable()
        {
            AdRewards.Changed -= OnAds;
        }

        void OnAds()
        {
            if (this != null && _built && _phase != Phase.Done)
                Paint();
        }

        bool OffersAd(out AdOffer offer)
        {
            offer = default;
            return !_byGold && _terms.AdPriceMinor.Length > 0 && AdRewards.TryOffer(ClientAdPlacements.CityHalfPrice, out offer);
        }

        /// <summary>The ad (or one watched before), then one unlockCity with its number.</summary>
        public void WatchAd()
        {
            if (_phase != Phase.Confirming || !OffersAd(out _))
                return;
            var cityId = _cityId;
            var terms = _terms;
            _phase = Phase.Sending;
            _adRunning = true;
            _adWay = true;
            _statusLine = string.Empty;
            if (AdRewards.Start(ClientAdPlacements.CityHalfPrice, cityId, number => OnNumber(cityId, terms, number)))
            {
                if (_phase == Phase.Sending)
                    Paint();
                return;
            }

            _phase = Phase.Confirming;
            _adRunning = false;
            _adWay = false;
            Paint();
        }

        void OnNumber(string cityId, ClientCityTerms terms, string number)
        {
            // Closed meanwhile (another screen): nothing is opened unseen, and the number waits on the server.
            if (this == null || !isActiveAndEnabled || !_adRunning || _cityId != cityId)
                return;
            _adRunning = false;
            if (number.Length > 0)
            {
                Paint();
                SendAd(cityId, number, outcome => OnSent(cityId, terms, outcome));
                return;
            }

            _phase = Phase.Confirming;
            _adWay = false;
            _statusLine = Lookup(AdRewards.MessageFor(ClientAdPlacements.CityHalfPrice));
            Paint();
        }

        void OnSent(string cityId, ClientCityTerms terms, MapCityCommandOutcome outcome)
        {
            if (this == null)
                return;
            _adWay = false;
            if (outcome.Ok)
            {
                _phase = Phase.Done;
                _statusLine = string.Empty;
                // MapCityCommands has asked for the city state and the balance again.
                var price = _byGold ? "0" : outcome.Unlock != null && outcome.Unlock.PriceMinor.Length > 0 ? outcome.Unlock.PriceMinor : terms.PriceMinor;
                AppAnalytics.Events.CityUnlocked(cityId, terms.Ring, price, false, _byGold);
                Paint();
                Celebrate();
                return;
            }

            var refusal = MapCityUnlockCopy.Refusal(outcome);
            _levelRefused = refusal == MapCityUnlockRefusal.Level;
            if (refusal == MapCityUnlockRefusal.AlreadyOpen)
            {
                MapCityStateRead.RequestTrustedRefresh();
                Close();
                return;
            }

            _phase = Phase.Confirming;
            switch (refusal)
            {
                case MapCityUnlockRefusal.Level:
                    _statusLine = OverlayWidgets.Format(Lookup(OpsContent.CityUnlockLevel), terms.RequiredLevel.ToString(LocaleService.CurrentCulture));
                    break;
                case MapCityUnlockRefusal.Funds:
                    _statusLine = Lookup(OpsContent.CityUnlockFunds);
                    break;
                case MapCityUnlockRefusal.Gold:
                    _statusLine = Lookup(OpsContent.CityUnlockGoldShort);
                    break;
                case MapCityUnlockRefusal.Offline:
                    _statusLine = Lookup(OpsContent.HqOffline);
                    break;
                default:
                    _statusLine = Lookup(OpsContent.CityUnlockFailed);
                    break;
            }

            Paint();
        }

        /// <summary>
        /// Akış 6: the done card celebrates as a level-up does: the city badge scales in, confetti (by Effects
        /// quality; none on Low), the level-up sound and a short vibration (both on Low too, as the level-up).
        /// </summary>
        void Celebrate()
        {
            var quality = Quality != null ? Quality() : UiFeel.Read(ref _effects);
            _celebration.Play(_card, _badge.rectTransform, quality);
            UiSoundPlayer.Play(this, UiSoundCue.LevelUp);
            UiSoundPlayer.Pulse(this, UiHapticMoment.LevelUp);
        }

        void LateUpdate()
        {
            if (!_built)
                return;
            if (_fitted.x != Screen.width || _fitted.y != Screen.height)
                Fit(Screen.width, Screen.height);
            if (_painted != LocaleService.CurrentCode)
                Paint();
        }

        static string Lookup(string key) => FacilityHud.Lookup(OpsContent.Table, key);

        string CityName => MapCities.TryGet(_cityId, out var city) ? MapCities.Name(city, LocaleService.CurrentCode) : _cityId;

        string Money(string minor) => MapDispatchCopy.Money(minor, _currency, _scale, LocaleService.CurrentCulture);

        void Paint()
        {
            if (!_built)
                return;
            _painted = LocaleService.LoadedCode(OpsContent.Table);
            var name = CityName;
            if (_phase == Phase.Done)
            {
                _title.text = OverlayWidgets.Format(Lookup(OpsContent.CityUnlockDoneTitle), name);
                _title.color = MapHudPalette.Amber;
                _body.text = OverlayWidgets.Format(Lookup(OpsContent.CityUnlockDoneBody), name);
                _status.text = string.Empty;
                Middle(true);
                Hold(_yes, false, true);
                SetLabel(_yes, Lookup(OpsContent.CityUnlockOk));
                _no.gameObject.SetActive(false);
                _ad.gameObject.SetActive(false);
                _badge.gameObject.SetActive(true);
                Fit(Screen.width, Screen.height);
                return;
            }

            _badge.gameObject.SetActive(false);
            Middle(false);
            _title.text = OverlayWidgets.Format(Lookup(OpsContent.CityUnlockTitle), name);
            _title.color = UiType.PanelTitle.Color;
            var shop = MapPackShopStore.Current;
            // Two ways, two prices: each button says its own.
            var offered = OffersAd(out var ad);
            var twoPrices = offered || _adWay;
            var body = _byGold
                ? OverlayWidgets.Format(Lookup(OpsContent.CityGoldBody), MapPackCopy.Gold(shop.CityGoldPrice), MapPackCopy.Gold(shop.GoldBalance))
                : twoPrices ? Lookup(OpsContent.AdCityBody) : OverlayWidgets.Format(Lookup(OpsContent.CityUnlockBody), Money(_terms.PriceMinor));
            if (_terms.HasFirstDeliveryBonus)
                body += " " + OverlayWidgets.Format(Lookup(OpsContent.CityUnlockBonus), Money(_terms.FirstDeliveryBonusMinor));
            _body.text = body;
            _statusTag.Hide();
            _status.text = _phase != Phase.Sending ? _statusLine : _adWay ? string.Empty : Lookup(OpsContent.CityUnlockBusy);
            var free = _phase == Phase.Confirming;
            if (_adWay)
            {
                _ad.GetComponent<UiButtonFace>().Load(Lookup(_adRunning ? AdRewards.BusyKey : OpsContent.CityUnlockBusy));
            }
            else
            {
                Hold(_ad, false, free);
                if (offered)
                    SetLabel(_ad, OverlayWidgets.Format(Lookup(ad.Watched ? OpsContent.AdCityTake : OpsContent.AdCity), Money(_terms.AdPriceMinor)));
            }

            _ad.gameObject.SetActive(twoPrices);
            Hold(_yes, _adWay, free);
            Hold(_no, _adWay, free);
            SetLabel(_yes, twoPrices ? OverlayWidgets.Format(Lookup(OpsContent.AdCityTake), Money(_terms.PriceMinor)) : Lookup(OpsContent.CityUnlockYes));
            SetLabel(_no, Lookup(OpsContent.CityUnlockNo));
            _no.gameObject.SetActive(true);
            // The card is as tall as its words.
            Fit(Screen.width, Screen.height);
        }

        void Middle(bool on)
        {
            _title.alignment = on ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            _body.alignment = on ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
        }

        /// <summary>The done card's picture: the city's banner across the card, melting into it where the badge stands.</summary>
        void PlacePicture(float width, float u)
        {
            var texture = _badge.gameObject.activeSelf ? MapCityBanners.Get(_cityId) : null;
            var key = texture != null ? _cityId + "|" + width.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + u.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
            if (key == _pictured)
                return;
            _pictured = key;
            if (_picture != null)
            {
                _picture.gameObject.SetActive(false);
                if (Application.isPlaying)
                    Destroy(_picture.gameObject);
                else
                    DestroyImmediate(_picture.gameObject);
                _picture = null;
            }

            if (texture == null)
                return;
            var inner = width / u - 2f;
            _picture = MapPackWidgets.Window(_card, "CityPicture", 1f, 1f, inner, PictureHeight + UiMetrics.RadiusPanel, UiMetrics.RadiusPanel - 1f, OverlayWidgets.OpaqueCard, u);
            var painting = MapPackWidgets.Picture(_picture, "Painting", texture, 0f, 0f, inner, PictureHeight, 0.5f, 0.5f, u);
            painting.uvRect = MapCityBanners.Crop(texture.width, texture.height, inner, PictureHeight);
            MapPackWidgets.Fade(_picture, OverlayWidgets.OpaqueCard, 0f, PictureHeight - PictureFade, inner, PictureFade, u);
            // Under the badge and the words.
            _picture.SetSiblingIndex(_badge.transform.GetSiblingIndex());
        }

        /// <summary>While the ad's button waits, the others are drawn as off; without an ad they keep their look, as before.</summary>
        static void Hold(Button button, bool held, bool free)
        {
            var face = button.GetComponent<UiButtonFace>();
            if (held)
            {
                face.Disable(null);
                return;
            }

            face.Enable();
            button.interactable = free;
        }

        static void SetLabel(Button button, string text)
        {
            var face = button != null ? button.GetComponent<UiButtonFace>() : null;
            if (face != null && face.Label != null)
                face.Label.text = text;
        }

        static string Label(Button button)
        {
            var face = button != null ? button.GetComponent<UiButtonFace>() : null;
            return face != null && face.Label != null ? face.Label.text : string.Empty;
        }

        /// <summary>Lays the card out in the middle of the screen (the game calls it on open and when the screen changes; tests call it).</summary>
        public void Fit(float screenWidth, float screenHeight)
        {
            BuildIfNeeded();
            _fitted = new Vector2Int(Mathf.RoundToInt(screenWidth), Mathf.RoundToInt(screenHeight));
            var canvas = GetComponentInParent<Canvas>();
            var scale = canvas != null && canvas.rootCanvas.scaleFactor > 0.0001f ? canvas.rootCanvas.scaleFactor : 1f;
            var point = Application.isPlaying ? UiScale.Screen(screenHeight) : UiScale.Factor(screenHeight);
            var u = point / scale;
            OverlayWidgets.Stretch((RectTransform)transform);
            var width = Mathf.Min(420f * u, screenWidth / scale * 0.8f);
            PlacePicture(width, u);
            // The done card leads with the city's picture and its badge (Akış 6).
            var done = _badge.gameObject.activeSelf;
            var badgeTop = _picture != null ? DoneLead - BadgeSize : Pad;
            var lead = done ? badgeTop + BadgeSize + Gap - Pad : 0f;
            _title.fontSize = UiType.PanelTitle.FontSize(u);
            _body.fontSize = UiType.Body.FontSize(u);
            // As tall as its words, so the card has no empty floor.
            Top(_body.rectTransform, 0f, BodyLeast, u);
            _body.rectTransform.sizeDelta = new Vector2(width - Pad * 2f * u, BodyLeast * u);
            var body = Mathf.Max(BodyLeast, Mathf.Ceil(_body.cachedTextGeneratorForLayout.GetPreferredHeight(_body.text, _body.GetGenerationSettings(new Vector2(width - Pad * 2f * u, 0f))) / _body.pixelsPerUnit / u) + 1f);
            // The line for a refusal or the wait: the done card has neither.
            var status = done ? 0f : StatusHeight;
            var ad = _ad.gameObject.activeSelf ? UiMetrics.ActionHeight + Gap : 0f;
            var height = Pad * 2f + lead + TitleHeight + body + status + Gap + ad + UiMetrics.ActionHeight;
            _card.anchorMin = new Vector2(0.5f, 0.5f);
            _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.pivot = new Vector2(0.5f, 0.5f);
            _card.sizeDelta = new Vector2(width, height * u);
            _card.anchoredPosition = Vector2.zero;
            UiGlass.Refit(_card, UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, u);
            var badge = _badge.rectTransform;
            badge.anchorMin = new Vector2(0.5f, 1f);
            badge.anchorMax = new Vector2(0.5f, 1f);
            badge.pivot = new Vector2(0.5f, 0.5f);
            badge.sizeDelta = new Vector2(BadgeSize * u, BadgeSize * u);
            badge.anchoredPosition = new Vector2(0f, -(badgeTop + BadgeSize * 0.5f) * u);
            Top(_title.rectTransform, Pad + lead, TitleHeight, u);
            Top(_body.rectTransform, Pad + lead + TitleHeight, body, u);
            if (_levelRefused && !done && _phase == Phase.Confirming && _statusLine.Length > 0)
            {
                _statusTag.Place(_statusLine, Pad * u, (Pad + lead + TitleHeight + body) * u, StatusHeight * u, width - Pad * 2f * u, u);
            }
            else
            {
                _statusTag.Hide();
                Top(_status.rectTransform, Pad + lead + TitleHeight + body, StatusHeight, u);
                _status.fontSize = UiType.Label.FontSize(u);
            }

            var buttonsTop = Pad + lead + TitleHeight + body + status + Gap;
            var inner = width / u - Pad * 2f;
            // The buttons' faces are drawn at the unit they are built with: build them at this layout's unit.
            _no = UiButtons.AtUnit(_no, u);
            _yes = UiButtons.AtUnit(_yes, u);
            _ad = UiButtons.AtUnit(_ad, u);
            if (ad > 0f)
            {
                Slot((RectTransform)_ad.transform, Pad, buttonsTop, inner, u);
                UiButtons.FillHeight(_ad);
                buttonsTop += ad;
            }

            if (_no.gameObject.activeSelf)
            {
                var half = (inner - Pad) * 0.5f;
                Slot((RectTransform)_no.transform, Pad, buttonsTop, half, u);
                Slot((RectTransform)_yes.transform, Pad * 2f + half, buttonsTop, half, u);
            }
            else
            {
                Slot((RectTransform)_yes.transform, Pad, buttonsTop, inner, u);
            }

            UiButtons.FillHeight(_no);
            UiButtons.FillHeight(_yes);
        }

        static void Top(RectTransform rect, float top, float height, float u)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(Pad * u, -(top + height) * u);
            rect.offsetMax = new Vector2(-Pad * u, -top * u);
        }

        static void Slot(RectTransform rect, float left, float top, float width, float u)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width * u, UiMetrics.ActionHeight * u);
            rect.anchoredPosition = new Vector2(left * u, -top * u);
        }

        void BuildIfNeeded()
        {
            if (_built)
                return;
            _built = true;
            var root = (RectTransform)transform;
            OverlayWidgets.Stretch(root);
            var dim = GetComponent<Image>();
            if (dim != null)
            {
                dim.color = OverlayWidgets.Dim;
                dim.raycastTarget = true;
            }

            const float u = 1f;
            _card = UiGlass.Panel(root, "Card", u, out var fill);
            MapPanelCover.Mark(_card);
            fill.raycastTarget = true;
            fill.color = OverlayWidgets.OpaqueCard;
            _cardFill = fill;
            _badge = OverlayWidgets.Icon(_card, "CityBadge", UiIcons.City, MapHudPalette.Amber);
            _badge.gameObject.SetActive(false);
            _celebration = UiCelebration.Attach(root);
            _title = UiGlass.Label(_card, "Title", UiType.PanelTitle, u);
            _body = UiGlass.Label(_card, "Body", UiType.Body, u);
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.verticalOverflow = VerticalWrapMode.Truncate;
            _body.alignment = TextAnchor.UpperLeft;
            _status = UiGlass.Label(_card, "Status", UiType.Label, u);
            _status.color = MapHudPalette.Warn;
            _statusTag = UiLevelTag.For(_status);
            _no = UiButtons.Secondary(_card, NoName, u);
            _no.onClick.AddListener(Back);
            _yes = UiButtons.Primary(_card, YesName, u);
            _yes.onClick.AddListener(Confirm);
            _ad = UiButtons.Secondary(_card, AdName, u);
            _ad.onClick.AddListener(WatchAd);
            _ad.gameObject.SetActive(false);
            UiPanelFade.Attach(gameObject);
        }
    }
}
