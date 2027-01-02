using System;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using HudDockState = LogistiCore.UI.FacilityHudDockState;
using HudRamp = LogistiCore.UI.FacilityHudRamp;
using HudShipment = LogistiCore.UI.FacilityHudShipment;
using HudSource = LogistiCore.UI.IFacilityHudSource;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Lets the facility HUD read the real truck yard (its focus truck): maps <see cref="FacilityTruckLoopDriver"/> onto
    /// the HUD's source interface. It never steps the loop or moves the truck; the one thing it passes on is the player's tap
    /// that hurries a ramp's forklift (<see cref="Hurry"/>).
    /// <list type="bullet">
    /// <item>The truck is reported only while it is visible, so the HUD never labels a parked, hidden truck.</item>
    /// <item>Shipments are mapped once per shipment instance and cached, so per-frame reads do not allocate.</item>
    /// <item>Cargo ids become Ops localization keys; the shipment's destination city id becomes its Map
    /// city key when that city is on the map. The destination label always goes along as the HUD's fallback.</item>
    /// </list>
    /// When the driver is destroyed the adapter reports a free ramp with no shipment.
    /// </summary>
    public sealed class FacilityHudAdapter : HudSource
    {
        readonly FacilityTruckLoopDriver _driver;
        FacilityShipment _mappedFrom;
        HudShipment _mapped;
        readonly FacilityShipment[] _rampMappedFrom = new FacilityShipment[FacilityTruckYard.MaxRamps];
        readonly HudShipment[] _rampMapped = new HudShipment[FacilityTruckYard.MaxRamps];

        public FacilityHudAdapter(FacilityTruckLoopDriver driver)
        {
            if (driver == null)
                throw new ArgumentNullException(nameof(driver));

            _driver = driver;
        }

        public FacilityTruckLoopDriver Driver => _driver;

        public HudDockState DockState => _driver != null ? ToHud(_driver.DockState) : HudDockState.Free;

        public float LoadProgress => _driver != null ? Mathf.Clamp01(_driver.LoadProgress) : 0f;

        public Transform Truck => _driver != null && _driver.IsTruckVisible ? _driver.TruckTransform : null;

        /// <summary>
        /// The active shipment's demo flag. Between trucks it says whether the next truck would come from the
        /// local demo contract, so the HUD's demo mark does not blink off while the ramp is free.
        /// </summary>
        public bool IsDemo
        {
            get
            {
                if (_driver == null)
                    return false;

                var shipment = _driver.ActiveShipment;
                return shipment != null ? shipment.IsDemo : SourceIsDemo(_driver.Yard.ShipmentSource);
            }
        }

        static bool SourceIsDemo(IFacilityShipmentSource source)
        {
            if (source is FakeFacilityContract)
                return true;
            if (source is FacilityContractShipmentSource contracts)
                return contracts.UsesFallback && !contracts.HasBackendShipment() && contracts.Fallback is FakeFacilityContract;
            return false;
        }

        /// <summary>Ramps with a gauge above their door: the yard's active ramps; 0 once the driver is gone.</summary>
        public int RampCount => _driver != null ? _driver.RampCount : 0;

        /// <summary>
        /// Ramp <paramref name="index"/> (0-based) for its gauge above the door: number, door position, truck, load and
        /// docking flag, from the truck yard (<see cref="FacilityTruckLoopDriver.TryGetRamp"/>). Does not allocate.
        /// </summary>
        public bool TryGetRamp(int index, out HudRamp ramp)
        {
            if (!TryGetRampInfo(index, out var info))
            {
                ramp = default;
                return false;
            }

            ramp = new HudRamp(info.Number, info.DoorWorldPosition, info.HasTruck, info.LoadProgress, info.Docking, info.Waiting);
            return true;
        }

        /// <summary>The yard's own view of ramp <paramref name="index"/>; <see cref="TryGetRamp"/> maps it for the HUD.</summary>
        public bool TryGetRampInfo(int index, out FacilityRampInfo ramp)
        {
            if (_driver == null)
            {
                ramp = default;
                return false;
            }

            return _driver.TryGetRamp(index, out ramp);
        }

        public bool CanHurry(int index) => _driver != null && _driver.Yard.CanHurry(index);

        public bool Hurry(int index) => _driver != null && _driver.Yard.Hurry(index);

        /// <summary>The load of the truck at ramp <paramref name="index"/>, mapped once per shipment like the active one.</summary>
        public bool TryGetRampShipment(int index, out HudShipment shipment, out bool demo)
        {
            var load = _driver != null && index >= 0 && index < _rampMapped.Length ? _driver.Yard.RampShipment(index) : null;
            demo = load != null && load.IsDemo;
            if (load == null)
            {
                shipment = default;
                return false;
            }

            if (!ReferenceEquals(load, _rampMappedFrom[index]))
            {
                _rampMapped[index] = ToHud(load);
                _rampMappedFrom[index] = load;
            }

            shipment = _rampMapped[index];
            return true;
        }

        public bool TryGetShipment(out HudShipment shipment)
        {
            var active = _driver != null ? _driver.ActiveShipment : null;
            if (active == null)
            {
                shipment = default;
                return false;
            }

            if (!ReferenceEquals(active, _mappedFrom))
            {
                _mapped = ToHud(active);
                _mappedFrom = active;
            }

            shipment = _mapped;
            return true;
        }

        public static HudDockState ToHud(FacilityDockState state)
        {
            switch (state)
            {
                case FacilityDockState.Arriving:
                    return HudDockState.Arriving;
                case FacilityDockState.Docked:
                    return HudDockState.Docked;
                case FacilityDockState.Departing:
                    return HudDockState.Departing;
                default:
                    return HudDockState.Free;
            }
        }

        public static HudShipment ToHud(FacilityShipment shipment)
        {
            if (shipment == null)
                return default;

            // An unknown cargo id is not player text: the HUD then shows its "unknown cargo" line.
            return new HudShipment(
                shipment.ContractId,
                OpsCargoKey(shipment.CargoKey),
                string.Empty,
                CityKey(shipment.DestinationCityId),
                shipment.DestinationLabel,
                shipment.CargoUnits,
                shipment.ColdChain,
                shipment.AmountInKilograms);
        }

        /// <summary>
        /// The Ops table key for a cargo id: a demo cargo id or a backend cargo id (through
        /// <see cref="OpsContent.CargoKey"/>), or empty when there is none.
        /// </summary>
        public static string OpsCargoKey(string cargoKey)
        {
            switch (cargoKey)
            {
                case FakeFacilityContract.CargoGeneral:
                    return OpsContent.JobsCargoGeneralFreight;
                case FakeFacilityContract.CargoElectronics:
                    return OpsContent.FacilityCargoElectronics;
                case FakeFacilityContract.CargoFood:
                    return OpsContent.FacilityCargoFood;
                case FakeFacilityContract.CargoMachinery:
                    return OpsContent.FacilityCargoMachinery;
                default:
                    return string.IsNullOrEmpty(cargoKey) ? string.Empty : OpsContent.CargoKey(cargoKey) ?? string.Empty;
            }
        }

        /// <summary>The Map table key for a city id (exact, for example "izmir") when that city is on the map, else empty.</summary>
        public static string CityKey(string cityId)
        {
            if (string.IsNullOrEmpty(cityId))
                return string.Empty;

            var key = MapContent.CityKey(cityId);
            var keys = MapContent.Keys;
            for (var i = 0; i < keys.Length; i++)
            {
                if (string.Equals(keys[i], key, StringComparison.Ordinal))
                    return key;
            }

            return string.Empty;
        }
    }
}
