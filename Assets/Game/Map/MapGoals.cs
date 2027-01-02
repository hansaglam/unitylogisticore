using System;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.UI;

namespace LogistiCore.Map
{
    public enum MapGoalKind
    {
        None = 0,
        FirstDelivery,
        FirstStaff,
        Truck,
        Ramp,
        City,
        ColdRoom,

        /// <summary>Everything on the list is owned: the next company level.</summary>
        NextLevel,

        /// <summary>A daily reward waits on the Company screen (2 Jan 2027); it goes before everything to buy or build.</summary>
        Daily
    }

    /// <summary>The server's terms for the thing a goal is about; empty while they are not read.</summary>
    public struct MapGoalTerms
    {
        public string PriceMinor;
        public string Currency;
        public int Scale;

        /// <summary>0 when the server named none.</summary>
        public int RequiredLevel;

        /// <summary>The facility is building it now.</summary>
        public bool Building;
    }

    /// <summary>
    /// What the goal list looks at, copied from the reads the game already makes. A "known" flag is false while its read
    /// is not in: the list then waits instead of guessing.
    /// </summary>
    public struct MapGoalFacts
    {
        public string CompanyId;
        public bool DeliveriesKnown;
        public bool Delivered;
        /// <summary>Today's login reward waits, and how many finished quests' rewards do (<see cref="DailyWaiting"/>).</summary>
        public bool DailyLogin;
        public int DailyQuests;
        public bool StaffKnown;
        public bool HasStaff;
        public MapGoalTerms StaffTerms;
        public bool TrucksKnown;
        public int Trucks;
        public MapGoalTerms TruckTerms;

        /// <summary>The second truck is a gift at this level (FLEET_CONTRACT "İkinci tır hediyesi"); 0 when none is to come.</summary>
        public int GiftLevel;
        public bool FacilityKnown;
        public int Ramps;
        public bool RampsFull;
        public MapGoalTerms RampTerms;
        public bool ColdRoom;
        public MapGoalTerms ColdRoomTerms;
        public bool CitiesKnown;

        /// <summary>A city was opened beyond the ones the company started with (or none is left to open).</summary>
        public bool CityOpened;
        public string CityId;
        public MapGoalTerms CityTerms;

        public bool EconomyKnown;
        public string BalanceMinor;
        public string Currency;
        public int Scale;
        public int Level;
        public int Xp;

        /// <summary>The server's level band; <see cref="ClientEconomyState.NoThreshold"/> when it sent none.</summary>
        public int LevelFloorXp;
        public int NextLevelXp;
        public bool AtMaxLevel;
    }

    /// <summary>One goal as the card shows it. Two goals are the same when every shown value is.</summary>
    public struct MapGoal : IEquatable<MapGoal>
    {
        public MapGoalKind Kind;

        /// <summary>The truck's or ramp's number (2 = the second truck); for <see cref="MapGoalKind.Daily"/> 0 = the login reward, 1 = a quest's.</summary>
        public int Ordinal;
        public string CityId;

        /// <summary>More than 0: the level to reach first (or, for <see cref="MapGoalKind.NextLevel"/>, the next one).</summary>
        public int Level;
        public bool Building;

        /// <summary>The level brings the second truck as a gift.</summary>
        public bool Gift;

        /// <summary>The balance and the price, both the server's; empty when one is not known.</summary>
        public string HaveMinor;
        public string NeedMinor;
        public string Currency;
        public int Scale;

        public bool HasXp;
        public int Xp;
        public int NextXp;

        /// <summary>0..1 for the thin line; negative: no line.</summary>
        public float Progress;

        public bool IsNone => Kind == MapGoalKind.None;
        public bool HasMoney => !string.IsNullOrEmpty(NeedMinor);

        /// <summary>The same thing to do, whatever its numbers say.</summary>
        public bool SameTarget(MapGoal other)
        {
            return Kind == other.Kind && Ordinal == other.Ordinal && Level == other.Level && Gift == other.Gift && CityId == other.CityId;
        }

        public bool Equals(MapGoal other)
        {
            return SameTarget(other) && Building == other.Building && HaveMinor == other.HaveMinor && NeedMinor == other.NeedMinor
                && Currency == other.Currency && Scale == other.Scale && HasXp == other.HasXp && Xp == other.Xp && NextXp == other.NextXp;
        }

        public override bool Equals(object obj) => obj is MapGoal other && Equals(other);
        public override int GetHashCode() => ((int)Kind * 397) ^ (Ordinal * 31) ^ Level;
    }

    /// <summary>
    /// The "Next goal" list (owner, 23 Dec): one goal at a time, in the owner's order, things already owned are skipped.
    /// It only points the way: no reward, no command, no read of its own. Every number is the server's; a price or level
    /// that is not known gives a goal without numbers.
    /// </summary>
    public static class MapGoals
    {
        public const int StartRamps = 2;
        public const int MaxRamps = 5;
        public const int MaxTrucks = 4;

        /// <summary>Tests and pictures give their own facts; null reads the game's.</summary>
        internal static Func<MapGoalFacts> FactsForTests;

        public static MapGoal Next(in MapGoalFacts f)
        {
            if (!f.DeliveriesKnown)
                return default;
            if (!f.Delivered)
                return new MapGoal { Kind = MapGoalKind.FirstDelivery, Progress = -1f };
            if (f.DailyLogin || f.DailyQuests > 0)
                return new MapGoal { Kind = MapGoalKind.Daily, Ordinal = f.DailyLogin ? 0 : 1, Progress = -1f };
            if (!f.StaffKnown)
                return default;
            if (!f.HasStaff)
                return Buy(f, MapGoalKind.FirstStaff, 0, null, f.StaffTerms);
            if (!f.TrucksKnown)
                return default;
            // A gift that waits has its own card: the list goes on with the next thing.
            if (f.Trucks < 2 && (f.GiftLevel <= 0 || !f.EconomyKnown || f.Level < f.GiftLevel))
                return f.GiftLevel > 0 && f.EconomyKnown ? Reach(f, MapGoalKind.Truck, 2, "") : Buy(f, MapGoalKind.Truck, 2, "", f.TruckTerms);
            if (!f.FacilityKnown)
                return default;
            if (f.Ramps <= StartRamps && !f.RampsFull)
                return Buy(f, MapGoalKind.Ramp, StartRamps + 1, "", f.RampTerms);
            if (!f.CitiesKnown)
                return default;
            if (!f.CityOpened)
                return Buy(f, MapGoalKind.City, 0, f.CityId, f.CityTerms);
            if (f.Trucks < MaxTrucks)
                return Buy(f, MapGoalKind.Truck, f.Trucks + 1, "", f.TruckTerms);
            if (!f.ColdRoom)
                return Buy(f, MapGoalKind.ColdRoom, 0, "", f.ColdRoomTerms);
            if (f.Ramps < MaxRamps && !f.RampsFull)
                return Buy(f, MapGoalKind.Ramp, f.Ramps + 1, "", f.RampTerms);
            if (!f.EconomyKnown || f.AtMaxLevel)
                return default;
            return Reach(f, MapGoalKind.NextLevel, 0, "");
        }

        /// <summary>True when the facts say the player did what <paramref name="goal"/> asked for.</summary>
        public static bool Done(in MapGoal goal, in MapGoalFacts f)
        {
            if (goal.Level > 0)
                return f.EconomyKnown && f.Level >= goal.Level;
            switch (goal.Kind)
            {
                case MapGoalKind.FirstDelivery:
                    return f.DeliveriesKnown && f.Delivered;
                case MapGoalKind.FirstStaff:
                    return f.StaffKnown && f.HasStaff;
                case MapGoalKind.Truck:
                    return f.TrucksKnown && f.Trucks >= goal.Ordinal;
                case MapGoalKind.Ramp:
                    return f.FacilityKnown && f.Ramps >= goal.Ordinal;
                case MapGoalKind.City:
                    return f.CitiesKnown && f.CityOpened;
                case MapGoalKind.ColdRoom:
                    return f.FacilityKnown && f.ColdRoom;
                default:
                    return false;
            }
        }

        static MapGoal Buy(in MapGoalFacts f, MapGoalKind kind, int ordinal, string cityId, in MapGoalTerms terms)
        {
            if (!terms.Building && f.EconomyKnown && terms.RequiredLevel > f.Level && !f.AtMaxLevel)
                return Reach(f, kind, ordinal, cityId);
            var goal = new MapGoal { Kind = kind, Ordinal = ordinal, CityId = cityId, Building = terms.Building, Progress = -1f };
            if (terms.Building || !f.EconomyKnown || f.Currency != terms.Currency || f.Scale != terms.Scale
                || !MapDeliveryResult.TryAmount(f.BalanceMinor, f.Scale, out var have)
                || !MapDeliveryResult.TryAmount(terms.PriceMinor, terms.Scale, out var need) || need <= 0m)
                return goal;
            goal.HaveMinor = f.BalanceMinor;
            goal.NeedMinor = terms.PriceMinor;
            goal.Currency = terms.Currency;
            goal.Scale = terms.Scale;
            goal.Progress = have >= need ? 1f : (float)(have / need);
            return goal;
        }

        /// <summary>The next level, one step at a time: the server's band is always the next level's.</summary>
        static MapGoal Reach(in MapGoalFacts f, MapGoalKind kind, int ordinal, string cityId)
        {
            var goal = new MapGoal { Kind = kind, Ordinal = ordinal, CityId = cityId, Level = f.Level + 1, Progress = -1f };
            goal.Gift = f.Trucks < 2 && f.GiftLevel == goal.Level;
            if (f.LevelFloorXp < 0 || f.NextLevelXp <= f.LevelFloorXp)
                return goal;
            goal.HasXp = true;
            goal.Xp = f.Xp;
            goal.NextXp = f.NextLevelXp;
            var share = (f.Xp - f.LevelFloorXp) / (float)(f.NextLevelXp - f.LevelFloorXp);
            goal.Progress = share < 0f ? 0f : share > 1f ? 1f : share;
            return goal;
        }

        /// <summary>The facts as the game knows them now: the stores the other screens already fill, or the demo's.</summary>
        internal static MapGoalFacts Read(bool demo)
        {
            if (FactsForTests != null)
                return FactsForTests();
            var f = new MapGoalFacts();
            var economy = demo ? MapTopHud.DemoEconomy : MapCompanyStore.Economy;
            f.EconomyKnown = (demo || MapCompanyStore.HasTrusted) && economy.EconomyReady && economy.HasBalance;
            f.CompanyId = economy.CompanyId ?? "";
            f.BalanceMinor = economy.Balance;
            f.Currency = economy.Currency;
            f.Scale = economy.Scale;
            f.Level = economy.Level;
            f.Xp = economy.Xp;
            f.LevelFloorXp = economy.HasLevelBand ? economy.LevelFloorXp : ClientEconomyState.NoThreshold;
            f.NextLevelXp = economy.HasLevelBand ? economy.NextLevelXp : ClientEconomyState.NoThreshold;
            f.AtMaxLevel = economy.AtMaxLevel;

            if (demo)
            {
                f.DeliveriesKnown = true;
                f.Delivered = MapDispatchDemo.CollectedCount > 0;
                f.StaffKnown = true;
                f.HasStaff = LogistiCore.UI.FacilityDemoStaffSource.Hired > 0;
                f.TrucksKnown = true;
                f.Trucks = MapDispatchDemo.OwnTrucks + MapShopDemo.TrucksBought;
                f.CitiesKnown = true;
                f.CityOpened = true;
                ReadShop(MapShopDemo.Shop(), ref f);
                ReadFacility(MapFacilityWarehouseRead.DemoState, ref f);
                if (!f.FacilityKnown)
                    DemoFacility(ref f);
                return f;
            }

            var road = MapRoadDeliveryStore.Current;
            f.Delivered = road.Completed != null && road.Completed.Length > 0;
            f.DeliveriesKnown = f.Delivered || road.Status == MapRoadDeliveryStatus.Ready || road.Status == MapRoadDeliveryStatus.Empty;
            var earnings = OfflineEarnings.Current;
            f.StaffKnown = earnings != null && earnings.Ready;
            f.HasStaff = f.StaffKnown && earnings.HasStaff;
            if (f.StaffKnown)
            {
                f.StaffTerms = new MapGoalTerms
                {
                    PriceMinor = earnings.HirePriceMinor,
                    Currency = earnings.Currency,
                    Scale = earnings.Scale,
                    RequiredLevel = earnings.HireLevel
                };
            }

            var fleet = MapFleetStore.Current;
            f.TrucksKnown = fleet.Status == MapFleetStatus.Ready || fleet.Status == MapFleetStatus.Empty;
            for (var i = 0; f.TrucksKnown && i < fleet.Assets.Length; i++)
            {
                if (fleet.Assets[i].Kind == MapFleetKind.Truck)
                    f.Trucks++;
            }

            f.GiftLevel = TeamGift.ComingLevel;
            f.DailyLogin = DailyWaiting.Login;
            f.DailyQuests = DailyWaiting.Quests;
            ReadShop(MapShopStore.Current, ref f);
            ReadFacility(MapFacilityWarehouseRead.State, ref f);
            ReadCities(MapCityStore.Current, ref f);
            return f;
        }

        static void ReadShop(MapShopSnapshot shop, ref MapGoalFacts f)
        {
            if (shop.Status != MapShopStatus.Ready || shop.Offers == null)
                return;
            for (var i = 0; i < shop.Offers.Length; i++)
            {
                if (!shop.Offers[i].WithDriver && shop.Offers[i].Kind != MapFleetKind.Truck)
                    continue;
                f.TruckTerms = new MapGoalTerms
                {
                    PriceMinor = shop.Offers[i].Price,
                    Currency = shop.Offers[i].Currency,
                    Scale = shop.Offers[i].Scale,
                    RequiredLevel = shop.Offers[i].RequiredLevel
                };
                return;
            }
        }

        internal static void ReadFacility(ClientFacilityState state, ref MapGoalFacts f)
        {
            if (state == null || !state.FacilityReady)
                return;
            f.FacilityKnown = true;
            f.Ramps = state.Capacity.LoadingDocks;
            f.ColdRoom = state.Capacity.ColdRoom;
            f.RampTerms = Terms(state, ClientFacilityVocabulary.ExtraRamp, out f.RampsFull);
            f.ColdRoomTerms = Terms(state, ClientFacilityVocabulary.ColdRoom, out _);
        }

        static MapGoalTerms Terms(ClientFacilityState state, string type, out bool full)
        {
            var terms = new MapGoalTerms { Currency = state.Currency, Scale = state.Scale };
            full = false;
            if (state.Construction.Active && state.TryGetStructure(state.Construction.StructureId, out var structure))
                terms.Building = structure.StructureType == type;
            if (!state.TryGetNextBuild(type, out var next))
                return terms;
            full = next.LimitReached && !terms.Building;
            if (next.HasNext)
            {
                terms.PriceMinor = next.Price;
                terms.RequiredLevel = next.RequiredLevel;
            }

            return terms;
        }

        /// <summary>The demo's facility before it was ever opened: its own catalog's first tiers.</summary>
        static void DemoFacility(ref MapGoalFacts f)
        {
            f.FacilityKnown = true;
            f.Ramps = StartRamps;
            f.RampTerms = DemoTier(FacilityDemoBuildBackend.RampTiers[0]);
            f.ColdRoomTerms = DemoTier(FacilityDemoBuildBackend.ColdRoomTier);
        }

        static MapGoalTerms DemoTier(FacilityDemoBuildBackend.DemoTier tier)
        {
            return new MapGoalTerms
            {
                PriceMinor = tier.PriceMinor.ToString(CultureInfo.InvariantCulture),
                Currency = FacilityDemoBuildBackend.Currency,
                Scale = FacilityDemoBuildBackend.Scale,
                RequiredLevel = tier.RequiredLevel
            };
        }

        /// <summary>The city to point at: of the closed ones, the lowest level the server asks for, then its lowest price.</summary>
        internal static void ReadCities(MapCitySnapshot cities, ref MapGoalFacts f)
        {
            if (!cities.HasHeadquarters)
                return;
            f.CitiesKnown = true;
            var state = cities.State;
            var best = -1;
            for (var i = 0; i < state.Count; i++)
            {
                var city = state.At(i);
                if (city.Open)
                {
                    // Start cities, the headquarters and its free neighbours were given, not opened by the player.
                    if (!city.IsStartCity && !city.FreeNeighbour && !cities.IsHeadquarters(city.CityId))
                        f.CityOpened = true;
                    continue;
                }

                if (city.HasPrice && (best < 0 || Before(city, state.At(best))))
                    best = i;
            }

            if (best < 0)
            {
                f.CityOpened = true;
                return;
            }

            var pick = state.At(best);
            f.CityId = pick.CityId;
            f.CityTerms = new MapGoalTerms
            {
                PriceMinor = pick.PriceMinor,
                Currency = state.Currency,
                Scale = state.Scale,
                RequiredLevel = pick.RequiredLevel
            };
        }

        static bool Before(ClientCityTerms a, ClientCityTerms b)
        {
            if (a.RequiredLevel != b.RequiredLevel)
                return a.RequiredLevel < b.RequiredLevel;
            // Minor units as plain digits: the shorter is the smaller.
            return a.PriceMinor.Length != b.PriceMinor.Length
                ? a.PriceMinor.Length < b.PriceMinor.Length
                : string.CompareOrdinal(a.PriceMinor, b.PriceMinor) < 0;
        }
    }
}
