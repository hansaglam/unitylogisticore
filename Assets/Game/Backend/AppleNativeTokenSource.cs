using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// G4 (docs/release/giris.md option A): Sign in with Apple on iOS through our own AuthenticationServices bridge
    /// (<c>Assets/Game/Plugins/iOS/LogistiCoreAppleSignIn.mm</c>). Each request makes a fresh random nonce; Apple gets
    /// its SHA-256, Firebase gets the raw nonce with the identity token (<c>OAuthProvider.GetCredential("apple.com",
    /// idToken, rawNonce, null)</c>). One request at a time; the token is handed on once and never logged or kept.
    /// </summary>
    internal sealed class AppleNativeTokenSource : IProviderTokenSource, IProviderRevoker
    {
        delegate void NativeCallback(int status, string identityToken);

        internal const int StatusToken = 0;
        internal const int StatusCancelled = 1;
        internal const int StatusFailed = 2;
        internal const int StatusUnavailable = 3;
        internal const int StatusUnconfirmed = 4;

        const string NonceCharacters = "0123456789ABCDEFGHIJKLMNOPQRSTUVXYZabcdefghijklmnopqrstuvwxyz-._";

        static Action<ProviderToken> _pending;
        static Action<ProviderRevocation> _revoking;
        static string _rawNonce = "";

        public AccountProvider Provider => AccountProvider.Apple;

#if UNITY_IOS && !UNITY_EDITOR
        // The bridge exists only in an iOS player; elsewhere IL2CPP must not link these symbols (the Android build
        // failed in ld.lld on them). Same guard as Google's plugin (iOSGoogleSignIn.cs).
        [DllImport("__Internal")]
        static extern int LCAppleSignInAvailable();

        [DllImport("__Internal")]
        static extern void LCAppleSignInStart(string hashedNonce, NativeCallback callback);

        [DllImport("__Internal")]
        static extern void LCAppleRevokeStart(string hashedNonce, NativeCallback callback);
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _pending = null;
            _revoking = null;
            _rawNonce = "";
        }

        /// <summary>
        /// Registers the source in an iOS player on iOS 13 or later (after <see cref="AccountProviders"/> is cleared
        /// on play start). The editor and Android register nothing here.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterOnDevice()
        {
            if (Application.platform != RuntimePlatform.IPhonePlayer)
                return;
#if UNITY_IOS && !UNITY_EDITOR
            try
            {
                if (LCAppleSignInAvailable() == 1)
                    AccountProviders.Register(new AppleNativeTokenSource());
            }
            catch (Exception)
            {
                // The bridge is not in this build: no Apple button.
            }
#endif
        }

        public void RequestToken(Action<ProviderToken> done)
        {
            if (done == null)
                return;
            if (_pending != null || _revoking != null)
            {
                done(new ProviderToken(string.Empty, string.Empty, string.Empty));
                return;
            }

            _rawNonce = NewNonce(32);
            _pending = done;
#if UNITY_IOS && !UNITY_EDITOR
            try
            {
                LCAppleSignInStart(Sha256Hex(_rawNonce), OnNative);
            }
            catch (Exception)
            {
                OnNative(StatusUnavailable, string.Empty);
            }
#else
            // No bridge outside an iOS player: the same answer the failed native call gave before.
            OnNative(StatusUnavailable, string.Empty);
#endif
        }

        /// <summary>Apple's sheet once more; Firebase's iOS library then ends the link with the fresh code. No token comes back here.</summary>
        public void Revoke(Action<ProviderRevocation> done)
        {
            if (done == null)
                return;
            if (!Ask(done))
                return;
#if UNITY_IOS && !UNITY_EDITOR
            try
            {
                LCAppleRevokeStart(Sha256Hex(NewNonce(32)), OnRevoked);
            }
            catch (Exception)
            {
                OnRevoked(StatusUnavailable, string.Empty);
            }
#else
            OnRevoked(StatusUnavailable, string.Empty);
#endif
        }

        /// <summary>
        /// Keeps who waits for the answer; true when Apple's sheet has to open for it. A link that is already being ended (the
        /// player cancelled that deletion and confirmed again) answers the new one, and the earlier one is over.
        /// </summary>
        internal static bool Ask(Action<ProviderRevocation> done)
        {
            if (_pending != null)
            {
                done(ProviderRevocation.Unconfirmed);
                return false;
            }

            var earlier = _revoking;
            _revoking = done;
            earlier?.Invoke(ProviderRevocation.Cancelled);
            return earlier == null;
        }

        [AOT.MonoPInvokeCallback(typeof(NativeCallback))]
        internal static void OnRevoked(int status, string nothing)
        {
            var done = _revoking;
            _revoking = null;
            done?.Invoke(RevocationOf(status));
        }

        internal static ProviderRevocation RevocationOf(int status)
        {
            return status == StatusToken ? ProviderRevocation.Done
                : status == StatusCancelled ? ProviderRevocation.Cancelled
                : status == StatusUnconfirmed ? ProviderRevocation.Unconfirmed
                : ProviderRevocation.Failed;
        }

        [AOT.MonoPInvokeCallback(typeof(NativeCallback))]
        static void OnNative(int status, string identityToken)
        {
            var done = _pending;
            var nonce = _rawNonce;
            _pending = null;
            _rawNonce = "";
            done?.Invoke(TokenOf(status, identityToken, nonce));
        }

        /// <summary>The bridge's answer as a token: a cancelled sheet is a cancel, anything else without a token a failure.</summary>
        internal static ProviderToken TokenOf(int status, string identityToken, string rawNonce)
        {
            if (status == StatusCancelled)
                return ProviderToken.Cancel;
            if (status != StatusToken || string.IsNullOrEmpty(identityToken))
                return new ProviderToken(string.Empty, string.Empty, string.Empty);
            return new ProviderToken(identityToken, rawNonce ?? string.Empty, string.Empty);
        }

        /// <summary>A random nonce from the OS's cryptographic generator, in Apple's and Firebase's safe characters.</summary>
        internal static string NewNonce(int length)
        {
            var bytes = new byte[length];
            using (var random = RandomNumberGenerator.Create())
                random.GetBytes(bytes);
            var chars = new char[length];
            for (var i = 0; i < length; i++)
                chars[i] = NonceCharacters[bytes[i] % NonceCharacters.Length];
            return new string(chars);
        }

        /// <summary>The lowercase hex SHA-256 of <paramref name="value"/> (UTF-8): what Apple's request carries.</summary>
        internal static string Sha256Hex(string value)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
                var text = new StringBuilder(hash.Length * 2);
                for (var i = 0; i < hash.Length; i++)
                    text.Append(hash[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
                return text.ToString();
            }
        }
    }
}
