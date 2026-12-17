using System.Collections.Generic;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The Facility's scene sound, purely presentation and client-only: each truck's engine loop (idle at rest, higher and
    /// louder with speed), the reverse beeper while a truck backs up, an air brake when a truck comes to rest, the
    /// forklift's motor while it drives, a pallet drop when a forklift sets a pallet down, a metal clank when a dock door
    /// lands, and the warehouse ambience.
    /// <para>
    /// A small fixed pool of voices: <see cref="FacilityAudioLevels.MaxLoopVoices"/> loop voices shared by every engine,
    /// beeper and forklift (<see cref="FacilityLoopMixer"/> gives them to the most important sounds; a beeper outranks an
    /// engine), <see cref="FacilityAudioLevels.MaxShotVoices"/> one-shot voices (<see cref="FacilityShotPool"/>; the brake
    /// outranks a pallet, a pallet a door) and one ambience voice. The sources are 2D (spatial blend 0): loudness and pan
    /// come from where a sound is on screen (<see cref="FacilityAudioFocus"/>), because the top-down camera is 80 m back
    /// and a literal 3D falloff would silence the yard.
    /// </para>
    /// <para>
    /// Trucks, forklifts and dock doors are found by component in this scene once a second, into reused lists, like
    /// <see cref="FacilityEffects"/>; their speeds and states are read from the views, never changed. After the first
    /// frame nothing here allocates. Everything stops while the Facility is not the active scene or the app is paused,
    /// and while the effects volume (Settings → Sound effects, <see cref="AudioPreferences.SfxVolume"/>, read through
    /// <see cref="UsePreferences"/>) is 0. The effects quality (Settings) sets
    /// how many voices play: Low plays fewer and leaves out the ambience, but the yard still sounds.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityAudio : MonoBehaviour
    {
        public const int MaxTrucks = FacilityEffects.MaxTrucks;
        public const int MaxForklifts = FacilityEffects.MaxForklifts;
        public const int MaxDoors = FacilityEffects.MaxDockLights;

        /// <summary>Loop candidates per frame: an engine and a beeper per truck and a motor per forklift.</summary>
        public const int MaxCandidates = MaxTrucks * 2 + MaxForklifts;

        public const float RescanSeconds = 1f;
        public const float SettingsPollSeconds = 0.5f;

        /// <summary>Speed at which the engine reaches its driving pitch and level, m/s (the yard's forward speed).</summary>
        public const float EngineDriveSpeed = FacilityYardRoutes.DefaultForwardSpeed;

        public const float EngineVolume = 0.45f;
        public const float EngineIdleLevel = 0.6f;
        public const float EngineIdlePitch = 0.95f;
        public const float EngineDrivePitch = 1.4f;
        public const float BeeperVolume = 0.42f;
        public const float ForkliftVolume = 0.32f;
        public const float ForkliftIdlePitch = 0.92f;
        public const float ForkliftDrivePitch = 1.15f;
        public const float ForkliftTopSpeed = 2.5f;

        /// <summary>Forklift ground speed above which its motor runs, m/s (as its dust in <see cref="FacilityEffects"/>).</summary>
        public const float ForkliftMinSpeed = FacilityEffects.ForkliftMinSpeed;

        /// <summary>Forklift motor fade in and out, seconds.</summary>
        public const float ForkliftAttack = 0.2f;
        public const float ForkliftRelease = 0.45f;

        /// <summary>Importance per sound on top of its level when voices are short.</summary>
        public const float BeeperWeight = 1.6f;
        public const float EngineWeight = 1f;
        public const float ForkliftWeight = 0.8f;

        public const float BrakeVolume = 0.6f;
        public const float PalletVolume = 0.5f;
        public const float DoorVolume = 0.38f;

        /// <summary>Warehouse ambience level close in, and how much louder it gets zoomed out over the whole site.</summary>
        public const float AmbienceVolume = 0.2f;
        public const float AmbienceZoomBoost = 0.3f;

        /// <summary>Level smoothing on the loop voices, and the fade of a voice that lost its sound, seconds.</summary>
        public const float LoopSmoothing = 0.08f;
        public const float LoopRelease = 0.15f;
        public const float AmbienceFade = 0.6f;

        /// <summary>A voice quieter than this after a release is stopped.</summary>
        public const float SilentLevel = 0.004f;

        /// <summary>Door openness within this of shut or fully up counts as landed.</summary>
        public const float DoorRestEpsilon = 0.002f;

        /// <summary>AudioSource priorities (0 most important): beeper and brake first, ambience last.</summary>
        public const int LoopPriority = 96;
        public const int ShotPriority = 80;
        public const int AmbiencePriority = 160;

        const int ForkliftKeyBase = 1000;

        [SerializeField] AudioClip engineLoop;
        [SerializeField] AudioClip beeperLoop;
        [SerializeField] AudioClip forkliftLoop;
        [SerializeField] AudioClip ambienceLoop;
        [SerializeField] AudioClip airBrake;
        [SerializeField] AudioClip[] palletDrops;
        [SerializeField] AudioClip[] doorClanks;
        [SerializeField] Camera viewCamera;

        readonly FacilityLoopMixer _mixer = new FacilityLoopMixer(FacilityAudioLevels.MaxLoopVoices, MaxCandidates);
        readonly FacilityShotPool _shots = new FacilityShotPool(FacilityAudioLevels.MaxShotVoices);
        AudioSource[] _loopSources;
        AudioSource[] _shotSources;
        AudioSource _ambience;
        readonly float[] _loopLevel = new float[FacilityAudioLevels.MaxLoopVoices];
        float _ambienceLevel;
        bool _ambienceOn;

        FacilityEffectsSettings _settings;
        FacilityEffectsQuality _quality;
        bool _applied;
        float _pollIn;
        float _rescanIn;
        float _time;
        float _sfxVolume = 1f;
        AudioPreferences _preferences;
        float _preferencesPollIn;
        bool _paused;
        int _activeOverride = -1;
        bool _silenced = true;
        uint _random = 0x9E3779B9u;
        int _lastPallet = -1;
        int _lastClank = -1;

        readonly List<GameObject> _roots = new List<GameObject>(64);
        readonly List<FacilityTruckView> _truckScan = new List<FacilityTruckView>(MaxTrucks);
        readonly List<FacilityForkliftView> _forkliftScan = new List<FacilityForkliftView>(MaxForklifts);
        readonly List<FacilityDockDoor> _doorScan = new List<FacilityDockDoor>(MaxDoors);
        readonly List<FacilityTruckView> _truckScratch = new List<FacilityTruckView>(MaxTrucks);
        readonly List<FacilityForkliftView> _forkliftScratch = new List<FacilityForkliftView>(MaxForklifts);
        readonly List<FacilityDockDoor> _doorScratch = new List<FacilityDockDoor>(MaxDoors);

        readonly FacilityTruckView[] _trucks = new FacilityTruckView[MaxTrucks];
        readonly FacilityTruckSound[] _truckSound = new FacilityTruckSound[MaxTrucks];
        int _truckCount;

        readonly FacilityForkliftView[] _forklifts = new FacilityForkliftView[MaxForklifts];
        readonly float[] _forkliftLevel = new float[MaxForklifts];
        readonly bool[] _forkliftCarrying = new bool[MaxForklifts];
        int _forkliftCount;

        readonly FacilityDockDoor[] _doors = new FacilityDockDoor[MaxDoors];
        readonly bool[] _doorMoving = new bool[MaxDoors];
        int _doorCount;

        int _brakes;
        int _pallets;
        int _clanks;
        int _shotsPlayed;
        int _shotsDropped;

        public FacilityEffectsQuality Quality => _quality;
        public AudioClip EngineLoop => engineLoop;
        public AudioClip BeeperLoop => beeperLoop;
        public AudioClip ForkliftLoop => forkliftLoop;
        public AudioClip AmbienceLoop => ambienceLoop;
        public AudioClip AirBrake => airBrake;
        public int PalletDropCount => palletDrops == null ? 0 : palletDrops.Length;
        public int DoorClankCount => doorClanks == null ? 0 : doorClanks.Length;
        public Camera ViewCameraRef => viewCamera;

        /// <summary>The effects volume 0..1 this layer plays at (1 by default; Settings wires it at integration).</summary>
        internal float SfxVolume => _sfxVolume;

        internal int TruckCount => _truckCount;
        internal int ForkliftCount => _forkliftCount;
        internal int DoorCount => _doorCount;

        /// <summary>Loop voices holding a sound now (at most the quality's share of <see cref="FacilityAudioLevels.MaxLoopVoices"/>).</summary>
        internal int LoopVoicesInUse => _mixer.ActiveVoices;

        internal int LoopVoiceLimit => _mixer.Limit;
        internal int ShotVoiceLimit => _shots.Limit;

        /// <summary>One-shot voices still sounding now.</summary>
        internal int ShotVoicesBusy => _shots.Busy(_time);

        internal int BeepersPlaying => _mixer.CountPlaying(FacilityLoopSound.Beeper);
        internal int EnginesPlaying => _mixer.CountPlaying(FacilityLoopSound.Engine);
        internal int ForkliftsPlaying => _mixer.CountPlaying(FacilityLoopSound.Forklift);

        /// <summary>Times a truck came to rest after driving (each wants one air brake), since enable.</summary>
        internal int BrakeCount => _brakes;

        internal int PalletDrops => _pallets;
        internal int DoorClanks => _clanks;
        internal int ShotsPlayed => _shotsPlayed;
        internal int ShotsDropped => _shotsDropped;

        /// <summary>True while the warehouse ambience plays (or fades in).</summary>
        internal bool AmbienceOn => _ambienceOn;

        /// <summary>True when nothing plays: the screen is inactive, the app paused or the volume 0.</summary>
        internal bool Silenced => _silenced;

        internal int LoopSourceCount => _loopSources == null ? 0 : _loopSources.Length;
        internal int ShotSourceCount => _shotSources == null ? 0 : _shotSources.Length;

        /// <summary>True when truck <paramref name="truck"/>'s reverse beeper holds a voice now.</summary>
        internal bool IsBeeping(FacilityTruckView truck)
        {
            for (var i = 0; i < _truckCount; i++)
            {
                if (_trucks[i] == truck)
                    return _mixer.IsPlaying(TruckKey(i, FacilityLoopSound.Beeper));
            }

            return false;
        }

        /// <summary>True when truck <paramref name="truck"/> is backing up by its sound state.</summary>
        internal bool IsReversing(FacilityTruckView truck)
        {
            for (var i = 0; i < _truckCount; i++)
            {
                if (_trucks[i] == truck)
                    return _truckSound[i].Reversing;
            }

            return false;
        }

        /// <summary>
        /// Wires the clips and the camera (the editor setup, and tests that build the layer in code). Clips come from
        /// <c>Assets/Game/Audio</c> as serialized references, never loaded at run time.
        /// </summary>
        internal void Configure(AudioClip engine, AudioClip beeper, AudioClip forklift, AudioClip ambience, AudioClip brake, AudioClip[] pallets, AudioClip[] clanks, Camera view)
        {
            engineLoop = engine;
            beeperLoop = beeper;
            forkliftLoop = forklift;
            ambienceLoop = ambience;
            airBrake = brake;
            palletDrops = pallets;
            doorClanks = clanks;
            viewCamera = view;
        }

        /// <summary>Uses <paramref name="settings"/> instead of the device's stored preference (tests).</summary>
        internal void UseSettings(FacilityEffectsSettings settings)
        {
            _settings = settings;
            _applied = false;
            PollSettings();
        }

        /// <summary>
        /// The effects volume, 0..1 (default 1). At 0 every voice stops. With preferences in use
        /// (<see cref="UsePreferences"/>), their next read replaces it.
        /// </summary>
        internal void SetSfxVolume(float volume)
        {
            _sfxVolume = float.IsNaN(volume) ? 1f : Mathf.Clamp01(volume);
        }

        /// <summary>The audio choices this layer follows (null in tests that set the volume directly).</summary>
        internal AudioPreferences Preferences => _preferences;

        /// <summary>
        /// Follows <paramref name="preferences"/>' sound effects volume (Settings → Sound effects): read now, again on
        /// every <see cref="AudioPreferences.Changed"/> of this instance, and every <see cref="AudioPreferences.PollSeconds"/>
        /// for a change written by another instance (the Settings panel's). Null stops following them.
        /// </summary>
        internal void UsePreferences(AudioPreferences preferences)
        {
            if (_preferences == preferences)
            {
                ReadPreferences();
                return;
            }

            if (_preferences != null)
                _preferences.Changed -= OnPreferencesChanged;
            _preferences = preferences;
            if (_preferences != null)
                _preferences.Changed += OnPreferencesChanged;
            ReadPreferences();
        }

        void OnPreferencesChanged(AudioPreferences preferences)
        {
            ReadPreferences();
        }

        void ReadPreferences()
        {
            _preferencesPollIn = AudioPreferences.PollSeconds;
            if (_preferences != null)
                SetSfxVolume(_preferences.SfxVolume);
        }

        /// <summary>Overrides whether the Facility counts as the active screen (tests).</summary>
        internal void ForceScreenActive(bool active)
        {
            _activeOverride = active ? 1 : 0;
        }

        internal void ClearScreenOverride()
        {
            _activeOverride = -1;
        }

        void OnEnable()
        {
            if (_settings == null)
                _settings = new FacilityEffectsSettings();
            EnsureVoices();
            _applied = false;
            _pollIn = 0f;
            _rescanIn = 0f;
            _brakes = 0;
            _pallets = 0;
            _clanks = 0;
            _shotsPlayed = 0;
            _shotsDropped = 0;
            PollSettings();
            var preferences = _preferences ?? new AudioPreferences();
            _preferences = null;
            UsePreferences(preferences);
        }

        void OnDisable()
        {
            // Unsubscribed but kept: OnEnable subscribes the same instance again.
            if (_preferences != null)
                _preferences.Changed -= OnPreferencesChanged;
            Silence();
        }

        void OnApplicationPause(bool paused)
        {
            _paused = paused;
        }

        void LateUpdate()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>One frame of sound, <paramref name="deltaSeconds"/> after the last. Does not allocate after the first.</summary>
        internal void Tick(float deltaSeconds)
        {
            if (_settings == null)
                _settings = new FacilityEffectsSettings();
            EnsureVoices();

            _pollIn -= deltaSeconds;
            if (_preferences != null)
            {
                _preferencesPollIn -= deltaSeconds;
                if (_preferencesPollIn <= 0f)
                    ReadPreferences();
            }

            if (_pollIn <= 0f || !_applied)
                PollSettings();

            _rescanIn -= deltaSeconds;
            if (_rescanIn <= 0f)
                Rescan();

            var dt = deltaSeconds > 0f ? deltaSeconds : 0f;
            _time += dt;

            var play = IsScreenActive() && _sfxVolume > 0f;
            if (!play && !_silenced)
                Silence();
            _silenced = !play;

            var view = play ? ViewCamera() : null;
            var size = view != null && view.orthographic ? view.orthographicSize : FacilityAudioFocus.NearSize;

            _mixer.BeginFrame();
            UpdateTrucks(dt, play, view, size);
            UpdateForklifts(dt, play, view, size);
            UpdateDoors(play, view, size);
            if (!play)
                return;

            _mixer.Mix();
            ApplyLoops(dt);
            ApplyAmbience(dt, size);
        }

        bool IsScreenActive()
        {
            if (_activeOverride >= 0)
                return _activeOverride == 1;
            if (_paused)
                return false;
            var scene = gameObject.scene;
            if (!scene.IsValid())
                return true;
            return scene == SceneManager.GetActiveScene();
        }

        void PollSettings()
        {
            _pollIn = SettingsPollSeconds;
            if (_settings == null)
                return;
            var quality = _settings.Current;
            if (_applied && quality == _quality)
                return;
            Apply(quality);
        }

        /// <summary>Sets the voice counts and the ambience for <paramref name="quality"/>.</summary>
        internal void Apply(FacilityEffectsQuality quality)
        {
            _quality = quality;
            _applied = true;
            _mixer.Limit = FacilityAudioLevels.LoopVoices(quality);
            _shots.Limit = FacilityAudioLevels.ShotVoices(quality);
        }

        /// <summary>Creates the fixed voices once: the loop voices, the one-shot voices and the ambience voice.</summary>
        void EnsureVoices()
        {
            if (_loopSources != null)
                return;
            _loopSources = new AudioSource[FacilityAudioLevels.MaxLoopVoices];
            for (var i = 0; i < _loopSources.Length; i++)
                _loopSources[i] = Voice("LoopVoice " + (i + 1), true, LoopPriority);
            _shotSources = new AudioSource[FacilityAudioLevels.MaxShotVoices];
            for (var i = 0; i < _shotSources.Length; i++)
                _shotSources[i] = Voice("ShotVoice " + (i + 1), false, ShotPriority);
            _ambience = Voice("Ambience", true, AmbiencePriority);
        }

        AudioSource Voice(string name, bool loop, int priority)
        {
            var existing = transform.Find(name);
            var item = existing != null ? existing.gameObject : new GameObject(name);
            if (existing == null)
                item.transform.SetParent(transform, false);
            var source = item.GetComponent<AudioSource>();
            if (source == null)
                source = item.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.priority = priority;
            source.volume = 0f;
            source.Stop();
            return source;
        }

        /// <summary>Finds the trucks, forklifts and dock doors in this scene. Reuses its lists: no allocation once warm.</summary>
        internal void Rescan()
        {
            _rescanIn = RescanSeconds;
            _truckScan.Clear();
            _forkliftScan.Clear();
            _doorScan.Clear();

            var scene = gameObject.scene;
            if (scene.IsValid() && scene.isLoaded)
            {
                scene.GetRootGameObjects(_roots);
                for (var i = 0; i < _roots.Count; i++)
                    Collect(_roots[i].transform);
            }
            else
            {
                Collect(transform.root);
            }

            var trucks = Mathf.Min(_truckScan.Count, MaxTrucks);
            for (var i = 0; i < trucks; i++)
            {
                if (_trucks[i] != _truckScan[i])
                {
                    _trucks[i] = _truckScan[i];
                    _truckSound[i].Reset();
                }
            }

            for (var i = trucks; i < _truckCount; i++)
                _trucks[i] = null;
            _truckCount = trucks;

            var forklifts = Mathf.Min(_forkliftScan.Count, MaxForklifts);
            for (var i = 0; i < forklifts; i++)
            {
                if (_forklifts[i] != _forkliftScan[i])
                {
                    _forklifts[i] = _forkliftScan[i];
                    _forkliftLevel[i] = 0f;
                    _forkliftCarrying[i] = Carrying(_forklifts[i]);
                }
            }

            for (var i = forklifts; i < _forkliftCount; i++)
                _forklifts[i] = null;
            _forkliftCount = forklifts;

            var doors = Mathf.Min(_doorScan.Count, MaxDoors);
            for (var i = 0; i < doors; i++)
            {
                if (_doors[i] != _doorScan[i])
                {
                    _doors[i] = _doorScan[i];
                    _doorMoving[i] = false;
                }
            }

            for (var i = doors; i < _doorCount; i++)
                _doors[i] = null;
            _doorCount = doors;
            _roots.Clear();
        }

        void Collect(Transform root)
        {
            if (root == null)
                return;
            AppendFrom(root, _truckScan, _truckScratch);
            AppendFrom(root, _forkliftScan, _forkliftScratch);
            AppendFrom(root, _doorScan, _doorScratch);
        }

        static void AppendFrom<T>(Transform root, List<T> into, List<T> scratch) where T : Component
        {
            // GetComponentsInChildren(list) clears the list it fills, so each root goes through the scratch list.
            root.GetComponentsInChildren(true, scratch);
            for (var i = 0; i < scratch.Count; i++)
                into.Add(scratch[i]);
            scratch.Clear();
        }

        Camera ViewCamera()
        {
            if (viewCamera == null)
                viewCamera = LogistiCore.UI.FacilityShell.FindCamera(gameObject.scene);
            return viewCamera;
        }

        static int TruckKey(int index, FacilityLoopSound sound)
        {
            return index * 2 + (sound == FacilityLoopSound.Beeper ? 1 : 0);
        }

        static bool Carrying(FacilityForkliftView forklift)
        {
            return forklift != null && forklift.Pallet != null && forklift.Pallet.activeSelf;
        }

        /// <summary>Level and pan of a world point on screen; centre and full without a camera.</summary>
        static float Locate(Camera view, float size, Vector3 world, out float pan)
        {
            if (view == null)
            {
                pan = 0f;
                return 1f;
            }

            var viewport = view.WorldToViewportPoint(world);
            pan = FacilityAudioFocus.Pan(viewport);
            return FacilityAudioFocus.Gain(viewport, size);
        }

        void UpdateTrucks(float dt, bool play, Camera view, float size)
        {
            for (var i = 0; i < _truckCount; i++)
            {
                var truck = _trucks[i];
                if (truck == null || !truck.isActiveAndEnabled)
                {
                    // Gone from the yard (pooled away): it starts from rest when it comes back.
                    _truckSound[i].Reset();
                    continue;
                }

                var speed = truck.Speed;
                var brake = _truckSound[i].Step(speed, dt);
                if (brake)
                    _brakes++;
                if (!play)
                    continue;

                var gain = Locate(view, size, truck.transform.position, out var pan);
                if (gain < FacilityAudioFocus.MinAudible)
                    continue;

                var drive = Mathf.Clamp01(Mathf.Abs(speed) / EngineDriveSpeed);
                var engine = EngineVolume * Mathf.Lerp(EngineIdleLevel, 1f, drive) * gain;
                _mixer.Add(TruckKey(i, FacilityLoopSound.Engine), FacilityLoopSound.Engine, engine,
                    Mathf.Lerp(EngineIdlePitch, EngineDrivePitch, drive), pan, engine * EngineWeight);

                if (_truckSound[i].Reversing)
                {
                    var beeper = BeeperVolume * gain;
                    _mixer.Add(TruckKey(i, FacilityLoopSound.Beeper), FacilityLoopSound.Beeper, beeper, 1f, pan, beeper * BeeperWeight);
                }

                if (brake)
                    PlayShot(FacilityShotSound.AirBrake, airBrake, BrakeVolume * gain, pan);
            }
        }

        void UpdateForklifts(float dt, bool play, Camera view, float size)
        {
            for (var i = 0; i < _forkliftCount; i++)
            {
                var forklift = _forklifts[i];
                if (forklift == null || !forklift.isActiveAndEnabled)
                {
                    _forkliftLevel[i] = 0f;
                    continue;
                }

                var speed = Mathf.Abs(forklift.Speed);
                var target = speed > ForkliftMinSpeed ? 1f : 0f;
                var time = target > _forkliftLevel[i] ? ForkliftAttack : ForkliftRelease;
                _forkliftLevel[i] = dt > 0f ? Mathf.MoveTowards(_forkliftLevel[i], target, dt / time) : _forkliftLevel[i];

                var carrying = Carrying(forklift);
                var dropped = _forkliftCarrying[i] && !carrying;
                _forkliftCarrying[i] = carrying;
                if (dropped)
                    _pallets++;
                if (!play)
                    continue;

                var gain = Locate(view, size, forklift.transform.position, out var pan);
                if (gain < FacilityAudioFocus.MinAudible)
                    continue;

                if (_forkliftLevel[i] > 0.01f)
                {
                    var volume = ForkliftVolume * _forkliftLevel[i] * gain;
                    var pitch = Mathf.Lerp(ForkliftIdlePitch, ForkliftDrivePitch, Mathf.Clamp01(speed / ForkliftTopSpeed));
                    _mixer.Add(ForkliftKeyBase + i, FacilityLoopSound.Forklift, volume, pitch, pan, volume * ForkliftWeight);
                }

                if (dropped)
                    PlayShot(FacilityShotSound.PalletDrop, Pick(palletDrops, ref _lastPallet), PalletVolume * gain, pan);
            }
        }

        void UpdateDoors(bool play, Camera view, float size)
        {
            for (var i = 0; i < _doorCount; i++)
            {
                var door = _doors[i];
                if (door == null || !door.isActiveAndEnabled)
                {
                    _doorMoving[i] = false;
                    continue;
                }

                var open = door.Openness;
                var resting = open <= DoorRestEpsilon || open >= 1f - DoorRestEpsilon;
                if (!resting)
                {
                    _doorMoving[i] = true;
                    continue;
                }

                if (!_doorMoving[i])
                    continue;
                _doorMoving[i] = false;
                _clanks++;
                if (!play)
                    continue;
                var gain = Locate(view, size, door.transform.position, out var pan);
                PlayShot(FacilityShotSound.DoorClank, Pick(doorClanks, ref _lastClank), DoorVolume * gain, pan);
            }
        }

        /// <summary>A clip from <paramref name="clips"/>, never the same one twice in a row. No allocation.</summary>
        AudioClip Pick(AudioClip[] clips, ref int last)
        {
            if (clips == null || clips.Length == 0)
                return null;
            var count = clips.Length;
            var index = (int)(NextRandom() % (uint)count);
            if (count > 1 && index == last)
                index = (index + 1) % count;
            last = index;
            return clips[index];
        }

        uint NextRandom()
        {
            // xorshift32: a cheap, allocation-free variation for clip choice and pitch.
            var x = _random;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _random = x;
            return x;
        }

        void PlayShot(FacilityShotSound sound, AudioClip clip, float volume, float pan)
        {
            if (clip == null || volume < FacilityAudioFocus.MinAudible)
                return;
            var pitch = 0.95f + (NextRandom() % 1000u) * 0.0001f;
            var voice = _shots.Request(sound, _time, clip.length / pitch);
            if (voice < 0)
            {
                _shotsDropped++;
                return;
            }

            _shotsPlayed++;
            var source = _shotSources[voice];
            source.Stop();
            source.clip = clip;
            source.volume = volume * _sfxVolume;
            source.pitch = pitch;
            source.panStereo = pan;
            source.Play();
        }

        AudioClip ClipFor(FacilityLoopSound sound)
        {
            switch (sound)
            {
                case FacilityLoopSound.Beeper: return beeperLoop;
                case FacilityLoopSound.Forklift: return forkliftLoop;
                default: return engineLoop;
            }
        }

        void ApplyLoops(float dt)
        {
            var smooth = dt > 0f ? 1f - Mathf.Exp(-dt / LoopSmoothing) : 0f;
            var release = dt > 0f ? 1f - Mathf.Exp(-dt / LoopRelease) : 0f;
            for (var v = 0; v < _loopSources.Length; v++)
            {
                var source = _loopSources[v];
                if (_mixer.VoiceKey(v) != FacilityLoopMixer.NoKey)
                {
                    if (_mixer.VoiceStarted(v))
                    {
                        var clip = ClipFor(_mixer.VoiceSound(v));
                        source.Stop();
                        source.clip = clip;
                        _loopLevel[v] = 0f;
                        if (clip != null)
                        {
                            // Different trucks start their engine loops at different points, so they do not phase.
                            source.time = Mathf.Repeat(_mixer.VoiceKey(v) * 0.618034f, 1f) * clip.length * 0.95f;
                            source.Play();
                        }
                    }

                    _loopLevel[v] = Mathf.Lerp(_loopLevel[v], _mixer.VoiceVolume(v) * _sfxVolume, smooth);
                    source.volume = _loopLevel[v];
                    source.pitch = _mixer.VoicePitch(v);
                    source.panStereo = _mixer.VoicePan(v);
                    continue;
                }

                if (!_mixer.VoiceReleasing(v))
                    continue;
                _loopLevel[v] = Mathf.Lerp(_loopLevel[v], 0f, release);
                source.volume = _loopLevel[v];
                if (_loopLevel[v] > SilentLevel)
                    continue;
                _loopLevel[v] = 0f;
                source.Stop();
                _mixer.Stopped(v);
            }
        }

        void ApplyAmbience(float dt, float size)
        {
            var want = ambienceLoop != null && FacilityAudioLevels.Ambience(_quality);
            var zoom = Mathf.Clamp01((size - FacilityAudioFocus.NearSize) / (FacilityAudioFocus.FarSize - FacilityAudioFocus.NearSize));
            var target = want ? AmbienceVolume * (1f + AmbienceZoomBoost * zoom) * _sfxVolume : 0f;
            if (want && !_ambienceOn)
            {
                _ambienceOn = true;
                _ambienceLevel = 0f;
                _ambience.clip = ambienceLoop;
                _ambience.volume = 0f;
                _ambience.Play();
            }

            if (!_ambienceOn)
                return;
            // Fades in slowly; fades out quickly when the quality leaves it out.
            var k = dt > 0f ? 1f - Mathf.Exp(-dt / (want ? AmbienceFade : LoopRelease)) : 0f;
            _ambienceLevel = Mathf.Lerp(_ambienceLevel, target, k);
            _ambience.volume = _ambienceLevel;
            if (!want && _ambienceLevel <= SilentLevel)
            {
                _ambienceOn = false;
                _ambienceLevel = 0f;
                _ambience.Stop();
            }
        }

        /// <summary>Stops every voice at once (inactive screen, paused app, volume 0, disable).</summary>
        void Silence()
        {
            _silenced = true;
            _mixer.Clear();
            _shots.Clear();
            if (_loopSources != null)
            {
                for (var i = 0; i < _loopSources.Length; i++)
                {
                    _loopLevel[i] = 0f;
                    if (_loopSources[i] != null)
                    {
                        _loopSources[i].volume = 0f;
                        _loopSources[i].Stop();
                    }
                }
            }

            if (_shotSources != null)
            {
                for (var i = 0; i < _shotSources.Length; i++)
                {
                    if (_shotSources[i] != null)
                        _shotSources[i].Stop();
                }
            }

            _ambienceOn = false;
            _ambienceLevel = 0f;
            if (_ambience != null)
            {
                _ambience.volume = 0f;
                _ambience.Stop();
            }
        }
    }
}
