using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The one scale of the interface (approved 16 Dec): every size is a design point and grows with
    /// screen height / 390, never below 1. An 844×390 phone screen is exactly the design; a 2532×1170 phone is 3×.
    /// On a device the scale is capped at 1.25 × (dpi / 160) so a tablet shows more instead of bigger.
    /// Pure functions; the only state is the tests' own density (<see cref="TestDpi"/>).
    /// </summary>
    public static class UiScale
    {
        public const float DesignHeight = 390f;
        public const float CapPerDensity = 1.25f;
        public const float BaselineDpi = 160f;

        /// <summary>Tests only: the density of the device a layout is checked for (a tablet's cap); 0 asks the device.</summary>
        internal static float TestDpi;

        /// <summary>Screen pixels per design point for a screen <paramref name="screenHeight"/> pixels high.</summary>
        public static float Factor(float screenHeight)
        {
            return Mathf.Max(1f, screenHeight / DesignHeight);
        }

        /// <summary>
        /// The same with the device cap. Pass 0 for <paramref name="dpi"/> where density means nothing
        /// (the editor's Game view): no cap then.
        /// </summary>
        public static float Factor(float screenHeight, float dpi)
        {
            var scale = Factor(screenHeight);
            if (dpi <= 0f)
                return scale;
            return Mathf.Max(1f, Mathf.Min(scale, CapPerDensity * dpi / BaselineDpi));
        }

        /// <summary>
        /// Screen pixels per design point on the screen the game runs on: <see cref="Factor(float)"/> with the
        /// device cap where there is a device (<see cref="DeviceDpi"/>). Layouts use this one.
        /// </summary>
        public static float Screen(float screenHeight)
        {
            return Factor(screenHeight, DeviceDpi());
        }

        /// <summary>Canvas units per design point on a canvas that scales by <paramref name="canvasScale"/>.</summary>
        public static float Unit(float screenHeight, float canvasScale)
        {
            var scale = Screen(screenHeight);
            return canvasScale > 0f ? scale / canvasScale : scale;
        }

        /// <summary>
        /// The density to cap with: the device's (or the Device Simulator's) on a phone or tablet, 0 elsewhere.
        /// </summary>
        public static float DeviceDpi()
        {
            if (TestDpi > 0f)
                return TestDpi;

            // The Device Simulator gives the simulated device's platform and density, but isMobilePlatform stays
            // the editor's (false): ask the platform too, so a simulated tablet is capped like the real one.
            var platform = UnityEngine.Device.Application.platform;
            var mobile = UnityEngine.Device.Application.isMobilePlatform
                || platform == RuntimePlatform.IPhonePlayer
                || platform == RuntimePlatform.Android;
            return mobile ? UnityEngine.Device.Screen.dpi : 0f;
        }
    }
}
