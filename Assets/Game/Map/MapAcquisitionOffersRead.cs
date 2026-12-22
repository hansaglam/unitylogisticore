using System;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Auth-gated getMyAcquisitionOffers → <see cref="MapShopStore"/>. Unlike the fleet read it is not asked for when
    /// the player signs in: the Shop page asks for it when it opens (<see cref="TryRefresh"/>), and every opening reads
    /// again so prices and eligibility are the server's latest. One read at a time; a failure shows the error block
    /// and the page's "Try again" asks once more (no retry loop).
    /// <para>
    /// Reading publishes nothing. When the read shows no offer of a kind that can still be bought (none yet, expired or
    /// bought), refreshMyAcquisitionOffers goes out once per opening and the offers are read again; what is put up, and
    /// whether anything is, the server decides.
    /// </para>
    /// </summary>
    public static class MapAcquisitionOffersRead
    {
        static ClientReadSession _session;
        static ClientCommandSession _commands;
        static ClientAcquisitionOffer[] _rows = new ClientAcquisitionOffer[0];
        static bool _mayAsk;
        static bool _queued;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static bool _inFlight;

        public static event Action Applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static bool InFlight => _inFlight;

        /// <summary>The server is putting offers up; nothing can be bought until they are read.</summary>
        public static bool Refreshing { get; private set; }

        /// <summary>The last read came through (so its rows, bought and expired ones too, can be trusted).</summary>
        public static bool ReadOk { get; private set; }

        /// <summary>The server's row for an offer in the last read, whatever its status.</summary>
        public static bool TryRow(string offerId, out ClientAcquisitionOffer row)
        {
            for (var i = 0; i < _rows.Length; i++)
            {
                if (_rows[i].OfferId == offerId)
                {
                    row = _rows[i];
                    return true;
                }
            }

            row = default;
            return false;
        }

        static void Forget()
        {
            _generation++;
            _inFlight = false;
            _queued = false;
            _mayAsk = false;
            Refreshing = false;
            ReadOk = false;
            _rows = new ClientAcquisitionOffer[0];
            MapShopStore.ClearTrusted();
        }

        /// <summary>True while the last read failed on the backend's read rate limit (READ_RATE_LIMITED).</summary>
        public static bool RateLimited { get; private set; }

        public static void ResetForTests()
        {
            RateLimited = false;
            Applied = null;
            _session = null;
            _commands = null;
            _status = default;
            _uid = "";
            Forget();
        }

        public static void BeginPlaySession()
        {
            Forget();
            Notify();
        }

        /// <summary>Keeps the session for the next read; reads nothing by itself.</summary>
        public static void HandleAuth(string uid, ClientBackendStatus status, ClientReadSession session, ClientCommandSession commands = null)
        {
            uid = uid ?? "";
            _status = status;
            _session = session;
            _commands = commands;
            if (ClientReadAuthorization.AllowsLiveReads(ClientJobsRuntime.Settings, status))
                MapShopStore.ClearOverride();
            if (string.IsNullOrEmpty(uid))
            {
                SignOut();
                return;
            }

            if (_uid != uid)
            {
                _uid = uid;
                Forget();
            }
        }

        public static void SignOut()
        {
            RateLimited = false;
            _uid = "";
            _session = null;
            _commands = null;
            Forget();
            Notify();
        }

        /// <summary>
        /// The Shop page opened, "Try again", or an offer was just bought or has expired: reads, and may ask the server
        /// for missing offers once.
        /// </summary>
        public static void OpenShop()
        {
            _mayAsk = true;
            RequestTrustedRefresh();
        }

        /// <summary>One read after now: a read already on its way is followed by one more.</summary>
        internal static void RequestTrustedRefresh()
        {
            if (_inFlight)
                _queued = true;
            else
                TryRefresh();
        }

        /// <summary>Reads the offers once.</summary>
        public static void TryRefresh()
        {
            if (string.IsNullOrEmpty(_uid) || _session == null || _inFlight || !_session.HasInvoker)
                return;

            var gate = ClientConnectionGate.Inspect(_status, true, ClientReadAuthorization.IsApproved(_status));
            if (gate == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return;
            }

            if (gate != ClientCallableFault.None && gate != ClientCallableFault.ServerUnavailable)
                return;
            if (_status.Phase == ClientBackendPhase.Starting)
                return;

            var gen = _generation;
            _inFlight = true;
            if (MapShopStore.Current.Status != MapShopStatus.Ready && MapShopStore.Current.Status != MapShopStatus.Empty)
                MapShopStore.TryApplyTrusted(MapShopSnapshot.Loading());
            Notify();

            _session.ReadAsync(
                ClientCallableCatalog.GetMyAcquisitionOffers,
                _status,
                true,
                ClientValue.ReadRequest(),
                outcome => Complete(gen, outcome));
        }

        static void Complete(int gen, ClientReadOutcome outcome)
        {
            if (gen != _generation)
                return;

            _inFlight = false;
            if (_queued)
            {
                _queued = false;
                TryRefresh();
                if (_inFlight)
                    return;
            }

            ReadOk = false;
            RateLimited = !outcome.Ok && outcome.Fault == ClientCallableFault.RateLimited;
            if (!outcome.Ok)
            {
                ApplyFault(outcome.Fault);
                Notify();
                return;
            }

            if (ClientReadParser.TryAcquisitionOffers(outcome.Envelope.Result, out var page))
            {
                ReadOk = true;
                _rows = page.Items;
                var shop = MapShopSnapshot.FromRead(page);
                var may = _mayAsk;
                _mayAsk = false;
                var ask = may && Missing(shop) && AskServer();
                if (_inFlight)
                    return;
                MapShopStore.TryApplyTrusted(ask && Refreshing && shop.Offers.Length == 0 ? MapShopSnapshot.Loading() : shop);
            }
            else
            {
                MapShopStore.TryApplyTrusted(MapShopSnapshot.Error());
            }

            Notify();
        }

        /// <summary>A kind the shop sells has no offer that can still be bought.</summary>
        static bool Missing(MapShopSnapshot shop)
        {
            var truck = false;
            var driver = false;
            for (var i = 0; i < shop.Offers.Length; i++)
            {
                truck |= shop.Offers[i].WithDriver;
                driver |= shop.Offers[i].CommandKind == MapShopOffer.KindDriver;
            }

            return !truck || !driver;
        }

        /// <summary>One refreshMyAcquisitionOffers without content, once per opening; never sent again by itself.</summary>
        static bool AskServer()
        {
            if (_commands == null || Refreshing)
                return false;
            var gen = _generation;
            Refreshing = true;
            _commands.ExecuteAsync(
                ClientCallableCatalog.RefreshMyAcquisitionOffers,
                _status,
                true,
                ClientValue.CommandRequest(ClientValue.NewIdempotencyKey(), new System.Collections.Generic.Dictionary<string, object>()),
                outcome => Asked(gen, outcome));
            return true;
        }

        static void Asked(int gen, ClientCommandOutcome outcome)
        {
            if (gen != _generation)
                return;
            Refreshing = false;
            if (outcome.Ok)
            {
                RequestTrustedRefresh();
                Notify();
                return;
            }

            // Not answered: what was read stays. With nothing to show the player gets "Try again", except where commands are off.
            if (MapShopStore.Current.Status == MapShopStatus.Loading)
                MapShopStore.TryApplyTrusted(outcome.Fault == ClientCallableFault.ConnectionHold
                    ? new MapShopSnapshot(MapShopStatus.Empty, null, false)
                    : MapShopSnapshot.Error());
            Notify();
        }

        static void ApplyFault(ClientCallableFault fault)
        {
            if (fault == ClientCallableFault.DuplicateInFlight)
                return;
            if (fault == ClientCallableFault.MissingAuth)
            {
                SignOut();
                return;
            }

            if (fault == ClientCallableFault.ConnectionHold
                || fault == ClientCallableFault.TransportDisabled
                || fault == ClientCallableFault.Unconfigured
                || fault == ClientCallableFault.Refused)
            {
                MapShopStore.ClearTrusted();
                return;
            }

            MapShopStore.TryApplyTrusted(MapShopSnapshot.Error());
        }

        static void Notify()
        {
            var handler = Applied;
            if (handler != null)
                handler();
        }
    }
}
