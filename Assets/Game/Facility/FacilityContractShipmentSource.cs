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
    /// them), starting after the last one handed out and wrapping.</item>
    /// <item>Once a contract's truck has left (<see cref="MarkServed"/>) it does not dock again for the same signed-in
    /// player (<see cref="FacilityServedSet"/>, emptied on sign-out or a different player).</item>
    /// <item>While a refresh is loading, the last ready contract list is used, so trucks do not switch to demo
    /// trucks for the length of a read.</item>
    /// <item>Signed in, only the player's own contracts come: with none waiting there is no truck, never a made-up one
    /// (24 December).</item>
    /// <item>Fallback, only while signed out (<see cref="UsesFallback"/>): with no trusted backend data or no waiting
    /// contract, the next shipment comes from the fallback source, by default the local <see cref="FakeFacilityContract"/>
    /// demo (its shipments carry IsDemo, so the HUD shows the Demo mark).</item>
    /// </list>
    /// A shipment object is made once per contract and reused, so asking again for known contracts does not allocate.
    /// </summary>
    public sealed class FacilityContractShipmentSource : IFacilityShipmentSource
    {
        const int MaxCachedShipments = 64;

        static readonly Func<MapJobsSnapshot> ReadStore = () => MapJobsStore.Current;
        static readonly Func<string> ReadUid = () => MapJobsContractsRead.Uid;
        static readonly Func<string> NoUid = () => string.Empty;

        readonly Func<MapJobsSnapshot> _read;
        readonly Func<string> _uid;
        readonly FacilityServedSet _served;
        readonly IFacilityShipmentSource _fallback;
        MapJobsSnapshot _lastReady;
        bool _hasLastReady;
        readonly Dictionary<string, FacilityShipment> _shipments = new Dictionary<string, FacilityShipment>(StringComparer.Ordinal);
        string _lastContractId = string.Empty;

        /// <summary>
        /// Reads <see cref="MapJobsStore"/> for the player signed in to <see cref="MapJobsContractsRead"/>, remembers
        /// served contracts in <see cref="FacilityServedSet.Session"/>, and falls back to a new <see cref="FakeFacilityContract"/>.
        /// </summary>
        public FacilityContractShipmentSource()
            : this(ReadStore, new FakeFacilityContract(), ReadUid, FacilityServedSet.Session)
        {
        }

        /// <summary>A source with its own served set and no signed-in user id (for tests and composition).</summary>
        public FacilityContractShipmentSource(Func<MapJobsSnapshot> read, IFacilityShipmentSource fallback)
            : this(read, fallback, NoUid, new FacilityServedSet())
        {
        }

        /// <param name="read">Returns the current Jobs read model; called once per arriving truck.</param>
        /// <param name="fallback">Used while there is no waiting backend contract.</param>
        /// <param name="uid">Returns the signed-in user id, or empty when signed out.</param>
        /// <param name="served">Contracts whose truck already left.</param>
        public FacilityContractShipmentSource(
            Func<MapJobsSnapshot> read,
            IFacilityShipmentSource fallback,
            Func<string> uid,
            FacilityServedSet served)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
            _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
            _uid = uid ?? throw new ArgumentNullException(nameof(uid));
            _served = served ?? throw new ArgumentNullException(nameof(served));
        }

        public IFacilityShipmentSource Fallback => _fallback;

        /// <summary>True while nobody is signed in: the fallback may then stand in for the player's contracts.</summary>
        public bool UsesFallback => string.IsNullOrEmpty(_uid());

        public FacilityServedSet Served => _served;

        /// <summary>
        /// Remembers that <paramref name="shipment"/>'s truck has loaded and left, so its contract does not dock
        /// again. Demo shipments are ignored. Call it from <see cref="FacilityTruckYard.TruckDeparted"/>.
        /// </summary>
        public void MarkServed(FacilityShipment shipment)
        {
            if (shipment == null || shipment.IsDemo)
                return;

            SyncUser();
            _served.Add(shipment.ContractId);
        }

        /// <summary>Contract id of the last backend shipment handed out, or empty.</summary>
        public string LastContractId => _lastContractId;

        public FacilityShipment Next()
        {
            var snapshot = Current();
            if (TryNextBackend(snapshot, out var shipment))
                return shipment;

            return UsesFallback ? _fallback.Next() : null;
        }

        /// <summary>
        /// The next waiting backend contract's shipment, in the same turn order as <see cref="Next"/> but without the demo
        /// fallback; false when the read model holds none (signed out, loading with no earlier list, error, none waiting).
        /// </summary>
        public bool TryNextBackendShipment(out FacilityShipment shipment)
        {
            return TryNextBackend(Current(), out shipment);
        }

        /// <summary>True when the read model now holds at least one contract that a truck would load.</summary>
        public bool HasBackendShipment()
        {
            var snapshot = Current();
            return IsTrusted(snapshot) && AnyWaiting(snapshot.Items);
        }

        bool AnyWaiting(MapJobsItem[] items)
        {
            for (var i = 0; i < items.Length; i++)
            {
                if (IsWaiting(items[i], out _))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// True when a signed-in player's contract list is known and holds nothing a truck would load. Signed out, while the
        /// first list still loads and after a failed read it is false. Does not allocate.
        /// </summary>
        public bool NothingWaiting
        {
            get
            {
                if (UsesFallback)
                    return false;
                var snapshot = Current();
                return IsTrusted(snapshot) && !AnyWaiting(snapshot.Items);
            }
        }

        /// <summary>
        /// The contract list to use now: the read model, or while a refresh is loading the last ready list of the
        /// same player. A change of player (or sign-out) forgets that list and the served contracts.
        /// </summary>
        MapJobsSnapshot Current()
        {
            SyncUser();
            var snapshot = _read();
            if (IsTrusted(snapshot))
            {
                _lastReady = snapshot;
                _hasLastReady = true;
                return snapshot;
            }

            if (_hasLastReady && !snapshot.Synthetic && snapshot.Status == MapJobsStatus.Loading)
                return _lastReady;

            _hasLastReady = false;
            _lastReady = default;
            return snapshot;
        }

        void SyncUser()
        {
            if (!_served.Sync(_uid()))
                return;

            _hasLastReady = false;
            _lastReady = default;
            _lastContractId = string.Empty;
        }

        bool IsWaiting(MapJobsItem item, out int units)
        {
            return Qualifies(item, out units) && !_served.Contains(item.ContractId);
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
                if (!IsWaiting(item, out var units))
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
                && cached.CargoUnits == units
                && cached.ColdChain == item.ColdChain
                && cached.AmountInKilograms == MapCargoCopy.IsKilograms(item.Unit))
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
                isDemo: false,
                coldChain: item.ColdChain,
                amountInKilograms: MapCargoCopy.IsKilograms(item.Unit));
            _shipments[item.ContractId] = shipment;
            return shipment;
        }
    }
}
