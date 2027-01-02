using System;
using Firebase.Extensions;
using Firebase.Messaging;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// Firebase Cloud Messaging on a phone (v2.0 plan B1/B4). Used only when this build may use Firebase
    /// (<see cref="FirebaseClient.SdkAppReady"/>: the emulator today, the live project after the live switch), only
    /// when that app was created with the project's messaging sender id (<see cref="AvailableFor"/>), and only on iOS
    /// and Android players. Nothing is logged: no token, no message content.
    /// <list type="bullet">
    /// <item>Android 13+: the runtime POST_NOTIFICATIONS request (the FCM library declares the permission).</item>
    /// <item>iOS: <c>FirebaseMessaging.RequestPermissionAsync</c> registers for push. It ends with Apple's answer to the
    /// registration, not with the player's to the prompt (that is <see cref="DeviceNotifications"/>'s); push and background
    /// modes come from IosBuildCapabilities.</item>
    /// </list>
    /// </summary>
    internal sealed class FirebaseNotificationPlatform : INotificationPlatform
    {
        internal const string AndroidPermission = "android.permission.POST_NOTIFICATIONS";

        Action _opened;
        bool _started;

        public bool Available => AvailableFor(Application.isMobilePlatform, Application.isEditor, FirebaseClient.SdkAppReady, FirebaseClient.SdkAppHasMessagingSender);

        /// <summary>
        /// Pure: Messaging may start only on a phone player whose Firebase app is ready AND was created with a sender
        /// id. The iOS SDK ends the app with a native exception ("GCMSenderID must not be nil or empty") when FCM is
        /// configured without one, which no C# catch can stop; the emulator settings carry none, so there it is off.
        /// </summary>
        internal static bool AvailableFor(bool mobilePlayer, bool editor, bool sdkAppReady, bool hasMessagingSender)
        {
            return mobilePlayer && !editor && sdkAppReady && hasMessagingSender;
        }

        public void Start(Action opened)
        {
            _opened = opened;
            if (_started || !Available)
                return;
            _started = true;
            try
            {
                // The registration token is never read: the backend sends to topics only.
                FirebaseMessaging.MessageReceived += OnMessage;
            }
            catch (Exception)
            {
                _started = false;
            }
        }

        void OnMessage(object sender, MessageReceivedEventArgs e)
        {
            // A tap on a notification (the app opened or brought forward by it) opens the map; a message that
            // arrives while the game is open shows nothing here.
            if (e != null && e.Message != null && e.Message.NotificationOpened)
                _opened?.Invoke();
        }

        public void RequestPermission(Action<bool> done)
        {
            if (done == null)
                return;
            if (!Available)
            {
                done(false);
                return;
            }

            if (Application.platform == RuntimePlatform.Android)
            {
                RequestAndroid(done);
                return;
            }

            try
            {
                FirebaseMessaging.RequestPermissionAsync().ContinueWithOnMainThread(t => done(!t.IsFaulted && !t.IsCanceled));
            }
            catch (Exception)
            {
                done(false);
            }
        }

        /// <summary>Android 13+: the runtime request; older versions need none. Shared with <see cref="DeviceNotifications"/>.</summary>
        internal static void RequestAndroid(Action<bool> done)
        {
#if UNITY_ANDROID
            if (AndroidSdkLevel() < 33 || UnityEngine.Android.Permission.HasUserAuthorizedPermission(AndroidPermission))
            {
                done(true);
                return;
            }

            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ => done(true);
            callbacks.PermissionDenied += _ => done(false);
            UnityEngine.Android.Permission.RequestUserPermission(AndroidPermission, callbacks);
#else
            done(false);
#endif
        }

#if UNITY_ANDROID
        static int AndroidSdkLevel()
        {
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    return version.GetStatic<int>("SDK_INT");
            }
            catch (Exception)
            {
                return 0;
            }
        }
#endif

        public void Subscribe(string topic)
        {
            if (!Available || string.IsNullOrEmpty(topic))
                return;
            try
            {
                FirebaseMessaging.SubscribeAsync(topic);
            }
            catch (Exception)
            {
                // The next Tick after a change tries again; nothing else to do.
            }
        }

        public void Unsubscribe(string topic)
        {
            if (!Available || string.IsNullOrEmpty(topic))
                return;
            try
            {
                FirebaseMessaging.UnsubscribeAsync(topic);
            }
            catch (Exception)
            {
            }
        }
    }
}
