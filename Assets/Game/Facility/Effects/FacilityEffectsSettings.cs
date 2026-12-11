using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>Where the quality choice is kept. The game uses <see cref="PlayerPrefsEffectsPreferences"/>; tests use a fake.</summary>
    internal interface IFacilityEffectsPreferences
    {
        bool TryRead(out int value);
        void Write(int value);
        void Clear();
    }

    /// <summary>The effects quality as a local display preference on this device (not game state, never sent to the backend).</summary>
    internal sealed class PlayerPrefsEffectsPreferences : IFacilityEffectsPreferences
    {
        public const string Key = "logisticore.display.effects_quality";

        public bool TryRead(out int value)
        {
            if (!PlayerPrefs.HasKey(Key))
            {
                value = 0;
                return false;
            }

            value = PlayerPrefs.GetInt(Key, 0);
            return true;
        }

        public void Write(int value)
        {
            PlayerPrefs.SetInt(Key, value);
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// The "Effects quality" setting: the player's stored choice, or the device's default
    /// (<see cref="FacilityEffectsLevels.DefaultFor"/>) until they choose. No static state: Settings and the Facility
    /// effects each hold their own instance and read the same preference, so a change in Settings reaches the effects
    /// on their next look (<see cref="FacilityEffects.SettingsPollSeconds"/>). Reading does not allocate.
    /// </summary>
    public sealed class FacilityEffectsSettings
    {
        readonly IFacilityEffectsPreferences _preferences;
        readonly bool _hasDevice;
        readonly FacilityDeviceCapability _device;
        bool _defaultKnown;
        FacilityEffectsQuality _default;

        public FacilityEffectsSettings()
            : this(new PlayerPrefsEffectsPreferences(), false, default)
        {
        }

        internal FacilityEffectsSettings(IFacilityEffectsPreferences preferences, FacilityDeviceCapability device)
            : this(preferences, true, device)
        {
        }

        FacilityEffectsSettings(IFacilityEffectsPreferences preferences, bool hasDevice, FacilityDeviceCapability device)
        {
            _preferences = preferences ?? new PlayerPrefsEffectsPreferences();
            _hasDevice = hasDevice;
            _device = device;
        }

        /// <summary>The level chosen from the device, used until the player picks one.</summary>
        public FacilityEffectsQuality Default
        {
            get
            {
                if (!_defaultKnown)
                {
                    _default = FacilityEffectsLevels.DefaultFor(_hasDevice ? _device : FacilityDeviceCapability.Current());
                    _defaultKnown = true;
                }

                return _default;
            }
        }

        /// <summary>True once the player has picked a level in Settings.</summary>
        public bool HasChoice => _preferences.TryRead(out var value) && FacilityEffectsLevels.IsDefined(value);

        /// <summary>The level in use: the player's choice, else <see cref="Default"/>. An unknown stored number counts as no choice.</summary>
        public FacilityEffectsQuality Current
        {
            get
            {
                if (_preferences.TryRead(out var value) && FacilityEffectsLevels.IsDefined(value))
                    return (FacilityEffectsQuality)value;
                return Default;
            }
        }

        public void Set(FacilityEffectsQuality quality)
        {
            if (!FacilityEffectsLevels.IsDefined((int)quality))
                return;
            _preferences.Write((int)quality);
        }

        /// <summary>Forgets the choice so the device default applies again.</summary>
        internal void Clear()
        {
            _preferences.Clear();
        }
    }
}
