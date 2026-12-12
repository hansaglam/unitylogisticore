using System;
using LogistiCore.Facility;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Writes the facility's model kit (<see cref="FacilityModelKit"/>, docs/design/model-slotlari.md) for
    /// <see cref="FacilitySceneSetup"/>: the default prefab of every slot, generated from the primitives into
    /// <see cref="DefaultsFolder"/>, and the kit asset at <see cref="KitPath"/> that points each slot at its prefab.
    /// <para>
    /// A slot's prefab is, in order: a model file dropped at <c>&lt;Folder&gt;/&lt;slot&gt;.prefab</c>, <c>.fbx</c> or
    /// <c>.obj</c> (formats Unity 6.3 imports with no extra package; every file added is listed in
    /// docs/assets-lisanslar.md); else whatever prefab a designer put into the slot in the kit's Inspector (a file in the
    /// models folder named for the slot counts as dropped, not picked); else the
    /// generated default. Default prefabs carry a <see cref="FacilityModelPrefab"/> marker with
    /// <see cref="FacilityModelPrefab.Generated"/> set and are rewritten on every run; a file at a default's path without
    /// that marker (replaced by hand) is kept.
    /// </para>
    /// </summary>
    public static class FacilityModelKitSetup
    {
        public const string DefaultFolder = "Assets/Game/Facility/Models";
        public const string DefaultsFolder = DefaultFolder + "/Default";
        public const string KitPath = DefaultFolder + "/FacilityModelKit.asset";

        static readonly string[] Extensions = { ".prefab", ".fbx", ".obj" };

        static string _folder = DefaultFolder;

        /// <summary>Where dropped model files are looked for. Tests point it at a scratch folder and set it back.</summary>
        internal static string Folder
        {
            get => _folder;
            set => _folder = string.IsNullOrEmpty(value) ? DefaultFolder : value;
        }

        /// <summary>The path of a slot's generated default prefab.</summary>
        public static string DefaultPath(string slot)
        {
            return DefaultsFolder + "/" + slot + ".prefab";
        }

        /// <summary>The model file dropped for a slot in <see cref="Folder"/>, or null.</summary>
        public static GameObject LoadOverride(string slot)
        {
            if (string.IsNullOrEmpty(slot))
                return null;
            for (var i = 0; i < Extensions.Length; i++)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + slot + Extensions[i]);
                if (asset != null)
                    return asset;
            }

            return null;
        }

        /// <summary>True when the slot has a dropped model file in <see cref="Folder"/>.</summary>
        public static bool HasOverride(string slot)
        {
            return LoadOverride(slot) != null;
        }

        /// <summary>
        /// True when <paramref name="prefab"/> is the slot's file in the models folder (dropped there or written by
        /// FacilityModelBuilder). The kit holds it because it was the dropped model, not because a designer picked it, so
        /// when it is no longer the dropped model (the tests look in another folder) the slot goes back to its default.
        /// </summary>
        static bool IsDropFile(GameObject prefab, string slot)
        {
            var path = AssetDatabase.GetAssetPath(prefab);
            if (string.IsNullOrEmpty(path))
                return false;
            for (var i = 0; i < Extensions.Length; i++)
            {
                if (string.Equals(path, DefaultFolder + "/" + slot + Extensions[i], StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        /// <summary>True for a prefab the setup generated (it carries the marker with Generated set).</summary>
        public static bool IsGenerated(GameObject prefab)
        {
            var marker = prefab != null ? prefab.GetComponent<FacilityModelPrefab>() : null;
            return marker != null && marker.Generated;
        }

        /// <summary>
        /// Writes the default prefabs and the kit asset and returns the kit. <paramref name="buildPrimitives"/> builds a
        /// slot's primitives under the given root, in the slot anchor's space (the scene setup's palette is in it).
        /// </summary>
        public static FacilityModelKit EnsureKit(Action<string, Transform> buildPrimitives)
        {
            if (buildPrimitives == null)
                throw new ArgumentNullException(nameof(buildPrimitives));
            EnsureFolder(DefaultsFolder);

            var kit = AssetDatabase.LoadAssetAtPath<FacilityModelKit>(KitPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<FacilityModelKit>();
                AssetDatabase.CreateAsset(kit, KitPath);
            }

            foreach (var slot in FacilityModelKit.Slots)
            {
                var defaultPrefab = EnsureDefault(slot, buildPrimitives);
                var dropped = LoadOverride(slot);
                var current = kit.Get(slot);
                if (dropped != null)
                    kit.Set(slot, dropped);
                else if (current == null || current == defaultPrefab || IsGenerated(current) || IsDropFile(current, slot))
                    kit.Set(slot, defaultPrefab);
            }

            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            return kit;
        }

        /// <summary>
        /// Writes a slot's default prefab from the primitives, unless a hand-made file (no generated marker) stands at its
        /// path. Returns the prefab at the path.
        /// </summary>
        static GameObject EnsureDefault(string slot, Action<string, Transform> buildPrimitives)
        {
            var path = DefaultPath(slot);
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !IsGenerated(existing))
                return existing;

            var root = new GameObject(slot);
            try
            {
                buildPrimitives(slot, root.transform);
                var marker = root.AddComponent<FacilityModelPrefab>();
                DefaultFit(slot, out var fit, out var center, out var size);
                marker.Configure(fit, center, size, isGenerated: true);
                var saved = PrefabUtility.SaveAsPrefabAsset(root, path, out var success);
                if (!success || saved == null)
                    throw new InvalidOperationException("The default model prefab could not be written to " + path + ".");
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// How a slot's generated default fills its box: the vehicles (the parked van and curtain trailer too) and the worker as authored (their primitives are
        /// built in the anchor's space, wheels and mirrors a little outside the box), the rest stretched from the box they
        /// were built for (so they fill any footprint exactly; at the standard footprint the scale is 1).
        /// </summary>
        public static void DefaultFit(string slot, out FacilityModelFit fit, out Vector3 center, out Vector3 size)
        {
            switch (slot)
            {
                case FacilityModelKit.TruckCab:
                case FacilityModelKit.Trailer:
                case FacilityModelKit.CurtainTrailer:
                case FacilityModelKit.Van:
                case FacilityModelKit.Forklift:
                case FacilityModelKit.Worker:
                    fit = FacilityModelFit.AsAuthored;
                    FacilityModelKit.TryGetBox(slot, out center, out size);
                    return;
                case FacilityModelKit.WarehouseBase:
                case FacilityModelKit.Wing:
                case FacilityModelKit.ColdRoom:
                    fit = FacilityModelFit.Stretch;
                    var footprint = DefaultFootprint(slot);
                    FacilityModelKit.BuildingBox(slot, footprint.x, footprint.y, out center, out size);
                    return;
                default:
                    fit = FacilityModelFit.Stretch;
                    FacilityModelKit.TryGetBox(slot, out center, out size);
                    return;
            }
        }

        /// <summary>The footprint (metres, x by z) a building slot's default is built on: the v3.1 base building, wing and cold room.</summary>
        public static Vector2 DefaultFootprint(string slot)
        {
            var layout = FacilityPlotLayout.Default;
            switch (slot)
            {
                case FacilityModelKit.WarehouseBase:
                    var building = layout.RectWorldSize(FacilityV3Layout.Building);
                    return new Vector2(building.x, building.z);
                case FacilityModelKit.Wing:
                    FacilityV3Layout.TryGetWing(FacilityV3Layout.FixedRamps + 1, out var wing);
                    return new Vector2(wing.W * layout.CellSize, wing.H * layout.CellSize);
                case FacilityModelKit.ColdRoom:
                    var cold = FacilityV3Layout.ColdRoomSlot;
                    return new Vector2(cold.W * layout.CellSize, cold.H * layout.CellSize);
                default:
                    return Vector2.zero;
            }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var slash = path.LastIndexOf('/');
            var parent = path.Substring(0, slash);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
