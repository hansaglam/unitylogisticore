using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>What an ad button offers, every amount the server's.</summary>
    public readonly struct AdOffer
    {
        public AdOffer(string amountMinor, string currency, int scale, bool watched)
        {
            AmountMinor = amountMinor ?? "";
            Currency = currency ?? "";
            Scale = scale;
            Watched = watched;
        }

        /// <summary>Empty for the city: its half price is the city row's adPrice.</summary>
        public string AmountMinor { get; }
        public string Currency { get; }
        public int Scale { get; }

        /// <summary>The ad was watched before; the button gives the reward without another one.</summary>
        public bool Watched { get; }
    }

    /// <summary>
    /// The rewarded ads of the three places (AD_REWARD_CONTRACT): one tap asks the server for a one-time number, shows the ad
    /// with it, waits until the server has the ad network's signed word, and then takes the reward: claimAdReward here, or the
    /// number handed to the city dialog, whose unlockCity spends it. The phone's own "watched" gives nothing.
    /// <para>
    /// No command is sent twice by itself. When the word is late the number stays good for days and the button gives it later;
    /// after a lost claim the server is read and decides, and the player's next tap carries the same idempotency key.
    /// </para>
    /// </summary>
    public static class AdRewards
    {
        enum Step { Idle, Beginning, Watching, Confirming, Claiming, Checking }

        /// <summary>Seconds between the reads that look for the ad network's word: first with the player waiting, then quietly.</summary>
        static readonly double[] Waits = { 1d, 2d, 3d, 5d, 8d, 20d, 40d, 60d };
        const int WaitsWithPlayer = 5;

        /// <summary>How often the front is reminded that an ad is wanted; it keeps its own pauses after a failure.</summary>
        const double PrepareSeconds = 30d;

        static readonly System.Diagnostics.Stopwatch Watch = System.Diagnostics.Stopwatch.StartNew();
        static readonly Func<double> DefaultClock = () => Watch.Elapsed.TotalSeconds;

        /// <summary>Test seam: seconds that only grow.</summary>
        internal static Func<double> Clock = DefaultClock;

        static ClientStaffSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static ClientAdRewards _state;
        static DateTime _resetAt = DateTime.MaxValue;
        /// <summary>The last read is newer than the last thing that changed the offers.</summary>
        static bool _fresh;
        static bool _reading;
        static bool _again;
        static Step _step;
        static string _placement = "";
        static string _id = "";
        static string _key = "";
        static string _keyId = "";
        static Action<string> _ended;
        static int _waited;
        static double _dueAt = -1d;
        static double _prepareAt;
        static string _messagePlacement = "";
        static string _messageKey = "";

        /// <summary>Something an ad button shows changed.</summary>
        public static event Action Changed;

        /// <summary>The server paid a doubled reward: its amount, before the balance is read.</summary>
        public static event Action<ClientAdReceipt> Paid;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        internal static void ResetForTests()
        {
            Changed = null;
            Paid = null;
            Clock = DefaultClock;
            _session = null;
            _status = default;
            _uid = "";
            RewardedAdFronts.Changed -= OnFront;
            Forget();
        }

        static IRewardedAdFront Front => RewardedAdFronts.Current;

        internal static bool Reading => _reading;
        internal static bool Failed { get; private set; }
        internal static bool RateLimited { get; private set; }
        internal static bool Known => _state != null;

        public static bool Busy => _step != Step.Idle;

        /// <summary>An ad has the screen: the game pauses under it, but the player has not left.</summary>
        public static bool Watching => _step == Step.Watching;

        public static bool BusyWith(string placement) => Busy && _placement == placement;

        /// <summary>What the button says while it works.</summary>
        public static string BusyKey => _step == Step.Beginning || _step == Step.Watching ? OpsContent.AdOpening : OpsContent.AdConfirming;

        /// <summary>Why the last tap at this place gave nothing (yet); empty otherwise.</summary>
        public static string MessageFor(string placement) => _messagePlacement == placement ? _messageKey : "";

        /// <summary>
        /// The place's button, when it may be shown: today's ad is left, there is something to win and an ad is loaded; or an
        /// ad watched before still waits. False while the ad network's word on the last one is on its way.
        /// </summary>
        public static bool TryOffer(string placement, out AdOffer offer)
        {
            offer = default;
            var place = Front != null && _state != null && _state.Ready ? _state.Place(placement) : null;
            if (place == null || !_fresh || Late(placement))
                return false;
            if (place.Watched)
            {
                offer = new AdOffer(place.WaitingMinor, _state.Currency, _state.Scale, true);
                return true;
            }

            if (place.RemainingToday <= 0 || placement != ClientAdPlacements.CityHalfPrice && place.OfferMinor.Length == 0)
                return false;
            // The ad that is being shown is not "ready" any more: its own button stays.
            if (!Front.Ready && !BusyWith(placement))
                return false;
            offer = new AdOffer(place.OfferMinor, _state.Currency, _state.Scale, false);
            return true;
        }

        /// <summary>An offer may come with the next read (something was just collected): worth a moment's wait.</summary>
        public static bool MayOffer(string placement)
        {
            var place = Front != null && _state != null && _state.Ready ? _state.Place(placement) : null;
            return place != null && !Busy && !Late(placement) && (place.Watched || place.RemainingToday > 0 && Front.Ready);
        }

        static bool Late(string placement) => _step == Step.Idle && _dueAt >= 0d && _placement == placement;

        public static void BeginPlaySession()
        {
            Forget();
            Notify();
        }

        public static void HandleAuth(string uid, ClientBackendStatus status)
        {
            HandleAuth(uid, status, null);
        }

        internal static void HandleAuth(string uid, ClientBackendStatus status, ClientStaffSession session)
        {
            uid = uid ?? "";
            if (uid.Length == 0)
            {
                SignOut();
                return;
            }

            _status = status;
            if (_uid == uid)
                return;
            _uid = uid;
            Forget();
            _session = session ?? ClientAdFunctionsInvoker.Live();
            RewardedAdFronts.Changed -= OnFront;
            RewardedAdFronts.Changed += OnFront;
            Refresh();
            Notify();
        }

        public static void SignOut()
        {
            if (_uid.Length == 0 && _session == null)
                return;
            _uid = "";
            _session = null;
            RewardedAdFronts.Changed -= OnFront;
            Forget();
            Notify();
        }

        static void Forget()
        {
            _generation++;
            _state = null;
            _fresh = false;
            _resetAt = DateTime.MaxValue;
            _reading = false;
            _again = false;
            _step = Step.Idle;
            _placement = "";
            _id = "";
            _key = "";
            _keyId = "";
            _ended = null;
            _dueAt = -1d;
            _prepareAt = 0d;
            _messagePlacement = "";
            _messageKey = "";
            Failed = false;
            RateLimited = false;
        }

        static void OnFront()
        {
            if (_state == null && !Failed)
                Refresh();
            Notify();
        }

        /// <summary>Asks the server again: after a reward was collected, a city opened, or a new day.</summary>
        public static void Refresh()
        {
            _fresh = false;
            if (_session == null || Front == null)
                return;
            if (_reading)
            {
                _again = true;
                return;
            }

            _reading = true;
            _again = false;
            Failed = false;
            _resetAt = DateTime.MaxValue;
            var gen = _generation;
            _session.ReadAsync(ClientAdCallables.GetMyAdRewards, _status, _uid.Length > 0, outcome => Arrived(gen, outcome));
        }

        static void Arrived(int gen, ClientReadOutcome outcome)
        {
            if (gen != _generation)
                return;
            _reading = false;
            if (_again)
            {
                Refresh();
                return;
            }

            if (!outcome.Ok || !ClientAdParser.TryState(outcome.Envelope.Result, out var state))
            {
                Failed = true;
                RateLimited = outcome.Fault == ClientCallableFault.RateLimited;
                if (_step == Step.Checking)
                    End(OpsContent.ClaimLost);
                else
                    Notify();
                return;
            }

            _state = state;
            _fresh = true;
            if (state.Ready && ClientIsoTime.TryParse(state.NextResetAt, out var reset))
                _resetAt = reset;
            if (Wants(state))
                Front?.Prepare();
            if (_step == Step.Checking)
                Decide();
            else if ((_dueAt >= 0d || _messageKey == OpsContent.AdLate) && Waiting(_id))
                Arrive();
            else
                Notify();
        }

        /// <summary>An ad could still be watched today somewhere: only then the ad network is asked for one.</summary>
        static bool Wants(ClientAdRewards state)
        {
            for (var i = 0; i < state.Places.Length; i++)
            {
                if (state.Places[i].RemainingToday > 0)
                    return true;
            }

            return false;
        }

        /// <summary>The number is watched and unspent on the server.</summary>
        static bool Waiting(string id)
        {
            var place = _state != null ? _state.Place(_placement) : null;
            return place != null && place.Watched && place.AdRewardId == id;
        }

        /// <summary>
        /// The player's tap. For the city <paramref name="ended"/> gets the number for unlockCity, or "" when there is none
        /// (<see cref="MessageFor"/> says why); a doubled reward ends with <see cref="Paid"/>.
        /// </summary>
        public static bool Start(string placement, string cityId = "", Action<string> ended = null)
        {
            if (Busy || _session == null || !TryOffer(placement, out _))
                return false;
            _placement = placement;
            _ended = ended;
            _dueAt = -1d;
            _messageKey = "";
            _step = Step.Beginning;
            Notify();
            var gen = _generation;
            _session.CommandAsync(
                ClientAdCallables.BeginAdReward,
                ClientValue.NewIdempotencyKey(),
                ClientAdRequests.BeginPayload(placement, cityId),
                _status,
                _uid.Length > 0,
                outcome => Begun(gen, outcome));
            return true;
        }

        static void Begun(int gen, ClientCommandOutcome outcome)
        {
            if (gen != _generation)
                return;
            if (!outcome.Ok || !ClientAdParser.TryBegin(outcome.Envelope.Result, _placement, out _id, out var watched))
            {
                // Nothing was given or taken: the offer is read again and the player may tap again.
                End(Refused(outcome));
                Refresh();
                return;
            }

            if (watched)
            {
                Take();
                return;
            }

            _step = Step.Watching;
            Notify();
            var once = false;
            var front = Front;
            if (front == null || !front.Show(_id, end =>
                {
                    if (once || gen != _generation)
                        return;
                    once = true;
                    Seen(end);
                }))
                End(OpsContent.AdFailed);
        }

        static string Refused(ClientCommandOutcome outcome)
        {
            if (outcome.Fault == ClientCallableFault.ConnectionHold)
                return OpsContent.ErrorLiveHold;
            switch (outcome.DetailsCode)
            {
                case "AD_REWARD_LIMIT_REACHED":
                    return OpsContent.ErrorAdRewardLimitReached;
                case "INSUFFICIENT_FUNDS":
                    return OpsContent.CityUnlockFunds;
                default:
                    return OpsContent.AdFailed;
            }
        }

        static void Seen(RewardedAdEnd end)
        {
            // The next one loads while the player goes on.
            Front?.Prepare();
            if (end != RewardedAdEnd.Watched)
            {
                End(end == RewardedAdEnd.Stopped ? OpsContent.AdStopped : OpsContent.AdFailed);
                return;
            }

            _step = Step.Confirming;
            _waited = 0;
            _dueAt = Clock() + Waits[0];
            Notify();
        }

        /// <summary>Pumped every frame by the running game; cheap and allocation-free.</summary>
        public static void Tick()
        {
            if (_dueAt >= 0d && !_reading && Clock() >= _dueAt)
            {
                _waited++;
                if (_waited >= Waits.Length)
                    _dueAt = -1d;
                else
                    _dueAt = Clock() + Waits[_waited];
                if (_step == Step.Confirming && _waited >= WaitsWithPlayer)
                    End(OpsContent.AdLate, true);
                Refresh();
            }
            else if (_state != null && Clock() >= _prepareAt)
            {
                _prepareAt = Clock() + PrepareSeconds;
                if (_step == Step.Idle && Front != null && !Front.Ready && Wants(_state))
                    Front.Prepare();
            }
            else if (_step == Step.Idle && !_reading && _resetAt != DateTime.MaxValue && ClientServerClock.UtcNow >= _resetAt)
            {
                Refresh();
            }
        }

        /// <summary>The server has the word: the reward is taken for the tap that is still waiting; later it waits for a new tap.</summary>
        static void Arrive()
        {
            _dueAt = -1d;
            if (_step == Step.Confirming)
            {
                Take();
                return;
            }

            if (_messagePlacement == _placement)
                _messageKey = "";
            Notify();
        }

        static void Take()
        {
            _dueAt = -1d;
            if (_placement == ClientAdPlacements.CityHalfPrice)
            {
                End("");
                return;
            }

            if (_keyId != _id)
            {
                _keyId = _id;
                _key = ClientValue.NewIdempotencyKey();
            }

            _step = Step.Claiming;
            Notify();
            var gen = _generation;
            _session.CommandAsync(ClientAdCallables.ClaimAdReward, _key, ClientAdRequests.ClaimPayload(_id), _status, _uid.Length > 0, outcome => Answer(gen, outcome));
        }

        static void Answer(int gen, ClientCommandOutcome outcome)
        {
            if (gen != _generation)
                return;
            if (outcome.Ok && ClientAdParser.TryReceipt(outcome.Envelope.Result, _placement, out var receipt))
            {
                End("");
                // The offer is spent; until the next read says more there is none.
                _state = null;
                Paid?.Invoke(receipt);
                MapCompanyEconomyRead.RequestTrustedRefresh();
                Refresh();
                Notify();
                return;
            }

            if (!outcome.Ok && ClientStaffSession.NotSent(outcome.Fault))
            {
                End(outcome.Fault == ClientCallableFault.ConnectionHold ? OpsContent.ErrorLiveHold : OpsContent.ClaimLost);
                return;
            }

            // No answer, an unreadable one or a refusal: the server's own state decides.
            _step = Step.Checking;
            Notify();
            Refresh();
        }

        static void Decide()
        {
            if (Waiting(_id))
            {
                End(OpsContent.ClaimLost);
                return;
            }

            // Paid already by the lost answer: the balance says how much.
            MapCompanyEconomyRead.RequestTrustedRefresh();
            End("");
        }

        /// <summary>The tap is over. An empty message hands the city its number.</summary>
        static void End(string messageKey, bool late = false)
        {
            var ended = _ended;
            _ended = null;
            _step = Step.Idle;
            if (!late)
                _dueAt = -1d;
            _messagePlacement = _placement;
            _messageKey = messageKey;
            var id = messageKey.Length == 0 ? _id : "";
            Notify();
            ended?.Invoke(id);
        }

        static void Notify()
        {
            Changed?.Invoke();
        }
    }
}
