using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The device vibration behind <see cref="UiHaptics"/>. Today <see cref="HandheldHaptics"/>; a richer native
    /// implementation (iOS impact styles, Android amplitude) can replace it later without touching the callers.
    /// </summary>
    internal interface IHapticsDevice
    {
        bool Supported { get; }
        void Pulse(UiHapticMoment moment);
    }

    /// <summary><see cref="Handheld.Vibrate"/> on Android and iOS players; nothing in the editor or elsewhere.</summary>
    internal sealed class HandheldHaptics : IHapticsDevice
    {
        public bool Supported
        {
            get
            {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        public void Pulse(UiHapticMoment moment)
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }

    /// <summary>
    /// The one place the interface asks for a vibration: on reward collect, level-up and claims. It respects
    /// Settings → Vibration (<see cref="AudioPreferences.HapticsEnabled"/>), keeps at least
    /// <see cref="UiSoundMix.HapticGapSeconds"/> between pulses (never per frame) and does nothing where the
    /// device has no vibration. Owned by the screen's <see cref="UiSoundPlayer"/>; no static state.
    /// </summary>
    public sealed class UiHaptics
    {
        IHapticsDevice _device;
        float _last = float.NegativeInfinity;

        public UiHaptics()
            : this(null)
        {
        }

        internal UiHaptics(IHapticsDevice device)
        {
            _device = device ?? new HandheldHaptics();
        }

        /// <summary>Tests (and a future native plugin) replace the device.</summary>
        internal IHapticsDevice Device
        {
            get => _device;
            set => _device = value ?? new HandheldHaptics();
        }

        /// <summary>
        /// A light pulse for <paramref name="moment"/> at <paramref name="now"/> (unscaled seconds); true when the
        /// device was asked to vibrate.
        /// </summary>
        public bool Pulse(UiHapticMoment moment, AudioPreferences preferences, float now)
        {
            if (preferences == null || !preferences.HapticsEnabled)
                return false;
            if (_device == null || !_device.Supported)
                return false;
            if (now - _last < UiSoundMix.HapticGapSeconds)
                return false;

            _last = now;
            _device.Pulse(moment);
            return true;
        }
    }
}
