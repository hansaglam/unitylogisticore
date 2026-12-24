using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Every light value of the Facility in one place: sun, ambient, sky, haze and colour grading. The scene is built with
    /// <see cref="BlueHour"/> and keeps it (24 December: a brighter blue hour than the 16 December draft, which was too dark
    /// on a phone); a later day-night cycle would add sets here. The ramp lamps are surfaces, not lights
    /// (<see cref="FacilityStructureModels.BuildRamp"/>).
    /// </summary>
    public struct FacilityLight
    {
        public Vector3 SunEuler;
        public Color Sun;
        public float SunIntensity;
        public float ShadowStrength;

        public Color AmbientSky;
        public Color AmbientEquator;
        public Color AmbientGround;

        /// <summary>The camera's background and the haze.</summary>
        public Color Sky;

        /// <summary>Linear haze, metres from the camera (80 m back): only the far top of the view softens.</summary>
        public float FogStart;
        public float FogEnd;

        // Colour grading (off on Low quality, so the materials and the light carry the look on their own).
        public float Exposure;
        public float Contrast;
        public float Saturation;
        public float Temperature;
        public Color Filter;
        public float Vignette;

        /// <summary>The hour after sunset: cool light over the yard, so the red trucks and the warm ramps stand out.</summary>
        public static readonly FacilityLight BlueHour = new FacilityLight
        {
            SunEuler = new Vector3(42f, -40f, 0f),
            Sun = new Color(0.79f, 0.85f, 0.95f),
            SunIntensity = 1.25f,
            ShadowStrength = 0.42f,
            AmbientSky = new Color(0.55f, 0.62f, 0.73f),
            AmbientEquator = new Color(0.44f, 0.49f, 0.57f),
            AmbientGround = new Color(0.29f, 0.32f, 0.38f),
            Sky = new Color(0.106f, 0.173f, 0.267f),
            FogStart = 110f,
            FogEnd = 320f,
            Exposure = 0.05f,
            Contrast = 8f,
            Saturation = 0f,
            Temperature = -5f,
            Filter = Color.white,
            Vignette = 0.16f
        };
    }
}
