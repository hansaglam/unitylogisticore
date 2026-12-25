using System;
using System.Collections.Generic;
using LogistiCore.Localization;
using UnityEngine;

namespace LogistiCore.Map
{
    public enum MapPackShopStatus
    {
        Unconfigured = 0,
        Loading = 1,
        Ready = 2,
        Error = 3
    }

    /// <summary>What a pack does for one of its cities (STORE_PURCHASE_CONTRACT, getMyStore <c>offer.cities[].outcome</c>).</summary>
    public enum MapPackCityOutcome
    {
        /// <summary>The city is locked: the pack opens it.</summary>
        Open = 0,

        /// <summary>The city is open already: its LGC price is given instead.</summary>
        Credit = 1,

        /// <summary>The city was opened with Altın: the Altın comes back.</summary>
        GoldReturn = 2
    }

    /// <summary>getMyStore <c>packs[].status</c>.</summary>
    public enum MapPackState
    {
        Available = 0,
        Owned = 1,
        Refunded = 2
    }

    /// <summary>Why the Altın products are not sold now (getMyStore <c>goldProducts[].status</c>).</summary>
    public enum MapGoldSale
    {
        Available = 0,

        /// <summary><c>nothing_to_open</c>: no locked city is left.</summary>
        NothingToOpen = 1,

        /// <summary><c>gold_covers_all</c>: the wallet is enough for every city still locked.</summary>
        CoversAll = 2
    }

    /// <summary>Where the one purchase under way is: paid and being checked, or waiting for the store's approval.</summary>
    public enum MapPurchasePhase
    {
        None = 0,
        Verifying = 1,
        Pending = 2
    }

    /// <summary>A refund the backend tells of (getMyStore <c>refunds</c>), in its own amounts.</summary>
    public sealed class MapStoreRefund
    {
        /// <summary>The refunded pack; "" for an Altın product.</summary>
        public string PackId = "";
        public int ClosedCities;
        public string OwedMinor = "0";
        public int OwedGold;
    }

    public readonly struct MapPackCity
    {
        public MapPackCity(string cityId, MapPackCityOutcome outcome, string creditMinor = "", int goldReturn = 0)
        {
            CityId = cityId ?? "";
            Outcome = outcome;
            CreditMinor = creditMinor ?? "";
            GoldReturn = goldReturn;
        }

        public string CityId { get; }
        public MapPackCityOutcome Outcome { get; }

        /// <summary>LGC in minor units, the backend's; "" unless <see cref="Outcome"/> is Credit.</summary>
        public string CreditMinor { get; }
        public int GoldReturn { get; }
    }

    /// <summary>
    /// One pack as getMyStore describes it: its cities with what happens to each, and the totals. Every number is the
    /// backend's; the client adds nothing up. <see cref="Price"/> is the text the store (App Store, Google Play) gives.
    /// </summary>
    public sealed class MapPack
    {
        public string PackId = "";
        public string ProductId = "";
        public bool Featured;
        public string BadgeId = "";
        public MapPackCity[] Cities = new MapPackCity[0];
        public int OpenCityCount;
        public string BaseMinor = "";
        public string TotalMinor = "";
        public int Gold;
        public int TotalGold;
        public string Price = "";
        public MapPackState State;

        /// <summary>Owned through "restore purchases": its cities and badge came, its LGC and Altın did not.</summary>
        public bool Restored;

        /// <summary>What an earlier refund takes off this purchase; already in the totals.</summary>
        public string DeductionMinor = "0";
        public int DeductionGold;

        public bool Owned => State == MapPackState.Owned;
        public bool HasBadge => !string.IsNullOrEmpty(BadgeId);

        public bool Contains(string cityId)
        {
            for (var i = 0; i < Cities.Length; i++)
            {
                if (MapCities.Same(Cities[i].CityId, cityId))
                    return true;
            }

            return false;
        }
    }

    public sealed class MapGoldProduct
    {
        public string ProductId = "";
        public int Gold;
        public string Price = "";
        public MapGoldSale Sale;
    }

    /// <summary>The packs, the Altın products and the Altın wallet the screens draw from.</summary>
    public sealed class MapPackShopSnapshot
    {
        public static readonly MapPackShopSnapshot None = new MapPackShopSnapshot();

        public MapPackShopStatus Status;
        public int GoldBalance;

        /// <summary>What any locked city costs in Altın.</summary>
        public int CityGoldPrice;
        public string Currency = "LGC";
        public int Scale = 2;
        public MapPack[] Packs = new MapPack[0];
        public MapGoldProduct[] Products = new MapGoldProduct[0];

        /// <summary>The purchase under way, if any: its product's button says so and no other one opens.</summary>
        public string PurchaseProductId = "";
        public MapPurchasePhase Purchase;

        /// <summary>The refund to tell the player of; null when there is none.</summary>
        public MapStoreRefund Refund;

        public MapPurchasePhase PhaseOf(string productId) => productId == PurchaseProductId ? Purchase : MapPurchasePhase.None;

        /// <summary>The store gave a price, nothing else is being bought and the product is for sale.</summary>
        public bool CanBuy(MapPack pack) => !pack.Owned && pack.Price.Length > 0 && Purchase == MapPurchasePhase.None;
        public bool CanBuy(MapGoldProduct product) => product.Sale == MapGoldSale.Available && product.Price.Length > 0 && Purchase == MapPurchasePhase.None;

        public bool Ready => Status == MapPackShopStatus.Ready;

        /// <summary>The owned pack that has a badge; "" when there is none.</summary>
        public string OwnedBadgePack
        {
            get
            {
                for (var i = 0; i < Packs.Length; i++)
                {
                    if (Packs[i].Owned && Packs[i].HasBadge)
                        return Packs[i].PackId;
                }

                return "";
            }
        }

        /// <summary>Gold in the wallet or a pack the company has: what is lost with the account.</summary>
        public bool HasPurchases
        {
            get
            {
                for (var i = 0; i < Packs.Length; i++)
                {
                    if (Packs[i].Owned)
                        return true;
                }

                return GoldBalance > 0;
            }
        }

        public bool TryPack(string packId, out MapPack pack)
        {
            for (var i = 0; i < Packs.Length; i++)
            {
                pack = Packs[i];
                if (pack.PackId == packId)
                    return true;
            }

            pack = null;
            return false;
        }

        /// <summary>The pack <paramref name="cityId"/> is in; null when it is in none.</summary>
        public MapPack PackOf(string cityId)
        {
            for (var i = 0; i < Packs.Length; i++)
            {
                if (Packs[i].Contains(cityId))
                    return Packs[i];
            }

            return null;
        }
    }

    /// <summary>
    /// What the Shop's packs, the city panel's Altın price and the top bar's Altın chip read. Nothing reads getMyStore yet
    /// (plan step 4), so in the game it stays Unconfigured and none of the three shows; the design round fills it with
    /// samples from the editor (<c>MapPackShopFixtures</c>), which a release player neither has nor accepts.
    /// </summary>
    public static class MapPackShopStore
    {
        static MapPackShopSnapshot _override;

        /// <summary>Raised on the main thread whenever <see cref="Current"/> changed.</summary>
        public static event Action Changed;

        public static int Version { get; private set; }

        public static MapPackShopSnapshot Current => _override ?? MapPackShopSnapshot.None;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Changed = null;
            Retried = null;
            _override = null;
            Version++;
        }

        /// <summary>"Try again" of an unreachable store. The read itself comes with sales plan step 4.</summary>
        internal static event Action Retried;

        public static void Retry()
        {
            Retried?.Invoke();
        }

        public static void Override(MapPackShopSnapshot snapshot)
        {
#if UNITY_EDITOR
            _override = snapshot;
            Version++;
            Changed?.Invoke();
#endif
        }

        public static void ClearOverride()
        {
            if (_override == null)
                return;
            _override = null;
            Version++;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// The store's pictures: a landscape per pack, the Altın sign and its piles. The landscapes are
    /// painted in the editor in our own evening line (<c>EveningPictures</c>), the Altın from <c>StorePictureStudio</c>; the one exception to "icons come only from Material Symbols" (owner, 25 Dec).
    /// Loaded once and kept, a missing one included.
    /// </summary>
    public static class MapPackPictures
    {
        public const string Folder = "StorePictures/";
        public const string Aegean = "aegean";
        public const string BlackSea = "black_sea";
        public const string Anatolia = "anatolia";
        const string Sign = "gold";

        /// <summary>Where the truck's wheels are in every landscape, from its top.</summary>
        public const float WheelLine = 0.71f;

        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Cache.Clear();
        }

        /// <summary>A pack's landscape by its id's region word; null for a pack this client has no picture of.</summary>
        public static Texture2D Region(string packId)
        {
            switch (MapPackCopy.Region(packId))
            {
                case MapPackRegion.Aegean: return Get(Aegean);
                case MapPackRegion.BlackSea: return Get(BlackSea);
                case MapPackRegion.Anatolia: return Get(Anatolia);
                default: return null;
            }
        }

        /// <summary>The one Altın sign: top bar, shop, city panel.</summary>
        public static Texture2D Gold => Get(Sign);

        /// <summary>The pile for an Altın product: the largest drawn one that is not larger than <paramref name="gold"/>.</summary>
        public static Texture2D Pile(int gold)
        {
            return Get(gold >= 130 ? "gold_130" : gold >= 50 ? "gold_50" : "gold_20");
        }

        /// <summary>
        /// What a pack's city is known by in its banner: the middle from the picture's upper left and how much of its
        /// width a small picture shows (0–1). The banners keep it right of the middle; that is where an unlisted one looks.
        /// </summary>
        public static Vector3 Landmark(string cityId)
        {
            var plate = MapCities.TryGet(cityId, out var city) ? city.Plate : "";
            switch (plate)
            {
                case "08": return new Vector3(0.76f, 0.52f, 0.42f);
                case "09": return new Vector3(0.83f, 0.48f, 0.38f);
                case "10": return new Vector3(0.76f, 0.45f, 0.42f);
                case "20": return new Vector3(0.72f, 0.52f, 0.52f);
                case "25": return new Vector3(0.74f, 0.45f, 0.42f);
                case "26": return new Vector3(0.76f, 0.58f, 0.46f);
                case "27": return new Vector3(0.76f, 0.50f, 0.38f);
                case "28": return new Vector3(0.64f, 0.68f, 0.42f);
                case "33": return new Vector3(0.68f, 0.46f, 0.38f);
                case "38": return new Vector3(0.73f, 0.36f, 0.46f);
                case "41": return new Vector3(0.74f, 0.42f, 0.42f);
                case "42": return new Vector3(0.80f, 0.52f, 0.38f);
                case "43": return new Vector3(0.73f, 0.52f, 0.42f);
                case "45": return new Vector3(0.80f, 0.62f, 0.36f);
                case "48": return new Vector3(0.86f, 0.42f, 0.40f);
                case "52": return new Vector3(0.76f, 0.42f, 0.44f);
                case "53": return new Vector3(0.80f, 0.62f, 0.44f);
                case "55": return new Vector3(0.72f, 0.62f, 0.40f);
                case "57": return new Vector3(0.78f, 0.42f, 0.38f);
                case "65": return new Vector3(0.80f, 0.52f, 0.40f);
                case "67": return new Vector3(0.82f, 0.40f, 0.38f);
                default: return new Vector3(0.75f, 0.5f, 0.44f);
            }
        }

        static Texture2D Get(string name)
        {
            if (Cache.TryGetValue(name, out var cached) && cached != null)
                return cached;
            var texture = Resources.Load<Texture2D>(Folder + name);
            Cache[name] = texture;
            return texture;
        }
    }

    public enum MapPackRegion
    {
        Unknown = 0,
        Aegean = 1,
        BlackSea = 2,
        Anatolia = 3
    }

    /// <summary>How packs, cities, LGC and Altın read; words from the Ops tables, numbers from the backend.</summary>
    public static class MapPackCopy
    {
        public static MapPackRegion Region(string packId)
        {
            packId = packId ?? "";
            if (packId.StartsWith("ege_", StringComparison.Ordinal))
                return MapPackRegion.Aegean;
            if (packId.StartsWith("karadeniz_", StringComparison.Ordinal))
                return MapPackRegion.BlackSea;
            return packId.StartsWith("anadolu_", StringComparison.Ordinal) ? MapPackRegion.Anatolia : MapPackRegion.Unknown;
        }

        public static string Name(string packId)
        {
            switch (Region(packId))
            {
                case MapPackRegion.Aegean: return Line(OpsContent.StorePackAegean);
                case MapPackRegion.BlackSea: return Line(OpsContent.StorePackBlackSea);
                case MapPackRegion.Anatolia: return Line(OpsContent.StorePackAnatolia);
                default: return "";
            }
        }

        public static string Cities(int count)
        {
            return Fill(count == 1 ? OpsContent.StoreCityOne : OpsContent.StoreCities, Number(count));
        }

        /// <summary>"Opens 4 cities": the cities the pack opens for this company.</summary>
        public static string OpenCities(int count)
        {
            return Fill(count == 1 ? OpsContent.StoreOpensOne : OpsContent.StoreOpens, Number(count));
        }

        public static string Gold(int amount)
        {
            return Fill(OpsContent.StoreGoldAmount, Number(amount));
        }

        /// <summary>What a buy button says: the store's price, or why there is none to press.</summary>
        public static string Button(MapPackShopSnapshot shop, string productId, string price)
        {
            switch (shop.PhaseOf(productId))
            {
                case MapPurchasePhase.Verifying: return Line(OpsContent.StoreVerifying);
                case MapPurchasePhase.Pending: return Line(OpsContent.StorePending);
                default: return price.Length > 0 ? price : Line(OpsContent.StoreNoPrice);
            }
        }

        /// <summary>The refund in one or two short sentences: what was refunded, what closed, what comes off the next purchase.</summary>
        public static string Refund(MapPackShopSnapshot shop)
        {
            var refund = shop.Refund;
            if (refund == null)
                return "";
            var text = refund.PackId.Length > 0 ? Fill(OpsContent.StoreRefundPack, Name(refund.PackId)) : Line(OpsContent.StoreRefundGold);
            if (refund.ClosedCities > 0)
                text += " " + Fill(refund.ClosedCities == 1 ? OpsContent.StoreRefundCity : OpsContent.StoreRefundCities, Number(refund.ClosedCities));
            var owed = Amounts(refund.OwedMinor, refund.OwedGold, shop);
            return owed.Length > 0 ? text + " " + Fill(OpsContent.StoreRefundOwed, owed) : text;
        }

        /// <summary>"12.000 LGC · 10 Altın": the parts that are not zero.</summary>
        public static string Amounts(string minor, int gold, MapPackShopSnapshot shop)
        {
            var lgc = minor.Length > 0 && minor != "0" ? Lgc(minor, shop) : "";
            var altin = gold > 0 ? Gold(gold) : "";
            return lgc.Length > 0 && altin.Length > 0 ? lgc + " \u00B7 " + altin : lgc + altin;
        }

        /// <summary>LGC as the rest of the Shop writes it: whole, no kuruş ("25.000 LGC").</summary>
        public static string Lgc(string minor, MapPackShopSnapshot shop)
        {
            return MapJobsMoney.TryFormatWhole(minor, shop.Currency, shop.Scale, LocaleService.CurrentCulture, out var text) ? text : "";
        }

        public static string CityName(string cityId)
        {
            return MapCities.TryGet(cityId, out var city) ? MapCities.Name(city, LocaleService.CurrentCode) : cityId;
        }

        public static string Number(int value)
        {
            return value.ToString("N0", LocaleService.CurrentCulture);
        }

        public static string Fill(string key, string value)
        {
            return Line(key).Replace("{0}", value ?? "");
        }

        public static string Line(string key)
        {
            return LogistiCore.UI.FacilityHud.Lookup(OpsContent.Table, key);
        }
    }
}
