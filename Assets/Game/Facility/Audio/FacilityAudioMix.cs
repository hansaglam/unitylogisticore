using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>The looping sounds a Facility loop voice can play.</summary>
    public enum FacilityLoopSound
    {
        Engine = 0,
        Beeper = 1,
        Forklift = 2
    }

    /// <summary>The one-shot sounds of the Facility, by importance (a higher value may take a lower one's voice).</summary>
    public enum FacilityShotSound
    {
        DoorClank = 0,
        PalletDrop = 1,
        AirBrake = 2
    }

    /// <summary>
    /// How many voices each effects quality level gets (Settings → Effects quality). Sound stays on at every level; Low
    /// only plays fewer sounds at once and leaves the warehouse ambience out. Pure functions, no state.
    /// </summary>
    public static class FacilityAudioLevels
    {
        public const int MaxLoopVoices = 6;
        public const int MaxShotVoices = 4;

        public static int LoopVoices(FacilityEffectsQuality quality)
        {
            switch (quality)
            {
                case FacilityEffectsQuality.High: return MaxLoopVoices;
                case FacilityEffectsQuality.Medium: return 5;
                default: return 3;
            }
        }

        public static int ShotVoices(FacilityEffectsQuality quality)
        {
            switch (quality)
            {
                case FacilityEffectsQuality.High: return MaxShotVoices;
                case FacilityEffectsQuality.Medium: return 3;
                default: return 2;
            }
        }

        /// <summary>The warehouse ambience loop: off on Low (one streamed voice less on old devices).</summary>
        public static bool Ambience(FacilityEffectsQuality quality)
        {
            return quality != FacilityEffectsQuality.Low;
        }
    }

    /// <summary>
    /// Loudness and pan for a sound in the top-down Facility view. The camera is far back (orthographic, 80 m), so a
    /// literal 3D falloff from the listener would silence everything; instead a sound is full near the middle of the
    /// screen (the camera's focus) and fades towards and past the edges, a little quieter when zoomed out, and panned by
    /// its screen side. Distances are in half screen sizes (the screen's edges are at 1 across and up), so a landscape
    /// screen's sides are heard as well as its top and bottom. Pure functions on the viewport point, no state.
    /// </summary>
    public static class FacilityAudioFocus
    {
        /// <summary>Distance from the screen centre, in half screen sizes, inside which a sound is at full level.</summary>
        public const float InnerRadius = 0.45f;

        /// <summary>Distance from the screen centre, in half screen sizes, beyond which a sound is silent (just off screen).</summary>
        public const float OuterRadius = 1.35f;

        /// <summary>Orthographic sizes between which the zoom-out quietening runs.</summary>
        public const float NearSize = 10f;
        public const float FarSize = 50f;

        /// <summary>Level at <see cref="FarSize"/> and beyond.</summary>
        public const float FarGain = 0.55f;

        /// <summary>Pan at the screen's side edge, and the most a sound is panned.</summary>
        public const float EdgePan = 0.45f;
        public const float MaxPan = 0.5f;

        /// <summary>Below this a sound does not take a voice.</summary>
        public const float MinAudible = 0.03f;

        /// <summary>
        /// Distance of a viewport point (0..1, z in front of the camera) from the screen centre in half screen sizes;
        /// infinity behind the camera.
        /// </summary>
        public static float Radius(Vector3 viewport)
        {
            if (!(viewport.z > 0f))
                return float.PositiveInfinity;
            var dx = (viewport.x - 0.5f) * 2f;
            var dy = (viewport.y - 0.5f) * 2f;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Level 0..1 for a viewport point at a camera's orthographic size.</summary>
        public static float Gain(Vector3 viewport, float orthographicSize)
        {
            var r = Radius(viewport);
            if (float.IsInfinity(r) || r >= OuterRadius)
                return 0f;
            var edge = r <= InnerRadius ? 0f : Mathf.SmoothStep(0f, 1f, (r - InnerRadius) / (OuterRadius - InnerRadius));
            return (1f - edge) * ZoomGain(orthographicSize);
        }

        /// <summary>Level for the zoom: 1 close in, <see cref="FarGain"/> zoomed out.</summary>
        public static float ZoomGain(float orthographicSize)
        {
            var t = Mathf.Clamp01((orthographicSize - NearSize) / (FarSize - NearSize));
            return Mathf.Lerp(1f, FarGain, t);
        }

        /// <summary>Stereo pan −<see cref="MaxPan"/>..<see cref="MaxPan"/> for a viewport point (left of centre is negative).</summary>
        public static float Pan(Vector3 viewport)
        {
            var dx = (viewport.x - 0.5f) * 2f;
            return Mathf.Clamp(dx * EdgePan, -MaxPan, MaxPan);
        }
    }

    /// <summary>
    /// A truck's sound state from its signed speed along the cab (negative reversing): the reverse beeper runs while it
    /// backs up (with a little hysteresis), and the air brake sounds once when it comes to rest after driving: it must
    /// have moved faster than <see cref="MovingSpeed"/> and then stay below <see cref="StoppedSpeed"/> for
    /// <see cref="StopHoldSeconds"/>, so passing through zero between driving forward and backing up is not a stop.
    /// </summary>
    public struct FacilityTruckSound
    {
        public const float MovingSpeed = 0.9f;
        public const float StoppedSpeed = 0.15f;
        public const float StopHoldSeconds = 0.35f;
        public const float ReverseOnSpeed = 0.3f;
        public const float ReverseOffSpeed = 0.1f;

        public bool Moving;
        public bool Reversing;
        public float StillSeconds;

        /// <summary>Advances the state by <paramref name="deltaSeconds"/>; true when the air brake should sound now.</summary>
        public bool Step(float speed, float deltaSeconds)
        {
            var moving = Mathf.Abs(speed);
            if (!Reversing && speed < -ReverseOnSpeed)
                Reversing = true;
            else if (Reversing && speed > -ReverseOffSpeed)
                Reversing = false;

            if (moving > MovingSpeed)
                Moving = true;

            if (moving >= StoppedSpeed)
            {
                StillSeconds = 0f;
                return false;
            }

            if (deltaSeconds > 0f)
                StillSeconds += deltaSeconds;
            if (!Moving || StillSeconds < StopHoldSeconds)
                return false;
            Moving = false;
            return true;
        }

        public void Reset()
        {
            Moving = false;
            Reversing = false;
            StillSeconds = 0f;
        }
    }

    /// <summary>
    /// Chooses which looping sounds get the few loop voices: each frame the caller lists every candidate (a key that stays
    /// the same for the same truck's engine, say, its sound, level, pitch, pan and importance), and <see cref="Mix"/>
    /// gives the voices to the most important ones. A voice keeps its sound while that sound is still chosen, so a loop
    /// never restarts because another one got louder; a sound that is no longer chosen is released (the caller fades it
    /// out). Fixed arrays: nothing allocates after construction.
    /// </summary>
    public sealed class FacilityLoopMixer
    {
        public const int NoKey = -1;

        readonly int[] _candidateKey;
        readonly FacilityLoopSound[] _candidateSound;
        readonly float[] _candidateVolume;
        readonly float[] _candidatePitch;
        readonly float[] _candidatePan;
        readonly float[] _candidateScore;
        readonly bool[] _chosen;
        readonly int[] _assigned;
        int _candidates;

        readonly int[] _voiceKey;
        readonly FacilityLoopSound[] _voiceSound;
        readonly float[] _voiceVolume;
        readonly float[] _voicePitch;
        readonly float[] _voicePan;
        readonly bool[] _voiceStart;
        readonly bool[] _voiceReleasing;
        int _limit;

        public FacilityLoopMixer(int voices, int maxCandidates)
        {
            voices = Mathf.Max(1, voices);
            maxCandidates = Mathf.Max(1, maxCandidates);
            _candidateKey = new int[maxCandidates];
            _candidateSound = new FacilityLoopSound[maxCandidates];
            _candidateVolume = new float[maxCandidates];
            _candidatePitch = new float[maxCandidates];
            _candidatePan = new float[maxCandidates];
            _candidateScore = new float[maxCandidates];
            _chosen = new bool[maxCandidates];
            _assigned = new int[maxCandidates];
            _voiceKey = new int[voices];
            _voiceSound = new FacilityLoopSound[voices];
            _voiceVolume = new float[voices];
            _voicePitch = new float[voices];
            _voicePan = new float[voices];
            _voiceStart = new bool[voices];
            _voiceReleasing = new bool[voices];
            for (var i = 0; i < voices; i++)
                _voiceKey[i] = NoKey;
            _limit = voices;
        }

        /// <summary>Voices there are (the most that can play).</summary>
        public int VoiceCount => _voiceKey.Length;

        /// <summary>Voices that may play now (the quality's share, at most <see cref="VoiceCount"/>).</summary>
        public int Limit
        {
            get => _limit;
            set => _limit = Mathf.Clamp(value, 0, _voiceKey.Length);
        }

        public int CandidateCount => _candidates;

        /// <summary>Voices playing a chosen sound now.</summary>
        public int ActiveVoices
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _voiceKey.Length; i++)
                {
                    if (_voiceKey[i] != NoKey)
                        count++;
                }

                return count;
            }
        }

        public int VoiceKey(int voice) => _voiceKey[voice];
        public FacilityLoopSound VoiceSound(int voice) => _voiceSound[voice];
        public float VoiceVolume(int voice) => _voiceVolume[voice];
        public float VoicePitch(int voice) => _voicePitch[voice];
        public float VoicePan(int voice) => _voicePan[voice];

        /// <summary>True when the voice took a new sound in the last <see cref="Mix"/> (the caller starts the clip).</summary>
        public bool VoiceStarted(int voice) => _voiceStart[voice];

        /// <summary>True when the voice lost its sound in the last <see cref="Mix"/> or earlier and should fade out.</summary>
        public bool VoiceReleasing(int voice) => _voiceReleasing[voice];

        /// <summary>The caller has faded a released voice out and stopped it.</summary>
        public void Stopped(int voice)
        {
            _voiceReleasing[voice] = false;
        }

        /// <summary>True when a voice plays <paramref name="key"/> now.</summary>
        public bool IsPlaying(int key)
        {
            for (var i = 0; i < _voiceKey.Length; i++)
            {
                if (_voiceKey[i] == key)
                    return true;
            }

            return false;
        }

        /// <summary>Voices playing <paramref name="sound"/> now.</summary>
        public int CountPlaying(FacilityLoopSound sound)
        {
            var count = 0;
            for (var i = 0; i < _voiceKey.Length; i++)
            {
                if (_voiceKey[i] != NoKey && _voiceSound[i] == sound)
                    count++;
            }

            return count;
        }

        public void BeginFrame()
        {
            _candidates = 0;
        }

        /// <summary>Lists a sound that wants a voice this frame. Ignored when the list is full or the score is too low.</summary>
        public void Add(int key, FacilityLoopSound sound, float volume, float pitch, float pan, float score)
        {
            if (_candidates >= _candidateKey.Length || !(score >= FacilityAudioFocus.MinAudible) || key == NoKey)
                return;
            var c = _candidates++;
            _candidateKey[c] = key;
            _candidateSound[c] = sound;
            _candidateVolume[c] = volume;
            _candidatePitch[c] = pitch;
            _candidatePan[c] = pan;
            _candidateScore[c] = score;
        }

        /// <summary>Gives the voices to the most important candidates of this frame.</summary>
        public void Mix()
        {
            for (var c = 0; c < _candidates; c++)
            {
                _chosen[c] = false;
                _assigned[c] = -1;
            }

            for (var n = 0; n < _limit; n++)
            {
                var best = -1;
                for (var c = 0; c < _candidates; c++)
                {
                    if (!_chosen[c] && (best < 0 || _candidateScore[c] > _candidateScore[best]))
                        best = c;
                }

                if (best < 0)
                    break;
                _chosen[best] = true;
            }

            // Voices that still play a chosen sound keep it; the rest let go.
            for (var v = 0; v < _voiceKey.Length; v++)
            {
                _voiceStart[v] = false;
                if (_voiceKey[v] == NoKey)
                    continue;
                var found = -1;
                for (var c = 0; c < _candidates; c++)
                {
                    if (_chosen[c] && _assigned[c] < 0 && _candidateKey[c] == _voiceKey[v])
                    {
                        found = c;
                        break;
                    }
                }

                if (found < 0 || v >= _limit)
                {
                    _voiceKey[v] = NoKey;
                    _voiceReleasing[v] = true;
                    continue;
                }

                _assigned[found] = v;
                SetVoice(v, found);
            }

            // Chosen sounds without a voice take a silent one, else one that is still fading out.
            for (var c = 0; c < _candidates; c++)
            {
                if (!_chosen[c] || _assigned[c] >= 0)
                    continue;
                var voice = FreeVoice(false);
                if (voice < 0)
                    voice = FreeVoice(true);
                if (voice < 0)
                    break;
                _assigned[c] = voice;
                _voiceKey[voice] = _candidateKey[c];
                _voiceSound[voice] = _candidateSound[c];
                _voiceReleasing[voice] = false;
                _voiceStart[voice] = true;
                SetVoice(voice, c);
            }
        }

        /// <summary>Lets every voice go at once (the screen went inactive or the volume is 0).</summary>
        public void Clear()
        {
            _candidates = 0;
            for (var v = 0; v < _voiceKey.Length; v++)
            {
                _voiceKey[v] = NoKey;
                _voiceStart[v] = false;
                _voiceReleasing[v] = false;
            }
        }

        int FreeVoice(bool releasing)
        {
            for (var v = 0; v < _limit; v++)
            {
                if (_voiceKey[v] == NoKey && _voiceReleasing[v] == releasing)
                    return v;
            }

            return -1;
        }

        void SetVoice(int voice, int candidate)
        {
            _voiceVolume[voice] = _candidateVolume[candidate];
            _voicePitch[voice] = _candidatePitch[candidate];
            _voicePan[voice] = _candidatePan[candidate];
        }
    }

    /// <summary>
    /// The one-shot voices: a sound takes a voice that is free (its last sound has finished), else the voice of the least
    /// important sound playing if that is less important than the new one, else it is dropped. Times are the caller's
    /// clock in seconds. Fixed arrays, no allocation.
    /// </summary>
    public sealed class FacilityShotPool
    {
        readonly float[] _busyUntil;
        readonly FacilityShotSound[] _sound;
        int _limit;

        public FacilityShotPool(int voices)
        {
            voices = Mathf.Max(1, voices);
            _busyUntil = new float[voices];
            _sound = new FacilityShotSound[voices];
            for (var i = 0; i < voices; i++)
                _busyUntil[i] = float.NegativeInfinity;
            _limit = voices;
        }

        public int VoiceCount => _busyUntil.Length;

        public int Limit
        {
            get => _limit;
            set => _limit = Mathf.Clamp(value, 0, _busyUntil.Length);
        }

        /// <summary>Voices still sounding at <paramref name="now"/>.</summary>
        public int Busy(float now)
        {
            var count = 0;
            for (var i = 0; i < _busyUntil.Length; i++)
            {
                if (_busyUntil[i] > now)
                    count++;
            }

            return count;
        }

        public FacilityShotSound SoundOf(int voice) => _sound[voice];

        /// <summary>
        /// A voice for <paramref name="sound"/> lasting <paramref name="seconds"/> from <paramref name="now"/>, or −1 when
        /// every allowed voice plays something at least as important.
        /// </summary>
        public int Request(FacilityShotSound sound, float now, float seconds)
        {
            var voice = -1;
            for (var i = 0; i < _limit; i++)
            {
                if (_busyUntil[i] <= now)
                {
                    voice = i;
                    break;
                }
            }

            if (voice < 0)
            {
                for (var i = 0; i < _limit; i++)
                {
                    if (_sound[i] >= sound)
                        continue;
                    if (voice < 0 || _sound[i] < _sound[voice] || (_sound[i] == _sound[voice] && _busyUntil[i] < _busyUntil[voice]))
                        voice = i;
                }
            }

            if (voice < 0)
                return -1;
            _sound[voice] = sound;
            _busyUntil[voice] = now + Mathf.Max(0.05f, seconds);
            return voice;
        }

        /// <summary>Every voice free (the screen went inactive).</summary>
        public void Clear()
        {
            for (var i = 0; i < _busyUntil.Length; i++)
                _busyUntil[i] = float.NegativeInfinity;
        }
    }
}
