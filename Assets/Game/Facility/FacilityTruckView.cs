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
    /// wheels turn with the distance driven, the front wheels steer into the curve, the cab dips under braking and squats
    /// when it pulls away, and cab and trailer lean a little out of a turn. The truck's root (its footprint for the traffic
    /// rules) is never moved by it. Wheels are found by name ("Wheel…", front ones "WheelFront…") in whatever cab and
    /// trailer models the slots hold. No allocation per frame.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityTruckView : MonoBehaviour, IFacilityModelSlotListener
    {
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Wheel radius used to turn distance into wheel spin, metres.</summary>
        public const float WheelRadius = 0.5f;

        /// <summary>Distance between the steering and the rear axle used for the steering angle, metres.</summary>
        public const float Wheelbase = 4.2f;

        public const float MaxSteerDegrees = 32f;
        public const float MaxPitchDegrees = 1.6f;
        public const float MaxRollDegrees = 1.4f;

        /// <summary>Cab pitch per m/s² of acceleration along the cab's heading, degrees.</summary>
        public const float PitchPerAcceleration = 0.6f;

        /// <summary>Lean per m/s² of sideways acceleration in a turn, degrees.</summary>
        public const float RollPerLateral = 0.45f;

        /// <summary>Time constant of the smoothing on speed, acceleration and turn rate, seconds.</summary>
        public const float Smoothing = 0.18f;

        /// <summary>A jump farther than this between two frames is a teleport (pool reuse), not driving: the polish resets.</summary>
        public const float TeleportDistance = 4f;

        [SerializeField] Transform cab;
        [SerializeField] Transform trailer;
        [SerializeField] Renderer[] liveryRenderers;

        MaterialPropertyBlock _block;

        bool _partsBound;
        Transform[] _wheels = Array.Empty<Transform>();
        Quaternion[] _wheelBase = Array.Empty<Quaternion>();
        bool[] _wheelFront = Array.Empty<bool>();
        Quaternion _cabBase = Quaternion.identity;
        Quaternion _trailerBase = Quaternion.identity;

        bool _hasPose;
        Vector3 _lastPosition;
        float _lastYaw;
        float _speed;
        float _acceleration;
        float _yawRate;
        float _spin;
        float _steer;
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

        /// <summary>Wheel spin angle now, degrees.</summary>
        public float SpinDegrees => _spin;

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

        public void OnModelSlotRebuilt(FacilityModelSlot slot)
        {
            _partsBound = false;
        }

        /// <summary>
        /// Puts the truck at <paramref name="position"/> turned to <paramref name="rotation"/> (the yard's pose) and moves
        /// the wheels, cab and trailer for the motion since the last call, <paramref name="deltaSeconds"/> ago. With
        /// <paramref name="snap"/> (the truck just appeared) the polish starts from rest. Does not allocate.
        /// </summary>
        public void Drive(Vector3 position, Quaternion rotation, float deltaSeconds, bool snap)
        {
            transform.SetPositionAndRotation(position, rotation);
            EnsureParts();

            var yaw = rotation.eulerAngles.y;
            var delta = position - _lastPosition;
            if (snap || !_hasPose || !(deltaSeconds > 0f) || delta.sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                _hasPose = true;
                _lastPosition = position;
                _lastYaw = yaw;
                _speed = 0f;
                _acceleration = 0f;
                _yawRate = 0f;
                _pitch = 0f;
                _roll = 0f;
                ApplyParts();
                return;
            }

            // The model's front is local −Z (FacilityTruckRoute.TruckRotation).
            var front = rotation * Vector3.back;
            var travel = Vector3.Dot(delta, front);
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
            if (Mathf.Abs(_speed) > 0.3f)
                _steer = Mathf.Lerp(_steer, SteerFor(_speed, _yawRate), k);
            _pitch = PitchFor(_acceleration);
            _roll = RollFor(_speed, _yawRate);
            ApplyParts();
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

        void ApplyParts()
        {
            if (cab != null)
                cab.localRotation = _cabBase * Quaternion.Euler(_pitch, 0f, _roll);
            if (trailer != null)
                trailer.localRotation = _trailerBase * Quaternion.Euler(0f, 0f, _roll * 0.6f);

            var spin = Quaternion.AngleAxis(_spin, Vector3.right);
            var steer = Quaternion.AngleAxis(_steer, Vector3.up);
            for (var i = 0; i < _wheels.Length; i++)
            {
                var wheel = _wheels[i];
                if (wheel == null)
                    continue;
                wheel.localRotation = _wheelFront[i] ? steer * spin * _wheelBase[i] : spin * _wheelBase[i];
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

            var wheels = new List<Transform>();
            Collect(cab, wheels);
            Collect(trailer, wheels);
            _wheels = wheels.ToArray();
            _wheelBase = new Quaternion[_wheels.Length];
            _wheelFront = new bool[_wheels.Length];
            for (var i = 0; i < _wheels.Length; i++)
            {
                _wheelBase[i] = _wheels[i].localRotation;
                _wheelFront[i] = _wheels[i].name.StartsWith("WheelFront", StringComparison.Ordinal);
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
