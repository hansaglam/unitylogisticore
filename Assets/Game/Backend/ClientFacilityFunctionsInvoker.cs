using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;
using Firebase.Functions;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Firebase Functions adapters for the facility callables, following <see cref="ClientFunctionsReadInvoker"/>
    /// and <see cref="ClientFunctionsCommandInvoker"/>. Reads pass <see cref="ClientReadAuthorization.AllowsLiveReads(ClientEnvironmentSettings, ClientBackendStatus)"/> (approved local emulator, or Production with both launch switches on; off).
    /// Commands stay behind <see cref="ClientCommandAuthorization.AllowsDispatch"/>, closed while
    /// <see cref="ClientLaunchSwitches.LiveCommands"/> is off, so they fail with LIVE_HOLD until the owner opens live commands. Offline tests never call these; they
    /// inject fake invokers into the facility sessions instead.
    /// </summary>
    public static class ClientFacilityFunctionsInvoker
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

        /// <summary>The backend status the facility sessions gate on.</summary>
        public static ClientBackendStatus CurrentStatus => FirebaseClient.Current;

        /// <summary>True when Firebase Auth has a signed-in user. The UID itself is never read or logged here.</summary>
        public static bool HasSignedInUser()
        {
            if (!FirebaseClient.SdkAppReady)
                return false;
            try
            {
                var auth = FirebaseAuth.DefaultInstance;
                return auth != null && auth.CurrentUser != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// True when a facility read could go out now: live reads are allowed (ClientReadAuthorization), the SDK is ready and a
        /// user is signed in. The facility scene uses the local demo backend when this is false.
        /// </summary>
        public static bool SessionReady()
        {
            return ClientReadAuthorization.AllowsLiveReads(ClientJobsRuntime.Settings, FirebaseClient.Current)
                && FirebaseClient.SdkAppReady
                && HasSignedInUser();
        }

        public static void Read(
            string callable,
            IReadOnlyDictionary<string, object> payload,
            Action<object> completed,
            Action<Exception> failed)
        {
            if (failed == null)
                return;
            if (!ClientFacilityCallables.IsRead(callable) || !ClientFacilityRequests.TryValidateReadRequest(payload))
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

            Call(callable, payload, completed, failed);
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
            if (!ClientFacilityRequests.TryValidateCommandRequest(callable, request))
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
            Call(callable, request, completed, failed);
        }

        internal static void Call(
            string callable,
            IReadOnlyDictionary<string, object> data,
            Action<object> completed,
            Action<Exception> failed)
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
                            failed(task.Exception != null ? task.Exception.GetBaseException() : new InvalidOperationException("fault"));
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
