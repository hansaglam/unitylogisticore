using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Draws the facility grid as thin quads just above the ground. The mesh is built once when the
    /// component is enabled, never per frame, and is not saved with the scene.
    /// Build mode can toggle this object to show or hide the grid.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class FacilityGridView : MonoBehaviour
    {
        [SerializeField] FacilitySite site;
        [SerializeField] float lineWidth = 0.06f;
        [SerializeField] float lift = 0.02f;

        Mesh _mesh;

        public FacilitySite Site => site;

        void OnEnable()
        {
            Rebuild();
        }

        void OnDisable()
        {
            ReleaseMesh();
        }

        /// <summary>Rebuilds the line mesh from the site settings. Call after changing the site in the editor.</summary>
        public void Rebuild()
        {
            if (site == null)
                return;

            var grid = site.CreateGrid();
            var filter = GetComponent<MeshFilter>();
            if (_mesh == null)
            {
                _mesh = new Mesh();
                _mesh.name = "FacilityGridLines";
                _mesh.hideFlags = HideFlags.DontSave;
            }

            Fill(_mesh, grid, lineWidth, lift, transform);
            filter.sharedMesh = _mesh;
        }

        internal static int LineCount(int width, int depth)
        {
            return width + 1 + depth + 1;
        }

        static void Fill(Mesh mesh, FacilityGrid grid, float lineWidth, float lift, Transform space)
        {
            var lines = LineCount(grid.Width, grid.Depth);
            var vertices = new Vector3[lines * 4];
            var triangles = new int[lines * 6];
            var half = Mathf.Max(0.001f, lineWidth) * 0.5f;
            var min = grid.MinXZ;
            var max = grid.MaxXZ;
            var y = grid.Origin.y + lift;
            var line = 0;

            for (var x = 0; x <= grid.Width; x++)
            {
                var wx = min.x + x * grid.CellSize;
                Quad(vertices, triangles, line++, space,
                    new Vector3(wx - half, y, min.y - half),
                    new Vector3(wx - half, y, max.y + half),
                    new Vector3(wx + half, y, max.y + half),
                    new Vector3(wx + half, y, min.y - half));
            }

            for (var z = 0; z <= grid.Depth; z++)
            {
                var wz = min.y + z * grid.CellSize;
                Quad(vertices, triangles, line++, space,
                    new Vector3(min.x - half, y, wz - half),
                    new Vector3(min.x - half, y, wz + half),
                    new Vector3(max.x + half, y, wz + half),
                    new Vector3(max.x + half, y, wz - half));
            }

            mesh.Clear();
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        static void Quad(Vector3[] vertices, int[] triangles, int index, Transform space, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var v = index * 4;
            vertices[v] = space.InverseTransformPoint(a);
            vertices[v + 1] = space.InverseTransformPoint(b);
            vertices[v + 2] = space.InverseTransformPoint(c);
            vertices[v + 3] = space.InverseTransformPoint(d);

            var t = index * 6;
            triangles[t] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;
            triangles[t + 3] = v;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
        }

        void ReleaseMesh()
        {
            if (_mesh == null)
                return;

            var filter = GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh == _mesh)
                filter.sharedMesh = null;

            if (Application.isPlaying)
                Destroy(_mesh);
            else
                DestroyImmediate(_mesh);

            _mesh = null;
        }
    }
}
