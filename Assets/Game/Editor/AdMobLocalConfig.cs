using System.IO;
using System.Reflection;
using LogistiCore.Backend;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Lends the owner's AdMob app id (<see cref="AdMobConfig.LocalConfigAssetPath"/>, gitignored) to the ad plugin's build steps,
    /// which write it into the Android manifest and Info.plist. The committed settings keep Google's sample ids: the library
    /// stops the app at start when it finds none, even with ads switched off. The loaded settings object is changed in memory
    /// only, and the plugin's own manifest file, which it rewrites on every Android build, is put back afterwards. With
    /// <see cref="ClientLaunchSwitches.RewardedAds"/> on, a release build without the real ids stops here.
    /// </summary>
    public sealed class AdMobLocalConfig : IPreprocessBuildWithReport
    {
        const string SettingsResource = "GoogleMobileAdsSettings";
        const string AndroidField = "adMobAndroidAppId";
        const string IosField = "adMobIOSAppId";
        const string Manifest = "Assets/Plugins/Android/GoogleMobileAdsPlugin.androidlib/AndroidManifest.xml";

        static ScriptableObject _lent;
        static byte[] _manifest;

        /// <summary>Before the plugin's own steps (-1 and 0).</summary>
        public int callbackOrder => -50;

        public void OnPreprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (target != BuildTarget.iOS && target != BuildTarget.Android)
                return;
            var ios = target == BuildTarget.iOS;
            var config = AdMobConfig.Parse(File.Exists(AdMobConfig.LocalConfigAssetPath) ? File.ReadAllText(AdMobConfig.LocalConfigAssetPath) : "");
            var real = AdMobConfig.Complete(config, ios);
            var development = (report.summary.options & BuildOptions.Development) != 0;
            if (Missing(ClientLaunchSwitches.RewardedAds, real, development))
                throw new BuildFailedException("Rewarded ads are switched on, but " + AdMobConfig.LocalConfigAssetPath + " has no AdMob app and ad unit id for this platform.");
            _manifest = !ios && File.Exists(Manifest) ? File.ReadAllBytes(Manifest) : null;
            Lend(real ? config.androidAppId : AdMobConfig.SampleAndroidApp, real ? config.iosAppId : AdMobConfig.SampleIosApp, ios);
        }

        internal static bool Missing(bool switchedOn, bool real, bool development) => switchedOn && !real && !development;

        static void Lend(string android, string ios, bool forIos)
        {
            _lent = Resources.Load<ScriptableObject>(SettingsResource);
            if (_lent == null)
                throw new BuildFailedException("The ad plugin's settings (Assets/GoogleMobileAds/Resources) are missing: the app would stop at start.");
            Field(forIos ? IosField : AndroidField).SetValue(_lent, forIos ? ios : android);
        }

        static FieldInfo Field(string name)
        {
            var field = _lent.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null)
                throw new BuildFailedException("The ad plugin's settings have no field " + name + ": check AdMobLocalConfig against the plugin's version.");
            return field;
        }

        /// <summary>After the plugin's Info.plist step (order 1).</summary>
        [PostProcessBuild(1000)]
        static void GiveBack(BuildTarget target, string path)
        {
            if (_lent != null)
            {
                Field(AndroidField).SetValue(_lent, AdMobConfig.SampleAndroidApp);
                Field(IosField).SetValue(_lent, AdMobConfig.SampleIosApp);
                _lent = null;
            }

            if (_manifest != null)
                File.WriteAllBytes(Manifest, _manifest);
            _manifest = null;
        }
    }
}
