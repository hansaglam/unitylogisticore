using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>What renameCompany answered: the name as the server keeps it and what the next change costs.</summary>
    internal readonly struct CompanyRenameResult
    {
        public CompanyRenameResult(string name, ClientNameChange next)
        {
            Name = name;
            Next = next;
        }

        public string Name { get; }
        public ClientNameChange Next { get; }
    }

    /// <summary>
    /// The change of the company's name (COMPANY_CONTRACT "renameCompany", 2 Jan 2027): one command per tap, never sent again
    /// by itself. When no answer came the player's next tap on the same name carries the same idempotency key, so a change
    /// the server already made is answered, not paid twice. The price and the rules are the server's.
    /// </summary>
    internal static class CompanyRename
    {
        static ClientCompanySetupSession _session;
        static string _key = "";
        static string _keyName = "";

        /// <summary>Test seam: the one call to the backend (callable's key, name, answer).</summary>
        internal static Action<string, string, Action<ClientCommandOutcome>> Command = DefaultCommand;

        public static bool Busy { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            _session = null;
            _key = _keyName = "";
            Busy = false;
            Command = DefaultCommand;
        }

        /// <summary>Sends <paramref name="name"/>; <paramref name="done"/> gets the server's answer, or null and the line to show.</summary>
        public static void Send(string name, Action<CompanyRenameResult?, string> done)
        {
            if (Busy || done == null)
                return;
            name = ClientSetupRequests.TrimName(name);
            if (_key.Length == 0 || _keyName != name)
            {
                _key = ClientValue.NewIdempotencyKey();
                _keyName = name;
            }

            Busy = true;
            Command(_key, name, outcome =>
            {
                Busy = false;
                if (outcome.Ok && TryParse(outcome.Envelope.Result, out var result))
                {
                    _key = "";
                    MapCompanySetup.TakeName(result.Name);
                    // What was paid shows in the top bar from the server's own balance.
                    MapCompanyEconomyRead.RequestTrustedRefresh();
                    done(result, "");
                    return;
                }

                // A refusal is an answer: the next try is a new one. Without an answer the key stays with the name.
                if (outcome.DetailsCode.Length > 0)
                    _key = "";
                done(null, Reason(outcome.DetailsCode));
            });
        }

        /// <summary>The line for the server's code; never a raw code.</summary>
        internal static string Reason(string code)
        {
            if (code == "INSUFFICIENT_FUNDS")
                return OpsContent.ErrorInsufficientFunds;
            var key = CompanyNamePanel.StatusKey(code);
            return key.Length > 0 ? key : OpsContent.RenameFailed;
        }

        internal static bool TryParse(object value, out CompanyRenameResult result)
        {
            result = default;
            if (!ClientValue.TryMap(value, out var map)
                || !ClientValue.TryString(ClientValue.Get(map, "name"), out var name) || name.Length == 0
                || !ClientValue.TryString(ClientValue.Get(map, "nextPrice"), out var next)
                || !ClientValue.TryString(ClientValue.Get(map, "currency"), out var currency)
                || !ClientValue.TryInt(ClientValue.Get(map, "scale"), out var scale)
                || !ClientMoney.TryValidate(next, currency, scale))
                return false;
            result = new CompanyRenameResult(name, new ClientNameChange(next, next, currency, scale));
            return true;
        }

        static void DefaultCommand(string key, string name, Action<ClientCommandOutcome> done)
        {
            if (_session == null)
            {
                _session = new ClientCompanySetupSession();
                _session.SetInvokers(null, ClientSetupFunctionsInvoker.Command);
            }

            _session.CommandAsync(ClientSetupCallables.RenameCompany, key, name, FirebaseClient.Current, ClientFacilityFunctionsInvoker.HasSignedInUser(), done);
        }
    }
}
