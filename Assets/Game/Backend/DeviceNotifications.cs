using System;
using UnityEngine;
#if UNITY_ANDROID
using Unity.Notifications.Android;
#elif UNITY_IOS
using Unity.Notifications.iOS;
#endif

namespace LogistiCore.Backend
{
    /// <summary>Notifications the phone shows by itself at a time, without a server: the phone in the game, a fake in tests.</summary>
    internal interface IDeviceNotifications
    {
        /// <summary>True in a phone build.</summary>
        bool Available { get; }

        /// <summary>The system prompt and the player's own answer to it; at once when it was answered before.</summary>
        void RequestPermission(Action<bool> done);

        /// <summary>Once a frame while an answer or a tap may still be on its way; cheap otherwise.</summary>
        void Pump();

        /// <summary>Shows a notification after <paramref name="wait"/>, only while the game is not in front.</summary>
        void Schedule(int slot, string channelName, string title, string text, TimeSpan wait, string mark);

        /// <summary>Takes back what waits in a slot.</summary>
        void Cancel(int slot);

        /// <summary>Clears what a slot already showed.</summary>
        void Clear(int slot);

        /// <summary>The phone's own settings keep the game from showing anything, whatever the switch here says.</summary>
        bool Blocked { get; }

        /// <summary>The phone's settings page for the game's notifications.</summary>
        void OpenSettings();

        /// <summary>The mark of the notification the player opened the game with; empty when none.</summary>
        string OpenedWith { get; }
    }

    /// <summary>
    /// Unity's Mobile Notifications (com.unity.mobile.notifications 2.4.3) on Android and iOS. The time is a wait from now,
    /// so a device clock that is minutes off moves nothing. Android schedules inexactly (no exact-alarm permission: the
    /// system may hold it back a few minutes to save battery). Nothing here goes to a server.
    /// </summary>
    internal sealed class DeviceNotifications : IDeviceNotifications
    {
        /// <summary>Android's channel, and the small white icon registered in ProjectSettings/NotificationsSettings.asset.</summary>
        internal const string Channel = "arrivals";
        internal const string SmallIcon = "lc_truck";

        /// <summary>The first notification id; the slots follow.</summary>
        const int FirstId = 4100;

        public bool Available => On(Application.isMobilePlatform, Application.isEditor);

        internal static bool On(bool mobilePlayer, bool editor)
        {
            return mobilePlayer && !editor;
        }

#if UNITY_ANDROID
        string _channelName = "";

        public void RequestPermission(Action<bool> done)
        {
            FirebaseNotificationPlatform.RequestAndroid(done);
        }

        public void Pump()
        {
        }

        public void Schedule(int slot, string channelName, string title, string text, TimeSpan wait, string mark)
        {
            if (!AndroidNotificationCenter.Initialize())
                return;
            if (_channelName != channelName)
            {
                // The name is what Android's own settings show; registering again only renames it.
                _channelName = channelName;
                AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(Channel, channelName, channelName, Importance.Default));
            }

            var note = new AndroidNotification(title, text, DateTime.Now + wait)
            {
                SmallIcon = SmallIcon,
                IntentData = mark,
                ShowInForeground = false,
                ShouldAutoCancel = true
            };
            AndroidNotificationCenter.SendNotificationWithExplicitID(note, Channel, FirstId + slot);
        }

        public void Cancel(int slot)
        {
            AndroidNotificationCenter.CancelScheduledNotification(FirstId + slot);
        }

        public void Clear(int slot)
        {
            AndroidNotificationCenter.CancelDisplayedNotification(FirstId + slot);
        }

        public bool Blocked => AndroidNotificationCenter.UserPermissionToPost != PermissionStatus.Allowed;

        public void OpenSettings()
        {
            AndroidNotificationCenter.OpenNotificationSettings();
        }

        public string OpenedWith
        {
            get
            {
                var opened = AndroidNotificationCenter.GetLastNotificationIntent();
                return opened == null || opened.Channel != Channel ? "" : opened.Notification.IntentData ?? "";
            }
        }
#elif UNITY_IOS
        AuthorizationRequest _request;
        Action<bool> _asked;

        public void RequestPermission(Action<bool> done)
        {
            if (_request != null)
                return;
            _asked = done;
            _request = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Sound | AuthorizationOption.Badge, false);
        }

        public void Pump()
        {
            if (_request == null || !_request.IsFinished)
                return;
            var granted = _request.Granted;
            var asked = _asked;
            _request.Dispose();
            _request = null;
            _asked = null;
            asked?.Invoke(granted);
        }

        public void Schedule(int slot, string channelName, string title, string text, TimeSpan wait, string mark)
        {
            iOSNotificationCenter.ScheduleNotification(new iOSNotification(Id(slot))
            {
                Title = title,
                Body = text,
                Data = mark,
                ShowInForeground = false,
                CategoryIdentifier = Channel,
                ThreadIdentifier = Channel,
                Trigger = new iOSNotificationTimeIntervalTrigger { TimeInterval = wait, Repeats = false }
            });
        }

        public void Cancel(int slot)
        {
            iOSNotificationCenter.RemoveScheduledNotification(Id(slot));
        }

        public void Clear(int slot)
        {
            iOSNotificationCenter.RemoveDeliveredNotification(Id(slot));
        }

        public bool Blocked => iOSNotificationCenter.GetNotificationSettings().AuthorizationStatus == AuthorizationStatus.Denied;

        public void OpenSettings()
        {
            iOSNotificationCenter.OpenNotificationSettings();
        }

        static string Id(int slot)
        {
            return (FirstId + slot).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        public string OpenedWith
        {
            get
            {
                var query = iOSNotificationCenter.QueryLastRespondedNotification();
                return query.State != QueryLastRespondedNotificationState.HaveRespondedNotification || query.Notification.ThreadIdentifier != Channel
                    ? "" : query.Notification.Data ?? "";
            }
        }
#else
        public void RequestPermission(Action<bool> done)
        {
            done?.Invoke(false);
        }

        public void Pump()
        {
        }

        public void Schedule(int slot, string channelName, string title, string text, TimeSpan wait, string mark)
        {
        }

        public void Cancel(int slot)
        {
        }

        public void Clear(int slot)
        {
        }

        public bool Blocked => false;

        public void OpenSettings()
        {
        }

        public string OpenedWith => "";
#endif
    }
}
