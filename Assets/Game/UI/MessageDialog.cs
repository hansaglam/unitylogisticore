using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The frame of the game's short questions and messages (27 Dec): one glass card in the middle of the safe area, an
    /// icon and a title, what it says, and its buttons in the kit's own faces. It may open with a painted picture along its
    /// top. Laid out in design points and only as tall as its text, so nothing is cut in German and nothing is stretched on
    /// a large screen. Built again when the screen's scale changes; the dialog keeps its own state and paints it back.
    /// </summary>
    [DisallowMultipleComponent]
    public abstract class MessageDialog : MonoBehaviour
    {
        internal const float Pad = 18f;
        internal const float Gap = 10f;
        const float TitleGap = 8f;
        const float SideInset = 8f;
        const float Margin = 8f;

        RectTransform _card;
        Text _title;
        Image _icon;
        RectTransform _pictureWindow;
        RawImage _side;
        string _painted;
        float _unit;
        float _wide;
        Vector2Int _screen;
        Rect _safe;
        bool _placing;

        internal RectTransform CardRect => _card;
        internal float Unit => _unit;
        internal bool Built => _card != null;
        internal Image Backdrop => GetComponent<Image>();
        internal Text[] Texts => GetComponentsInChildren<Text>(false);
        protected Text Title => _title;
        protected RectTransform Card => _card;

        protected abstract string Named { get; }
        protected virtual float Width => 420f;
        protected virtual string TitleIcon => string.Empty;
        protected virtual Color TitleIconColor => MapHudPalette.Cyan;

        /// <summary>The picture along the card's top (a <see cref="FleetPictures"/> name); empty for none.</summary>
        protected virtual string TopPicture => string.Empty;
        protected virtual float PictureHeight => 96f;

        /// <summary>A picture that fills the card's left side instead (the welcome); empty for none.</summary>
        protected virtual string SidePicture => string.Empty;
        protected virtual float SideWidth => 236f;

        /// <summary>What the side picture is cut round, 0–1 from its left.</summary>
        protected virtual float SideFocus => 0.5f;

        /// <summary>At the screen's top instead of its middle: a card with a field leaves the keyboard its room.</summary>
        protected virtual bool AtTop => false;

        /// <summary>What the title leaves free at its right (a close button stands there).</summary>
        protected virtual float TitleRight => Pad;
        protected virtual Color Behind => OverlayWidgets.PanelBackdrop;

        /// <summary>Makes the rows under the title on <see cref="Card"/>, at <see cref="Unit"/>.</summary>
        protected abstract void BuildRows();

        /// <summary>Writes every text in the current language and sets the buttons' state.</summary>
        protected abstract void Write();

        /// <summary>Places what stands above the title, from <paramref name="y"/> points down (the welcome's name).</summary>
        protected virtual float Above(float y) => y;

        /// <summary>Places the rows from <paramref name="y"/> points down; returns where the last one ends.</summary>
        protected abstract float Stack(float y);

        /// <summary>Where the words begin, right of a side picture.</summary>
        protected float Left => SidePicture.Length > 0 ? SideInset + Side + Pad : Pad;
        protected float Inner => _wide - Left - Pad;

        /// <summary>The card's width on this screen, in points.</summary>
        protected float Wide => _wide;

        /// <summary>A narrower card takes the room from its picture first.</summary>
        float Side => Mathf.Max(96f, SideWidth - (Width - _wide));

        /// <summary>Shows the card on the current screen.</summary>
        protected void Open()
        {
            transform.SetAsLastSibling();
            Fit(Screen.width, Screen.height, Screen.safeArea);
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
        }

        /// <summary>Lays the card out for a screen (the game's own while playing; tests give theirs).</summary>
        internal void Fit(float width, float height, Rect safe)
        {
            _screen = new Vector2Int(Mathf.RoundToInt(width), Mathf.RoundToInt(height));
            _safe = safe.width > 1f && safe.height > 1f ? safe : new Rect(0f, 0f, width, height);
            var scale = CanvasScale();
            var point = Application.isPlaying ? UiScale.Screen(height) : UiScale.Factor(height);
            var unit = Mathf.Max(0.01f, point / scale);
            // A squarer screen (a 4:3 tablet) is not as wide for its height: the card gets narrower, never smaller to touch.
            var wide = Mathf.Min(Width, _safe.width / (unit * scale) - Margin * 2f);
            if (_card == null || Mathf.Abs(unit - _unit) > 0.0005f || Mathf.Abs(wide - _wide) > 0.5f)
            {
                _unit = unit;
                _wide = wide;
                Build();
            }

            Paint();
        }

        float CanvasScale()
        {
            var canvas = GetComponentInParent<Canvas>(true);
            return canvas != null && canvas.rootCanvas.scaleFactor > 0.0001f ? canvas.rootCanvas.scaleFactor : 1f;
        }

        protected virtual void LateUpdate()
        {
            if (_card == null)
                return;
            if (_screen.x != Screen.width || _screen.y != Screen.height || (Application.isPlaying && _safe != Screen.safeArea))
                Fit(Screen.width, Screen.height, Screen.safeArea);
            else if (_painted != LocaleService.CurrentCode || _title.text.Length == 0)
                Paint();
        }

        /// <summary>Writes the copy and lays the card out round it.</summary>
        protected void Paint()
        {
            if (_card == null || _placing)
                return;
            _placing = true;
            _painted = LocaleService.LoadedCode(OpsContent.Table);
            Write();
            var y = 0f;
            if (_pictureWindow != null)
                y = PictureHeight - Pad + 12f;
            y = Above(y + Pad);
            var left = Left;
            if (_icon != null)
            {
                Put(_icon.rectTransform, left, y - 1f, UiMetrics.IconTitle, UiMetrics.IconTitle);
                left += UiMetrics.IconTitle + UiMetrics.Edge;
            }

            y = Words(_title, y, left, TitleRight) + TitleGap;
            y = Stack(y) + Pad;
            PlaceSide(y);
            var scale = CanvasScale();
            _card.sizeDelta = new Vector2(_wide * _unit, y * _unit);
            var centre = _safe.center;
            if (AtTop)
                centre.y = _safe.yMax - (Margin + y * 0.5f) * _unit * scale;
            _card.anchoredPosition = (centre - new Vector2(_screen.x, _screen.y) * 0.5f) / scale;
            _placing = false;
        }

        void PlaceSide(float cardHeight)
        {
            if (_side == null)
                return;
            var height = cardHeight - SideInset * 2f;
            Put((RectTransform)_side.transform.parent, SideInset, SideInset, Side, height);
            Put(_side.rectTransform, 0f, 0f, Side, height);
            var wide = Mathf.Min(1f, Side / height * _side.texture.height / _side.texture.width);
            var tall = Mathf.Min(1f, height / Side * _side.texture.width / _side.texture.height);
            _side.uvRect = new Rect(Mathf.Clamp(SideFocus - wide * 0.5f, 0f, 1f - wide), (1f - tall) * 0.5f, wide, tall);
        }

        /// <summary>A wrapped text from <paramref name="y"/>, as tall as it needs; returns where it ends (an empty one takes no room).</summary>
        protected float Words(Text text, float y) => Words(text, y, Left, Pad);

        float Words(Text text, float y, float left, float right = Pad)
        {
            if (text.text.Length == 0)
            {
                Put(text.rectTransform, left, y, _wide - left - right, 0f);
                return y;
            }

            Put(text.rectTransform, left, y, _wide - left - right, 16f);
            var height = Mathf.Ceil(text.preferredHeight / _unit);
            Put(text.rectTransform, left, y, _wide - left - right, height);
            return y + height;
        }

        /// <summary>Two buttons beside each other, the same width; a hidden one leaves its room to the other.</summary>
        protected float Pair(Button left, Button right, float y)
        {
            var both = left.gameObject.activeSelf && right.gameObject.activeSelf;
            var each = both ? (Inner - Gap) * 0.5f : Inner;
            PutButton(left, Left, y, each);
            PutButton(right, both ? Left + each + Gap : Left, y, each);
            return y + UiMetrics.ActionHeight;
        }

        protected float Full(Button button, float y)
        {
            PutButton(button, Left, y, Inner);
            return y + UiMetrics.ActionHeight;
        }

        void PutButton(Button button, float x, float y, float width)
        {
            Put((RectTransform)button.transform, x, y, width, UiMetrics.ActionHeight);
            UiButtons.FillHeight(button);
        }

        protected void Put(RectTransform rect, float x, float y, float width, float height)
        {
            MapPackWidgets.Put(rect, x, y, width, height, _unit);
        }

        protected Text Line(string name, UiTextStyle style)
        {
            var text = UiGlass.Label(_card, name, style, _unit);
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        /// <summary>Enables a button or dims it; a busy one turns its spinner.</summary>
        internal static void Ready(Button button, bool on)
        {
            var face = button.GetComponent<UiButtonFace>();
            if (on)
                face.Enable();
            else
                face.Disable(string.Empty);
        }

        internal static Text Label(Button button) => button.GetComponent<UiButtonFace>().Label;

        void Build()
        {
            var root = (RectTransform)transform;
            OverlayWidgets.Stretch(root);
            var backdrop = GetComponent<Image>();
            backdrop.color = Behind;
            backdrop.raycastTarget = true;
            UiPanelFade.Attach(gameObject);
            if (_card != null)
            {
                var old = _card.gameObject;
                old.SetActive(false);
                old.name += "(old)";
                if (Application.isPlaying)
                    Destroy(old);
                else
                    DestroyImmediate(old);
            }

            _card = UiGlass.Panel(root, Named, _unit, out var fill);
            fill.color = OverlayWidgets.OpaqueCard;
            fill.raycastTarget = true;
            _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0.5f, 0.5f);
            MapPanelCover.Mark(_card);
            _pictureWindow = null;
            if (TopPicture.Length > 0)
            {
                var texture = FleetPictures.Get(TopPicture);
                if (texture != null)
                {
                    _pictureWindow = MapPackWidgets.Window(_card, "Picture", 1f, 1f, _wide - 2f, PictureHeight + UiMetrics.RadiusPanel, UiMetrics.RadiusPanel - 1f, OverlayWidgets.OpaqueCard, _unit);
                    var picture = MapPackWidgets.Picture(_pictureWindow, "Painting", texture, 0f, 0f, _wide - 2f, PictureHeight, 0.5f, 0.5f, _unit);
                    picture.uvRect = FleetPictures.Band(TopPicture, (_wide - 2f) / PictureHeight);
                    MapPackWidgets.Fade(_pictureWindow, OverlayWidgets.OpaqueCard, 0f, PictureHeight - 40f, _wide - 2f, 40f, _unit);
                }
            }

            _side = null;
            if (SidePicture.Length > 0)
            {
                var texture = FleetPictures.Get(SidePicture);
                if (texture != null)
                {
                    var window = MapPackWidgets.Window(_card, "Side", SideInset, SideInset, Side, 100f, UiMetrics.RadiusCard, OverlayWidgets.OpaqueCard, _unit);
                    _side = MapPackWidgets.Picture(window, "Painting", texture, 0f, 0f, Side, 100f, SideFocus, 0.5f, _unit);
                }
            }

            _icon = TitleIcon.Length > 0 ? UiGlass.Icon(_card, "Icon", TitleIcon, UiMetrics.IconTitle, TitleIconColor, _unit) : null;
            _title = Line("Title", UiType.PanelTitle);
            BuildRows();
        }
    }
}
