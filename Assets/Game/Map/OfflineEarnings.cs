using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// What the facility earned since the last collection (OFFLINE_EARNINGS_CONTRACT), for the card of a return to the
    /// game and the Facility's button. Every amount and duration is the server's; nothing here counts.
    /// <para>
    /// One tap sends one claimOfflineEarnings with only the <c>claimSeq</c>. When the answer is lost or a refusal comes the
    /// server is read once and decides: collected there, the card closes and the balance is read; not collected, the button
    /// comes back and the player's next tap carries the same idempotency key, so it can never pay twice.
    /// </para>
    /// </summary>
    public static class OfflineEarnings
    {
        enum Step { Idle, Sending, Checking }

        static ClientStaffSession _session;
        static ClientBackendStatus _status;
        static string _uid = "";
        static int _generation;
        static ClientOfflineEarnings _state;
        static bool _reading;
        static bool _again;
        static bool _returned;
        static bool _resumed;
        static DateTime _pausedAt;
        static bool _paused;
        static Step _step;
        static int _sentSeq;
        static string _refusal = "";
        static string _key = "";
        static int _keySeq = -1;
        static int _demoShown;
        static bool _demoCard;

        /// <summary>Something the card or the button shows changed.</summary>
        public static event Action Changed;

        /// <summary>The server (or the demo) paid: its amount, before the balance is read.</summary>
        public static event Action<ClientOfflineReceipt> Collected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ResetForTests();
        }

        public static void ResetForTests()
        {
            Changed = null;
            Collected = null;
            _session = null;
            _status = default;
            _uid = "";
            _paused = false;
            Forget();
            ForgetDemo();
        }

        /// <summary>Grows with every sign-in and sign-out, so a screen knows its source belongs to another player.</summary>
        public static int Generation => _generation;

        /// <summary>Real claim commands sent (the demo adds none).</summary>
        internal static int Commands => _session != null ? _session.CommandCount : 0;

        public static bool Demo { get; private set; }

        /// <summary>LGC the demo company collected here, minor units.</summary>
        public static long DemoEarned { get; private set; }

        /// <summary>There is something to collect now.</summary>
        public static bool Claimable => _state != null && _state.Ready && _state.Claimable;

        /// <summary>The last read did not get through; false while one is on its way (<see cref="MapReadRecovery"/> asks again).</summary>
        internal static bool Failed { get; private set; }

        /// <summary>A read is on its way: what an earlier one brought says nothing about it.</summary>
        internal static bool Reading => _reading;

        /// <summary>The backend refused the last read for its rate.</summary>
        internal static bool RateLimited { get; private set; }

        /// <summary>What the last read said; null before one.</summary>
        public static ClientOfflineEarnings Current => _state;

        /// <summary>The card of this return waits for its turn. Never without staff (owner, 23 Dec).</summary>
        public static bool CardDue { get; private set; }

        /// <summary>The time limit is reached and no manager extends it yet (known from getMyStaff).</summary>
        public static bool ManagerWouldHelp { get; private set; }

        public static bool Busy => _step != Step.Idle;
        public static string BusyKey => _step == Step.Checking ? OpsContent.ClaimChecking : OpsContent.RouteSending;

        /// <summary>Why the last tap gave nothing; empty otherwise.</summary>
        public static string MessageKey { get; private set; } = "";

        public static void BeginPlaySession()
        {
            Forget();
            ForgetDemo();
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
            ForgetDemo();
            _session = session ?? ClientStaffSession.Live();
            _returned = true;
            Refresh();
            Notify();
        }

        public static void SignOut()
        {
            if (_uid.Length == 0 && _session == null)
                return;
            _uid = "";
            _session = null;
            Forget();
            Notify();
        }

        static void Forget()
        {
            _generation++;
            _state = null;
            _reading = false;
            _again = false;
            _returned = false;
            _resumed = false;
            _step = Step.Idle;
            _refusal = "";
            _key = "";
            _keySeq = -1;
            CardDue = false;
            Failed = false;
            RateLimited = false;
            ManagerWouldHelp = false;
            MessageKey = "";
        }

        static void ForgetDemo()
        {
            Demo = false;
            DemoEarned = 0;
            _demoShown = 0;
            _demoCard = false;
            FacilityDemoStaffSource.Reset();
        }

        /// <summary>The app went to the background.</summary>
        public static void Paused()
        {
            _paused = true;
            _pausedAt = ClientServerClock.UtcNow;
        }

        /// <summary>
        /// The app is back: the earnings are read again. It is a new return (one more card) only when the server's clock
        /// moved at least the server's own shortest window; a glance at another app is not.
        /// </summary>
        public static void Resumed()
        {
            if (!_paused)
                return;
            _paused = false;
            if (_uid.Length > 0)
            {
                _resumed = true;
                Refresh();
            }
            else if (Demo && !Claimable)
            {
                ShowDemo();
            }
        }

        /// <summary>One read (one in flight at most, one more after it when asked meanwhile).</summary>
        public static void Refresh()
        {
            if (_session == null)
                return;
            if (_reading)
            {
                _again = true;
                return;
            }

            _reading = true;
            _again = false;
            Failed = false;
            var gen = _generation;
            _session.ReadAsync(ClientStaffCallables.GetMyOfflineEarnings, _status, _uid.Length > 0, outcome => Arrived(gen, outcome));
        }

        static void Arrived(int gen, ClientReadOutcome outcome)
        {
            if (gen != _generation)
                return;
            if (_again)
            {
                _reading = false;
                Refresh();
                return;
            }

            if (!outcome.Ok || !ClientStaffParser.TryOffline(outcome.Envelope.Result, out var state))
            {
                _reading = false;
                Failed = true;
                RateLimited = outcome.Fault == ClientCallableFault.RateLimited;
                if (_step == Step.Checking)
                    Release(OpsContent.ClaimLost);
                Notify();
                return;
            }

            // A full card may point to a manager only when there is none: the staff read knows.
            if (state.Capped && state.Claimable && _step != Step.Checking)
            {
                _session.ReadAsync(ClientStaffCallables.GetMyStaff, _status, true, staff =>
                {
                    if (gen == _generation)
                        Settle(state, staff.Ok && ClientStaffParser.TryManager(staff.Envelope.Result, out var manager) && !manager, outcome.Envelope.ServerTime);
                });
                return;
            }

            Settle(state, _step == Step.Checking && ManagerWouldHelp, outcome.Envelope.ServerTime);
        }

        static void Settle(ClientOfflineEarnings state, bool managerWouldHelp, string serverTime)
        {
            _reading = false;
            if (_again)
            {
                Refresh();
                return;
            }

            _state = state;
            ManagerWouldHelp = managerWouldHelp;
            if (_resumed && ClientIsoTime.TryParse(serverTime, out var now) && now - _pausedAt >= state.MinWindow)
                _returned = true;
            _resumed = false;
            if (_returned)
                CardDue = Claimable && state.HasStaff;
            _returned = false;
            if (_step == Step.Checking)
                Decide();
            Notify();
        }

        /// <summary>The card opened, or the player said "Later": this return has had its card.</summary>
        public static void CardTaken()
        {
            CardDue = false;
        }

        /// <summary>The player's tap. True when the one command went out (or the demo paid).</summary>
        public static bool TryClaim()
        {
            if (Busy || !Claimable)
                return false;
            MessageKey = "";
            if (Demo)
            {
                var paid = _state.ClaimableMinor;
                DemoEarned += long.Parse(paid, System.Globalization.CultureInfo.InvariantCulture);
                Pay(new ClientOfflineReceipt(_state.ClaimSeq, paid, _state.Currency, _state.Scale));
                return true;
            }

            if (_session == null)
                return false;
            _sentSeq = _state.ClaimSeq;
            if (_keySeq != _sentSeq)
            {
                _keySeq = _sentSeq;
                _key = ClientValue.NewIdempotencyKey();
            }

            _step = Step.Sending;
            Notify();
            var gen = _generation;
            _session.CommandAsync(
                ClientStaffCallables.ClaimOfflineEarnings,
                _key,
                ClientStaffRequests.ClaimPayload(_sentSeq),
                _status,
                _uid.Length > 0,
                outcome => Answer(gen, outcome));
            return true;
        }

        static void Answer(int gen, ClientCommandOutcome outcome)
        {
            if (gen != _generation)
                return;
            if (outcome.Ok && ClientStaffParser.TryReceipt(outcome.Envelope.Result, _sentSeq, out var receipt))
            {
                _step = Step.Idle;
                Pay(receipt);
                return;
            }

            if (!outcome.Ok && ClientStaffSession.NotSent(outcome.Fault))
            {
                Release(outcome.Fault == ClientCallableFault.ConnectionHold ? OpsContent.ErrorLiveHold : OpsContent.ClaimLost);
                Notify();
                return;
            }

            // No answer, an unreadable one or a refusal (STALE, NOT_READY): the server's own state decides.
            _refusal = outcome.DetailsCode;
            _step = Step.Checking;
            Notify();
            Refresh();
        }

        static void Decide()
        {
            if (_state.ClaimSeq != _sentSeq || !Claimable)
            {
                // Collected already (this lost tap, or another device), or nothing left to collect: no amount is shown.
                _step = Step.Idle;
                _state = null;
                MapCompanyEconomyRead.RequestTrustedRefresh();
                Refresh();
                return;
            }

            Release(_refusal == "OFFLINE_EARNINGS_NOT_READY" ? OpsContent.ErrorOfflineEarningsNotReady : OpsContent.ClaimLost);
        }

        static void Release(string messageKey)
        {
            _step = Step.Idle;
            MessageKey = messageKey;
        }

        static void Pay(ClientOfflineReceipt receipt)
        {
            CardDue = false;
            _state = null;
            ManagerWouldHelp = false;
            Collected?.Invoke(receipt);
            Notify();
            if (Demo)
            {
                MapCompanyEconomyRead.RepaintDemo();
                return;
            }

            MapCompanyEconomyRead.RequestTrustedRefresh();
            Refresh();
            AdRewards.Refresh();
        }

        /// <summary>
        /// The demo plays the server without a session: first two hours, then (after the next return) a full five. It sends
        /// nothing and ends at once when a player signs in.
        /// </summary>
        /// <param name="card">False for the Facility's button alone.</param>
        public static void BeginDemo(bool card)
        {
            if (_uid.Length > 0 || (Demo && (!card || _demoCard)))
                return;
            _demoCard = card;
            if (Demo)
            {
                CardDue = Claimable;
                return;
            }

            Demo = true;
            ShowDemo();
            CardDue = card && Claimable;
        }

        static void ShowDemo()
        {
            if (FacilityDemoStaffSource.Hired == 0)
                return;
            var full = _demoShown++ % 2 == 1;
            _state = new ClientOfflineEarnings
            {
                Ready = true,
                ClaimSeq = _demoShown,
                Away = TimeSpan.FromHours(full ? 5 : 2),
                Cap = TimeSpan.FromHours(4),
                Capped = full,
                Claimable = true,
                GrossMinor = full ? "800000" : "400000",
                SalaryMinor = full ? "300000" : "150000",
                PendingMinor = "0",
                ClaimableMinor = full ? "500000" : "250000",
                SalaryPerHour = "75000",
                Currency = FacilityDemoStaffSource.Currency,
                Scale = FacilityDemoStaffSource.Scale
            };
            ManagerWouldHelp = full;
            CardDue = true;
            Notify();
        }

        /// <summary>Editor pictures and tests: the demo's full card at once.</summary>
        internal static void ShowFullDemoForTests()
        {
            Demo = true;
            _demoShown = 1;
            ShowDemo();
        }

        static void Notify()
        {
            Changed?.Invoke();
        }
    }
}
