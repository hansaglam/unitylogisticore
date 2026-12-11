using LogistiCore.Facility;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Plays the interface sounds of one screen (14 Dec "Ses ve vitrin"): button click, select, back, error,
    /// panel open and close, tab switch, the coins landing on the LGC slot, the count-up ticks (throttled), the
    /// reward popup, the level-up jingle (the music ducks under it) and the daily claim; and asks for the short
    /// vibrations (<see cref="UiHaptics"/>). The music of the screen (<see cref="UiMusic"/>) sits on the same
    /// object.
    /// <para>
    /// One per screen canvas (<see cref="For"/>), like <see cref="RewardFly"/>; no singleton: a scene load takes
    /// it away with its screen. Sources are made once, so playing does not allocate: one chrome voice for every
    /// button, panel, tab and error sound, a pool of <see cref="UiSoundMix.HighVoices"/> one-shot voices for the
    /// reward sounds (a play picks a free voice, or the oldest, and always sets its clip) and one for the jingle.
    /// Volumes come from <see cref="AudioPreferences"/>: 0 starts nothing. Effects quality Low uses fewer reward
    /// voices and no count-up ticks.
    /// </para>
    /// <para>
    /// No stacking (15 Dec): chrome sounds share the one chrome voice, so two never overlap. Inside
    /// <see cref="UiSoundMix.ChromeWindowSeconds"/> a new chrome cue of the same or higher
    /// <see cref="UiSoundMix.ChromePriority"/> cuts the one playing and a lower one is skipped (tab switch over
    /// back/error over panel/select over click). A reward sound of the same tap
    /// (<see cref="UiSoundMix.IsTapReward"/>) cuts the chrome sound and keeps chrome quiet for the rest of the
    /// window; the count-up ticks are left alone.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiSoundPlayer : MonoBehaviour
    {
        public const string ObjectName = "UiSound";

        /// <summary>Interface chrome stays quiet this long after the screen is built (panels opening on load).</summary>
        public const float SettleSeconds = 0.4f;

        readonly AudioSource[] _voices = new AudioSource[UiSoundMix.HighVoices];
        readonly int[] _voiceCue = new int[UiSoundMix.HighVoices];
        readonly float[] _lastPlayed = new float[UiSoundMix.CueCount];
        readonly int[] _variant = new int[UiSoundMix.CueCount];
        AudioSource _chrome;
        AudioSource _jingle;
        UiMusic _music;
        UiSoundBank _bank;
        AudioPreferences _preferences;
        FacilityEffectsSettings _effects;
        UiHaptics _haptics;
        int _next;
        int _chromeFrame = -1;
        float _chromeAt = float.NegativeInfinity;
        UiSoundCue _chromeCue;
        bool _chromeLive;
        int _rewardFrame = -1;
        float _rewardAt = float.NegativeInfinity;
        int _plays;
        float _quietUntil;
        bool _built;

        /// <summary>The audio choices this screen uses; Settings writes through it so changes apply at once.</summary>
        public AudioPreferences Preferences => _preferences ??= new AudioPreferences();

        public UiHaptics Haptics => _haptics ??= new UiHaptics();

        public UiSoundBank Bank => _bank;

        /// <summary>The screen's music, once <see cref="StartMusic"/> ran.</summary>
        public UiMusic Music => _music;

        /// <summary>The cue a voice played last (-1 when none); tests read it.</summary>
        internal int VoiceCue(int index) => index >= 0 && index < _voiceCue.Length ? _voiceCue[index] : -1;

        internal AudioSource Voice(int index) => index >= 0 && index < _voices.Length ? _voices[index] : null;

        internal AudioSource JingleSource => _jingle;

        /// <summary>The one voice every chrome sound plays on (tests).</summary>
        internal AudioSource ChromeSource => _chrome;

        /// <summary>The chrome cue that took the chrome voice last (tests).</summary>
        internal UiSoundCue ChromeCue => _chromeCue;

        /// <summary>True while the last chrome sound was not cut by a reward sound (tests).</summary>
        internal bool ChromeLive => _chromeLive;

        /// <summary>How many sounds started on this screen (tests).</summary>
        internal int Plays => _plays;

        /// <summary>Tests pick the Effects quality.</summary>
        internal FacilityEffectsSettings EffectsSettings
        {
            get => _effects;
            set => _effects = value;
        }

        /// <summary>Uses <paramref name="preferences"/> instead of the stored ones (tests).</summary>
        internal void UsePreferences(AudioPreferences preferences)
        {
            _preferences = preferences;
            if (_music != null)
                _music.UsePreferences(Preferences);
        }

        /// <summary>Uses <paramref name="bank"/> instead of the Resources bank (tests).</summary>
        internal void UseBank(UiSoundBank bank)
        {
            _bank = bank;
        }

        /// <summary>Lets chrome sounds play at once (tests; the game waits <see cref="SettleSeconds"/>).</summary>
        internal void SkipSettle()
        {
            _quietUntil = float.NegativeInfinity;
        }

        /// <summary>
        /// The player of the canvas <paramref name="anywhere"/> is on (its root canvas). In play mode it is
        /// created on first use; in the editor only an existing one is returned.
        /// </summary>
        public static UiSoundPlayer For(Component anywhere)
        {
            if (anywhere == null)
                return null;
            var canvas = anywhere.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform : null;
            if (root == null)
                return null;
            var existing = root.Find(ObjectName);
            if (existing != null && existing.TryGetComponent<UiSoundPlayer>(out var found))
                return found;
            return Application.isPlaying ? Attach(root) : null;
        }

        /// <summary>The existing player of <paramref name="anywhere"/>'s root canvas, never creating one.</summary>
        public static UiSoundPlayer Find(Component anywhere)
        {
            if (anywhere == null)
                return null;
            var canvas = anywhere.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform : null;
            if (root == null)
                return null;
            var existing = root.Find(ObjectName);
            return existing != null && existing.TryGetComponent<UiSoundPlayer>(out var found) ? found : null;
        }

        /// <summary>The player under <paramref name="root"/>, created once with the Resources bank.</summary>
        public static UiSoundPlayer Attach(Transform root)
        {
            if (root == null)
                return null;
            var existing = root.Find(ObjectName);
            if (existing != null && existing.TryGetComponent<UiSoundPlayer>(out var found))
                return found;

            var item = new GameObject(ObjectName);
            ShellWidgets.Mark(item);
            item.transform.SetParent(root, false);
            var player = item.AddComponent<UiSoundPlayer>();
            player.Build();
            player._bank = Resources.Load<UiSoundBank>(UiSoundBank.ResourcePath);
            return player;
        }

        /// <summary>Plays <paramref name="cue"/> on the screen of <paramref name="anywhere"/>; false when nothing played.</summary>
        public static bool Play(Component anywhere, UiSoundCue cue)
        {
            var player = For(anywhere);
            return player != null && player.Play(cue);
        }

        /// <summary>A vibration for <paramref name="moment"/> on the screen of <paramref name="anywhere"/>.</summary>
        public static bool Pulse(Component anywhere, UiHapticMoment moment)
        {
            var player = For(anywhere);
            return player != null && player.Pulse(moment);
        }

        public bool Play(UiSoundCue cue)
        {
            return Play(cue, Time.unscaledTime, Time.frameCount);
        }

        public bool Pulse(UiHapticMoment moment)
        {
            return Haptics.Pulse(moment, Preferences, Time.unscaledTime);
        }

        /// <summary>
        /// Starts (or keeps) the screen's music for <paramref name="tab"/>'s screen: the map a little lower than
        /// the Facility.
        /// </summary>
        public UiMusic StartMusic(AppTab tab)
        {
            if (_music == null)
            {
                _music = GetComponent<UiMusic>();
                if (_music == null)
                    _music = gameObject.AddComponent<UiMusic>();
            }

            _music.UsePreferences(Preferences);
            _music.EffectsSettings = _effects;
            _music.Begin(_bank, UiSoundMix.SceneMusic(tab));
            return _music;
        }

        /// <summary>
        /// One play at <paramref name="now"/> (unscaled seconds) in frame <paramref name="frame"/>; tests drive the
        /// clock. False when the volume is 0, the cue has no clip, it repeats too soon, or (chrome) a chrome cue of
        /// higher priority or a reward sound holds the window.
        /// </summary>
        internal bool Play(UiSoundCue cue, float now, int frame)
        {
            if (!UiSoundMix.IsDefined(cue) || _bank == null)
                return false;
            Build();

            var volume = UiSoundMix.Volume(cue, Preferences.SfxVolume);
            if (!UiSoundMix.Audible(volume))
                return false;

            var chrome = UiSoundMix.IsChrome(cue);
            // The tab switch is played as the new screen starts, so it is the one chrome sound not held back.
            if (chrome && cue != UiSoundCue.TabSwitch && now < _quietUntil)
                return false;

            var index = (int)cue;
            if (now - _lastPlayed[index] < UiSoundMix.MinGap(cue))
                return false;

            var quality = UiFeel.Read(ref _effects);
            if (cue == UiSoundCue.CountTick && !UiSoundMix.CountTicks(quality))
                return false;

            var clip = _bank.Clip(cue, _variant[index]);
            if (clip == null)
                return false;

            AudioSource source;
            if (chrome)
            {
                // A reward of the same tap speaks for it; otherwise the higher priority keeps the window.
                if (Within(now, frame, _rewardAt, _rewardFrame))
                    return false;
                if (_chromeFrame >= 0 && Within(now, frame, _chromeAt, _chromeFrame) && !UiSoundMix.ChromeWins(cue, _chromeCue))
                    return false;
                source = _chrome;
                // One chrome voice: whatever it still plays is cut, never stacked.
                source.Stop();
            }
            else if (cue == UiSoundCue.LevelUp)
            {
                source = _jingle;
            }
            else
            {
                var voice = NextVoice(UiSoundMix.Voices(quality));
                source = _voices[voice];
                _voiceCue[voice] = index;
            }

            if (UiSoundMix.IsTapReward(cue))
            {
                if (_chromeLive && Within(now, frame, _chromeAt, _chromeFrame))
                {
                    _chrome.Stop();
                    _chromeLive = false;
                }

                _rewardAt = now;
                _rewardFrame = frame;
            }

            source.clip = clip;
            source.volume = volume;
            source.Play();
            _plays++;
            _lastPlayed[index] = now;
            _variant[index] = (_variant[index] + 1) & 0x3fffffff;
            if (chrome)
            {
                _chromeFrame = frame;
                _chromeAt = now;
                _chromeCue = cue;
                _chromeLive = true;
            }

            if (cue == UiSoundCue.LevelUp && _music != null)
                _music.Duck(clip.length);
            return true;
        }

        /// <summary>True when (<paramref name="now"/>, <paramref name="frame"/>) is the same tap as a sound started at <paramref name="at"/>.</summary>
        static bool Within(float now, int frame, float at, int atFrame)
        {
            if (frame == atFrame)
                return true;
            var since = now - at;
            return since >= 0f && since < UiSoundMix.ChromeWindowSeconds;
        }

        /// <summary>A free voice among the first <paramref name="limit"/>, else the next in turn (the oldest).</summary>
        int NextVoice(int limit)
        {
            limit = Mathf.Clamp(limit, 1, _voices.Length);
            for (var n = 0; n < limit; n++)
            {
                var i = (_next + n) % limit;
                if (!_voices[i].isPlaying)
                {
                    _next = (i + 1) % limit;
                    return i;
                }
            }

            var oldest = _next % limit;
            _next = (oldest + 1) % limit;
            return oldest;
        }

        void Awake()
        {
            Build();
        }

        void Build()
        {
            if (_built)
                return;
            _built = true;
            _quietUntil = Application.isPlaying ? Time.unscaledTime + SettleSeconds : float.NegativeInfinity;
            for (var i = 0; i < _lastPlayed.Length; i++)
                _lastPlayed[i] = float.NegativeInfinity;
            for (var i = 0; i < _voices.Length; i++)
            {
                _voices[i] = NewSource(gameObject, 128);
                _voiceCue[i] = -1;
            }

            _chrome = NewSource(gameObject, 96);
            _jingle = NewSource(gameObject, 64);
        }

        /// <summary>A 2D, non-looping source that does not play on its own.</summary>
        internal static AudioSource NewSource(GameObject host, int priority)
        {
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.priority = priority;
            source.dopplerLevel = 0f;
            source.bypassReverbZones = true;
            return source;
        }
    }
}
