using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Frees the meshes made for this visit when the scene goes (25 December): the static batches, and those of the models
    /// placed while playing (a ramp just built), which ProBuilder makes. They belong to no asset file, so the engine leaves
    /// them in memory after the scene is unloaded and makes new ones for every visit; every other mesh of the scene is an asset (FacilitySceneSetup) that is loaded once and shared by all visits. With both, nothing is left
    /// behind and no unused-asset scan has to follow a visit: that scan also threw out the Facility's own materials, pictures
    /// and sounds, so the next visit opened slower than one that came before the scan.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityMeshRelease : MonoBehaviour
    {
        /// <summary>How the engine names a static batch.</summary>
        const string BatchName = "Combined Mesh";

        /// <summary>How ProBuilder names a mesh it makes.</summary>
        const string ModelName = "pb_Mesh";

        static readonly List<GameObject> Roots = new List<GameObject>(64);
        static readonly List<MeshFilter> Filters = new List<MeshFilter>(256);
        readonly List<Mesh> _made = new List<Mesh>(32);

        void OnDisable()
        {
            // The whole scene is still there now; when this object is destroyed, parts of it may be gone.
            if (Application.isPlaying)
                Collect();
        }

        void OnDestroy()
        {
            if (!Application.isPlaying)
                return;
            for (var i = 0; i < _made.Count; i++)
            {
                if (_made[i] != null)
                    Destroy(_made[i]);
            }

            _made.Clear();
        }

        internal int Collect()
        {
            _made.Clear();
            if (!gameObject.scene.IsValid())
                return 0;
            gameObject.scene.GetRootGameObjects(Roots);
            Mesh last = null;
            for (var r = 0; r < Roots.Count; r++)
            {
                Roots[r].GetComponentsInChildren(true, Filters);
                for (var i = 0; i < Filters.Count; i++)
                {
                    var mesh = Filters[i].sharedMesh;
                    // The batches come in long runs; the name is read once for each run.
                    if (mesh == null || ReferenceEquals(mesh, last))
                        continue;
                    last = mesh;
                    if (_made.Contains(mesh))
                        continue;
                    var made = mesh.name;
                    if (made.StartsWith(BatchName, StringComparison.Ordinal) || made.StartsWith(ModelName, StringComparison.Ordinal))
                        _made.Add(mesh);
                }
            }

            Roots.Clear();
            Filters.Clear();
            return _made.Count;
        }
    }
}
