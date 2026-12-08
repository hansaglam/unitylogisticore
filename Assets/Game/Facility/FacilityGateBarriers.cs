using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The gate's two barrier arms (<see cref="FacilityYardScenery"/> posts): each lies across its lane, the entry arm
    /// across the entry lane and the exit arm across the exit lane, and swings up when a truck drives near the gate
    /// (<see cref="WantsOpen"/>), timed by the yard's truck poses. An arm is fully up before any truck's footprint can
    /// reach the lowered arm (the traffic tests check every truck path), and drops again once the trucks have gone.
    /// <para>
    /// The arms rotate on a pivot at the post's top; no allocation per frame, and a pivot only turns while its arm moves.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityGateBarriers : MonoBehaviour
    {
        /// <summary>Seconds from down to fully up, and back.</summary>
        public const float RaiseSeconds = 1f;

        /// <summary>The arm's angle when fully up, degrees above the ground (not quite vertical, as real booms stop).</summary>
        public const float RaisedAngle = 85f;

        /// <summary>Height of the post's top, where the arm turns, metres.</summary>
        public const float PivotHeight = 1.1f;

        /// <summary>Half the arm's thickness on the ground, metres.</summary>
        public const float ArmHalfWidth = 0.08f;

        /// <summary>How far short of its lane's far edge the lowered arm ends, metres.</summary>
        public const float ArmTipGap = 0.2f;

        /// <summary>Extra time beyond <see cref="RaiseSeconds"/> a truck needs to reach the arm, so the arm is up in time.</summary>
        public const float RaiseMarginSeconds = 0.5f;

        [SerializeField] FacilityTruckLoopDriver driver;
        [SerializeField] Transform entryArm;
        [SerializeField] Transform exitArm;
        [SerializeField] float cellSize = FacilityPlotLayout.DefaultCellSize;

        float _entry;
        float _exit;
        float _entryApplied = -1f;
        float _exitApplied = -1f;
        bool _geometry;
        Vector2 _entryPivot;
        Vector2 _exitPivot;
        float _entryRadius;
        float _exitRadius;

        public Transform EntryArm => entryArm;
        public Transform ExitArm => exitArm;

        /// <summary>0 down, 1 fully up.</summary>
        public float EntryOpenness => _entry;

        public float ExitOpenness => _exit;

        // ----- Geometry (yard metres: x east, y south from the plot's north-west corner) -----

        /// <summary>Where an arm turns: the centre of its post.</summary>
        public static Vector2 Pivot(bool entry, float cell)
        {
            return FacilityYardScenery.Box(entry ? FacilityYardScenery.EntryBarrierIndex : FacilityYardScenery.ExitBarrierIndex, cell).Center;
        }

        /// <summary>Which way a lowered arm points: the entry arm south across the entry lane, the exit arm north across the exit lane.</summary>
        public static Vector2 Direction(bool entry)
        {
            return entry ? Vector2.up : Vector2.down;
        }

        /// <summary>The arm's length: from its pivot to <see cref="ArmTipGap"/> short of its lane's far edge.</summary>
        public static float ArmLength(bool entry, float cell)
        {
            var pivot = Pivot(entry, cell);
            return entry
                ? FacilityV3Layout.EntryLane.YMax * cell - ArmTipGap - pivot.y
                : pivot.y - (FacilityV3Layout.ExitLane.Y * cell + ArmTipGap);
        }

        /// <summary>The ground a lowered arm covers.</summary>
        public static FacilityYardBox LoweredBox(bool entry, float cell)
        {
            var pivot = Pivot(entry, cell);
            var length = ArmLength(entry, cell);
            var direction = Direction(entry);
            return new FacilityYardBox(pivot + direction * (length * 0.5f), direction, length * 0.5f, ArmHalfWidth);
        }

        /// <summary>
        /// How near (truck root to pivot) a moving truck raises an arm: a truck's farthest corner from its root
        /// (<see cref="FacilityYardRoutes.CornerReach"/>) plus the arm's length plus the way it drives at
        /// <paramref name="forwardSpeed"/> while the arm goes up (<see cref="RaiseSeconds"/> + <see cref="RaiseMarginSeconds"/>).
        /// </summary>
        public static float OpenRadius(float armLength, float forwardSpeed)
        {
            return FacilityYardRoutes.CornerReach + armLength + Mathf.Max(0f, forwardSpeed) * (RaiseSeconds + RaiseMarginSeconds);
        }

        /// <summary>Whether an arm turning at <paramref name="pivot"/> is wanted up: a moving truck's root is within <paramref name="radius"/>.</summary>
        public static bool WantsOpen(FacilityTruckYard yard, Vector2 pivot, float radius)
        {
            if (yard == null)
                return false;
            var routes = yard.Routes;
            var reach = radius * radius;
            for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
            {
                var state = yard.TruckState(t);
                if (state != FacilityYardTruckState.ToQueue
                    && state != FacilityYardTruckState.ToDock
                    && state != FacilityYardTruckState.Departing)
                    continue;
                yard.TruckPose(t, out var position, out _);
                var delta = routes.ToYard(position) - pivot;
                if (delta.sqrMagnitude <= reach)
                    return true;
            }

            return false;
        }

        /// <summary>The next openness from <paramref name="openness"/> after <paramref name="seconds"/>, moving at <see cref="RaiseSeconds"/>.</summary>
        public static float Step(float openness, bool open, float seconds)
        {
            var delta = seconds > 0f ? seconds / RaiseSeconds : 0f;
            return Mathf.Clamp01(open ? openness + delta : openness - delta);
        }

        /// <summary>
        /// The pivot's world rotation for an arm and openness: its local +Z along the lowered arm, pitched up by
        /// <see cref="RaisedAngle"/> × openness.
        /// </summary>
        public static Quaternion ArmRotation(bool entry, float openness)
        {
            var along = FacilityYardRoutes.ToWorldDirection(Direction(entry));
            return Quaternion.LookRotation(along, Vector3.up) * Quaternion.Euler(-RaisedAngle * Mathf.Clamp01(openness), 0f, 0f);
        }

        /// <summary>Wires the barriers in the scene setup and tests.</summary>
        internal void Configure(FacilityTruckLoopDriver truckLoop, Transform entry, Transform exit, float cell)
        {
            driver = truckLoop;
            entryArm = entry;
            exitArm = exit;
            cellSize = cell;
            _geometry = false;
            _entryApplied = -1f;
            _exitApplied = -1f;
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Follows the yard by <paramref name="deltaSeconds"/>: each arm moves towards up or down. Does not allocate.</summary>
        internal void Tick(float deltaSeconds)
        {
            if (driver == null)
                return;

            EnsureGeometry();
            var yard = driver.Yard;
            _entry = Step(_entry, WantsOpen(yard, _entryPivot, _entryRadius), deltaSeconds);
            _exit = Step(_exit, WantsOpen(yard, _exitPivot, _exitRadius), deltaSeconds);
            Apply();
        }

        /// <summary>Turns the arms to the current openness; only an arm whose openness changed.</summary>
        internal void Apply()
        {
            if (entryArm != null && !Mathf.Approximately(_entry, _entryApplied))
            {
                _entryApplied = _entry;
                entryArm.rotation = ArmRotation(true, _entry);
            }

            if (exitArm != null && !Mathf.Approximately(_exit, _exitApplied))
            {
                _exitApplied = _exit;
                exitArm.rotation = ArmRotation(false, _exit);
            }
        }

        void EnsureGeometry()
        {
            if (_geometry)
                return;
            _geometry = true;
            var cell = cellSize > 0f ? cellSize : FacilityPlotLayout.DefaultCellSize;
            var speed = driver.Routes.ForwardSpeed;
            _entryPivot = Pivot(true, cell);
            _exitPivot = Pivot(false, cell);
            _entryRadius = OpenRadius(ArmLength(true, cell), speed);
            _exitRadius = OpenRadius(ArmLength(false, cell), speed);
        }
    }
}
