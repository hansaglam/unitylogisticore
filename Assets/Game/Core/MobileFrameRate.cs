using UnityEngine;

namespace LogistiCore
{
    /// <summary>
    /// Applies the mobile frame-time target once. This is a target, not a measured result.
    /// vSync is cleared because a non-zero vSync count ignores Application.targetFrameRate.
    /// Phones ignore vSync and follow the target frame rate.
    /// </summary>
    public static class MobileFrameRate
    {
        public const int TargetFramesPerSecond = 60;

        /// <summary>
        /// While the phone's own battery saver is on the game draws half as often (27 Dec: heat and battery are among the
        /// genre's complaints). The player already told the phone; there is no second switch in the game.
        /// </summary>
        public const int SavingFramesPerSecond = 30;

        /// <summary>How often the phone is asked.</summary>
        const float AskSeconds = 10f;

        static float _askAt;

        /// <summary>Is the phone saving its battery? Tests replace it.</summary>
        internal static System.Func<bool> BatterySaver = PhoneBatterySaver;

        public static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetFramesPerSecond;
            _askAt = 0f;
        }

        /// <summary>Pumped every frame by the screens; asks the phone now and then and sets the rate when the answer changes.</summary>
        public static void Follow(float now)
        {
            if (now < _askAt && _askAt - now <= AskSeconds)
                return;
            _askAt = now + AskSeconds;
            var target = Target(BatterySaver());
            if (Application.targetFrameRate != target)
                Application.targetFrameRate = target;
        }

        internal static int Target(bool saving) => saving ? SavingFramesPerSecond : TargetFramesPerSecond;

        static bool PhoneBatterySaver()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return UnityEngine.iOS.Device.lowPowerModeEnabled;
#elif UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var power = activity.Call<AndroidJavaObject>("getSystemService", "power");
                return power != null && power.Call<bool>("isPowerSaveMode");
            }
            catch (AndroidJavaException)
            {
                return false;
            }
#else
            return false;
#endif
        }
    }
}
