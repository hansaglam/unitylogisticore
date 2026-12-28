using System;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The one button of a Facility card, with the price on it. A panel has one amber button at most, so a card has both
    /// kinds and shows one: amber for what the player is pointed to, glass for what can be done as well, and the amber
    /// one's quiet face for what cannot be done yet.
    /// </summary>
    internal sealed class FacilityPriceButton
    {
        const float InsetPoints = 6f;

        readonly float _unit;
        readonly Button _main;
        readonly Button _plain;
        bool _amber = true;
        string _text = string.Empty;

        /// <summary>The button shown now.</summary>
        public Button Button => _amber ? _main : _plain;
        public string Text => _text;

        /// <summary>True for the panel's one amber button.</summary>
        public bool Amber => _amber && _main.interactable;

        public FacilityPriceButton(Transform parent, string name, float unit, Action onTap)
        {
            _unit = unit;
            _main = UiButtons.Primary(parent, name, unit);
            _plain = UiButtons.Secondary(parent, name + "Plain", unit);
            _main.onClick.AddListener(() => onTap());
            _plain.onClick.AddListener(() => onTap());
            _plain.gameObject.SetActive(false);
        }

        /// <param name="open">False for something that cannot be done yet: the words stay, quiet, and no tap is taken.</param>
        /// <param name="on">False while a command is on its way: the same face, off.</param>
        public void Show(string text, bool main, bool open, bool on)
        {
            _amber = main || !open;
            if (_main.gameObject.activeSelf != _amber)
                _main.gameObject.SetActive(_amber);
            if (_plain.gameObject.activeSelf == _amber)
                _plain.gameObject.SetActive(!_amber);
            _text = text ?? string.Empty;
            SetOn(open && on);
            Fit();
        }

        public void SetOn(bool on)
        {
            var face = Button.GetComponent<UiButtonFace>();
            if (on && face.State != UiButtonState.Normal)
                face.Enable();
            else if (!on && face.State != UiButtonState.Disabled)
                face.Disable(null);
        }

        /// <summary>
        /// Lays both kinds out on the card's foot, <paramref name="x"/> and <paramref name="bottom"/> points from its lower
        /// left, <paramref name="width"/> points wide, each as high as its kind is and all on the same foot.
        /// </summary>
        public void Layout(float x, float bottom, float width)
        {
            Place(_main, UiMetrics.PrimaryHeight, x, bottom, width);
            Place(_plain, UiMetrics.PrimaryFace, x, bottom, width);
            Fit();
        }

        void Place(Button button, float height, float x, float bottom, float width)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2((x + width * 0.5f) * _unit, (bottom + height * 0.5f) * _unit);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, width) * _unit, height * _unit);
            var face = button.GetComponent<UiButtonFace>();
            face.FitTouch();
            face.Label.rectTransform.offsetMin = new Vector2(InsetPoints * _unit, 0f);
            face.Label.rectTransform.offsetMax = new Vector2(-InsetPoints * _unit, 0f);
        }

        /// <summary>The words at the button's own size, a little smaller where the card is narrow.</summary>
        void Fit()
        {
            var label = Button.GetComponent<UiButtonFace>().Label;
            var style = _amber ? UiType.ButtonPrimary : UiType.ButtonSecondary;
            MapTextFit.Line(label, _text, style.FontSize(_unit), Mathf.RoundToInt(UiType.MinPoints * _unit));
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }
    }
}
