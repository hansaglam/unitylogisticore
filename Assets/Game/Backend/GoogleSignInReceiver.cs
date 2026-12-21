using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// G4 Google: receives the plugin's native UnitySendMessage answers (method names fixed in its native code) and
    /// hands them to <see cref="GoogleNativeTokenSource"/>. Never logs the payload: on success it is the ID token.
    /// Created on the first Google request, kept across scenes, hidden in the hierarchy.
    /// </summary>
    internal sealed class GoogleSignInReceiver : MonoBehaviour
    {
        static GoogleSignInReceiver _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _instance = null;
        }

        internal static void Ensure()
        {
            if (_instance != null)
                return;
            var go = new GameObject(GoogleNativeTokenSource.ReceiverName);
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GoogleSignInReceiver>();
        }

        // Called from native code (UnitySendMessage).
        public void HandleSignInSuccess(string idToken)
        {
            GoogleNativeTokenSource.Deliver(GoogleNativeTokenSource.TokenOfSuccess(idToken));
        }

        // Called from native code (UnitySendMessage).
        public void HandleSignInError(string message)
        {
            GoogleNativeTokenSource.Deliver(GoogleNativeTokenSource.TokenOfError(message));
        }

        // Called from native code (UnitySendMessage, iOS).
        public void HandleSignInCancelled(string unused)
        {
            GoogleNativeTokenSource.Deliver(ProviderToken.Cancel);
        }
    }
}
