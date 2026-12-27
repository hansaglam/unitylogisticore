using System;
using System.Collections.Generic;
using System.Diagnostics;
using LogistiCore.Backend;
using LogistiCore.Localization;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Auth-gated getMyStore, and the snapshot the Shop shows (STORE_PURCHASE_CONTRACT §3, §9). It is read only on a device
    /// with a store front (<see cref="StoreFronts"/>): without one nothing can be bought, so nothing is offered. Read at
    /// sign-in, when the Shop opens, after a purchase and after a city was opened; a failed read is asked again at most
    /// every <see cref="RetrySeconds"/>. Once the company is known the front is connected with its pseudonym.
    /// <para>An answer that breaks the contract, or a backend without the store, shows no packs; a read that failed says so with a way to ask again.</para>
    /// </summary>
    public static class MapPackShopRead
    {
        /// <summary>Least time between two reads while nothing trusted is loaded (never a tight retry loop).</summary>
        public const double RetrySeconds = 10d;

        /// <summary>How long the store may take to name its prices before the Shop shows the packs without them.</summary>
        public const double PriceSeconds = 8d;

        static readonly Stopwatch Watch = Stopwatch.StartNew();
        static readonly List<MapPack> PackRows = new List<MapPack>(3);
        static readonly List<MapStorePurchase> Under = new List<MapStorePurchase>(4);
        static ClientStoreSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static bool _inFlight;
        static bool _settled;
        static bool _queued;
        static bool _failed;
        static double _lastAttempt = double.NegativeInfinity;
        static ClientStoreState _state;

        // The front: which one is connected for which company, and whether it has named its prices.
        static IStoreFront _front;
        static string _connectedFor = "";
        static double _connectedAt;
        static bool _answered;
        static int _prices;

        // What the snapshot was last made of.
        static Inputs _made;

        /// <summary>Seconds on a monotonic clock; tests replace it.</summary>
        internal static Func<double> Clock = DefaultClock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static bool InFlight => _inFlight;
        public static bool SignedIn => _uid.Length > 0;
        internal static ClientStoreSession Session => _session;
        internal static ClientBackendStatus Status => _status;
        internal static ClientStoreState State => _state;

        /// <summary>The front the player buys through: connected for this company, the headquarters chosen; null otherwise.</summary>
        internal static IStoreFront Front => _connectedFor.Length > 0 && ReferenceEquals(_front, StoreFronts.Current) ? _front : null;

        public static void ResetForTests()
        {
            _session = null;
            _status = default;
            _uid = "";
            Clock = DefaultClock;
            Forget();
            Listen();
            Compose();
        }

        /// <summary>Test seam: the session (and its invokers) the next sign-in reads and claims with.</summary>
        internal static void UseSessionForTests(ClientStoreSession session)
        {
            _session = session;
        }

        static void Listen()
        {
            StoreFronts.Changed -= OnFront;
            StoreFronts.Changed += OnFront;
            MapCompanyEconomyRead.Applied -= Compose;
            MapCompanyEconomyRead.Applied += Compose;
            MapCityStore.Changed -= Compose;
            MapCityStore.Changed += Compose;
            MapPackPurchase.Changed -= Compose;
            MapPackPurchase.Changed += Compose;
        }

        static void Forget()
        {
            _generation++;
            _inFlight = false;
            _settled = false;
            _queued = false;
            _failed = false;
            _lastAttempt = double.NegativeInfinity;
            _state = null;
            _front = null;
            _connectedFor = "";
            _answered = false;
        }

        public static void BeginPlaySession()
        {
            Forget();
            Listen();
            Compose();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status)
        {
            uid = uid ?? "";
            _status = status;
            Listen();
            if (uid.Length == 0)
            {
                SignOut();
                return;
            }

            if (_uid != uid)
            {
                Forget();
                MapPackPurchase.Forget();
                _uid = uid;
            }

            if (_session == null)
            {
                _session = new ClientStoreSession();
                _session.SetInvokers(ClientStoreFunctionsInvoker.Read, ClientStoreFunctionsInvoker.Command);
            }

            if (_inFlight)
                _queued = true;
            TryLoad(false);
            Compose();
        }

        public static void SignOut()
        {
            _uid = "";
            Forget();
            MapPackPurchase.Forget();
            Compose();
        }

        /// <summary>A front was registered (or taken away): the store can be read now.</summary>
        static void OnFront()
        {
            _front = null;
            _connectedFor = "";
            _answered = false;
            TryLoad(true);
            Compose();
        }

        /// <summary>
        /// Reads again while the signed-in session has nothing trusted and the last attempt is at least
        /// <see cref="RetrySeconds"/> old, and stops waiting for the store's prices after <see cref="PriceSeconds"/>. Cheap
        /// and allocation-free when there is nothing to do.
        /// </summary>
        public static void TryRefresh()
        {
            if (_connectedFor.Length > 0 && !_answered && Clock() - _connectedAt >= PriceSeconds)
            {
                _answered = true;
                Compose();
            }

            if (_settled || _inFlight || _uid.Length == 0 || Clock() - _lastAttempt < RetrySeconds)
                return;
            TryLoad(true);
        }

        /// <summary>One read more: the Shop opened, a purchase was settled, a city was opened, "Try again".</summary>
        public static void RequestTrustedRefresh()
        {
            if (_uid.Length == 0)
                return;
            _settled = false;
            if (_inFlight)
            {
                _queued = true;
                return;
            }

            TryLoad(true);
        }

        static double DefaultClock()
        {
            return Watch.Elapsed.TotalSeconds;
        }

        static void TryLoad(bool retryError)
        {
            if (_uid.Length == 0 || _session == null || !_session.HasReader || StoreFronts.Current == null || _inFlight || (_settled && !retryError))
                return;
            var gate = ClientConnectionGate.Inspect(_status, true, ClientReadAuthorization.IsApproved(_status));
            if (_status.Phase == ClientBackendPhase.Starting || (gate != ClientCallableFault.None && gate != ClientCallableFault.ServerUnavailable))
                return;
            var gen = _generation;
            _inFlight = true;
            _lastAttempt = Clock();
            _session.ReadAsync(_status, true, outcome => Complete(gen, outcome));
            Compose();
        }

        static void Complete(int gen, ClientStoreReadOutcome outcome)
        {
            if (gen != _generation)
                return;
            _inFlight = false;
            if (_queued)
            {
                _queued = false;
                TryLoad(true);
                return;
            }

            if (outcome.Ok)
            {
                var before = _state;
                _state = outcome.State;
                _settled = true;
                _failed = false;
                CatchUp(before);
                Connect();
            }
            else if (outcome.Fault == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return;
            }
            else if (outcome.Fault == ClientCallableFault.MalformedResponse || outcome.Fault == ClientCallableFault.TransportDisabled)
            {
                // An answer that breaks the contract, or a backend without the store: nothing is offered and nothing asked again.
                _state = null;
                _settled = true;
                _failed = false;
            }
            else if (!outcome.NotReady)
            {
                _failed = true;
            }

            Compose();
        }

        /// <summary>
        /// getMyStore settles refunds before it answers (§7): cities may have closed and LGC or Altın gone since the other
        /// reads. They are read once more when they no longer agree with it.
        /// </summary>
        static void CatchUp(ClientStoreState before)
        {
            var refunds = _state.Refunds.Length;
            var news = refunds > 0 && (before == null || before.Refunds.Length != refunds
                || before.Refunds[refunds - 1].ProductId != _state.Refunds[refunds - 1].ProductId
                || before.Refunds[refunds - 1].TakenMinor != _state.Refunds[refunds - 1].TakenMinor
                || before.Refunds[refunds - 1].TakenGold != _state.Refunds[refunds - 1].TakenGold);
            if (news || (MapCompanyStore.HasTrusted && MapCompanyStore.Economy.Gold != _state.GoldBalance))
                MapCompanyEconomyRead.RequestTrustedRefresh();
            var cities = MapCityStore.Current;
            if (news || (cities.Ready && !cities.Synthetic && Locked(cities.State) != _state.LockedCityCount))
                MapCityStateRead.RequestTrustedRefresh();
        }

        static int Locked(ClientCityState cities)
        {
            var locked = 0;
            for (var i = 0; i < cities.Count; i++)
            {
                if (!cities.At(i).Open)
                    locked++;
            }

            return locked;
        }

        /// <summary>The store is asked for prices once the company has a headquarters (before that nothing is sold).</summary>
        static void Connect()
        {
            var front = StoreFronts.Current;
            if (front == null || _state.HeadquartersRequired)
                return;
            if (ReferenceEquals(_front, front) && _connectedFor == _state.AccountToken)
            {
                // The Shop was opened again and the store had named no price (it was out of reach): it is asked once more.
                if (_answered && !Priced(front))
                    Reconnect();
                return;
            }

            _front = front;
            _connectedFor = _state.AccountToken;
            _connectedAt = Clock();
            _answered = false;
            MapPackPurchase.Connect(front, _connectedFor, Products(_state), OnPrices);
        }

        static bool Priced(IStoreFront front)
        {
            for (var i = 0; i < _state.Packs.Length; i++)
            {
                if (front.TryPrice(_state.Packs[i].ProductId, out _))
                    return true;
            }

            for (var i = 0; i < _state.GoldProducts.Length; i++)
            {
                if (front.TryPrice(_state.GoldProducts[i].ProductId, out _))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Asks the store again for what it still holds: the same connection once more (COMMAND_CONTRACT: a claim is sent
        /// again only when the store reports the purchase again). The prices that are shown stay.
        /// </summary>
        internal static void Reconnect()
        {
            var front = Front;
            if (front != null && _state != null)
                MapPackPurchase.Connect(front, _connectedFor, Products(_state), OnPrices);
        }

        static StoreFrontProduct[] Products(ClientStoreState state)
        {
            var products = new StoreFrontProduct[state.Packs.Length + state.GoldProducts.Length];
            for (var i = 0; i < state.Packs.Length; i++)
                products[i] = new StoreFrontProduct(state.Packs[i].ProductId, false);
            for (var i = 0; i < state.GoldProducts.Length; i++)
                products[state.Packs.Length + i] = new StoreFrontProduct(state.GoldProducts[i].ProductId, true);
            return products;
        }

        static void OnPrices()
        {
            _answered = true;
            _prices++;
            Compose();
        }

        // ---------------------------------------------------------------- the snapshot

        readonly struct Inputs
        {
            public readonly ClientStoreState State;
            public readonly MapPackShopStatus Status;
            public readonly int Prices;
            public readonly int Purchases;
            public readonly int Gold;
            public readonly int CityPrice;

            public Inputs(ClientStoreState state, MapPackShopStatus status, int prices, int purchases, int gold, int cityPrice)
            {
                State = state;
                Status = status;
                Prices = prices;
                Purchases = purchases;
                Gold = gold;
                CityPrice = cityPrice;
            }

            public bool Same(in Inputs other)
            {
                return ReferenceEquals(State, other.State) && Status == other.Status && Prices == other.Prices
                    && Purchases == other.Purchases && Gold == other.Gold && CityPrice == other.CityPrice;
            }
        }

        static void Compose()
        {
            var economy = MapCompanyStore.Economy;
            var gold = MapCompanyStore.HasTrusted ? economy.Gold : ClientEconomyState.NoGold;
            var cities = MapCityStore.Current;
            var cityPrice = cities.Ready && cities.State != null ? cities.State.GoldPrice : 0;
            var status = StatusNow();
            var inputs = new Inputs(_state, status, _prices, MapPackPurchase.Version, gold, cityPrice);
            if (inputs.Same(_made))
                return;
            _made = inputs;
            if (status == MapPackShopStatus.Unconfigured && gold < 0)
            {
                MapPackShopStore.Apply(null);
                return;
            }

            var shop = new MapPackShopSnapshot { Status = status, Wallet = gold >= 0, GoldBalance = Mathf.Max(0, gold), CityGoldPrice = cityPrice };
            if (gold >= 0 && economy.Currency.Length > 0)
            {
                shop.Currency = economy.Currency;
                shop.Scale = economy.Scale;
            }

            if (status == MapPackShopStatus.Ready)
                Fill(shop, gold < 0);
            MapPackShopStore.Apply(shop);
        }

        static MapPackShopStatus StatusNow()
        {
            if (_uid.Length == 0 || StoreFronts.Current == null)
                return MapPackShopStatus.Unconfigured;
            if (_state == null)
                return _failed ? MapPackShopStatus.Error : _settled ? MapPackShopStatus.Unconfigured : MapPackShopStatus.Loading;
            if (_state.HeadquartersRequired || !Known(_state))
                return MapPackShopStatus.Unconfigured;
            return _answered ? MapPackShopStatus.Ready : MapPackShopStatus.Loading;
        }

        /// <summary>At least one pack this client has a name for.</summary>
        static bool Known(ClientStoreState state)
        {
            for (var i = 0; i < state.Packs.Length; i++)
            {
                if (MapPackCopy.Region(state.Packs[i].PackId) != MapPackRegion.Unknown)
                    return true;
            }

            return false;
        }

        static void Fill(MapPackShopSnapshot shop, bool walletFromStore)
        {
            shop.Currency = _state.Currency;
            shop.Scale = _state.Scale;
            if (shop.CityGoldPrice == 0)
                shop.CityGoldPrice = _state.CityGoldPrice;
            if (walletFromStore)
                shop.GoldBalance = _state.GoldBalance;
            PackRows.Clear();
            for (var i = 0; i < _state.Packs.Length; i++)
            {
                if (MapPackCopy.Region(_state.Packs[i].PackId) != MapPackRegion.Unknown)
                    PackRows.Add(Pack(_state.Packs[i]));
            }

            shop.Packs = PackRows.ToArray();
            shop.Products = new MapGoldProduct[_state.GoldProducts.Length];
            for (var i = 0; i < shop.Products.Length; i++)
            {
                var product = _state.GoldProducts[i];
                shop.Products[i] = new MapGoldProduct
                {
                    ProductId = product.ProductId,
                    Gold = product.Gold,
                    DeductionGold = product.DeductionGold,
                    TotalGold = product.TotalGold,
                    Price = Price(product.ProductId),
                    Sale = product.Status == ClientGoldSaleStatus.NothingToOpen ? MapGoldSale.NothingToOpen
                        : product.Status == ClientGoldSaleStatus.GoldCoversAll ? MapGoldSale.CoversAll
                        : MapGoldSale.Available
                };
            }

            // The newest refund (the list is oldest first): one calm line, not a list.
            if (_state.Refunds.Length > 0)
            {
                var refund = _state.Refunds[_state.Refunds.Length - 1];
                shop.Refund = new MapStoreRefund
                {
                    PackId = PackOf(refund.ProductId),
                    ClosedCities = refund.ClosedCityIds.Length,
                    OwedMinor = refund.OwedMinor,
                    OwedGold = refund.OwedGold
                };
            }

            MapPackPurchase.Collect(Under);
            // A pack that is here already is not still on its way, whatever became of the last answer.
            for (var i = Under.Count - 1; i >= 0; i--)
            {
                for (var j = 0; j < shop.Packs.Length; j++)
                {
                    if (shop.Packs[j].Owned && shop.Packs[j].ProductId == Under[i].ProductId)
                    {
                        Under.RemoveAt(i);
                        break;
                    }
                }
            }

            shop.Purchases = Under.ToArray();
            shop.MessageKey = MapPackPurchase.MessageKey;
            shop.MessageProductId = MapPackPurchase.MessageProductId;
        }

        static MapPack Pack(ClientStorePack pack)
        {
            var row = new MapPack
            {
                PackId = pack.PackId,
                ProductId = pack.ProductId,
                Featured = pack.Featured,
                BadgeId = pack.BadgeId,
                Price = Price(pack.ProductId),
                State = pack.Status == ClientStorePackStatus.Owned ? MapPackState.Owned
                    : pack.Status == ClientStorePackStatus.Refunded ? MapPackState.Refunded
                    : MapPackState.Available,
                Cities = new MapPackCity[pack.CityIds.Length]
            };
            if (pack.Owned != null)
            {
                row.Restored = pack.Owned.Restored;
                row.OpenCityCount = pack.Owned.OpenedCityIds.Length;
                row.BaseMinor = row.TotalMinor = pack.Owned.Minor;
                row.Gold = row.TotalGold = pack.Owned.Gold;
                for (var i = 0; i < pack.CityIds.Length; i++)
                {
                    var cityId = pack.CityIds[i];
                    row.Cities[i] = new MapPackCity(cityId,
                        Array.IndexOf(pack.Owned.OpenedCityIds, cityId) >= 0 ? MapPackCityOutcome.Open
                        : Array.IndexOf(pack.Owned.CreditedCityIds, cityId) >= 0 ? MapPackCityOutcome.Credit
                        : MapPackCityOutcome.AlreadyOpen);
                }

                return row;
            }

            var offer = pack.Offer;
            row.OpenCityCount = offer.OpenCityCount;
            row.BaseMinor = offer.BaseMinor;
            row.TotalMinor = offer.TotalMinor;
            row.Gold = offer.Gold;
            row.TotalGold = offer.TotalGold;
            row.DeductionMinor = offer.DeductionMinor;
            row.DeductionGold = offer.DeductionGold;
            for (var i = 0; i < offer.Cities.Length; i++)
            {
                var city = offer.Cities[i];
                row.Cities[i] = new MapPackCity(city.CityId,
                    city.Outcome == ClientStoreCityOutcome.Credit ? MapPackCityOutcome.Credit
                    : city.Outcome == ClientStoreCityOutcome.GoldReturn ? MapPackCityOutcome.GoldReturn
                    : MapPackCityOutcome.Open,
                    city.CreditMinor, city.GoldReturn);
            }

            return row;
        }

        static string Price(string productId)
        {
            return _front != null && _front.TryPrice(productId, out var price) && price != null ? price : "";
        }

        static string PackOf(string productId)
        {
            for (var i = 0; i < _state.Packs.Length; i++)
            {
                if (_state.Packs[i].ProductId == productId)
                    return _state.Packs[i].PackId;
            }

            return "";
        }
    }
}
