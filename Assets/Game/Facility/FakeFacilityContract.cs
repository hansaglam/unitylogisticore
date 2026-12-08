using System;

namespace LogistiCore.Facility
{
    /// <summary>
    /// DEMO ONLY. A local, fake stand-in for a backend contract so the truck loop can run before the
    /// facility is wired to the backend. It cycles through a fixed list of shipments, each marked
    /// <see cref="FacilityShipment.IsDemo"/> with a <see cref="ContractIdPrefix"/> id. It holds no
    /// money, XP or rewards and decides nothing about the economy. Replace it with a backend-fed
    /// <see cref="IFacilityShipmentSource"/> through <see cref="FacilityTruckLoop.SetShipmentSource"/>.
    /// </summary>
    public sealed class FakeFacilityContract : IFacilityShipmentSource
    {
        public const string ContractIdPrefix = "DEMO-";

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
            // Cargo keys are identifiers for the HUD adapter, destinations are place names as data.
            return new[]
            {
                new FacilityShipment(ContractIdPrefix + "0001", "cargo.general", "Hamburg", 24, isDemo: true),
                new FacilityShipment(ContractIdPrefix + "0002", "cargo.electronics", "Rotterdam", 18, isDemo: true),
                new FacilityShipment(ContractIdPrefix + "0003", "cargo.food", "Lyon", 30, isDemo: true),
                new FacilityShipment(ContractIdPrefix + "0004", "cargo.machinery", "Milan", 12, isDemo: true)
            };
        }
    }
}
