using System;
using System.Security.Cryptography;
using System.Text;
using LogistiCore.Backend;
using LogistiCore.Localization;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// How far the player's facility has grown (24 December): five decorations open at 3, 10, 25, 60 and 150 deliveries.
    /// Looks only: no money, no bonus, and nothing is ever taken back. The count is the server's lifetime number
    /// (getMyCompanyState <c>companyScore.deliveries</c>, COMPANY_SCORE_CONTRACT §5.3); without it (the demo, an older
    /// backend, no answer yet) there is no stage and no progress.
    /// <para>
    /// It is taken from the company state first setup reads at every sign-in and the Company screen reads when it opens;
    /// a collected delivery reads it once more. Which stages this player has already been shown is kept on the device under
    /// a short hash of the company, never the id itself.
    /// </para>
    /// </summary>
    public static class FacilityGrowth
    {
        public const int StageCount = 5;

        /// <summary>The server has not said how many deliveries there are.</summary>
        public const int Unknown = ClientCompanyScore.NoDeliveries;

        internal const string SeenKeyPrefix = "logisticore.facility.growth.";

        static readonly int[] Needs = { 3, 10, 25, 60, 150 };

        static readonly string[] Names =
        {
            OpsContent.FacilityGrowthFlag,
            OpsContent.FacilityGrowthGarden,
            OpsContent.FacilityGrowthEntrance,
            OpsContent.FacilityGrowthRestCorner,
            OpsContent.FacilityGrowthSolar
        };

        static int _deliveries = Unknown;
        static int _seen;
        static string _companyId = "";
        static string _seenKey = "";
        static int _generation;
        static bool _reading;
        static bool _again;
        static bool _stale;
        static ClientReadSession _session;

        /// <summary>Reads getMyCompanyState once; tests put their own in. False when nothing could be sent.</summary>
        internal static Func<Action<ClientReadOutcome>, bool> Reader = Read;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetForTests()
        {
            Clear();
            _session = null;
            Reader = Read;
        }

        /// <summary>Grows with every change of what is said here.</summary>
        public static int Version { get; private set; }

        /// <summary>The server's delivery count is known.</summary>
        public static bool Known => _deliveries >= 0;

        public static int Deliveries => _deliveries;

        /// <summary>How many stages are open, 0 while the count is unknown.</summary>
        public static int Stages => StagesFor(_deliveries);

        /// <summary>How many of them this player has been shown on this device.</summary>
        public static int Seen => _seen;

        /// <summary>A stage opened that the player has not been shown: the Facility tab wears its dot.</summary>
        public static bool Unseen => Stages > _seen;

        /// <summary>Deliveries stage <paramref name="stage"/> (1..<see cref="StageCount"/>) opens at.</summary>
        public static int Need(int stage)
        {
            return Needs[stage - 1];
        }

        public static string NameKey(int stage)
        {
            return Names[stage - 1];
        }

        public static int StagesFor(int deliveries)
        {
            var open = 0;
            while (open < StageCount && deliveries >= Needs[open])
                open++;
            return open;
        }

        /// <summary>The next stage; false while the count is unknown and once all are open.</summary>
        public static bool TryNext(out int stage)
        {
            stage = Known ? Stages + 1 : 0;
            return Known && stage <= StageCount;
        }

        /// <summary>The player has been shown every open stage.</summary>
        public static void MarkSeen()
        {
            if (!Unseen)
                return;
            _seen = Stages;
            PlayerPrefs.SetInt(_seenKey, _seen);
            PlayerPrefs.Save();
            Version++;
        }

        /// <summary>Takes a getMyCompanyState result; one without the count is an unknown count.</summary>
        internal static void Take(object result)
        {
            if (!ClientReadParser.TryCompany(result, out var company))
                return;
            var deliveries = company.HasCompany ? company.CompanyScore.Deliveries : Unknown;
            var id = company.HasCompany ? company.CompanyId ?? "" : "";
            _stale = false;
            if (deliveries == _deliveries && id == _companyId)
                return;
            if (id != _companyId || _seenKey.Length == 0)
            {
                _companyId = id;
                _seenKey = SeenKeyFor(id);
                _seen = Mathf.Clamp(PlayerPrefs.GetInt(_seenKey, 0), 0, StageCount);
            }

            _deliveries = deliveries;
            Version++;
        }

        /// <summary>Another player, or none: nothing is known.</summary>
        internal static void Clear()
        {
            _generation++;
            _deliveries = Unknown;
            _seen = 0;
            _companyId = "";
            _seenKey = "";
            _reading = false;
            _again = false;
            _stale = false;
            Version++;
        }

        /// <summary>A delivery was collected: the count is read again (one read in flight, one more after it when asked meanwhile).</summary>
        public static void Refresh()
        {
            if (_reading)
            {
                _again = true;
                return;
            }

            _again = false;
            _reading = true;
            var generation = _generation;
            if (Reader(outcome => Arrived(generation, outcome)))
                return;
            _reading = false;
            _stale = true;
        }

        /// <summary>The Facility opened: reads only when the last read is missing or failed.</summary>
        public static void EnsureFresh()
        {
            if (_stale || !Known)
                Refresh();
        }

        static void Arrived(int generation, ClientReadOutcome outcome)
        {
            if (generation != _generation)
                return;
            _reading = false;
            if (outcome.Ok)
                Take(outcome.Envelope.Result);
            else
                _stale = true;
            if (_again)
                Refresh();
        }

        static bool Read(Action<ClientReadOutcome> done)
        {
            if (!ClientFacilityFunctionsInvoker.SessionReady())
                return false;
            if (_session == null)
            {
                _session = new ClientReadSession();
                _session.SetAsyncInvoker(ClientFunctionsReadInvoker.Invoke);
            }

            _session.ReadAsync(ClientCallableCatalog.GetMyCompanyState, FirebaseClient.Current, true, ClientValue.ReadRequest(), done);
            return true;
        }

        internal static string SeenKeyFor(string companyId)
        {
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(companyId ?? ""));
            var key = new StringBuilder(SeenKeyPrefix);
            for (var i = 0; i < 4; i++)
                key.Append(hash[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            return key.ToString();
        }
    }
}
