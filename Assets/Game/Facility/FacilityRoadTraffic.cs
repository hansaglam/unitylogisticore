using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The cars that pass on the main road, as a plain simulation (24 December): now and then one drives north in its own
    /// lane (<see cref="FacilityYardRoutes.CarLaneX"/>), past the gate and away. Decoration only: the trucks never wait for a
    /// car. A car starts only while no truck is crossing its lane (<see cref="RoadIsClear"/>), and it is past the gate before
    /// a truck that sets off after it can get there. Yard metres, as <see cref="FacilityYardRoutes"/>; stepping does not
    /// allocate, and the same seed always gives the same traffic.
    /// </summary>
    public sealed class FacilityPassingCars
    {
        /// <summary>Speed past the gate, metres per second.</summary>
        public const float Speed = 11f;

        /// <summary>Where a car appears, south of the plot, and where it is gone, north of it.</summary>
        public const float StartY = 90f;
        public const float EndY = -62f;

        /// <summary>The wait between two cars, seconds: random between these, then until the road is clear.</summary>
        public const float MinGapSeconds = 7f;
        public const float MaxGapSeconds = 16f;

        /// <summary>The first car comes this soon after the facility opens.</summary>
        public const float FirstGapSeconds = 3f;

        /// <summary>Half a car's length and width.</summary>
        public const float HalfLength = 2.1f;
        public const float HalfWidth = 0.95f;

        /// <summary>A leaving truck is in its own lane once its root is this near the lane's middle.</summary>
        const float InLane = 0.4f;

        readonly float[] _y;
        readonly bool[] _driving;
        uint _random;
        float _wait = FirstGapSeconds;

        public FacilityPassingCars(int cars, uint seed)
        {
            _y = new float[Mathf.Max(0, cars)];
            _driving = new bool[_y.Length];
            _random = seed == 0u ? 1u : seed;
        }

        public int Count => _y.Length;

        /// <summary>Cars that have set off so far.</summary>
        public int Started { get; private set; }

        public bool IsDriving(int car) => car >= 0 && car < _y.Length && _driving[car];

        /// <summary>Yard y of a driving car's centre.</summary>
        public float CarY(int car) => car >= 0 && car < _y.Length ? _y[car] : StartY;

        /// <summary>True when the next car only waits for the road: the caller then asks <see cref="RoadIsClear"/>.</summary>
        public bool IsDue => _wait <= 0f;

        /// <summary>Moves the cars by <paramref name="seconds"/>; a car that is due sets off when <paramref name="mayStart"/> says so.</summary>
        public void Step(float seconds, bool mayStart)
        {
            if (!(seconds > 0f))
                return;

            for (var i = 0; i < _y.Length; i++)
            {
                if (!_driving[i])
                    continue;
                _y[i] -= Speed * seconds;
                if (_y[i] <= EndY)
                    _driving[i] = false;
            }

            if (_wait > 0f)
            {
                _wait -= seconds;
                return;
            }

            if (!mayStart)
                return;
            for (var i = 0; i < _y.Length; i++)
            {
                if (_driving[i])
                    continue;
                _driving[i] = true;
                _y[i] = StartY;
                Started++;
                _wait = Mathf.Lerp(MinGapSeconds, MaxGapSeconds, Next());
                return;
            }
        }

        /// <summary>
        /// True while no truck is on its way across the car lane: none is driving in with its trailer still outside the gate,
        /// and none is driving out that has not reached its own lane yet.
        /// </summary>
        public static bool RoadIsClear(FacilityTruckYard yard)
        {
            if (yard == null)
                return true;
            var routes = yard.Routes;
            for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
            {
                var state = yard.TruckState(t);
                var arriving = state == FacilityYardTruckState.ToQueue || (state == FacilityYardTruckState.ToDock && yard.TruckFromSlot(t) < 0);
                if (!arriving && state != FacilityYardTruckState.Departing)
                    continue;
                yard.TruckPose(t, out var position, out _);
                var x = routes.ToYard(position).x;
                if (arriving ? x < routes.GateX + FacilityYardRoutes.RearOverhang : x > routes.TruckLaneX + InLane)
                    return false;
            }

            return true;
        }

        /// <summary>A car's ground footprint now.</summary>
        public FacilityYardBox CarBox(int car, FacilityYardRoutes routes)
        {
            return new FacilityYardBox(new Vector2(routes.CarLaneX, CarY(car)), Vector2.down, HalfLength, HalfWidth);
        }

        /// <summary>The next random share, 0..1 (xorshift; no shared random state is touched).</summary>
        float Next()
        {
            _random ^= _random << 13;
            _random ^= _random >> 17;
            _random ^= _random << 5;
            return (_random & 0xFFFFFFu) / (float)0x1000000;
        }
    }

    /// <summary>
    /// Shows <see cref="FacilityPassingCars"/> in the scene: the pooled cars the scene setup made, hidden while they are not
    /// on the road. One position per driving car per frame; no allocation, no physics, no lights, no sound. The Low effects
    /// quality (old devices) has no cars: a car already on the road finishes its way.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityRoadTraffic : MonoBehaviour
    {
        const uint Seed = 20261224u;

        [SerializeField] FacilityTruckLoopDriver driver;

        [Tooltip("The pooled cars, front towards local −Z, standing on the ground; inactive until they drive.")]
        [SerializeField] Transform[] cars = System.Array.Empty<Transform>();

        FacilityPassingCars _traffic;
        FacilityEffectsSettings _quality;

        public int CarCount => cars == null ? 0 : cars.Length;

        internal FacilityPassingCars Traffic => _traffic;

        /// <summary>Wires the traffic in the scene setup and tests.</summary>
        internal void Configure(FacilityTruckLoopDriver truckLoop, Transform[] pool)
        {
            driver = truckLoop;
            cars = pool;
            _traffic = null;
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Advances the cars by <paramref name="deltaSeconds"/> and places them. Does not allocate after the first call.</summary>
        internal void Tick(float deltaSeconds)
        {
            if (driver == null || CarCount == 0)
                return;

            if (_traffic == null)
                _traffic = new FacilityPassingCars(cars.Length, Seed);
            // The quality and the trucks are looked at only when a car is due.
            var mayStart = _traffic.IsDue
                && UiFeel.Read(ref _quality) != FacilityEffectsQuality.Low
                && FacilityPassingCars.RoadIsClear(driver.Yard);
            _traffic.Step(deltaSeconds, mayStart);

            var routes = driver.Routes;
            for (var i = 0; i < cars.Length; i++)
            {
                var car = cars[i];
                if (car == null)
                    continue;
                var driving = _traffic.IsDriving(i);
                if (driving)
                    car.position = routes.ToWorld(new Vector2(routes.CarLaneX, _traffic.CarY(i)));
                if (car.gameObject.activeSelf != driving)
                    car.gameObject.SetActive(driving);
            }
        }
    }
}
