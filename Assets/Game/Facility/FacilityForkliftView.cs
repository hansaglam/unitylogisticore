using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Placeholder forklift built from primitives. Shows a <see cref="FacilityForklift"/>: moves the root
    /// between the pickup and drop points, raises and lowers the forks, and shows the pallet while one is
    /// on the forks (eased, with the mast tilting back while carrying: <see cref="FacilityForklift.ForkMotion"/>). The body
    /// is the <see cref="FacilityModelKit.Forklift"/> slot; the forks and the carried pallet are animated parts. The model
    /// faces world -Z (forks towards the truck) and is never turned. With our low-poly model (12 December) the wheels spin,
    /// the body pitches as it pulls away and brakes, the mast tilts back with the load and the beacon flashes while it
    /// drives (<see cref="DetailMotion"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityForkliftView : MonoBehaviour
    {
        public const float DefaultForkLowered = 0.15f;
        public const float DefaultForkRaised = 0.55f;

        [SerializeField] Transform forks;
        [SerializeField] GameObject pallet;
        [SerializeField] float forkLowered = DefaultForkLowered;
        [SerializeField] float forkRaised = DefaultForkRaised;

        /// <summary>How far the body pitches per m/s² of acceleration (nose dips braking, lifts pulling away), degrees.</summary>
        public const float PitchPerAcceleration = 1.2f;

        /// <summary>Most the body pitches, degrees.</summary>
        public const float MaxPitchDegrees = 2.5f;

        /// <summary>Time constant of the smoothed speed and pitch, seconds.</summary>
        public const float MotionSmoothing = 0.15f;

        /// <summary>Beacon flashes per second while the forklift drives.</summary>
        public const float BeaconFlashesPerSecond = 1.5f;

        [SerializeField] bool detailMotion = true;

        // The model's moving parts, found once by name under the body slot (our low-poly model; the primitive default has none).
        Transform _body;
        Transform _mast;
        Transform _beacon;
        Transform[] _wheels;
        float[] _wheelRadii;
        float[] _wheelAngles;
        Quaternion[] _wheelBase;
        Quaternion _bodyBase;
        Quaternion _mastBase;
        Vector3 _beaconBase;
        bool _partsBound;
        bool _hasLast;
        Vector3 _lastPosition;
        float _speed;
        float _pitch;
        float _roll;
        float _clock;

        public Transform Forks => forks;
        public GameObject Pallet => pallet;

        /// <summary>
        /// Wheel spin, body pitch and the beacon (on by default). The old-device quality setting turns it off: the forklift
        /// then only moves and lifts.
        /// </summary>
        public bool DetailMotion
        {
            get => detailMotion;
            set => detailMotion = value;
        }

        /// <summary>The smoothed ground speed, m/s.</summary>
        public float Speed => _speed;

        /// <summary>The body's pitch now, degrees (positive: nose up).</summary>
        public float PitchDegrees => _pitch;

        public void Apply(FacilityForklift forklift, Vector3 pickup, Vector3 drop)
        {
            if (forklift != null)
                Apply(forklift.State, forklift.StateProgress, pickup, drop, forkLowered);
        }

        /// <summary>
        /// Shows an errand of <see cref="FacilityPalletErrands"/>: as loading, but the forks go right down to the dock, where the
        /// pallet is left standing.
        /// </summary>
        public void ApplyErrand(FacilityForkliftState state, float progress, Vector3 pickup, Vector3 stage)
        {
            Apply(state, progress, pickup, stage, GroundedForks);
        }

        /// <summary>Fork height with the pallet's feet on the floor.</summary>
        const float GroundedForks = 0f;

        /// <summary>Where a pallet set down by an errand stands, from the forklift's stop.</summary>
        public Vector3 SetDownOffset
        {
            get
            {
                if (forks == null || pallet == null)
                    return Vector3.zero;
                var at = forks.localPosition;
                at.y = GroundedForks;
                return at + pallet.transform.localPosition;
            }
        }

        void Apply(FacilityForkliftState state, float progress, Vector3 pickup, Vector3 drop, float lowered)
        {
            FacilityForklift.Pose(state, progress, pickup, drop, out var position, out _);
            transform.position = position;

            ApplyForks(state, progress, lowered);
            ApplyMotion(position, Time.deltaTime, state, progress);
        }

        /// <summary>
        /// The model's motion for a step of <paramref name="deltaSeconds"/> ending at <paramref name="position"/>: wheels
        /// spin with the distance driven (backwards when reversing to the pickup), the body pitches with the change of
        /// speed, the mast tilts back with the load like the forks, and the beacon flashes while driving. Does nothing
        /// without the parts or with <see cref="DetailMotion"/> off (parts back at rest). Does not allocate after the
        /// first call.
        /// </summary>
        internal void ApplyMotion(Vector3 position, float deltaSeconds, FacilityForkliftState state, float progress)
        {
            EnsureParts();
            if (!_hasLast || deltaSeconds <= 0f)
            {
                _lastPosition = position;
                _hasLast = true;
                if (deltaSeconds <= 0f)
                    return;
            }

            var travel = position - _lastPosition;
            travel.y = 0f;
            _lastPosition = position;
            // The forks face −Z: driving towards −Z is forwards.
            var signed = -travel.z;
            var distance = travel.magnitude;
            var forward = signed >= 0f ? distance : -distance;
            var speed = forward / deltaSeconds;
            var blend = 1f - Mathf.Exp(-deltaSeconds / MotionSmoothing);
            var acceleration = (speed - _speed) / Mathf.Max(deltaSeconds, MotionSmoothing);
            _speed += (speed - _speed) * blend;
            var pitch = Mathf.Clamp(acceleration * PitchPerAcceleration, -MaxPitchDegrees, MaxPitchDegrees);
            _pitch += (pitch - _pitch) * blend;
            _clock += deltaSeconds;

            if (!detailMotion)
            {
                Rest();
                return;
            }

            if (_wheels != null)
            {
                for (var i = 0; i < _wheels.Length; i++)
                {
                    // Rolling forwards (−Z) turns the top of the wheel towards −Z: negative about the body's +X, whatever
                    // way the wheel's own mesh is turned (the primitive cylinders lie on their side).
                    _wheelAngles[i] = Mathf.Repeat(_wheelAngles[i] - forward / _wheelRadii[i] * Mathf.Rad2Deg, 360f);
                    _wheels[i].localRotation = Quaternion.Euler(_wheelAngles[i], 0f, 0f) * _wheelBase[i];
                }
            }

            if (_body != null)
                _body.localRotation = _bodyBase * Quaternion.Euler(-_pitch, 0f, 0f);

            if (_mast != null)
            {
                FacilityForklift.ForkMotion(state, progress, out _, out var tilt, out _);
                // Tilting back is towards +Z: the mast top leans over the driver.
                _mast.localRotation = _mastBase * Quaternion.Euler(tilt, 0f, 0f);
            }

            if (_beacon != null)
            {
                var driving = Mathf.Abs(_speed) > 0.05f;
                var on = driving && Mathf.Repeat(_clock * BeaconFlashesPerSecond, 1f) < 0.5f;
                _beacon.localScale = on ? _beaconBase * 1.25f : _beaconBase;
            }
        }

        void Rest()
        {
            if (_wheels != null)
            {
                for (var i = 0; i < _wheels.Length; i++)
                    _wheels[i].localRotation = _wheelBase[i];
            }

            if (_body != null)
                _body.localRotation = _bodyBase;
            if (_mast != null)
                _mast.localRotation = _mastBase;
            if (_beacon != null)
                _beacon.localScale = _beaconBase;
        }

        void EnsureParts()
        {
            if (_partsBound)
                return;
            _partsBound = true;
            var body = transform.Find("Body");
            if (body == null)
                return;
            var model = body.Find(FacilityModelKit.ModelPrefix + FacilityModelKit.Forklift);
            if (model == null)
                return;
            _body = model;
            _bodyBase = model.localRotation;
            _mast = model.Find("Mast");
            if (_mast != null)
                _mastBase = _mast.localRotation;
            _beacon = model.Find("Beacon");
            if (_beacon != null)
                _beaconBase = _beacon.localScale;

            var count = 0;
            for (var i = 0; i < model.childCount; i++)
            {
                if (model.GetChild(i).name.StartsWith("Wheel", System.StringComparison.Ordinal))
                    count++;
            }

            if (count == 0)
                return;
            _wheels = new Transform[count];
            _wheelRadii = new float[count];
            _wheelAngles = new float[count];
            _wheelBase = new Quaternion[count];
            var n = 0;
            for (var i = 0; i < model.childCount; i++)
            {
                var child = model.GetChild(i);
                if (!child.name.StartsWith("Wheel", System.StringComparison.Ordinal))
                    continue;
                _wheels[n] = child;
                _wheelBase[n] = child.localRotation;
                // The wheel's pivot is its hub: its height above the model's ground is its radius.
                _wheelRadii[n] = Mathf.Max(0.05f, child.localPosition.y);
                n++;
            }
        }

        /// <summary>
        /// Moves the forks for a state and its progress (<see cref="FacilityForklift.ForkMotion"/>): eased lift, the mast's
        /// tilt back while carrying, and the pallet shown only while it is on the forks. Does not allocate.
        /// </summary>
        internal void ApplyForks(FacilityForkliftState state, float progress)
        {
            ApplyForks(state, progress, forkLowered);
        }

        void ApplyForks(FacilityForkliftState state, float progress, float lowered)
        {
            FacilityForklift.ForkMotion(state, progress, out var lift, out var tilt, out var carrying);
            if (forks != null)
            {
                var local = forks.localPosition;
                local.y = Mathf.Lerp(lowered, forkRaised, lift);
                forks.localPosition = local;
                forks.localRotation = Quaternion.Euler(tilt, 0f, 0f);
            }

            if (pallet != null && pallet.activeSelf != carrying)
                pallet.SetActive(carrying);
        }
    }
}
