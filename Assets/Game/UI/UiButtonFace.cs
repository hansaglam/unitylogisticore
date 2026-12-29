using LogistiCore.Map;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    public enum UiButtonKind
    {
        Primary,
        Secondary,
        Link,
        Icon
    }

    public enum UiButtonState
    {
        Normal,
        Disabled,
        Loading
    }

    /// <summary>
    /// The look and state of one button built by <see cref="UiButtons"/> (art direction guide, button system,
    /// approved 16 Dec): normal, disabled with its reason, and loading while a command is sent. The pressed
    /// state is <see cref="UiPressFeel"/>'s. Also keeps the touch area at 44 pt or more whatever size the
    /// caller gives the button. The caller owns every text: labels and reasons come from the string tables.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiButtonFace : UIBehaviour
    {
        // A disabled glass button is drawn at 45 % (an icon button at 40 %); as with the palette's translucent
        // colours, the number is the look in the drawing and is tuned for linear colour space.
        static readonly float DisabledGlass = MapHudPalette.LinearAlpha(MapHudPalette.Ink, 0.45f, MapHudPalette.CardTone);
        static readonly float DisabledIcon = MapHudPalette.LinearAlpha(MapHudPalette.Ink, 0.40f, MapHudPalette.CardTone);
        const float SpinnerGap = 6f;

        internal float Unit;
        internal Button Button;
        internal RectTransform Hit;
        internal Image Plate;
        internal Image Edge;
        internal Image Shadow;
        internal Image Shine;
        internal Image DisabledLine;
        internal UiVerticalGradient Gradient;
        internal CanvasGroup Group;
        internal UiPressFeel Feel;
        internal UiTextStyle LabelStyle;
        internal Color LabelColor;

        string _restLabel;

        public UiButtonKind Kind { get; internal set; }

        public UiButtonState State { get; private set; }

        /// <summary>The plate that is pressed; null for a text button.</summary>
        public RectTransform Face { get; internal set; }

        /// <summary>The button's text; null for an icon button.</summary>
        public Text Label { get; internal set; }

        /// <summary>The pink line under the button that says why it is off; null for text and icon buttons.</summary>
        public Text Reason { get; internal set; }

        public UiSpinner Spinner { get; internal set; }

        /// <summary>The icon of an icon button; null otherwise.</summary>
        public Image Icon { get; internal set; }

        /// <summary>Back to normal: takes taps, shows the caller's own label.</summary>
        public void Enable()
        {
            if (State == UiButtonState.Loading && Label != null && _restLabel != null)
                Label.text = _restLabel;
            _restLabel = null;
            Apply(UiButtonState.Normal, null);
        }

        /// <summary>
        /// Off. A primary or secondary button says why in <paramref name="reason"/> right under itself; a
        /// button whose reason cannot be said should not be shown at all.
        /// </summary>
        public void Disable(string reason)
        {
            if (State == UiButtonState.Loading && Label != null && _restLabel != null)
                Label.text = _restLabel;
            _restLabel = null;
            Apply(UiButtonState.Disabled, reason);
        }

        /// <summary>
        /// A command is on its way: the button stays down, takes no second tap, shows the turning mark and
        /// <paramref name="label"/> ("Gönderiliyor…" from the tables). <see cref="Enable"/> or
        /// <see cref="Disable"/> brings the caller's label back.
        /// </summary>
        public void Load(string label)
        {
            if (State != UiButtonState.Loading && Label != null)
                _restLabel = Label.text;
            if (Label != null && !string.IsNullOrEmpty(label))
                Label.text = label;
            Apply(UiButtonState.Loading, null);
        }

        void Apply(UiButtonState state, string reason)
        {
            State = state;
            var normal = state == UiButtonState.Normal;
            var disabled = state == UiButtonState.Disabled;
            var loading = state == UiButtonState.Loading;
            if (Button != null)
                Button.interactable = normal;

            if (Kind == UiButtonKind.Primary)
            {
                Gradient.enabled = !disabled;
                Gradient.Set(
                    loading ? MapHudPalette.AmberBusyTop : MapHudPalette.AmberTop,
                    loading ? MapHudPalette.AmberBusyBottom : MapHudPalette.AmberBottom);
                Plate.color = disabled ? MapHudPalette.CardGlass : Color.white;
                Edge.enabled = normal;
                Shadow.enabled = normal;
                Shine.enabled = !disabled;
                DisabledLine.enabled = disabled;
                Feel.Hold(!normal);
            }

            if (Group != null)
                Group.alpha = disabled ? (Kind == UiButtonKind.Icon ? DisabledIcon : DisabledGlass) : 1f;

            if (Label != null)
            {
                if (Kind == UiButtonKind.Secondary)
                    Label.color = loading ? MapHudPalette.InkSecondary : LabelColor;
                else
                    Label.color = disabled ? MapHudPalette.InkMuted : LabelColor;
            }

            if (Icon != null)
                Icon.enabled = !loading;
            if (Spinner != null)
                Spinner.gameObject.SetActive(loading);
            Arrange(loading);

            if (Reason != null)
            {
                var show = disabled && !string.IsNullOrEmpty(reason);
                Reason.text = show ? reason : string.Empty;
                Reason.gameObject.SetActive(show);
            }
        }

        /// <summary>For a view that placed the label itself: the turning mark and the words stand side by side again.</summary>
        internal void Settle() => Arrange(State == UiButtonState.Loading);

        /// <summary>While loading the turning mark sits left of the label and the pair stays centred.</summary>
        void Arrange(bool loading)
        {
            if (Label == null || Spinner == null)
                return;
            var mark = ((RectTransform)Spinner.transform).sizeDelta.x;
            var shift = loading ? (mark + SpinnerGap * Unit) * 0.5f : 0f;
            var label = Label.rectTransform;
            label.anchoredPosition = new Vector2(shift, label.anchoredPosition.y);
            if (!loading)
                return;
            var spinner = (RectTransform)Spinner.transform;
            spinner.anchoredPosition = new Vector2(-(Label.preferredWidth + SpinnerGap * Unit) * 0.5f, spinner.anchoredPosition.y);
        }

        protected override void OnRectTransformDimensionsChange()
        {
            FitTouch();
        }

        /// <summary>Grows the invisible touch area past the visible shape until it is 44 pt each way.</summary>
        internal void FitTouch()
        {
            if (Hit == null)
                return;
            var size = ((RectTransform)transform).rect.size;
            var min = UiMetrics.MinTouch * Unit;
            Hit.sizeDelta = new Vector2(Mathf.Max(0f, min - size.x), Mathf.Max(0f, min - size.y));
        }
    }
}
