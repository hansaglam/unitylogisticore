using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// LogistiCore/Release/Apply App Icon/L|A|B|C: after a confirmation, sets the iOS and Android app icons in Player
    /// Settings to one concept copied by tools/copy-app-icons.py. Writes ProjectSettings only when the owner runs it;
    /// nothing calls it automatically. Then run LogistiCore/Release/Check Release Settings.
    /// </summary>
    public static class AppIconMenu
    {
        const string MenuRoot = "LogistiCore/Release/Apply App Icon/";

        [MenuItem(MenuRoot + "L (Road and truck, the chosen icon)", false, 0)]
        public static void ApplyRoad()
        {
            Confirm(AppIconPlan.Find("L"));
        }

        [MenuItem(MenuRoot + "A (Dock)", false, 20)]
        public static void ApplyDock()
        {
            Confirm(AppIconPlan.Find("A"));
        }

        [MenuItem(MenuRoot + "B (Monogram)", false, 21)]
        public static void ApplyMonogram()
        {
            Confirm(AppIconPlan.Find("B"));
        }

        [MenuItem(MenuRoot + "C (Crate)", false, 22)]
        public static void ApplyCrate()
        {
            Confirm(AppIconPlan.Find("C"));
        }

        static void Confirm(AppIconConcept concept)
        {
            var adaptive = concept.HasAdaptiveLayers
                ? "Android gets adaptive, round and legacy icons."
                : "This concept has no Android adaptive layers: Android gets round and legacy icons, adaptive is cleared.";
            // -executeMethod LogistiCore.EditorTools.AppIconMenu.ApplyRoad: there is nobody to answer a window
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Apply app icon",
                    $"Set the iOS and Android app icons to concept {concept.Letter} ({concept.Label})?\n\n{adaptive}\n\n" +
                    "This changes ProjectSettings/ProjectSettings.asset.",
                    "Apply", "Cancel"))
            {
                return;
            }

            ApplyConcept(concept);
        }

        static void ApplyConcept(AppIconConcept concept)
        {
            var textures = new Dictionary<string, Texture2D>();
            foreach (var path in concept.RequiredAssets)
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (texture == null)
                {
                    Debug.LogError($"[LogistiCore] App icon {concept.Letter}: {path} is missing; run " +
                        "python3 -I tools/copy-app-icons.py. Nothing was changed.");
                    return;
                }

                textures[path] = texture;
            }

            var report = new StringBuilder($"[LogistiCore] App icon set to concept {concept.Letter} ({concept.Label}).");
            ApplyTarget(NamedBuildTarget.iOS, false, concept, textures, report);
            ApplyTarget(NamedBuildTarget.Android, true, concept, textures, report);
            AssetDatabase.SaveAssets();
            Debug.Log(report.ToString());
        }

        static void ApplyTarget(NamedBuildTarget target, bool android, AppIconConcept concept,
            Dictionary<string, Texture2D> textures, StringBuilder report)
        {
            var kinds = AppIconSlots.Kinds(target);
            if (kinds.Length == 0)
            {
                report.Append($"\n{target.TargetName}: no icon slots (build support not installed?), skipped.");
                return;
            }

            foreach (var kind in kinds)
            {
                var kindName = kind.ToString();
                if (!AppIconPlan.Handles(android, kindName))
                {
                    report.Append($"\n{target.TargetName} {kindName}: left as it is.");
                    continue;
                }

                var icons = PlayerSettings.GetPlatformIcons(target, kind);
                var layers = new List<string>();
                foreach (var icon in icons)
                {
                    for (var layer = 0; layer < Mathf.Max(1, icon.maxLayerCount); layer++)
                    {
                        var label = AppIconPlan.LayerLabel(kindName, LayerLabels(kind), layer);
                        var path = AppIconPlan.TextureFor(concept, android, kindName, label);
                        icon.SetTexture(path != null ? textures[path] : null, layer);
                        if (layers.Count < Mathf.Max(1, icon.maxLayerCount))
                        {
                            layers.Add($"{label ?? "icon"}={(path != null ? System.IO.Path.GetFileName(path) : "empty")}");
                        }
                    }
                }

                PlayerSettings.SetPlatformIcons(target, kind, icons);
                report.Append($"\n{target.TargetName} {kindName} ({icons.Length} slots): {string.Join(", ", layers)}");
            }
        }

        /// <summary>
        /// The kind's layer labels ("Background", "Foreground"…). Unity keeps them internal, so they are read by
        /// reflection; null when that fails, and AppIconPlan.LayerLabel then uses Unity's default adaptive order.
        /// </summary>
        static string[] LayerLabels(PlatformIconKind kind)
        {
            var property = typeof(PlatformIconKind).GetProperty("customLayerLabels",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return property?.GetValue(kind) as string[];
        }
    }
}
