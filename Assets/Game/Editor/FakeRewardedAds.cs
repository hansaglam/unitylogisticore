using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using LogistiCore.Backend;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// A pretend ad network for Play in the Editor, against the local emulator only (AD_REWARD_CONTRACT §9). A "watched" ad is
    /// reported by <c>backend/scripts/fake-ad.mjs</c>, which signs it with a key of its own and refuses anything but the local
    /// emulators; the backend then checks the signature as it will check Google's. Nothing is drawn: the ad is a short wait.
    /// Never in a player build.
    /// </summary>
    [InitializeOnLoad]
    public sealed class FakeRewardedAds : IRewardedAdFront
    {
        public enum Next
        {
            Watch = 0,

            /// <summary>Watched, but the network's word comes only with <see cref="Report"/>.</summary>
            WatchLate = 1,
            Stop = 2,
            Fail = 3
        }

        const string Menu = "LogistiCore/Store/Pretend Ads (local emulator)";
        const string OnKey = "LogistiCore.FakeAds.On";
        const double AdSeconds = 1.5d;

        /// <summary>How the next ad ends; back to <see cref="Next.Watch"/> afterwards.</summary>
        public static Next NextAd = Next.Watch;

        static string _late = "";
        bool _showing;

        static FakeRewardedAds()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && On && RewardedAdFronts.Current == null)
                    RewardedAdFronts.Register(new FakeRewardedAds());
                if (state == PlayModeStateChange.ExitingPlayMode && RewardedAdFronts.Current is FakeRewardedAds)
                    RewardedAdFronts.Register(null);
            };
        }

        /// <summary>Used from the next Play on; off after the Editor was closed.</summary>
        public static bool On
        {
            get => SessionState.GetBool(OnKey, false);
            set => SessionState.SetBool(OnKey, value);
        }

        [MenuItem(Menu)]
        static void Toggle() => On = !On;

        [MenuItem(Menu, true)]
        static bool Tick()
        {
            UnityEditor.Menu.SetChecked(Menu, On);
            return true;
        }

        public bool Ready => !_showing;

        public event Action Changed;

        public void Prepare()
        {
        }

        /// <summary>The network's word on an ad watched with <see cref="Next.WatchLate"/>.</summary>
        public static void Report()
        {
            if (_late.Length > 0)
                Run(_late);
            _late = "";
        }

        public bool Show(string adRewardId, Action<RewardedAdEnd> ended)
        {
            if (_showing || !ClientAdRequests.IsAdRewardId(adRewardId))
                return false;
            _showing = true;
            var next = NextAd;
            NextAd = Next.Watch;
            var until = EditorApplication.timeSinceStartup + AdSeconds;
            void Wait()
            {
                if (EditorApplication.isPlaying && EditorApplication.timeSinceStartup < until)
                    return;
                EditorApplication.update -= Wait;
                _showing = false;
                if (!EditorApplication.isPlaying)
                    return;
                if (next == Next.Watch)
                    Run(adRewardId);
                else if (next == Next.WatchLate)
                    _late = adRewardId;
                Changed?.Invoke();
                ended(next == Next.Stop ? RewardedAdEnd.Stopped : next == Next.Fail ? RewardedAdEnd.Failed : RewardedAdEnd.Watched);
            }

            EditorApplication.update += Wait;
            return true;
        }

        /// <summary>Runs the pretend network's script away from the main thread. What it prints is never logged.</summary>
        static void Run(string adRewardId)
        {
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "backend"));
            Task.Run(() =>
            {
                try
                {
                    var start = new ProcessStartInfo("node", "scripts/fake-ad.mjs " + adRewardId)
                    {
                        WorkingDirectory = folder,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true
                    };
                    start.EnvironmentVariables["FIRESTORE_EMULATOR_HOST"] = "127.0.0.1:8080";
                    start.EnvironmentVariables["FIREBASE_AUTH_EMULATOR_HOST"] = "127.0.0.1:9099";
                    start.EnvironmentVariables["METADATA_SERVER_DETECTION"] = "none";
                    using (var process = Process.Start(start))
                    {
                        process.StandardOutput.ReadToEnd();
                        process.WaitForExit();
                    }
                }
                catch (Exception)
                {
                    // The word never comes, as from a network that is down; the game says so by itself.
                }
            });
        }
    }
}
