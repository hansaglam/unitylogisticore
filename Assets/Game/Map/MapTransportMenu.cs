using System;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// Bottom-left "Transport" control that replaced the map's left rail. The button names the selected
    /// transport mode; tapping it opens Road, Rail, Sea, and Air stacked above it. Only Road is live;
    /// the others show a lock and the coming-soon tag and cannot be pressed. Choosing Road opens the
    /// road deliveries panel, which the rail's Road row used to open.
    /// </summary>
    public sealed class MapTransportMenu
    {
        public const string RootName = "TransportMenu";
        public const string ButtonName = "TransportButton";
        public const string ListName = "TransportList";
        public const int ModeCount = 4;
        public const int Road = 0;

        static readonly string[] ModeIcons =
        {
            UiIcons.Road,
            UiIcons.Train,
            UiIcons.Ship,
            UiIcons.Plane
        };

        static readonly Color Surface = new Color(0.035f, 0.075f, 0.11f, 0.96f);
        static readonly Color Raised = new Color(0.07f, 0.13f, 0.18f, 1f);
        static readonly Color Locked = new Color(1f, 1f, 1f, 0.38f);

        /// <summary>
        /// True when the player has a mode to choose: more than one live mode. While road is the only one (v2.0)
        /// the map shows no transport control (owner, 17 December); it returns with rail.
        /// </summary>
        public static bool HasChoice => LiveModes > 1;

        /// <summary>How many modes are live. Tests pose a second one to see the control.</summary>
        internal static int LiveModes
        {
            get
            {
                if (LiveModesForTests.HasValue)
                    return LiveModesForTests.Value;
                var count = 0;
                for (var i = 0; i < ModeCount; i++)
                {
                    if (IsLive(i))
                        count++;
                }

                return count;
            }
        }

        /// <summary>Test seam: the number of live modes the map is laid out for; null reads <see cref="IsLive"/>.</summary>
        internal static int? LiveModesForTests { get; set; }

        bool _glass;

        /// <summary>Dresses the control as floating glass (the top chips' surface) at <paramref name="unit"/> canvas units per point.</summary>
        internal void DressGlass(float unit)
        {
            if (!Intact)
                return;

            var radius = UiMetrics.RadiusCard;
            if (!_glass)
            {
                _glass = true;
                Glass(_button.transform, radius, unit, MapHudPalette.Glass);
                Glass(_list, radius, unit, MapHudPalette.Glass);
                for (var i = 0; i < ModeCount; i++)
                {
                    var row = _rows[i].GetComponent<Image>();
                    if (IsLive(i))
                    {
                        row.color = MapHudPalette.CardGlass;
                        UiShapes.Round(row, UiShapes.Fill(), UiMetrics.RadiusBadge * unit);
                    }

                    Restyle(_rowLabels[i], IsLive(i), IsLive(i) ? MapHudPalette.Ink : MapHudPalette.InkMuted);
                    Restyle(_rowTags[i], true, MapHudPalette.Cyan);
                    if (_rowIcons[i] != null)
                        _rowIcons[i].color = IsLive(i) ? MapHudPalette.Cyan : MapHudPalette.InkMuted;
                    if (_rowLocks[i] != null)
                        _rowLocks[i].color = MapHudPalette.InkMuted;
                }

                Restyle(_caption, false, MapHudPalette.InkSecondary);
                Restyle(_selected, true, MapHudPalette.Ink);
                _buttonIcon.color = MapHudPalette.Cyan;
                _chevron.color = MapHudPalette.InkSecondary;
            }

            UiGlass.Refit(_button.transform, radius, UiShapes.ChipShadowOffset, UiShapes.ChipShadowBlur, unit);
            UiGlass.Refit(_list, radius, UiShapes.ChipShadowOffset, UiShapes.ChipShadowBlur, unit);
        }

        static void Glass(Transform box, float radius, float unit, Color fill)
        {
            // The box's own image becomes invisible; the glass parts sit under its icon and labels.
            var image = box.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            var top = UiGlass.TopLight(box, MapHudPalette.TopLight, radius, unit);
            top.transform.SetAsFirstSibling();
            var line = UiGlass.Outline(box, MapHudPalette.Line, radius, UiMetrics.LineWidth, unit);
            line.transform.SetAsFirstSibling();
            var plate = UiGlass.Plate(box, "Fill", fill, radius, unit, false);
            plate.transform.SetAsFirstSibling();
            var shadow = UiGlass.Shadow(box, radius, UiShapes.ChipShadowOffset, UiShapes.ChipShadowBlur, MapHudPalette.Shadow, unit);
            shadow.transform.SetAsFirstSibling();
        }

        static void Restyle(Text text, bool semiBold, Color color)
        {
            if (text == null)
                return;
            var font = UiFonts.For(semiBold);
            if (font != null)
                text.font = font;
            text.fontStyle = FontStyle.Normal;
            text.color = color;
        }

        RectTransform _root;
        Button _button;
        Image _buttonIcon;
        Image _chevron;
        Text _caption;
        Text _selected;
        RectTransform _list;
        readonly Button[] _rows = new Button[ModeCount];
        readonly Text[] _rowLabels = new Text[ModeCount];
        readonly Text[] _rowTags = new Text[ModeCount];
        readonly Image[] _rowIcons = new Image[ModeCount];
        readonly Image[] _rowLocks = new Image[ModeCount];
        readonly string[] _modeCopy = new string[ModeCount];
        Action _openRoad;
        bool _open;
        bool _beside;

        public bool Open => _open;

        /// <summary>
        /// True when the map is too short for the list above the button, so it opens to the right.
        /// </summary>
        public bool OpensBeside => _beside;
        public Button Button => _button;
        public RectTransform Root => _root;
        public RectTransform List => _list;
        public int Selected => Road;
        public string SelectedLabel => _selected != null ? _selected.text : string.Empty;

        public Button Row(int index)
        {
            return index >= 0 && index < ModeCount ? _rows[index] : null;
        }

        public static bool IsLive(int index)
        {
            return index == Road;
        }

        public bool Intact => _root != null && _button != null && _list != null && _rows[Road] != null;

        /// <summary>
        /// The button's screen rectangle and, while the list is open, the list's, for the laid-out screen whose safe
        /// area is <paramref name="origin"/> and canvas scale <paramref name="scale"/> (map labels keep clear of
        /// them). False when the menu is hidden. No allocation.
        /// </summary>
        public bool TryScreenRects(Rect origin, float scale, out Rect button, out Rect list)
        {
            button = default;
            list = default;
            if (!Intact || !_root.gameObject.activeInHierarchy)
                return false;

            scale = Mathf.Max(0.0001f, scale);
            var root = _root.anchoredPosition;
            var buttonRect = (RectTransform)_button.transform;
            button = ToScreen(origin, scale, root + buttonRect.anchoredPosition, buttonRect.sizeDelta);
            if (_open)
                list = ToScreen(origin, scale, root + _list.anchoredPosition, _list.sizeDelta);
            return true;
        }

        static Rect ToScreen(Rect origin, float scale, Vector2 position, Vector2 size)
        {
            return new Rect(origin.xMin + position.x * scale, origin.yMin + position.y * scale, size.x * scale, size.y * scale);
        }

        public static MapTransportMenu Build(RectTransform parent, Font font, Action openRoad)
        {
            var menu = new MapTransportMenu { _openRoad = openRoad };
            menu._root = Node(parent, RootName);
            menu._root.anchorMin = Vector2.zero;
            menu._root.anchorMax = Vector2.zero;
            menu._root.pivot = Vector2.zero;

            var button = Box(menu._root, ButtonName, Raised, true);
            menu._button = button.gameObject.AddComponent<Button>();
            menu._button.targetGraphic = button.GetComponent<Image>();
            menu._button.onClick.AddListener(menu.Toggle);
            menu._buttonIcon = Glyph(button, "Icon", UiIcons.Get(UiIcons.Road), MapHudPalette.Accent);
            menu._chevron = Glyph(button, "Chevron", UiIcons.Get(UiIcons.ChevronUp), MapHudPalette.TextMuted);
            menu._caption = Label(button, "Caption", font, FontStyle.Normal, MapHudPalette.TextMuted);
            menu._selected = Label(button, "Selected", font, FontStyle.Bold, MapHudPalette.Text);

            menu._list = Box(menu._root, ListName, Surface, true);
            for (var i = 0; i < ModeCount; i++)
            {
                var live = IsLive(i);
                var row = Box(menu._list, "Mode" + i, live ? Raised : new Color(0f, 0f, 0f, 0f), true);
                var rowButton = row.gameObject.AddComponent<Button>();
                rowButton.targetGraphic = row.GetComponent<Image>();
                rowButton.interactable = live;
                if (live)
                    rowButton.onClick.AddListener(menu.ChooseRoad);
                menu._rows[i] = rowButton;
                menu._rowIcons[i] = Glyph(row, "Icon", UiIcons.Get(ModeIcons[i]), live ? MapHudPalette.Accent : Locked);
                menu._rowLabels[i] = Label(row, "Label", font, live ? FontStyle.Bold : FontStyle.Normal, live ? MapHudPalette.Text : Locked);
                if (!live)
                {
                    menu._rowLocks[i] = Glyph(row, "Lock", UiIcons.Get(UiIcons.Lock), Locked);
                    menu._rowTags[i] = Label(row, "Soon", font, FontStyle.Bold, MapHudPalette.Accent);
                    menu._rowTags[i].alignment = TextAnchor.MiddleRight;
                }
            }

            menu._list.gameObject.SetActive(false);
            return menu;
        }

        public void SetCaption(string value)
        {
            if (_caption != null)
                _caption.text = value ?? string.Empty;
        }

        public void SetModeCopy(int index, string value)
        {
            if (index < 0 || index >= ModeCount)
                return;

            _modeCopy[index] = value ?? string.Empty;
            if (_rowLabels[index] != null)
                _rowLabels[index].text = _modeCopy[index];
            if (index == Selected && _selected != null)
                _selected.text = _modeCopy[index];
        }

        public void SetSoonCopy(string value)
        {
            for (var i = 0; i < ModeCount; i++)
            {
                if (_rowTags[i] != null)
                    _rowTags[i].text = value ?? string.Empty;
            }
        }

        public void Toggle()
        {
            SetOpen(!_open);
        }

        public void Close()
        {
            SetOpen(false);
        }

        public void ChooseRoad()
        {
            SetOpen(false);
            _openRoad?.Invoke();
        }

        void SetOpen(bool open)
        {
            _open = open;
            if (_list != null && _list.gameObject.activeSelf != open)
                _list.gameObject.SetActive(open);
            if (_chevron != null)
                _chevron.sprite = UiIcons.Get(open ? UiIcons.ChevronDown : UiIcons.ChevronUp);
            if (_root != null)
                _root.SetAsLastSibling();
        }

        /// <summary>
        /// Places the control in the viewport's bottom-left corner. Sizes are canvas units derived
        /// from screen pixels, so each row is at least one touch target.
        /// </summary>
        public void Layout(Rect viewport, Rect origin, float scale, float touchPixels, int font, float gapPixels)
        {
            if (!Intact)
                return;

            scale = Mathf.Max(0.0001f, scale);
            var touch = Mathf.Max(touchPixels, 1f) / scale;
            var gap = Mathf.Max(4f, gapPixels / scale);
            var icon = Mathf.Clamp(touch * 0.52f, 16f, 28f);
            var pad = Mathf.Max(8f, touch * 0.22f);
            var captionSize = Mathf.Max(MapTopHud.MinReadableFont, font - 2);
            SetFont(_caption, captionSize);
            SetFont(_selected, font);

            var labelW = 0f;
            for (var i = 0; i < ModeCount; i++)
            {
                SetFont(_rowLabels[i], font);
                SetFont(_rowTags[i], captionSize);
                labelW = Mathf.Max(labelW, Preferred(_rowLabels[i]) + (_rowTags[i] != null ? Preferred(_rowTags[i]) + icon + pad * 2f : 0f));
            }

            var textW = Mathf.Max(Preferred(_caption), Preferred(_selected));
            var buttonW = pad + icon + pad + textW + pad + icon * 0.8f + pad;
            var buttonH = Mathf.Max(touch * 1.2f, captionSize + font + pad * 1.6f);
            var rowH = touch;
            var listW = Mathf.Max(buttonW, pad + icon + pad + labelW + pad);
            var listH = rowH * ModeCount + gap * (ModeCount + 1);

            // Above the button when the map is tall enough; on short phones the list opens to the
            // button's right, bottom-aligned, so it never runs into the header.
            var room = viewport.height / scale - gap * 2f;
            _beside = buttonH + gap + listH > room;
            _root.anchoredPosition = new Vector2((viewport.xMin - origin.xMin) / scale + gap, (viewport.yMin - origin.yMin) / scale + gap);
            _root.sizeDelta = _beside
                ? new Vector2(buttonW + gap + listW, Mathf.Max(buttonH, listH))
                : new Vector2(listW, buttonH + gap + listH);

            Place(_button.transform as RectTransform, 0f, 0f, buttonW, buttonH);
            PlaceGlyph(_buttonIcon, pad, buttonH * 0.5f, icon);
            PlaceGlyph(_chevron, buttonW - pad - icon * 0.8f, buttonH * 0.5f, icon * 0.8f);
            var textX = pad + icon + pad;
            Band(_caption, textX, textW + 2f, buttonH * 0.5f, buttonH * 0.5f);
            Band(_selected, textX, textW + 2f, buttonH * 0.5f, 0f);

            if (_beside)
                Place(_list, buttonW + gap, 0f, listW, listH);
            else
                Place(_list, 0f, buttonH + gap, listW, listH);
            for (var i = 0; i < ModeCount; i++)
            {
                // Road first at the top, then Rail, Sea, Air below it.
                var y = listH - gap - rowH * (i + 1) - gap * i;
                var row = _rows[i].transform as RectTransform;
                Place(row, gap, y, listW - gap * 2f, rowH);
                var rowW = listW - gap * 2f;
                PlaceGlyph(_rowIcons[i], pad, rowH * 0.5f, icon);
                var tagW = _rowTags[i] != null ? Preferred(_rowTags[i]) + 2f : 0f;
                var lockX = rowW - pad - icon;
                if (_rowLocks[i] != null)
                    PlaceGlyph(_rowLocks[i], lockX, rowH * 0.5f, icon * 0.8f);
                if (_rowTags[i] != null)
                    Band(_rowTags[i], lockX - pad * 0.5f - tagW, tagW, rowH, 0f);
                var labelX = pad + icon + pad;
                var labelRight = _rowTags[i] != null ? lockX - pad - tagW : rowW - pad;
                Band(_rowLabels[i], labelX, Mathf.Max(8f, labelRight - labelX), rowH, 0f);
            }
        }

        public void SetVisible(bool visible)
        {
            if (_root != null && _root.gameObject.activeSelf != visible)
                _root.gameObject.SetActive(visible);
            // The map shell calls this every frame: close only an open list, so a hidden menu does not
            // re-sort the canvas (SetAsLastSibling) or look its chevron up again each frame.
            if (!visible && _open)
                SetOpen(false);
        }

        static float Preferred(Text text)
        {
            return text == null || string.IsNullOrEmpty(text.text) ? 0f : text.preferredWidth;
        }

        static void SetFont(Text text, int size)
        {
            if (text != null && text.fontSize != size)
                text.fontSize = size;
        }

        static RectTransform Node(Transform parent, string name)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            return (RectTransform)item.transform;
        }

        static RectTransform Box(Transform parent, string name, Color color, bool raycast)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.sprite = MapHudGlyphs.Rounded();
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = raycast;
            return (RectTransform)item.transform;
        }

        static Image Glyph(Transform parent, string name, Sprite sprite, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        static Text Label(Transform parent, string name, Font font, FontStyle style, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            if (rect == null)
                return;

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        static void PlaceGlyph(Image image, float x, float centerY, float size)
        {
            if (image == null)
                return;

            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = new Vector2(x, centerY);
        }

        static void Band(Text text, float x, float width, float height, float y)
        {
            if (text == null)
                return;

            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, width), height);
        }
    }
}
