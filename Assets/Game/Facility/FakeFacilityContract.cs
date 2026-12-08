using System;

namespace LogistiCore.Facility
{
    /// <summary>
    /// DEMO ONLY. A local, fake stand-in for a backend contract so the truck loop can run before the
    /// facility is wired to the backend. It cycles through a fixed list of shipments, each marked
    /// <see cref="FacilityShipment.IsDemo"/> with a <see cref="ContractIdPrefix"/> id. It holds no
    /// money, XP or rewards and decides nothing about the economy. Replace it with a backend-fed
    /// <see cref="IFacilityShipmentSource"/> through <see cref="FacilityTruckYard.SetShipmentSource"/>.
    /// </summary>
    public sealed class FakeFacilityContract : IFacilityShipmentSource
    {
        public const string ContractIdPrefix = "DEMO-";

        /// <summary>Demo cargo identifiers. The HUD adapter maps them to Ops localization keys.</summary>
        public const string CargoGeneral = "cargo.general";
        public const string CargoElectronics = "cargo.electronics";
        public const string CargoFood = "cargo.food";
        public const string CargoMachinery = "cargo.machinery";

        /// <summary>
        /// Demo destination city ids. Phase one is road only and domestic, so every demo truck goes to a
        /// Turkish city on the map; the HUD adapter turns the id into the map's localized city name.
        /// </summary>
        public const string CityAnkara = "ankara";
        public const string CityIzmir = "izmir";
        public const string CityBursa = "bursa";
        public const string CityAntalya = "antalya";

        readonly FacilityShipment[] _shipments;
        int _next;

        public FakeFacilityContract()
            : this(CreateDemoShipments())
        {
        }

        internal FakeFacilityContract(FacilityShipment[] shipments)
        {
            if (shipments == null || shipments.Length == 0)
                throw new ArgumentException("The demo contract needs at least one shipment.", nameof(shipments));

            _shipments = new FacilityShipment[shipments.Length];
            for (var i = 0; i < shipments.Length; i++)
                _shipments[i] = shipments[i] ?? throw new ArgumentException("A demo shipment is null.", nameof(shipments));
        }

        public int Count => _shipments.Length;

        public FacilityShipment Next()
        {
            var shipment = _shipments[_next];
            _next = (_next + 1) % _shipments.Length;
            return shipment;
        }

        static FacilityShipment[] CreateDemoShipments()
        {
            // Cargo keys and city ids are identifiers for the HUD adapter; the labels are only fallbacks.
            return new[]
            {
                new FacilityShipment(ContractIdPrefix + "0001", CargoGeneral, "Ankara", CityAnkara, 24, isDemo: true),
                new FacilityShipment(ContractIdPrefix + "0002", CargoElectronics, "İzmir", CityIzmir, 18, isDemo: true),
                new FacilityShipment(ContractIdPrefix + "0003", CargoFood, "Bursa", CityBursa, 30, isDemo: true, coldChain: true),
                new FacilityShipment(ContractIdPrefix + "0004", CargoMachinery, "Antalya", CityAntalya, 12, isDemo: true)
            };
        }
    }
}
