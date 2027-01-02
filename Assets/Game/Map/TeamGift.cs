using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The second truck with its driver, a gift at the server's level (FLEET_CONTRACT "İkinci tır hediyesi", owner, 2 Jan 2027).
    /// Whether it waits is the server's word (getMyCompanyState <c>teamGift</c>) together with the level it last reported; the
    /// player's tap sends one command, and what came is shown from the fleet read. Nothing is ever sent again by itself: a tap
    /// after a lost answer carries the same idempotency key.
    /// </summary>
    public static class TeamGift
    {
        enum Step { Idle, Sending, Naming }

        static ClientCompanySetupSession _session;
        static ClientTeamGift _gift;
        static Step _step;
        static string _key = "";
        static string _truckId = "";
        static string _driverId = "";
        static bool _hasReceipt;
        static MapShopReceipt _receipt;
        static int _generation;

        /// <summary>Test seam: the one call to the backend (idempotency key, answer).</summary>
        internal static Action<string, Action<ClientCommandOutcome>> Command = DefaultCommand;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            _session = null;
            Command = DefaultCommand;
            Clear();
        }

        /// <summary>Grows with every change, so the card knows when to draw again.</summary>
        public static int Version { get; private set; }

        /// <summary>The gift waits for the player: the server said so, or its level has been reached since.</summary>
        public static bool Waits => _gift.Status == ClientTeamGift.Ready
            || (_gift.Status == ClientTeamGift.Locked && MapCompanyStore.HasTrusted && MapCompanyStore.Economy.Level >= _gift.RequiredLevel);

        /// <summary>The level the gift is for.</summary>
        public static int Level => _gift.RequiredLevel;

        /// <summary>The level of a gift that was not taken yet, for the goal card; 0 without one.</summary>
        public static int ComingLevel => _gift.Status == ClientTeamGift.Locked || _gift.Status == ClientTeamGift.Ready ? _gift.RequiredLevel : 0;

        /// <summary>After a try without an answer the player can go on playing: the card asks again a while later.</summary>
        public const float PutOffSeconds = 120f;
        static float _quietUntil;
        public static bool IsPutOff => Time.realtimeSinceStartup < _quietUntil;

        internal static void PutOff()
        {
            _quietUntil = Time.realtimeSinceStartup + PutOffSeconds;
            ReachedLevel = 0;
            MessageKey = "";
            Version++;
        }

        /// <summary>The level that brought the gift, when it has just been reached: the card says it, no other popup does (2 Jan 2027); else 0.</summary>
        internal static int ReachedLevel { get; private set; }

        /// <summary>Takes a level-up into the gift's card; false when this level brings no gift or its card does not come now.</summary>
        internal static bool TakeLevelUp(int before, int level)
        {
            if (!Waits || IsPutOff || _hasReceipt || before >= Level || level < Level)
                return false;
            ReachedLevel = level;
            Version++;
            return true;
        }

        public static bool Busy => _step != Step.Idle;

        /// <summary>Why the last tap brought nothing; empty otherwise.</summary>
        public static string MessageKey { get; private set; } = "";

        /// <summary>The truck and the driver that came, until the player closes the card.</summary>
        public static bool TryReceipt(out MapShopReceipt receipt)
        {
            receipt = _receipt;
            return _hasReceipt;
        }

        /// <summary>Takes a getMyCompanyState result; one without <c>teamGift</c> has no gift.</summary>
        internal static void Take(object result)
        {
            if (!ClientReadParser.TryCompany(result, out var company))
                return;
            _gift = company.TeamGift;
            Version++;
        }

        /// <summary>Signed out, or another player.</summary>
        internal static void Clear()
        {
            _generation++;
            _quietUntil = 0f;
            ReachedLevel = 0;
            _gift = default;
            _step = Step.Idle;
            _key = _truckId = _driverId = "";
            _hasReceipt = false;
            _receipt = default;
            MessageKey = "";
            Version++;
        }

        public static void Dismiss()
        {
            _hasReceipt = false;
            _receipt = default;
            Version++;
        }

        /// <summary>The player's tap. True when the one command went out.</summary>
        public static bool Claim()
        {
            if (Busy || _hasReceipt || !Waits)
                return false;
            if (_key.Length == 0)
                _key = ClientValue.NewIdempotencyKey();
            MessageKey = "";
            MapFleetStateRead.Applied -= FleetApplied;
            MapFleetStateRead.Applied += FleetApplied;
            _step = Step.Sending;
            Version++;
            var generation = _generation;
            Command(_key, outcome =>
            {
                if (generation == _generation)
                    Answer(outcome);
            });
            return true;
        }

        static void Answer(ClientCommandOutcome outcome)
        {
            if (outcome.Ok && TryParse(outcome.Envelope.Result, out _truckId, out _driverId))
            {
                _key = "";
                _gift = new ClientTeamGift(ClientTeamGift.Taken, _gift.RequiredLevel);
                ReachedLevel = 0;
                _step = Step.Naming;
                // The plate and the name are the fleet's; the new truck's jobs join the open list, and the shop has the next truck.
                MapFleetStateRead.RequestTrustedRefresh();
                MapJobsContractsRead.RequestTrustedRefresh();
                MapAcquisitionOffersRead.OpenShop();
                FleetApplied();
                Version++;
                return;
            }

            _step = Step.Idle;
            if (outcome.DetailsCode.StartsWith("TEAM_GIFT_", StringComparison.Ordinal))
            {
                // The server knows better (taken on another device, a full fleet): there is nothing to give here.
                _key = "";
                _gift = default;
                ReachedLevel = 0;
                MapFleetStateRead.RequestTrustedRefresh();
            }
            else
            {
                MessageKey = OpsContent.TeamGiftFailed;
            }

            Version++;
        }

        static void FleetApplied()
        {
            if (_step != Step.Naming || MapFleetStateRead.InFlight)
                return;
            var fleet = MapFleetStore.Current;
            fleet.TryGet(_truckId, out var truck);
            fleet.TryGet(_driverId, out var driver);
            _receipt = new MapShopReceipt(_truckId, _driverId, truck.Plate, driver.DriverName, truck.PlateCountry);
            _hasReceipt = true;
            _step = Step.Idle;
            if (Application.isPlaying && MapDispatch.SoundAnchor != null)
                UiSoundPlayer.Play(MapDispatch.SoundAnchor, UiSoundCue.RewardPopup);
            Version++;
        }

        internal static bool TryParse(object value, out string truckId, out string driverId)
        {
            driverId = "";
            truckId = "";
            return ClientValue.TryMap(value, out var map)
                && ClientValue.TryString(ClientValue.Get(map, "truckId"), out truckId) && truckId.Length > 0
                && ClientValue.TryString(ClientValue.Get(map, "driverId"), out driverId) && driverId.Length > 0;
        }

        static void DefaultCommand(string key, Action<ClientCommandOutcome> done)
        {
            if (_session == null)
            {
                _session = new ClientCompanySetupSession();
                _session.SetInvokers(null, ClientSetupFunctionsInvoker.Command);
            }

            _session.CommandAsync(ClientSetupCallables.ClaimTeamGift, key, "", FirebaseClient.Current, ClientFacilityFunctionsInvoker.HasSignedInUser(), done);
        }
    }
}
