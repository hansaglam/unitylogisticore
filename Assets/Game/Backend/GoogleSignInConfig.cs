using System;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// G4 Google (manager, 21 Dec): the OAuth client IDs Google sign-in needs, read at runtime from what Firebase
    /// already ships locally, never from code or committed config.
    /// <list type="bullet">
    /// <item>Android: the web client ID (OAuth client of type 3 in google-services.json). Firebase's Android
    /// resource <c>default_web_client_id</c> first, else the local config's <c>webClientId</c>.</item>
    /// <item>iOS: <c>CLIENT_ID</c> and <c>REVERSED_CLIENT_ID</c> of GoogleService-Info.plist, through the gitignored
    /// local config <c>Resources/LocalGoogleSignIn.json</c> that the editor build step
    /// (<c>LogistiCore.EditorTools.GoogleSignInLocalConfig</c>) writes before every Android or iOS build.</item>
    /// </list>
    /// Nothing found: an empty ID, no Google token source, and the button shows its "not available" state.
    /// The IDs are not secrets, but they name the live project, so they are never logged either.
    /// </summary>
    internal static class GoogleSignInConfig
    {
        /// <summary>Resources path (no extension) of the gitignored local config.</summary>
        internal const string LocalConfigResource = "LocalGoogleSignIn";

        /// <summary>The asset path the editor step writes; listed in .gitignore with its .meta.</summary>
        internal const string LocalConfigAssetPath = "Assets/Game/Backend/Resources/LocalGoogleSignIn.json";

        internal const string ClientIdSuffix = ".apps.googleusercontent.com";
        internal const string ReversedClientIdPrefix = "com.googleusercontent.apps.";

        /// <summary>The file's shape (JsonUtility); every field may be empty.</summary>
        [Serializable]
        internal sealed class LocalConfig
        {
            public string webClientId = "";
            public string iosClientId = "";
            public string iosReversedClientId = "";
        }

        /// <summary>Pure: a real OAuth client ID (not empty, not the plugin's YOUR_ placeholder).</summary>
        internal static bool IsClientId(string value)
        {
            if (string.IsNullOrEmpty(value) || value.IndexOf("YOUR_", StringComparison.Ordinal) >= 0)
                return false;
            if (value.Length <= ClientIdSuffix.Length || !value.EndsWith(ClientIdSuffix, StringComparison.Ordinal))
                return false;
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (!(char.IsLetterOrDigit(c) || c == '-' || c == '.' || c == '_'))
                    return false;
            }

            return true;
        }

        /// <summary>Pure: the URL scheme iOS returns to after Google's sheet (REVERSED_CLIENT_ID).</summary>
        internal static bool IsReversedClientId(string value)
        {
            if (string.IsNullOrEmpty(value) || value.IndexOf("YOUR_", StringComparison.Ordinal) >= 0)
                return false;
            if (value.Length <= ReversedClientIdPrefix.Length || !value.StartsWith(ReversedClientIdPrefix, StringComparison.Ordinal))
                return false;
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (!(char.IsLetterOrDigit(c) || c == '-' || c == '.'))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Pure: the client ID the native SDK is started with on <paramref name="platform"/>, or "" when Google sign-in
        /// cannot work there. Android: Firebase's resource, else the local config's web client ID. iOS: the local
        /// config's iOS client ID, and only with its reversed ID (without the URL scheme the sheet cannot return).
        /// </summary>
        internal static string ClientIdFor(RuntimePlatform platform, LocalConfig local, string androidResource)
        {
            if (platform == RuntimePlatform.Android)
            {
                if (IsClientId(androidResource))
                    return androidResource;
                return local != null && IsClientId(local.webClientId) ? local.webClientId : "";
            }

            if (platform == RuntimePlatform.IPhonePlayer)
            {
                return local != null && IsClientId(local.iosClientId) && IsReversedClientId(local.iosReversedClientId)
                    ? local.iosClientId
                    : "";
            }

            return "";
        }

        /// <summary>The client ID for this player, or "". Called once at start on a phone.</summary>
        internal static string ClientIdOnDevice()
        {
            var platform = Application.platform;
            if (platform != RuntimePlatform.Android && platform != RuntimePlatform.IPhonePlayer)
                return "";
            return ClientIdFor(platform, ReadLocal(), platform == RuntimePlatform.Android ? AndroidWebClientResource() : "");
        }

        static LocalConfig ReadLocal()
        {
            try
            {
                var asset = Resources.Load<TextAsset>(LocalConfigResource);
                if (asset == null || string.IsNullOrEmpty(asset.text))
                    return null;
                return JsonUtility.FromJson<LocalConfig>(asset.text);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Firebase's generated Android string resource <c>default_web_client_id</c>, or "".</summary>
        static string AndroidWebClientResource()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null)
                        return "";
                    using (var resources = activity.Call<AndroidJavaObject>("getResources"))
                    {
                        var package = activity.Call<string>("getPackageName");
                        var id = resources.Call<int>("getIdentifier", "default_web_client_id", "string", package);
                        return id != 0 ? resources.Call<string>("getString", id) ?? "" : "";
                    }
                }
            }
            catch (Exception)
            {
                return "";
            }
#else
            return "";
#endif
        }
    }
}
