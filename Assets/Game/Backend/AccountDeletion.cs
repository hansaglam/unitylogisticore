using System;
using System.Collections.Generic;
using System.Globalization;
using Firebase;
using Firebase.Extensions;
using Firebase.Functions;

namespace LogistiCore.Backend
{
    /// <summary>ACCOUNT_CONTRACT request and typed-confirmation rules. No game rule lives here.</summary>
    internal static class AccountDeletionRequest
    {
        internal const string Callable = "deleteMyAccount";
        internal const string Confirmation = "DELETE_MY_ACCOUNT";

        /// <summary>The whole payload: protocol version and the server-side confirmation word, nothing else.</summary>
        internal static IReadOnlyDictionary<string, object> Build()
        {
            return new Dictionary<string, object>
            {
                { "protocolVersion", ClientProtocol.Version },
                { "confirmation", Confirmation }
            };
        }

        /// <summary>
        /// True when the player typed the language's delete word (DELETE, SİL, LÖSCHEN). Case and surrounding spaces
        /// do not matter, and the Turkish dotted/dotless i are folded so "sil" matches "SİL".
        /// </summary>
        internal static bool Matches(string typed, string word)
        {
            var a = Fold(typed);
            var b = Fold(word);
            return b.Length > 0 && string.Equals(a, b, StringComparison.Ordinal);
        }

        static string Fold(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";
            var trimmed = value.Trim().Replace('İ', 'I').Replace('ı', 'i');
            return trimmed.ToUpperInvariant();
        }

        /// <summary>True for an envelope whose result is exactly { deleted: true }.</summary>
        internal static bool IsDeleted(object raw)
        {
            if (!ClientEnvelope.TryParse(raw, out var envelope, out _))
                return false;
            if (!ClientValue.TryMap(envelope.Result, out var result))
                return false;
            return ClientValue.TryBool(ClientValue.Get(result, "deleted"), out var deleted) && deleted;
        }

        /// <summary>The backend's details.code from a failure, "INTERNAL" when there is none.</summary>
        internal static string ErrorCode(Exception exception)
        {
            if (exception is AggregateException aggregate)
                exception = aggregate.GetBaseException();
            if (exception is ClientCommandException command && command.DetailsCode.Length > 0)
                return command.DetailsCode;
            if (exception is FunctionsException functions)
            {
                // The backend's CommandError uses its details code as the message (commands.ts).
                var message = functions.Message ?? "";
                if (IsCode(message))
                    return message;
                return functions.ErrorCode.ToString().ToUpper(CultureInfo.InvariantCulture);
            }

            return exception is TimeoutException ? "RETRY_LATER" : "INTERNAL";
        }

        static bool IsCode(string value)
        {
            if (value.Length < 2 || value.Length > 64 || value[0] < 'A' || value[0] > 'Z')
                return false;
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (!(c >= 'A' && c <= 'Z') && c != '_')
                    return false;
            }

            return true;
        }
    }

    internal enum AccountDeletionState
    {
        Idle = 0,
        Busy = 1,
        Deleted = 2,
        Failed = 3
    }

    /// <summary>
    /// One deleteMyAccount call per tap. Never retried automatically (CLAUDE.md: commands are not auto-retried);
    /// after a failure the player may tap again. On success the local session is signed out, which clears the read
    /// caches through Auth StateChanged (ClientJobsRuntime). Rejects the call unless the typed word matches.
    /// A player signed in with Apple confirms with Apple first (<c>unlink</c>): closing that sheet deletes nothing, and a link
    /// that could not be ended does not stop the deletion, which is the player's right. A sheet that ended without the player's
    /// answer stops the first try only: the next tap goes on without Apple. Until the call is out, <see cref="Cancel"/> ends it.
    /// </summary>
    internal sealed class AccountDeletionSession
    {
        readonly ClientCommandAsyncInvoker _invoker;
        readonly Action _signOut;
        readonly IProviderRevoker _unlink;
        int _invokes;
        int _asked;
        bool _unconfirmed;

        public AccountDeletionSession(ClientCommandAsyncInvoker invoker, Action signOut, IProviderRevoker unlink = null)
        {
            _invoker = invoker;
            _signOut = signOut;
            _unlink = unlink;
        }

        /// <summary>The provider asks the player once more before the deletion goes out.</summary>
        public bool AsksProvider => _unlink != null;

        public AccountDeletionState State { get; private set; }
        public string ErrorCode { get; private set; } = "";
        public int InvokeCount => _invokes;

        /// <summary>The call is on its way and its answer is not here yet: it can no longer be taken back.</summary>
        public bool Sent { get; private set; }
        public event Action<AccountDeletionState> Changed;

        /// <summary>Starts the call when the word matches and nothing is in flight. Returns whether it started.</summary>
        public bool TryStart(string typed, string word)
        {
            if (State == AccountDeletionState.Busy || State == AccountDeletionState.Deleted)
                return false;
            if (!AccountDeletionRequest.Matches(typed, word) || _invoker == null)
                return false;

            ErrorCode = "";
            Set(AccountDeletionState.Busy);
            if (_unlink == null)
            {
                Send();
                return true;
            }

            var ask = ++_asked;
            _unlink.Revoke(outcome =>
            {
                if (ask != _asked || Sent || State != AccountDeletionState.Busy)
                    return;
                if (outcome == ProviderRevocation.Cancelled)
                {
                    Set(AccountDeletionState.Idle);
                }
                else if (outcome == ProviderRevocation.Unconfirmed && !_unconfirmed)
                {
                    _unconfirmed = true;
                    ErrorCode = "PROVIDER_UNCONFIRMED";
                    Set(AccountDeletionState.Failed);
                }
                else
                {
                    Send();
                }
            });
            return true;
        }

        /// <summary>The player changed their mind while the provider was still being asked: nothing is sent. False once the call is out.</summary>
        public bool Cancel()
        {
            if (State != AccountDeletionState.Busy || Sent)
                return false;
            _asked++;
            Set(AccountDeletionState.Idle);
            return true;
        }

        void Send()
        {
            _invokes++;
            Sent = true;
            // The dialog learns that Cancel no longer helps.
            Set(AccountDeletionState.Busy);
            try
            {
                _invoker(AccountDeletionRequest.Callable, AccountDeletionRequest.Build(), OnCompleted, OnFailed);
            }
            catch (Exception exception)
            {
                OnFailed(exception);
            }
        }

        void OnCompleted(object raw)
        {
            if (State != AccountDeletionState.Busy)
                return;
            if (!AccountDeletionRequest.IsDeleted(raw))
            {
                ErrorCode = "INTERNAL";
                Set(AccountDeletionState.Failed);
                return;
            }

            try
            {
                _signOut?.Invoke();
            }
            catch (Exception)
            {
                // The account is gone on the server; a failed local sign-out must not report the deletion as failed.
            }

            Set(AccountDeletionState.Deleted);
        }

        void OnFailed(Exception exception)
        {
            if (State != AccountDeletionState.Busy)
                return;
            ErrorCode = AccountDeletionRequest.ErrorCode(exception);
            Set(AccountDeletionState.Failed);
        }

        void Set(AccountDeletionState state)
        {
            State = state;
            if (state != AccountDeletionState.Busy)
                Sent = false;
            Changed?.Invoke(state);
        }
    }

    /// <summary>
    /// The game's deleteMyAccount adapter. Behind <see cref="ClientCommandAuthorization.AllowsDispatch"/>, closed while
    /// <see cref="ClientLaunchSwitches.LiveCommands"/> is off (LIVE_HOLD) until the live launch; the editor emulator test calls the emulator through its own gate.
    /// </summary>
    internal static class ClientAccountFunctionsInvoker
    {
        internal static int CallAsyncAttempts { get; private set; }

        internal static void ResetForTests()
        {
            CallAsyncAttempts = 0;
        }

        internal static void Invoke(
            string callable,
            IReadOnlyDictionary<string, object> payload,
            Action<object> completed,
            Action<Exception> failed)
        {
            if (failed == null)
                return;
            if (callable != AccountDeletionRequest.Callable)
            {
                failed(new ClientCommandException("INVALID_ARGUMENT"));
                return;
            }

            if (!ClientCommandAuthorization.AllowsDispatch(
                    ClientJobsRuntime.Settings,
                    FirebaseClient.Current,
                    FirebaseClient.SdkAppReady))
            {
                failed(new ClientCommandException("LIVE_HOLD"));
                return;
            }

            CallAsyncAttempts++;
            Call(FirebaseApp.DefaultInstance, callable, payload, completed, failed);
        }

        /// <summary>One CallAsync on <paramref name="app"/>'s Functions; no retry.</summary>
        internal static void Call(
            FirebaseApp app,
            string callable,
            IReadOnlyDictionary<string, object> payload,
            Action<object> completed,
            Action<Exception> failed)
        {
            try
            {
                if (app == null)
                {
                    failed(new InvalidOperationException("app"));
                    return;
                }

                FirebaseFunctions.GetInstance(app, ClientProtocol.FunctionsRegion)
                    .GetHttpsCallable(callable)
                    .CallAsync(payload)
                    .ContinueWithOnMainThread(task =>
                    {
                        if (task.IsCanceled)
                        {
                            failed(new TimeoutException());
                            return;
                        }

                        if (task.IsFaulted)
                        {
                            failed(task.Exception != null ? task.Exception.GetBaseException() : new InvalidOperationException("fault"));
                            return;
                        }

                        completed?.Invoke(task.Result != null ? task.Result.Data : null);
                    });
            }
            catch (Exception exception)
            {
                failed(exception);
            }
        }
    }
}
