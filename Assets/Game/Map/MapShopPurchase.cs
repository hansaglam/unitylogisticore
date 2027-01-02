using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>A purchase the server confirmed: what the celebration shows. Plate and name are the fleet's; empty when it could not be read.</summary>
    public readonly struct MapShopReceipt
    {
        public MapShopReceipt(string truckId, string driverId, string plate, string driverName, string plateCountry = "")
        {
            PlateCountry = plateCountry ?? "";
            TruckId = truckId ?? "";
            DriverId = driverId ?? "";
            Plate = plate ?? "";
            DriverName = driverName ?? "";
        }

        public string TruckId { get; }
        public string DriverId { get; }
        public string Plate { get; }
        public string PlateCountry { get; }
        public string DriverName { get; }
        public bool WithTruck => TruckId.Length > 0;
    }

    /// <summary>
    /// Buying a shop offer: the confirmed tap sends one command with only the <c>offerId</c>; nothing is ever sent again
    /// by itself and no price or level is worked out here.
    /// <para>
    /// The celebration waits for the fleet read, so it shows the server's plate and driver name. Without an answer the
    /// offers and the fleet are read once and decide: the offer is bought there, then the purchase is shown; it is not,
    /// then the button comes back and the player's next tap carries the same idempotency key, so it can never pay twice.
    /// </para>
    /// </summary>
    public static class MapShopPurchase
    {
        enum Step { Idle, Sending, Checking, Naming }

        // The key of an attempt whose answer never came, kept for the player's next tap on the same offer.
        static readonly Dictionary<string, string> Keys = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly HashSet<string> Before = new HashSet<string>(StringComparer.Ordinal);

        static ClientCommandSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static Step _step;
        static MapShopOffer _target;
        static ClientPurchase _bought;
        static string _refusal = "";
        static string _messageFor = "";
        static string _messageKey = "";
        static bool _hasReceipt;
        static MapShopReceipt _receipt;

        public static event Action Changed;

        /// <summary>The server confirmed a purchase: the balance is about to drop.</summary>
        public static event Action Completed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static void ResetForTests()
        {
            Changed = null;
            Completed = null;
            _session = null;
            _status = default;
            _uid = "";
            Commands = 0;
            MapShopDemo.Reset();
            Forget();
            Listen();
        }

        static void Listen()
        {
            MapFleetStateRead.Applied -= ReadsApplied;
            MapFleetStateRead.Applied += ReadsApplied;
            MapAcquisitionOffersRead.Applied -= ReadsApplied;
            MapAcquisitionOffersRead.Applied += ReadsApplied;
        }

        /// <summary>Grows with every change, so the screen knows when to build again.</summary>
        public static int Version { get; private set; }

        /// <summary>Real purchase commands handed to the session (tests count them; the demo adds none).</summary>
        internal static int Commands { get; private set; }

        public static bool Busy => _step != Step.Idle;

        /// <summary>The button's text while busy: "Sending…", or "Checking…" while the reads decide a lost answer.</summary>
        public static string BusyKey => _step == Step.Checking ? OpsContent.ClaimChecking : OpsContent.RouteSending;

        /// <summary>Why the last try for this offer gave nothing; empty otherwise.</summary>
        public static string MessageFor(string offerId)
        {
            return !string.IsNullOrEmpty(offerId) && _messageFor == offerId ? _messageKey : "";
        }

        /// <summary>A confirmed purchase the player has not closed yet.</summary>
        public static bool TryReceipt(out MapShopReceipt receipt)
        {
            receipt = _receipt;
            return _hasReceipt;
        }

        public static void Dismiss()
        {
            _hasReceipt = false;
            _receipt = default;
            Notify();
        }

        public static void ClearMessage()
        {
            _messageFor = "";
            _messageKey = "";
        }

        public static void BeginPlaySession()
        {
            Listen();
            Forget();
            Notify();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status, ClientCommandSession session)
        {
            uid = uid ?? "";
            if (uid.Length == 0)
            {
                SignOut();
                return;
            }

            Listen();
            _status = status;
            _session = session;
            if (_uid == uid)
                return;
            _uid = uid;
            Forget();
            Notify();
        }

        public static void SignOut()
        {
            _uid = "";
            _session = null;
            Forget();
            Notify();
        }

        static void Forget()
        {
            _generation++;
            _step = Step.Idle;
            _target = default;
            _bought = default;
            _refusal = "";
            _messageFor = "";
            _messageKey = "";
            _hasReceipt = false;
            _receipt = default;
            Keys.Clear();
            Before.Clear();
        }

        /// <summary>The kinds the shop can send a purchase for.</summary>
        public static bool Sells(string kind)
        {
            return kind == MapShopOffer.KindTruckWithDriver || kind == MapShopOffer.KindDriver;
        }

        /// <summary>The player confirmed. True when the one command went out (or the demo sold it).</summary>
        public static bool TryBuy(MapShopOffer offer)
        {
            if (Busy || _hasReceipt || !offer.Eligible || !Sells(offer.CommandKind) || MapAcquisitionOffersRead.Refreshing)
                return false;
            ClearMessage();
            if (MapShopDemo.Showing)
            {
                if (!MapShopDemo.TryBuy(offer.OfferId, out var sample))
                    return false;
                Celebrate(sample);
                return true;
            }

            if (_session == null || _uid.Length == 0)
                return false;
            if (!Keys.TryGetValue(offer.OfferId, out var key))
                Keys[offer.OfferId] = key = ClientValue.NewIdempotencyKey();
            Before.Clear();
            var fleet = MapFleetStore.Current.Assets;
            for (var i = 0; fleet != null && i < fleet.Length; i++)
                Before.Add(fleet[i].AssetId);
            _target = offer;
            _bought = default;
            _refusal = "";
            _step = Step.Sending;
            Notify();
            var gen = _generation;
            Commands++;
            _session.ExecuteAsync(
                offer.CommandKind,
                _status,
                true,
                ClientValue.CommandRequest(key, ClientValue.PurchasePayload(offer.OfferId)),
                outcome => Answer(gen, outcome));
            return true;
        }

        static void Answer(int gen, ClientCommandOutcome outcome)
        {
            if (gen != _generation)
                return;
            if (outcome.Ok && ClientPurchase.TryParse(_target.CommandKind, outcome.Envelope.Result, out var bought) && bought.OfferId == _target.OfferId)
            {
                _bought = bought;
                Name();
                return;
            }

            // Refused before it left the device: nothing to look up.
            if (!outcome.Ok && NotSent(outcome.Fault))
            {
                Release(outcome.Fault == ClientCallableFault.ConnectionHold ? OpsContent.ErrorLiveHold : OpsContent.ClaimLost);
                return;
            }

            // No answer, an unreadable one or a refusal: the server's offers and fleet decide what the player sees.
            _refusal = outcome.DetailsCode;
            // The step changes after both reads are asked for, so neither alone can decide on the other's old rows.
            MapAcquisitionOffersRead.RequestTrustedRefresh();
            MapFleetStateRead.RequestTrustedRefresh();
            _step = Step.Checking;
            ReadsApplied();
            Notify();
        }

        static bool NotSent(ClientCallableFault fault)
        {
            return fault == ClientCallableFault.ConnectionHold
                || fault == ClientCallableFault.Unconfigured
                || fault == ClientCallableFault.Refused
                || fault == ClientCallableFault.TransportDisabled
                || fault == ClientCallableFault.DuplicateInFlight
                || fault == ClientCallableFault.MissingAuth;
        }

        /// <summary>Bought: the fleet is read for the plate and the name before anything is shown.</summary>
        static void Name()
        {
            _step = Step.Naming;
            Keys.Remove(_target.OfferId);
            MapFleetStateRead.RequestTrustedRefresh();
            // The backend adds the new truck's jobs to the open list (CONTRACT_CONTRACT "Yeni tır, açık havuz").
            if (_target.WithDriver)
                MapJobsContractsRead.RequestTrustedRefresh();
            ReadsApplied();
            Notify();
        }

        static void ReadsApplied()
        {
            if (_step == Step.Naming && !MapFleetStateRead.InFlight)
                Finish();
            else if (_step == Step.Checking && !MapFleetStateRead.InFlight && !MapAcquisitionOffersRead.InFlight && !MapAcquisitionOffersRead.Refreshing)
                Decide();
        }

        static void Decide()
        {
            var known = MapAcquisitionOffersRead.ReadOk && MapAcquisitionOffersRead.TryRow(_target.OfferId, out _);
            MapAcquisitionOffersRead.TryRow(_target.OfferId, out var row);
            // The server refuses a second purchase of a consumed offer with its own code; without one the lost command bought it.
            if (known && row.Status == "consumed" && _refusal != "OFFER_CONSUMED")
            {
                Keys.Remove(_target.OfferId);
                _bought = new ClientPurchase(_target.OfferId, _target.WithDriver ? NewAsset(MapFleetKind.Truck) : "", NewAsset(MapFleetKind.Driver));
                Finish();
                return;
            }

            var reason = known && _refusal.Length == 0 ? row.Expired ? "OFFER_EXPIRED" : row.IneligibilityCode : _refusal;
            switch (reason)
            {
                case MapShopOffer.CodeFunds:
                    Release(OpsContent.ShopFundsMessage);
                    break;
                case "OFFER_EXPIRED":
                    Release(OpsContent.ShopExpiredMessage);
                    MapAcquisitionOffersRead.OpenShop();
                    break;
                case "OFFER_CONSUMED":
                    Release(OpsContent.ShopConsumedMessage);
                    MapAcquisitionOffersRead.OpenShop();
                    break;
                case MapShopOffer.CodeStarterPending:
                    Release(OpsContent.ShopStarterPending);
                    break;
                case MapShopOffer.CodeLevel:
                case "ACQUISITION_INELIGIBLE":
                    Release(OpsContent.ShopUnavailable);
                    MapAcquisitionOffersRead.OpenShop();
                    break;
                default:
                    Release(OpsContent.ClaimLost);
                    break;
            }
        }

        /// <summary>What the fleet has now and had not before the tap; empty when the fleet was not known then.</summary>
        static string NewAsset(MapFleetKind kind)
        {
            if (Before.Count == 0)
                return "";
            var assets = MapFleetStore.Current.Assets;
            for (var i = 0; assets != null && i < assets.Length; i++)
            {
                if (assets[i].Kind == kind && !Before.Contains(assets[i].AssetId))
                    return assets[i].AssetId;
            }

            return "";
        }

        static void Release(string messageKey)
        {
            _messageFor = _target.OfferId;
            _messageKey = messageKey;
            _step = Step.Idle;
            _target = default;
            Sound(UiSoundCue.Error);
            Notify();
        }

        static void Finish()
        {
            var fleet = MapFleetStore.Current;
            fleet.TryGet(_bought.TruckId, out var truck);
            fleet.TryGet(_bought.DriverId, out var driver);
            var receipt = new MapShopReceipt(_bought.TruckId, _bought.DriverId, truck.Plate, driver.DriverName, truck.PlateCountry);
            _step = Step.Idle;
            _target = default;
            _bought = default;
            Celebrate(receipt);
            // The balance is the server's to say. The Company screen reads the score and the daily quests each time it opens.
            MapCompanyEconomyRead.RequestTrustedRefresh();
            // The new truck and driver join the jobs' lists of who can go.
            MapJobsContractsRead.RequestTrustedRefresh();
            MapAcquisitionOffersRead.OpenShop();
        }

        static void Celebrate(MapShopReceipt receipt)
        {
            _receipt = receipt;
            _hasReceipt = true;
            Sound(UiSoundCue.RewardPopup);
            Completed?.Invoke();
            Notify();
        }

        static void Sound(UiSoundCue cue)
        {
            if (Application.isPlaying && MapDispatch.SoundAnchor != null)
                UiSoundPlayer.Play(MapDispatch.SoundAnchor, cue);
        }

        static void Notify()
        {
            Version++;
            Changed?.Invoke();
        }
    }
}
