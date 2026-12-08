using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// State of the facility loading ramp as the HUD shows it. <see cref="Docked"/> means the truck
    /// stands at the ramp and is being loaded.
    /// </summary>
    public enum FacilityHudDockState
    {
        Free = 0,
        Arriving = 1,
        Docked = 2,
        Departing = 3
    }

    /// <summary>
    /// The shipment the ramp is working on, as display data only. It carries no money, XP or reward:
    /// those come from the backend later. The cargo is a localization key (Ops table) with a plain
    /// label as fallback; the destination is a localization key (Map table, e.g. a city key) with a
    /// plain label as fallback. The amount is whole cargo units. <see cref="ColdChain"/> is the
    /// contract's cold cargo flag (soğuk yük) as the backend sent it; the HUD shows a mark for it.
    /// </summary>
    public readonly struct FacilityHudShipment
    {
        public readonly string ContractId;
        public readonly string CargoKey;
        public readonly string CargoLabel;
        public readonly string DestinationKey;
        public readonly string DestinationLabel;
        public readonly int Amount;
        public readonly bool ColdChain;

        public FacilityHudShipment(
            string contractId,
            string cargoKey,
            string cargoLabel,
            string destinationKey,
            string destinationLabel,
            int amount,
            bool coldChain = false)
        {
            ContractId = contractId ?? string.Empty;
            CargoKey = cargoKey ?? string.Empty;
            CargoLabel = cargoLabel ?? string.Empty;
            DestinationKey = destinationKey ?? string.Empty;
            DestinationLabel = destinationLabel ?? string.Empty;
            Amount = amount < 0 ? 0 : amount;
            ColdChain = coldChain;
        }

        public bool IsEmpty => string.IsNullOrEmpty(ContractId);
    }

    /// <summary>
    /// What the facility HUD reads every frame. The facility simulation provides it through a small
    /// adapter at merge time; until then <see cref="FacilityDemoHudSource"/> stands in. The HUD only
    /// reads: it never changes the source or the truck.
    /// </summary>
    public interface IFacilityHudSource
    {
        FacilityHudDockState DockState { get; }

        /// <summary>Loading progress of the truck at the ramp, 0..1.</summary>
        float LoadProgress { get; }

        /// <summary>The truck at or near the ramp; null when there is none.</summary>
        Transform Truck { get; }

        /// <summary>True when the data is local demo data rather than the simulation's.</summary>
        bool IsDemo { get; }

        bool TryGetShipment(out FacilityHudShipment shipment);
    }
}
