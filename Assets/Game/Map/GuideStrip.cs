using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// What the guides that are played share (<see cref="MapFirstJobGuide"/>, <see cref="RewardGuide"/>): a glass strip that
    /// says one thing, a breathing ring round the button it speaks of, and the rest of the screen darkened and deaf to taps.
    /// A guide presses nothing and sends nothing.
    /// </summary>
    public abstract class GuideStrip : MonoBehaviour, ICanvasRaycastFilter
    {
        const float MaxWidth = 640f;
        const float OneLine = 54f;
        const float TwoLines = 70f;
        const float Pad = 12f;
        const float Gap = 10f;
        protected const float RingGrow = 4f;
        const float DimAlpha = 0.58f;

        readonly RectTransform[] _dims = new RectTransform[4];
        readonly RectTransform[] _corners = new RectTransform[4];
        RectTransform _ring;
        Image _ringLine;
        protected RectTransform _strip;
        Image _icon;
        Text _count;
        protected Text _title;
        Text _body;
        Button _skip;
        Button _go;
        float _unit;
        protected float _point = 1f;
        protected Vector2 _screen;
        protected Rect _safe;
        Rect _hole;
        Rect _target;
        protected Rect _stripBox;
        bool _holed;
        FacilityEffectsSettings _effects;
        protected static readonly Vector3[] Corners = new Vector3[4];

        internal RectTransform StripRect => _strip;
        internal Rect Hole => _hole;
        internal Rect Target => _target;
        internal bool Holed => _holed;
        internal Button SkipButton => _skip;
        internal Button GoButton => _go;
        internal string TitleText => _title != null ? _title.text : "";
        internal string BodyText => _body != null ? _body.text : "";

        /// <summary>The strip stands in the tab bar's place.</summary>
        protected abstract bool InTabBar { get; }

        /// <summary>A card on the map the strip stands above: its top in screen pixels; 0 for none.</summary>
        protected virtual float Floor => 0f;

        /// <summary>The round corners of the lit part, in points.</summary>
        protected virtual float HoleRadius => UiMetrics.RadiusPrimary;

        /// <summary>The screen changed: the words are written again.</summary>
        protected abstract void Forget();

        protected abstract void Skip();
        protected abstract void Go();

        /// <summary>Follows the window's size (every frame; does nothing while it stays).</summary>
        protected void FollowScreen()
        {
            if (Screen.width != (int)_screen.x || Screen.height != (int)_screen.y || Screen.safeArea != _safe)
                Apply(Screen.width, Screen.height, Screen.safeArea);
        }

        protected static string Line(string key)
        {
            return MapDispatchCard.Resolve(key) ?? "";
        }

        /// <summary>Writes the strip; with <paramref name="goKey"/> its button goes on instead of skipping.</summary>
        protected void Say(string icon, string titleKey, string body, string count, string goKey)
        {
            _icon.sprite = UiIcons.Get(icon);
            _count.text = count;
            _title.text = Line(titleKey);
            _body.text = body;
            _skip.GetComponent<UiButtonFace>().Label.text = Line(OpsContent.TutorialSkip);
            if (goKey != null)
                _go.GetComponent<UiButtonFace>().Label.text = Line(goKey);
            _skip.gameObject.SetActive(goKey == null);
            _go.gameObject.SetActive(goKey != null);
            Layout();
        }

        protected static RectTransform Rect(Component item)
        {
            return item != null && item.gameObject.activeInHierarchy ? (RectTransform)item.transform : null;
        }

        protected static Rect Box(RectTransform rect)
        {
            rect.GetWorldCorners(Corners);
            return UnityEngine.Rect.MinMaxRect(Corners[0].x, Corners[0].y, Corners[2].x, Corners[2].y);
        }

        protected void Light(RectTransform part, RectTransform button, float grow = RingGrow)
        {
            Light(part != null, part != null ? Box(part) : default, button != null, button != null ? Box(button) : default, grow);
        }

        /// <summary>
        /// Darkens the screen round <paramref name="hole"/>, which keeps its taps, and puts the ring round
        /// <paramref name="target"/>. Without a hole nothing is darkened and the screen takes its own taps.
        /// </summary>
        protected void Light(bool holed, Rect hole, bool ringed, Rect target, float grow)
        {
            if (!holed)
                hole = new Rect(0f, 0f, _screen.x, _screen.y);
            if (holed != _holed || hole != _hole)
            {
                _holed = holed;
                _hole = hole;
                Place(_dims[0], new Rect(0f, 0f, _screen.x, Mathf.Max(0f, hole.yMin)));
                Place(_dims[1], new Rect(0f, hole.yMax, _screen.x, Mathf.Max(0f, _screen.y - hole.yMax)));
                Place(_dims[2], new Rect(0f, hole.yMin, Mathf.Max(0f, hole.xMin), hole.height));
                Place(_dims[3], new Rect(hole.xMax, hole.yMin, Mathf.Max(0f, _screen.x - hole.xMax), hole.height));
                // The lit part's corners are round, as the card or button in it.
                var radius = Mathf.Min(HoleRadius * _point, hole.width * 0.5f, hole.height * 0.5f);
                for (var i = 0; i < _dims.Length; i++)
                {
                    Show(_dims[i], holed);
                    var right = i == 1 || i == 2;
                    Place(_corners[i], new Rect(right ? hole.xMax - radius : hole.xMin, i >= 2 ? hole.yMax - radius : hole.yMin, radius, radius));
                    Show(_corners[i], holed);
                }
            }

            Show(_ring, ringed);
            if (!ringed)
            {
                _target = default;
                return;
            }

            if (target == _target)
                return;
            _target = target;
            grow *= _point;
            Place(_ring, UnityEngine.Rect.MinMaxRect(target.xMin - grow, target.yMin - grow, target.xMax + grow, target.yMax + grow));
        }

        protected static void Show(RectTransform rect, bool on)
        {
            if (rect.gameObject.activeSelf != on)
                rect.gameObject.SetActive(on);
        }

        protected void Breathe()
        {
            if (!_ring.gameObject.activeSelf)
                return;
            var still = (_effects ??= new FacilityEffectsSettings()).Current == FacilityEffectsQuality.Low;
            var t = still ? 1f : 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
            var color = MapHudPalette.Cyan;
            color.a = 0.45f + 0.55f * t;
            _ringLine.color = color;
            var size = still ? 1f : 1f + 0.018f * t;
            _ring.localScale = new Vector3(size, size, 1f);
        }

        // ---------------------------------------------------------------- Taps

        /// <summary>
        /// The guide's screen takes every tap except those on the lit part; without a lit part only its strip takes any
        /// (the filter also speaks for the strip and its buttons).
        /// </summary>
        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            return _stripBox.Contains(screenPoint) || (_holed && !_hole.Contains(screenPoint));
        }

        // ---------------------------------------------------------------- Layout

        public void Apply(float width, float height, Rect safe)
        {
            _screen = new Vector2(width, height);
            _safe = safe.width < 1f || safe.height < 1f ? new Rect(0f, 0f, width, height) : safe;
            _point = UiScale.Screen(height);
            var unit = UiScale.Unit(height, MapHudLayout.CanvasScale(width, height));
            if (_strip == null || Mathf.Abs(unit - _unit) > 0.0001f)
                Build(unit);
            _hole = default;
            _target = default;
            _holed = false;
            Forget();
        }

        /// <summary>The strip stands above the tab bar, above <see cref="Floor"/>, or in the tab bar's place.</summary>
        protected void Layout()
        {
            var inJobs = InTabBar;
            var w = Mathf.Min(MaxWidth, _safe.width / _point - UiMetrics.Edge * 2f);
            var action = (_go.gameObject.activeSelf ? _go : _skip).GetComponent<UiButtonFace>();
            var actionW = Mathf.Max(UiMetrics.MinTouch + 12f, MapTextFit.Width(action.Label, action.Label.text) / _unit + 24f);
            var x = Pad + UiMetrics.IconTitle + Gap;
            var textW = Mathf.Max(1f, w - x - Gap - actionW - Pad);
            _body.fontSize = UiType.Secondary.FontSize(_unit);
            var two = !inJobs && MapTextFit.Width(_body, _body.text) / _unit > textW;
            var h = two ? TwoLines : OneLine;
            _stripBox = StripBox(_screen.x, _screen.y, _safe, _point, inJobs, two);
            if (Floor > 0f)
                _stripBox.y = Mathf.Max(_stripBox.y, Floor + 8f * _point);
            Place(_strip, _stripBox);

            Put(_icon.rectTransform, Pad, (h - UiMetrics.IconTitle) * 0.5f, UiMetrics.IconTitle, UiMetrics.IconTitle);
            var countW = _count.text.Length > 0 ? MapTextFit.Width(_count, _count.text) / _unit + 1f : 0f;
            Put(_title.rectTransform, x, 7f, textW - countW - Gap, 20f);
            Put(_count.rectTransform, x + textW - countW, 7f, countW, 20f);
            Put(_body.rectTransform, x, 28f, textW, h - 28f - 7f);
            _body.horizontalOverflow = two ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            MapPackWidgets.FitLine(_title, UiType.CardTitleStrong.FontSize(_unit), UiType.MinPoints, _unit);
            if (!two)
                MapPackWidgets.FitLine(_body, UiType.Secondary.FontSize(_unit), UiType.MinPoints, _unit);
            var button = (RectTransform)action.transform;
            var high = _go.gameObject.activeSelf ? UiMetrics.SecondaryHeight : button.sizeDelta.y / _unit;
            Put(button, w - Pad - actionW, (h - high) * 0.5f, actionW, high);
            action.FitTouch();
        }

        /// <summary>
        /// The strip's box in screen pixels (pure): <see cref="MaxWidth"/> wide at most, centred in
        /// <paramref name="safe"/>; above the tab bar, or in its place while a screen above it is used
        /// (<paramref name="inJobs"/>); one line or two high.
        /// </summary>
        internal static Rect StripBox(float screenWidth, float screenHeight, Rect safe, float point, bool inJobs, bool twoLines)
        {
            MapPlayArea.Chrome(screenWidth, screenHeight, safe, point, out _, out var bar);
            var w = Mathf.Min(MaxWidth, safe.width / point - UiMetrics.Edge * 2f);
            var h = twoLines ? TwoLines : OneLine;
            var y = inJobs ? bar.center.y - h * point * 0.5f : bar.yMax + 12f * point;
            return new Rect(safe.center.x - w * point * 0.5f, Mathf.Max(2f * point, y), w * point, h * point);
        }

        void Put(RectTransform rect, float x, float y, float w, float h)
        {
            MapPackWidgets.Put(rect, x, y, w, h, _unit);
        }

        /// <summary>A screen-pixel rectangle on this full-screen node.</summary>
        void Place(RectTransform rect, Rect pixels)
        {
            var scale = _unit / _point;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pixels.center * scale;
            rect.sizeDelta = pixels.size * scale;
        }

        void Build(float unit)
        {
            _unit = unit;
            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying)
                    Destroy(child);
                else
                    DestroyImmediate(child);
            }

            OverlayWidgets.Stretch((RectTransform)transform);
            var blocker = GetComponent<Image>();
            if (blocker == null)
                blocker = gameObject.AddComponent<Image>();
            blocker.color = OverlayWidgets.Clear;
            blocker.raycastTarget = true;
            var dim = OverlayWidgets.Dim;
            dim.a = DimAlpha;
            for (var i = 0; i < _dims.Length; i++)
            {
                _dims[i] = OverlayWidgets.Image(transform, "Dim" + i, dim, false, false).rectTransform;
                _dims[i].gameObject.SetActive(false);
                var corner = OverlayWidgets.Image(transform, "Corner" + i, dim, false, false);
                corner.sprite = MapHudGlyphs.HoleCorner();
                _corners[i] = corner.rectTransform;
                _corners[i].localEulerAngles = new Vector3(0f, 0f, 90f * i);
                _corners[i].gameObject.SetActive(false);
            }

            _ring = OverlayWidgets.Node(transform, "Ring");
            _ringLine = UiGlass.Outline(_ring, MapHudPalette.Cyan, UiMetrics.RadiusCard, 2f, unit);
            _ring.gameObject.SetActive(false);

            _strip = UiGlass.Panel(transform, "Strip", unit, out var fill);
            fill.raycastTarget = true;
            fill.color = new Color(MapHudPalette.Ground.r, MapHudPalette.Ground.g, MapHudPalette.Ground.b, 1f);
            // No city name is cut at its edge (31 Dec); it is a strip on the map, not an open panel.
            MapPanelCover.Mark(_strip);
            _strip.GetComponent<MapPanelCover>().Passive = true;
            _icon = UiGlass.Icon(_strip, "Icon", UiIcons.Contracts, UiMetrics.IconTitle, MapHudPalette.Cyan, unit);
            _title = UiGlass.Label(_strip, "Title", UiType.CardTitleStrong, unit);
            _count = UiGlass.Label(_strip, "Count", UiType.Label, unit);
            _count.color = MapHudPalette.InkMuted;
            _body = UiGlass.Label(_strip, "Body", UiType.Secondary, unit);
            _body.color = MapHudPalette.InkSecondary;
            _body.alignment = TextAnchor.UpperLeft;
            _skip = UiButtons.Link(_strip, "Skip", unit);
            _skip.onClick.AddListener(Skip);
            _go = UiButtons.Secondary(_strip, "Go", unit);
            _go.onClick.AddListener(Go);
        }
    }
}
