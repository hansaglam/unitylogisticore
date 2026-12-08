using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Switches for options the v2.0 client keeps hidden. Rewarded ads move to v2.1 (10 December
    /// decision): until the backend verifies ad rewards, every "with an ad" option (the 100% cancel
    /// refund, a doubled reward, an ad speed-up) stays out of the UI. One flag, default hidden; tests
    /// may turn it on and must turn it off again.
    /// </summary>
    internal static class UiFeatures
    {
        /// <summary>True only when rewarded-ad options may be shown. Default false (hidden).</summary>
        internal static bool RewardedAds { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            RewardedAds = false;
        }
    }
}
