using System;
using System.Threading.Tasks;
using Firebase.Auth;
using Firebase.Extensions;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// İ7 switch for Apple/Google sign-in and account deletion in the game UI. Default false: Settings shows no
    /// account rows, the sign-in panel is never opened and the game behaves exactly as before. It is turned on at
    /// the live launch (İ9) together with moving <c>deleteMyAccount</c> into the backend's LIVE_CALLABLES, once a
    /// provider token source (native bridge or plugin, docs/release/giris.md) exists. Tests may turn it on and must
    /// turn it off again. Same pattern as AnalyticsUpload.Enabled and UiFeatures.RewardedAds.
    /// </summary>
    internal static class AccountFeatures
    {
        /// <summary>True only when the account UI (sign in, delete account) may be shown. Default false.</summary>
        internal static bool SignIn { get; set; }

        /// <summary>
        /// The web page where a player can ask for deletion without the app (Google Play requirement; the same URL
        /// goes into Play Console → Data safety). Empty until the owner publishes the page; while empty the
        /// delete dialog shows no web line.
        /// </summary>
        internal const string DeletionWebUrl = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            SignIn = false;
            AccountProviders.Clear();
        }
    }

    internal enum AccountProvider
    {
        Apple = 0,
        Google = 1
    }

    /// <summary>What a provider's native flow hands back: the OpenID ID token (and Apple's raw nonce).</summary>
    internal readonly struct ProviderToken
    {
        // Backing fields so default(ProviderToken), which a source hands back for "no token", reads as empty strings
        // instead of null (HasToken threw a NullReferenceException on it).
        readonly string _idToken;
        readonly string _rawNonce;
        readonly string _accessToken;

        public ProviderToken(string idToken, string rawNonce, string accessToken)
        {
            _idToken = idToken ?? "";
            _rawNonce = rawNonce ?? "";
            _accessToken = accessToken ?? "";
            Cancelled = false;
        }

        ProviderToken(bool cancelled)
        {
            _idToken = "";
            _rawNonce = "";
            _accessToken = "";
            Cancelled = cancelled;
        }

        public static ProviderToken Cancel => new ProviderToken(true);

        public string IdToken => _idToken ?? "";
        public string RawNonce => _rawNonce ?? "";
        public string AccessToken => _accessToken ?? "";
        public bool Cancelled { get; }
        public bool HasToken => !Cancelled && IdToken.Length > 0;
    }

    /// <summary>
    /// Gets a provider's ID token on this device. Nothing implements it in the player today: Sign in with Apple and
    /// Google Sign-In need native code or a plugin (owner decision, docs/release/giris.md). The editor registers
    /// an emulator source that makes unsigned JSON tokens, which only the Auth emulator accepts.
    /// </summary>
    internal interface IProviderTokenSource
    {
        AccountProvider Provider { get; }
        void RequestToken(Action<ProviderToken> done);
    }

    /// <summary>The registered token source per provider. Cleared on play start.</summary>
    internal static class AccountProviders
    {
        static readonly IProviderTokenSource[] Sources = new IProviderTokenSource[2];

        internal static void Register(IProviderTokenSource source)
        {
            if (source == null)
                return;
            var index = (int)source.Provider;
            if (index >= 0 && index < Sources.Length)
                Sources[index] = source;
        }

        internal static IProviderTokenSource Get(AccountProvider provider)
        {
            var index = (int)provider;
            return index >= 0 && index < Sources.Length ? Sources[index] : null;
        }

        internal static void Clear()
        {
            for (var i = 0; i < Sources.Length; i++)
                Sources[i] = null;
        }

        /// <summary>A provider's button shows only with the flag on and a token source for it.</summary>
        internal static bool IsAvailable(AccountProvider provider)
        {
            return AccountFeatures.SignIn && Get(provider) != null;
        }
    }

    internal enum AccountSignInOutcome
    {
        SignedIn = 0,
        Linked = 1,
        Cancelled = 2,
        Unavailable = 3,
        /// <summary>The provider account already belongs to another Firebase user; nothing was merged.</summary>
        Collision = 4,
        Failed = 5
    }

    internal readonly struct AccountSignInResult
    {
        public AccountSignInResult(AccountSignInOutcome outcome, string uid)
        {
            Outcome = outcome;
            Uid = uid ?? "";
        }

        public AccountSignInOutcome Outcome { get; }
        public string Uid { get; }
        public bool Succeeded => Outcome == AccountSignInOutcome.SignedIn || Outcome == AccountSignInOutcome.Linked;
    }

    /// <summary>
    /// The sign-in seam the UI talks to. Implementations never log tokens, e-mail addresses or UIDs.
    /// </summary>
    internal interface IAccountAuthenticator
    {
        bool IsAvailable(AccountProvider provider);
        void SignIn(AccountProvider provider, Action<AccountSignInResult> done);
        bool IsSignedIn { get; }
        void SignOut();
    }

    /// <summary>
    /// Firebase Auth implementation. A provider sign-in builds a credential from the token source's ID token
    /// (Google: <c>GoogleAuthProvider.GetCredential</c>; Apple: <c>OAuthProvider.GetCredential("apple.com", idToken,
    /// rawNonce, accessToken)</c>). With an anonymous user signed in, the credential is linked so the UID and the
    /// company stay (IDENTITY_CONTRACT); a collision is reported, never merged. Otherwise it signs in.
    /// The existing emulator e-mail/password path is <see cref="SignInWithEmulatorPassword"/>.
    /// </summary>
    internal sealed class FirebaseAccountAuthenticator : IAccountAuthenticator
    {
        internal const string AppleProviderId = "apple.com";

        readonly Func<FirebaseAuth> _auth;

        public FirebaseAccountAuthenticator(Func<FirebaseAuth> auth = null)
        {
            _auth = auth ?? DefaultAuth;
        }

        static FirebaseAuth DefaultAuth()
        {
            if (!FirebaseClient.SdkAppReady)
                return null;
            try
            {
                return FirebaseAuth.DefaultInstance;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public bool IsAvailable(AccountProvider provider) => AccountProviders.IsAvailable(provider);

        public bool IsSignedIn
        {
            get
            {
                var auth = _auth();
                return auth != null && auth.CurrentUser != null;
            }
        }

        public void SignIn(AccountProvider provider, Action<AccountSignInResult> done)
        {
            if (done == null)
                return;
            var source = AccountProviders.Get(provider);
            var auth = _auth();
            if (!AccountFeatures.SignIn || source == null || auth == null)
            {
                done(new AccountSignInResult(AccountSignInOutcome.Unavailable, ""));
                return;
            }

            source.RequestToken(token =>
            {
                if (!token.HasToken)
                {
                    done(new AccountSignInResult(token.Cancelled ? AccountSignInOutcome.Cancelled : AccountSignInOutcome.Failed, ""));
                    return;
                }

                Credential credential;
                try
                {
                    credential = BuildCredential(provider, token);
                }
                catch (Exception)
                {
                    done(new AccountSignInResult(AccountSignInOutcome.Failed, ""));
                    return;
                }

                Complete(auth, credential, done);
            });
        }

        internal static Credential BuildCredential(AccountProvider provider, ProviderToken token)
        {
            if (provider == AccountProvider.Google)
                return GoogleAuthProvider.GetCredential(token.IdToken, token.AccessToken.Length > 0 ? token.AccessToken : null);
            return OAuthProvider.GetCredential(AppleProviderId, token.IdToken,
                token.RawNonce.Length > 0 ? token.RawNonce : null,
                token.AccessToken.Length > 0 ? token.AccessToken : null);
        }

        static void Complete(FirebaseAuth auth, Credential credential, Action<AccountSignInResult> done)
        {
            var current = auth.CurrentUser;
            var link = current != null && current.IsAnonymous;
            Task<AuthResult> task;
            try
            {
                task = link ? current.LinkWithCredentialAsync(credential) : auth.SignInAndRetrieveDataWithCredentialAsync(credential);
            }
            catch (Exception)
            {
                done(new AccountSignInResult(AccountSignInOutcome.Failed, ""));
                return;
            }

            task.ContinueWithOnMainThread(t =>
            {
                if (t.IsCanceled || t.IsFaulted || t.Result == null || t.Result.User == null)
                {
                    done(new AccountSignInResult(link && IsCollision(t.Exception) ? AccountSignInOutcome.Collision : AccountSignInOutcome.Failed, ""));
                    return;
                }

                done(new AccountSignInResult(link ? AccountSignInOutcome.Linked : AccountSignInOutcome.SignedIn, t.Result.User.UserId));
            });
        }

        static bool IsCollision(AggregateException exception)
        {
            if (exception == null)
                return false;
            foreach (var inner in exception.Flatten().InnerExceptions)
            {
                if (inner is FirebaseAccountLinkException)
                    return true;
                if (inner is Firebase.FirebaseException firebase &&
                    (firebase.ErrorCode == (int)AuthError.CredentialAlreadyInUse || firebase.ErrorCode == (int)AuthError.AccountExistsWithDifferentCredentials))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Today's path (emulator only): the synthetic editor test user's e-mail/password sign-in. Refuses any
        /// other e-mail; the caller checks the emulator gate first (EmulatorAuthTestGate).
        /// </summary>
        internal static Task<AuthResult> SignInWithEmulatorPassword(FirebaseAuth auth, string email, string password)
        {
            if (auth == null || !ClientEmulatorAuthPolicy.IsSyntheticTestEmail(email) || string.IsNullOrEmpty(password))
                throw new InvalidOperationException("emulator password sign-in refused");
            return auth.SignInWithEmailAndPasswordAsync(email, password);
        }

        public void SignOut()
        {
            var auth = _auth();
            if (auth != null)
                auth.SignOut();
        }
    }
}
