using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Placeholder truck (cab plus trailer). The trailer side panels share one livery material whose
    /// base map can be swapped per truck without creating material instances, so brand liveries
    /// arrive later as textures only.
    /// <para>
    /// <see cref="Drive"/> places the truck where the yard says and adds the motion polish on top, purely visual: the
    /// wheels turn with the distance each axle covers, the front wheels steer into the curve and the trailer's wheels along
    /// their own way where the yard makes them (<see cref="FacilityManoeuvre"/>), the cab dips under braking and squats
    /// when it pulls away, and cab and trailer lean a little out of a turn. The cab also turns about the kingpin by the
    /// articulation the yard gives (<see cref="FacilityYardPath"/>: cab and trailer turn separately when the truck backs
    /// into a bay or turns through the gate). The truck's root (the trailer's pose, the footprint for the traffic rules)
    /// is never moved by it. Wheels are found by name ("Wheel…", front ones "WheelFront…") in whatever cab and
    /// trailer models the slots hold. No allocation per frame.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityTruckView : MonoBehaviour, IFacilityModelSlotListener
    {
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Wheel radius used to turn distance into wheel spin, metres.</summary>
        public const float WheelRadius = 0.5f;

        /// <summary>Distance between the steering and the rear axle used for the steering angle, metres.</summary>
        public const float Wheelbase = 3f;

        public const float MaxSteerDegrees = 42f;
        public const float MaxPitchDegrees = 1.6f;
        public const float MaxRollDegrees = 1.4f;

        /// <summary>Cab pitch per m/s² of acceleration along the cab's heading, degrees.</summary>
        public const float PitchPerAcceleration = 0.6f;

        /// <summary>Lean per m/s² of sideways acceleration in a turn, degrees.</summary>
        public const float RollPerLateral = 0.45f;

        /// <summary>Time constant of the smoothing on speed, acceleration and turn rate, seconds.</summary>
        public const float Smoothing = 0.18f;

        /// <summary>Where the cab turns under the trailer, truck-local: the kingpin, <see cref="FacilityYardPath.KingpinAhead"/> towards the front (−Z).</summary>
        public static readonly Vector3 KingpinLocal = new Vector3(0f, 0f, -FacilityYardPath.KingpinAhead);

        /// <summary>The middle of the trailer's two axles, truck-local.</summary>
        public static readonly Vector3 TrailerAxleLocal = new Vector3(0f, 0f, FacilityManoeuvre.AxleBehind);

        /// <summary>A jump farther than this between two frames is a teleport (pool reuse), not driving: the polish resets.</summary>
        public const float TeleportDistance = 4f;

        [SerializeField] Transform cab;
        [SerializeField] Transform trailer;
        [SerializeField] Renderer[] liveryRenderers;

        /// <summary>The headlights' light on the ground before the truck; none without it.</summary>
        [SerializeField] Renderer headlightPool;

        MaterialPropertyBlock _block;
        Renderer[] _paintRenderers;
        int[] _paintSlots;
        Renderer[] _lensRenderers;
        int[] _lensSlots;
        Color _lensColor;
        Color _poolColor;
        Vector3 _poolBase;
        float _headlights = -1f;

        bool _partsBound;
        bool _cabBound;
        Transform[] _wheels = Array.Empty<Transform>();
        Quaternion[] _wheelBase = Array.Empty<Quaternion>();
        bool[] _wheelFront = Array.Empty<bool>();
        bool[] _wheelTrailer = Array.Empty<bool>();
        Quaternion _cabBase = Quaternion.identity;
        Vector3 _cabBasePosition;
        Quaternion _trailerBase = Quaternion.identity;
        float _articulation;

        bool _hasPose;
        Vector3 _lastPosition;
        float _lastYaw;
        float _speed;
        float _acceleration;
        float _yawRate;
        float _spin;
        float _trailerSpin;
        float _trailerSteer;
        float _steer;
        Vector3 _lastKingpin;
        Vector3 _lastAxle;
        float _pitch;
        float _roll;

        public Transform Cab => cab;
        public Transform Trailer => trailer;
        public int LiverySlotCount => liveryRenderers == null ? 0 : liveryRenderers.Length;

        /// <summary>Smoothed speed along the cab's heading, m/s (negative when reversing).</summary>
        public float Speed => _speed;

        /// <summary>Front wheel steering angle now, degrees (positive turns right).</summary>
        public float SteerDegrees => _steer;

        /// <summary>Cab pitch now, degrees (negative dips the nose).</summary>
        public float PitchDegrees => _pitch;

        /// <summary>Lean now, degrees.</summary>
        public float RollDegrees => _roll;

        /// <summary>The cab's turn from the trailer about the kingpin now, degrees (positive turns clockwise seen from above).</summary>
        public float ArticulationDegreesNow => _articulation;

        /// <summary>The cab's wheel spin angle now, degrees.</summary>
        public float SpinDegrees => _spin;

        /// <summary>The trailer's wheel spin and steering angles now, degrees (positive steering turns right).</summary>
        public float TrailerSpinDegrees => _trailerSpin;
        public float TrailerSteerDegrees => _trailerSteer;

        public int WheelCount
        {
            get
            {
                EnsureParts();
                return _wheels.Length;
            }
        }

        /// <summary>Sets the livery texture and tint on every livery slot. A null texture restores the shared material.</summary>
        public void SetLivery(Texture texture, Color tint)
        {
            if (liveryRenderers == null)
                return;

            if (texture == null)
            {
                ClearLivery();
                return;
            }

            if (_block == null)
                _block = new MaterialPropertyBlock();

            for (var i = 0; i < liveryRenderers.Length; i++)
            {
                var slot = liveryRenderers[i];
                if (slot == null)
                    continue;

                slot.GetPropertyBlock(_block);
                _block.SetTexture(BaseMapId, texture);
                // The shared material shows one cell of the painted sheet; a picture of its own is shown whole.
                _block.SetVector(BaseMapStId, new Vector4(1f, 1f, 0f, 0f));
                _block.SetColor(BaseColorId, tint);
                slot.SetPropertyBlock(_block);
            }
        }

        public void ClearLivery()
        {
            if (liveryRenderers == null)
                return;

            for (var i = 0; i < liveryRenderers.Length; i++)
            {
                if (liveryRenderers[i] != null)
                    liveryRenderers[i].SetPropertyBlock(null);
            }
        }

        /// <summary>The material of the cab's painted panels, in whatever cab model the slot holds.</summary>
        public const string CabPaintMaterial = "FacilityTruckCab";

        /// <summary>The same panels on the painted sheet.</summary>
        public const string PaintedCabMaterial = "FacilityPaintedCab";

        /// <summary>
        /// Paints the cab without a material instance: for a truck that is not the player's (a visitor of a quiet yard), whose
        /// trailer is then plain, or the player's own in another colour (<paramref name="ownStripes"/>). Allocates the first
        /// time only.
        /// </summary>
        public void SetCabPaint(Color paint, bool ownStripes = false)
        {
            EnsurePaint();
            if (_block == null)
                _block = new MaterialPropertyBlock();
            for (var i = 0; i < _paintRenderers.Length; i++)
            {
                _block.Clear();
                _block.SetColor(BaseColorId, paint);
                _paintRenderers[i].SetPropertyBlock(_block, _paintSlots[i]);
            }

            CabPainted = _paintRenderers.Length > 0;
            ShowLivery(ownStripes || !CabPainted);
        }

        /// <summary>Gives the cab the player's own paint back.</summary>
        public void ClearCabPaint()
        {
            if (!CabPainted)
                return;
            for (var i = 0; i < _paintRenderers.Length; i++)
            {
                if (_paintRenderers[i] != null)
                    _paintRenderers[i].SetPropertyBlock(null, _paintSlots[i]);
            }

            CabPainted = false;
            ShowLivery(true);
        }

        /// <summary>The stripes on the trailer are the player's own: another company's trailer is plain.</summary>
        void ShowLivery(bool shown)
        {
            if (liveryRenderers == null)
                return;
            for (var i = 0; i < liveryRenderers.Length; i++)
            {
                if (liveryRenderers[i] != null)
                    liveryRenderers[i].enabled = shown;
            }
        }

        /// <summary>Whether the cab wears another paint than the player's.</summary>
        public bool CabPainted { get; private set; }

        void EnsurePaint()
        {
            if (_paintRenderers == null)
                FindOnCab(CabPaintMaterial, PaintedCabMaterial, out _paintRenderers, out _paintSlots);
        }

        /// <summary>Every place on the cab that wears one of two materials, in whatever model the slot holds.</summary>
        void FindOnCab(string material, string orMaterial, out Renderer[] renderers, out int[] slots)
        {
            var found = new List<Renderer>();
            var places = new List<int>();
            if (cab != null)
            {
                foreach (var part in cab.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = part.sharedMaterials;
                    for (var m = 0; m < materials.Length; m++)
                    {
                        var name = materials[m] == null ? null : materials[m].name;
                        if (!string.Equals(name, material, StringComparison.Ordinal) && !string.Equals(name, orMaterial, StringComparison.Ordinal))
                            continue;
                        found.Add(part);
                        places.Add(m);
                    }
                }
            }

            renderers = found.ToArray();
            slots = places.ToArray();
        }

        /// <summary>The rims the truck wears (<see cref="FacilityTruckLook"/>); 0 is its own.</summary>
        public int Rims { get; private set; }

        /// <summary>Gives every wheel of the truck other rims: the painted sheet is moved under them, no model and no material changes.</summary>
        public void SetRims(int rims)
        {
            rims = Mathf.Clamp(rims, 0, FacilityTruckLook.RimCount - 1);
            if (rims == Rims)
                return;
            Rims = rims;
            EnsureParts();
            var offset = FacilityTruckLook.RimOffset(rims);
            if (_block == null)
                _block = new MaterialPropertyBlock();
            _block.Clear();
            _block.SetVector(BaseMapStId, new Vector4(1f, 1f, offset.x, offset.y));
            for (var i = 0; i < _wheels.Length; i++)
            {
                var wheel = _wheels[i] != null ? _wheels[i].GetComponent<Renderer>() : null;
                if (wheel != null)
                    wheel.SetPropertyBlock(rims == 0 ? null : _block);
            }
        }

        /// <summary>
        /// The place on the cab where a part hangs, made when first asked for: whatever is put under it moves with the cab.
        /// Null without a cab.
        /// </summary>
        public Transform Spot(FacilityTruckSpot spot)
        {
            if (cab == null)
                return null;
            var name = "Spot" + spot;
            var place = cab.Find(name);
            if (place != null)
                return place;
            place = new GameObject(name).transform;
            place.SetParent(cab, false);
            place.localPosition = FacilityTruckLook.Spot(spot);
            return place;
        }

        /// <summary>The material of the headlights' glass, in whatever cab model the slot holds.</summary>
        public const string HeadlightMaterial = "FacilityDockLight";

        /// <summary>Seconds the headlights take to come on or go out.</summary>
        public const float HeadlightSeconds = 0.35f;

        /// <summary>The glass of headlights that are off.</summary>
        static readonly Color HeadlightOff = new Color(0.34f, 0.37f, 0.42f);

        /// <summary>0 off .. 1 on.</summary>
        public float Headlights => Mathf.Max(0f, _headlights);

        /// <summary>Turns the headlights towards on or off by <paramref name="deltaSeconds"/>, at once with <paramref name="snap"/>. Allocates the first time only.</summary>
        public void ShowHeadlights(bool on, float deltaSeconds, bool snap)
        {
            var target = on ? 1f : 0f;
            var next = snap || _headlights < 0f ? target : Mathf.MoveTowards(_headlights, target, deltaSeconds > 0f ? deltaSeconds / HeadlightSeconds : 0f);
            if (next == _headlights)
                return;
            _headlights = next;
            if (_lensRenderers == null)
            {
                FindOnCab(HeadlightMaterial, HeadlightMaterial, out _lensRenderers, out _lensSlots);
                _lensColor = _lensRenderers.Length > 0 ? _lensRenderers[0].sharedMaterials[_lensSlots[0]].GetColor(BaseColorId) : Color.white;
                if (headlightPool != null)
                    _poolColor = headlightPool.sharedMaterial.GetColor(BaseColorId);
            }

            if (_block == null)
                _block = new MaterialPropertyBlock();
            _block.Clear();
            _block.SetColor(BaseColorId, Color.Lerp(HeadlightOff, _lensColor, next));
            for (var i = 0; i < _lensRenderers.Length; i++)
                _lensRenderers[i].SetPropertyBlock(next >= 1f ? null : _block, _lensSlots[i]);
            if (headlightPool == null)
                return;
            headlightPool.enabled = next > 0f;
            _block.Clear();
            _block.SetColor(BaseColorId, new Color(_poolColor.r, _poolColor.g, _poolColor.b, _poolColor.a * next));
            headlightPool.SetPropertyBlock(_block);
        }

        public void OnModelSlotRebuilt(FacilityModelSlot slot)
        {
            _partsBound = false;
            _paintRenderers = null;
            CabPainted = false;
            _lensRenderers = null;
            _headlights = -1f;
            Rims = 0;
        }

        /// <summary>
        /// Puts the truck at <paramref name="position"/> turned to <paramref name="rotation"/> (the yard's pose) and moves
        /// the wheels, cab and trailer for the motion since the last call, <paramref name="deltaSeconds"/> ago. With
        /// <paramref name="snap"/> (the truck just appeared) the polish starts from rest. Does not allocate.
        /// </summary>
        public void Drive(Vector3 position, Quaternion rotation, float deltaSeconds, bool snap)
        {
            Drive(position, rotation, 0f, deltaSeconds, snap);
        }

        /// <summary>
        /// As <see cref="Drive(Vector3, Quaternion, float, bool)"/>, with the cab turned <paramref name="articulationDegrees"/>
        /// about the kingpin from the trailer (positive clockwise seen from above; see <see cref="ArticulationDegrees"/>).
        /// The steering, lean and pitch follow the cab. Does not allocate.
        /// </summary>
        public void Drive(Vector3 position, Quaternion rotation, float articulationDegrees, float deltaSeconds, bool snap)
        {
            transform.SetPositionAndRotation(position, rotation);
            EnsureParts();
            _articulation = Mathf.Clamp(articulationDegrees, -FacilityYardPath.MaxArticulationDegrees, FacilityYardPath.MaxArticulationDegrees);

            // The cab steers and leans by its own heading: the trailer's plus the articulation.
            var yaw = rotation.eulerAngles.y + _articulation;
            var kingpin = position + rotation * KingpinLocal;
            var axle = position + rotation * TrailerAxleLocal;
            var delta = position - _lastPosition;
            if (snap || !_hasPose || !(deltaSeconds > 0f) || delta.sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                _hasPose = true;
                _lastPosition = position;
                _lastKingpin = kingpin;
                _lastAxle = axle;
                _lastYaw = yaw;
                _speed = 0f;
                _trailerSteer = 0f;
                _acceleration = 0f;
                _yawRate = 0f;
                _pitch = 0f;
                _roll = 0f;
                ApplyParts();
                return;
            }

            // The model's front is local −Z (FacilityTruckRoute.TruckRotation). The cab's drive axle is under the kingpin and
            // rolls the way the cab points; the trailer's axle rolls the way it really goes.
            var front = rotation * Quaternion.Euler(0f, _articulation, 0f) * Vector3.back;
            var travel = Vector3.Dot(kingpin - _lastKingpin, front);
            var rolled = Quaternion.Inverse(rotation) * (axle - _lastAxle);
            _lastKingpin = kingpin;
            _lastAxle = axle;
            var measuredSpeed = travel / deltaSeconds;
            var measuredYawRate = Mathf.DeltaAngle(_lastYaw, yaw) / deltaSeconds;
            _lastPosition = position;
            _lastYaw = yaw;

            var k = 1f - Mathf.Exp(-deltaSeconds / Smoothing);
            var speed = Mathf.Lerp(_speed, measuredSpeed, k);
            _acceleration = Mathf.Lerp(_acceleration, (speed - _speed) / deltaSeconds, k);
            _speed = speed;
            _yawRate = Mathf.Lerp(_yawRate, measuredYawRate, k);

            _spin = Mathf.Repeat(_spin + travel / WheelRadius * Mathf.Rad2Deg, 360f);
            var way = Mathf.Sqrt(rolled.x * rolled.x + rolled.z * rolled.z);
            _trailerSpin = Mathf.Repeat(_trailerSpin + (rolled.z > 0f ? -way : way) / WheelRadius * Mathf.Rad2Deg, 360f);
            if (way > deltaSeconds * 0.1f)
            {
                // Which way the axle goes against the trailer's length, folded into ±90° (reversing).
                var along = Mathf.Atan2(rolled.z > 0f ? rolled.x : -rolled.x, Mathf.Abs(rolled.z)) * Mathf.Rad2Deg;
                _trailerSteer = Mathf.Lerp(_trailerSteer, Mathf.Clamp(along, -MaxSteerDegrees, MaxSteerDegrees), k);
            }

            if (Mathf.Abs(_speed) > 0.3f)
                _steer = Mathf.Lerp(_steer, SteerFor(_speed, _yawRate), k);
            _pitch = PitchFor(_acceleration);
            _roll = RollFor(_speed, _yawRate);
            ApplyParts();
        }

        /// <summary>
        /// The cab's articulation in degrees for a trailer heading and a cab heading (world, on the ground): the signed angle
        /// about world up from the trailer's to the cab's, as <see cref="Drive(Vector3, Quaternion, float, float, bool)"/> takes it.
        /// </summary>
        public static float ArticulationDegrees(Vector3 heading, Vector3 cabHeading)
        {
            heading.y = 0f;
            cabHeading.y = 0f;
            if (heading.sqrMagnitude < 1e-8f || cabHeading.sqrMagnitude < 1e-8f)
                return 0f;
            return Vector3.SignedAngle(heading, cabHeading, Vector3.up);
        }

        /// <summary>Front wheel angle for a speed (m/s, signed) and a turn rate (degrees per second), degrees.</summary>
        public static float SteerFor(float speed, float yawRateDegrees)
        {
            if (Mathf.Abs(speed) < 0.05f)
                return 0f;
            var angle = Mathf.Atan(Wheelbase * yawRateDegrees * Mathf.Deg2Rad / speed) * Mathf.Rad2Deg;
            return Mathf.Clamp(angle, -MaxSteerDegrees, MaxSteerDegrees);
        }

        /// <summary>Cab pitch for an acceleration along the heading (m/s²): braking dips the nose, pulling away lifts it.</summary>
        public static float PitchFor(float acceleration)
        {
            return Mathf.Clamp(acceleration * PitchPerAcceleration, -MaxPitchDegrees, MaxPitchDegrees);
        }

        /// <summary>Lean for a speed (m/s) and turn rate (degrees per second): outwards, by the sideways acceleration.</summary>
        public static float RollFor(float speed, float yawRateDegrees)
        {
            var lateral = speed * yawRateDegrees * Mathf.Deg2Rad;
            return Mathf.Clamp(-lateral * RollPerLateral, -MaxRollDegrees, MaxRollDegrees);
        }

        static readonly Quaternion LyingFlat = Quaternion.Euler(90f, 0f, 0f);

        void ApplyParts()
        {
            if (cab != null)
            {
                // Turned about the kingpin by the articulation, then pitched and leaned on its own.
                var turn = Quaternion.Euler(0f, _articulation, 0f);
                cab.localPosition = KingpinLocal + turn * (_cabBasePosition - KingpinLocal);
                cab.localRotation = turn * _cabBase * Quaternion.Euler(_pitch, 0f, _roll);
                // The light on the ground turns with the cab, but does not dip with it.
                if (headlightPool != null)
                {
                    headlightPool.transform.localPosition = KingpinLocal + turn * (_poolBase - KingpinLocal);
                    headlightPool.transform.localRotation = turn * LyingFlat;
                }
            }

            if (trailer != null)
                trailer.localRotation = _trailerBase * Quaternion.Euler(0f, 0f, _roll * 0.6f);

            var spin = Quaternion.AngleAxis(_spin, Vector3.right);
            var steer = Quaternion.AngleAxis(_steer, Vector3.up);
            var trailerTurn = Quaternion.AngleAxis(_trailerSteer, Vector3.up) * Quaternion.AngleAxis(_trailerSpin, Vector3.right);
            for (var i = 0; i < _wheels.Length; i++)
            {
                var wheel = _wheels[i];
                if (wheel == null)
                    continue;
                wheel.localRotation = (_wheelTrailer[i] ? trailerTurn : _wheelFront[i] ? steer * spin : spin) * _wheelBase[i];
            }
        }

        /// <summary>Finds the wheels under the cab and trailer, once and after a model swap. Allocates then only.</summary>
        void EnsureParts()
        {
            if (_partsBound)
                return;
            _partsBound = true;

            // Put the old wheels back before reading the new ones' rest pose.
            for (var i = 0; i < _wheels.Length; i++)
            {
                if (_wheels[i] != null)
                    _wheels[i].localRotation = _wheelBase[i];
            }

            if (cab != null && !_cabBound)
            {
                _cabBound = true;
                _cabBase = cab.localRotation;
                _cabBasePosition = cab.localPosition;
                if (headlightPool != null)
                    _poolBase = headlightPool.transform.localPosition;
            }

            var wheels = new List<Transform>();
            Collect(cab, wheels);
            var cabWheels = wheels.Count;
            Collect(trailer, wheels);
            _wheels = wheels.ToArray();
            _wheelBase = new Quaternion[_wheels.Length];
            _wheelFront = new bool[_wheels.Length];
            _wheelTrailer = new bool[_wheels.Length];
            for (var i = 0; i < _wheels.Length; i++)
            {
                _wheelBase[i] = _wheels[i].localRotation;
                _wheelFront[i] = _wheels[i].name.StartsWith("WheelFront", StringComparison.Ordinal);
                _wheelTrailer[i] = i >= cabWheels;
            }
        }

        static void Collect(Transform root, List<Transform> wheels)
        {
            if (root == null)
                return;
            foreach (var part in root.GetComponentsInChildren<Transform>(true))
            {
                if (part != root && part.name.StartsWith("Wheel", StringComparison.Ordinal))
                    wheels.Add(part);
            }
        }
    }
}
