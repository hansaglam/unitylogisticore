using System;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    public enum MapCityStateStatus
    {
        Unconfigured = 0,
        Loading = 1,
        Ready = 2,
        Error = 3
    }

    /// <summary>
    /// What the map, the city panel and the headquarters screen read about cities (CITY_UNLOCK_CONTRACT §7): the
    /// headquarters, which cities are open, and each closed city's price and level gate. The backend's values only;
    /// nothing here is computed. City ids may be old or İ2 ids (<see cref="MapCities.Canonical"/>).
    /// </summary>
    public readonly struct MapCitySnapshot
    {
        public MapCitySnapshot(MapCityStateStatus status, ClientCityState state, bool synthetic)
        {
            Status = state != null ? status : (status == MapCityStateStatus.Ready ? MapCityStateStatus.Error : status);
            State = Status == MapCityStateStatus.Ready ? state : null;
            Synthetic = synthetic;
        }

        public MapCityStateStatus Status { get; }

        /// <summary>The parsed read when <see cref="Status"/> is Ready; otherwise null.</summary>
        public ClientCityState State { get; }

        /// <summary>A fixture or demo snapshot: shown, never a reason to send a command.</summary>
        public bool Synthetic { get; }

        public bool Ready => Status == MapCityStateStatus.Ready;
        public bool HasHeadquarters => Ready && State.HasHeadquarters;
        public string HeadquartersCityId => HasHeadquarters ? State.HeadquartersCityId : "";
        public string Currency => Ready ? State.Currency : "";
        public int Scale => Ready ? State.Scale : 0;

        public bool TryGet(string cityId, out ClientCityTerms terms)
        {
            terms = default;
            return Ready && State.TryGet(MapCities.Canonical(cityId), out terms);
        }

        /// <summary>True when the read says the city is open. Unknown (not Ready, not listed) is not open.</summary>
        public bool IsOpen(string cityId)
        {
            return TryGet(cityId, out var terms) && terms.Open;
        }

        /// <summary>True when the city is the player's headquarters (old and İ2 ids match).</summary>
        public bool IsHeadquarters(string cityId)
        {
            return HasHeadquarters && MapCities.Same(State.HeadquartersCityId, cityId);
        }

        public static MapCitySnapshot Unconfigured()
        {
            return new MapCitySnapshot(MapCityStateStatus.Unconfigured, null, false);
        }

        /// <summary>A synthetic snapshot for fixtures, tests and the demo.</summary>
        public static MapCitySnapshot Fixture(ClientCityState state)
        {
            return new MapCitySnapshot(MapCityStateStatus.Ready, state, true);
        }
    }

    /// <summary>
    /// The one city state the client keeps: the trusted getMyCityState (MapCityStateRead), or an editor/development
    /// override for fixtures. Commands never change it; after a command the read is asked again.
    /// </summary>
    public static class MapCityStore
    {
        /// <summary>
        /// The city the game treats as home while the read has no headquarters (signed out, not loaded yet, a player
        /// who has not chosen, an older backend): Ankara, where everyone started before v2.0 (Ş11).
        /// </summary>
        public const string FallbackHeadquartersCityId = "tr-06-ankara";

        static bool _hasOverride;
        static MapCitySnapshot _override;
        static MapCityStateStatus _status;
        static ClientCityState _trusted;
        static int _version;

        /// <summary>Raised on the main thread whenever <see cref="Current"/> may have changed.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Changed = null;
            _hasOverride = false;
            _override = default;
            _status = MapCityStateStatus.Unconfigured;
            _trusted = null;
            _version++;
        }

        public static MapCitySnapshot Current
        {
            get
            {
                if (_hasOverride)
                    return _override;
                return new MapCitySnapshot(_status, _trusted, false);
            }
        }

        /// <summary>Grows on every change, so a view can tell cheaply whether it has to present again.</summary>
        public static int Version => _version;

        public static bool HasOverride => _hasOverride;

        /// <summary>The headquarters from the read, or <see cref="FallbackHeadquartersCityId"/> when it has none.</summary>
        public static string HeadquartersOrFallback
        {
            get
            {
                var current = Current;
                return current.HasHeadquarters ? MapCities.Canonical(current.HeadquartersCityId) : FallbackHeadquartersCityId;
            }
        }

        public static void Override(MapCitySnapshot snapshot)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!snapshot.Synthetic)
                return;
            _override = snapshot;
            _hasOverride = true;
            Bump();
#endif
        }

        public static void ClearOverride()
        {
            if (!_hasOverride)
                return;
            _hasOverride = false;
            _override = default;
            Bump();
        }

        /// <summary>A read went out and nothing trusted is loaded yet: Loading. A loaded state stays shown.</summary>
        public static void MarkLoading()
        {
            if (_trusted != null || _status == MapCityStateStatus.Loading)
                return;
            _status = MapCityStateStatus.Loading;
            Bump();
        }

        /// <summary>The read failed: Error, unless a trusted state is already loaded (it stays shown).</summary>
        public static void MarkError()
        {
            if (_trusted != null)
                return;
            _status = MapCityStateStatus.Error;
            Bump();
        }

        public static bool TryApplyTrusted(ClientCityState state)
        {
            if (state == null)
                return false;
            _trusted = state;
            _status = MapCityStateStatus.Ready;
            Bump();
            return true;
        }

        public static void ClearTrusted()
        {
            if (_trusted == null && _status == MapCityStateStatus.Unconfigured)
                return;
            _trusted = null;
            _status = MapCityStateStatus.Unconfigured;
            Bump();
        }

        static void Bump()
        {
            _version++;
            Changed?.Invoke();
        }
    }
}
