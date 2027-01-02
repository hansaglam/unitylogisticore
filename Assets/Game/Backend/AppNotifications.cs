using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// v2.0 plan B4: the topics a device listens to. Everyone gets <c>all</c> and their language's topic
    /// (<c>lang_tr</c>, <c>lang_en</c>, <c>lang_de</c>); none while notifications are off. No user topic: the backend
    /// sends to topics only, so no identity reaches Firebase Cloud Messaging from here.
    /// </summary>
    public static class NotificationTopics
    {
        public const string All = "all";
        public const string LanguagePrefix = "lang_";

        /// <summary>The language topic; an unknown language falls back to English, as the copy does.</summary>
        public static string Language(string code)
        {
            switch (code)
            {
                case "tr":
                case "de":
                case "en":
                    return LanguagePrefix + code;
                default:
                    return LanguagePrefix + "en";
            }
        }

        /// <summary>The topics wanted now, in a fixed order: nothing while off, else <c>all</c> and the language.</summary>
        public static void Wanted(bool enabled, string code, List<string> into)
        {
            into.Clear();
            if (!enabled)
                return;
            into.Add(All);
            into.Add(Language(code));
        }

        /// <summary>What to subscribe and unsubscribe to go from <paramref name="current"/> to <paramref name="wanted"/>.</summary>
        public static void Diff(IReadOnlyList<string> current, IReadOnlyList<string> wanted, List<string> subscribe, List<string> unsubscribe)
        {
            subscribe.Clear();
            unsubscribe.Clear();
            for (var i = 0; i < wanted.Count; i++)
            {
                if (!Contains(current, wanted[i]))
                    subscribe.Add(wanted[i]);
            }

            for (var i = 0; i < current.Count; i++)
            {
                if (!Contains(wanted, current[i]))
                    unsubscribe.Add(current[i]);
            }
        }

        static bool Contains(IReadOnlyList<string> list, string value)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i] == value)
                    return true;
            }

            return false;
        }
    }

    /// <summary>
    /// v2.0 plan B3: the ask comes once, after the player's first completed delivery, with our own explainer before the
    /// system prompt. Declined (ours or the system's) it never comes again; Settings has the switch.
    /// </summary>
    public static class NotificationPrompt
    {
        public static bool Due(bool available, bool asked, bool deliveryCollected)
        {
            return available && !asked && deliveryCollected;
        }
    }

    /// <summary>The device side of notifications: Firebase Cloud Messaging in the game, a fake in tests.</summary>
    internal interface INotificationPlatform
    {
        /// <summary>True when this build may use Firebase (the emulator today; the live project after the live switch) on a phone.</summary>
        bool Available { get; }

        /// <summary>Starts messaging (tap handling); on iOS this is where the system may ask, so it runs only after our explainer.</summary>
        void Start(Action opened);

        /// <summary>The system prompt (Android 13+: POST_NOTIFICATIONS; iOS: alert, badge, sound). True when allowed.</summary>
        void RequestPermission(Action<bool> done);

        void Subscribe(string topic);
        void Unsubscribe(string topic);
    }

    /// <summary>
    /// Notifications on this device (v2.0 plan B3/B4): whether the ask came, whether the player wants them, the topics
    /// subscribed, and a tap on a notification. The preference and the topics last subscribed are kept in PlayerPrefs
    /// (no identity). Nothing is sent to our backend.
    /// </summary>
    public static class AppNotifications
    {
        internal const string AskedKey = "logisticore.notify.asked";
        internal const string EnabledKey = "logisticore.notify.enabled";
        internal const string TopicsKey = "logisticore.notify.topics";

        /// <summary>Frames after a start or a return in which a tap may still arrive; it is looked for three times.</summary>
        const int TapFrames = 30;

        static INotificationPlatform _platform;
        static IDeviceNotifications _device;
        static readonly List<string> Current = new List<string>();
        static readonly List<string> WantedNow = new List<string>();
        static readonly List<string> Add = new List<string>();
        static readonly List<string> Remove = new List<string>();
        static bool _loaded;
        static bool _started;
        static bool _asking;
        static string _syncedCode;
        static bool _syncedEnabled;
        static int _enabled = -1;
        static int _asked = -1;
        static int _tapFrames = TapFrames;
        static string _openedWith = "";

        /// <summary>The player tapped the switch and the phone refused: what they want once the phone's settings allow it.</summary>
        static bool _refused;
        static bool _blocked;

        /// <summary>A notification was tapped: the game opens the world map.</summary>
        public static event Action Opened;

        static bool _openedPending;

        /// <summary>True once after a tap on a notification (the shell polls it each frame and opens the map).</summary>
        public static bool TakeOpened()
        {
            if (!_openedPending)
                return false;
            _openedPending = false;
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _platform = null;
            _device = null;
            _tapFrames = TapFrames;
            _openedWith = "";
            _refused = false;
            _blocked = false;
            Current.Clear();
            _loaded = false;
            _started = false;
            _asking = false;
            _syncedCode = null;
            _syncedEnabled = false;
            _enabled = -1;
            _asked = -1;
            _openedPending = false;
            Opened = null;
        }

        static INotificationPlatform Platform => _platform ??= new FirebaseNotificationPlatform();

        /// <summary>The phone's own timed notifications ("your truck is arriving"); no server and no Firebase.</summary>
        internal static IDeviceNotifications Device => _device ??= new DeviceNotifications();

        internal static void UsePlatformForTests(INotificationPlatform platform, IDeviceNotifications device = null)
        {
            Reset();
            _platform = platform;
            _device = device;
        }

        internal static void ResetForTests()
        {
            Reset();
            PlayerPrefs.DeleteKey(AskedKey);
            PlayerPrefs.DeleteKey(EnabledKey);
            PlayerPrefs.DeleteKey(TopicsKey);
        }

        /// <summary>This build can show the player something: announcements, or at least the phone's own notifications.</summary>
        public static bool Available => Platform.Available || Device.Available;
        public static bool Asked
        {
            get
            {
                if (_asked < 0)
                    _asked = PlayerPrefs.GetInt(AskedKey, 0) != 0 ? 1 : 0;
                return _asked == 1;
            }
        }

        /// <summary>The player's choice; off until they say yes.</summary>
        public static bool Enabled
        {
            get
            {
                if (_enabled < 0)
                    _enabled = PlayerPrefs.GetInt(EnabledKey, 0) != 0 ? 1 : 0;
                return _enabled == 1;
            }
        }

        /// <summary>The topics this device is subscribed to, as last done here.</summary>
        public static IReadOnlyList<string> Topics
        {
            get
            {
                Load();
                return Current;
            }
        }

        public static bool Asking => _asking;

        /// <summary>
        /// The player wants notifications and the phone's own settings block them. Looked up at a start, a return and an
        /// answer, not when it is read.
        /// </summary>
        public static bool BlockedByPhone => _blocked && (Enabled || _refused);

        /// <summary>Settings' row: on, off, or to the phone's settings when only they can turn them on.</summary>
        public static void Switch(Action<bool> done = null)
        {
            if (BlockedByPhone)
            {
                Device.OpenSettings();
                return;
            }

            SetEnabled(!Enabled, done);
        }

        static void LookAtPhone()
        {
            _blocked = Device.Available && (Enabled || _refused) && Device.Blocked;
        }

        /// <summary>The explainer's "Turn on": the system prompt, then the switch follows the answer. Asked once either way.</summary>
        public static void Accept(Action<bool> done = null)
        {
            Mark(AskedKey, true);
            TurnOn(done);
        }

        /// <summary>The explainer's "Not now": never asked again; Settings can still turn them on.</summary>
        public static void Decline()
        {
            Mark(AskedKey, true);
            Mark(EnabledKey, false);
            Sync();
        }

        /// <summary>Settings' switch. On asks the system (it answers at once when allowed before); off leaves every topic.</summary>
        public static void SetEnabled(bool on, Action<bool> done = null)
        {
            Mark(AskedKey, true);
            _refused = false;
            if (on)
            {
                TurnOn(granted =>
                {
                    _refused = !granted;
                    LookAtPhone();
                    done?.Invoke(granted);
                });
                return;
            }

            Mark(EnabledKey, false);
            Sync();
            done?.Invoke(false);
        }

        static void TurnOn(Action<bool> done)
        {
            if (_asking || !Available)
            {
                done?.Invoke(Enabled);
                return;
            }

            _asking = true;
            void Answered(bool granted)
            {
                _asking = false;
                Mark(EnabledKey, granted);
                Sync();
                done?.Invoke(granted);
            }

            // One permission covers both kinds, and the phone itself gives the player's answer. Firebase's request on iOS
            // ends with Apple's push registration instead: it could fail or never end after a yes (phone notes, item 9).
            if (Device.Available)
            {
                Device.RequestPermission(granted =>
                {
                    Answered(granted);
                    if (!granted || !Platform.Available)
                        return;
                    EnsureStarted();
                    Platform.RequestPermission(_ => { });
                });
                return;
            }

            EnsureStarted();
            Platform.RequestPermission(Answered);
        }

        /// <summary>The game came back to the front: a tap on one of the phone's notifications may have brought it.</summary>
        public static void Returned()
        {
            _tapFrames = TapFrames;
            LookAtPhone();
            // Back from the phone's settings with a yes there: it answers at once, without another question.
            if (_refused && !_blocked)
                SetEnabled(true);
        }

        static void LookForTap()
        {
            if (_tapFrames <= 0 || --_tapFrames % (TapFrames / 3) != 0)
                return;
            var mark = Device.OpenedWith;
            // Android keeps the notification the game was opened with until the next one: the same mark is the same tap.
            if (mark.Length == 0 || mark == _openedWith)
                return;
            _openedWith = mark;
            _openedPending = true;
            Opened?.Invoke();
        }

        /// <summary>
        /// Once a frame from the shell: cheap when nothing changed. Starts messaging for a player who said yes before
        /// (so a tap opens the map) and keeps the topics in step with the switch and the language.
        /// </summary>
        public static void Tick(string languageCode)
        {
            Device.Pump();
            LookForTap();
            if (_asking)
                return;
            var enabled = Enabled;
            if (_syncedCode == languageCode && _syncedEnabled == enabled)
                return;
            if (!Platform.Available)
                return;
            if (enabled)
                EnsureStarted();
            Sync(languageCode);
        }

        static void EnsureStarted()
        {
            if (_started)
                return;
            _started = true;
            Platform.Start(() =>
            {
                _openedPending = true;
                Opened?.Invoke();
            });
        }

        static void Sync()
        {
            Sync(_syncedCode ?? LogistiCore.Localization.LocaleService.CurrentCode);
        }

        static void Sync(string languageCode)
        {
            var enabled = Enabled;
            _syncedCode = languageCode;
            _syncedEnabled = enabled;
            if (!Platform.Available)
                return;
            Load();
            NotificationTopics.Wanted(enabled, languageCode, WantedNow);
            NotificationTopics.Diff(Current, WantedNow, Add, Remove);
            if (Add.Count == 0 && Remove.Count == 0)
                return;
            for (var i = 0; i < Remove.Count; i++)
                Platform.Unsubscribe(Remove[i]);
            for (var i = 0; i < Add.Count; i++)
                Platform.Subscribe(Add[i]);
            Current.Clear();
            Current.AddRange(WantedNow);
            PlayerPrefs.SetString(TopicsKey, string.Join(",", Current));
            PlayerPrefs.Save();
        }

        static void Load()
        {
            if (_loaded)
                return;
            _loaded = true;
            Current.Clear();
            var saved = PlayerPrefs.GetString(TopicsKey, string.Empty);
            if (saved.Length == 0)
                return;
            foreach (var topic in saved.Split(','))
            {
                if (topic.Length > 0)
                    Current.Add(topic);
            }
        }

        static void Mark(string key, bool value)
        {
            if (key == EnabledKey)
                _enabled = value ? 1 : 0;
            if (key == AskedKey)
                _asked = value ? 1 : 0;
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
