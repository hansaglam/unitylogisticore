using System;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// G4 Google without the engine: where the client ID comes from (never code or committed config), the build
    /// step's readers of Firebase's local files, and the native answers turned into tokens. The IDs below are made up.
    /// </summary>
    public sealed class GoogleSignInPureTests
    {
        const string Web = "000000000000-webwebwebweb.apps.googleusercontent.com";
        const string Ios = "000000000000-iosiosiosios.apps.googleusercontent.com";
        const string Reversed = "com.googleusercontent.apps.000000000000-iosiosiosios";

        [SetUp]
        [TearDown]
        public void ClearPending()
        {
            GoogleNativeTokenSource.Deliver(default);
        }

        [Test]
        public void ClientIds_RealOnes_NotThePluginPlaceholdersOrEmpty()
        {
            Assert.IsTrue(GoogleSignInConfig.IsClientId(Web));
            Assert.IsFalse(GoogleSignInConfig.IsClientId(""));
            Assert.IsFalse(GoogleSignInConfig.IsClientId(null));
            Assert.IsFalse(GoogleSignInConfig.IsClientId("YOUR_WEB_CLIENT_ID.apps.googleusercontent.com"), "the plugin's placeholder");
            Assert.IsFalse(GoogleSignInConfig.IsClientId(".apps.googleusercontent.com"));
            Assert.IsFalse(GoogleSignInConfig.IsClientId("000-abc.example.com"));
            Assert.IsFalse(GoogleSignInConfig.IsClientId("000 abc.apps.googleusercontent.com"));
            Assert.IsTrue(GoogleSignInConfig.IsReversedClientId(Reversed));
            Assert.IsFalse(GoogleSignInConfig.IsReversedClientId("com.googleusercontent.apps.YOUR_REVERSED_ID"));
            Assert.IsFalse(GoogleSignInConfig.IsReversedClientId(Ios));
        }

        [Test]
        public void ClientIdFor_AndroidPrefersFirebasesResource_ThenTheLocalWebId()
        {
            var local = new GoogleSignInConfig.LocalConfig { webClientId = "other-" + Web };
            Assert.AreEqual(Web, GoogleSignInConfig.ClientIdFor(RuntimePlatform.Android, local, Web));
            Assert.AreEqual("other-" + Web, GoogleSignInConfig.ClientIdFor(RuntimePlatform.Android, local, ""));
            Assert.AreEqual("", GoogleSignInConfig.ClientIdFor(RuntimePlatform.Android, null, ""), "nothing: not available");
            Assert.AreEqual("", GoogleSignInConfig.ClientIdFor(RuntimePlatform.Android, new GoogleSignInConfig.LocalConfig(), "YOUR_X.apps.googleusercontent.com"));
        }

        [Test]
        public void ClientIdFor_IosNeedsTheIdAndItsUrlScheme_OtherPlatformsNothing()
        {
            var local = new GoogleSignInConfig.LocalConfig { webClientId = Web, iosClientId = Ios, iosReversedClientId = Reversed };
            Assert.AreEqual(Ios, GoogleSignInConfig.ClientIdFor(RuntimePlatform.IPhonePlayer, local, ""));
            local.iosReversedClientId = "";
            Assert.AreEqual("", GoogleSignInConfig.ClientIdFor(RuntimePlatform.IPhonePlayer, local, ""), "no URL scheme: the sheet could not return");
            Assert.AreEqual("", GoogleSignInConfig.ClientIdFor(RuntimePlatform.IPhonePlayer, null, Web));
            Assert.AreEqual("", GoogleSignInConfig.ClientIdFor(RuntimePlatform.OSXEditor, local, Web), "the editor keeps the emulator source");
        }

        [Test]
        public void WebClientIdOf_TakesTheType3OAuthClient_InEitherFieldOrder()
        {
            var json = "{\"project_info\":{\"project_number\":\"000000000000\"},\"client\":[{\"client_info\":{\"android_client_info\":{\"package_name\":\"com.example.game\"}},"
                + "\"oauth_client\":[{\"client_id\":\"000000000000-androidandroid.apps.googleusercontent.com\",\"client_type\":1,"
                + "\"android_info\":{\"package_name\":\"com.example.game\",\"certificate_hash\":\"00\"}},"
                + "{\"client_id\":\"" + Web + "\",\"client_type\":3}],"
                + "\"services\":{\"appinvite_service\":{\"other_platform_oauth_client\":[{\"client_type\":3,\"client_id\":\"" + Web + "\"}]}}}]}";
            Assert.AreEqual(Web, GoogleSignInLocalConfig.WebClientIdOf(json));
            Assert.AreEqual(Web, GoogleSignInLocalConfig.WebClientIdOf("{\"client_type\" : 3 , \"client_id\" : \"" + Web + "\"}"));
            Assert.AreEqual("", GoogleSignInLocalConfig.WebClientIdOf("{\"client_id\":\"" + Web + "\",\"client_type\":31}"));
            Assert.AreEqual("", GoogleSignInLocalConfig.WebClientIdOf("{\"oauth_client\":[]}"), "Google sign-in not enabled in Firebase yet");
            Assert.AreEqual("", GoogleSignInLocalConfig.WebClientIdOf(""));
        }

        [Test]
        public void PlistStrings_ReadsTheTopLevelStrings_IgnoresTheDoctype()
        {
            var plist = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"
                + "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n"
                + "<plist version=\"1.0\"><dict>"
                + "<key>CLIENT_ID</key><string>" + Ios + "</string>"
                + "<key>REVERSED_CLIENT_ID</key><string>" + Reversed + "</string>"
                + "<key>IS_SIGNIN_ENABLED</key><true/>"
                + "<key>BUNDLE_ID</key><string>com.example.game</string>"
                + "</dict></plist>";
            var keys = GoogleSignInLocalConfig.PlistStrings(plist);
            Assert.AreEqual(Ios, keys["CLIENT_ID"]);
            Assert.AreEqual(Reversed, keys["REVERSED_CLIENT_ID"]);
            Assert.IsFalse(keys.ContainsKey("IS_SIGNIN_ENABLED"));
            Assert.AreEqual(0, GoogleSignInLocalConfig.PlistStrings("not xml").Count);
            Assert.AreEqual(0, GoogleSignInLocalConfig.PlistStrings("").Count);
        }

        [Test]
        public void Source_OneRequestAtATime_TheAnswerGoesToItOnce()
        {
            var begun = 0;
            var ensured = 0;
            var source = new GoogleNativeTokenSource(() => begun++, () => ensured++);
            Assert.AreEqual(AccountProvider.Google, source.Provider);

            ProviderToken? first = null;
            source.RequestToken(t => first = t);
            Assert.AreEqual(1, begun);
            Assert.AreEqual(1, ensured, "the receiver exists before the sheet opens");
            Assert.IsTrue(GoogleNativeTokenSource.Pending);

            ProviderToken? second = null;
            source.RequestToken(t => second = t);
            Assert.AreEqual(1, begun, "no second sheet");
            Assert.IsTrue(second.HasValue && !second.Value.HasToken && !second.Value.Cancelled);

            GoogleNativeTokenSource.Deliver(GoogleNativeTokenSource.TokenOfSuccess("id-token"));
            Assert.IsTrue(first.HasValue && first.Value.HasToken);
            Assert.AreEqual("id-token", first.Value.IdToken);
            Assert.AreEqual("", first.Value.RawNonce);
            Assert.IsFalse(GoogleNativeTokenSource.Pending);

            first = null;
            GoogleNativeTokenSource.Deliver(GoogleNativeTokenSource.TokenOfSuccess("late"));
            Assert.IsFalse(first.HasValue, "an answer without a request is dropped");
        }

        [Test]
        public void Source_ANativeThrow_IsAFailure_AndFreesTheNextRequest()
        {
            var source = new GoogleNativeTokenSource(() => throw new InvalidOperationException("no plugin"), null);
            ProviderToken? token = null;
            source.RequestToken(t => token = t);
            Assert.IsTrue(token.HasValue && !token.Value.HasToken && !token.Value.Cancelled);
            Assert.IsFalse(GoogleNativeTokenSource.Pending);
        }

        [Test]
        public void Answers_CancelIsACancel_OtherErrorsAndEmptyTokensFail()
        {
            Assert.IsTrue(GoogleNativeTokenSource.TokenOfError("android.credentials.GetCredentialException.TYPE_USER_CANCELED").Cancelled);
            Assert.IsTrue(GoogleNativeTokenSource.TokenOfError("activity is cancelled by the user.").Cancelled);
            var failed = GoogleNativeTokenSource.TokenOfError("No credentials available");
            Assert.IsFalse(failed.Cancelled);
            Assert.IsFalse(failed.HasToken);
            Assert.IsFalse(GoogleNativeTokenSource.TokenOfError(null).Cancelled);
            Assert.IsFalse(GoogleNativeTokenSource.TokenOfSuccess("").HasToken);
            Assert.IsFalse(GoogleNativeTokenSource.TokenOfSuccess(null).HasToken);
        }
    }
}
