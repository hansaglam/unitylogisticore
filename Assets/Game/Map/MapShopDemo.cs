using System.Collections.Generic;
using System.Globalization;

namespace LogistiCore.Map
{
    /// <summary>
    /// The Shop page's demo, shown only while there is no backend session (the fleet store says Unconfigured) and always
    /// beside the demo marks. It never enters <see cref="MapShopStore"/> and sends no command: it plays the server with
    /// the approved prices, so a purchase can be tried from the offer to the new truck in the fleet.
    /// Trailers are not sold in v2.0 (18 Dec).
    /// </summary>
    public static class MapShopDemo
    {
        public const string TruckWithDriver = "demo_offer_truck_driver_";
        public const string Driver = "demo_offer_driver_";
        const string DriverPrice = "500000";

        static readonly string[] TruckPrices = { "8000000", "12000000", "17000000" };
        static readonly string[] Plates = { "06 LC 05", "06 LC 06", "06 LC 07" };
        static readonly string[] Names = { "Elif S.", "Can B.", "Deniz Y.", "Selin D.", "Emre T." };
        static readonly List<MapFleetAsset> Bought = new List<MapFleetAsset>();
        static int _trucks;
        static int _drivers;

        /// <summary>The demo shop is what the player sees: no session and no test picture.</summary>
        public static bool Showing => !MapShopStore.HasOverride && MapFleetStore.Current.Status == MapFleetStatus.Unconfigured;

        /// <summary>Trucks the demo company bought here.</summary>
        internal static int TrucksBought => _trucks;

        /// <summary>Drivers the demo company got here, with a truck or on their own.</summary>
        internal static int DriversHired => Bought.Count - _trucks;

        /// <summary>LGC the demo company spent here, minor units.</summary>
        public static long Spent { get; private set; }

        /// <summary>What the demo company bought here, for the demo fleets.</summary>
        public static IReadOnlyList<MapFleetAsset> Assets => Bought;

        public static void Reset()
        {
            Bought.Clear();
            _trucks = 0;
            _drivers = 0;
            Spent = 0;
        }

        public static MapShopSnapshot Shop()
        {
            var offers = new List<MapShopOffer>(2);
            if (_trucks < TruckPrices.Length)
                offers.Add(Offer(TruckWithDriver + _trucks, MapShopOffer.KindTruckWithDriver, TruckPrices[_trucks]));
            offers.Add(Offer(Driver + _drivers, MapShopOffer.KindDriver, DriverPrice));
            return MapShopSnapshot.Fixture(MapShopStatus.Ready, offers.ToArray());
        }

        static MapShopOffer Offer(string id, string kind, string price)
        {
            var enough = long.Parse(MapDispatchDemo.BalanceMinor, CultureInfo.InvariantCulture) >= long.Parse(price, CultureInfo.InvariantCulture);
            return new MapShopOffer(id, kind, price, "LGC", 2, 3, enough, enough ? "" : MapShopOffer.CodeFunds);
        }

        internal static bool TryBuy(string offerId, out MapShopReceipt receipt)
        {
            receipt = default;
            var offers = Shop().Offers;
            for (var i = 0; i < offers.Length; i++)
            {
                if (offers[i].OfferId != offerId || !offers[i].Eligible)
                    continue;
                var truckId = "";
                var plate = "";
                if (offers[i].WithDriver)
                {
                    truckId = "demo_shop_truck_" + _trucks;
                    plate = Plates[_trucks++];
                    Bought.Add(Asset(truckId, MapFleetKind.Truck, plate));
                }
                else
                {
                    _drivers++;
                }

                var driverId = "demo_shop_driver_" + Bought.Count;
                var name = Names[Bought.Count % Names.Length];
                Bought.Add(Asset(driverId, MapFleetKind.Driver, name));
                Spent += long.Parse(offers[i].Price, CultureInfo.InvariantCulture);
                receipt = new MapShopReceipt(truckId, driverId, plate, name, MapDispatchDemo.PlateCountry);
                return true;
            }

            return false;
        }

        static MapFleetAsset Asset(string id, MapFleetKind kind, string identity)
        {
            return new MapFleetAsset(id, kind, "", MapFleetAssetStatus.Operational, true, "", "", MapFleetDemo.HomeCity, false, 0d, false, 0d, identity, identity, MapDispatchDemo.PlateCountry);
        }
    }
}
