using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The one message about new parts of the facility (<see cref="FacilityGrowth"/>): "Your facility grew: Flag, Garden".
    /// A quiet glass plate between the ramp summary and the shipment row that leaves by itself; it takes no touches, and
    /// says everything that opened since the last visit at once. Made on the first message.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityGrowthNote : MonoBehaviour
    {
        public const string ObjectName = "FacilityGrowthNote";

        /// <summary>Longer than a short toast: it may name several parts, and the player is looking at the yard.</summary>
        public const float ShowSeconds = 6f;
        public const float MaxWidthPoints = 320f;

        /// <summary>With less room than this beside the summary and the shipment row, the plate goes under them.</summary>
        public const float MinWidthPoints = 210f;
        const float PadPoints = 10f;
        const float GapPoints = 6f;
        const float IconGapPoints = 8f;

        FacilityHudLayout.Metrics _metrics;
        float _unit;
        float _builtUnit;
        bool _placed;
        RectTransform _glass;
        CanvasGroup _group;
        Image _icon;
        Text _text;
        string _message = string.Empty;
        float _left;
        Rect _rect;

        public bool Visible => _glass != null && _glass.gameObject.activeSelf;
        public string Message => Visible ? _message : string.Empty;
        public Rect ScreenRect => Visible ? _rect : default;
        internal Text Label => _text;

        public static FacilityGrowthNote Attach(RectTransform root)
        {
            if (root == null)
                return null;
            var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(root, false);
            OverlayWidgets.Stretch((RectTransform)item.transform);
            return item.AddComponent<FacilityGrowthNote>();
        }

        public void Apply(FacilityHudLayout.Metrics metrics)
        {
            _metrics = metrics;
            _unit = Mathf.Max(0.01f, metrics.Canvas(1f));
            _placed = true;
        }

        /// <summary>What to say when the stages after <paramref name="from"/> up to <paramref name="to"/> opened; null while the tables load.</summary>
        internal static string TextFor(int from, int to)
        {
            var names = string.Empty;
            for (var stage = from + 1; stage <= to; stage++)
            {
                var name = FacilityHud.Lookup(OpsContent.Table, FacilityGrowth.NameKey(stage));
                if (string.IsNullOrEmpty(name))
                    return null;
                names = names.Length == 0 ? name : names + ", " + name;
            }

            var format = FacilityHud.Lookup(OpsContent.Table, OpsContent.FacilityGrowthOpened);
            return string.IsNullOrEmpty(format) ? null : FacilityHud.Format(format, names, string.Empty);
        }

        public void Show(string message)
        {
            if (!_placed || string.IsNullOrEmpty(message))
                return;
            Build();
            _message = message;
            _text.text = message;
            _left = ShowSeconds;
            _group.alpha = 1f;
            _glass.gameObject.SetActive(true);
        }

        public void Hide()
        {
            _left = 0f;
            if (Visible)
                _glass.gameObject.SetActive(false);
        }

        /// <summary>Every frame from the shell while it shows: its time runs, and it keeps between the two rows at the top.</summary>
        internal void Sync(Rect summary, Rect shipment, float deltaSeconds)
        {
            if (!Visible)
                return;
            _left -= deltaSeconds;
            if (_left <= 0f)
            {
                Hide();
                return;
            }

            _group.alpha = Mathf.Clamp01(_left / UiFeel.ToastOutSeconds);
            Lay(summary, shipment);
        }

        internal int Collect(Rect[] into, int count)
        {
            if (Visible && count < into.Length)
                into[count++] = _rect;
            return count;
        }

        void Build()
        {
            if (_glass != null && Mathf.Abs(_unit - _builtUnit) < 0.0005f)
                return;
            if (_glass != null)
                DestroyImmediate(_glass.gameObject);
            _builtUnit = _unit;
            _glass = UiGlass.Chip(transform, "Plate", _unit, UiMetrics.RadiusChip, out var fill);
            fill.color = FacilityStaffPanel.PanelGlass;
            fill.raycastTarget = false;
            _glass.anchorMin = _glass.anchorMax = _glass.pivot = Vector2.zero;
            _group = _glass.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _icon = UiGlass.Icon(_glass, "Icon", UiIcons.Warehouse, UiMetrics.IconRow, MapHudPalette.Cyan, _unit);
            _text = UiGlass.Label(_glass, "Text", UiType.Body, _unit);
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            _text.alignment = TextAnchor.MiddleLeft;
        }

        void Lay(Rect summary, Rect shipment)
        {
            var scale = _metrics.CanvasScale;
            var gap = GapPoints * _metrics.Point;
            var top = _metrics.CardEmpty.yMax;
            var west = (summary.width > 0f ? summary.xMax : _metrics.Frame.xMin + _metrics.Margin) + gap;
            var east = (shipment.width > 0f ? shipment.xMin : _metrics.CardEmpty.xMin) - gap;
            if (east - west < MinWidthPoints * _metrics.Point)
            {
                // A narrow screen: centred under both.
                top = Mathf.Min(_metrics.CardEmpty.yMin, summary.height > 0f ? summary.yMin : _metrics.CardEmpty.yMin) - gap;
                west = _metrics.Frame.xMin + _metrics.Margin;
                east = _metrics.Frame.xMax - _metrics.Margin;
            }

            var u = _unit;
            var icon = UiMetrics.IconRow * u;
            var sides = (PadPoints * 2f + IconGapPoints) * u + icon;
            var room = Mathf.Min((east - west) / scale, MaxWidthPoints * u);
            var width = Mathf.Min(room, Mathf.Ceil(_text.preferredWidth) + 1f + sides);
            var settings = _text.GetGenerationSettings(new Vector2(width - sides, 0f));
            var lines = _text.cachedTextGeneratorForLayout.GetPreferredHeight(_text.text, settings) / _text.pixelsPerUnit;
            var height = Mathf.Max(FacilityHudLayout.RampRowPoints * u, lines + PadPoints * u);
            var x = Mathf.Clamp((west + east) * 0.5f, west, east) - width * scale * 0.5f;
            _rect = new Rect(x, top - height * scale, width * scale, height * scale);
            _glass.sizeDelta = new Vector2(width, height);
            _glass.anchoredPosition = new Vector2(_rect.x, _rect.y) / scale;
            FacilityHud.Anchor(_icon.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(icon, icon));
            _icon.rectTransform.pivot = new Vector2(0f, 0.5f);
            _icon.rectTransform.anchoredPosition = new Vector2(PadPoints * u, 0f);
            var text = _text.rectTransform;
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.offsetMin = new Vector2(PadPoints * u + icon + IconGapPoints * u, 0f);
            text.offsetMax = new Vector2(-PadPoints * u, 0f);
        }
    }
}
