using LogistiCore.Backend;

namespace LogistiCore.UI
{
    /// <summary>
    /// The Company screen's Company Score (Şirket Puanı): getMyCompanyState <c>companyScore</c> for the
    /// signed-in session (COMPANY_SCORE_CONTRACT §5.3), or fixed demo values without one. Display only; the
    /// backend computes every number and the client never adds, derives or ranks them.
    /// </summary>
    public sealed class CompanyScoreSource
    {
        /// <summary>The demo's total and weekly score (the contract's first-delivery example).</summary>
        public const int DemoTotal = 1174;
        public const int DemoWeekly = 1174;

        readonly bool _demo;
        readonly ClientReadSession _session;
        ClientCompanyScore _score;
        bool _has;
        bool _loading;

        CompanyScoreSource(bool demo, ClientReadSession session)
        {
            _demo = demo;
            _session = session;
            if (demo)
            {
                _score = new ClientCompanyScore(DemoTotal, DemoWeekly, "2026-W50", "", "", ClientCompanyScore.LeaderboardDeferred);
                _has = true;
            }
        }

        public static CompanyScoreSource Demo()
        {
            return new CompanyScoreSource(true, null);
        }

        /// <summary>A live source; <paramref name="session"/> is injected by tests, else the Functions read invoker.</summary>
        public static CompanyScoreSource Live(ClientReadSession session = null)
        {
            if (session == null)
            {
                session = new ClientReadSession();
                session.SetAsyncInvoker(ClientFunctionsReadInvoker.Invoke);
            }

            return new CompanyScoreSource(false, session);
        }

        public bool IsDemo => _demo;
        public bool Loading => _loading;

        /// <summary>The score to show; false while none was read or the backend sent none (economy not ready).</summary>
        public bool TryGetScore(out ClientCompanyScore score)
        {
            score = _score;
            return _has && _score.Present;
        }

        /// <summary>Reads getMyCompanyState once (one read in flight at most); the demo does nothing.</summary>
        public void Refresh()
        {
            if (_demo || _loading || _session == null)
                return;

            _loading = true;
            _session.ReadAsync(
                ClientCallableCatalog.GetMyCompanyState,
                FirebaseClient.Current,
                ClientFacilityFunctionsInvoker.HasSignedInUser(),
                ClientValue.ReadRequest(),
                OnRead);
        }

        void OnRead(ClientReadOutcome outcome)
        {
            _loading = false;
            if (outcome.Ok)
                ApplyResult(outcome.Envelope.Result);
        }

        /// <summary>Takes a getMyCompanyState result; false when it does not parse (the last score stays).</summary>
        internal bool ApplyResult(object result)
        {
            if (_demo || !ClientReadParser.TryCompany(result, out var company))
                return false;
            _score = company.CompanyScore;
            _has = true;
            return true;
        }
    }
}
