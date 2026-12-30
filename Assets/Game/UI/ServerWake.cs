using System;
using LogistiCore.Backend;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Networking;

namespace LogistiCore.UI
{
    /// <summary>
    /// The live server sleeps while nobody plays, and each of its functions wakes by itself on its first call. First setup
    /// calls them one after another, so a new player waited for every one in turn (about a minute on 31 Dec). While the
    /// opening film plays this knocks on the ones first setup needs, all at once.
    /// A knock is an empty OPTIONS request (what a browser sends before a call): it carries no player, no session and no
    /// data, the function answers it before any of the game's code runs, and nobody waits for the answer or repeats it.
    /// It is not a command: createCompany and the others are only ever sent by <see cref="MapCompanySetup"/>.
    /// Only on the live server, once per start.
    /// </summary>
    public static class ServerWake
    {
        const int TimeoutSeconds = 60;

        /// <summary>First setup's own reads, asked one after another at every start.</summary>
        static readonly string[] EveryStart =
        {
            ClientSetupCallables.EnsurePlayerIdentity,
            ClientSetupCallables.GetMyCompanyState,
            ClientSetupCallables.GetMyFleetState,
            ClientSetupCallables.GetMyFacilityState
        };

        /// <summary>What a player who has not signed in yet needs as well, up to the headquarters and the first jobs.</summary>
        static readonly string[] NewPlayer =
        {
            ClientSetupCallables.CreateCompany,
            ClientSetupCallables.InitializeCompanyEconomy,
            ClientSetupCallables.ProvisionCompanyStarterFleet,
            ClientSetupCallables.ProvisionCompanyStarterFacility,
            ClientCityCallables.GetMyCityState,
            ClientCityCallables.SelectHeadquarters,
            ClientCallableCatalog.GetMyEconomyState,
            ClientCallableCatalog.GetMyContracts
        };

        /// <summary>Sends one knock to an address; tests replace it.</summary>
        internal static Action<string> Knock = DefaultKnock;

        static bool _done;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            ResetForTests();
            FirebaseClient.StatusChanged -= OnStatus;
            FirebaseClient.StatusChanged += OnStatus;
            OnStatus(FirebaseClient.Current);
        }

        internal static void ResetForTests()
        {
            _done = false;
            Knock = DefaultKnock;
        }

        static void OnStatus(ClientBackendStatus status)
        {
            if (_done || !Application.isPlaying || !Wakes(status))
                return;
            var settings = ClientEnvironmentSettings.Load();
            if (settings != null)
                Wake(status, settings.ConnectionProjectId, !AccountWelcome.Seen);
        }

        /// <summary>Pure: only a client that is connected to the live server knocks.</summary>
        internal static bool Wakes(ClientBackendStatus status)
        {
            return status.Decision == ClientConnectionDecision.ConnectToProduction && status.Phase == ClientBackendPhase.Ready;
        }

        /// <summary>One knock on each function, once per start; returns how many went out.</summary>
        internal static int Wake(ClientBackendStatus status, string projectId, bool newPlayer)
        {
            if (_done || !Wakes(status) || string.IsNullOrEmpty(projectId))
                return 0;
            _done = true;
            foreach (var name in EveryStart)
                Knock(Address(projectId, name));
            if (!newPlayer)
                return EveryStart.Length;
            foreach (var name in NewPlayer)
                Knock(Address(projectId, name));
            return EveryStart.Length + NewPlayer.Length;
        }

        /// <summary>Pure: the address the Firebase SDK calls the same function at.</summary>
        internal static string Address(string projectId, string name)
        {
            return "https://" + ClientProtocol.FunctionsRegion + "-" + projectId + ".cloudfunctions.net/" + name;
        }

        static void DefaultKnock(string address)
        {
            if (Application.internetReachability == NetworkReachability.NotReachable)
                return;
            var request = new UnityWebRequest(address, "OPTIONS") { timeout = TimeoutSeconds };
            request.SendWebRequest().completed += _ => request.Dispose();
        }
    }
}
