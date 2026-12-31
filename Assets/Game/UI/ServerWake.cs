using System;
using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The live server sleeps while nobody plays and starts on the first call (about ten seconds). While the opening film
    /// plays, this wakes it, so that the player's own first call finds it ready (GAME_DOOR_CONTRACT §2). The knock carries no
    /// request of the player's, nobody waits for its answer and it is not repeated.
    /// Only on the live server, once per start.
    /// </summary>
    public static class ServerWake
    {
        /// <summary>Sends the knock; tests replace it.</summary>
        internal static Action Knock = ClientGameDoor.SendWake;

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
            Knock = ClientGameDoor.SendWake;
        }

        static void OnStatus(ClientBackendStatus status)
        {
            if (Application.isPlaying)
                Wake(status);
        }

        /// <summary>Knocks once per start, and only for a client that is connected to the live server; true when it did.</summary>
        internal static bool Wake(ClientBackendStatus status)
        {
            if (_done || status.Decision != ClientConnectionDecision.ConnectToProduction || status.Phase != ClientBackendPhase.Ready)
                return false;
            _done = true;
            Knock();
            return true;
        }
    }
}
