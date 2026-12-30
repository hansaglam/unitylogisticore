using System;

namespace LogistiCore.EditorTools
{
    /// <summary>One app icon concept as tools/copy-app-icons.py lays it out under Assets/Game/AppIcon/.</summary>
    internal sealed class AppIconConcept
    {
        public AppIconConcept(string letter, string folder, string label, bool hasAdaptiveLayers)
        {
            Letter = letter;
            Folder = folder;
            Label = label;
            HasAdaptiveLayers = hasAdaptiveLayers;
        }

        public string Letter { get; }
        public string Folder { get; }
        public string Label { get; }

        /// <summary>The adaptive layers were drawn for the chosen icon (L) and the earlier favourite (A).</summary>
        public bool HasAdaptiveLayers { get; }

        public string IosMarketing => AppIconPlan.Root + Folder + "/ios-marketing-1024.png";
        public string AndroidLegacy => AppIconPlan.Root + Folder + "/android-legacy-512.png";
        public string AdaptiveBackground => AppIconPlan.Root + Folder + "/android-adaptive-background-432.png";
        public string AdaptiveForeground => AppIconPlan.Root + Folder + "/android-adaptive-foreground-432.png";
        public string AdaptiveMonochrome => AppIconPlan.Root + Folder + "/android-adaptive-monochrome-432.png";

        public string[] RequiredAssets => HasAdaptiveLayers
            ? new[] { IosMarketing, AndroidLegacy, AdaptiveBackground, AdaptiveForeground, AdaptiveMonochrome }
            : new[] { IosMarketing, AndroidLegacy };
    }

    /// <summary>
    /// Which texture goes into which Player Settings icon slot, as pure logic. Every iOS slot takes the 1024 icon and
    /// every Android legacy/round slot the 512 icon (Unity scales them); adaptive slots take the 432 layers by
    /// their layer label, and are cleared for a concept without adaptive layers.
    /// </summary>
    internal static class AppIconPlan
    {
        public const string Root = "Assets/Game/AppIcon/";
        public const string Background = "Background";
        public const string Foreground = "Foreground";
        public const string Monochrome = "Monochrome";

        /// <summary>L is the game's icon (owners, 30 December 2026); A, B and C are the earlier drafts.</summary>
        public static readonly AppIconConcept[] Concepts =
        {
            new AppIconConcept("L", "L-Road", "L road and truck", true),
            new AppIconConcept("A", "A-Dock", "Dock", true),
            new AppIconConcept("B", "B-Monogram", "Monogram", false),
            new AppIconConcept("C", "C-Crate", "Crate", false)
        };

        /// <summary>Unity's adaptive kind labels its two layers in this order when it gives no labels.</summary>
        static readonly string[] DefaultAdaptiveLabels = { Background, Foreground };

        public static AppIconConcept Find(string letter)
        {
            foreach (var concept in Concepts)
            {
                if (concept.Letter == letter)
                {
                    return concept;
                }
            }

            return null;
        }

        /// <summary>True for the icon kinds the menu writes; any other kind is left as it is.</summary>
        public static bool Handles(bool android, string kindName)
        {
            if (!android)
            {
                return true;
            }

            return AppIconSlots.Is(kindName, AppIconSlots.AndroidLegacy) || AppIconSlots.Is(kindName, AppIconSlots.AndroidRound)
                || AppIconSlots.Is(kindName, AppIconSlots.AndroidAdaptive);
        }

        public static string LayerLabel(string kindName, string[] customLabels, int layer)
        {
            if (customLabels != null && layer < customLabels.Length)
            {
                return customLabels[layer];
            }

            if (customLabels == null && AppIconSlots.Is(kindName, AppIconSlots.AndroidAdaptive) && layer < DefaultAdaptiveLabels.Length)
            {
                return DefaultAdaptiveLabels[layer];
            }

            return null;
        }

        /// <summary>The asset path for one layer of one slot; null clears that layer.</summary>
        public static string TextureFor(AppIconConcept concept, bool android, string kindName, string layerLabel)
        {
            if (!android)
            {
                return concept.IosMarketing;
            }

            if (AppIconSlots.Is(kindName, AppIconSlots.AndroidLegacy) || AppIconSlots.Is(kindName, AppIconSlots.AndroidRound))
            {
                return concept.AndroidLegacy;
            }

            if (!AppIconSlots.Is(kindName, AppIconSlots.AndroidAdaptive) || !concept.HasAdaptiveLayers)
            {
                return null;
            }

            if (Is(layerLabel, Background))
            {
                return concept.AdaptiveBackground;
            }

            if (Is(layerLabel, Foreground))
            {
                return concept.AdaptiveForeground;
            }

            return Is(layerLabel, Monochrome) ? concept.AdaptiveMonochrome : null;
        }

        static bool Is(string value, string name)
        {
            return string.Equals(value, name, StringComparison.OrdinalIgnoreCase);
        }
    }
}
