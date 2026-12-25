using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEditor;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Editor-only sample of getMyStore for the design round's captures: the shape the backend sends, for a company that
    /// has opened Giresun with LGC and Ordu with Gold. The price is a word that says it is a sample, never an amount.
    /// Not in a player's build, and <see cref="MapPackShopStore.Override"/> does nothing there.
    /// </summary>
    public static class MapPackShopFixtures
    {
        [MenuItem("LogistiCore/Store/Show Sample Packs")]
        static void Show() => MapPackShopStore.Override(Sample());

        [MenuItem("LogistiCore/Store/Hide Sample Packs")]
        static void Hide() => MapPackShopStore.ClearOverride();

        /// <summary>"Sample price" in the player's language, where the store's own price will stand.</summary>
        public static string Price()
        {
            switch (LocaleService.CurrentCode)
            {
                case LocaleCodes.Turkish: return "Örnek fiyat";
                case LocaleCodes.German: return "Beispielpreis";
                default: return "Sample price";
            }
        }

        public static MapPackShopSnapshot Sample()
        {
            var price = Price();
            return new MapPackShopSnapshot
            {
                Status = MapPackShopStatus.Ready,
                GoldBalance = 35,
                CityGoldPrice = 10,
                Packs = new[]
                {
                    new MapPack
                    {
                        PackId = "ege_hatti_v1",
                        ProductId = "sample_ege",
                        Cities = Opens("tr-45-manisa", "tr-09-aydin", "tr-48-mugla", "tr-10-balikesir", "tr-43-kutahya"),
                        OpenCityCount = 5,
                        BaseMinor = "2000000",
                        TotalMinor = "2000000",
                        Price = price
                    },
                    new MapPack
                    {
                        PackId = "karadeniz_hatti_v1",
                        ProductId = "sample_karadeniz",
                        Featured = true,
                        Cities = new[]
                        {
                            new MapPackCity("tr-53-rize", MapPackCityOutcome.Open),
                            new MapPackCity("tr-28-giresun", MapPackCityOutcome.Credit, "620000"),
                            new MapPackCity("tr-52-ordu", MapPackCityOutcome.GoldReturn, "", 10),
                            new MapPackCity("tr-08-artvin", MapPackCityOutcome.Open),
                            new MapPackCity("tr-57-sinop", MapPackCityOutcome.Open),
                            new MapPackCity("tr-67-zonguldak", MapPackCityOutcome.Open)
                        },
                        OpenCityCount = 4,
                        BaseMinor = "2500000",
                        TotalMinor = "3120000",
                        Gold = 20,
                        TotalGold = 30,
                        Price = price
                    },
                    new MapPack
                    {
                        PackId = "anadolu_hatti_v1",
                        ProductId = "sample_anadolu",
                        BadgeId = "anatolian_line",
                        Cities = Opens("tr-41-kocaeli", "tr-26-eskisehir", "tr-33-mersin", "tr-42-konya", "tr-27-gaziantep",
                            "tr-20-denizli", "tr-25-erzurum", "tr-38-kayseri", "tr-55-samsun", "tr-65-van"),
                        OpenCityCount = 10,
                        BaseMinor = "3000000",
                        TotalMinor = "3000000",
                        Price = price
                    }
                },
                Products = new[]
                {
                    new MapGoldProduct { ProductId = "sample_gold_20", Gold = 20, Price = price },
                    new MapGoldProduct { ProductId = "sample_gold_50", Gold = 50, Price = price },
                    new MapGoldProduct { ProductId = "sample_gold_130", Gold = 130, Price = price }
                }
            };
        }

        /// <summary>The sample in another state: "owned", "restored", "refunded", "deducted", "verifying", "pending", "waiting", "failed", "goldcut", "noprice", "nothing", "covers", "refund", "goldrefund", "error"; anything else is <see cref="Sample"/>.</summary>
        public static MapPackShopSnapshot State(string name)
        {
            var shop = Sample();
            var sea = shop.Packs[1];
            var land = shop.Packs[2];
            switch (name)
            {
                case "owned":
                    sea.State = land.State = MapPackState.Owned;
                    break;
                case "restored":
                    land.State = MapPackState.Owned;
                    land.Restored = true;
                    break;
                case "refunded":
                    sea.State = MapPackState.Refunded;
                    break;
                case "deducted":
                    sea.State = MapPackState.Refunded;
                    sea.DeductionMinor = "1200000";
                    sea.DeductionGold = 10;
                    sea.TotalMinor = "1920000";
                    sea.TotalGold = 20;
                    break;
                case "verifying":
                case "pending":
                case "waiting":
                    shop.Purchases = new[]
                    {
                        new MapStorePurchase(sea.ProductId, name == "pending" ? MapPurchasePhase.Pending : name == "waiting" ? MapPurchasePhase.Waiting : MapPurchasePhase.Verifying)
                    };
                    break;
                case "failed":
                    shop.MessageProductId = sea.ProductId;
                    shop.MessageKey = OpsContent.StoreMessageFailed;
                    break;
                case "goldcut":
                    foreach (var product in shop.Products)
                    {
                        product.DeductionGold = 10;
                        product.TotalGold = product.Gold - 10;
                    }

                    break;
                case "noprice":
                    foreach (var pack in shop.Packs)
                        pack.Price = "";
                    foreach (var product in shop.Products)
                        product.Price = "";
                    break;
                case "nothing":
                case "covers":
                    foreach (var product in shop.Products)
                        product.Sale = name == "covers" ? MapGoldSale.CoversAll : MapGoldSale.NothingToOpen;
                    break;
                case "refund":
                    shop.Refund = new MapStoreRefund { PackId = sea.PackId, ClosedCities = 4, OwedMinor = "1200000", OwedGold = 10 };
                    break;
                case "goldrefund":
                    shop.Refund = new MapStoreRefund { ClosedCities = 2 };
                    break;
                case "error":
                    return new MapPackShopSnapshot { Status = MapPackShopStatus.Error };
            }

            return shop;
        }

        /// <summary>What the celebration shows after "sea", "land" or a Gold purchase.</summary>
        public static MapPackGrant Grant(string name)
        {
            switch (name)
            {
                case "sea": return new MapPackGrant { PackId = "karadeniz_hatti_v1", OpenedCities = 4, LgcMinor = "3120000", Gold = 30 };
                case "land": return new MapPackGrant { PackId = "anadolu_hatti_v1", OpenedCities = 10, LgcMinor = "3000000", HasBadge = true };
                default: return new MapPackGrant { Gold = 50 };
            }
        }

        static MapPackCity[] Opens(params string[] cityIds)
        {
            var cities = new MapPackCity[cityIds.Length];
            for (var i = 0; i < cityIds.Length; i++)
                cities[i] = new MapPackCity(cityIds[i], MapPackCityOutcome.Open);
            return cities;
        }
    }
}
