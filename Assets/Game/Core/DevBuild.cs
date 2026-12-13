namespace LogistiCore
{
    /// <summary>
    /// True in the Unity editor and in development players (<c>DEVELOPMENT_BUILD</c>), false in store and release
    /// players. Development-only copy, such as "No live operations are connected." (owner fb8 7), asks this.
    /// </summary>
    public static class DevBuild
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        const bool Compiled = true;
#else
        const bool Compiled = false;
#endif

        /// <summary>Test seam: a release (false) or development (true) player; null reads the build.</summary>
        internal static bool? OverrideForTests { get; set; }

        public static bool Active => OverrideForTests ?? Compiled;
    }
}
