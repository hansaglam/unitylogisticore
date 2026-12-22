using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Map;

namespace LogistiCore.Facility
{
    /// <summary>What a "solve this moment" came to, as the facility screen acts on it.</summary>
    public enum FacilityMomentOutcome
    {
        /// <summary>Paid: the receipt's reward may be shown.</summary>
        Resolved = 0,

        /// <summary>The server says there is nothing to solve (over, already paid, or the day is full): no word about it.</summary>
        Gone = 1,

        /// <summary>Live commands are off: nothing was sent.</summary>
        Hold = 2,

        /// <summary>No answer or no connection: no reward is shown and nothing is sent again on its own.</summary>
        Unconfirmed = 3
    }

    public readonly struct FacilityMomentResult
    {
        public FacilityMomentResult(FacilityMomentOutcome outcome, ClientClaimReward reward = default)
        {
            Outcome = outcome;
            Reward = reward;
        }

        public FacilityMomentOutcome Outcome { get; }

        /// <summary>What the receipt says was paid; only with <see cref="FacilityMomentOutcome.Resolved"/>.</summary>
        public ClientClaimReward Reward { get; }
    }

    /// <summary>
    /// The facility moments the scene draws (FACILITY_MOMENTS_CONTRACT). The client makes no moment and decides no
    /// reward: it draws what the source lists and says "solve this one".
    /// </summary>
    public interface IFacilityMomentsSource
    {
        bool IsDemo { get; }

        /// <summary>The moments listed now, at most <see cref="ClientFacilityMoments.MaxMoments"/>.</summary>
        IReadOnlyList<ClientFacilityMoment> Moments { get; }

        /// <summary>Changes whenever <see cref="Moments"/> does.</summary>
        int Version { get; }

        /// <summary>True while a solve waits for its answer: another tap sends nothing.</summary>
        bool Busy { get; }

        /// <summary>Reads the moments again (one read in flight at most).</summary>
        void Refresh();

        /// <summary>Sends one solve; false when nothing was sent (one is on its way, or the moment is not listed).</summary>
        bool Resolve(string momentId, Action<FacilityMomentResult> done);
    }

    /// <summary>
    /// The signed-in session's moments. It reads when the Facility opens, after a hire or dismissal and once after every
    /// answered solve (contract §3); there is no periodic read. The three refusals drop their marks at once.
    /// </summary>
    public sealed class FacilityMomentsSource : IFacilityMomentsSource
    {
        readonly ClientFacilityMomentSession _session;
        readonly Func<ClientBackendStatus> _status;
        readonly Func<bool> _hasUser;
        readonly List<ClientFacilityMoment> _moments = new List<ClientFacilityMoment>(ClientFacilityMoments.MaxMoments);

        // Solved or refused here: a read that left before the answer may still list it.
        readonly HashSet<string> _over = new HashSet<string>(StringComparer.Ordinal);
        bool _reading;
        bool _readAgain;

        public FacilityMomentsSource()
            : this(new ClientFacilityMomentSession(), () => FirebaseClient.Current, ClientFacilityFunctionsInvoker.HasSignedInUser)
        {
            _session.SetInvokers(ClientFacilityMomentFunctionsInvoker.Read, ClientFacilityMomentFunctionsInvoker.Command);
        }

        internal FacilityMomentsSource(ClientFacilityMomentSession session, Func<ClientBackendStatus> status, Func<bool> hasUser)
        {
            _session = session;
            _status = status;
            _hasUser = hasUser;
        }

        public bool IsDemo => false;
        public IReadOnlyList<ClientFacilityMoment> Moments => _moments;
        public int Version { get; private set; }
        public bool Busy { get; private set; }

        public void Refresh()
        {
            if (_reading)
            {
                _readAgain = true;
                return;
            }

            _reading = true;
            _readAgain = false;
            _session.ReadAsync(_status(), _hasUser(), OnRead);
        }

        void OnRead(ClientFacilityMomentsReadOutcome outcome)
        {
            _reading = false;
            if (outcome.Ok)
            {
                _moments.Clear();
                var rows = outcome.Moments.Moments;
                for (var i = 0; i < rows.Length; i++)
                {
                    if (!_over.Contains(rows[i].MomentId))
                        _moments.Add(rows[i]);
                }

                Version++;
            }

            // A failed read keeps what is known and is not repeated.
            if (_readAgain)
                Refresh();
        }

        public bool Resolve(string momentId, Action<FacilityMomentResult> done)
        {
            if (Busy || !Lists(momentId))
                return false;
            Busy = true;
            _session.ResolveAsync(momentId, _status(), _hasUser(), outcome =>
            {
                Busy = false;
                var result = OnAnswer(momentId, outcome);
                if (done != null)
                    done(result);
            });
            return true;
        }

        FacilityMomentResult OnAnswer(string momentId, ClientCommandOutcome outcome)
        {
            if (outcome.Fault == ClientCallableFault.ConnectionHold)
                return new FacilityMomentResult(FacilityMomentOutcome.Hold);

            var result = new FacilityMomentResult(FacilityMomentOutcome.Unconfirmed);
            if (outcome.Ok)
            {
                if (ClientFacilityMomentParser.TryReceipt(outcome.Envelope.Result, momentId, out var reward))
                {
                    Drop(momentId);
                    result = new FacilityMomentResult(FacilityMomentOutcome.Resolved, reward);
                }
            }
            else if (outcome.DetailsCode == ClientFacilityMomentSession.MomentDailyLimit)
            {
                for (var i = 0; i < _moments.Count; i++)
                    _over.Add(_moments[i].MomentId);
                _moments.Clear();
                Version++;
                result = new FacilityMomentResult(FacilityMomentOutcome.Gone);
            }
            else if (outcome.DetailsCode == ClientFacilityMomentSession.MomentNotActive
                || outcome.DetailsCode == ClientFacilityMomentSession.MomentAlreadyResolved)
            {
                Drop(momentId);
                result = new FacilityMomentResult(FacilityMomentOutcome.Gone);
            }

            // The trusted reads show what happened: the top bar's balance and level, and the moments left.
            MapCompanyEconomyRead.RequestTrustedRefresh();
            Refresh();
            return result;
        }

        bool Lists(string momentId)
        {
            for (var i = 0; i < _moments.Count; i++)
            {
                if (_moments[i].MomentId == momentId)
                    return true;
            }

            return false;
        }

        void Drop(string momentId)
        {
            _over.Add(momentId);
            for (var i = _moments.Count - 1; i >= 0; i--)
            {
                if (_moments[i].MomentId == momentId)
                    _moments.RemoveAt(i);
            }

            Version++;
        }
    }
}
