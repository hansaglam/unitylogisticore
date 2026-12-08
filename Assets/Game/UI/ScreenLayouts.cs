using System;
using UnityEngine;

namespace LogistiCore.UI
{
    public enum ScreenLayoutMode
    {
        Portrait = 0,
        Landscape = 1
    }

    /// <summary>
    /// Requests a layout at runtime. Every main screen (Home, Company, the map, Facility) requests
    /// landscape, and PlayerSettings allow only LandscapeLeft and LandscapeRight.
    /// Portrait remains for the foundation verification scene only. This does not write PlayerSettings.
    /// </summary>
    public static class ScreenLayouts
    {
        public static ScreenLayoutMode Requested { get; private set; }

        public static void Apply(ScreenLayoutMode mode)
        {
            Requested = mode;
            Screen.autorotateToPortraitUpsideDown = false;

            switch (mode)
            {
                case ScreenLayoutMode.Portrait:
                    Screen.autorotateToPortrait = true;
                    Screen.autorotateToLandscapeLeft = false;
                    Screen.autorotateToLandscapeRight = false;
                    Screen.orientation = ScreenOrientation.Portrait;
                    break;

                case ScreenLayoutMode.Landscape:
                    Screen.autorotateToPortrait = false;
                    Screen.autorotateToLandscapeLeft = true;
                    Screen.autorotateToLandscapeRight = true;
                    Screen.orientation = ScreenOrientation.AutoRotation;
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }
    }
}
