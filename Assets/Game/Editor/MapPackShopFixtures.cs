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

        static MapPackCity[] Opens(params string[] cityIds)
        {
            var cities = new MapPackCity[cityIds.Length];
            for (var i = 0; i < cityIds.Length; i++)
                cities[i] = new MapPackCity(cityIds[i], MapPackCityOutcome.Open);
            return cities;
        }
    }
}
