using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The header both halves of the Facility panel have (<see cref="FacilityPanelLayout"/>): "Build | Staff" on one dark
    /// track with the half that is open lit, what this half has to say beside it, the demo mark and the close button.
    /// </summary>
    internal sealed class FacilityPanelHeader
    {
        const float TrackPoints = 32f;
        const float InsetPoints = 2f;
        const float DemoPadPoints = 6f;

        sealed class Tab
        {
            public Button Button;
            public Image Plate;
            public Image Icon;
            public Text Label;
        }

        readonly float _unit;
        readonly Image _track;
        readonly Tab _build;
        readonly Tab _staff;
        readonly Image _demoPlate;
        readonly Text _demo;
        readonly Text _info;
        readonly Text _more;
        FacilityPanelLayout.Metrics _metrics;
        float _scale;
        bool _placed;

        public Button BuildTab => _build.Button;
        public Button StaffTab => _staff.Button;
        public Button Close { get; }
        public Text BuildLabel => _build.Label;
        public Text StaffLabel => _staff.Label;
        public Text Demo => _demo;

        /// <summary>The first line: the totals, or the note of the build cards (which then has the whole height).</summary>
        public Text Info => _info;

        /// <summary>The line under it: a command's result or a hint.</summary>
        public Text More => _more;

        /// <param name="staff">Which half is open: the staff's (true) or the build one.</param>
        public FacilityPanelHeader(Transform panel, bool staff, float unit)
        {
            _unit = unit;
            _track = OverlayWidgets.Image(panel, "TabTrack", MapHudPalette.Well, false, false);
            UiShapes.Round(_track, UiShapes.Fill(), UiMetrics.RadiusCard * unit);
            _build = MakeTab(panel, "TabBuild", UiIcons.EventRoadWorks, !staff);
            _staff = MakeTab(panel, "TabStaff", UiIcons.Staff, staff);
            _info = Line(panel, "Info", MapHudPalette.InkSecondary);
            _more = Line(panel, "Note", MapHudPalette.InkSecondary);
            UiGlass.Badge(panel, "DemoPlate", unit, out _demoPlate);
            _demo = Line(_demoPlate.transform, "Demo", UiType.Badge.Color);
            _demo.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(_demo.rectTransform);
            _demoPlate.gameObject.SetActive(false);
            Close = UiButtons.Icon(panel, "Close", UiIcons.Close, unit);
        }

        Tab MakeTab(Transform panel, string name, string icon, bool open)
        {
            // The whole half takes the touch (44 pt high); the lit plate is the visible part.
            var tab = new Tab();
            var hit = OverlayWidgets.Image(panel, name, OverlayWidgets.Clear, false, true);
            tab.Button = hit.gameObject.AddComponent<Button>();
            tab.Button.transition = Selectable.Transition.None;
            tab.Button.targetGraphic = hit;
            tab.Button.navigation = new Navigation { mode = Navigation.Mode.None };
            tab.Plate = OverlayWidgets.Image(hit.transform, "Plate", MapHudPalette.CyanFill, false, false);
            UiShapes.Round(tab.Plate, UiShapes.Fill(), (UiMetrics.RadiusCard - InsetPoints) * _unit);
            UiGlass.Outline(tab.Plate.transform, MapHudPalette.CyanLine, UiMetrics.RadiusCard - InsetPoints, UiMetrics.LineWidth, _unit);
            tab.Plate.gameObject.SetActive(open);
            var color = open ? MapHudPalette.Cyan : MapHudPalette.InkSecondary;
            tab.Icon = UiGlass.Icon(hit.transform, "Icon", icon, UiMetrics.IconRow, color, _unit);
            tab.Icon.enabled = tab.Icon.sprite != null;
            tab.Label = UiGlass.Label(hit.transform, "Label", UiType.Section, _unit);
            tab.Label.color = color;
            UiPressFeel.Add(tab.Button).Shrink(UiFeel.SoftPressScale);
            return tab;
        }

        Text Line(Transform parent, string name, Color color)
        {
            var text = UiGlass.Label(parent, name, UiType.Label, _unit);
            text.color = color;
            return text;
        }

        /// <summary>The tabs' names and the demo mark (empty: none).</summary>
        public void Write(string build, string staff, string demo)
        {
            _build.Label.text = build;
            _staff.Label.text = staff;
            _demo.text = demo;
            Show(_demoPlate.gameObject, demo.Length > 0);
            Arrange();
        }

        /// <summary>
        /// What stands beside the tabs. With a second line the first keeps to one; the second, and the first alone, wrap
        /// where the room is short instead of being cut.
        /// </summary>
        public void Say(string info, string more, Color moreColor)
        {
            _info.text = info;
            _more.text = more;
            _more.color = moreColor;
            ArrangeInfo();
        }

        public void Layout(FacilityPanelLayout.Metrics metrics, float canvasScale)
        {
            _metrics = metrics;
            _scale = Mathf.Max(0.0001f, canvasScale);
            _placed = true;
            var track = TrackPoints * _unit;
            var tabs = Local(metrics.BuildTab);
            var width = (metrics.StaffTab.xMax - metrics.BuildTab.xMin) / _scale;
            Box(_track.rectTransform, tabs.x, tabs.y + (tabs.height - track) * 0.5f, width, track);
            var close = Local(metrics.Close);
            var box = UiMetrics.IconButtonBox * _unit;
            Box((RectTransform)Close.transform, close.center.x - box * 0.5f, close.center.y - box * 0.5f, box, box);
            Close.GetComponent<UiButtonFace>().FitTouch();
            Arrange();
        }

        void Arrange()
        {
            if (!_placed)
                return;
            Arrange(_build, Local(_metrics.BuildTab));
            Arrange(_staff, Local(_metrics.StaffTab));
            ArrangeInfo();
        }

        void Arrange(Tab tab, Rect at)
        {
            var u = _unit;
            Box((RectTransform)tab.Button.transform, at.x, at.y, at.width, at.height);
            var plate = (TrackPoints - InsetPoints * 2f) * u;
            Box(tab.Plate.rectTransform, InsetPoints * u, (at.height - plate) * 0.5f, at.width - InsetPoints * 2f * u, plate);
            var icon = UiMetrics.IconRow * u;
            var gap = UiMetrics.GapIcon * u;
            var most = at.width - (InsetPoints * 2f + 8f) * u - icon - gap;
            var label = tab.Label.rectTransform;
            Box(label, 0f, 0f, most, at.height);
            MapTextFit.Line(tab.Label, tab.Label.text, UiType.Section.FontSize(u), Mathf.RoundToInt(UiType.MinPoints * u));
            var text = Mathf.Min(most, MapTextFit.Width(tab.Label, tab.Label.text) + 1f);
            var x = (at.width - icon - gap - text) * 0.5f;
            Box(tab.Icon.rectTransform, x, (at.height - icon) * 0.5f, icon, icon);
            Box(label, x + icon + gap, 0f, text, at.height);
            tab.Label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        void ArrangeInfo()
        {
            if (!_placed)
                return;
            var u = _unit;
            var at = Local(_metrics.Info);
            var right = at.xMax - UiMetrics.GapCards * u;
            if (_demoPlate.gameObject.activeSelf)
            {
                var badgeH = UiMetrics.BadgeHeight * u;
                var badgeW = Mathf.Min(MapTextFit.Width(_demo, _demo.text) + DemoPadPoints * 2f * u + 1f, at.width * 0.5f);
                Box(_demoPlate.rectTransform, right - badgeW, at.center.y - badgeH * 0.5f, badgeW, badgeH);
                right -= badgeW + UiMetrics.Edge * u;
            }

            var width = Mathf.Max(0f, right - at.x);
            var line = UiType.Label.LineHeight(u);
            var has = _info.text.Length > 0;
            var more = _more.text.Length > 0;
            Show(_info.gameObject, has);
            Show(_more.gameObject, more);
            var infoH = !has ? 0f : more ? line : Wrapped(_info, width, at.height);
            var moreH = more ? Wrapped(_more, width, at.height - infoH) : 0f;
            var top = at.center.y + (infoH + moreH) * 0.5f;
            if (has)
            {
                Box(_info.rectTransform, at.x, top - infoH, width, infoH);
                if (more)
                    MapTextFit.Line(_info, _info.text, UiType.Label.FontSize(u), UiType.Label.FontSize(u));
                _info.verticalOverflow = VerticalWrapMode.Overflow;
            }

            if (more)
                Box(_more.rectTransform, at.x, top - infoH - moreH, width, moreH);
        }

        /// <summary>How high a text is, wrapped to <paramref name="width"/> and at most <paramref name="most"/>.</summary>
        float Wrapped(Text text, float width, float most)
        {
            text.rectTransform.sizeDelta = new Vector2(width, most);
            var height = MapTextFit.Words(text, text.text, UiType.Label.FontSize(_unit), UiType.Label.FontSize(_unit));
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return Mathf.Min(most, Mathf.Max(UiType.Label.LineHeight(_unit), height));
        }

        /// <summary>A rect of the layout in the panel's own units, from its lower left.</summary>
        Rect Local(Rect screen)
        {
            return new Rect((screen.x - _metrics.Panel.x) / _scale, (screen.y - _metrics.Panel.y) / _scale, screen.width / _scale, screen.height / _scale);
        }

        static void Box(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, width), Mathf.Max(0f, height));
        }

        static void Show(GameObject item, bool on)
        {
            if (item.activeSelf != on)
                item.SetActive(on);
        }
    }
}
