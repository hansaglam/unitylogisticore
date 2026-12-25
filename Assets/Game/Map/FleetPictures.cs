using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The Fleet screen's pictures, one for each thing a truck, a driver or a trailer can be doing (painted; the
    /// references are drawn by <c>EveningFleet</c>): the truck on the road, at a lit dock, parked, in for service with its cab tipped; the driver's
    /// own view of the road or of the depot; a trailer on its legs. What matters stands on the right, words go on the left.
    /// </summary>
    public static class FleetPictures
    {
        public const int Width = 1200;
        public const int Height = 600;
        public const string Folder = "FleetPictures/";

        public const string Road = "road";
        public const string Dock = "dock";
        public const string Parked = "parked";
        public const string Service = "service";
        public const string Trailer = "trailer";
        public const string SeatRoad = "seat_road";
        public const string SeatYard = "seat_yard";

        /// <summary>The Shop's own two: a new truck with its driver standing before it, and a driver alone.</summary>
        public const string ShopTruck = "shop_truck";
        public const string ShopDriver = "shop_driver";

        public static readonly string[] All = { Road, Dock, Parked, Service, Trailer, SeatRoad, SeatYard, ShopTruck, ShopDriver };

        /// <summary>The picture of what the asset is doing.</summary>
        public static string Of(MapFleetKind kind, MapFleetDuty duty)
        {
            var driving = duty == MapFleetDuty.OnDelivery;
            if (kind == MapFleetKind.Driver)
                return driving ? SeatRoad : SeatYard;
            if (driving)
                return Road;
            if (kind == MapFleetKind.Trailer)
                return Trailer;
            return duty == MapFleetDuty.Active ? Dock : duty == MapFleetDuty.Maintenance ? Service : Parked;
        }

        public static Texture2D Get(string picture)
        {
            return Resources.Load<Texture2D>(Folder + picture);
        }

        /// <summary>
        /// The part a small picture shows, 0–1 from the lower left: the cab and the trailer's front, or the wheel with the
        /// screen beside it. Its shape is <paramref name="shape"/> (width over height).
        /// </summary>
        public static Rect Close(string picture, float shape)
        {
            var middle = Middle(picture, out var high);
            var wide = high * shape * Height / Width;
            return new Rect(Mathf.Clamp(middle.x - wide * 0.5f, 0f, 1f - wide), Mathf.Clamp(middle.y - high * 0.5f, 0f, 1f - high), wide, high);
        }

        /// <summary>The whole width of a picture and as much of its height as a band <paramref name="shape"/> times as wide as high shows.</summary>
        public static Rect Band(string picture, float shape)
        {
            var tall = Mathf.Min(1f, Width / (shape * Height));
            // The driver stands lower than a cab's roof is high: both have to be in the band.
            var middle = picture == ShopTruck ? 0.50f : 0.53f;
            return new Rect(0f, Mathf.Clamp(middle - tall * 0.5f, 0f, 1f - tall), 1f, tall);
        }

        static Vector2 Middle(string picture, out float high)
        {
            high = 0.62f;
            switch (picture)
            {
                case Road:
                    high = 0.70f;
                    return new Vector2(0.69f, 0.43f);
                case Dock:
                    high = 0.72f;
                    return new Vector2(0.73f, 0.42f);
                case Parked:
                    high = 0.74f;
                    return new Vector2(0.70f, 0.47f);
                case Service:
                    // Closer than the others: the open engine and the lamp tell it apart from a parked truck.
                    high = 0.54f;
                    return new Vector2(0.60f, 0.42f);
                case Trailer:
                    high = 0.64f;
                    return new Vector2(0.74f, 0.48f);
                case SeatRoad:
                    high = 0.74f;
                    return new Vector2(0.68f, 0.46f);
                case ShopTruck:
                    high = 0.86f;
                    return new Vector2(0.42f, 0.45f);
                case ShopDriver:
                    high = 0.80f;
                    return new Vector2(0.52f, 0.52f);
                default:
                    high = 0.74f;
                    return new Vector2(0.72f, 0.48f);
            }
        }
    }
}
