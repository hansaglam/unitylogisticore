using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The Facility's small button left of Staff: "Saved earnings" opens the card (<see cref="OfflineEarningsCard"/>) while
    /// something waits, and without any staff it says why nothing is earned and opens Staff. Hidden otherwise.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityEarningsButton : MonoBehaviour
    {
        public const string ObjectName = "FacilityEarningsButton";

        enum Shows { Nothing, Earnings, NoStaff }

        FacilityStaffPanel _staff;
        Button _button;
        Text _label;
        Image _icon;
        FacilityStaffLayout.Metrics _metrics;
        Shows _shows;
        float _unit;
        bool _placed;
        bool _dirty = true;
        bool _settle;
        Rect _rect;

        public bool Visible => _button != null && _button.gameObject.activeSelf;
        public string Text => _label != null ? _label.text : "";
        public Button Button => _button;
        internal Rect ScreenRect => _rect;

        public static FacilityEarningsButton Attach(RectTransform root, FacilityStaffPanel staff)
        {
            var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(root, false);
            OverlayWidgets.Stretch((RectTransform)item.transform);
            var button = item.AddComponent<FacilityEarningsButton>();
            button._staff = staff;
            return button;
        }

        public void Apply(FacilityStaffLayout.Metrics metrics)
        {
            _metrics = metrics;
            var unit = Mathf.Max(0.01f, metrics.Canvas(1f));
            if (_button == null || Mathf.Abs(unit - _unit) > 0.0005f)
            {
                if (_button != null)
                    DestroyImmediate(_button.gameObject);
                _unit = unit;
                _button = UiButtons.Secondary(transform, "Earnings", unit);
                // It lies over the road's white marks, which would run through the text on the usual glass.
                _button.GetComponent<UiButtonFace>().Plate.color = FacilityStaffPanel.PanelGlass;
                FacilityBuildPanel.AddIconLabel(_button, UiIcons.Wallet, unit, out _icon, out _label);
                _button.onClick.AddListener(Tap);
                _button.gameObject.SetActive(false);
            }

            _placed = true;
            _dirty = true;
        }

        void OnEnable()
        {
            LocalizationSettings.SelectedLocaleChanged += OnLocale;
        }

        void OnDisable()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocale;
        }

        void OnLocale(Locale locale)
        {
            _dirty = true;
        }

        /// <summary>Every frame from the shell: a few compares, repainted only when what it shows changes.</summary>
        internal void Sync(bool covered)
        {
            if (!_placed)
                return;
            var shows = Shows.Nothing;
            if (!covered)
            {
                if (OfflineEarnings.Claimable)
                    shows = Shows.Earnings;
                else if (_staff != null && _staff.Source != null && _staff.Source.TryGetRoster(out var roster) && roster.TotalHired == 0)
                    shows = Shows.NoStaff;
            }

            if (shows == _shows && !_dirty)
            {
                if (_settle)
                {
                    _settle = false;
                    Place();
                }

                return;
            }

            _shows = shows;
            _dirty = false;
            if (shows != Shows.Nothing)
            {
                _label.text = FacilityHud.Lookup(OpsContent.Table, shows == Shows.Earnings ? OpsContent.OfflineOpen : OpsContent.OfflineNoStaff);
                _icon.sprite = UiIcons.Get(shows == Shows.Earnings ? UiIcons.Wallet : UiIcons.Hire);
                // The tables may still be loading.
                _dirty = _label.text.Length == 0;
            }

            _button.gameObject.SetActive(shows != Shows.Nothing && !_dirty);
            // Measured once shown, and once more on the next frame: a label that was just switched on is still measured
            // with its old font size.
            _settle = _button.gameObject.activeSelf;
            if (_settle)
                Place();
        }

        void Place()
        {
            var m = _metrics;
            var pad = UiMetrics.PanelPad * 2f * _unit;
            var width = (_label.preferredWidth + (UiMetrics.IconRow + UiMetrics.GapIcon) * _unit + pad) * m.CanvasScale;
            var right = m.Entry.xMin - FacilityStaffLayout.GapPoints * m.Point;
            width = Mathf.Min(width, right - m.Inner.xMin);
            _rect = new Rect(right - width, m.Entry.y, width, m.Entry.height);
            var rect = (RectTransform)_button.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width / m.CanvasScale, UiMetrics.SecondaryHeight * _unit);
            rect.anchoredPosition = _rect.center / m.CanvasScale;
            _button.GetComponent<UiButtonFace>().FitTouch();
            FacilityBuildPanel.CentreIconLabel(_icon, _label, _unit);
        }

        internal int Collect(Rect[] into, int count)
        {
            if (Visible && count < into.Length)
                into[count++] = _rect;
            return count;
        }

        internal void Tap()
        {
            if (_shows == Shows.Earnings)
            {
                OfflineEarningsCard.Open(transform.parent as RectTransform);
                return;
            }

            if (_staff != null && _staff.Open())
                _staff.SelectTab(true);
        }
    }
}
