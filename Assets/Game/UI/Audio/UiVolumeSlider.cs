using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The Settings volume slider (15 Dec): a uGUI <see cref="Slider"/> that also says when the finger lets go,
    /// so the choice is saved and the sample sound plays once on release, never while dragging. The whole row
    /// is its hit area (the row's image is the raycast target), so the thumb is easy to catch on a phone; a press
    /// on the row's icon, left of the track, is ignored so it cannot snap the volume to 0.
    /// </summary>
    public sealed class UiVolumeSlider : Slider
    {
        bool _held;
        bool _ignored;

        /// <summary>Raised once when a press on the slider ends (after a tap or a drag).</summary>
        public event Action<UiVolumeSlider> Released;

        /// <summary>True while a finger is down on the slider.</summary>
        public bool Held => _held;

        public override void OnPointerDown(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
                return;
            _ignored = eventData != null && LeftOfTrack(eventData.position, eventData.pressEventCamera);
            if (_ignored)
                return;
            _held = IsActive() && IsInteractable();
            base.OnPointerDown(eventData);
        }

        public override void OnDrag(PointerEventData eventData)
        {
            if (_ignored)
                return;
            base.OnDrag(eventData);
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
                return;
            if (_ignored)
            {
                _ignored = false;
                return;
            }

            Release();
        }

        /// <summary>True for a screen point left of the thumb's travel by more than a thumb (the row's icon).</summary>
        internal bool LeftOfTrack(Vector2 screen, Camera eventCamera)
        {
            var area = handleRect != null ? handleRect.parent as RectTransform : null;
            if (area == null)
                return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, eventCamera, out var local))
                return false;
            return local.x < area.rect.xMin - handleRect.rect.width;
        }

        /// <summary>Ends a press: raises <see cref="Released"/> once (tests call it after moving the value).</summary>
        internal void Release()
        {
            _held = false;
            Released?.Invoke(this);
        }

        protected override void OnDisable()
        {
            _held = false;
            _ignored = false;
            base.OnDisable();
        }
    }
}
