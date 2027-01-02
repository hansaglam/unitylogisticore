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

        /// <summary>FB12: <see cref="Amount"/> is the backend's kg quantity; the HUD shows a weight ("14.5 t").</summary>
        public readonly bool AmountInKilograms;

        public FacilityHudShipment(
            string contractId,
            string cargoKey,
            string cargoLabel,
            string destinationKey,
            string destinationLabel,
            int amount,
            bool coldChain = false)
            : this(contractId, cargoKey, cargoLabel, destinationKey, destinationLabel, amount, coldChain, false)
        {
        }

        public FacilityHudShipment(
            string contractId,
            string cargoKey,
            string cargoLabel,
            string destinationKey,
            string destinationLabel,
            int amount,
            bool coldChain,
            bool amountInKilograms)
        {
            ContractId = contractId ?? string.Empty;
            CargoKey = cargoKey ?? string.Empty;
            CargoLabel = cargoLabel ?? string.Empty;
            DestinationKey = destinationKey ?? string.Empty;
            DestinationLabel = destinationLabel ?? string.Empty;
            Amount = amount < 0 ? 0 : amount;
            ColdChain = coldChain;
            AmountInKilograms = amountInKilograms;
        }

        public bool IsEmpty => string.IsNullOrEmpty(ContractId);
    }

    /// <summary>
    /// One loading ramp as the HUD's per-ramp gauge shows it. <see cref="Number"/> is the ramp's
    /// 1-based number ("Ramp 1"). <see cref="DoorWorldPosition"/> is the world point the gauge hangs
    /// above: the top centre of the ramp door. <see cref="HasTruck"/> is true while a truck stands at
    /// (or is backing into) this ramp; <see cref="Docking"/> is true while it is still backing in, before
    /// loading starts. <see cref="LoadProgress"/> is the docked truck's loading progress, 0..1.
    /// Display data only: no money, XP or reward.
    /// </summary>
    public struct FacilityHudRamp
    {
        public int Number;
        public Vector3 DoorWorldPosition;
        public bool HasTruck;
        public float LoadProgress;
        public bool Docking;

        /// <summary>The player's own truck waits there for work.</summary>
        public bool Waiting;

        public FacilityHudRamp(int number, Vector3 doorWorldPosition, bool hasTruck, float loadProgress, bool docking, bool waiting = false)
        {
            Waiting = waiting;
            Number = number;
            DoorWorldPosition = doorWorldPosition;
            HasTruck = hasTruck;
            LoadProgress = loadProgress;
            Docking = docking;
        }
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

        /// <summary>
        /// The truck at or near the ramp; null when there is none. The HUD no longer draws a label over
        /// the truck (the per-ramp gauges replace it); it stays for sources that still report it.
        /// </summary>
        Transform Truck { get; }

        /// <summary>True when the data is local demo data rather than the simulation's.</summary>
        bool IsDemo { get; }

        bool TryGetShipment(out FacilityHudShipment shipment);

        /// <summary>
        /// How many loading ramps the facility has (2..5 in v3). The HUD draws one gauge above each
        /// ramp door. The default (no ramps) keeps a source that predates the gauges compiling.
        /// </summary>
        int RampCount => 0;

        /// <summary>Ramp <paramref name="index"/> (0-based, below <see cref="RampCount"/>); false when there is none.</summary>
        bool TryGetRamp(int index, out FacilityHudRamp ramp)
        {
            ramp = default;
            return false;
        }

        /// <summary>
        /// The load of the truck at ramp <paramref name="index"/>, and whether that load is demo data rather than one of the
        /// player's contracts; false when no truck is there. The default keeps a source without it compiling.
        /// </summary>
        bool TryGetRampShipment(int index, out FacilityHudShipment shipment, out bool demo)
        {
            shipment = default;
            demo = false;
            return false;
        }

        /// <summary>A truck is being loaded at ramp <paramref name="index"/>, so its forklift can be hurried.</summary>
        bool CanHurry(int index) => false;

        /// <summary>The player's tap: that forklift works faster for a few seconds. The yard's own show: sends and earns nothing.</summary>
        bool Hurry(int index) => false;
    }
}
