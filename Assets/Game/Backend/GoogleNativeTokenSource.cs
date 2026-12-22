using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// G4 Google: Google sign-in on Android and iOS through the native halves of Google's plugin
    /// (googlesamples/siwg-mobile-unity-plugin, <c>Assets/GoogleSignInNative</c>, <c>Assets/Plugins/Android/
    /// GoogleSignInNativeAndroid.androidlib</c>). Its C# scripts compile into Assembly-CSharp, which this assembly
    /// cannot reference, and its sample manager logs the ID token, so we never use them. We call the same native
    /// entry points instead: iOS <c>_IOSGoogleSignIn_Initialize</c> / <c>_IOSGoogleSignIn_SignIn</c>, Android
    /// <c>com.google.mobilesiwgunity.GoogleSignInHelper.initialize</c> / <c>attemptSignIn</c>. Both answer with
    /// UnitySendMessage to a GameObject named <see cref="ReceiverName"/> (<see cref="GoogleSignInReceiver"/>).
    /// One request at a time; the ID token is handed on once and never logged or kept. Firebase builds the credential
    /// with <c>GoogleAuthProvider.GetCredential(idToken, null)</c>. The editor keeps its emulator source.
    /// </summary>
    internal sealed class GoogleNativeTokenSource : IProviderTokenSource
    {
        /// <summary>The GameObject name both native halves send to (fixed in the plugin's native code).</summary>
        internal const string ReceiverName = "GoogleSignInManager";

        internal const string AndroidHelperClass = "com.google.mobilesiwgunity.GoogleSignInHelper";

        static Action<ProviderToken> _pending;

        readonly Action _begin;
        readonly Action _ensureReceiver;

        /// <param name="begin">Opens the native sheet (the client ID is already given to the SDK).</param>
        /// <param name="ensureReceiver">Makes sure the receiving GameObject exists before the sheet opens.</param>
        internal GoogleNativeTokenSource(Action begin, Action ensureReceiver)
        {
            _begin = begin;
            _ensureReceiver = ensureReceiver;
        }

        public AccountProvider Provider => AccountProvider.Google;

#if UNITY_IOS && !UNITY_EDITOR
        // The plugin's iOS half exists only in an iOS player; elsewhere IL2CPP must not link these symbols (the
        // Android build failed in ld.lld on them). Same guard as the plugin's own iOSGoogleSignIn.cs.
        [DllImport("__Internal")]
        static extern void _IOSGoogleSignIn_Initialize(string iosClientId);

        [DllImport("__Internal")]
        static extern void _IOSGoogleSignIn_SignIn();
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _pending = null;
        }

        /// <summary>
        /// Registers the source in an Android or iOS player that has a client ID (after <see cref="AccountProviders"/>
        /// is cleared on play start). No ID, or the plugin's native half missing from the build: nothing is
        /// registered and the Google button stays "not available".
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterOnDevice()
        {
            var platform = Application.platform;
            if (platform != RuntimePlatform.Android && platform != RuntimePlatform.IPhonePlayer)
                return;
            var clientId = GoogleSignInConfig.ClientIdOnDevice();
            if (clientId.Length == 0)
                return;
            try
            {
                Action begin = platform == RuntimePlatform.Android ? StartAndroid(clientId) : StartIos(clientId);
                if (begin != null)
                    AccountProviders.Register(new GoogleNativeTokenSource(begin, GoogleSignInReceiver.Ensure));
            }
            catch (Exception)
            {
                // The plugin's native half is not in this build: no Google button.
            }
        }

        static Action StartIos(string clientId)
        {
#if UNITY_IOS && !UNITY_EDITOR
            _IOSGoogleSignIn_Initialize(clientId);
            return _IOSGoogleSignIn_SignIn;
#else
            return null;
#endif
        }

        static Action StartAndroid(string clientId)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var helper = new AndroidJavaClass(AndroidHelperClass);
            helper.CallStatic("initialize", clientId);
            return () => helper.CallStatic("attemptSignIn");
#else
            return null;
#endif
        }

        public void RequestToken(Action<ProviderToken> done)
        {
            if (done == null)
                return;
            if (_pending != null)
            {
                done(new ProviderToken(string.Empty, string.Empty, string.Empty));
                return;
            }

            _pending = done;
            try
            {
                _ensureReceiver?.Invoke();
                _begin();
            }
            catch (Exception)
            {
                Deliver(new ProviderToken(string.Empty, string.Empty, string.Empty));
            }
        }

        /// <summary>The native answer for the pending request, once; later answers without a request are dropped.</summary>
        internal static void Deliver(ProviderToken token)
        {
            var done = _pending;
            _pending = null;
            done?.Invoke(token);
        }

        internal static bool Pending => _pending != null;

        /// <summary>Pure: HandleSignInSuccess's payload as a token (an empty one is a failure).</summary>
        internal static ProviderToken TokenOfSuccess(string idToken)
        {
            return new ProviderToken(string.IsNullOrEmpty(idToken) ? string.Empty : idToken, string.Empty, string.Empty);
        }

        /// <summary>
        /// Pure: HandleSignInError's payload. Android's Credential Manager reports a closed sheet as an error whose
        /// message or type names the cancellation (TYPE_USER_CANCELED, "cancelled by the user"); that is a cancel,
        /// anything else a failure. iOS reports its cancel through HandleSignInCancelled.
        /// </summary>
        internal static ProviderToken TokenOfError(string message)
        {
            if (!string.IsNullOrEmpty(message) && message.IndexOf("cancel", StringComparison.OrdinalIgnoreCase) >= 0)
                return ProviderToken.Cancel;
            return new ProviderToken(string.Empty, string.Empty, string.Empty);
        }
    }
}
