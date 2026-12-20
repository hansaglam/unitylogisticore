namespace LogistiCore.Map
{
    /// <summary>
    /// The Shop page's demo offers, shown only while there is no backend session (the fleet store says Unconfigured)
    /// and always beside the demo marks. They never enter <see cref="MapShopStore"/>. They are in line with the demo
    /// top bar (15.000 LGC): the truck with its driver is short of LGC, the driver can be bought. Trailers are not sold
    /// in v2.0 (18 Dec), so there is no trailer row. Prices are the demo's own, not the catalogue's.
    /// </summary>
    public static class MapShopDemo
    {
        public const string TruckWithDriver = "demo_offer_truck_driver";
        public const string Driver = "demo_offer_driver";

        static readonly MapShopOffer[] Offers =
        {
            new MapShopOffer(TruckWithDriver, MapShopOffer.KindTruckWithDriver, "5000000", "LGC", 2, 3, false, MapShopOffer.CodeFunds),
            new MapShopOffer(Driver, MapShopOffer.KindDriver, "500000", "LGC", 2, 3, true, "")
        };

        public static MapShopSnapshot Shop()
        {
            return MapShopSnapshot.Fixture(MapShopStatus.Ready, Offers);
        }
    }
}
