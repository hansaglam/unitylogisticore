using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Facility eye candy, purely visual and client-only: exhaust smoke from every truck (more under throttle, a thin
    /// wisp at idle), dust puffs when a truck brakes or turns hard and while a forklift drives, and a soft glow on each
    /// dock light that brightens while its door is open.
    /// <para>
    /// One world-space particle system per effect, shared by every vehicle (one draw call each, one shared material,
    /// fixed particle caps); particles are emitted from script at the vehicles' positions. Trucks, forklifts and dock
    /// doors are found by component (<see cref="FacilityTruckView"/>, <see cref="FacilityForkliftView"/>,
    /// <see cref="FacilityDockDoor"/>) in this scene once a second, into reused lists, and their speeds come from the
    /// change of their transforms, so nothing in the yard simulation is read or changed. Vehicles off screen emit
    /// nothing. After the first look nothing here allocates per frame.
    /// </para>
    /// <para>
    /// The <see cref="FacilityEffectsSettings"/> level (Settings → Effects quality) is read on enable and every
    /// <see cref="SettingsPollSeconds"/>: Low switches the particles, the sun's shadows and the colour grading volume
    /// off, Medium halves the particles and uses hard shadows, High is full (<see cref="FacilityEffectsLevels"/>).
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityEffects : MonoBehaviour
    {
        public const int MaxTrucks = 16;
        public const int MaxForklifts = 8;
        public const int MaxDockLights = 8;

        /// <summary>Particle caps at High (Medium halves them).</summary>
        public const int ExhaustCap = 160;
        public const int DustCap = 96;

        /// <summary>Exhaust puffs per second: a wisp at idle, more with speed, most when pulling away.</summary>
        public const float ExhaustIdleRate = 2.5f;
        public const float ExhaustPerSpeed = 0.9f;
        public const float ExhaustPerThrottle = 5f;
        public const float ExhaustMaxRate = 18f;

        /// <summary>Dust puffs per second while a truck brakes or turns hard, and while a forklift drives.</summary>
        public const float TruckDustRate = 14f;
        public const float ForkliftDustRate = 5f;

        /// <summary>Deceleration (m/s²) above which a moving truck kicks up dust.</summary>
        public const float BrakeThreshold = 1.1f;

        /// <summary>Sideways acceleration in a turn (m/s²) above which a truck kicks up dust.</summary>
        public const float TurnThreshold = 1.4f;

        public const float MinDustSpeed = 0.8f;
        public const float ForkliftMinSpeed = 0.35f;

        /// <summary>Smoothing time constant on measured speed and acceleration, seconds.</summary>
        public const float Smoothing = 0.2f;

        /// <summary>A jump farther than this in one frame is a pooled vehicle reappearing, not driving.</summary>
        public const float TeleportDistance = 4f;

        public const float RescanSeconds = 1f;
        public const float SettingsPollSeconds = 0.5f;

        /// <summary>Margin around the screen (viewport units) inside which a vehicle still emits.</summary>
        public const float ViewMargin = 0.08f;

        /// <summary>
        /// Exhaust stack top in the cab's space (the cab's front is −Z, the stack sits behind it on the right): the top of
        /// the stack on our low-poly cab (FacilityModelBlueprints, 12 December); with the primitive cab it puffs at the
        /// cab's rear corner.
        /// </summary>
        public static readonly Vector3 ExhaustStack = new Vector3(1.0f, 3.5f, 1.24f);

        /// <summary>Where dust leaves the road: the drive axle in the cab's space and the last axle in the trailer's.</summary>
        public static readonly Vector3 DriveWheels = new Vector3(1.1f, 0.15f, 2.6f);
        public static readonly Vector3 TrailerWheels = new Vector3(1.1f, 0.15f, 3.7f);

        /// <summary>Glow size around a dock light, metres, and how much of it shows with the door shut.</summary>
        public const float GlowSize = 1.6f;
        public const float GlowClosed = 0.35f;

        static readonly Color32 SmokeColor = new Color32(92, 92, 96, 150);
        static readonly Color32 DustColor = new Color32(176, 160, 132, 130);
        static readonly Color GlowColor = new Color(1f, 0.72f, 0.25f, 0.55f);

        [SerializeField] ParticleSystem exhaust;
        [SerializeField] ParticleSystem dust;
        [SerializeField] ParticleSystem glow;
        [SerializeField] Light sun;
        [SerializeField] GameObject postVolume;
        [SerializeField] Camera viewCamera;

        FacilityEffectsSettings _settings;
        FacilityEffectsQuality _quality;
        bool _applied;
        float _scale;
        float _rescanIn;
        float _pollIn;
        float _time;
        int _scans;

        readonly List<GameObject> _roots = new List<GameObject>(64);
        readonly List<FacilityTruckView> _truckScan = new List<FacilityTruckView>(MaxTrucks);
        readonly List<FacilityForkliftView> _forkliftScan = new List<FacilityForkliftView>(MaxForklifts);
        readonly List<FacilityDockDoor> _doorScan = new List<FacilityDockDoor>(MaxDockLights);
        readonly List<FacilityTruckView> _truckScratch = new List<FacilityTruckView>(MaxTrucks);
        readonly List<FacilityForkliftView> _forkliftScratch = new List<FacilityForkliftView>(MaxForklifts);
        readonly List<FacilityDockDoor> _doorScratch = new List<FacilityDockDoor>(MaxDockLights);
        readonly List<FacilityWorkers> _workerScan = new List<FacilityWorkers>(2);
        readonly List<FacilityWorkers> _workerScratch = new List<FacilityWorkers>(2);

        readonly FacilityTruckView[] _trucks = new FacilityTruckView[MaxTrucks];
        readonly Vector3[] _truckLast = new Vector3[MaxTrucks];
        readonly float[] _truckYaw = new float[MaxTrucks];
        readonly float[] _truckSpeed = new float[MaxTrucks];
        readonly float[] _truckAccel = new float[MaxTrucks];
        readonly float[] _truckYawRate = new float[MaxTrucks];
        readonly float[] _smokeCarry = new float[MaxTrucks];
        readonly float[] _dustCarry = new float[MaxTrucks];
        readonly bool[] _truckPose = new bool[MaxTrucks];
        int _truckCount;

        readonly FacilityForkliftView[] _forklifts = new FacilityForkliftView[MaxForklifts];
        readonly Vector3[] _forkliftLast = new Vector3[MaxForklifts];
        readonly float[] _forkliftSpeed = new float[MaxForklifts];
        readonly float[] _forkliftCarry = new float[MaxForklifts];
        readonly bool[] _forkliftPose = new bool[MaxForklifts];
        int _forkliftCount;

        readonly FacilityDockDoor[] _doors = new FacilityDockDoor[MaxDockLights];
        readonly Transform[] _doorLights = new Transform[MaxDockLights];
        readonly ParticleSystem.Particle[] _glowParticles = new ParticleSystem.Particle[MaxDockLights];
        int _doorCount;

        int _emitted;

        public FacilityEffectsQuality Quality => _quality;
        public ParticleSystem Exhaust => exhaust;
        public ParticleSystem Dust => dust;
        public ParticleSystem Glow => glow;
        public Light Sun => sun;
        public GameObject PostVolume => postVolume;

        internal int TruckCount => _truckCount;
        internal int ForkliftCount => _forkliftCount;
        internal int DockLightCount => _doorCount;
        internal int ScanCount => _scans;

        /// <summary>Particles emitted since enable (tests).</summary>
        internal int EmittedCount => _emitted;

        /// <summary>True when the last look found <paramref name="item"/> (a truck, forklift or dock door).</summary>
        internal bool Tracks(Component item)
        {
            if (item == null)
                return false;
            for (var i = 0; i < _truckCount; i++)
            {
                if (_trucks[i] == item)
                    return true;
            }

            for (var i = 0; i < _forkliftCount; i++)
            {
                if (_forklifts[i] == item)
                    return true;
            }

            for (var i = 0; i < _doorCount; i++)
            {
                if (_doors[i] == item)
                    return true;
            }

            return false;
        }

        internal float TruckSpeedOf(FacilityTruckView truck)
        {
            for (var i = 0; i < _truckCount; i++)
            {
                if (_trucks[i] == truck)
                    return _truckSpeed[i];
            }

            return 0f;
        }

        internal float TruckSpeed(int index) => index >= 0 && index < _truckCount ? _truckSpeed[index] : 0f;

        /// <summary>Wires the parts (the editor setup, and tests that build the effects in code).</summary>
        internal void Configure(ParticleSystem exhaustSystem, ParticleSystem dustSystem, ParticleSystem glowSystem, Light sunLight, GameObject volume, Camera view)
        {
            exhaust = exhaustSystem;
            dust = dustSystem;
            glow = glowSystem;
            sun = sunLight;
            postVolume = volume;
            viewCamera = view;
            _applied = false;
        }

        /// <summary>Uses <paramref name="settings"/> instead of the device's stored preference (tests).</summary>
        internal void UseSettings(FacilityEffectsSettings settings)
        {
            _settings = settings;
            _applied = false;
            PollSettings();
        }

        void OnEnable()
        {
            if (_settings == null)
                _settings = new FacilityEffectsSettings();
            _applied = false;
            _rescanIn = 0f;
            _pollIn = 0f;
            _emitted = 0;
            PollSettings();
        }

        void LateUpdate()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>One frame of the effects, <paramref name="deltaSeconds"/> after the last. Does not allocate.</summary>
        internal void Tick(float deltaSeconds)
        {
            if (_settings == null)
                _settings = new FacilityEffectsSettings();

            _pollIn -= deltaSeconds;
            if (_pollIn <= 0f || !_applied)
                PollSettings();

            _rescanIn -= deltaSeconds;
            if (_rescanIn <= 0f)
                Rescan();

            if (!(deltaSeconds > 0f))
                return;

            _time += deltaSeconds;
            var particles = _scale > 0f;
            var view = ViewCamera();
            UpdateTrucks(deltaSeconds, particles, view);
            UpdateForklifts(deltaSeconds, particles, view);
            UpdateGlow(particles);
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

        /// <summary>Turns every effect up, down or off for <paramref name="quality"/>.</summary>
        internal void Apply(FacilityEffectsQuality quality)
        {
            _quality = quality;
            _applied = true;
            _scale = FacilityEffectsLevels.ParticleScale(quality);
            var on = _scale > 0f;
            SetSystem(exhaust, on, Cap(ExhaustCap, _scale));
            SetSystem(dust, on, Cap(DustCap, _scale));
            SetSystem(glow, on, MaxDockLights);

            if (sun != null)
                sun.shadows = FacilityEffectsLevels.Shadows(quality);
            ApplyDetailMotion();

            var post = FacilityEffectsLevels.PostProcessing(quality);
            if (postVolume != null && postVolume.activeSelf != post)
                postVolume.SetActive(post);
            if (viewCamera != null && viewCamera.TryGetComponent<UniversalAdditionalCameraData>(out var data))
                data.renderPostProcessing = post;
        }

        internal static int Cap(int full, float scale)
        {
            return scale > 0f ? Mathf.Max(1, Mathf.RoundToInt(full * scale)) : 0;
        }

        static void SetSystem(ParticleSystem system, bool on, int cap)
        {
            if (system == null)
                return;

            var main = system.main;
            if (cap > 0)
                main.maxParticles = cap;
            if (!on)
            {
                system.Clear(true);
                if (system.gameObject.activeSelf)
                    system.gameObject.SetActive(false);
                return;
            }

            if (!system.gameObject.activeSelf)
                system.gameObject.SetActive(true);
            if (!system.isPlaying)
                system.Play(true);
        }

        /// <summary>Finds the trucks, forklifts and dock doors in this scene. Reuses its lists: no allocation once warm.</summary>
        internal void Rescan()
        {
            _rescanIn = RescanSeconds;
            _scans++;
            _truckScan.Clear();
            _forkliftScan.Clear();
            _doorScan.Clear();
            _workerScan.Clear();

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
                    _truckPose[i] = false;
                    _smokeCarry[i] = 0f;
                    _dustCarry[i] = 0f;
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
                    _forkliftPose[i] = false;
                    _forkliftCarry[i] = 0f;
                }
            }

            for (var i = forklifts; i < _forkliftCount; i++)
                _forklifts[i] = null;
            _forkliftCount = forklifts;

            var doors = 0;
            for (var i = 0; i < _doorScan.Count && doors < MaxDockLights; i++)
            {
                var light = _doorScan[i].transform.Find(DockLightName);
                if (light == null)
                    continue;
                _doors[doors] = _doorScan[i];
                _doorLights[doors] = light;
                doors++;
            }

            for (var i = doors; i < _doorCount; i++)
            {
                _doors[i] = null;
                _doorLights[i] = null;
            }

            _doorCount = doors;
            _roots.Clear();
            ApplyDetailMotion();
        }

        /// <summary>
        /// The models' extra motion follows the quality (<see cref="FacilityEffectsLevels.DetailMotion"/>): on every found
        /// forklift and the workers, after each scan (new forklifts) and each quality change. Does not allocate.
        /// </summary>
        void ApplyDetailMotion()
        {
            if (!_applied)
                return;
            var detail = FacilityEffectsLevels.DetailMotion(_quality);
            for (var i = 0; i < _forkliftCount; i++)
            {
                if (_forklifts[i] != null && _forklifts[i].DetailMotion != detail)
                    _forklifts[i].DetailMotion = detail;
            }

            for (var i = 0; i < _workerScan.Count; i++)
            {
                if (_workerScan[i] != null && _workerScan[i].DetailMotion != detail)
                    _workerScan[i].DetailMotion = detail;
            }
        }

        /// <summary>The dock light block's name in the ramp model (<see cref="FacilityStructureModels.BuildRamp"/>).</summary>
        public const string DockLightName = "DockLight";

        void Collect(Transform root)
        {
            if (root == null)
                return;

            AppendFrom(root, _truckScan, _truckScratch);
            AppendFrom(root, _forkliftScan, _forkliftScratch);
            AppendFrom(root, _doorScan, _doorScratch);
            AppendFrom(root, _workerScan, _workerScratch);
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
                viewCamera = Camera.main;
            return viewCamera;
        }

        internal static bool Visible(Camera view, Vector3 world)
        {
            if (view == null)
                return true;
            var p = view.WorldToViewportPoint(world);
            return p.z > 0f
                && p.x > -ViewMargin && p.x < 1f + ViewMargin
                && p.y > -ViewMargin && p.y < 1f + ViewMargin;
        }

        void UpdateTrucks(float dt, bool particles, Camera view)
        {
            var k = 1f - Mathf.Exp(-dt / Smoothing);
            for (var i = 0; i < _truckCount; i++)
            {
                var truck = _trucks[i];
                if (truck == null || !truck.isActiveAndEnabled)
                {
                    _truckPose[i] = false;
                    continue;
                }

                var t = truck.transform;
                var position = t.position;
                var rotation = t.rotation;
                var yaw = rotation.eulerAngles.y;
                var delta = position - _truckLast[i];
                if (!_truckPose[i] || delta.sqrMagnitude > TeleportDistance * TeleportDistance)
                {
                    _truckPose[i] = true;
                    _truckLast[i] = position;
                    _truckYaw[i] = yaw;
                    _truckSpeed[i] = 0f;
                    _truckAccel[i] = 0f;
                    _truckYawRate[i] = 0f;
                    continue;
                }

                // The truck's front is local −Z (FacilityTruckRoute.TruckRotation).
                var travel = Vector3.Dot(delta, rotation * Vector3.back);
                var speed = Mathf.Lerp(_truckSpeed[i], travel / dt, k);
                _truckAccel[i] = Mathf.Lerp(_truckAccel[i], (speed - _truckSpeed[i]) / dt, k);
                _truckSpeed[i] = speed;
                _truckYawRate[i] = Mathf.Lerp(_truckYawRate[i], Mathf.DeltaAngle(_truckYaw[i], yaw) / dt, k);
                _truckLast[i] = position;
                _truckYaw[i] = yaw;

                if (!particles || !Visible(view, position))
                    continue;

                var cab = truck.Cab != null ? truck.Cab : t;
                var smokeRate = ExhaustRate(speed, _truckAccel[i]) * _scale;
                var puffs = Accumulate(ref _smokeCarry[i], smokeRate * dt);
                if (puffs > 0)
                {
                    var stack = cab.TransformPoint(ExhaustStack);
                    var drift = cab.TransformDirection(Vector3.forward) * 0.4f;
                    EmitSmoke(stack, drift, puffs);
                }

                var dustRate = TruckDust(speed, _truckAccel[i], _truckYawRate[i]) * _scale;
                var dustPuffs = Accumulate(ref _dustCarry[i], dustRate * dt);
                if (dustPuffs > 0)
                {
                    var trailer = truck.Trailer != null ? truck.Trailer : t;
                    var side = (_emitted & 1) == 0 ? 1f : -1f;
                    var drive = cab.TransformPoint(new Vector3(DriveWheels.x * side, DriveWheels.y, DriveWheels.z));
                    var back = trailer.TransformPoint(new Vector3(TrailerWheels.x * -side, TrailerWheels.y, TrailerWheels.z));
                    EmitDust(drive, dustPuffs - dustPuffs / 2);
                    EmitDust(back, dustPuffs / 2);
                }
            }
        }

        void UpdateForklifts(float dt, bool particles, Camera view)
        {
            var k = 1f - Mathf.Exp(-dt / Smoothing);
            for (var i = 0; i < _forkliftCount; i++)
            {
                var forklift = _forklifts[i];
                if (forklift == null || !forklift.isActiveAndEnabled)
                {
                    _forkliftPose[i] = false;
                    continue;
                }

                var position = forklift.transform.position;
                var delta = position - _forkliftLast[i];
                if (!_forkliftPose[i] || delta.sqrMagnitude > TeleportDistance * TeleportDistance)
                {
                    _forkliftPose[i] = true;
                    _forkliftLast[i] = position;
                    _forkliftSpeed[i] = 0f;
                    continue;
                }

                delta.y = 0f;
                _forkliftSpeed[i] = Mathf.Lerp(_forkliftSpeed[i], delta.magnitude / dt, k);
                _forkliftLast[i] = position;
                if (!particles || _forkliftSpeed[i] < ForkliftMinSpeed || !Visible(view, position))
                    continue;

                var puffs = Accumulate(ref _forkliftCarry[i], ForkliftDustRate * _scale * dt);
                if (puffs > 0)
                    EmitDust(position + new Vector3(0f, 0.1f, 0f), puffs);
            }
        }

        void UpdateGlow(bool particles)
        {
            if (glow == null || !particles)
                return;

            var count = 0;
            for (var i = 0; i < _doorCount; i++)
            {
                var door = _doors[i];
                var lamp = _doorLights[i];
                if (door == null || lamp == null || !lamp.gameObject.activeInHierarchy)
                    continue;

                var strength = GlowStrength(door.Openness, _time + i * 0.7f);
                var color = GlowColor;
                color.a *= strength;
                ref var p = ref _glowParticles[count];
                p.position = lamp.position;
                p.startSize = GlowSize * (0.75f + 0.25f * strength);
                p.startColor = color;
                p.startLifetime = 10f;
                p.remainingLifetime = 10f;
                p.velocity = Vector3.zero;
                p.rotation = 0f;
                count++;
            }

            glow.SetParticles(_glowParticles, count);
        }

        /// <summary>Glow 0..1 for a door's openness: dim with the door shut, full with it up, a slow breathe on top.</summary>
        internal static float GlowStrength(float openness, float time)
        {
            var lit = Mathf.Lerp(GlowClosed, 1f, Mathf.Clamp01(openness));
            return lit * (0.9f + 0.1f * Mathf.Sin(time * 2.4f));
        }

        /// <summary>Exhaust puffs per second at full quality for a signed speed (m/s) and acceleration (m/s²).</summary>
        internal static float ExhaustRate(float speed, float acceleration)
        {
            var throttle = Mathf.Max(0f, acceleration * Mathf.Sign(speed == 0f ? 1f : speed));
            var rate = ExhaustIdleRate + ExhaustPerSpeed * Mathf.Abs(speed) + ExhaustPerThrottle * throttle;
            return Mathf.Min(rate, ExhaustMaxRate);
        }

        /// <summary>Dust puffs per second at full quality: only while braking or turning hard at speed.</summary>
        internal static float TruckDust(float speed, float acceleration, float yawRateDegrees)
        {
            var moving = Mathf.Abs(speed);
            if (moving < MinDustSpeed)
                return 0f;
            var braking = -acceleration * Mathf.Sign(speed) > BrakeThreshold;
            var turning = Mathf.Abs(speed * yawRateDegrees * Mathf.Deg2Rad) > TurnThreshold;
            return braking || turning ? TruckDustRate : 0f;
        }

        static int Accumulate(ref float carry, float amount)
        {
            carry += amount;
            if (carry < 1f)
                return 0;
            var whole = (int)carry;
            carry -= whole;
            return whole;
        }

        void EmitSmoke(Vector3 position, Vector3 drift, int count)
        {
            if (exhaust == null)
                return;
            var emit = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = new Vector3(drift.x, 1.1f, drift.z),
                startColor = SmokeColor,
                applyShapeToPosition = false
            };
            exhaust.Emit(emit, count);
            _emitted += count;
        }

        void EmitDust(Vector3 position, int count)
        {
            if (dust == null || count <= 0)
                return;
            var emit = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = new Vector3(0f, 0.35f, 0f),
                startColor = DustColor,
                applyShapeToPosition = true
            };
            dust.Emit(emit, count);
            _emitted += count;
        }
    }
}
