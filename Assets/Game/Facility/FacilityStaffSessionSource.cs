using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The signed-in company's staff (STAFF_CONTRACT): getMyStaff and getStaffHiringOptions are read together when the
    /// Facility and the staff panel open and after every answer. Prices, salaries, limits and locks are the server's.
    /// <para>
    /// A hire or dismissal is sent once. Without an answer the staff is read and decides: the change is there, then it is
    /// done; it is not, then the button comes back and the player's next tap for the same thing carries the same
    /// idempotency key and payload, so it can never pay twice.
    /// </para>
    /// </summary>
    public sealed class FacilityStaffSessionSource : IFacilityStaffSource
    {
        sealed class Attempt
        {
            public string Callable;
            public string Role;
            public int Level;
            public string StaffId;
            public int Seq;
            public string Key;
            public FacilityStaffRoster Before;

            public bool Same(string callable, string role, int level, string staffId)
            {
                return Callable == callable && Role == role && Level == level && StaffId == staffId;
            }
        }

        readonly ClientStaffSession _session;
        readonly Func<ClientBackendStatus> _status;
        readonly Func<bool> _hasUser;
        FacilityStaffRoster _roster;
        ClientReadOutcome _staffRead;
        int _waiting;
        bool _again;
        bool _busy;
        bool _lastReadOk;
        Attempt _unanswered;
        Action _afterRead;

        public FacilityStaffSessionSource()
            : this(ClientStaffSession.Live(), () => FirebaseClient.Current, ClientFacilityFunctionsInvoker.HasSignedInUser)
        {
        }

        internal FacilityStaffSessionSource(ClientStaffSession session, Func<ClientBackendStatus> status, Func<bool> hasUser)
        {
            _session = session;
            _status = status;
            _hasUser = hasUser;
        }

        public bool IsDemo => false;
        public bool CommandsAvailable => _roster != null && !_busy;
        public bool Loading => _waiting > 0 && _roster == null;

        public bool TryGetRoster(out FacilityStaffRoster roster)
        {
            roster = _roster;
            return roster != null;
        }

        public void Refresh()
        {
            if (_waiting > 0)
            {
                _again = true;
                return;
            }

            _again = false;
            _waiting = 2;
            _staffRead = default;
            var options = default(ClientReadOutcome);
            _session.ReadAsync(ClientStaffCallables.GetMyStaff, _status(), _hasUser(), outcome =>
            {
                _staffRead = outcome;
                Arrived(options);
            });
            _session.ReadAsync(ClientStaffCallables.GetStaffHiringOptions, _status(), _hasUser(), outcome =>
            {
                options = outcome;
                Arrived(options);
            });
        }

        void Arrived(ClientReadOutcome options)
        {
            if (--_waiting > 0)
                return;
            _lastReadOk = false;
            if (_staffRead.Ok && options.Ok
                && ClientStaffParser.TryRoster(_staffRead.Envelope.Result, options.Envelope.Result, out var roster))
            {
                _lastReadOk = true;
                _roster = roster;
            }

            // A failed read keeps what is known and is not repeated on its own.
            if (_again)
            {
                Refresh();
                return;
            }

            // The staff moved on since the unanswered attempt: its key and payload are of no use any more.
            if (!_busy && _lastReadOk && _unanswered != null && (_roster == null || _roster.StaffSeq != _unanswered.Seq))
                _unanswered = null;
            var then = _afterRead;
            _afterRead = null;
            then?.Invoke();
        }

        public void Hire(string role, int level, Action<FacilityStaffResult> done)
        {
            Send(ClientStaffCallables.HireStaff, role, level, "", done);
        }

        public void Fire(string staffId, Action<FacilityStaffResult> done)
        {
            Send(ClientStaffCallables.FireStaff, "", 0, staffId, done);
        }

        void Send(string callable, string role, int level, string staffId, Action<FacilityStaffResult> done)
        {
            if (!CommandsAvailable)
            {
                done?.Invoke(FacilityStaffResult.Failure(FacilityCommandFailures.UnavailableCode, OpsContent.StaffUnavailable));
                return;
            }

            var attempt = _unanswered;
            _unanswered = null;
            if (attempt == null || !attempt.Same(callable, role, level, staffId) || attempt.Seq != _roster.StaffSeq)
                attempt = new Attempt
                {
                    Callable = callable,
                    Role = role,
                    Level = level,
                    StaffId = staffId,
                    Seq = _roster.StaffSeq,
                    Key = ClientValue.NewIdempotencyKey(),
                    Before = _roster
                };
            _busy = true;
            var payload = callable == ClientStaffCallables.HireStaff
                ? ClientStaffRequests.HirePayload(role, level, attempt.Seq)
                : ClientStaffRequests.FirePayload(staffId, attempt.Seq);
            _session.CommandAsync(callable, attempt.Key, payload, _status(), _hasUser(), outcome => Answer(attempt, outcome, done));
        }

        void Answer(Attempt attempt, ClientCommandOutcome outcome, Action<FacilityStaffResult> done)
        {
            if (!outcome.Ok && ClientStaffSession.NotSent(outcome.Fault))
            {
                _busy = false;
                done?.Invoke(FacilityCommandFailures.StaffResult(outcome));
                return;
            }

            var confirmed = outcome.Ok
                && ClientStaffParser.IsStaffReceipt(attempt.Callable, outcome.Envelope.Result, attempt.Role, attempt.Level, attempt.StaffId);
            // The staff, the balance and the offline earnings are the server's to say, whatever the answer was.
            _afterRead = () => done?.Invoke(Decide(attempt, outcome, confirmed));
            Refresh();
            MapCompanyEconomyRead.RequestTrustedRefresh();
            OfflineEarnings.Refresh();
        }

        FacilityStaffResult Decide(Attempt attempt, ClientCommandOutcome outcome, bool confirmed)
        {
            _busy = false;
            if (confirmed || (_lastReadOk && Applied(attempt)))
                return FacilityStaffResult.Success();
            var lost = outcome.Ok || ClientFacilityCommandFaults.IsUncertain(outcome.Fault);
            if (!lost)
                return FacilityCommandFailures.StaffResult(outcome);
            if (_lastReadOk && (_roster == null || _roster.StaffSeq != attempt.Seq))
                return FacilityStaffResult.Failure("STAFF_STALE");
            _unanswered = attempt;
            return FacilityStaffResult.Failure(FacilityCommandFailures.ResponseLostCode, OpsContent.ClaimLost);
        }

        /// <summary>The staff read after a lost answer already shows exactly this change.</summary>
        bool Applied(Attempt attempt)
        {
            if (_roster == null || _roster.StaffSeq != attempt.Seq + 1)
                return false;
            var fired = attempt.Callable == ClientStaffCallables.FireStaff;
            for (var i = 0; i < _roster.Employees.Length; i++)
            {
                var now = _roster.Employees[i];
                if (fired && now.StaffId == attempt.StaffId)
                    return false;
                if (!fired && now.Role == attempt.Role && now.Level == attempt.Level && !Knew(attempt.Before, now.StaffId))
                    return true;
            }

            return fired;
        }

        static bool Knew(FacilityStaffRoster roster, string staffId)
        {
            for (var i = 0; i < roster.Employees.Length; i++)
            {
                if (roster.Employees[i].StaffId == staffId)
                    return true;
            }

            return false;
        }
    }
}
