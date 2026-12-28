using LogistiCore.Facility;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Fades a panel in over <see cref="UiFeel.TransitionSeconds"/> each time it is shown (play mode only):
    /// management modules (Contracts, Fleet, Warehouses, Deliveries) when the player switches tabs, and the
    /// shell's overlay panels. Only the alpha of its own <see cref="CanvasGroup"/> moves, so no size, position
    /// or hit area changes and taps work from the first frame. Effects quality Low shows panels at once.
    /// It is not added where a CanvasGroup already belongs to other code. Showing plays the panel-open sound and
    /// hiding the panel-close sound (<see cref="UiSoundPlayer"/>; quiet while a screen is still being built).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiPanelFade : MonoBehaviour
    {
        CanvasGroup _group;
        float _elapsed;
        float _duration;
        bool _running;
        FacilityEffectsSettings _effects;

        /// <summary>
        /// Set while two halves of one panel change places: the one that comes is there at once and nothing sounds, as the
        /// panel stays open for the player.
        /// </summary>
        internal bool Quiet { get; set; }

        public bool Running => _running;
        public float Alpha => _group != null ? _group.alpha : 1f;

        /// <summary>Tests pick the Effects quality.</summary>
        internal FacilityEffectsSettings EffectsSettings
        {
            get => _effects;
            set => _effects = value;
        }

        /// <summary>Adds the fade to <paramref name="target"/>; null when another CanvasGroup is already there.</summary>
        public static UiPanelFade Attach(GameObject target)
        {
            if (target == null)
                return null;
            if (target.TryGetComponent<UiPanelFade>(out var existing))
                return existing;
            if (target.TryGetComponent<CanvasGroup>(out _))
                return null;

            var fade = target.AddComponent<UiPanelFade>();
            fade._group = target.AddComponent<CanvasGroup>();
            return fade;
        }

        void OnEnable()
        {
            if (!Application.isPlaying)
                return;
            if (Quiet)
            {
                Begin(FacilityEffectsQuality.Low);
                return;
            }

            Begin(UiFeel.Read(ref _effects));
            UiSoundPlayer.Play(this, UiSoundCue.PanelOpen);
        }

        void OnDisable()
        {
            // Only a player already on the screen: while a scene unloads nothing new is built.
            if (!Quiet && Application.isPlaying && gameObject.scene.isLoaded)
            {
                var player = UiSoundPlayer.Find(this);
                if (player != null && player.isActiveAndEnabled)
                    player.Play(UiSoundCue.PanelClose);
            }

            _running = false;
            if (_group != null)
                _group.alpha = 1f;
        }

        /// <summary>Starts the fade for <paramref name="quality"/>; Low shows the panel at once.</summary>
        internal void Begin(FacilityEffectsQuality quality)
        {
            if (_group == null)
                TryGetComponent(out _group);
            _duration = UiFeel.Transition(quality);
            _elapsed = 0f;
            _running = _duration > 0f && _group != null;
            if (_group != null)
                _group.alpha = _running ? 0f : 1f;
        }

        void Update()
        {
            if (_running)
                Step(Time.unscaledDeltaTime);
        }

        /// <summary>Advances the fade (tests drive it directly). Long frames are clamped so a hitch does not skip it.</summary>
        internal void Step(float seconds)
        {
            if (!_running)
                return;
            _elapsed += Mathf.Clamp(seconds, 0f, 1f / 30f);
            var t = Mathf.Clamp01(_elapsed / _duration);
            _group.alpha = UiFeel.EaseOutCubic(t);
            if (t >= 1f)
            {
                _group.alpha = 1f;
                _running = false;
            }
        }
    }
}
