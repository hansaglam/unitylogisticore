using System;
using System.Threading.Tasks;
using Firebase.Auth;
using Firebase.Extensions;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// İ7 switch for Apple/Google sign-in in the game UI. v2.0 plan G3 (owner, 21 Dec): on, so Settings → Account
    /// shows the Apple and Google buttons to a guest and the linked provider and "Sign out" to a signed-in player.
    /// A provider's button works only once its token source exists (G4, docs/release/giris.md); until then it shows
    /// disabled. Delete account (İ9) never followed this switch. Tests set it as they need and put it back.
    /// Same pattern as AnalyticsUpload.Enabled and UiFeatures.RewardedAds.
    /// </summary>
    internal static class AccountFeatures
    {
        /// <summary>The switch's value in v2.0 (plan G3): on.</summary>
        internal const bool V20Default = true;

        /// <summary>True when the account UI (sign in with Apple or Google, sign out) may be shown.</summary>
        internal static bool SignIn { get; set; } = V20Default;

        /// <summary>
        /// The web page where a player can ask for deletion without the app (Google Play requirement; the same URL
        /// goes into Play Console → Data safety). Empty until the owner publishes the page; while empty the
        /// delete dialog shows no web line.
        /// </summary>
        internal const string DeletionWebUrl = "";

        /// <summary>The privacy policy on the web; both stores want it inside the app too. Empty until the owner gives the address; the help card then hides its button.</summary>
        internal const string PrivacyUrl = "";

        /// <summary>The public support address (owner, 21 Dec; the same one as on the deletion page and in the stores).</summary>
        internal const string SupportEmail = "ethemsincarbusiness@gmail.com";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            SignIn = V20Default;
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

    internal enum ProviderRevocation
    {
        Done = 0,
        /// <summary>The player closed the provider's sheet.</summary>
        Cancelled = 1,
        /// <summary>The player confirmed, but the link could not be ended.</summary>
        Failed = 2,
        /// <summary>The provider's sheet ended without the player's yes or no (no Apple account on the phone, for one).</summary>
        Unconfirmed = 3
    }

    /// <summary>
    /// A token source that can also end the app's link to the provider account. Apple wants it when a player who signed in
    /// with Apple deletes the account (ACCOUNT_CONTRACT).
    /// </summary>
    internal interface IProviderRevoker
    {
        void Revoke(Action<ProviderRevocation> done);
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
            : this(outcome, uid, null)
        {
        }

        public AccountSignInResult(AccountSignInOutcome outcome, string uid, Action<Action<AccountSignInResult>> switchAccount)
        {
            Outcome = outcome;
            Uid = uid ?? "";
            SwitchAccount = outcome == AccountSignInOutcome.Collision ? switchAccount : null;
        }

        public AccountSignInOutcome Outcome { get; }
        public string Uid { get; }

        /// <summary>
        /// G2 (owner, 21 Dec): after a <see cref="AccountSignInOutcome.Collision"/> the player chooses. This signs in to
        /// the provider account's own user (its company), leaving the guest user as it is: nothing is merged or
        /// deleted. Null for every other outcome. Called only on the player's tap, never by the client itself.
        /// </summary>
        internal Action<Action<AccountSignInResult>> SwitchAccount { get; }

        public bool CanSwitch => SwitchAccount != null;
        public bool Succeeded => Outcome == AccountSignInOutcome.SignedIn || Outcome == AccountSignInOutcome.Linked;
    }

    /// <summary>What the signed-in Firebase user is linked to: nothing (no user, or a guest), Apple, Google or another provider.</summary>
    internal enum AccountLink
    {
        None = 0,
        Apple = 1,
        Google = 2,
        /// <summary>Signed in with another provider: in practice the emulator's synthetic e-mail test user.</summary>
        Other = 3
    }

    /// <summary>
    /// The sign-in seam the UI talks to. Implementations never log tokens, e-mail addresses or UIDs.
    /// </summary>
    internal interface IAccountAuthenticator
    {
        bool IsAvailable(AccountProvider provider);
        void SignIn(AccountProvider provider, Action<AccountSignInResult> done);

        /// <summary>
        /// "Continue as guest" (owner, 22 Dec): an anonymous Firebase session, so the backend reads carry a user. Keeps an
        /// existing session (guest or linked) instead of making a second user.
        /// </summary>
        void SignInAsGuest(Action<AccountSignInResult> done);

        bool IsSignedIn { get; }

        /// <summary>The provider the current user is linked to; <see cref="AccountLink.None"/> for a guest (anonymous) or no user.</summary>
        AccountLink Link { get; }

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
        internal const string GoogleProviderId = "google.com";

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

        /// <summary>
        /// A provider's button: the flag, a token source on this device and, G4, a Firebase app this build may use
        /// (the emulator today; the live project only after the live switch). Without one the native sheet is never
        /// opened for a sign-in that cannot finish.
        /// </summary>
        public bool IsAvailable(AccountProvider provider) => AccountProviders.IsAvailable(provider) && _auth() != null;

        public bool IsSignedIn
        {
            get
            {
                var auth = _auth();
                return auth != null && auth.CurrentUser != null;
            }
        }

        public AccountLink Link
        {
            get
            {
                var auth = _auth();
                var user = auth != null ? auth.CurrentUser : null;
                if (user == null || user.IsAnonymous)
                    return AccountLink.None;
                return LinkOf(ProviderIds(user));
            }
        }

        static System.Collections.Generic.IEnumerable<string> ProviderIds(FirebaseUser user)
        {
            foreach (var info in user.ProviderData)
            {
                if (info != null)
                    yield return info.ProviderId;
            }
        }

        /// <summary>Pure: a non-anonymous user's link from its provider ids (Apple first, then Google, else another).</summary>
        internal static AccountLink LinkOf(System.Collections.Generic.IEnumerable<string> providerIds)
        {
            var google = false;
            if (providerIds != null)
            {
                foreach (var id in providerIds)
                {
                    if (id == AppleProviderId)
                        return AccountLink.Apple;
                    if (id == GoogleProviderId)
                        google = true;
                }
            }

            return google ? AccountLink.Google : AccountLink.Other;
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
            var link = LinksToCurrentUser(current != null, current != null && current.IsAnonymous);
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
                    if (link && IsCollision(t.Exception))
                    {
                        // G2: the credential Firebase hands back (a nonce-bound Apple token is used once), else ours.
                        var other = UpdatedCredential(t.Exception) ?? credential;
                        done(new AccountSignInResult(AccountSignInOutcome.Collision, "", next => SwitchTo(auth, other, next)));
                        return;
                    }

                    LogFailure(link ? "link" : "sign-in", t.Exception);
                    done(new AccountSignInResult(AccountSignInOutcome.Failed, ""));
                    return;
                }

                done(new AccountSignInResult(link ? AccountSignInOutcome.Linked : AccountSignInOutcome.SignedIn, t.Result.User.UserId));
            });
        }

        /// <summary>G2: signs in to the provider account's own user; the guest user stays as it is (not deleted).</summary>
        static void SwitchTo(FirebaseAuth auth, Credential credential, Action<AccountSignInResult> done)
        {
            if (done == null)
                return;
            Task<AuthResult> task;
            try
            {
                task = auth.SignInAndRetrieveDataWithCredentialAsync(credential);
            }
            catch (Exception)
            {
                done(new AccountSignInResult(AccountSignInOutcome.Failed, ""));
                return;
            }

            task.ContinueWithOnMainThread(t =>
            {
                var ok = !t.IsCanceled && !t.IsFaulted && t.Result != null && t.Result.User != null;
                if (!ok)
                    LogFailure("switch", t.Exception);
                done(new AccountSignInResult(ok ? AccountSignInOutcome.SignedIn : AccountSignInOutcome.Failed, ok ? t.Result.User.UserId : ""));
            });
        }

        /// <summary>
        /// Owner, 22 Dec: "Continue as guest" signs in anonymously. Only where this build has a Firebase app
        /// (<see cref="FirebaseClient.SdkAppReady"/>: the validated local emulator today, the live project only after
        /// the live switch), so the decision follows the environment, not a build flag. Never a second user.
        /// </summary>
        public void SignInAsGuest(Action<AccountSignInResult> done)
        {
            if (done == null)
                return;
            var auth = _auth();
            var current = auth != null ? auth.CurrentUser : null;
            switch (GuestStepFor(auth != null, current != null))
            {
                case GuestStep.Unavailable:
                    done(new AccountSignInResult(AccountSignInOutcome.Unavailable, ""));
                    return;
                case GuestStep.KeepSession:
                    done(new AccountSignInResult(AccountSignInOutcome.SignedIn, current.UserId));
                    return;
            }

            Task<AuthResult> task;
            try
            {
                task = auth.SignInAnonymouslyAsync();
            }
            catch (Exception)
            {
                done(new AccountSignInResult(AccountSignInOutcome.Failed, ""));
                return;
            }

            task.ContinueWithOnMainThread(t =>
            {
                var ok = !t.IsCanceled && !t.IsFaulted && t.Result != null && t.Result.User != null;
                if (!ok)
                    LogFailure("guest", t.Exception);
                done(new AccountSignInResult(ok ? AccountSignInOutcome.SignedIn : AccountSignInOutcome.Failed, ok ? t.Result.User.UserId : ""));
            });
        }

        internal enum GuestStep
        {
            /// <summary>No Firebase app in this build or environment: the guest plays on in the demo.</summary>
            Unavailable = 0,

            /// <summary>A user is already signed in (a guest from an earlier run, or a linked player): kept.</summary>
            KeepSession = 1,

            /// <summary>No user yet: a new anonymous one.</summary>
            SignInAnonymously = 2
        }

        /// <summary>Pure: what "Continue as guest" does.</summary>
        internal static GuestStep GuestStepFor(bool hasFirebaseAuth, bool hasUser)
        {
            if (!hasFirebaseAuth)
                return GuestStep.Unavailable;
            return hasUser ? GuestStep.KeepSession : GuestStep.SignInAnonymously;
        }

        /// <summary>
        /// Pure (owner, 22 Dec, item 4): a provider sign-in links to the current user when it is a guest (anonymous), so
        /// the UID and its company stay (IDENTITY_CONTRACT); otherwise it signs in.
        /// </summary>
        internal static bool LinksToCurrentUser(bool hasUser, bool isAnonymous)
        {
            return hasUser && isAnonymous;
        }

        static Credential UpdatedCredential(AggregateException exception)
        {
            if (exception == null)
                return null;
            foreach (var inner in exception.Flatten().InnerExceptions)
            {
                if (inner is FirebaseAccountLinkException linkException && linkException.UserInfo != null)
                {
                    var updated = linkException.UserInfo.UpdatedCredential;
                    if (updated != null && updated.IsValid())
                        return updated;
                }
            }

            return null;
        }

        /// <summary>
        /// Pure: Firebase's own error number for a failed sign-in (<see cref="AuthError"/>), 0 when it gave none. The only
        /// thing a failed sign-in writes to the log: no token, no e-mail, no user id, and not Firebase's message either.
        /// </summary>
        internal static int FirebaseCode(AggregateException exception)
        {
            if (exception == null)
                return 0;
            foreach (var inner in exception.Flatten().InnerExceptions)
            {
                if (inner is Firebase.FirebaseException firebase && firebase.ErrorCode != 0)
                    return firebase.ErrorCode;
            }

            return 0;
        }

        static void LogFailure(string step, AggregateException exception)
        {
            GameLog.Error("Account", step + " failed, Firebase code " + FirebaseCode(exception).ToString(System.Globalization.CultureInfo.InvariantCulture));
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
