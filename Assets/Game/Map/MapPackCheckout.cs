using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The screens' side of a purchase: the tap on a price (a guest hears first what a guest's purchase means), the moment
    /// when something was delivered, and "See on the map". The purchase itself is <see cref="MapPackPurchase"/>'s. No window
    /// here opens to sell something.
    /// </summary>
    internal static class MapPackCheckout
    {
        const float SideRoom = 32f;
        const float EdgeRoom = 28f;
        static readonly string[] None = new string[0];
        static string[] _show = None;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _show = None;
        }

        /// <summary>The Shop opened: the store is read again, a waiting purchase asked for, an old message dropped.</summary>
        public static void ShopOpened()
        {
            MapPackPurchase.ForgetMessage();
            MapPackPurchase.Returned();
            MapPackShopRead.RequestTrustedRefresh();
        }

        /// <summary>The tap on a price that can be bought.</summary>
        public static void Buy(Transform anchor, string productId)
        {
            var shop = MapPackShopStore.Current;
            if (MapPackShopStore.HasOverride || !Sold(shop, productId, out var gold))
                return;
            if (!MapPackPurchase.IsGuest())
            {
                MapPackPurchase.TryBuy(productId);
                return;
            }

            MapPackGuestDialog.Open(anchor, gold, Screen.width, Screen.height,
                () => AccountSignInPanel.Open(anchor),
                () => MapPackPurchase.TryBuy(productId));
        }

        /// <summary>The product can be bought now; <paramref name="gold"/>: Altın is part of it.</summary>
        static bool Sold(MapPackShopSnapshot shop, string productId, out bool gold)
        {
            for (var i = 0; i < shop.Packs.Length; i++)
            {
                if (shop.Packs[i].ProductId != productId)
                    continue;
                gold = shop.Packs[i].TotalGold > 0;
                return shop.CanBuy(shop.Packs[i]);
            }

            gold = true;
            for (var i = 0; i < shop.Products.Length; i++)
            {
                if (shop.Products[i].ProductId == productId)
                    return shop.CanBuy(shop.Products[i]);
            }

            return false;
        }

        /// <summary>
        /// Shows what the backend delivered: at once when the player is waiting for it, otherwise when
        /// <paramref name="calm"/> (nothing else is open).
        /// </summary>
        public static bool ShowDelivered(RectTransform screen, bool calm)
        {
            if (!MapPackPurchase.HasGrant || screen == null || MapPackCelebration.AnyOpen || (!calm && !MapPackPurchase.GrantAsked))
                return false;
            var grant = MapPackPurchase.TakeGrant();
            var cities = grant.OpenedCityIds;
            MapPackCelebration.Open(screen, grant, MapPackShopStore.Current, Screen.width, Screen.height, () => ShowCities(cities));
            return true;
        }

        /// <summary>"See on the map": the map with every panel closed, the new cities in view.</summary>
        static void ShowCities(string[] cityIds)
        {
            _show = cityIds ?? None;
            AppNavigation.ShowMap();
        }

        /// <summary>On the map: the cities "See on the map" asked for, once.</summary>
        public static bool TakeCities(out string[] cityIds)
        {
            cityIds = _show;
            _show = None;
            return cityIds.Length > 0;
        }

        /// <summary>Slides the map until all the new cities stand between the top bar and the tab bar.</summary>
        public static void Focus(MapCommandShell shell, string[] cityIds)
        {
            if (shell == null)
                return;
            var points = new Vector2[cityIds.Length];
            var count = 0;
            for (var i = 0; i < cityIds.Length; i++)
            {
                if (MapCities.TryGet(cityIds[i], out var city))
                    points[count++] = MapProjection.Project(city.Latitude, city.Longitude);
            }

            if (count == 0)
                return;
            shell.CloseContext();
            var roots = shell.gameObject.scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var rig = roots[i].GetComponentInChildren<MapCameraRig>(true);
                if (rig == null)
                    continue;
                rig.FramePoints(points, count, OpenMap(Screen.width, Screen.height, Screen.safeArea), true);
                return;
            }
        }

        /// <summary>The map's open part in screen pixels, with room for a city's name at its edges.</summary>
        internal static Rect OpenMap(float width, float height, Rect safe)
        {
            var point = UiScale.Screen(height);
            MapPlayArea.Chrome(width, height, safe, point, out var bar, out var tabs);
            return Rect.MinMaxRect(safe.xMin + SideRoom * point, tabs.yMax + EdgeRoom * point, safe.xMax - SideRoom * point, bar.yMin - EdgeRoom * point);
        }
    }
}
