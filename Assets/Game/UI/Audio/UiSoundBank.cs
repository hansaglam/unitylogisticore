using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The clips behind the interface sounds and the music (files in <c>Assets/Game/Audio</c>, licences in
    /// <c>docs/assets-lisanslar.md</c>). One asset, <c>Assets/Game/UI/Audio/Resources/UiSoundBank.asset</c>, loaded
    /// once per screen by <see cref="UiSoundPlayer"/>. The owner swaps a sound by dragging another clip into its
    /// field; the level-up jingle is the single <see cref="LevelUpJingle"/> field (default
    /// <see cref="DefaultLevelUpJingle"/>). Cues with several clips take them in turn.
    /// </summary>
    [CreateAssetMenu(menuName = "LogistiCore/UI Sound Bank", fileName = "UiSoundBank")]
    public sealed class UiSoundBank : ScriptableObject
    {
        /// <summary>Resources path of the bank.</summary>
        public const string ResourcePath = "UiSoundBank";

        /// <summary>The level-up jingle the bank ships with; ui_levelup_jingle_02 and _03 are the owner's alternatives.</summary>
        public const string DefaultLevelUpJingle = "ui_levelup_jingle_01";

        [SerializeField] AudioClip[] _click = new AudioClip[0];
        [SerializeField] AudioClip[] _select = new AudioClip[0];
        [SerializeField] AudioClip _back;
        [SerializeField] AudioClip _error;
        [SerializeField] AudioClip _panelOpen;
        [SerializeField] AudioClip _panelClose;
        [SerializeField] AudioClip _tabSwitch;
        [SerializeField] AudioClip _coinsLand;
        [SerializeField] AudioClip[] _countTick = new AudioClip[0];
        [SerializeField] AudioClip _rewardPopup;

        [Tooltip("The one level-up jingle. Default ui_levelup_jingle_01; drag _02 or _03 here to swap it.")]
        [SerializeField] AudioClip _levelUpJingle;

        [SerializeField] AudioClip _dailyClaim;

        [Tooltip("Background music tracks, looped in turn with a crossfade (music_calm_01; add music_calm_02 here when it exists).")]
        [SerializeField] AudioClip[] _music = new AudioClip[0];

        public AudioClip LevelUpJingle => _levelUpJingle;
        public int MusicCount => _music != null ? _music.Length : 0;

        public AudioClip Music(int index)
        {
            return _music != null && index >= 0 && index < _music.Length ? _music[index] : null;
        }

        /// <summary>How many clips <paramref name="cue"/> has (1 for single-clip cues that are set, else 0).</summary>
        public int Count(UiSoundCue cue)
        {
            switch (cue)
            {
                case UiSoundCue.Click: return Length(_click);
                case UiSoundCue.Select: return Length(_select);
                case UiSoundCue.CountTick: return Length(_countTick);
                default: return Single(cue) != null ? 1 : 0;
            }
        }

        /// <summary>Clip <paramref name="variant"/> of <paramref name="cue"/> (wrapped), or null when none is set.</summary>
        public AudioClip Clip(UiSoundCue cue, int variant)
        {
            switch (cue)
            {
                case UiSoundCue.Click: return Pick(_click, variant);
                case UiSoundCue.Select: return Pick(_select, variant);
                case UiSoundCue.CountTick: return Pick(_countTick, variant);
                default: return Single(cue);
            }
        }

        /// <summary>Fills the bank from code (tests and the editor's check).</summary>
        internal void Set(UiSoundCue cue, params AudioClip[] clips)
        {
            var first = clips != null && clips.Length > 0 ? clips[0] : null;
            switch (cue)
            {
                case UiSoundCue.Click: _click = clips; break;
                case UiSoundCue.Select: _select = clips; break;
                case UiSoundCue.CountTick: _countTick = clips; break;
                case UiSoundCue.Back: _back = first; break;
                case UiSoundCue.Error: _error = first; break;
                case UiSoundCue.PanelOpen: _panelOpen = first; break;
                case UiSoundCue.PanelClose: _panelClose = first; break;
                case UiSoundCue.TabSwitch: _tabSwitch = first; break;
                case UiSoundCue.CoinsLand: _coinsLand = first; break;
                case UiSoundCue.RewardPopup: _rewardPopup = first; break;
                case UiSoundCue.LevelUp: _levelUpJingle = first; break;
                case UiSoundCue.DailyClaim: _dailyClaim = first; break;
            }
        }

        internal void SetMusic(params AudioClip[] tracks)
        {
            _music = tracks ?? new AudioClip[0];
        }

        AudioClip Single(UiSoundCue cue)
        {
            switch (cue)
            {
                case UiSoundCue.Back: return _back;
                case UiSoundCue.Error: return _error;
                case UiSoundCue.PanelOpen: return _panelOpen;
                case UiSoundCue.PanelClose: return _panelClose;
                case UiSoundCue.TabSwitch: return _tabSwitch;
                case UiSoundCue.CoinsLand: return _coinsLand;
                case UiSoundCue.RewardPopup: return _rewardPopup;
                case UiSoundCue.LevelUp: return _levelUpJingle;
                case UiSoundCue.DailyClaim: return _dailyClaim;
                default: return null;
            }
        }

        static int Length(AudioClip[] clips)
        {
            return clips != null ? clips.Length : 0;
        }

        static AudioClip Pick(AudioClip[] clips, int variant)
        {
            if (clips == null || clips.Length == 0)
                return null;
            var i = variant % clips.Length;
            if (i < 0)
                i += clips.Length;
            return clips[i];
        }
    }
}
