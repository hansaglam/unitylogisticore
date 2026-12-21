using LogistiCore.Backend;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner's iOS simulator run at 6154137: "Could not configure Firebase Messaging. GCMSenderID must not be nil or
    /// empty." ended the app, a native exception no C# catch stops. Messaging starts only on a phone player whose
    /// Firebase app was created with the settings' sender id; the app options carry the sender id only when one is set.
    /// </summary>
    public sealed class FirebaseMessagingSenderPureTests
    {
        [Test]
        public void Available_OnlyOnAPhonePlayerWithAReadyAppThatHasASenderId()
        {
            Assert.IsTrue(FirebaseNotificationPlatform.AvailableFor(true, false, true, true));
            Assert.IsFalse(FirebaseNotificationPlatform.AvailableFor(true, false, true, false), "no sender id (the emulator settings): never started");
            Assert.IsFalse(FirebaseNotificationPlatform.AvailableFor(true, false, false, true), "no Firebase app");
            Assert.IsFalse(FirebaseNotificationPlatform.AvailableFor(true, true, true, true), "the editor");
            Assert.IsFalse(FirebaseNotificationPlatform.AvailableFor(false, false, true, true), "not a phone");
            Assert.IsFalse(FirebaseNotificationPlatform.AvailableFor(false, false, false, false));
        }

        [Test]
        public void WithoutAnApp_TheClientReportsNoSender()
        {
            FirebaseClient.ResetForTests();
            try
            {
                Assert.IsFalse(FirebaseClient.SdkAppHasMessagingSender);
            }
            finally
            {
                FirebaseClient.ResetForTests();
            }
        }
    }

    /// <summary>The settings' optional sender id and its mapping to the SDK's options (engine: ScriptableObject).</summary>
    public sealed class FirebaseMessagingSenderTests
    {
        [Test]
        public void SenderId_IsEmptyByDefault_AndTrimmed()
        {
            var settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            try
            {
                Assert.AreEqual("", settings.ConnectionMessagingSenderId);
                settings.ConfigureMessaging("  000000000000  ");
                Assert.AreEqual("000000000000", settings.ConnectionMessagingSenderId);
                settings.ConfigureMessaging(null);
                Assert.AreEqual("", settings.ConnectionMessagingSenderId);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void AppOptions_CarryTheSenderIdOnlyWhenSet()
        {
            var settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            try
            {
                settings.Configure(ClientBackendEnvironment.LocalEmulator, "demo-logisticore-local", "1:000000000000:ios:0000000000000000", "AIza" + new string('0', 35));
                var options = FirebaseClient.OptionsFor(settings);
                Assert.AreEqual("demo-logisticore-local", options.ProjectId);
                Assert.AreEqual("1:000000000000:ios:0000000000000000", options.AppId);
                Assert.IsTrue(string.IsNullOrEmpty(options.MessageSenderId), "none set: left unset");

                settings.ConfigureMessaging("000000000000");
                Assert.AreEqual("000000000000", FirebaseClient.OptionsFor(settings).MessageSenderId);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}
