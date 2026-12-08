using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Map;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Shipments for the facility truck loop from the player's contracts, as the Jobs read model
    /// (<see cref="MapJobsStore"/>, filled from getMyContracts and getMyDeliveries) holds them. Each truck that
    /// docks stands for one accepted contract that has no delivery yet, so it is still waiting to leave.
    /// <list type="bullet">
    /// <item>Read only and presentation only: it sends no command, never starts, completes or claims anything and
    /// computes no money or XP. Contract id, cargo id, destination city id and quantity are backend values, passed on as is.</item>
    /// <item>Domestic road only: a row qualifies only when both its origin and destination are cities on the map
    /// (<see cref="MapCities"/>). Contract rows carry no transport mode (ROAD FILTER CONTRACT HOLD), and phase one
    /// is road only.</item>
    /// <item>Order: contracts take turns in the read model's order (document id ascending, as getMyContracts pages
    /// them), starting after the last one served and wrapping.</item>
    /// <item>Fallback: with no trusted backend data (not configured, loading, error, a synthetic editor fixture) or no
    /// waiting contract, the next shipment comes from the fallback source, by default the local
    /// <see cref="FakeFacilityContract"/> demo (its shipments carry IsDemo, so the HUD shows the Demo mark).</item>
    /// </list>
    /// A shipment object is made once per contract and reused, so asking again for known contracts does not allocate.
    /// </summary>
    public sealed class FacilityContractShipmentSource : IFacilityShipmentSource
    {
        const int MaxCachedShipments = 64;

        static readonly Func<MapJobsSnapshot> ReadStore = () => MapJobsStore.Current;

        readonly Func<MapJobsSnapshot> _read;
        readonly IFacilityShipmentSource _fallback;
        readonly Dictionary<string, FacilityShipment> _shipments = new Dictionary<string, FacilityShipment>(StringComparer.Ordinal);
        string _lastContractId = string.Empty;

        /// <summary>Reads <see cref="MapJobsStore"/> and falls back to a new <see cref="FakeFacilityContract"/>.</summary>
        public FacilityContractShipmentSource()
            : this(ReadStore, new FakeFacilityContract())
        {
        }

        /// <param name="read">Returns the current Jobs read model; called once per arriving truck.</param>
        /// <param name="fallback">Used while there is no waiting backend contract.</param>
        public FacilityContractShipmentSource(Func<MapJobsSnapshot> read, IFacilityShipmentSource fallback)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
            _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
        }

        public IFacilityShipmentSource Fallback => _fallback;

        /// <summary>Contract id of the last backend shipment handed out, or empty.</summary>
        public string LastContractId => _lastContractId;

        public FacilityShipment Next()
        {
            var snapshot = _read();
            if (TryNextBackend(snapshot, out var shipment))
                return shipment;

            return _fallback.Next();
        }

        /// <summary>True when the read model now holds at least one contract that a truck would load.</summary>
        public bool HasBackendShipment()
        {
            var snapshot = _read();
            if (!IsTrusted(snapshot))
                return false;

            var items = snapshot.Items;
            for (var i = 0; i < items.Length; i++)
            {
                if (Qualifies(items[i], out _))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// True for a contract that is accepted, has no delivery yet (so it waits at the facility), goes between two
        /// map cities, names its cargo, and has a whole positive quantity. <paramref name="units"/> is that quantity.
        /// </summary>
        public static bool Qualifies(MapJobsItem item, out int units)
        {
            units = 0;
            if (item.ContractStatus != MapJobContractStatus.Accepted || item.DeliveryStatus != MapJobDeliveryStatus.None)
                return false;
            if (string.IsNullOrEmpty(item.ContractId) || string.IsNullOrEmpty(item.CargoId))
                return false;
            if (!MapCities.TryGet(item.OriginCityId, out _) || !MapCities.TryGet(item.DestinationCityId, out _))
                return false;

            return TryUnits(item.Quantity, out units);
        }

        /// <summary>A backend quantity (a decimal integer string) as whole units; false unless it is a positive integer.</summary>
        public static bool TryUnits(string quantity, out int units)
        {
            units = 0;
            if (string.IsNullOrEmpty(quantity))
                return false;
            if (!long.TryParse(quantity, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value <= 0)
                return false;

            units = value > int.MaxValue ? int.MaxValue : (int)value;
            return true;
        }

        static bool IsTrusted(MapJobsSnapshot snapshot)
        {
            return !snapshot.Synthetic && snapshot.Status == MapJobsStatus.Ready && snapshot.Items != null;
        }

        bool TryNextBackend(MapJobsSnapshot snapshot, out FacilityShipment shipment)
        {
            shipment = null;
            if (!IsTrusted(snapshot))
                return false;

            var items = snapshot.Items;
            var count = items.Length;
            if (count == 0)
                return false;

            var start = 0;
            if (_lastContractId.Length > 0)
            {
                for (var i = 0; i < count; i++)
                {
                    if (string.Equals(items[i].ContractId, _lastContractId, StringComparison.Ordinal))
                    {
                        start = i + 1;
                        break;
                    }
                }
            }

            for (var n = 0; n < count; n++)
            {
                var item = items[(start + n) % count];
                if (!Qualifies(item, out var units))
                    continue;

                shipment = ShipmentFor(item, units);
                _lastContractId = item.ContractId;
                return true;
            }

            return false;
        }

        FacilityShipment ShipmentFor(MapJobsItem item, int units)
        {
            if (_shipments.TryGetValue(item.ContractId, out var cached)
                && string.Equals(cached.CargoKey, item.CargoId, StringComparison.Ordinal)
                && string.Equals(cached.DestinationCityId, item.DestinationCityId, StringComparison.Ordinal)
                && cached.CargoUnits == units)
                return cached;

            if (_shipments.Count >= MaxCachedShipments)
                _shipments.Clear();

            // The label is only the HUD's fallback; the city id resolves to the map's localized name.
            var shipment = new FacilityShipment(
                item.ContractId,
                item.CargoId,
                item.DestinationCityId,
                item.DestinationCityId,
                units,
                isDemo: false);
            _shipments[item.ContractId] = shipment;
            return shipment;
        }
    }
}
