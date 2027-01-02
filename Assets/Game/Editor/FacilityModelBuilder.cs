using System;
using System.Collections.Generic;
using LogistiCore.Facility;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using Object = UnityEngine.Object;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Builds the facility's own low-poly models with ProBuilder (12 December; menu
    /// <c>LogistiCore → Facility → Build Low-Poly Models</c>) from <see cref="FacilityModelBlueprints"/>: each blueprint
    /// group becomes one <see cref="ProBuilderMesh"/> made of ProBuilder shapes (cubes, prisms, cylinders) fitted into
    /// their part boxes, wedged by moving vertices and merged with <see cref="CombineMeshes"/>, in the shared palette
    /// materials. The models are saved as prefabs at <c>Assets/Game/Facility/Models/&lt;Slot&gt;.prefab</c> — the folder
    /// <see cref="FacilityModelKitSetup"/> takes dropped models from — so the kit points its slots at them and the
    /// primitive defaults stay as the fallback. The ProBuilder components stay on the prefabs, so the owner can keep
    /// editing them in ProBuilder; ProBuilder rebuilds a mesh from its data when it loads and bakes scene copies on build.
    /// <para>
    /// A prefab at a model's path that this builder did not write (no <see cref="BuiltLabel"/>) is never overwritten.
    /// After building, the facility scene is set up again so it shows the new models.
    /// </para>
    /// </summary>
    public static class FacilityModelBuilder
    {
        const string MenuPath = "LogistiCore/Facility/Build Low-Poly Models";

        /// <summary>Asset label on every prefab this builder wrote.</summary>
        public const string BuiltLabel = "LogistiCoreBuiltModel";

        static string _folder = FacilityModelKitSetup.DefaultFolder;

        /// <summary>Where the prefabs go. Tests point it at a scratch folder and set it back.</summary>
        internal static string Folder
        {
            get => _folder;
            set => _folder = string.IsNullOrEmpty(value) ? FacilityModelKitSetup.DefaultFolder : value;
        }

        public static string PrefabPath(string slot)
        {
            return Folder + "/" + slot + ".prefab";
        }

        [MenuItem(MenuPath)]
        public static void BuildFromMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[LogistiCore] Exit Play mode before building the facility models.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var written = BuildAll();
            Debug.Log("[LogistiCore] Facility low-poly models written: " + written + " of " + FacilityModelBlueprints.Slots.Length + ". Setting up the facility scene with them.");
            FacilitySceneSetup.EnsureAll(openScene: true);
        }

        /// <summary>Writes every built slot's prefab (skipping hand-made files) and returns how many were written.</summary>
        public static int BuildAll()
        {
            var materials = LoadMaterials();
            var written = 0;
            foreach (var slot in FacilityModelBlueprints.Slots)
            {
                if (Build(slot, materials) != null)
                    written++;
            }

            AssetDatabase.SaveAssets();
            return written;
        }

        /// <summary>True for a prefab this builder wrote.</summary>
        public static bool IsBuilt(GameObject prefab)
        {
            if (prefab == null)
                return false;
            var labels = AssetDatabase.GetLabels(prefab);
            return Array.IndexOf(labels, BuiltLabel) >= 0;
        }

        /// <summary>
        /// Builds one slot's model and saves it as a prefab; returns the prefab, or null when a hand-made file stands at
        /// its path or the slot has no blueprint.
        /// </summary>
        public static GameObject Build(string slot, IReadOnlyDictionary<string, Material> materials)
        {
            var blueprint = FacilityModelBlueprints.For(slot);
            if (blueprint == null)
                return null;

            var path = PrefabPath(slot);
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !IsBuilt(existing))
            {
                Debug.LogWarning("[LogistiCore] Kept the hand-made model at " + path + "; delete it to build the low-poly one.");
                return null;
            }

            EnsureFolder(Folder);
            var root = Instantiate(blueprint, materials);
            try
            {
                var saved = PrefabUtility.SaveAsPrefabAsset(root, path, out var success);
                if (!success || saved == null)
                    throw new InvalidOperationException("The model prefab could not be written to " + path + ".");
                AssetDatabase.SetLabels(saved, new[] { BuiltLabel });
                return saved;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Makes a blueprint's model in the open scene: a root named after the slot carrying the
        /// <see cref="FacilityModelPrefab"/> marker (fit and authored box from the blueprint, not generated), one child per
        /// group with its ProBuilder mesh, without the faces nobody can see (<see cref="FacilityUnseenFaces.StripModel"/>).
        /// The caller owns (and destroys) it.
        /// </summary>
        public static GameObject Instantiate(FacilityModelBlueprint blueprint, IReadOnlyDictionary<string, Material> materials)
        {
            if (blueprint == null)
                throw new ArgumentNullException(nameof(blueprint));

            var root = new GameObject(blueprint.Slot);
            try
            {
                foreach (var group in blueprint.Groups)
                {
                    var mesh = BuildGroup(blueprint.Slot, group, materials);
                    if (mesh == null)
                        continue;
                    mesh.gameObject.name = group.Name;
                    mesh.transform.SetParent(root.transform, false);
                    mesh.transform.localPosition = group.Pivot;
                    mesh.transform.localRotation = Quaternion.identity;
                    mesh.transform.localScale = Vector3.one;
                }

                FacilityUnseenFaces.StripModel(root, SeenFrom(blueprint.Slot));

                var marker = root.AddComponent<FacilityModelPrefab>();
                marker.Configure(blueprint.Fit, blueprint.BoxCenter, blueprint.BoxSize, isGenerated: false);
                return root;
            }
            catch
            {
                Object.DestroyImmediate(root);
                throw;
            }
        }

        /// <summary>One group's parts as ProBuilder shapes in group space (model space minus the pivot), merged into one mesh.</summary>
        static ProBuilderMesh BuildGroup(string slot, FacilityModelGroup group, IReadOnlyDictionary<string, Material> materials)
        {
            var meshes = new List<ProBuilderMesh>(group.Parts.Count);
            try
            {
                foreach (var part in group.Parts)
                    meshes.Add(BuildPart(slot, part, group.Pivot, materials));
                if (meshes.Count == 0)
                    return null;
                if (meshes.Count == 1)
                    return meshes[0];

                var target = meshes[0];
                var combined = CombineMeshes.Combine(meshes, target);
                if (combined == null || combined.Count != 1 || combined[0] != target)
                    throw new InvalidOperationException("ProBuilder could not merge the parts of " + group.Name + ".");
                return target;
            }
            finally
            {
                // Merged parts (all but the target) are spent.
                for (var i = 1; i < meshes.Count; i++)
                {
                    if (meshes[i] != null)
                        Object.DestroyImmediate(meshes[i].gameObject);
                }
            }
        }

        /// <summary>
        /// One part: the ProBuilder shape for it, its vertices fitted into the part's box (turned by its yaw) and moved into
        /// group space, a wedge's top edge pushed back, one material on every face: the painted sheet's where the part has a
        /// place on it (<see cref="FacilityPaint"/>), else its flat one.
        /// </summary>
        static ProBuilderMesh BuildPart(string slot, FacilityModelPart part, Vector3 pivot, IReadOnlyDictionary<string, Material> materials)
        {
            ProBuilderMesh mesh;
            var turn = Quaternion.Euler(0f, part.Yaw, 0f);
            switch (part.Shape)
            {
                case FacilityModelShape.Gable:
                    mesh = ShapeGenerator.GeneratePrism(PivotLocation.Center, Vector3.one);
                    break;
                case FacilityModelShape.Cylinder:
                    mesh = Round(Mathf.Max(6, part.Sides));
                    // The generated cylinder stands on Y; lay its axis along X.
                    turn *= Quaternion.Euler(0f, 0f, 90f);
                    break;
                case FacilityModelShape.Plate:
                    mesh = ProBuilderMesh.Create(
                        new[] { new Vector3(0f, -0.5f, -0.5f), new Vector3(0f, 0.5f, -0.5f), new Vector3(0f, 0.5f, 0.5f), new Vector3(0f, -0.5f, 0.5f) },
                        new[] { new Face(new[] { 0, 1, 2, 0, 2, 3 }) });
                    break;
                case FacilityModelShape.Column:
                    // Stands on Y as generated: a faceted trunk or crown.
                    mesh = Round(Mathf.Max(FacilityModelPart.MinUprightSides, part.Sides));
                    break;
                case FacilityModelShape.Cone:
                    // Apex up, as generated: a conifer tier or a crown's top.
                    mesh = ShapeGenerator.GenerateCone(PivotLocation.Center, 0.5f, 1f, Mathf.Max(FacilityModelPart.MinUprightSides, part.Sides));
                    break;
                default:
                    mesh = ShapeGenerator.GenerateCube(PivotLocation.Center, Vector3.one);
                    break;
            }

            mesh.transform.position = Vector3.zero;
            mesh.transform.rotation = Quaternion.identity;
            mesh.transform.localScale = Vector3.one;

            var positions = new List<Vector3>(mesh.positions);
            var min = positions[0];
            var max = positions[0];
            for (var i = 1; i < positions.Count; i++)
            {
                min = Vector3.Min(min, positions[i]);
                max = Vector3.Max(max, positions[i]);
            }

            var center = (min + max) * 0.5f;
            var extent = max - min;
            // A cylinder's own axes before it is laid down: its height is the part's X size.
            var size = part.Shape == FacilityModelShape.Cylinder
                ? new Vector3(part.Size.y, part.Size.x, part.Size.z)
                : part.Size;
            var top = float.NegativeInfinity;
            var front = float.PositiveInfinity;
            for (var i = 0; i < positions.Count; i++)
            {
                var p = positions[i] - center;
                var unit = new Vector3(
                    extent.x > 1e-6f ? p.x / extent.x : part.Shape == FacilityModelShape.Plate ? 0.5f : 0f,
                    extent.y > 1e-6f ? p.y / extent.y : 0f,
                    extent.z > 1e-6f ? p.z / extent.z : 0f);
                var local = Vector3.Scale(unit, size);
                positions[i] = part.Center - pivot + turn * local;
                top = Mathf.Max(top, local.y);
                front = Mathf.Min(front, local.z);
            }

            if (part.Shape == FacilityModelShape.Wedge && part.Taper != 0f)
            {
                // The top edge on the −Z side moves back along +Z (part axes): a raked face.
                var back = turn * new Vector3(0f, 0f, part.Taper);
                for (var i = 0; i < positions.Count; i++)
                {
                    var local = Quaternion.Inverse(turn) * (positions[i] - (part.Center - pivot));
                    if (Mathf.Abs(local.y - top) < 1e-4f && Mathf.Abs(local.z - front) < 1e-4f)
                        positions[i] += back;
                }
            }

            mesh.positions = positions;
            var painted = FacilityPaint.MaterialOf(slot, part);
            if (painted != null && (materials == null || !materials.ContainsKey(painted)))
                painted = null;
            if (materials != null && materials.TryGetValue(painted ?? part.Material, out var material) && material != null)
                mesh.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (painted != null)
                Paint(mesh, slot, part, pivot);
            mesh.ToMesh();
            mesh.Refresh();
            return mesh;
        }

        /// <summary>Lays every face of a painted part on its picture.</summary>
        static void Paint(ProBuilderMesh mesh, string slot, in FacilityModelPart part, Vector3 pivot)
        {
            var positions = mesh.positions;
            var uv = new Vector2[positions.Count];
            foreach (var face in mesh.faces)
            {
                face.manualUV = true;
                var indexes = face.indexes;
                var normal = Vector3.Cross(positions[indexes[1]] - positions[indexes[0]], positions[indexes[2]] - positions[indexes[0]]).normalized;
                foreach (var index in face.distinctIndexes)
                    uv[index] = FacilityPaint.UvOf(slot, part, positions[index] + pivot, normal);
            }

            mesh.textures = uv;
        }

        /// <summary>From where a model that never turns is seen; empty for the others (vehicles, trees, pallets).</summary>
        static Vector3[] SeenFrom(string slot)
        {
            switch (slot)
            {
                case FacilityModelKit.RampDoor:
                    // The door leaf casts no shadow, so only the camera's side of it counts. Its model fills a unit box that
                    // the ramp stretches to the opening and the rolling door squeezes in height: seen from inside that box
                    // the camera stands in another direction each time.
                    var ramp = FacilityV3Layout.Ramp(1);
                    var width = FacilityStructureModels.DoorWidth(ramp.W * FacilityPlotLayout.DefaultCellSize);
                    var looks = new Vector3[5];
                    for (var i = 0; i < looks.Length; i++)
                    {
                        var height = (FacilityStructureModels.DoorHeight - FacilityStructureModels.DockHeight) * (1f - 0.24f * i);
                        var toCamera = FacilityUnseenFaces.ToCamera;
                        looks[i] = new Vector3(toCamera.x / width, toCamera.y / height, toCamera.z / FacilityStructureModels.DoorThickness);
                    }

                    return looks;
                case FacilityModelKit.WarehouseBase:
                case FacilityModelKit.Wing:
                case FacilityModelKit.Booth:
                    return FacilityUnseenFaces.OnBuildings;
                default:
                    return Array.Empty<Vector3>();
            }
        }

        /// <summary>
        /// ProBuilder's cylinder (standing on Y, 1 m across and high) with each end as one flat face: the same shape on two
        /// triangles fewer per end than its fans round a middle point.
        /// </summary>
        static ProBuilderMesh Round(int sides)
        {
            // An even number, like ProBuilder's own.
            sides += sides & 1;
            var positions = new List<Vector3>(sides * 6);
            var faces = new List<Face>(sides + 2);
            var circle = new Vector3[sides];
            for (var i = 0; i < sides; i++)
            {
                var angle = 360f / sides * i * Mathf.Deg2Rad;
                circle[i] = new Vector3(Mathf.Cos(angle) * 0.5f, 0f, Mathf.Sin(angle) * 0.5f);
            }

            for (var i = 0; i < sides; i++)
            {
                var at = positions.Count;
                var next = circle[(i + 1) % sides];
                positions.Add(circle[i]);
                positions.Add(circle[i] + Vector3.up);
                positions.Add(next);
                positions.Add(next + Vector3.up);
                faces.Add(new Face(new[] { at, at + 1, at + 2, at + 1, at + 3, at + 2 }));
            }

            for (var end = 0; end < 2; end++)
            {
                var at = positions.Count;
                foreach (var point in circle)
                    positions.Add(end == 0 ? point : point + Vector3.up);
                var indexes = new List<int>((sides - 2) * 3);
                for (var i = 1; i < sides - 1; i++)
                {
                    indexes.Add(at);
                    indexes.Add(end == 0 ? at + i : at + i + 1);
                    indexes.Add(end == 0 ? at + i + 1 : at + i);
                }

                faces.Add(new Face(indexes));
            }

            return ProBuilderMesh.Create(positions, faces);
        }

        /// <summary>The palette materials the blueprints use, written by the facility setup when missing.</summary>
        public static Dictionary<string, Material> LoadMaterials()
        {
            FacilitySceneSetup.EnsureGeneratedMaterials();
            var materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            var names = new List<string>(FacilityModelBlueprints.Materials);
            names.AddRange(FacilityPaint.ModelMaterials);
            foreach (var name in names)
            {
                var path = FacilitySceneSetup.GeneratedFolder + "/Facility" + name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                    throw new InvalidOperationException("The palette material " + path + " is missing; run LogistiCore/Facility/Setup and Recreate Facility Scene once.");
                materials[name] = material;
            }

            return materials;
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
