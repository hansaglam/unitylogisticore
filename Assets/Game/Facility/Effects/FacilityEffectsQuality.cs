using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The player's "Effects quality" display choice (Settings). Stored as the number, so the order is fixed.
    /// </summary>
    public enum FacilityEffectsQuality
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    /// <summary>
    /// What the device can do, read once from <see cref="SystemInfo"/> to choose the default quality.
    /// </summary>
    public readonly struct FacilityDeviceCapability
    {
        public readonly int SystemMemoryMb;
        public readonly int ProcessorCount;
        public readonly int GraphicsShaderLevel;

        public FacilityDeviceCapability(int systemMemoryMb, int processorCount, int graphicsShaderLevel)
        {
            SystemMemoryMb = systemMemoryMb;
            ProcessorCount = processorCount;
            GraphicsShaderLevel = graphicsShaderLevel;
        }

        public static FacilityDeviceCapability Current()
        {
            return new FacilityDeviceCapability(SystemInfo.systemMemorySize, SystemInfo.processorCount, SystemInfo.graphicsShaderLevel);
        }
    }

    /// <summary>
    /// What each quality level turns on. Pure functions, no state:
    /// <list type="bullet">
    /// <item>Low: no particles, no shadows, no colour grading, no appear animation (old devices).</item>
    /// <item>Medium: half the particles, hard shadows, colour grading.</item>
    /// <item>High: every particle, soft shadows, colour grading.</item>
    /// </list>
    /// </summary>
    public static class FacilityEffectsLevels
    {
        /// <summary>Below this much memory the default is Low (2 GB class phones report about 1.8–1.9 GB).</summary>
        public const int LowMemoryMb = 2500;

        /// <summary>From this much memory, with <see cref="HighProcessorCount"/> cores, the default is High.</summary>
        public const int HighMemoryMb = 5500;

        public const int HighProcessorCount = 6;

        /// <summary>Below this shader level (OpenGL ES 3.0 is 35) the GPU is too old for the extras.</summary>
        public const int MinShaderLevel = 35;

        public const float MediumParticleScale = 0.5f;

        public static bool IsDefined(int value)
        {
            return value >= (int)FacilityEffectsQuality.Low && value <= (int)FacilityEffectsQuality.High;
        }

        /// <summary>The level a device starts with before the player chooses one.</summary>
        public static FacilityEffectsQuality DefaultFor(FacilityDeviceCapability device)
        {
            if (device.SystemMemoryMb > 0 && device.SystemMemoryMb < LowMemoryMb)
                return FacilityEffectsQuality.Low;
            if (device.GraphicsShaderLevel > 0 && device.GraphicsShaderLevel < MinShaderLevel)
                return FacilityEffectsQuality.Low;
            if (device.SystemMemoryMb >= HighMemoryMb && device.ProcessorCount >= HighProcessorCount)
                return FacilityEffectsQuality.High;
            return FacilityEffectsQuality.Medium;
        }

        /// <summary>Multiplier on particle emission and the particle cap: 0 (off), 0.5 or 1.</summary>
        public static float ParticleScale(FacilityEffectsQuality quality)
        {
            switch (quality)
            {
                case FacilityEffectsQuality.High: return 1f;
                case FacilityEffectsQuality.Medium: return MediumParticleScale;
                default: return 0f;
            }
        }

        public static bool Particles(FacilityEffectsQuality quality)
        {
            return ParticleScale(quality) > 0f;
        }

        public static LightShadows Shadows(FacilityEffectsQuality quality)
        {
            switch (quality)
            {
                case FacilityEffectsQuality.High: return LightShadows.Soft;
                case FacilityEffectsQuality.Medium: return LightShadows.Hard;
                default: return LightShadows.None;
            }
        }

        public static bool PostProcessing(FacilityEffectsQuality quality)
        {
            return quality != FacilityEffectsQuality.Low;
        }

        /// <summary>
        /// The models' extra motion (forklift wheel spin, body pitch, mast and beacon; workers' corner turns and limb
        /// swing): off on Low.
        /// </summary>
        public static bool DetailMotion(FacilityEffectsQuality quality)
        {
            return quality != FacilityEffectsQuality.Low;
        }

        /// <summary>
        /// A finished structure's appear effect (scaffold drop, rise with overshoot, dust and flash;
        /// <see cref="FacilityStructureAppear"/>): off on Low, where the built structure replaces its site at once.
        /// </summary>
        public static bool AppearAnimation(FacilityEffectsQuality quality)
        {
            return quality != FacilityEffectsQuality.Low;
        }

        /// <summary>Sparkles around an appear flash: 6 on High, 3 on Medium, none on Low.</summary>
        public static int AppearSparkles(FacilityEffectsQuality quality)
        {
            switch (quality)
            {
                case FacilityEffectsQuality.High: return FacilityEffects.AppearSparkles;
                case FacilityEffectsQuality.Medium: return FacilityEffects.AppearSparkles / 2;
                default: return 0;
            }
        }

        /// <summary>The next level for a tap on the Settings row: Low → Medium → High → Low.</summary>
        public static FacilityEffectsQuality Next(FacilityEffectsQuality quality)
        {
            switch (quality)
            {
                case FacilityEffectsQuality.Low: return FacilityEffectsQuality.Medium;
                case FacilityEffectsQuality.Medium: return FacilityEffectsQuality.High;
                default: return FacilityEffectsQuality.Low;
            }
        }
    }
}
