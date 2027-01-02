using System;
using LogistiCore.Backend;

namespace LogistiCore.UI
{
    /// <summary>
    /// The Company screen's Company Score (Şirket Puanı): getMyCompanyState <c>companyScore</c> for the
    /// signed-in session (COMPANY_SCORE_CONTRACT §5.3), or fixed demo values without one. Display only; the
    /// backend computes every number and the client never adds, derives or ranks them.
    /// The Company card (owner, 21 Dec) also shows who the company is: its name from the same getMyCompanyState
    /// result and its level and XP from getMyEconomyState, read right after it through the same session and gate.
    /// The same reads carry the founding time (<c>foundedAt</c>) and the level band (<c>levelFloorXp</c>,
    /// <c>nextLevelXp</c>) for the XP bar. Without a session (the demo) none is known: the card shows "—" for them.
    /// </summary>
    public sealed class CompanyScoreSource
    {
        /// <summary>The demo's total and weekly score (the contract's first-delivery example).</summary>
        public const int DemoTotal = 856;
        public const int DemoWeekly = 856;

        readonly bool _demo;
        readonly ClientReadSession _session;
        ClientCompanyScore _score;
        bool _has;
        bool _loading;
        bool _failed;
        string _name = "";
        string _foundedAt = "";
        ClientNameChange _nameChange;
        ClientFounder _founder;
        string _packBadge = "";
        ClientEconomyState _economy;
        bool _hasEconomy;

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

        /// <summary>True when the last live read did not answer; the card offers "Try again".</summary>
        public bool Failed => _failed;

        /// <summary>The company's name as getMyCompanyState sent it; false while none was read.</summary>
        public bool TryGetName(out string name)
        {
            name = _name;
            return _name.Length > 0;
        }

        /// <summary>Takes the server's answer to a change of name.</summary>
        internal void TakeRename(CompanyRenameResult result)
        {
            _name = result.Name;
            _nameChange = result.Next;
        }

        /// <summary>getMyCompanyState <c>nameChange</c>; false while none was read, in the demo and from a server without it.</summary>
        public bool TryGetNameChange(out ClientNameChange change)
        {
            change = _nameChange;
            return change.Present;
        }

        /// <summary>getMyCompanyState <c>foundedAt</c> as a UTC instant; false while none was read or the backend sent none.</summary>
        public bool TryGetFoundedUtc(out DateTime utc)
        {
            return ClientReadParser.TryUtcInstant(_foundedAt, out utc);
        }

        /// <summary>getMyCompanyState <c>founder</c>; false for everyone who did not get the reward.</summary>
        public bool TryGetFounder(out ClientFounder founder)
        {
            founder = _founder;
            return _founder.Present;
        }

        /// <summary>The badge pack the company has; false without one and for a badge this version does not know.</summary>
        public bool TryGetPackBadge(out string packId)
        {
            packId = _packBadge == AnatolianBadge ? AnatolianPack : "";
            return packId.Length > 0;
        }

        internal const string AnatolianBadge = "anatolian_line";
        internal const string AnatolianPack = "anadolu_hatti_v1";

        /// <summary>getMyEconomyState as read (level and XP); false while none was read or the economy is not ready.</summary>
        public bool TryGetEconomy(out ClientEconomyState economy)
        {
            economy = _economy;
            return _hasEconomy && _economy.EconomyReady;
        }

        /// <summary>The score to show; false while none was read or the backend sent none (economy not ready).</summary>
        public bool TryGetScore(out ClientCompanyScore score)
        {
            score = _score;
            return _has && _score.Present;
        }

        /// <summary>
        /// Reads getMyCompanyState, then getMyEconomyState (one read in flight at most); the demo does nothing. Reads
        /// only, never a command, so "Try again" may call it again.
        /// </summary>
        public void Refresh()
        {
            if (_demo || _loading || _session == null)
                return;

            _loading = true;
            _failed = false;
            _session.ReadAsync(
                ClientCallableCatalog.GetMyCompanyState,
                FirebaseClient.Current,
                ClientFacilityFunctionsInvoker.HasSignedInUser(),
                ClientValue.ReadRequest(),
                OnRead);
        }

        void OnRead(ClientReadOutcome outcome)
        {
            if (!outcome.Ok)
            {
                _loading = false;
                _failed = true;
                return;
            }

            ApplyResult(outcome.Envelope.Result);
            _session.ReadAsync(
                ClientCallableCatalog.GetMyEconomyState,
                FirebaseClient.Current,
                ClientFacilityFunctionsInvoker.HasSignedInUser(),
                ClientValue.ReadRequest(),
                OnEconomy);
        }

        void OnEconomy(ClientReadOutcome outcome)
        {
            _loading = false;
            if (!outcome.Ok)
            {
                _failed = true;
                return;
            }

            ApplyEconomy(outcome.Envelope.Result);
        }

        /// <summary>Takes a getMyEconomyState result; false when it does not parse (the last values stay).</summary>
        internal bool ApplyEconomy(object result)
        {
            if (_demo || !ClientReadParser.TryEconomy(result, out var economy))
                return false;
            _economy = economy;
            _hasEconomy = true;
            return true;
        }

        /// <summary>Marks the last live read as failed (tests; a read that does not answer does the same).</summary>
        internal void MarkFailed()
        {
            if (!_demo)
                _failed = true;
        }

        /// <summary>Takes a getMyCompanyState result; false when it does not parse (the last score stays).</summary>
        internal bool ApplyResult(object result)
        {
            if (_demo || !ClientReadParser.TryCompany(result, out var company))
                return false;
            LogistiCore.Facility.FacilityGrowth.Take(result);
            _score = company.CompanyScore;
            _name = company.HasCompany ? company.Name ?? "" : "";
            _foundedAt = company.HasCompany ? company.FoundedAt : "";
            _founder = company.Founder;
            _packBadge = company.PackBadgeId;
            _nameChange = company.HasCompany ? company.NameChange : default;
            _has = true;
            return true;
        }
    }
}
