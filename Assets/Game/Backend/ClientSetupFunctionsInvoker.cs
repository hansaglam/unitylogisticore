using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Extensions;
using Firebase.Functions;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Firebase Functions adapters for <see cref="ClientCompanySetupSession"/>, following
    /// <see cref="ClientCityFunctionsInvoker"/>. Reads pass ClientReadAuthorization.AllowsLiveReads (the approved local
    /// emulator; Production only with both launch switches on, which are off). Commands pass
    /// <see cref="ClientCommandAuthorization.AllowsDispatch(string, ClientEnvironmentSettings, ClientBackendStatus, bool)"/>:
    /// the first-setup commands go out on the local emulator only; in Production they fail with LIVE_HOLD. A backend
    /// rejection comes back as a <see cref="ClientCommandException"/> carrying its details code (COMPANY_NAME_TOO_SHORT,
    /// FAILED_PRECONDITION, …) so the name screen can say why.
    /// </summary>
    public static class ClientSetupFunctionsInvoker
    {
        static int _commandDispatchAttempts;
        static int _commandCallAsyncAttempts;

        public static int CommandDispatchAttempts => _commandDispatchAttempts;
        public static int CommandCallAsyncAttempts => _commandCallAsyncAttempts;

        internal static void ResetForTests()
        {
            _commandDispatchAttempts = 0;
            _commandCallAsyncAttempts = 0;
        }

        public static void Read(
            string callable,
            IReadOnlyDictionary<string, object> payload,
            Action<object> completed,
            Action<Exception> failed)
        {
            if (failed == null)
                return;
            if (!ClientSetupCallables.IsRead(callable) || !ClientSetupRequests.TryValidateReadRequest(payload))
            {
                failed(new InvalidOperationException("command"));
                return;
            }

            if (!ClientReadAuthorization.AllowsLiveReads(ClientJobsRuntime.Settings, FirebaseClient.Current)
                || !FirebaseClient.SdkAppReady)
            {
                failed(new InvalidOperationException("hold"));
                return;
            }

            Call(callable, payload, completed, failed, false);
        }

        public static void Command(
            string callable,
            IReadOnlyDictionary<string, object> request,
            Action<object> completed,
            Action<Exception> failed)
        {
            if (failed == null)
                return;
            _commandDispatchAttempts++;
            if (!ClientSetupRequests.TryValidateCommandRequest(callable, request))
            {
                failed(new ClientCommandException("INVALID_ARGUMENT"));
                return;
            }

            if (!ClientCommandAuthorization.AllowsDispatch(
                    callable,
                    ClientJobsRuntime.Settings,
                    FirebaseClient.Current,
                    FirebaseClient.SdkAppReady))
            {
                failed(new ClientCommandException("LIVE_HOLD"));
                return;
            }

            _commandCallAsyncAttempts++;
            Call(callable, request, completed, failed, true);
        }

        /// <summary>
        /// The backend's details code from a failed command: the backend's CommandError carries it as the message
        /// (commands.ts); empty when the failure has none (a transport error).
        /// </summary>
        internal static string DetailsCode(Exception exception)
        {
            if (exception is AggregateException aggregate)
                exception = aggregate.GetBaseException();
            if (exception is ClientCommandException command)
                return command.DetailsCode;
            if (exception is FunctionsException functions)
            {
                var message = functions.Message ?? "";
                return IsCode(message) ? message : "";
            }

            return "";
        }

        /// <summary>Pure: an upper-case details code (A–Z and _, 2–64 characters).</summary>
        internal static bool IsCode(string value)
        {
            if (value == null || value.Length < 2 || value.Length > 64 || value[0] < 'A' || value[0] > 'Z')
                return false;
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (!(c >= 'A' && c <= 'Z') && c != '_')
                    return false;
            }

            return true;
        }

        static void Call(
            string callable,
            IReadOnlyDictionary<string, object> data,
            Action<object> completed,
            Action<Exception> failed,
            bool command)
        {
            try
            {
                var app = FirebaseApp.DefaultInstance;
                if (app == null)
                {
                    failed(new InvalidOperationException("app"));
                    return;
                }

                var functions = FirebaseFunctions.GetInstance(app, ClientProtocol.FunctionsRegion);
                functions.GetHttpsCallable(callable)
                    .CallAsync(data)
                    .ContinueWithOnMainThread(task =>
                    {
                        if (task.IsCanceled)
                        {
                            failed(new TimeoutException());
                            return;
                        }

                        if (task.IsFaulted)
                        {
                            var error = task.Exception != null ? task.Exception.GetBaseException() : new InvalidOperationException("fault");
                            var code = command ? DetailsCode(error) : "";
                            failed(code.Length > 0 ? new ClientCommandException(code) : error);
                            return;
                        }

                        if (completed != null)
                            completed(task.Result != null ? task.Result.Data : null);
                    });
            }
            catch (Exception exception)
            {
                failed(exception);
            }
        }
    }
}
