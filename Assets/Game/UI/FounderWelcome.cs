using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// What first setup's getMyCompanyState said about the Founder reward (COMPANY_CONTRACT <c>founder</c>), and whether
    /// this device has shown its welcome. The backend decides who is a founder and how much was paid; nothing is guessed
    /// here and nothing is sent. The seen flag keeps only the reward's own time, never who the player is.
    /// </summary>
    public static class FounderWelcome
    {
        internal const string SeenKey = "logisticore.founder.seen";

        static ClientFounder _founder;
        static string _seen;
        static bool _demo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Clear();
            _seen = null;
        }

        /// <summary>The sample shown from the Editor menu: its card and badge say "Demo".</summary>
        public static bool Demo => _demo;

        /// <summary>The welcome is due: the backend named a founder and this device has not shown it.</summary>
        public static bool Due => !_demo && _founder.Present && _founder.GrantedAt != Seen();

        public static bool TryGet(out ClientFounder founder)
        {
            founder = _founder;
            return founder.Present;
        }

        /// <summary>Takes a getMyCompanyState result; one without a readable <c>founder</c> is no founder.</summary>
        internal static void Take(object result)
        {
            if (!ClientReadParser.TryCompany(result, out var company))
                return;
            _demo = false;
            _founder = company.Founder;
        }

        internal static void MarkSeen()
        {
            if (_demo || !_founder.Present)
                return;
            _seen = _founder.GrantedAt;
            PlayerPrefs.SetString(SeenKey, _seen);
            PlayerPrefs.Save();
        }

        internal static void Clear()
        {
            _founder = default;
            _demo = false;
        }

        /// <summary>Sample values without a session; ignored once the backend named a founder.</summary>
        internal static void BeginDemo()
        {
            if (_founder.Present)
                return;
            _demo = true;
            _founder = new ClientFounder("2026-12-31T09:00:00.000Z", "1500000", "LGC", 2, 50);
        }

        internal static void ResetForTests()
        {
            ResetStatics();
            PlayerPrefs.DeleteKey(SeenKey);
        }

        static string Seen()
        {
            return _seen ??= PlayerPrefs.GetString(SeenKey, "");
        }
    }
}
