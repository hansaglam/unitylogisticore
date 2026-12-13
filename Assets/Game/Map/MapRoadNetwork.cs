using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>A road junction of the İ2 network (<c>tr-j-gebze</c>); never a contract origin or destination.</summary>
    public readonly struct MapRoadJunction
    {
        public readonly string Id;
        public readonly double Latitude;
        public readonly double Longitude;

        public MapRoadJunction(string id, double latitude, double longitude)
        {
            Id = id ?? "";
            Latitude = latitude;
            Longitude = longitude;
        }
    }

    /// <summary>
    /// One undirected road corridor (<c>e-06-71</c>) between two nodes. Its points sit in
    /// <see cref="MapRoadNetwork.Polyline"/> from <see cref="First"/>, <see cref="Count"/> [lon, lat] pairs drawn from
    /// <see cref="A"/> to <see cref="B"/>. The length is shown, never used in a client calculation.
    /// </summary>
    public readonly struct MapRoadEdge
    {
        public readonly string Id;
        public readonly string A;
        public readonly string B;
        public readonly int LengthKm;
        public readonly bool Motorway;
        public readonly bool MountainPass;

        /// <summary>A straight estimated corridor (no Natural Earth road); drawn like any other.</summary>
        public readonly bool Estimated;

        public readonly int First;
        public readonly int Count;

        public MapRoadEdge(string id, string a, string b, int lengthKm, bool motorway, bool mountainPass, bool estimated, int first, int count)
        {
            Id = id ?? "";
            A = a ?? "";
            B = b ?? "";
            LengthKm = lengthKm;
            Motorway = motorway;
            MountainPass = mountainPass;
            Estimated = estimated;
            First = first;
            Count = count;
        }
    }

    /// <summary>
    /// A contract's or delivery's corridor list as the backend pinned it (<c>routing.edgeIds</c> in order and
    /// <c>routing.nodeIds</c> for direction). Empty for contracts made before İ2: those draw today's straight line.
    /// </summary>
    public readonly struct MapRouteRef
    {
        public MapRouteRef(string[] nodeIds, string[] edgeIds)
        {
            NodeIds = nodeIds ?? new string[0];
            EdgeIds = edgeIds ?? new string[0];
        }

        public string[] NodeIds { get; }
        public string[] EdgeIds { get; }
        public bool HasEdges => EdgeIds != null && EdgeIds.Length > 0;
    }

    /// <summary>
    /// The İ2 Türkiye road network (<c>lc_tr_roads_v1</c>), baked from <c>data/geo/tr-roads.json</c>, and the
    /// assembly of a contract's route line from the backend's <c>routing.edgeIds</c> (in order) and
    /// <c>routing.nodeIds</c> (direction). Presentation only: distances, times and money come from the backend.
    /// </summary>
    public static class MapRoadNetwork
    {
        public static readonly MapRoadJunction[] Junctions = MapTurkeyCatalog.CreateJunctions();
        public static readonly MapRoadEdge[] Edges = MapTurkeyCatalog.CreateEdges();

        /// <summary>[longitude, latitude] pairs of every corridor, edge after edge.</summary>
        public static readonly float[] Polyline = MapTurkeyCatalog.CreatePolyline();

        /// <summary>The most points one assembled route may have (the route layer's buffer size).</summary>
        public const int MaxRoutePoints = 1024;

        /// <summary>Two points closer than this (degrees) are the same node where two corridors meet.</summary>
        const float JoinEpsilon = 0.0005f;

        static readonly Dictionary<string, int> EdgeIndex = BuildEdgeIndex();
        static readonly Dictionary<string, int> JunctionIndex = BuildJunctionIndex();

        static Dictionary<string, int> BuildEdgeIndex()
        {
            var index = new Dictionary<string, int>(Edges.Length, StringComparer.Ordinal);
            for (var i = 0; i < Edges.Length; i++)
                index[Edges[i].Id] = i;
            return index;
        }

        static Dictionary<string, int> BuildJunctionIndex()
        {
            var index = new Dictionary<string, int>(Junctions.Length, StringComparer.Ordinal);
            for (var i = 0; i < Junctions.Length; i++)
                index[Junctions[i].Id] = i;
            return index;
        }

        public static bool TryGetEdge(string id, out MapRoadEdge edge)
        {
            if (!string.IsNullOrEmpty(id) && EdgeIndex.TryGetValue(id, out var index))
            {
                edge = Edges[index];
                return true;
            }

            edge = default;
            return false;
        }

        /// <summary>A node's position: a city (new or old id) or a junction.</summary>
        public static bool TryNode(string id, out double latitude, out double longitude)
        {
            if (MapCities.TryGet(id, out var city))
            {
                latitude = city.Latitude;
                longitude = city.Longitude;
                return true;
            }

            if (!string.IsNullOrEmpty(id) && JunctionIndex.TryGetValue(id, out var index))
            {
                latitude = Junctions[index].Latitude;
                longitude = Junctions[index].Longitude;
                return true;
            }

            latitude = 0d;
            longitude = 0d;
            return false;
        }

        /// <summary>Point <paramref name="point"/> of <paramref name="edge"/> as (longitude, latitude), a to b.</summary>
        public static Vector2 EdgePoint(MapRoadEdge edge, int point)
        {
            var at = (edge.First + point) * 2;
            return new Vector2(Polyline[at], Polyline[at + 1]);
        }

        /// <summary>
        /// Joins the polylines of <paramref name="edgeIds"/> in order into one line of (longitude, latitude) points
        /// in <paramref name="lonLat"/>. <paramref name="nodeIds"/> (one more than the edges) gives the direction of
        /// travel and an edge stored the other way round is reversed; without usable node ids the direction follows
        /// from the shared ends. Returns the point count, or 0 when an edge is unknown, the edges don't connect,
        /// a node doesn't match its edge, or the line would not fit — the caller then draws today's straight line.
        /// </summary>
        public static int AssembleRoute(IList<string> nodeIds, IList<string> edgeIds, Vector2[] lonLat)
        {
            return AssembleRoute(nodeIds, edgeIds, lonLat, null);
        }

        /// <summary>
        /// <see cref="AssembleRoute(IList{string}, IList{string}, Vector2[])"/> that also writes, in
        /// <paramref name="nodeAt"/> (one more entry than the edges, when it is long enough), the point index where
        /// each route node lies: the start of each edge and the end of the last one (fb8 2: the map truck follows the
        /// backend's per-node times).
        /// </summary>
        public static int AssembleRoute(IList<string> nodeIds, IList<string> edgeIds, Vector2[] lonLat, int[] nodeAt)
        {
            var marks = nodeAt != null && edgeIds != null && nodeAt.Length > edgeIds.Count;
            if (edgeIds == null || edgeIds.Count == 0 || lonLat == null)
                return 0;

            var useNodes = nodeIds != null && nodeIds.Count == edgeIds.Count + 1;
            var count = 0;
            string end = null;
            for (var k = 0; k < edgeIds.Count; k++)
            {
                if (!TryGetEdge(edgeIds[k], out var edge) || edge.Count < 2)
                    return 0;

                bool forward;
                if (useNodes)
                {
                    var from = MapCities.Canonical(nodeIds[k]);
                    var to = MapCities.Canonical(nodeIds[k + 1]);
                    if (edge.A == from && edge.B == to)
                        forward = true;
                    else if (edge.B == from && edge.A == to)
                        forward = false;
                    else
                        return 0;
                }
                else if (end != null)
                {
                    if (edge.A == end)
                        forward = true;
                    else if (edge.B == end)
                        forward = false;
                    else
                        return 0;
                }
                else if (k + 1 < edgeIds.Count && TryGetEdge(edgeIds[k + 1], out var next))
                {
                    // The first edge runs towards the node it shares with the second.
                    forward = edge.B == next.A || edge.B == next.B;
                    if (!forward && edge.A != next.A && edge.A != next.B)
                        return 0;
                }
                else
                {
                    forward = true;
                }

                if (end != null && (forward ? edge.A : edge.B) != end)
                    return 0;

                if (marks)
                    nodeAt[k] = count;
                for (var p = 0; p < edge.Count; p++)
                {
                    var point = EdgePoint(edge, forward ? p : edge.Count - 1 - p);
                    if (count > 0 && p == 0 && (point - lonLat[count - 1]).sqrMagnitude < JoinEpsilon * JoinEpsilon)
                    {
                        if (marks)
                            nodeAt[k] = count - 1;
                        continue;
                    }

                    if (count >= lonLat.Length)
                        return 0;
                    lonLat[count] = point;
                    count++;
                }

                end = forward ? edge.B : edge.A;
            }

            if (marks)
                nodeAt[edgeIds.Count] = count - 1;
            return count < 2 ? 0 : count;
        }

        /// <summary>
        /// <see cref="AssembleRoute"/> projected into map world units (<see cref="MapProjection"/>), written over the
        /// same buffer. Returns the point count, or 0.
        /// </summary>
        public static int AssembleWorldRoute(IList<string> nodeIds, IList<string> edgeIds, Vector2[] points)
        {
            return AssembleWorldRoute(nodeIds, edgeIds, points, null);
        }

        /// <summary><see cref="AssembleWorldRoute(IList{string}, IList{string}, Vector2[])"/> with the nodes' point indices.</summary>
        public static int AssembleWorldRoute(IList<string> nodeIds, IList<string> edgeIds, Vector2[] points, int[] nodeAt)
        {
            var count = AssembleRoute(nodeIds, edgeIds, points, nodeAt);
            for (var i = 0; i < count; i++)
                points[i] = MapProjection.Project(points[i].y, points[i].x);
            return count;
        }
    }
}
