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
    /// "Welcome back, Founder!": a player of the first game sees it once, after first setup and before the headquarters
    /// screen (<see cref="AppFirstRun"/>). The reward was already paid with the company's economy; the card only says so,
    /// with the server's amount (<see cref="FounderWelcome"/>), and sends nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FounderWelcomeCard : MonoBehaviour
    {
        public const string ObjectName = "FounderWelcomeCard";

        const float PlainWidth = 380f;

        /// <summary>With its picture the card is wider: the badge stands beside the title and the amounts.</summary>
        const float PaintedWidth = 440f;
        const float PictureSize = 84f;
        const float Pad = 16f;
        const float TitleHeight = 24f;
        const float AmountHeight = 36f;
        const float GoldNoteHeight = 16f;

        static readonly UiTextStyle AmountStyle = new UiTextStyle(28f, 34f, true, MapHudPalette.Amber);
        static FounderWelcomeCard _shown;

        RectTransform _card;
        Text _title;
        RectTransform _demoPlate;
        Text _demo;
        Text _amount;
        RawImage _goldSign;
        Text _gold;
        Text _goldNote;
        Image _picture;
        Text _body;
        Button _start;
        float _unit;
        bool _built;
        bool _dirty;
        int _width;
        int _height;

        public static bool AnyOpen => _shown != null && _shown.gameObject.activeInHierarchy;
        public Button StartButton => _start;
        public string TitleText => _title.text;
        public string AmountText => _amount.text;
        public string BodyText => _body.text;
        public string GoldText => _gold.text;

        /// <summary>What the Gold is for, under the amounts; empty when the server gave none.</summary>
        public string GoldNoteText => _goldNote.text;
        internal RectTransform CardRect => _card;
        internal Text Body => _body;
        internal Text[] Texts => GetComponentsInChildren<Text>(false);

        /// <summary>Opens the card on <paramref name="root"/> (a screen's root); null for a player who is no founder.</summary>
        public static FounderWelcomeCard Open(RectTransform root)
        {
            if (root == null || !FounderWelcome.TryGet(out _))
                return null;
            var found = root.Find(ObjectName);
            var card = found != null ? found.GetComponent<FounderWelcomeCard>() : null;
            if (card == null)
            {
                var item = new GameObject(ObjectName, typeof(RectTransform));
                ShellWidgets.Mark(item);
                item.SetActive(false);
                item.transform.SetParent(root, false);
                OverlayWidgets.Stretch((RectTransform)item.transform);
                card = item.AddComponent<FounderWelcomeCard>();
            }

            _shown = card;
            card.Fit(Screen.width, Screen.height);
            card.transform.SetAsLastSibling();
            card.gameObject.SetActive(true);
            card.Paint();
            return card;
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
        }

        void OnEnable()
        {
            LocalizationSettings.SelectedLocaleChanged += OnLocale;
        }

        void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
            if (_shown == this)
                _shown = null;
        }

        void OnLocale(Locale locale)
        {
            _dirty = true;
        }

        void Update()
        {
            if (Screen.width != _width || Screen.height != _height)
            {
                Fit(Screen.width, Screen.height);
                _dirty = true;
            }

            // Signed out under it, or its screen came back: the first run decides again.
            if (_shown != this || !FounderWelcome.TryGet(out _))
                gameObject.SetActive(false);
            else if (_dirty)
                Paint();
        }

        void Close()
        {
            FounderWelcome.MarkSeen();
            gameObject.SetActive(false);
        }

        internal void Paint()
        {
            _dirty = false;
            if (!FounderWelcome.TryGet(out var founder))
                return;
            var money = MapDeliveryResult.MoneyText(founder.AmountMinor, founder.Currency, founder.Scale, LocaleService.CurrentCulture);
            _title.text = Line(OpsContent.FounderTitle);
            _demo.text = FounderWelcome.Demo ? Line(OpsContent.FacilityDemo) : "";
            _demoPlate.gameObject.SetActive(_demo.text.Length > 0);
            _amount.text = money;
            // The Gold is the server's too; without it the card says what it said before.
            _gold.text = founder.Gold > 0 ? MapPackCopy.Gold(founder.Gold) : "";
            _goldSign.gameObject.SetActive(_gold.text.Length > 0);
            _goldNote.text = _gold.text.Length > 0 ? Line(OpsContent.FounderGold) : "";
            _body.text = OverlayWidgets.Format(Line(OpsContent.FounderBody), _gold.text.Length > 0 ? money + ", " + _gold.text : money);
            var start = _start.GetComponent<UiButtonFace>();
            start.Enable();
            start.Label.text = Line(OpsContent.FounderStart);
            Layout();
            // The tables may still be loading: written again next frame.
            _dirty = _title.text.Length == 0;
        }

        static string Line(string key)
        {
            return FacilityHud.Lookup(OpsContent.Table, key);
        }

        void Layout()
        {
            const float icon = UiMetrics.IconTitle;
            var painted = _picture.sprite != null;
            var full = painted ? PaintedWidth : PlainWidth;
            var inner = full - Pad * 2f;
            var left = painted ? Pad + PictureSize + 14f : Pad;
            var mark = (RectTransform)_card.Find("Icon");
            mark.gameObject.SetActive(!painted);
            Set(mark, Pad, Pad, icon, icon);
            _picture.gameObject.SetActive(painted);
            Set(_picture.rectTransform, Pad, Pad, PictureSize, PictureSize);
            var titleX = painted ? left : Pad + icon + UiMetrics.Edge;
            var badge = _demoPlate.gameObject.activeSelf ? _demo.preferredWidth / _unit + UiMetrics.GapCards * 2f : 0f;
            Set(_demoPlate, full - Pad - badge, Pad + (TitleHeight - UiMetrics.BadgeHeight) * 0.5f, badge, UiMetrics.BadgeHeight);
            Set(_title.rectTransform, titleX, Pad, full - Pad - badge - titleX - (badge > 0f ? UiMetrics.Edge : 0f), TitleHeight);
            var y = Pad + TitleHeight + 6f;
            if (_gold.text.Length > 0)
            {
                // "15.000 LGC  [bar] 50 Altın" on one line.
                const float sign = 30f;
                const float apart = 16f + sign + 6f;
                var room = full - Pad - left;
                // Beside the picture the two amounts share a shorter line: both step down together, never one alone.
                for (var size = AmountStyle.Size; size >= 20f; size--)
                {
                    _amount.fontSize = _gold.fontSize = Mathf.RoundToInt(size * _unit);
                    if ((_amount.preferredWidth + _gold.preferredWidth) / _unit + apart + 2f <= room)
                        break;
                }

                var moneyWidth = Mathf.Ceil(_amount.preferredWidth / _unit) + 1f;
                Set(_amount.rectTransform, left, y, moneyWidth, AmountHeight);
                var x = left + moneyWidth + 16f;
                Set(_goldSign.rectTransform, x, y + (AmountHeight - sign) * 0.5f, sign, sign);
                x += sign + 6f;
                Set(_gold.rectTransform, x, y, full - Pad - x, AmountHeight);
            }
            else
            {
                Set(_amount.rectTransform, left, y, full - Pad - left, AmountHeight);
            }

            y += AmountHeight + 2f;
            _goldNote.gameObject.SetActive(_goldNote.text.Length > 0);
            if (_goldNote.text.Length > 0)
            {
                Set(_goldNote.rectTransform, left, y, full - Pad - left, GoldNoteHeight);
                y += GoldNoteHeight + 6f;
            }

            y = Mathf.Max(y + 2f, painted ? Pad + PictureSize + 10f : 0f);
            Set(_body.rectTransform, Pad, y, inner, 17f);
            var bodyHeight = Mathf.Ceil(_body.preferredHeight / _unit) + 2f;
            Set(_body.rectTransform, Pad, y, inner, bodyHeight);
            y += bodyHeight + 12f;
            Set((RectTransform)_start.transform, Pad, y, inner, UiMetrics.ActionHeight);
            UiButtons.FillHeight(_start);
            _card.sizeDelta = new Vector2(full * _unit, (y + UiMetrics.ActionHeight + Pad) * _unit);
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
            UiGlass.Icon(_card, "Icon", UiIcons.SpeedPremium, UiMetrics.IconTitle, MapHudPalette.Cyan, u);
            _title = UiGlass.Label(_card, "Title", UiType.PanelTitle, u);
            _title.alignment = TextAnchor.MiddleLeft;
            _demoPlate = UiGlass.Badge(_card, "DemoPlate", u, out _);
            _demo = UiGlass.Label(_demoPlate, "Demo", UiType.Badge, u);
            _demo.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(_demo.rectTransform);
            _amount = UiGlass.Label(_card, "Amount", AmountStyle, u);
            _amount.alignment = TextAnchor.MiddleLeft;
            _goldSign = MapPackWidgets.Gold(_card, "GoldSign", 0f, 0f, 30f, u);
            _gold = UiGlass.Label(_card, "Gold", AmountStyle, u);
            _gold.alignment = TextAnchor.MiddleLeft;
            _goldNote = UiGlass.Label(_card, "GoldNote", UiType.Secondary, u);
            _goldNote.color = MapHudPalette.Ink;
            _picture = OverlayWidgets.Image(_card, "BadgePicture", Color.white, false, false);
            _picture.sprite = UiPictures.Get(UiPictures.FounderBadge);
            _picture.preserveAspect = true;
            _body = UiGlass.Label(_card, "Body", UiType.Body, u);
            _body.alignment = TextAnchor.UpperLeft;
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.verticalOverflow = VerticalWrapMode.Overflow;
            _start = UiButtons.Primary(_card, "Start", u);
            _start.onClick.AddListener(Close);
        }
    }
}
