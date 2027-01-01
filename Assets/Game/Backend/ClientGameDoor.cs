using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Extensions;
using Firebase.Functions;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// The one function of the game's server (GAME_DOOR_CONTRACT). On the live server every function starts and connects to
    /// the database by itself on its first call; when each call was its own function, a new player waited for every one in
    /// turn. The door carries the call's name and its request as they are, and its answer and errors are the call's own, so
    /// nothing else in the client knows about it. It sends one request per call and never repeats one.
    /// </summary>
    public static class ClientGameDoor
    {
        public const string Function = "game";

        /// <summary>The door's own call: starts the server before the player needs it. Asks for nothing and changes nothing.</summary>
        public const string Wake = "wake";

        /// <summary>Pure: what goes over the wire for a call.</summary>
        internal static Dictionary<string, object> Request(string call, object data)
        {
            return new Dictionary<string, object> { { "call", call }, { "data", data } };
        }

        /// <summary>Sends one call. Whether it may go out at all is the caller's question (ClientReadAuthorization, ClientCommandAuthorization).</summary>
        internal static Task<HttpsCallableResult> Call(FirebaseApp app, string call, object data)
        {
            return FirebaseFunctions.GetInstance(app, ClientProtocol.RegionFor(FirebaseClient.Current.Decision))
                .GetHttpsCallable(Function)
                .CallAsync(Request(call, data));
        }

        /// <summary>Wakes the server; nobody waits for the answer, and a failure means only that it still sleeps.</summary>
        internal static void SendWake()
        {
            if (!FirebaseClient.SdkAppReady || Application.internetReachability == NetworkReachability.NotReachable)
                return;
            Call(FirebaseApp.DefaultInstance, Wake, ClientValue.ReadRequest()).ContinueWithOnMainThread(task => _ = task.Exception);
        }
    }
}
