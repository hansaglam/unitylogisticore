using System;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using HudDockState = LogistiCore.UI.FacilityHudDockState;
using HudShipment = LogistiCore.UI.FacilityHudShipment;
using HudSource = LogistiCore.UI.IFacilityHudSource;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Lets the facility HUD read the real truck loop: maps <see cref="FacilityTruckLoopDriver"/> onto
    /// the HUD's source interface. Read only; it never steps the loop or moves the truck.
    /// <list type="bullet">
    /// <item>The truck is reported only while it is visible, so the HUD never labels a parked, hidden truck.</item>
    /// <item>Shipments are mapped once per shipment instance and cached, so per-frame reads do not allocate.</item>
    /// <item>Cargo ids become Ops localization keys; destinations become Map city keys when the city exists
    /// there, and stay plain place names (the HUD's fallback label) otherwise.</item>
    /// </list>
    /// When the driver is destroyed the adapter reports a free ramp with no shipment.
    /// </summary>
    public sealed class FacilityHudAdapter : HudSource
    {
        readonly FacilityTruckLoopDriver _driver;
        FacilityShipment _mappedFrom;
        HudShipment _mapped;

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
        /// The active shipment's demo flag. Between trucks it says whether the loop still runs on the
        /// local demo contract, so the HUD's demo mark does not blink off while the ramp is free.
        /// </summary>
        public bool IsDemo
        {
            get
            {
                if (_driver == null)
                    return false;

                var shipment = _driver.ActiveShipment;
                return shipment != null ? shipment.IsDemo : _driver.Loop.ShipmentSource is FakeFacilityContract;
            }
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
                CityKey(shipment.DestinationLabel),
                shipment.DestinationLabel,
                shipment.CargoUnits);
        }

        /// <summary>The Ops table key for a simulation cargo id, or empty when there is none.</summary>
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
                    return string.Empty;
            }
        }

        /// <summary>The Map table key for a destination place name when that city is on the map, else empty.</summary>
        public static string CityKey(string destinationLabel)
        {
            if (string.IsNullOrEmpty(destinationLabel))
                return string.Empty;

            var key = MapContent.CityKey(destinationLabel.Trim().ToLowerInvariant());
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
