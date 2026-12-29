using System;
using UnityEngine;

namespace LogistiCore.Backend
{
    /// <summary>
    /// The AdMob ids of this build: the app's (written into the manifest and Info.plist by the build) and the one rewarded ad
    /// unit per platform. They come from the gitignored <c>Resources/LocalAdMob.json</c> the owner keeps beside the Firebase
    /// files; without it a development build shows Google's own test ads and a release build none. Never logged.
    /// </summary>
    internal static class AdMobConfig
    {
        /// <summary>Resources path (no extension) of the gitignored local config.</summary>
        internal const string LocalConfigResource = "LocalAdMob";
        internal const string LocalConfigAssetPath = "Assets/Game/Backend/Resources/LocalAdMob.json";

        // Google's public sample ids (developers.google.com/admob/unity/test-ads): anyone may use them, they earn nothing.
        internal const string SampleAndroidApp = "ca-app-pub-3940256099942544~3347511713";
        internal const string SampleIosApp = "ca-app-pub-3940256099942544~1458002511";
        const string SampleAndroidUnit = "ca-app-pub-3940256099942544/5224354917";
        const string SampleIosUnit = "ca-app-pub-3940256099942544/1712485313";
        const string Prefix = "ca-app-pub-";

        /// <summary>The file's shape (JsonUtility); every field may be empty.</summary>
        [Serializable]
        internal sealed class LocalConfig
        {
            public string androidAppId = "";
            public string androidUnitId = "";
            public string iosAppId = "";
            public string iosUnitId = "";
        }

        internal static bool IsAppId(string value) => Shaped(value, '~');

        internal static bool IsUnitId(string value) => Shaped(value, '/');

        /// <summary><c>ca-app-pub-</c>, the 16-digit account, the separator, 10 digits.</summary>
        static bool Shaped(string value, char separator)
        {
            const int account = 16;
            const int own = 10;
            if (value == null || value.Length != Prefix.Length + account + 1 + own || !value.StartsWith(Prefix, StringComparison.Ordinal))
                return false;
            for (var i = Prefix.Length; i < value.Length; i++)
            {
                if (i == Prefix.Length + account ? value[i] != separator : value[i] < '0' || value[i] > '9')
                    return false;
            }

            return true;
        }

        /// <summary>Both ids of one platform, or neither.</summary>
        internal static bool Complete(LocalConfig config, bool ios)
        {
            return config != null && (ios
                ? IsAppId(config.iosAppId) && IsUnitId(config.iosUnitId)
                : IsAppId(config.androidAppId) && IsUnitId(config.androidUnitId));
        }

        /// <summary>The rewarded ad unit for a phone, or "" when it must show none.</summary>
        internal static string UnitFor(LocalConfig config, bool ios, bool development)
        {
            if (Complete(config, ios))
                return ios ? config.iosUnitId : config.androidUnitId;
            return !development ? "" : ios ? SampleIosUnit : SampleAndroidUnit;
        }

        internal static LocalConfig Parse(string json)
        {
            try
            {
                return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<LocalConfig>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        internal static LocalConfig ReadLocal()
        {
            var asset = Resources.Load<TextAsset>(LocalConfigResource);
            return Parse(asset != null ? asset.text : "");
        }
    }
}
