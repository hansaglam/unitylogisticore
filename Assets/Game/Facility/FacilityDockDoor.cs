using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// A ramp's roll-up dock door (<see cref="FacilityStructureModels.BuildRamp"/> adds it to every ramp, the starter
    /// ramps and the built ones). It rolls up while its ramp's truck backs on, stays up while the truck is loaded
    /// and while the ramp's forklift is still out, and rolls down after, before the loaded truck pulls out (<see cref="WantsOpen"/>), timed by the yard's
    /// ramp state (<see cref="OpenLeadSeconds"/> before the truck stands there, down <see cref="CloseDelaySeconds"/> after
    /// it leaves, easing at the stops), and for a forklift's errand in a quiet yard (<see cref="FacilityPalletErrands"/>).
    /// The door's top edge never moves, so the ramp gauge anchored there stays put. The ramp's lamp is on while the door is up
    /// (owner, 2 January 2027: an empty ramp with a shut door stood lit).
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
        /// door reaches the top <see cref="OpenMarginSeconds"/> before the trailer's rear meets the dock (synced with the
        /// docking: it no longer stands open long before the truck comes).
        /// </summary>
        public const float OpenLeadSeconds = RollSeconds + OpenMarginSeconds;

        /// <summary>How long before the truck stands at the ramp the door is fully up.</summary>
        public const float OpenMarginSeconds = 0.5f;

        /// <summary>
        /// Seconds the door stays up after it is no longer wanted (the truck pulls out, the forklift is back inside), so it
        /// rolls down behind the leaving trailer instead of onto it.
        /// </summary>
        public const float CloseDelaySeconds = 0.8f;

        /// <summary>How far the door may stand from its ramp's door anchor to count as that ramp's, metres.</summary>
        public const float RampMatchDistance = 1.5f;

        const float FindDriverEverySeconds = 1f;

        /// <summary>How long the leaf rebounds after it lands shut, seconds.</summary>
        public const float LandingSeconds = 0.3f;

        /// <summary>How high the leaf rebounds after it lands shut, metres.</summary>
        public const float LandingRebound = 0.04f;

        /// <summary>
        /// A jammed door (facility moment door_stuck, 25 December): the leaf hangs this crooked and moves only between
        /// <see cref="JamLow"/> and <see cref="JamHigh"/>. High is still above the ramp's forklift, which goes on working.
        /// </summary>
        public const float JamDegrees = 11f;
        public const float JamLow = 0.42f;
        public const float JamHigh = 0.72f;

        /// <summary>Seconds the leaf takes to hang crooked, or straight again once it is repaired.</summary>
        public const float JamSeconds = 0.35f;

        /// <summary>The jammed motor tries again this often, seconds, and shakes the leaf that long.</summary>
        const float TryEverySeconds = 1.9f;
        const float TryLasts = 0.45f;
        const float TryDegrees = 1.8f;

        [SerializeField] Transform door;
        [SerializeField] Transform[] slats = Array.Empty<Transform>();

        FacilityTruckLoopDriver _driver;
        float _sinceFind = FindDriverEverySeconds;
        int _ramp = -1;
        float _openness;
        float _sinceLanded = LandingSeconds;
        float _closeHold;
        float _applied = -1f;
        float[] _slatHeights;
        MeshRenderer[] _lamps;
        Color[] _lampColors;
        MaterialPropertyBlock _lampBlock;
        float _lit = -1f;
        bool _jamMoves;
        float _jam;
        float _jamClock;
        float _tilt;
        Quaternion _upright = Quaternion.identity;

        public Transform Door => door;

        /// <summary>0 shut, 1 fully rolled up.</summary>
        public float Openness => _openness;

        /// <summary>Whether the door is jammed: it hangs crooked until <see cref="SetStuck"/> frees it.</summary>
        public bool Stuck { get; private set; }

        /// <summary>The ramp (0-based) this door belongs to, or −1 before the truck loop was found.</summary>
        public int Ramp => _ramp;

        /// <summary>
        /// Called by the model builder: the door block (the primitive leaf, or the <see cref="FacilityModelKit.RampDoor"/>
        /// slot's anchor stretched to the opening) and its loose slats (none for a slot model), in the ramp's local space.
        /// </summary>
        internal void Configure(Transform doorBlock, Transform[] doorSlats)
        {
            door = doorBlock;
            slats = doorSlats ?? Array.Empty<Transform>();
            _upright = door != null ? door.localRotation : Quaternion.identity;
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
            // A loaded truck is done with the door: it comes down behind the last trip, before the truck pulls out.
            if (yard.IsShutIn(truck))
                state = FacilityDockState.Departing;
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

        /// <summary>Test seam: sets the door's travel (0 shut .. 1 up) and shapes it, as if it had rolled there.</summary>
        internal void SetOpenness(float openness)
        {
            _openness = Mathf.Clamp01(openness);
            Apply(DisplayOpenness(_openness));
            Light(LampLight(_openness, Stuck));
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

            var wanted = _driver != null && (WantsOpen(_driver.Yard, _ramp) || _driver.Errands.IsOut(_ramp));
            // The wait is for a trailer that is leaving; one that still stands at the ramp is shut in at once.
            if (!wanted && _driver != null && _driver.Yard.IsShutIn(_driver.Yard.RampTruck(_ramp)))
                _closeHold = 0f;
            var open = HoldOpen(wanted, ref _closeHold, deltaSeconds);

            var before = _openness;
            _openness = Stuck
                ? Mathf.MoveTowards(_openness, open ? JamHigh : JamLow, deltaSeconds > 0f ? deltaSeconds / RollSeconds : 0f)
                : Step(_openness, open, deltaSeconds);
            if (before > 0f && _openness <= 0f)
                _sinceLanded = 0f;
            else if (_sinceLanded < LandingSeconds)
                _sinceLanded += deltaSeconds > 0f ? deltaSeconds : 0f;
            Apply(DisplayOpenness(_openness) + LandingBounce(_sinceLanded));
            if (Stuck || _jam > 0f)
                Hang(deltaSeconds);
            Light(LampLight(_openness, Stuck));
        }

        /// <summary>The lamp's parts by name under the ramp, and the one the leaf carries (<see cref="FacilityStructureModels.BuildRamp"/>).</summary>
        static readonly string[] LampParts = { "DockLight", "LampWall", "LampHall", "LampFloor", "LampGround" };
        const string LampLeaf = "LampLeaf";

        /// <summary>How bright the glass of a lamp that is off still looks: dark, not gone.</summary>
        const float GlassOff = 0.22f;

        /// <summary>How much of its light the lamp gives: none at a shut door, all of it well before the door is up.</summary>
        public static float LampLight(float openness, bool stuck)
        {
            return stuck ? 1f : Mathf.Clamp01(openness * 2.5f);
        }

        /// <summary>The light the lamp gives now (tests).</summary>
        internal float Lit => _lit;

        /// <summary>Shows the lamp at <paramref name="share"/> of its light. The materials are never touched.</summary>
        void Light(float share)
        {
            if (Mathf.Approximately(share, _lit))
                return;
            _lit = share;
            if (_lamps == null)
                FindLamps();
            for (var i = 0; i < _lamps.Length; i++)
            {
                if (_lamps[i] == null)
                    continue;
                var glass = i == 0;
                var color = _lampColors[i];
                if (glass)
                    color = Color.Lerp(new Color(color.r * GlassOff, color.g * GlassOff, color.b * GlassOff, color.a), color, share);
                else
                    color.a *= share;
                if (!glass && _lamps[i].enabled != share > 0f)
                    _lamps[i].enabled = share > 0f;
                if (share >= 1f)
                {
                    _lamps[i].SetPropertyBlock(null);
                    continue;
                }

                _lampBlock.SetColor(BaseColor, color);
                _lamps[i].SetPropertyBlock(_lampBlock);
            }
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        void FindLamps()
        {
            _lampBlock = new MaterialPropertyBlock();
            _lamps = new MeshRenderer[LampParts.Length + 1];
            _lampColors = new Color[_lamps.Length];
            for (var i = 0; i < _lamps.Length; i++)
            {
                var part = i < LampParts.Length ? transform.Find(LampParts[i]) : door != null ? door.Find(LampLeaf) : null;
                var drawn = part != null ? part.GetComponent<MeshRenderer>() : null;
                if (drawn == null || drawn.sharedMaterial == null || !drawn.sharedMaterial.HasProperty(BaseColor))
                    continue;
                _lamps[i] = drawn;
                _lampColors[i] = drawn.sharedMaterial.GetColor(BaseColor);
            }
        }

        /// <summary>
        /// Jams the door, or frees it: freed, it straightens and rolls again as its ramp wants. <paramref name="moves"/> is
        /// whether the motor shakes the leaf now and then (not on Effects Low).
        /// </summary>
        public void SetStuck(bool stuck, bool moves = true)
        {
            if (stuck && !Stuck && _jam <= 0f && door != null)
                _upright = door.localRotation;
            Stuck = stuck;
            _jamMoves = moves;
            _jamClock = 0f;
        }

        void Hang(float seconds)
        {
            seconds = seconds > 0f ? seconds : 0f;
            _jam = Mathf.MoveTowards(_jam, Stuck ? 1f : 0f, seconds / JamSeconds);
            _jamClock += seconds;
            var tilt = JamDegrees * _jam * _jam * (3f - 2f * _jam);
            if (Stuck && _jamMoves)
            {
                var t = Mathf.Repeat(_jamClock, TryEverySeconds);
                if (t < TryLasts)
                    tilt += Mathf.Sin(t * 42f) * TryDegrees * (1f - t / TryLasts) * _jam;
            }

            if (door == null || Mathf.Abs(tilt - _tilt) < 0.01f && _jam > 0f)
                return;
            _tilt = tilt;
            door.localRotation = _upright * Quaternion.Euler(0f, 0f, tilt);
        }

        /// <summary>
        /// The small rebound of the leaf <paramref name="sinceLanded"/> seconds after it lands shut, as openness: up by
        /// <see cref="LandingRebound"/> and down again within <see cref="LandingSeconds"/>; 0 outside that.
        /// </summary>
        public static float LandingBounce(float sinceLanded)
        {
            if (!(sinceLanded >= 0f) || sinceLanded >= LandingSeconds)
                return 0f;
            var travel = FacilityStructureModels.DoorHeight - FacilityStructureModels.DockHeight - RolledHeight;
            return Mathf.Sin(Mathf.PI * sinceLanded / LandingSeconds) * LandingRebound / travel;
        }

        /// <summary>
        /// Whether the door keeps rolling up: while it is wanted, and for <see cref="CloseDelaySeconds"/> after
        /// (<paramref name="hold"/> counts that time down). Does not allocate.
        /// </summary>
        public static bool HoldOpen(bool wanted, ref float hold, float seconds)
        {
            if (wanted)
            {
                hold = CloseDelaySeconds;
                return true;
            }

            if (hold <= 0f)
                return false;
            hold -= seconds > 0f ? seconds : 0f;
            return true;
        }

        /// <summary>The shown openness for the door's travel 0..1: it eases out of the stops instead of starting and stopping hard (and rebounds a little on landing: <see cref="LandingBounce"/>).</summary>
        public static float DisplayOpenness(float openness)
        {
            var t = Mathf.Clamp01(openness);
            return t * t * (3f - 2f * t);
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

        /// <summary>
        /// Looks for the truck loop and this door's ramp at most once per <see cref="FindDriverEverySeconds"/> (the first
        /// time at once): a door that matches no ramp does not scan the ramps every frame.
        /// </summary>
        void FindRamp(float deltaSeconds)
        {
            _sinceFind += deltaSeconds > 0f ? deltaSeconds : 0f;
            if (_sinceFind < FindDriverEverySeconds)
                return;
            _sinceFind = 0f;
            if (_driver == null)
            {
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
