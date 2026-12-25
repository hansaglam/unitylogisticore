using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The badges (25 Dec), opened from the Company screen's picture: twelve enamel plates in two rows, the earned ones in
    /// full colour with a check, the others in shade with how far they are. A tap on one says at the top what earns it; at
    /// first that is a new badge, else the nearest goal. Nothing here pays or sends anything (ACHIEVEMENT_CONTRACT): every
    /// number is the backend's. The screen is drawn again when it opens, when an answer lands, the language or the size
    /// changes; between those it does nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AchievementsPanel : MonoBehaviour
    {
        public const string ObjectName = "AchievementsPanel";

        /// <summary>The badges in a row and the rows on the screen.</summary>
        public const int Columns = 6;
        public const int Rows = 2;

        /// <summary>Points: the header, the room between badges, a badge's name and the line under it.</summary>
        const float HeaderHeight = 34f;
        const float Gap = 8f;
        const float NameHeight = 17f;
        const float LineHeight = 15f;
        const float BarHeight = 4f;

        /// <summary>A badge that is still to be earned: its shape and colours in shade.</summary>
        internal static readonly Color Shade = new Color(0.46f, 0.54f, 0.66f, 0.72f);

        AchievementSource _source;
        RectTransform _content;
        RectTransform _panel;
        Button _close;
        Text _how;
        Button[] _cells = new Button[0];
        Image[] _lines = new Image[0];
        ClientAchievement[] _rows = new ClientAchievement[0];
        bool[] _new = new bool[0];
        float _width;
        float _height;
        Rect _safe;
        float _unit = 1f;
        int _selected = -1;
        int _version = -1;
        string _locale;
        bool _open;
        bool _copyMissing;

        public bool IsOpen => _open;
        public Button CloseButton => _close;
        public int Count => _open ? _cells.Length : 0;
        public Button Cell(int i) => i >= 0 && i < _cells.Length ? _cells[i] : null;
        public int Selected => _selected;
        public string HowText => _open && _how != null ? _how.text : string.Empty;
        public Text[] Texts => GetComponentsInChildren<Text>(false);
        internal RectTransform PanelRect => _panel;

        public static AchievementsPanel Attach(RectTransform root)
        {
            if (root == null)
                return null;
            var item = OverlayWidgets.Node(root, ObjectName);
            item.gameObject.hideFlags = HideFlags.DontSave;
            OverlayWidgets.Stretch(item);
            return item.gameObject.AddComponent<AchievementsPanel>();
        }

        public void Bind(AchievementSource source)
        {
            _source = source;
            _version = -1;
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            var same = _width == screenWidth && _height == screenHeight && _safe == safeArea;
            _width = screenWidth;
            _height = screenHeight;
            _safe = safeArea;
            if (_open && !same)
                Draw();
        }

        public bool Open()
        {
            if (_open || _source == null || !_source.TryGet(out _))
                return false;
            _open = true;
            _selected = -1;
            transform.SetAsLastSibling();
            Draw();
            return true;
        }

        /// <summary>Closing it means the new badges have been seen.</summary>
        public bool Close()
        {
            if (!_open)
                return false;
            _open = false;
            _source.MarkSeen();
            Clear();
            return true;
        }

        void LateUpdate()
        {
            if (_open && (_source.Version != _version || _locale != LocaleService.CurrentCode || _copyMissing))
                Draw();
        }

        public void Select(int index)
        {
            if (!_open || index < 0 || index >= _rows.Length)
                return;
            _selected = index;
            for (var i = 0; i < _lines.Length; i++)
                _lines[i].color = i == index ? MapHudPalette.Cyan : MapHudPalette.LineQuiet;
            var how = AchievementCopy.How(_rows[index], LocaleService.CurrentCulture);
            MapTextFit.Words(_how, how, UiType.Secondary.FontSize(_unit), UiType.Label.FontSize(_unit));
            _how.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>The badge to speak of first: a new one, else the open one that is nearest to its target.</summary>
        internal static int First(ClientAchievement[] rows, bool[] isNew)
        {
            var best = 0;
            var nearest = -1f;
            for (var i = 0; i < rows.Length; i++)
            {
                if (isNew[i])
                    return i;
                var share = rows[i].Progress / (float)rows[i].Target;
                if (rows[i].Earned || share <= nearest)
                    continue;
                nearest = share;
                best = i;
            }

            return best;
        }

        void Clear()
        {
            if (_content == null)
                return;
            var old = _content.gameObject;
            _content = null;
            old.SetActive(false);
            old.transform.SetParent(null, false);
            if (Application.isPlaying)
                Destroy(old);
            else
                DestroyImmediate(old);
        }

        void Draw()
        {
            if (!_source.TryGet(out var all) || _width < 1f || _height < 1f)
                return;
            _version = _source.Version;
            _locale = LocaleService.CurrentCode;
            var known = System.Array.FindAll(all, row => AchievementCopy.Index(row.Id) >= 0);
            _rows = known.Length > Columns * Rows ? new System.ArraySegment<ClientAchievement>(known, 0, Columns * Rows).ToArray() : known;
            _new = System.Array.ConvertAll(_rows, row => _source.IsNew(row));

            // A screen drawn again in place does not fade in again.
            var again = _content != null;
            Clear();
            var p = UiScale.Factor(_height);
            var scale = Mathf.Max(0.0001f, ShellFrameLayout.CanvasScale(_width, _height));
            _unit = p / scale;
            var frame = ShellFrameLayout.Frame(_width, _height, _safe);
            var area = new Rect(
                frame.xMin + CompanyShellLayout.InsetX * p,
                frame.yMin + CompanyShellLayout.InsetY * p,
                Mathf.Max(1f, frame.width - CompanyShellLayout.InsetX * 2f * p),
                Mathf.Max(1f, frame.height - CompanyShellLayout.InsetY * 2f * p));

            // The frame takes touches, so nothing behind it reacts.
            _content = OverlayWidgets.Node(transform, "Content");
            OverlayWidgets.Stretch(_content);
            var blocker = OverlayWidgets.Image(_content, "Blocker", OverlayWidgets.PanelBackdrop, false, true);
            OverlayWidgets.Place(blocker.rectTransform, frame, scale);
            _panel = UiGlass.Panel(_content, "Panel", _unit, out var glass);
            glass.color = OverlayWidgets.OpaqueCard;
            OverlayWidgets.Place(_panel, area, scale);

            var culture = LocaleService.CurrentCulture;
            var earned = 0;
            for (var i = 0; i < _rows.Length; i++)
                earned += _rows[i].Earned ? 1 : 0;
            const float pad = CompanyShellLayout.CardPad;
            var w = area.width / p;
            var h = area.height / p;
            var title = UiGlass.Label(_panel, "Title", UiType.PanelTitle, _unit);
            title.text = FacilityHud.Lookup(OpsContent.Table, OpsContent.BadgesTitle);
            var titleW = title.preferredWidth / _unit + 2f;
            In(title.rectTransform, area, pad, pad, titleW, 24f, p, scale);
            var count = UiGlass.Label(_panel, "Count", UiType.CardTitleStrong, _unit);
            count.color = MapHudPalette.Cyan;
            count.text = AchievementCopy.Number(earned, culture) + " / " + AchievementCopy.Number(_rows.Length, culture);
            var countW = count.preferredWidth / _unit + 2f;
            In(count.rectTransform, area, pad + titleW + 10f, pad + 1f, countW, 24f, p, scale);
            _close = UiButtons.Icon(_panel, "Close", UiIcons.Close, _unit);
            _close.onClick.AddListener(() => Close());
            In((RectTransform)_close.transform, area, w - pad - UiMetrics.IconButtonBox, pad - 3f, UiMetrics.IconButtonBox, UiMetrics.IconButtonBox, p, scale);
            _how = UiGlass.Label(_panel, "How", UiType.Secondary, _unit);
            _how.color = MapHudPalette.Ink;
            _how.alignment = TextAnchor.MiddleRight;
            var howX = pad + titleW + 10f + countW + 18f;
            In(_how.rectTransform, area, howX, pad - 5f, w - pad - UiMetrics.IconButtonBox - 14f - howX, HeaderHeight, p, scale);

            var top = pad + HeaderHeight;
            var cellW = (w - pad * 2f - Gap * (Columns - 1)) / Columns;
            var cellH = (h - top - pad - Gap * (Rows - 1)) / Rows;
            _cells = new Button[_rows.Length];
            _lines = new Image[_rows.Length];
            _copyMissing = title.text.Length == 0;
            for (var i = 0; i < _rows.Length; i++)
            {
                var x = pad + i % Columns * (cellW + Gap);
                var y = top + i / Columns * (cellH + Gap);
                var place = new Rect(area.xMin + x * p, area.yMax - (y + cellH) * p, cellW * p, cellH * p);
                Badge(i, area, place, p, scale, culture);
            }

            Select(_selected >= 0 && _selected < _rows.Length ? _selected : First(_rows, _new));
            if (!again)
            {
                _panel.gameObject.SetActive(false);
                UiPanelFade.Attach(_panel.gameObject);
                _panel.gameObject.SetActive(true);
            }
        }

        void Badge(int index, Rect area, Rect place, float p, float scale, System.Globalization.CultureInfo culture)
        {
            var row = _rows[index];
            var w = place.width / p;
            var h = place.height / p;
            var plate = OverlayWidgets.Image(_panel, "Badge" + index, row.Earned ? MapHudPalette.CardGlass : MapHudPalette.Well, false, true);
            UiShapes.Round(plate, UiShapes.Fill(), UiMetrics.RadiusCard * _unit);
            OverlayWidgets.PlaceIn(plate.rectTransform, area, place, scale);
            var button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            var colors = button.colors;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = MapHudPalette.Pressed;
            button.colors = colors;
            button.onClick.AddListener(() => Select(index));
            _cells[index] = button;

            var size = Mathf.Min(w - 8f, h - 5f - NameHeight - LineHeight - 5f);
            var left = (w - size) * 0.5f;
            if (row.Earned)
            {
                var light = OverlayWidgets.Image(plate.transform, "Light", _new[index] ? DailyPanel.AmberLight : DailyPanel.CyanLight, false, false);
                light.sprite = UiShapes.Light();
                var wide = Mathf.Min(w, size * 1.35f);
                In(light.rectTransform, place, (w - wide) * 0.5f, 5f + (size - wide) * 0.5f, wide, wide, p, scale);
            }

            var picture = OverlayWidgets.Image(plate.transform, "Picture", row.Earned ? Color.white : Shade, false, false);
            picture.sprite = AchievementCopy.Picture(row);
            picture.enabled = picture.sprite != null;
            picture.preserveAspect = true;
            In(picture.rectTransform, place, left, 5f, size, size, p, scale);
            _lines[index] = UiGlass.Outline(plate.transform, MapHudPalette.LineQuiet, UiMetrics.RadiusCard, UiMetrics.LineSelected, _unit);

            var name = UiGlass.Label(plate.transform, "Name", row.Earned ? UiType.MapCityStrong : UiType.Secondary, _unit);
            name.alignment = TextAnchor.MiddleCenter;
            var nameY = 5f + size;
            In(name.rectTransform, place, 4f, nameY, w - 8f, NameHeight, p, scale);
            var words = AchievementCopy.Name(row, culture);
            _copyMissing |= words.Length == 0;
            MapTextFit.Line(name, words, name.fontSize, UiType.Label.FontSize(_unit));
            name.verticalOverflow = VerticalWrapMode.Overflow;

            var lineY = nameY + NameHeight;
            if (row.Earned)
            {
                var check = UiGlass.Icon(plate.transform, "Earned", UiIcons.Picked, UiMetrics.IconInline, MapHudPalette.Cyan, _unit);
                In(check.rectTransform, place, (w - 14f) * 0.5f, lineY, 14f, 14f, p, scale);
            }
            else
            {
                // The count and its bar side by side, in the middle under the name.
                var progress = UiGlass.Label(plate.transform, "Progress", UiType.Label, _unit);
                progress.text = AchievementCopy.Progress(row, culture);
                var textW = progress.preferredWidth / _unit + 1f;
                var barW = Mathf.Clamp(w - 20f - textW - 6f, 0f, 44f);
                var x = (w - textW - 6f - barW) * 0.5f;
                var track = OverlayWidgets.Image(plate.transform, "Track", MapHudPalette.CardGlass, false, false);
                UiShapes.Round(track, UiShapes.Fill(), BarHeight * 0.5f * _unit);
                In(track.rectTransform, place, x, lineY + (LineHeight - BarHeight) * 0.5f, barW, BarHeight, p, scale);
                var fill = OverlayWidgets.Image(track.transform, "Fill", MapHudPalette.Cyan, false, false);
                UiShapes.Round(fill, UiShapes.Fill(), BarHeight * 0.5f * _unit);
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = new Vector2(row.Progress / (float)row.Target, 1f);
                fill.rectTransform.offsetMin = Vector2.zero;
                fill.rectTransform.offsetMax = Vector2.zero;
                In(progress.rectTransform, place, x + barW + 6f, lineY, textW, LineHeight, p, scale);
            }

            if (!_new[index])
                return;
            var mark = UiGlass.Badge(plate.transform, "New", _unit, out var face);
            face.color = MapHudPalette.Amber;
            var text = UiGlass.Label(mark, "Text", UiType.BadgeStrong, _unit);
            text.color = MapHudPalette.AmberInk;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = FacilityHud.Lookup(OpsContent.Table, OpsContent.BadgeNew);
            OverlayWidgets.Stretch(text.rectTransform);
            var markW = text.preferredWidth / _unit + 12f;
            In(mark, place, w - markW - 5f, 5f, markW, UiMetrics.BadgeHeight, p, scale);
        }

        /// <summary>Places a child of the item at <paramref name="parent"/> at a point offset from its top left (design points).</summary>
        static void In(RectTransform rect, Rect parent, float x, float y, float w, float h, float p, float scale)
        {
            OverlayWidgets.PlaceIn(rect, parent, new Rect(parent.xMin + x * p, parent.yMax - (y + h) * p, Mathf.Max(0f, w) * p, Mathf.Max(0f, h) * p), scale);
        }
    }
}
