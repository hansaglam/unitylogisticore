using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// A ramp's roll-up dock door (<see cref="FacilityStructureModels.BuildRamp"/> adds it to every ramp, the starter
    /// ramps and the built ones). It rolls up while its ramp's truck backs on, stays up while the truck is at the ramp
    /// and while the ramp's forklift is still out, and rolls down after (<see cref="WantsOpen"/>), timed by the yard's
    /// ramp state. The door's top edge never moves, so the ramp gauge anchored there stays put.
    /// <para>
    /// It finds the scene's truck loop once, and its ramp by its position (<see cref="FacilityYardRoutes.Door"/>). Moves
    /// only while the door is rolling; no allocation per frame.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityDockDoor : MonoBehaviour
    {
        /// <summary>Seconds from shut to fully rolled up, and back.</summary>
        public const float RollSeconds = 1.2f;

        /// <summary>The door left showing under the drum when fully rolled up, metres.</summary>
        public const float RolledHeight = 0.3f;

        /// <summary>
        /// A truck driving to the ramp has the door start rolling up this many seconds before it stands at the ramp, so the
        /// door is up as it backs on (longer than <see cref="RollSeconds"/>).
        /// </summary>
        public const float OpenLeadSeconds = 3f;

        /// <summary>How far the door may stand from its ramp's door anchor to count as that ramp's, metres.</summary>
        public const float RampMatchDistance = 1.5f;

        const float FindDriverEverySeconds = 1f;

        [SerializeField] Transform door;
        [SerializeField] Transform[] slats = Array.Empty<Transform>();

        FacilityTruckLoopDriver _driver;
        float _sinceFind = FindDriverEverySeconds;
        int _ramp = -1;
        float _openness;
        float _applied = -1f;
        float[] _slatHeights;

        public Transform Door => door;

        /// <summary>0 shut, 1 fully rolled up.</summary>
        public float Openness => _openness;

        /// <summary>The ramp (0-based) this door belongs to, or −1 before the truck loop was found.</summary>
        public int Ramp => _ramp;

        /// <summary>Called by the model builder: the door block and its slats, in the ramp's local space.</summary>
        internal void Configure(Transform doorBlock, Transform[] doorSlats)
        {
            door = doorBlock;
            slats = doorSlats ?? Array.Empty<Transform>();
            _slatHeights = null;
            _applied = -1f;
        }

        /// <summary>
        /// Whether the door is wanted up: the ramp's truck is at most <see cref="OpenLeadSeconds"/> from standing at the
        /// ramp (<paramref name="secondsToDock"/>, its remaining drive and backing on) or stands there, or the ramp's
        /// forklift is still out (it drives through the door).
        /// </summary>
        public static bool WantsOpen(FacilityDockState ramp, float secondsToDock, FacilityForkliftState forklift)
        {
            return (ramp == FacilityDockState.Arriving && secondsToDock <= OpenLeadSeconds)
                || ramp == FacilityDockState.Docked
                || forklift != FacilityForkliftState.Idle;
        }

        /// <summary><see cref="WantsOpen(FacilityDockState, float, FacilityForkliftState)"/> for ramp <paramref name="ramp"/> of a yard.</summary>
        public static bool WantsOpen(FacilityTruckYard yard, int ramp)
        {
            if (yard == null || ramp < 0 || ramp >= FacilityTruckYard.MaxRamps)
                return false;
            var state = yard.RampState(ramp);
            var truck = yard.RampTruck(ramp);
            var toDock = state == FacilityDockState.Arriving && truck >= 0
                ? Mathf.Max(0f, yard.TruckStateDuration(truck) - yard.TruckElapsed(truck))
                : 0f;
            var forklift = yard.RampForklift(ramp);
            return WantsOpen(state, toDock, forklift != null ? forklift.State : FacilityForkliftState.Idle);
        }

        /// <summary>The next openness from <paramref name="openness"/> after <paramref name="seconds"/>, rolling at <see cref="RollSeconds"/>.</summary>
        public static float Step(float openness, bool open, float seconds)
        {
            var delta = seconds > 0f ? seconds / RollSeconds : 0f;
            return Mathf.Clamp01(open ? openness + delta : openness - delta);
        }

        /// <summary>The door block's height for an openness: the full opening when shut, <see cref="RolledHeight"/> when up.</summary>
        public static float DoorBlockHeight(float openness)
        {
            return Mathf.Lerp(FacilityStructureModels.DoorHeight - FacilityStructureModels.DockHeight, RolledHeight, Mathf.Clamp01(openness));
        }

        /// <summary>Binds the door to a truck loop and ramp directly (tests, or a caller that knows them).</summary>
        internal void Bind(FacilityTruckLoopDriver driver, int ramp)
        {
            _driver = driver;
            _ramp = ramp;
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Follows the ramp's state by <paramref name="deltaSeconds"/>. Does not allocate.</summary>
        internal void Tick(float deltaSeconds)
        {
            if (_ramp < 0)
                FindRamp(deltaSeconds);

            var open = _driver != null && WantsOpen(_driver.Yard, _ramp);

            _openness = Step(_openness, open, deltaSeconds);
            Apply(_openness);
        }

        /// <summary>Shapes the door for an openness: the block shrinks up towards the drum and the slats below it hide.</summary>
        internal void Apply(float openness)
        {
            if (door == null || Mathf.Approximately(openness, _applied))
                return;

            _applied = openness;
            EnsureSlatHeights();
            var height = DoorBlockHeight(openness);
            var top = FacilityStructureModels.DoorHeight;
            var scale = door.localScale;
            scale.y = height;
            door.localScale = scale;
            var position = door.localPosition;
            position.y = top - height * 0.5f;
            door.localPosition = position;

            var bottom = top - height;
            for (var i = 0; i < slats.Length; i++)
            {
                var slat = slats[i];
                if (slat == null)
                    continue;
                var show = _slatHeights[i] > bottom + 0.05f;
                if (slat.gameObject.activeSelf != show)
                    slat.gameObject.SetActive(show);
            }
        }

        void EnsureSlatHeights()
        {
            if (_slatHeights != null && _slatHeights.Length == slats.Length)
                return;
            _slatHeights = new float[slats.Length];
            for (var i = 0; i < slats.Length; i++)
                _slatHeights[i] = slats[i] != null ? slats[i].localPosition.y : 0f;
        }

        void FindRamp(float deltaSeconds)
        {
            if (_driver == null)
            {
                _sinceFind += deltaSeconds > 0f ? deltaSeconds : 0f;
                if (_sinceFind < FindDriverEverySeconds)
                    return;
                _sinceFind = 0f;
                _driver = FindAnyObjectByType<FacilityTruckLoopDriver>();
                if (_driver == null)
                    return;
            }

            _ramp = RampAt(_driver.Routes, door != null ? door.position : transform.position);
        }

        /// <summary>The ramp whose door anchor stands within <see cref="RampMatchDistance"/> (on the ground) of <paramref name="world"/>, or −1.</summary>
        public static int RampAt(FacilityYardRoutes routes, Vector3 world)
        {
            if (routes == null)
                return -1;
            for (var r = 0; r < FacilityYardRoutes.MaxRamps; r++)
            {
                var anchor = routes.Door(r);
                var dx = anchor.x - world.x;
                var dz = anchor.z - world.z;
                if (dx * dx + dz * dz <= RampMatchDistance * RampMatchDistance)
                    return r;
            }

            return -1;
        }
    }
}
