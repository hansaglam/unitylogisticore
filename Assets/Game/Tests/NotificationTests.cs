using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>v2.0 plan B3/B4 without the engine: the topics and when the ask is due.</summary>
    public sealed class NotificationPureTests
    {
        [Test]
        public void Topics_AllAndTheLanguage_NoneWhileOff()
        {
            var wanted = new List<string>();
            NotificationTopics.Wanted(true, "tr", wanted);
            CollectionAssert.AreEqual(new[] { "all", "lang_tr" }, wanted);
            NotificationTopics.Wanted(true, "de", wanted);
            CollectionAssert.AreEqual(new[] { "all", "lang_de" }, wanted);
            NotificationTopics.Wanted(true, "fr", wanted);
            CollectionAssert.AreEqual(new[] { "all", "lang_en" }, wanted, "English, as the copy falls back");
            NotificationTopics.Wanted(false, "tr", wanted);
            CollectionAssert.IsEmpty(wanted, "off: no topic at all");
        }

        [Test]
        public void Diff_ALanguageChangeMovesOnlyTheLanguageTopic()
        {
            var add = new List<string>();
            var remove = new List<string>();
            NotificationTopics.Diff(new[] { "all", "lang_tr" }, new[] { "all", "lang_de" }, add, remove);
            CollectionAssert.AreEqual(new[] { "lang_de" }, add);
            CollectionAssert.AreEqual(new[] { "lang_tr" }, remove);
            NotificationTopics.Diff(new[] { "all", "lang_tr" }, new string[0], add, remove);
            CollectionAssert.IsEmpty(add);
            CollectionAssert.AreEqual(new[] { "all", "lang_tr" }, remove, "off unsubscribes every topic");
            NotificationTopics.Diff(new[] { "all", "lang_tr" }, new[] { "all", "lang_tr" }, add, remove);
            CollectionAssert.IsEmpty(add);
            CollectionAssert.IsEmpty(remove);
        }

        [Test]
        public void Prompt_OnceAfterACollectedDeliveryWhereNotificationsWork()
        {
            Assert.IsTrue(NotificationPrompt.Due(true, false, true));
            Assert.IsFalse(NotificationPrompt.Due(true, true, true), "asked once already (yes or no)");
            Assert.IsFalse(NotificationPrompt.Due(true, false, false), "before the first delivery");
            Assert.IsFalse(NotificationPrompt.Due(false, false, true), "no Firebase on this build: nothing to ask for");
        }
    }

    /// <summary>B3/B4 in the engine (PlayerPrefs, panels) with a fake platform; nothing reaches Firebase.</summary>
    public sealed class NotificationTests
    {
        GameObject _root;
        Fake _platform;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.English);
            LocalizationSettings.StringDatabase.GetTableAsync(ShellContent.Table).WaitForCompletion();
            AppNotifications.ResetForTests();
            _platform = new Fake();
            AppNotifications.UsePlatformForTests(_platform);
            _root = new GameObject("NotifyRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(844f, 390f);
        }

        [TearDown]
        public void TearDown()
        {
            AppNotifications.ResetForTests();
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        [Test]
        public void Explainer_YesAsksTheSystemOnce_AndSubscribesAllAndTheLanguage()
        {
            var dialog = NotificationPromptDialog.Open(_root.transform);
            Assert.AreEqual("Don't miss events and announcements", dialog.TitleText);
            Assert.AreEqual("Turn on notifications", dialog.YesText);
            Assert.AreEqual("Not now", dialog.NoText);
            Assert.AreEqual(0, _platform.Requests, "the system prompt only after our explainer");

            dialog.YesButton.onClick.Invoke();
            Assert.IsFalse(dialog.IsOpen);
            Assert.AreEqual(1, _platform.Requests);
            Assert.IsTrue(_platform.Started, "messaging starts with the yes (tap handling)");
            _platform.Answer(true);
            Assert.IsTrue(AppNotifications.Asked);
            Assert.IsTrue(AppNotifications.Enabled);
            CollectionAssert.AreEqual(new[] { "all", "lang_en" }, _platform.Subscribed);
        }

        [Test]
        public void Explainer_NotNowIsFinal_AndASystemNoTurnsTheSwitchOff()
        {
            NotificationPromptDialog.Open(_root.transform).NoButton.onClick.Invoke();
            Assert.IsTrue(AppNotifications.Asked, "never asked again");
            Assert.IsFalse(AppNotifications.Enabled);
            Assert.AreEqual(0, _platform.Requests, "no system prompt after Not now");
            Assert.IsFalse(NotificationPrompt.Due(AppNotifications.Available, AppNotifications.Asked, true));

            AppNotifications.ResetForTests();
            AppNotifications.UsePlatformForTests(_platform);
            AppNotifications.Accept();
            _platform.Answer(false);
            Assert.IsTrue(AppNotifications.Asked);
            Assert.IsFalse(AppNotifications.Enabled, "the system said no");
            CollectionAssert.IsEmpty(_platform.Subscribed);
        }

        [Test]
        public void Language_ChangeMovesTheTopic_OffLeavesThemAll()
        {
            AppNotifications.Accept();
            _platform.Answer(true);
            AppNotifications.Tick("tr");
            CollectionAssert.AreEquivalent(new[] { "all", "lang_tr" }, _platform.Subscribed);
            CollectionAssert.Contains(_platform.Unsubscribed, "lang_en");
            AppNotifications.Tick("tr");
            Assert.AreEqual(3, _platform.SubscribeCalls, "nothing again when nothing changed");

            AppNotifications.SetEnabled(false);
            CollectionAssert.IsEmpty(_platform.Subscribed, "off unsubscribes every topic");
            CollectionAssert.IsEmpty(AppNotifications.Topics);
        }

        [Test]
        public void ATap_OpensTheMapOnce()
        {
            AppNotifications.Accept();
            _platform.Answer(true);
            Assert.IsFalse(AppNotifications.TakeOpened());
            _platform.Tap();
            Assert.IsTrue(AppNotifications.TakeOpened());
            Assert.IsFalse(AppNotifications.TakeOpened(), "once per tap");
        }

        [TestCase(LocaleCodes.Turkish, "Etkinlikleri ve duyuruları kaçırma", "Bildirimleri aç", "Şimdi değil")]
        [TestCase(LocaleCodes.German, "Verpasse keine Events und Ankündigungen", "Benachrichtigungen an", "Nicht jetzt")]
        public void Explainer_Copy(string code, string title, string yes, string no)
        {
            Assert.IsTrue(LocaleService.TrySelect(code));
            LocalizationSettings.StringDatabase.GetTableAsync(ShellContent.Table).WaitForCompletion();
            var dialog = NotificationPromptDialog.Open(_root.transform);
            Assert.AreEqual(title, dialog.TitleText);
            Assert.AreEqual(yes, dialog.YesText);
            Assert.AreEqual(no, dialog.NoText);
        }

        sealed class Fake : INotificationPlatform
        {
            public readonly List<string> Subscribed = new List<string>();
            public readonly List<string> Unsubscribed = new List<string>();
            public int Requests;
            public int SubscribeCalls;
            public bool Started;
            Action _opened;
            Action<bool> _answer;

            public bool Available => true;

            public void Start(Action opened)
            {
                Started = true;
                _opened = opened;
            }

            public void RequestPermission(Action<bool> done)
            {
                Requests++;
                _answer = done;
            }

            public void Answer(bool granted) => _answer(granted);
            public void Tap() => _opened();

            public void Subscribe(string topic)
            {
                SubscribeCalls++;
                Subscribed.Add(topic);
            }

            public void Unsubscribe(string topic)
            {
                Unsubscribed.Add(topic);
                Subscribed.Remove(topic);
            }
        }
    }
}
