#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Auth;
using LogistiCore.Backend;
using LogistiCore.UI;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// İ7 Play Mode tool against the local emulators only (same gate as Emulator Auth Test): signs in with Google or
    /// Apple using the Auth emulator's JSON ID tokens, calls ensurePlayerIdentity, deletes the account with
    /// deleteMyAccount (typed confirmation, one call per click, never retried) and signs out. "Flag on" turns
    /// <see cref="AccountFeatures.SignIn"/> on for this Play session only (it resets when Play starts again) and
    /// registers the emulator token sources, so Settings shows its account rows and the sign-in panel its buttons.
    /// The game's own delete call stays behind LIVE_HOLD; this window calls the emulator directly.
    /// </summary>
    public sealed class AccountEmulatorTestWindow : EditorWindow
    {
        public const string MenuPath = "LogistiCore/Dev/Account Emulator Test";
        public const string NotEmulator = "Only the local Auth/Functions emulator is allowed.";

        [NonSerialized] string _status = "";
        [NonSerialized] string _typed = "";
        [NonSerialized] bool _busy;
        [NonSerialized] AccountDeletionSession _deletion;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            var window = GetWindow<AccountEmulatorTestWindow>("Account Emulator Test");
            window.minSize = new Vector2(380f, 360f);
            window.hideFlags = HideFlags.DontSave;
        }

        /// <summary>True in Play Mode on the local emulator with Firebase ready; otherwise the reason.</summary>
        internal static bool Allowed(out string fault)
        {
            if (!EmulatorAuthTestGate.TryAllow(EditorApplication.isPlaying, ClientEnvironmentSettings.Load(), FirebaseClient.Current, out fault))
                return false;
            if (FirebaseClient.Current.Decision != ClientConnectionDecision.ConnectToEmulator || !FirebaseClient.SdkAppReady)
            {
                fault = NotEmulator;
                return false;
            }

            fault = null;
            return true;
        }

        static bool EmulatorReady() => Allowed(out _);

        void OnEnable()
        {
            EditorApplication.update -= RepaintIfPlaying;
            EditorApplication.update += RepaintIfPlaying;
        }

        void OnDisable()
        {
            EditorApplication.update -= RepaintIfPlaying;
        }

        void RepaintIfPlaying()
        {
            if (EditorApplication.isPlaying)
                Repaint();
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("İ7 account test (local emulator)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Play Mode only, demo-logisticore-local emulator only. Google/Apple use the emulator's unsigned JSON " +
                "ID tokens (production rejects them). Delete account removes the signed-in emulator user's data and Auth user.",
                MessageType.Info);

            var allowed = Allowed(out var fault);
            if (!allowed)
                EditorGUILayout.HelpBox(fault ?? NotEmulator, MessageType.Warning);

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.TextField("Flag (AccountFeatures.SignIn)", AccountFeatures.SignIn ? "on (this Play session)" : "off");
            EditorGUILayout.TextField("Signed in", CurrentUserLabel());
            EditorGUI.EndDisabledGroup();

            using (new EditorGUI.DisabledScope(!allowed || _busy))
            {
                if (GUILayout.Button("Flag on + emulator token sources (this Play session)"))
                    TurnOn();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Sign in with Google (emulator)"))
                    SignIn(AccountProvider.Google);
                if (GUILayout.Button("Sign in with Apple (emulator)"))
                    SignIn(AccountProvider.Apple);
                EditorGUILayout.EndHorizontal();

                if (GUILayout.Button("ensurePlayerIdentity"))
                    Call(ClientCallableCatalog.EnsurePlayerIdentity, new Dictionary<string, object> { { "protocolVersion", ClientProtocol.Version } });

                EditorGUILayout.Space();
                _typed = EditorGUILayout.TextField("Type " + AccountDeletionRequest.Confirmation, _typed ?? "");
                if (GUILayout.Button("Delete account (deleteMyAccount)"))
                    Delete();
                if (GUILayout.Button("Sign out"))
                {
                    new FirebaseAccountAuthenticator().SignOut();
                    _status = "Signed out.";
                }
            }

            if (!string.IsNullOrEmpty(_status))
                EditorGUILayout.HelpBox(_status, MessageType.None);
        }

        static string CurrentUserLabel()
        {
            try
            {
                if (!FirebaseClient.SdkAppReady)
                    return "no";
                var user = FirebaseAuth.DefaultInstance != null ? FirebaseAuth.DefaultInstance.CurrentUser : null;
                if (user == null)
                    return "no";
                // Provider only: no UID, e-mail or token in the editor UI or logs.
                var provider = user.ProviderData != null ? string.Join(",", ProviderIds(user)) : "";
                return user.IsAnonymous ? "yes (anonymous)" : "yes (" + provider + ")";
            }
            catch (Exception)
            {
                return "no";
            }
        }

        static IEnumerable<string> ProviderIds(FirebaseUser user)
        {
            foreach (var info in user.ProviderData)
                yield return info.ProviderId;
        }

        static void TurnOn()
        {
            AccountFeatures.SignIn = true;
            AccountProviders.Register(new AccountEmulatorTokenSource(AccountProvider.Google, EmulatorReady));
            AccountProviders.Register(new AccountEmulatorTokenSource(AccountProvider.Apple, EmulatorReady));
        }

        void SignIn(AccountProvider provider)
        {
            if (!Allowed(out var fault))
            {
                _status = fault;
                return;
            }

            if (AccountProviders.Get(provider) == null)
                TurnOn();
            _busy = true;
            _status = "Signing in…";
            new FirebaseAccountAuthenticator().SignIn(provider, result =>
            {
                _busy = false;
                _status = "Sign-in: " + result.Outcome;
                Repaint();
            });
        }

        void Call(string callable, IReadOnlyDictionary<string, object> payload)
        {
            if (!Allowed(out var fault))
            {
                _status = fault;
                return;
            }

            _busy = true;
            ClientAccountFunctionsInvoker.Call(FirebaseApp.DefaultInstance, callable, payload,
                _ =>
                {
                    _busy = false;
                    _status = callable + ": ok";
                    Repaint();
                },
                error =>
                {
                    _busy = false;
                    _status = callable + ": " + AccountDeletionRequest.ErrorCode(error);
                    Repaint();
                });
        }

        void Delete()
        {
            if (!Allowed(out var fault))
            {
                _status = fault;
                return;
            }

            if (_deletion == null || _deletion.State == AccountDeletionState.Deleted)
            {
                _deletion = new AccountDeletionSession(
                    (callable, payload, completed, failed) => ClientAccountFunctionsInvoker.Call(FirebaseApp.DefaultInstance, callable, payload, completed, failed),
                    () => new FirebaseAccountAuthenticator().SignOut());
                _deletion.Changed += state =>
                {
                    _busy = state == AccountDeletionState.Busy;
                    _status = "deleteMyAccount: " + state + (state == AccountDeletionState.Failed ? " (" + _deletion.ErrorCode + ")" : "");
                    Repaint();
                };
            }

            if (!_deletion.TryStart(_typed, AccountDeletionRequest.Confirmation))
                _status = "Type " + AccountDeletionRequest.Confirmation + " first.";
            _typed = "";
        }
    }
}
#endif
