using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The belt conveyor beside a ramp door (<see cref="FacilityModelKit.Conveyor"/> slot, on the anchor
    /// <see cref="FacilityStructureModels.ConveyorName"/>). It runs into the building while its ramp's door is up and
    /// spins down when the door shuts. Animation is cheap on purpose: the belt texture scrolls through one shared
    /// <see cref="MaterialPropertyBlock"/> (<c>_BaseMap_ST</c> offset, the material asset is never touched), the rollers
    /// turn and the cartons slide along the belt and wrap. Works with any model: renderers named "Belt…" scroll,
    /// transforms named "Roller…" spin about their parent's X axis and "Carton…" ride along local Z. No allocation per
    /// frame; nothing moves while the belt stands.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityConveyor : MonoBehaviour, IFacilityModelSlotListener
    {
        /// <summary>Belt speed when running, metres per second (into the building, local +Z).</summary>
        public const float BeltSpeed = 0.7f;

        /// <summary>Seconds to spin up from standing to full speed, and back.</summary>
        public const float SpinUpSeconds = 0.6f;

        /// <summary>Roller radius used to turn belt travel into roller spin, metres.</summary>
        public const float RollerRadius = 0.06f;

        /// <summary>Belt length one texture tile covers, metres.</summary>
        public const float TileMeters = 0.4f;

        /// <summary>The door must be at least this far up for the belt to run.</summary>
        public const float RunOpenness = 0.5f;

        static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        [SerializeField] FacilityDockDoor door;

        Renderer[] _belts = Array.Empty<Renderer>();
        Vector4[] _beltTiling = Array.Empty<Vector4>();
        Transform[] _rollers = Array.Empty<Transform>();
        Quaternion[] _rollerBase = Array.Empty<Quaternion>();
        Transform[] _cartons = Array.Empty<Transform>();
        float _cartonMinZ;
        float _cartonMaxZ;
        float _cartonTravelScale = 1f;
        MaterialPropertyBlock _block;
        bool _bound;
        float _speed;
        float _offset;
        float _rollerAngle;
        float _appliedOffset = float.NaN;

        /// <summary>Belt speed now, metres per second.</summary>
        public float Speed => _speed;

        /// <summary>Distance the belt has travelled, metres (wrapped to one texture tile).</summary>
        public float Offset => _offset;

        public int BeltCount => _belts.Length;
        public int RollerCount => _rollers.Length;
        public int CartonCount => _cartons.Length;

        /// <summary>Called by the ramp builder: the door whose openness starts and stops the belt.</summary>
        internal void Configure(FacilityDockDoor dockDoor)
        {
            door = dockDoor;
        }

        public void OnModelSlotRebuilt(FacilityModelSlot slot)
        {
            _bound = false;
        }

        void Awake()
        {
            Bind();
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>The next belt speed after <paramref name="seconds"/>: towards full speed while <paramref name="running"/>, else towards 0.</summary>
        public static float StepSpeed(float speed, bool running, float seconds)
        {
            var delta = seconds > 0f ? BeltSpeed * seconds / SpinUpSeconds : 0f;
            return Mathf.Clamp(running ? speed + delta : speed - delta, 0f, BeltSpeed);
        }

        /// <summary>
        /// The texture offset (in tiles, wrapped to 0..1) for a belt travel of <paramref name="meters"/>: the stripes move
        /// towards +Z. The belt material's tiling makes one tile <see cref="TileMeters"/> long.
        /// </summary>
        public static float TextureOffset(float meters)
        {
            return Mathf.Repeat(-meters / TileMeters, 1f);
        }

        /// <summary>Whether the belt runs for a door openness: once the door is half up.</summary>
        public static bool Runs(float doorOpenness)
        {
            return doorOpenness >= RunOpenness;
        }

        /// <summary>Advances the belt by <paramref name="deltaSeconds"/>. Does not allocate.</summary>
        internal void Tick(float deltaSeconds)
        {
            if (!_bound)
                Bind();
            if (!(deltaSeconds > 0f) || deltaSeconds > 1f)
                return;

            _speed = StepSpeed(_speed, door != null && Runs(door.Openness), deltaSeconds);
            if (_speed <= 0f)
                return;

            var travel = _speed * deltaSeconds;
            _offset = Mathf.Repeat(_offset + travel, TileMeters);
            _rollerAngle = Mathf.Repeat(_rollerAngle + travel / RollerRadius * Mathf.Rad2Deg, 360f);
            Apply(travel);
        }

        void Apply(float travel)
        {
            var offset = TextureOffset(_offset);
            if (offset != _appliedOffset)
            {
                _appliedOffset = offset;
                for (var i = 0; i < _belts.Length; i++)
                {
                    var belt = _belts[i];
                    if (belt == null)
                        continue;
                    var st = _beltTiling[i];
                    belt.GetPropertyBlock(_block);
                    _block.SetVector(BaseMapStId, new Vector4(st.x, st.y, st.z, st.w + offset));
                    belt.SetPropertyBlock(_block);
                }
            }

            var spin = Quaternion.AngleAxis(_rollerAngle, Vector3.right);
            for (var i = 0; i < _rollers.Length; i++)
            {
                if (_rollers[i] != null)
                    _rollers[i].localRotation = spin * _rollerBase[i];
            }

            var span = _cartonMaxZ - _cartonMinZ;
            for (var i = 0; i < _cartons.Length; i++)
            {
                var carton = _cartons[i];
                if (carton == null)
                    continue;
                var local = carton.localPosition;
                local.z += travel * _cartonTravelScale;
                if (span > 0f && local.z > _cartonMaxZ)
                    local.z -= span;
                carton.localPosition = local;
            }
        }

        /// <summary>Finds the belts, rollers and cartons under the conveyor by name. Allocates; on Awake and after a model swap.</summary>
        internal void Bind()
        {
            _bound = true;
            if (_block == null)
                _block = new MaterialPropertyBlock();

            var belts = new List<Renderer>();
            var rollers = new List<Transform>();
            var cartons = new List<Transform>();
            foreach (var part in GetComponentsInChildren<Transform>(true))
            {
                var name = part.name;
                if (name.StartsWith("Belt", StringComparison.Ordinal))
                {
                    var renderer = part.GetComponent<Renderer>();
                    if (renderer != null)
                        belts.Add(renderer);
                }
                else if (name.StartsWith("Roller", StringComparison.Ordinal))
                {
                    rollers.Add(part);
                }
                else if (name.StartsWith("Carton", StringComparison.Ordinal))
                {
                    cartons.Add(part);
                }
            }

            _belts = belts.ToArray();
            _beltTiling = new Vector4[_belts.Length];
            for (var i = 0; i < _belts.Length; i++)
            {
                var material = _belts[i].sharedMaterial;
                _beltTiling[i] = material != null && material.HasProperty(BaseMapStId) ? material.GetVector(BaseMapStId) : new Vector4(1f, 1f, 0f, 0f);
                if (_beltTiling[i].x == 0f && _beltTiling[i].y == 0f)
                    _beltTiling[i] = new Vector4(1f, 1f, 0f, 0f);
            }

            _rollers = rollers.ToArray();
            _rollerBase = new Quaternion[_rollers.Length];
            for (var i = 0; i < _rollers.Length; i++)
                _rollerBase[i] = _rollers[i].localRotation;

            _cartons = cartons.ToArray();
            // Cartons wrap over the belt's length, in their parent's space (the model's root may be scaled into the box).
            var half = FacilityModelKit.ConveyorSize.z * 0.5f - 0.25f;
            _cartonMinZ = -half;
            _cartonMaxZ = half;
            _cartonTravelScale = 1f;
            var parent = _cartons.Length > 0 ? _cartons[0].parent : null;
            if (parent != null && parent != transform && parent.localScale.z > 1e-4f)
            {
                var scale = parent.localScale.z;
                _cartonTravelScale = 1f / scale;
                _cartonMinZ = (-half - parent.localPosition.z) / scale;
                _cartonMaxZ = (half - parent.localPosition.z) / scale;
            }

            _appliedOffset = float.NaN;
        }
    }
}
