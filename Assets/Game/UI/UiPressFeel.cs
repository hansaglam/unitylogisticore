using System.Collections.Generic;
using LogistiCore.Facility;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The press feel of a shell button: while a finger is down it shrinks a little and darkens slightly, and it
    /// springs back on release. The one component every shell button shares (<see cref="AttachAll"/>, swept
    /// from <see cref="AppMoments"/> on every screen, so buttons built later get it too).
    /// <para>
    /// The laid-out size never changes: only the scale moves and it returns to exactly 1. The tint uses the
    /// renderer's colour multiplier, never <see cref="Graphic.color"/>, and is skipped for buttons whose own
    /// transition already tints. Effects quality Low keeps the tint and drops the scale. Idle the component is
    /// disabled; a press runs it for about a fifth of a second without allocating.
    /// </para>
    /// <para>
    /// A completed tap also plays the screen's button sound (<see cref="UiSoundPlayer"/>): the back sound for
    /// close buttons (named "...Close"), else the click. A panel, tab or select sound started by the same tap
    /// replaces the click, so one tap is heard once. Skipped buttons (backdrops, cards) make no sound, and
    /// silenced buttons (<see cref="Silence"/>: the bottom tabs, which play the tab sound themselves) keep the
    /// press feel without a click.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiPressFeel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        public const float PressedScale = 0.94f;
        public const float PressSeconds = 0.07f;
        public const float ReleaseSeconds = 0.14f;
        public const float TintSeconds = 0.06f;

        static readonly Color PressTint = new Color(0.86f, 0.86f, 0.86f, 1f);

        Selectable _selectable;
        bool _skip;
        bool _silent;
        float _press;
        bool _down;
        bool _scales = true;
        FacilityEffectsSettings _effects;
        bool _roleKnown;
        bool _back;
        float _pressedScale = PressedScale;
        RectTransform _drop;
        float _dropUnits;
        bool _held;

        /// <summary>0 at rest, 1 fully pressed.</summary>
        public float Pressed => _press;

        public bool IsDown => _down;

        /// <summary>Tests pick the Effects quality.</summary>
        internal FacilityEffectsSettings EffectsSettings
        {
            get => _effects;
            set => _effects = value;
        }

        /// <summary>Adds the feel to <paramref name="button"/> once.</summary>
        public static UiPressFeel Add(Selectable button)
        {
            if (button == null)
                return null;
            if (button.TryGetComponent<UiPressFeel>(out var existing))
                return existing;
            var feel = button.gameObject.AddComponent<UiPressFeel>();
            feel.enabled = false;
            return feel;
        }

        /// <summary>
        /// Marks <paramref name="button"/> as one that must not move when pressed (a full-screen backdrop or a
        /// card that only swallows taps); the sweep then leaves it alone.
        /// </summary>
        public static void Skip(Selectable button)
        {
            var feel = Add(button);
            if (feel != null)
                feel._skip = true;
        }

        /// <summary>True for a button marked with <see cref="Skip"/>.</summary>
        public bool Skipped => _skip;

        /// <summary>
        /// Keeps the press feel of <paramref name="button"/> but drops its click: the button plays its own sound
        /// (the bottom tabs play the one tab sound).
        /// </summary>
        public static UiPressFeel Silence(Selectable button)
        {
            var feel = Add(button);
            if (feel != null)
                feel._silent = true;
            return feel;
        }

        /// <summary>True for a button marked with <see cref="Silence"/>.</summary>
        public bool Silenced => _silent;

        /// <summary>
        /// How far this button shrinks when pressed: <see cref="PressedScale"/> for an icon button (the default),
        /// <see cref="UiFeel.SoftPressScale"/> for the wider secondary and text buttons.
        /// </summary>
        public UiPressFeel Shrink(float pressedScale)
        {
            _pressedScale = Mathf.Clamp(pressedScale, 0.5f, 1f);
            return this;
        }

        /// <summary>
        /// Makes this the primary button's feel: pressed, <paramref name="face"/> drops by
        /// <paramref name="units"/> onto the edge under it and nothing shrinks, so the button keeps its size.
        /// </summary>
        public UiPressFeel Drop(RectTransform face, float units)
        {
            _drop = face;
            _dropUnits = units;
            ApplyDrop();
            return this;
        }

        /// <summary>Keeps a dropping button down (disabled or sending) or lets it up again.</summary>
        public void Hold(bool held)
        {
            _held = held;
            ApplyDrop();
        }

        /// <summary>
        /// Gives every button under <paramref name="root"/> the feel; returns how many were new. Uses
        /// <paramref name="buffer"/> so a repeated sweep does not allocate once the list has grown.
        /// </summary>
        public static int AttachAll(Transform root, List<Button> buffer)
        {
            if (root == null || buffer == null)
                return 0;

            buffer.Clear();
            root.GetComponentsInChildren(true, buffer);
            var added = 0;
            for (var i = 0; i < buffer.Count; i++)
            {
                var button = buffer[i];
                if (button == null || button.TryGetComponent<UiPressFeel>(out _))
                    continue;
                Add(button);
                added++;
            }

            buffer.Clear();
            return added;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
                return;
            Press(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            Press(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
                return;
            var cue = TapCue();
            if (cue.HasValue)
                UiSoundPlayer.Play(this, cue.Value);
        }

        /// <summary>The sound of a completed tap: none when skipped, silenced or not interactable, Back for close buttons, else Click.</summary>
        internal UiSoundCue? TapCue()
        {
            if (_skip || _silent)
                return null;
            if (_selectable == null)
                TryGetComponent(out _selectable);
            if (_selectable != null && !_selectable.IsInteractable())
                return null;
            if (!_roleKnown)
            {
                // Read the name once: Object.name allocates.
                _roleKnown = true;
                _back = IsBackName(gameObject.name);
            }

            return _back ? UiSoundCue.Back : UiSoundCue.Click;
        }

        /// <summary>Close and back buttons ("SettingsClose", "RewardClose", "Back") get the back sound.</summary>
        internal static bool IsBackName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            return name.EndsWith("Close", System.StringComparison.Ordinal) || name.EndsWith("Back", System.StringComparison.Ordinal);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_down)
                Press(false);
        }

        /// <summary>A finger went down (true) or up (false).</summary>
        internal void Press(bool down)
        {
            if (_skip)
                return;
            if (_selectable == null)
                TryGetComponent(out _selectable);
            if (down && _selectable != null && !_selectable.IsInteractable())
                return;
            if (_down == down)
                return;

            _down = down;
            if (down)
                _scales = UiFeel.PressScale(UiFeel.Read(ref _effects));
            Tint(down);
            if (!_scales)
            {
                _press = down ? 1f : 0f;
                transform.localScale = Vector3.one;
                return;
            }

            enabled = true;
        }

        void OnDisable()
        {
            _down = false;
            _press = 0f;
            transform.localScale = Vector3.one;
            ApplyDrop();
        }

        void ApplyDrop()
        {
            if (_drop == null)
                return;
            var depth = _held ? 1f : (_scales ? UiFeel.EaseOutCubic(_press) : 0f);
            var at = _drop.anchoredPosition;
            at.y = -_dropUnits * depth;
            _drop.anchoredPosition = at;
        }

        void Update()
        {
            if (!Application.isPlaying)
                return;
            if (!Step(Time.unscaledDeltaTime))
                enabled = false;
        }

        /// <summary>Moves the press towards the finger's state; false once at rest.</summary>
        internal bool Step(float seconds)
        {
            var target = _down ? 1f : 0f;
            var speed = _down ? 1f / PressSeconds : 1f / ReleaseSeconds;
            _press = Mathf.MoveTowards(_press, target, Mathf.Max(0f, seconds) * speed);
            if (!_scales)
                _press = target;

            if (_drop != null)
            {
                ApplyDrop();
                return _down || _press > 0f;
            }

            var s = _scales ? Mathf.Lerp(1f, _pressedScale, UiFeel.EaseOutCubic(_press)) : 1f;
            if (_press <= 0f)
                s = 1f;
            transform.localScale = new Vector3(s, s, 1f);
            return _down || _press > 0f;
        }

        void Tint(bool down)
        {
            if (_selectable == null)
                TryGetComponent(out _selectable);
            // A ColorTint button already darkens itself; two tints would fight over the same multiplier.
            if (_selectable != null && _selectable.transition == Selectable.Transition.ColorTint)
                return;
            var graphic = _selectable != null ? _selectable.targetGraphic : null;
            if (graphic == null)
                TryGetComponent(out graphic);
            if (graphic == null)
                return;
            graphic.CrossFadeColor(down ? PressTint : Color.white, TintSeconds, true, true);
        }
    }
}
