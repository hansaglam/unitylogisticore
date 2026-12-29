using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// "Your facility earned": what the server says waits, on the return to the game (<see cref="AppMoments"/> opens it when
    /// nothing else has the screen) or from the Facility's button. "Collect" sends one claim (<see cref="OfflineEarnings"/>);
    /// once the server confirms, the amount becomes the paid one and the coins fly to the balance. It shows only the
    /// server's amounts and durations; nothing on it counts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OfflineEarningsCard : MonoBehaviour
    {
        public const string ObjectName = "OfflineEarningsCard";

        /// <summary>The paid amount stays this long, so the coins are seen leaving it.</summary>
        internal const float PaidSeconds = 1.1f;

        /// <summary>The longest the paid card waits for the read that may bring the ad's offer.</summary>
        internal const float OfferSeconds = 3f;

        const float Width = 340f;
        const float Pad = 14f;
        const float TitleHeight = 24f;
        const float AmountHeight = 36f;
        const float RowHeight = 19f;
        const float NoteHeight = 18f;
        const float ButtonGap = 8f;
        const float LaterWidth = 104f;

        /// <summary>The ad's button names its amount; the longest (German, 10,000 LGC) makes the card this wide at most.</summary>
        const float WidestOffer = 400f;
        const float OfferTextPad = 32f;
        const int RowCount = 5;

        static readonly UiTextStyle AmountStyle = new UiTextStyle(28f, 34f, true, MapHudPalette.Amber);
        static OfflineEarningsCard _shown;

        readonly Text[] _names = new Text[RowCount];
        readonly Text[] _values = new Text[RowCount];
        RectTransform _card;
        Text _title;
        RectTransform _demoPlate;
        Text _demo;
        Text _amount;
        Text _note;
        Button _collect;
        Button _later;
        float _unit;
        bool _built;
        bool _dirty;
        bool _paid;

        /// <summary>Collected, and the same amount can come once more for an ad: the card waits for the player.</summary>
        bool _offered;

        // What was collected and the lines it came from: the collected card is written again from them when the screen's
        // size or the language changes (the server's state has moved on by then).
        ClientOfflineEarnings _seen;
        string _gotMinor = "";
        string _gotCurrency = "";
        int _gotScale;
        bool _stale;
        float _wide = Width;
        float _left;
        int _width;
        int _height;

        public static bool AnyOpen => _shown != null && _shown.gameObject.activeInHierarchy;
        public Button CollectButton => _collect;
        public Button LaterButton => _later;
        public string TitleText => _title.text;
        public string AmountText => _amount.text;
        public string NoteText => _note.gameObject.activeSelf ? _note.text : "";
        internal RectTransform CardRect => _card;
        internal Text[] Texts => GetComponentsInChildren<Text>(false);

        internal string RowText(int index)
        {
            return _names[index].gameObject.activeSelf ? _names[index].text + ": " + _values[index].text : "";
        }

        /// <summary>Opens the card on <paramref name="root"/> (a screen's root); null when there is nothing to collect.</summary>
        public static OfflineEarningsCard Open(RectTransform root)
        {
            if (root == null || !OfflineEarnings.Claimable)
                return null;
            var found = root.Find(ObjectName);
            var card = found != null ? found.GetComponent<OfflineEarningsCard>() : null;
            if (card == null)
            {
                var item = new GameObject(ObjectName, typeof(RectTransform));
                ShellWidgets.Mark(item);
                item.SetActive(false);
                item.transform.SetParent(root, false);
                OverlayWidgets.Stretch((RectTransform)item.transform);
                card = item.AddComponent<OfflineEarningsCard>();
            }

            card.Show();
            return card;
        }

        void Show()
        {
            _paid = false;
            _offered = false;
            _seen = null;
            _shown = this;
            OfflineEarnings.CardTaken();
            Fit(Screen.width, Screen.height);
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            Paint();
        }

        /// <summary>Sizes the card for a screen (tests give their own).</summary>
        internal void Fit(float width, float height)
        {
            var scale = MapHudLayout.CanvasScale(width, height);
            var unit = Mathf.Max(0.01f, UiScale.Unit(height, scale < 0.0001f ? 1f : scale));
            _width = Mathf.RoundToInt(width);
            _height = Mathf.RoundToInt(height);
            if (_built && Mathf.Abs(unit - _unit) < 0.0005f)
                return;
            _unit = unit;
            Build();
            _stale = true;
        }

        void OnEnable()
        {
            OfflineEarnings.Changed += OnChanged;
            OfflineEarnings.Collected += OnCollected;
            AdRewards.Changed += OnChanged;
            AdRewards.Paid += OnAdPaid;
            LocalizationSettings.SelectedLocaleChanged += OnLocale;
        }

        void OnDisable()
        {
            OfflineEarnings.Changed -= OnChanged;
            OfflineEarnings.Collected -= OnCollected;
            AdRewards.Changed -= OnChanged;
            AdRewards.Paid -= OnAdPaid;
            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
            // The screen may have gone away under it; Tick then closes it instead of showing it again (the Facility's
            // button stays).
            if (_shown == this)
                _shown = null;
        }

        void OnLocale(Locale locale)
        {
            _dirty = true;
            _stale = true;
        }

        void OnChanged()
        {
            _dirty = true;
        }

        internal void OnCollected(ClientOfflineReceipt receipt)
        {
            Pay(receipt.AmountMinor, receipt.Currency, receipt.Scale, !OfflineEarnings.Demo && AdRewards.MayOffer(ClientAdPlacements.OfflineDouble) ? OfferSeconds : PaidSeconds);
        }

        void OnAdPaid(ClientAdReceipt receipt)
        {
            if (receipt.Placement == ClientAdPlacements.OfflineDouble && _offered)
                Pay(receipt.AmountMinor, receipt.Currency, receipt.Scale, PaidSeconds);
        }

        void Pay(string amountMinor, string currency, int scale, float seconds)
        {
            _paid = true;
            _offered = false;
            _left = seconds;
            _gotMinor = amountMinor;
            _gotCurrency = currency;
            _gotScale = scale;
            _title.text = Line(OpsContent.OfflineCollected);
            _amount.text = Money(amountMinor, currency, scale);
            _note.gameObject.SetActive(false);
            // Paid: nothing left to press, and "Sending" under "Collected" would contradict it. The card closes by itself.
            _collect.gameObject.SetActive(false);
            _later.gameObject.SetActive(false);
            // The coins leave before the balance is read, so the bar keeps its old number until they land.
            var fly = Application.isPlaying ? RewardFly.For(this) : null;
            if (fly != null)
                fly.Launch(_amount.rectTransform, true, false);
        }

        void Update()
        {
            if (Screen.width != _width || Screen.height != _height)
            {
                Fit(Screen.width, Screen.height);
                _dirty = true;
            }

            Tick(Time.unscaledDeltaTime);
        }

        internal void Tick(float seconds)
        {
            if (_shown != this)
            {
                Close();
                return;
            }

            if (_paid && _stale)
                PaintPaid();
            if (_offered)
            {
                if (_dirty)
                    PaintOffer();
                return;
            }

            if (_paid)
            {
                if (_left > PaidSeconds && AdRewards.TryOffer(ClientAdPlacements.OfflineDouble, out _))
                {
                    _offered = true;
                    PaintOffer();
                    return;
                }

                _left -= seconds;
                if (_left <= 0f)
                    Close();
                return;
            }

            if (_dirty)
                Paint();
        }

        internal void Close()
        {
            gameObject.SetActive(false);
        }

        void Collect()
        {
            if (_offered)
                AdRewards.Start(ClientAdPlacements.OfflineDouble);
            else if (!_paid)
                OfflineEarnings.TryClaim();
        }

        /// <summary>The collected card once more, after its parts were built anew or the language changed.</summary>
        void PaintPaid()
        {
            Head(OpsContent.OfflineCollected, Money(_gotMinor, _gotCurrency, _gotScale));
            if (_seen != null)
                Rows(_seen);
            _note.gameObject.SetActive(false);
            _collect.gameObject.SetActive(false);
            _later.gameObject.SetActive(false);
            if (_offered)
                PaintOffer();
            else
                Layout();
            // The tables may still be loading: written again next frame.
            _stale = _title.text.Length == 0;
        }

        /// <summary>The collected card with the ad's offer: the exact amount on the button, and a way out beside it.</summary>
        internal void PaintOffer()
        {
            _dirty = false;
            var busy = AdRewards.BusyWith(ClientAdPlacements.OfflineDouble);
            var message = AdRewards.MessageFor(ClientAdPlacements.OfflineDouble);
            var offers = AdRewards.TryOffer(ClientAdPlacements.OfflineDouble, out var ad);
            if (!busy && !offers && message.Length == 0)
            {
                // Spent already, or the day is over: nothing to offer any more.
                Close();
                return;
            }

            _note.text = busy ? "" : Line(message);
            _note.color = message == OpsContent.AdLate ? MapHudPalette.InkSecondary : MapHudPalette.Warn;
            _note.gameObject.SetActive(_note.text.Length > 0);
            var watch = _collect.GetComponent<UiButtonFace>();
            var close = _later.GetComponent<UiButtonFace>();
            _later.gameObject.SetActive(true);
            _collect.gameObject.SetActive(busy || offers);
            close.Enable();
            close.Label.text = Line(OpsContent.AdClose);
            watch.Enable();
            if (busy)
                watch.Load(Line(AdRewards.BusyKey));
            else if (offers)
                watch.Label.text = OverlayWidgets.Format(Line(ad.Watched ? OpsContent.AdTake : OpsContent.AdWatch), Money(ad.AmountMinor, ad.Currency, ad.Scale));
            Layout();
        }

        internal void Paint()
        {
            _dirty = false;
            var state = OfflineEarnings.Current;
            if (!OfflineEarnings.Claimable && !OfflineEarnings.Busy)
            {
                // Collected elsewhere, or signed out: nothing to offer any more.
                Close();
                return;
            }

            if (state == null)
                return;
            _seen = state;
            _stale = false;
            Head(OpsContent.OfflineTitle, Money(state.ClaimableMinor, state.Currency, state.Scale));
            Rows(state);

            var message = OfflineEarnings.MessageKey;
            var note = message.Length > 0 ? message
                : !state.Capped ? "" : OfflineEarnings.ManagerWouldHelp ? OpsContent.OfflineFullManager : OpsContent.OfflineFull;
            _note.text = Line(note);
            _note.color = message.Length > 0 ? MapHudPalette.Warn : MapHudPalette.InkSecondary;
            _note.gameObject.SetActive(_note.text.Length > 0);

            var collect = _collect.GetComponent<UiButtonFace>();
            var later = _later.GetComponent<UiButtonFace>();
            _collect.gameObject.SetActive(true);
            _later.gameObject.SetActive(true);
            collect.Enable();
            collect.Label.text = Line(OpsContent.OfflineCollect);
            later.Enable();
            later.Label.text = Line(OpsContent.OfflineLater);
            if (OfflineEarnings.Busy)
                collect.Load(Line(OfflineEarnings.BusyKey));
            Layout();
            // The tables may still be loading: written again next frame.
            _dirty = _title.text.Length == 0;
        }

        void Head(string titleKey, string amount)
        {
            _title.text = Line(titleKey);
            _demo.text = OfflineEarnings.Demo ? Line(OpsContent.FacilityDemo) : "";
            _demoPlate.gameObject.SetActive(_demo.text.Length > 0);
            _amount.text = amount;
        }

        void Rows(ClientOfflineEarnings state)
        {
            Row(0, OpsContent.OfflineGross, Money(state.GrossMinor, state.Currency, state.Scale));
            Row(1, OpsContent.OfflineSalaries, "−" + Money(state.SalaryMinor, state.Currency, state.Scale));
            Row(2, state.HasPending ? OpsContent.OfflinePending : "", Money(state.PendingMinor, state.Currency, state.Scale));
            Row(3, OpsContent.OfflineSince, Span(state.Away));
            Row(4, OpsContent.OfflineLimit, Span(state.Cap));
        }

        void Row(int index, string key, string value)
        {
            var show = key.Length > 0;
            _names[index].text = Line(key);
            _values[index].text = value;
            _names[index].gameObject.SetActive(show);
            _values[index].gameObject.SetActive(show);
        }

        static string Money(string minor, string currency, int scale)
        {
            return MapDeliveryResult.MoneyText(minor, currency, scale, LocaleService.CurrentCulture);
        }

        static string Span(TimeSpan span)
        {
            return MapCountdownCopy.Short(span, LocaleService.CurrentCulture, Line);
        }

        static string Line(string key)
        {
            return string.IsNullOrEmpty(key) ? "" : FacilityHud.Lookup(OpsContent.Table, key);
        }

        void Layout()
        {
            // Grows once for the offer and stays: the words on the button change while the ad is on its way.
            if (_offered)
                _wide = Mathf.Clamp(Pad * 2f + LaterWidth + ButtonGap + OfferTextPad + _collect.GetComponent<UiButtonFace>().Label.preferredWidth / _unit, _wide, WidestOffer);
            var wide = _wide;
            var inner = wide - Pad * 2f;
            var icon = UiMetrics.IconTitle;
            Set((RectTransform)_card.Find("Icon"), Pad, Pad, icon, icon);
            var titleX = Pad + icon + UiMetrics.Edge;
            var badge = _demoPlate.gameObject.activeSelf ? _demo.preferredWidth / _unit + UiMetrics.GapCards * 2f : 0f;
            Set(_demoPlate, wide - Pad - badge, Pad + (TitleHeight - UiMetrics.BadgeHeight) * 0.5f, badge, UiMetrics.BadgeHeight);
            Set(_title.rectTransform, titleX, Pad, wide - Pad - badge - titleX, TitleHeight);
            var y = Pad + TitleHeight + 4f;
            Set(_amount.rectTransform, Pad, y, inner, AmountHeight);
            y += AmountHeight + 4f;
            for (var i = 0; i < RowCount; i++)
            {
                if (!_names[i].gameObject.activeSelf)
                    continue;
                Set(_names[i].rectTransform, Pad, y, inner, RowHeight);
                Set(_values[i].rectTransform, Pad, y, inner, RowHeight);
                y += RowHeight;
            }

            if (_note.gameObject.activeSelf)
            {
                Set(_note.rectTransform, Pad, y + 4f, inner, NoteHeight);
                MapTextFit.Line(_note, _note.text, UiType.Secondary.FontSize(_unit), Mathf.RoundToInt(12f * _unit));
                _note.verticalOverflow = VerticalWrapMode.Overflow;
                y += NoteHeight + 4f;
            }

            y += 10f;
            Set((RectTransform)_later.transform, Pad, y, LaterWidth, UiMetrics.ActionHeight);
            UiButtons.FillHeight(_later);
            Set((RectTransform)_collect.transform, Pad + LaterWidth + ButtonGap, y, inner - LaterWidth - ButtonGap, UiMetrics.ActionHeight);
            UiButtons.FillHeight(_collect);
            _card.sizeDelta = new Vector2(wide * _unit, (y + UiMetrics.ActionHeight + Pad) * _unit);
        }

        void Set(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x * _unit, -y * _unit);
            rect.sizeDelta = new Vector2(width * _unit, height * _unit);
        }

        void Build()
        {
            _built = true;
            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var old = transform.GetChild(i).gameObject;
                old.transform.SetParent(null, false);
                if (Application.isPlaying)
                    Destroy(old);
                else
                    DestroyImmediate(old);
            }

            var u = _unit;
            var veil = OverlayWidgets.Image(transform, "Veil", OverlayWidgets.Dim, false, true);
            OverlayWidgets.Stretch(veil.rectTransform);
            _card = UiGlass.Panel(transform, "Card", u, out var fill);
            fill.color = OverlayWidgets.OpaqueCard;
            fill.raycastTarget = true;
            _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0.5f, 0.5f);
            _card.anchoredPosition = Vector2.zero;
            MapPanelCover.Mark(_card);
            UiPanelFade.Attach(_card.gameObject);
            UiGlass.Icon(_card, "Icon", UiIcons.Warehouse, UiMetrics.IconTitle, MapHudPalette.Cyan, u);
            _title = UiGlass.Label(_card, "Title", UiType.PanelTitle, u);
            _title.alignment = TextAnchor.MiddleLeft;
            _demoPlate = UiGlass.Badge(_card, "DemoPlate", u, out _);
            _demo = UiGlass.Label(_demoPlate, "Demo", UiType.Badge, u);
            _demo.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(_demo.rectTransform);
            _amount = UiGlass.Label(_card, "Amount", AmountStyle, u);
            _amount.alignment = TextAnchor.MiddleLeft;
            for (var i = 0; i < RowCount; i++)
            {
                _names[i] = UiGlass.Label(_card, "Name" + i, UiType.Secondary, u);
                _names[i].alignment = TextAnchor.MiddleLeft;
                _values[i] = UiGlass.Label(_card, "Value" + i, UiType.Secondary, u);
                _values[i].alignment = TextAnchor.MiddleRight;
                _values[i].color = MapHudPalette.Ink;
            }

            _note = UiGlass.Label(_card, "Note", UiType.Secondary, u);
            _note.alignment = TextAnchor.MiddleLeft;
            _later = UiButtons.Secondary(_card, "Later", u);
            _later.onClick.AddListener(Close);
            _collect = UiButtons.Primary(_card, "Collect", u);
            _collect.onClick.AddListener(Collect);
        }
    }
}
