using LogistiCore.Facility;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>The interface sounds (14 Dec). The clip behind each is in <see cref="UiSoundBank"/>.</summary>
    public enum UiSoundCue
    {
        Click = 0,
        Select = 1,
        Back = 2,
        Error = 3,
        PanelOpen = 4,
        PanelClose = 5,
        TabSwitch = 6,
        CoinsLand = 7,
        CountTick = 8,
        RewardPopup = 9,
        LevelUp = 10,
        DailyClaim = 11
    }

    /// <summary>When a short vibration is allowed (Settings → Vibration); never per frame.</summary>
    public enum UiHapticMoment
    {
        RewardCollect = 0,
        LevelUp = 1,
        Claim = 2
    }

    /// <summary>
    /// The mix rules of the interface sounds and the music: per-cue gain and repeat limit, how many voices each
    /// Effects quality allows, the music's level per screen and its duck under the level-up jingle. Pure
    /// functions, no state, no allocation; the volumes the player chose (<see cref="AudioPreferences"/>)
    /// multiply everything, so 0 is silence.
    /// </summary>
    public static class UiSoundMix
    {
        public const int CueCount = 12;

        /// <summary>The pooled one-shot voices on High, Medium and Low (old devices).</summary>
        public const int HighVoices = 8;
        public const int MediumVoices = 6;
        public const int LowVoices = 4;

        /// <summary>The music under the interface: its share of the player's music volume.</summary>
        public const float MusicMix = 0.6f;

        /// <summary>The map keeps the music a little lower than the Facility (the map is read, the yard is watched).</summary>
        public const float MapMusic = 0.8f;
        public const float FacilityMusic = 1f;
        public const float OtherMusic = 0.9f;

        /// <summary>Music level while the level-up jingle plays, and how fast it dips and comes back.</summary>
        public const float DuckLevel = 0.3f;
        public const float DuckAttackSeconds = 0.08f;
        public const float DuckReleaseSeconds = 0.6f;

        /// <summary>Crossfade between music tracks (and the fade-in when a screen starts).</summary>
        public const float CrossfadeSeconds = 2.5f;
        public const float FadeInSeconds = 0.6f;

        /// <summary>Below this the sound is not started at all.</summary>
        public const float Silent = 0.0001f;

        /// <summary>Shortest gap between two vibrations.</summary>
        public const float HapticGapSeconds = 0.6f;

        public static bool IsDefined(UiSoundCue cue)
        {
            return (int)cue >= 0 && (int)cue < CueCount;
        }

        /// <summary>The cue's own level before the player's effects volume.</summary>
        public static float Gain(UiSoundCue cue)
        {
            switch (cue)
            {
                case UiSoundCue.Click: return 0.55f;
                case UiSoundCue.Select: return 0.6f;
                case UiSoundCue.Back: return 0.55f;
                case UiSoundCue.Error: return 0.7f;
                case UiSoundCue.PanelOpen: return 0.45f;
                case UiSoundCue.PanelClose: return 0.45f;
                case UiSoundCue.TabSwitch: return 0.5f;
                case UiSoundCue.CoinsLand: return 0.8f;
                case UiSoundCue.CountTick: return 0.3f;
                case UiSoundCue.RewardPopup: return 0.7f;
                case UiSoundCue.LevelUp: return 0.9f;
                case UiSoundCue.DailyClaim: return 0.85f;
                default: return 0f;
            }
        }

        /// <summary>Shortest gap between two plays of the same cue; the count-up ticks are throttled hardest.</summary>
        public static float MinGap(UiSoundCue cue)
        {
            switch (cue)
            {
                case UiSoundCue.CountTick: return 0.075f;
                case UiSoundCue.Click: return 0.04f;
                case UiSoundCue.CoinsLand: return 0.12f;
                case UiSoundCue.LevelUp: return 1f;
                case UiSoundCue.DailyClaim: return 0.3f;
                default: return 0.05f;
            }
        }

        /// <summary>
        /// How long a chrome sound holds the single chrome voice against another one (15 Dec): inside this window
        /// a new chrome cue of the same or higher <see cref="ChromePriority"/> cuts the one playing, a lower one is
        /// skipped; after it, the next chrome cue simply takes the voice. One tap, one sound.
        /// </summary>
        public const float ChromeWindowSeconds = 0.25f;

        /// <summary>
        /// Interface chrome (buttons, panels, tabs, errors). All of it plays on one voice, so two chrome sounds
        /// never overlap (<see cref="ChromeWindowSeconds"/>).
        /// </summary>
        public static bool IsChrome(UiSoundCue cue)
        {
            return cue <= UiSoundCue.TabSwitch;
        }

        /// <summary>The generic button click gives way to every more specific chrome cue.</summary>
        public static bool IsGeneric(UiSoundCue cue)
        {
            return cue == UiSoundCue.Click;
        }

        /// <summary>
        /// Which chrome cue wins inside <see cref="ChromeWindowSeconds"/>: the tab switch above everything (a tab
        /// switch is heard as exactly one tab sound, never the panels it opens or closes), then back and error,
        /// then panel open/close and select, and the generic click last. -1 for cues that are not chrome.
        /// </summary>
        public static int ChromePriority(UiSoundCue cue)
        {
            switch (cue)
            {
                case UiSoundCue.TabSwitch: return 3;
                case UiSoundCue.Back:
                case UiSoundCue.Error: return 2;
                case UiSoundCue.PanelOpen:
                case UiSoundCue.PanelClose:
                case UiSoundCue.Select: return 1;
                case UiSoundCue.Click: return 0;
                default: return -1;
            }
        }

        /// <summary>
        /// The reward sounds a tap can start (coins landing, reward popup, level-up jingle, daily claim). They keep
        /// their own voices, but inside <see cref="ChromeWindowSeconds"/> of the same tap they win over chrome: a
        /// chrome sound already playing is cut and a chrome cue right after is skipped. The count-up ticks are not
        /// tap sounds and never touch chrome.
        /// </summary>
        public static bool IsTapReward(UiSoundCue cue)
        {
            switch (cue)
            {
                case UiSoundCue.CoinsLand:
                case UiSoundCue.RewardPopup:
                case UiSoundCue.LevelUp:
                case UiSoundCue.DailyClaim:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// The rule inside the window: true when <paramref name="next"/> takes the chrome voice from
        /// <paramref name="playing"/> (same or higher priority), false when it is skipped.
        /// </summary>
        public static bool ChromeWins(UiSoundCue next, UiSoundCue playing)
        {
            return ChromePriority(next) >= ChromePriority(playing);
        }

        /// <summary>The final volume of one play: the cue's gain times the player's effects volume (0–1).</summary>
        public static float Volume(UiSoundCue cue, float sfxVolume)
        {
            if (float.IsNaN(sfxVolume))
                return 0f;
            return Gain(cue) * Mathf.Clamp01(sfxVolume);
        }

        public static bool Audible(float volume)
        {
            return volume > Silent;
        }

        public static int Voices(FacilityEffectsQuality quality)
        {
            switch (quality)
            {
                case FacilityEffectsQuality.High: return HighVoices;
                case FacilityEffectsQuality.Medium: return MediumVoices;
                default: return LowVoices;
            }
        }

        /// <summary>Count-up ticks only where the number counts (Low shows the new number at once, silently).</summary>
        public static bool CountTicks(FacilityEffectsQuality quality)
        {
            return UiFeel.CountUp(quality);
        }

        /// <summary>Crossfade length between tracks; Low switches with a short fade instead (one stream at a time).</summary>
        public static float Crossfade(FacilityEffectsQuality quality)
        {
            return quality == FacilityEffectsQuality.Low ? 0f : CrossfadeSeconds;
        }

        /// <summary>The music's level on the screen of <paramref name="tab"/>.</summary>
        public static float SceneMusic(AppTab tab)
        {
            switch (tab)
            {
                case AppTab.WorldMap: return MapMusic;
                case AppTab.Facility: return FacilityMusic;
                default: return OtherMusic;
            }
        }

        /// <summary>The music source volume: player's music volume × mix × screen level × duck × fade.</summary>
        public static float MusicVolume(float musicVolume, float scene, float duck, float fade)
        {
            if (float.IsNaN(musicVolume))
                return 0f;
            return Mathf.Clamp01(musicVolume) * MusicMix * Mathf.Clamp01(scene) * Mathf.Clamp01(duck) * Mathf.Clamp01(fade);
        }

        /// <summary>
        /// The duck multiplier <paramref name="elapsed"/> seconds into a duck that holds for
        /// <paramref name="hold"/> seconds: dips to <see cref="DuckLevel"/>, holds, then comes back to 1.
        /// </summary>
        public static float Duck(float elapsed, float hold)
        {
            if (elapsed < 0f || float.IsNaN(elapsed))
                return 1f;
            if (elapsed < DuckAttackSeconds)
                return Mathf.Lerp(1f, DuckLevel, elapsed / DuckAttackSeconds);
            var held = DuckAttackSeconds + Mathf.Max(0f, hold);
            if (elapsed < held)
                return DuckLevel;
            var back = (elapsed - held) / DuckReleaseSeconds;
            if (back >= 1f)
                return 1f;
            return Mathf.Lerp(DuckLevel, 1f, back);
        }

        /// <summary>True once a duck of <paramref name="hold"/> seconds is over.</summary>
        public static bool DuckDone(float elapsed, float hold)
        {
            return elapsed >= DuckAttackSeconds + Mathf.Max(0f, hold) + DuckReleaseSeconds;
        }
    }
}
