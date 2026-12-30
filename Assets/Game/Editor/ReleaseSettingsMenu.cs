using System;
using LogistiCore.Backend;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// LogistiCore/Release/Check Release Settings: reads the player settings and logs each release item as OK,
    /// MISSING or DECIDE (docs/release/build-ve-yayin.md). Read-only: it never writes a setting and never reads
    /// keystore or key passwords.
    /// </summary>
    public static class ReleaseSettingsMenu
    {
        const string MenuPath = "LogistiCore/Release/Check Release Settings";

        [MenuItem(MenuPath)]
        public static void CheckReleaseSettings()
        {
            var lines = ReleaseSettingsCheck.Evaluate(Read());
            var report = ReleaseSettingsCheck.Format(lines);
            var allOk = true;
            foreach (var line in lines)
            {
                allOk &= line.Status == ReleaseCheckStatus.Ok;
            }

            if (allOk)
            {
                Debug.Log(report);
            }
            else
            {
                Debug.LogWarning(report);
            }
        }

        static ReleaseSettingsSnapshot Read()
        {
            var settings = ClientEnvironmentSettings.Load();
            var local = Resources.Load<ClientEnvironmentSettings>(ClientEnvironmentSettings.LocalResourceName);
            var snapshot = new ReleaseSettingsSnapshot
            {
                BundleVersion = PlayerSettings.bundleVersion,
                AndroidVersionCode = PlayerSettings.Android.bundleVersionCode,
                IosBuildNumber = PlayerSettings.iOS.buildNumber,
                AndroidApplicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),
                IosApplicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS),
                UseCustomKeystore = PlayerSettings.Android.useCustomKeystore,
                KeystoreName = PlayerSettings.Android.keystoreName,
                KeyaliasName = PlayerSettings.Android.keyaliasName,
                AppleTeamId = PlayerSettings.iOS.appleDeveloperTeamID,
                ShowSplashScreen = PlayerSettings.SplashScreen.show,
                ShowUnityLogo = PlayerSettings.SplashScreen.showUnityLogo,
                SplashLogoCount = CountLogos(PlayerSettings.SplashScreen.logos),
                IosTargetDevice = PlayerSettings.iOS.targetDevice.ToString(),
                Environment = settings != null ? settings.Environment : ClientBackendEnvironment.Unconfigured,
                HasLocalEnvironment = local != null,
                IosApplicationIconSet = AppIconSlots.HasTexture(NamedBuildTarget.iOS, AppIconSlots.IosApplication),
                IosMarketingIconSet = AppIconSlots.HasTexture(NamedBuildTarget.iOS, AppIconSlots.IosMarketing),
                AndroidIconKindsAvailable = AppIconSlots.Kinds(NamedBuildTarget.Android).Length > 0,
                AndroidLegacyIconSet = AppIconSlots.HasTexture(NamedBuildTarget.Android, AppIconSlots.AndroidLegacy),
                AndroidAdaptiveIconSet = AppIconSlots.HasTexture(NamedBuildTarget.Android, AppIconSlots.AndroidAdaptive)
            };
            return snapshot;
        }

        static int CountLogos(PlayerSettings.SplashScreenLogo[] logos)
        {
            var count = 0;
            if (logos == null)
            {
                return 0;
            }

            foreach (var logo in logos)
            {
                if (logo.logo != null)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Reads PlayerSettings icon slots by kind name ("Marketing", "Legacy", "Adaptive"…).</summary>
    static class AppIconSlots
    {
        public const string IosApplication = "Application";
        public const string IosMarketing = "Marketing";
        public const string AndroidLegacy = "Legacy";
        public const string AndroidRound = "Round";
        public const string AndroidAdaptive = "Adaptive";

        public static PlatformIconKind[] Kinds(NamedBuildTarget target)
        {
            try
            {
                return PlayerSettings.GetSupportedIconKinds(target) ?? Array.Empty<PlatformIconKind>();
            }
            catch (Exception)
            {
                // The platform's build support module is not installed.
                return Array.Empty<PlatformIconKind>();
            }
        }

        /// <summary>
        /// Unity adds the API level to some kind names ("Adaptive (API 26)", "Round (API 25)"); only the name counts.
        /// </summary>
        public static bool Is(string unityName, string kindName)
        {
            var name = unityName ?? string.Empty;
            var suffix = name.IndexOf(" (", StringComparison.Ordinal);
            return string.Equals(suffix < 0 ? name : name.Substring(0, suffix), kindName,
                StringComparison.OrdinalIgnoreCase);
        }

        public static PlatformIconKind Find(NamedBuildTarget target, string kindName)
        {
            foreach (var kind in Kinds(target))
            {
                if (Is(kind.ToString(), kindName))
                {
                    return kind;
                }
            }

            return null;
        }

        /// <summary>True when at least one slot of the kind has a texture in each of its layers (Unity scales it).</summary>
        public static bool HasTexture(NamedBuildTarget target, string kindName)
        {
            var kind = Find(target, kindName);
            var icons = kind == null ? null : PlayerSettings.GetPlatformIcons(target, kind);
            if (icons == null)
            {
                return false;
            }

            foreach (var icon in icons)
            {
                var filled = true;
                for (var layer = 0; layer < Math.Max(1, icon.layerCount); layer++)
                {
                    filled &= icon.GetTexture(layer) != null;
                }

                if (filled)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
