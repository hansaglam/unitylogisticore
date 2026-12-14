using System;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The shipment a truck at the ramp is loaded with. Part of the shared shape the facility HUD reads.
    /// Presentation data only: it carries no money, XP or rewards; those come from the backend.
    /// Immutable, so a source can hand out the same instance again without allocating.
    /// </summary>
    public sealed class FacilityShipment
    {
        public FacilityShipment(string contractId, string cargoKey, string destinationLabel, int cargoUnits, bool isDemo)
            : this(contractId, cargoKey, destinationLabel, null, cargoUnits, isDemo)
        {
        }

        /// <param name="destinationCityId">The map's id for the destination city (for example "izmir"), or null when it is not a map city.</param>
        public FacilityShipment(
            string contractId,
            string cargoKey,
            string destinationLabel,
            string destinationCityId,
            int cargoUnits,
            bool isDemo)
            : this(contractId, cargoKey, destinationLabel, destinationCityId, cargoUnits, isDemo, false)
        {
        }

        /// <param name="coldChain">The contract's cold cargo flag (soğuk yük) as the backend sent it; demo shipments set it themselves.</param>
        public FacilityShipment(
            string contractId,
            string cargoKey,
            string destinationLabel,
            string destinationCityId,
            int cargoUnits,
            bool isDemo,
            bool coldChain)
            : this(contractId, cargoKey, destinationLabel, destinationCityId, cargoUnits, isDemo, coldChain, false)
        {
        }

        /// <param name="amountInKilograms">True when <paramref name="cargoUnits"/> is the backend's kg quantity (FB12); the HUD then shows a weight.</param>
        public FacilityShipment(
            string contractId,
            string cargoKey,
            string destinationLabel,
            string destinationCityId,
            int cargoUnits,
            bool isDemo,
            bool coldChain,
            bool amountInKilograms)
        {
            if (string.IsNullOrEmpty(contractId))
                throw new ArgumentException("A shipment needs a contract id.", nameof(contractId));
            if (string.IsNullOrEmpty(cargoKey))
                throw new ArgumentException("A shipment needs a cargo key.", nameof(cargoKey));
            if (string.IsNullOrEmpty(destinationLabel))
                throw new ArgumentException("A shipment needs a destination.", nameof(destinationLabel));
            if (cargoUnits <= 0)
                throw new ArgumentOutOfRangeException(nameof(cargoUnits));

            ContractId = contractId;
            CargoKey = cargoKey;
            DestinationLabel = destinationLabel;
            DestinationCityId = destinationCityId ?? string.Empty;
            CargoUnits = cargoUnits;
            IsDemo = isDemo;
            ColdChain = coldChain;
            AmountInKilograms = amountInKilograms;
        }

        public string ContractId { get; }

        /// <summary>Cargo identifier; the HUD adapter turns it into localized text. Never shown as is.</summary>
        public string CargoKey { get; }

        /// <summary>Destination name as data (a place name): the fallback when the city id has no localized name.</summary>
        public string DestinationLabel { get; }

        /// <summary>
        /// The destination's city id on the map (for example "izmir"), or empty. Carried as an id so the HUD
        /// adapter never has to guess it from a display name such as "İzmir".
        /// </summary>
        public string DestinationCityId { get; }

        /// <summary>Cargo amount in whole units (whole kilograms when <see cref="AmountInKilograms"/>).</summary>
        public int CargoUnits { get; }

        /// <summary>FB12: the amount is the backend's kg quantity (shown as a weight), not demo units.</summary>
        public bool AmountInKilograms { get; }

        /// <summary>True for the local demo data of <see cref="FakeFacilityContract"/>, never for a backend contract.</summary>
        public bool IsDemo { get; }

        /// <summary>Cold cargo: the backend contract row's coldChain flag, passed on as is (absent reads as false).</summary>
        public bool ColdChain { get; }
    }

    /// <summary>Supplies the shipment for each truck that comes to the ramp.</summary>
    public interface IFacilityShipmentSource
    {
        /// <summary>
        /// The next truck's shipment, or null when there is none yet; the ramp then stays free and asks again
        /// after the free time. Called from the simulation step: it should not allocate.
        /// </summary>
        FacilityShipment Next();
    }
}
