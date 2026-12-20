using LogistiCore.Backend;

namespace LogistiCore.Map
{
    /// <summary>
    /// One shop row as the Fleet screen's Shop page shows it, made from a getMyAcquisitionOffers row. Every value is
    /// the server's: the price, the level and whether it can be bought are shown as sent and never worked out here.
    /// </summary>
    public readonly struct MapShopOffer
    {
        /// <summary>COMMERCE_CONTRACT kinds the Fleet shop shows; warehouse offers belong to the facility screens.</summary>
        public const string KindTruck = "buyVehicle";
        public const string KindDriver = "hireDriver";
        public const string KindTrailer = "acquireTrailer";

        /// <summary>
        /// The truck-with-driver offer of the server plan (docs/backend/filo-magaza-sunucu-plani.md, not in the contract
        /// yet). Until the server sends it, the client never sees this kind.
        /// </summary>
        public const string KindTruckWithDriver = "buyTruckWithDriver";

        /// <summary>Ineligibility codes the shop tells apart (the plan's level code; today's general and funds codes).</summary>
        public const string CodeLevel = "ACQUISITION_LEVEL_REQUIRED";
        public const string CodeStarterPending = "STARTER_FLEET_PENDING";
        public const string CodeFunds = "INSUFFICIENT_FUNDS";

        public MapShopOffer(string offerId, string kind, string price, string currency, int scale, int requiredLevel, bool eligible, string ineligibilityCode)
        {
            OfferId = offerId ?? "";
            CommandKind = kind ?? "";
            Price = price ?? "";
            Currency = currency ?? "";
            Scale = scale;
            RequiredLevel = requiredLevel;
            Eligible = eligible;
            IneligibilityCode = ineligibilityCode ?? "";
        }

        public string OfferId { get; }

        /// <summary>The server's kind (the command the offer is for).</summary>
        public string CommandKind { get; }

        /// <summary>Decimal minor-unit string, as the server sends it.</summary>
        public string Price { get; }
        public string Currency { get; }
        public int Scale { get; }
        public int RequiredLevel { get; }
        public bool Eligible { get; }
        public string IneligibilityCode { get; }

        public MapFleetKind Kind
        {
            get
            {
                switch (CommandKind)
                {
                    case KindDriver:
                        return MapFleetKind.Driver;
                    case KindTrailer:
                        return MapFleetKind.Trailer;
                    default:
                        return MapFleetKind.Truck;
                }
            }
        }

        /// <summary>A truck sold with its driver.</summary>
        public bool WithDriver => CommandKind == KindTruckWithDriver;

        /// <summary>Not yet: the company's level is below the offer's (the lock row, no button).</summary>
        public bool LevelLocked => !Eligible && IneligibilityCode == CodeLevel;

        /// <summary>Not enough LGC: the button is shown off with the reason.</summary>
        public bool ShortOfFunds => !Eligible && IneligibilityCode == CodeFunds;

        /// <summary>The starter fleet is still being set up.</summary>
        public bool StarterPending => !Eligible && IneligibilityCode == CodeStarterPending;

        /// <summary>True for the kinds the Fleet shop shows.</summary>
        public static bool IsFleetKind(string kind)
        {
            return kind == KindTruck || kind == KindDriver || kind == KindTrailer || kind == KindTruckWithDriver;
        }

        /// <summary>
        /// The shop row for <paramref name="offer"/>, or false when the shop does not show it: another kind (a
        /// warehouse), an offer that is no longer available or has expired.
        /// </summary>
        public static bool TryFrom(ClientAcquisitionOffer offer, out MapShopOffer row)
        {
            row = default;
            if (!IsFleetKind(offer.Kind) || offer.Status != "available" || offer.Expired)
                return false;
            row = new MapShopOffer(offer.OfferId, offer.Kind, offer.Price, offer.Currency, offer.Scale, offer.RequiredLevel, offer.Eligible, offer.IneligibilityCode);
            return true;
        }
    }

    public enum MapShopStatus
    {
        Unconfigured,
        Loading,
        Ready,
        Empty,
        Error
    }

    /// <summary>What the Shop page shows: a status and the offers in the server's order.</summary>
    public readonly struct MapShopSnapshot
    {
        static readonly MapShopOffer[] None = new MapShopOffer[0];

        public MapShopSnapshot(MapShopStatus status, MapShopOffer[] offers, bool synthetic)
        {
            Status = status;
            Offers = offers ?? None;
            Synthetic = synthetic;
        }

        public MapShopStatus Status { get; }
        public MapShopOffer[] Offers { get; }

        /// <summary>Made by a test or the demo, never by a read.</summary>
        public bool Synthetic { get; }

        public static MapShopSnapshot Unconfigured() => new MapShopSnapshot(MapShopStatus.Unconfigured, None, false);
        public static MapShopSnapshot Loading() => new MapShopSnapshot(MapShopStatus.Loading, None, false);
        public static MapShopSnapshot Error() => new MapShopSnapshot(MapShopStatus.Error, None, false);

        /// <summary>The page a read gives: Ready with rows, Empty with none.</summary>
        public static MapShopSnapshot FromRead(ClientAcquisitionOfferPage page)
        {
            var rows = new System.Collections.Generic.List<MapShopOffer>(page.Items.Length);
            for (var i = 0; i < page.Items.Length; i++)
            {
                if (MapShopOffer.TryFrom(page.Items[i], out var row))
                    rows.Add(row);
            }

            return new MapShopSnapshot(rows.Count > 0 ? MapShopStatus.Ready : MapShopStatus.Empty, rows.ToArray(), false);
        }

        public static MapShopSnapshot Fixture(MapShopStatus status, MapShopOffer[] offers)
        {
            return new MapShopSnapshot(status, offers, true);
        }
    }
}
