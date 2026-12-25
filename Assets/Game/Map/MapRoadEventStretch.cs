using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The roads the events cover (Canlı Yollar), coloured on the map: the warning pink where trucks are slowed,
    /// the cyan where the road is clear; on the player's own route a wider band that shows on both sides of the route
    /// line. Four meshes at most, one per colour and width, filled only when the events change: a frame costs nothing.
    /// </summary>
    internal sealed class MapRoadEventStretch
    {
        internal const string Name = "EventStretch";

        /// <summary>Over the roads, under the route lines and the events' own loops.</summary>
        internal const int Order = MapRoadNetworkLayer.MotorwayOrder;
        internal const float Z = -0.005f;

        internal const float WidthPixels = 4f;
        internal const float RouteWidthPixels = 16f;
        const float Strength = 0.62f;
        const float RouteStrength = 0.50f;
        internal const int Kinds = 4;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int WidthId = Shader.PropertyToID("_WidthPixels");
        static readonly int PatternId = Shader.PropertyToID("_Pattern");
        static readonly int FillId = Shader.PropertyToID("_Fill");

        readonly Mesh[] _meshes = new Mesh[Kinds];
        readonly MeshRenderer[] _renderers = new MeshRenderer[Kinds];
        readonly Material[] _materials = new Material[Kinds];
        readonly bool[] _filled = new bool[Kinds];
        readonly Vector2[] _points = new Vector2[MapRoadEventSpot.MaxPoints];
        readonly float[] _along = new float[MapRoadEventSpot.MaxPoints];
        readonly List<Vector3> _vertices = new List<Vector3>(1024);
        readonly List<Vector2> _uv0 = new List<Vector2>(1024);
        readonly List<Vector2> _uv1 = new List<Vector2>(1024);
        readonly List<Vector2> _uv2 = new List<Vector2>(1024);
        readonly List<int> _triangles = new List<int>(3072);
        bool _shown = true;

        internal MapRoadEventStretch(Transform parent)
        {
            var template = Resources.Load<Material>(MapRouteLayer.MaterialResource);
            for (var i = 0; i < Kinds; i++)
            {
                var line = new GameObject(Name + i, typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.DontSave };
                line.transform.SetParent(parent, false);
                _meshes[i] = new Mesh { name = Name + i, hideFlags = HideFlags.DontSave };
                line.GetComponent<MeshFilter>().sharedMesh = _meshes[i];
                var material = template != null ? new Material(template) : new Material(Shader.Find(MapRouteLayer.ShaderName));
                material.name = Name + i;
                material.hideFlags = HideFlags.DontSave;
                var color = Clear(i) ? MapHudPalette.Cyan : MapHudPalette.Warn;
                color.a = OnRoute(i) ? RouteStrength : Strength;
                material.SetColor(ColorId, color);
                material.SetFloat(WidthId, OnRoute(i) ? RouteWidthPixels : WidthPixels);
                material.SetFloat(PatternId, (float)MapRoutePattern.Solid);
                material.SetFloat(FillId, MapRouteLayer.FullFill);
                _materials[i] = material;
                var renderer = line.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sortingOrder = Order;
                renderer.sharedMaterial = material;
                renderer.enabled = false;
                _renderers[i] = renderer;
            }
        }

        static bool Clear(int kind) => (kind & 1) != 0;
        static bool OnRoute(int kind) => (kind & 2) != 0;

        internal bool VisibleAt(bool clear, bool onRoute)
        {
            var renderer = _renderers[(clear ? 1 : 0) | (onRoute ? 2 : 0)];
            return renderer != null && renderer.enabled;
        }

        /// <summary>Fills the bands again for the events now on the map.</summary>
        internal void Rebuild(string[] edgeIds, MapRoadEventType[] types, bool[] onRoute, int count)
        {
            for (var kind = 0; kind < Kinds; kind++)
            {
                _vertices.Clear();
                _uv0.Clear();
                _uv1.Clear();
                _uv2.Clear();
                _triangles.Clear();
                for (var i = 0; i < count; i++)
                {
                    var clear = types[i] == MapRoadEventType.ClearRoad;
                    if (clear != Clear(kind) || onRoute[i] != OnRoute(kind))
                        continue;
                    var points = MapRoadEventSpot.Stretch(edgeIds[i], _points, _along);
                    MapRouteMesh.Append(_points, _along, points, Z, _vertices, _uv0, _uv1, _uv2, _triangles);
                }

                _filled[kind] = _vertices.Count > 0;
                if (_filled[kind])
                    MapRouteMesh.Apply(_meshes[kind], Z, _vertices, _uv0, _uv1, _uv2, _triangles);
                _renderers[kind].enabled = _shown && _filled[kind];
            }
        }

        /// <summary>The bands hide with the icons in the world view.</summary>
        internal void Show(bool shown)
        {
            if (shown == _shown)
                return;
            _shown = shown;
            for (var i = 0; i < Kinds; i++)
                _renderers[i].enabled = shown && _filled[i];
        }

        internal void Discard()
        {
            for (var i = 0; i < Kinds; i++)
            {
                Discard(_materials[i]);
                Discard(_meshes[i]);
            }
        }

        static void Discard(Object target)
        {
            if (target == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(target);
            else
                Object.DestroyImmediate(target);
        }
    }
}
