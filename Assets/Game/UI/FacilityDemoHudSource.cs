using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Local demo data for the facility HUD while the simulation is developed separately. It loops
    /// Free → Arriving → Docked (loading 0..1) → Departing → Free on its own clock, advanced by
    /// <see cref="Advance"/>. It also reports <see cref="DemoRampCount"/> ramps for the per-ramp gauges:
    /// ramp 1 follows that loop, ramp 2 runs half a cycle behind. The doors stand at
    /// <see cref="DefaultDoor1"/> and <see cref="DefaultDoor2"/> unless <see cref="SetDoor"/> moves them.
    /// It never moves the truck and carries no money, XP or reward.
    /// </summary>
    public sealed class FacilityDemoHudSource : IFacilityHudSource
    {
        public const float FreeSeconds = 3f;
        public const float ArrivingSeconds = 3f;
        public const float LoadingSeconds = 10f;
        public const float DepartingSeconds = 3f;
        public const float CycleSeconds = FreeSeconds + ArrivingSeconds + LoadingSeconds + DepartingSeconds;

        public const string DemoContractId = "DEMO-0001";
        public const string DemoDestinationCity = "izmir";
        public const int DemoAmount = 24;

        public const int DemoRampCount = 2;
        public static readonly Vector3 DefaultDoor1 = new Vector3(-4f, 4.5f, 0f);
        public static readonly Vector3 DefaultDoor2 = new Vector3(4f, 4.5f, 0f);

        readonly Vector3[] _doors = { DefaultDoor1, DefaultDoor2 };
        float _clock;

        public FacilityDemoHudSource(Transform truck)
        {
            Truck = truck;
        }

        public Transform Truck { get; set; }
        public bool IsDemo => true;

        /// <summary>Marks the demo shipment as cold cargo (off by default; the real flag comes from the backend).</summary>
        public bool ColdChain { get; set; }
        public float Clock => _clock;

        public FacilityHudDockState DockState => StateAt(_clock);
        public float LoadProgress => ProgressAt(_clock);

        /// <summary>Moves the demo clock forward; it wraps every <see cref="CycleSeconds"/>.</summary>
        public void Advance(float seconds)
        {
            if (!(seconds > 0f) || float.IsInfinity(seconds))
                return;

            _clock = Mathf.Repeat(_clock + seconds, CycleSeconds);
        }

        public void SetClock(float seconds)
        {
            _clock = float.IsNaN(seconds) || float.IsInfinity(seconds) ? 0f : Mathf.Repeat(seconds, CycleSeconds);
        }

        public int RampCount => DemoRampCount;

        public bool TryGetRamp(int index, out FacilityHudRamp ramp)
        {
            if (index < 0 || index >= DemoRampCount)
            {
                ramp = default;
                return false;
            }

            var clock = _clock + index * CycleSeconds * 0.5f;
            var state = StateAt(clock);
            ramp = new FacilityHudRamp(
                index + 1,
                _doors[index],
                state == FacilityHudDockState.Arriving || state == FacilityHudDockState.Docked,
                state == FacilityHudDockState.Docked ? ProgressAt(clock) : 0f,
                state == FacilityHudDockState.Arriving);
            return true;
        }

        /// <summary>Moves demo ramp <paramref name="index"/>'s door (world position of its top centre).</summary>
        public void SetDoor(int index, Vector3 worldPosition)
        {
            if (index >= 0 && index < _doors.Length)
                _doors[index] = worldPosition;
        }

        public bool TryGetShipment(out FacilityHudShipment shipment)
        {
            if (DockState == FacilityHudDockState.Free)
            {
                shipment = default;
                return false;
            }

            shipment = new FacilityHudShipment(
                DemoContractId,
                OpsContent.JobsCargoGeneralFreight,
                string.Empty,
                MapContent.CityKey(DemoDestinationCity),
                string.Empty,
                DemoAmount,
                ColdChain);
            return true;
        }

        public static FacilityHudDockState StateAt(float clock)
        {
            var t = Mathf.Repeat(clock, CycleSeconds);
            if (t < FreeSeconds)
                return FacilityHudDockState.Free;
            t -= FreeSeconds;
            if (t < ArrivingSeconds)
                return FacilityHudDockState.Arriving;
            t -= ArrivingSeconds;
            if (t < LoadingSeconds)
                return FacilityHudDockState.Docked;
            return FacilityHudDockState.Departing;
        }

        public static float ProgressAt(float clock)
        {
            var t = Mathf.Repeat(clock, CycleSeconds);
            var start = FreeSeconds + ArrivingSeconds;
            if (t < start)
                return 0f;
            if (t >= start + LoadingSeconds)
                return 1f;
            return Mathf.Clamp01((t - start) / LoadingSeconds);
        }
    }
}
