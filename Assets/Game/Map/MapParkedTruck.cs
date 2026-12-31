using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// First minutes (31 Dec): the player's truck was nowhere until it had a job. While one of the company's trucks waits
    /// for work, one stands on a road out of the headquarters, ready to leave: the same truck the roads carry
    /// (<see cref="MapTruckSheet"/>) at the same size, and never in the sea or beside its road. It says "you have a truck, and it is free", not where a truck is:
    /// the backend keeps no place for a waiting one. It fades out as the last free truck leaves. Presentation only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapParkedTruck : MonoBehaviour
    {
        /// <summary>From the headquarters' mark to the truck's middle, in points: the truck clears the mark's ring.</summary>
        internal const float Far = 29f;

        /// <summary>Its cab and its back wheels are this far from its middle, in points.</summary>
        const float Reach = 9f;

        /// <summary>What a road that ends before the truck does loses.</summary>
        const float ShortCost = 15f;

        /// <summary>A place this far from every other city is good enough to keep; another must be this much freer.</summary>
        internal const float Free = 20f;
        internal const float Better = 6f;

        /// <summary>What a place over a city's name loses, and the truck's half size there, in points.</summary>
        const float NameCost = 25f;
        static readonly Vector2 Half = new Vector2(16f, 8f);
        const float FadeSeconds = 0.4f;
        const float LookSeconds = 0.25f;

        /// <summary>From the coupling, the sprites' pivot, back to the truck's middle, metres.</summary>
        const float MiddleBack = MapTruckSheet.Length * 0.5f + MapTruckSheet.Coupling;

        readonly Rect[] _names = new Rect[MapRouteLayer.MaxLabelRects];
        int _nameCount;
        MapMarkerLayer _markers;
        Camera _camera;
        SpriteRenderer _cab;
        SpriteRenderer _trailer;
        float _alpha;
        float _wait;
        bool _wanted;
        int _city = -1;
        int _place = -1;
        readonly List<Vector2[]> _roads = new List<Vector2[]>();
        internal bool Shown => _alpha > 0f && _cab != null && _cab.enabled;
        internal int Place => _place;

        internal static MapParkedTruck Create(GameObject item, Camera camera, MapMarkerLayer markers)
        {
            if (item == null)
                return null;
            var parked = item.GetComponent<MapParkedTruck>();
            if (parked == null)
                parked = item.AddComponent<MapParkedTruck>();
            parked._camera = camera;
            parked._markers = markers;
            return parked;
        }

        void LateUpdate()
        {
            if (_camera == null || !_camera.orthographic)
                return;
            _wait -= Time.unscaledDeltaTime;
            if (_wait <= 0f)
            {
                _wait = LookSeconds;
                Look();
                Settle(_camera.orthographicSize, Screen.width, Screen.height, _camera.transform.position);
            }

            Step(_camera.orthographicSize, Screen.width, Screen.height, Time.unscaledDeltaTime);
        }

        /// <summary>Whether a truck waits at a headquarters now (a quarter-second look, not every frame).</summary>
        internal void Look()
        {
            var cities = MapCityStore.Current;
            var city = cities.HasHeadquarters ? MapCities.IndexOf(MapCities.Canonical(cities.HeadquartersCityId)) : -1;
            if (city != _city)
            {
                _city = city;
                _place = -1;
                Roads(city, _roads);
            }

            _wanted = city >= 0 && !MapHeadquartersPanel.AnyOpen && AnyFree(MapDispatch.Fleet, MapDispatch.Road);
        }

        internal static bool AnyFree(MapFleetSnapshot fleet, MapRoadDeliverySnapshot road)
        {
            for (var i = 0; fleet.Assets != null && i < fleet.Assets.Length; i++)
            {
                if (fleet.Assets[i].IsVehicle && MapFleetDuties.Of(fleet, fleet.Assets[i], road) == MapFleetDuty.Idle)
                    return true;
            }

            return false;
        }

        /// <summary>The road it stands on in this view; on another road it fades in anew.</summary>
        void Settle(float orthographicSize, int width, int height, Vector2 centre)
        {
            if (_city < 0)
                return;
            var pixel = MapMarkerLod.UnitsPerPixel(orthographicSize, height);
            var scale = MapCommandLayout.PointScale(width, height);
            _nameCount = _markers != null ? _markers.CopyLabelRects(width, height, _names) : 0;
            var home = MapProjection.Project(MapCities.All[_city].Latitude, MapCities.All[_city].Longitude);
            var place = Pick(_city, _roads, scale * pixel, _place, _names, _nameCount, MapMarkerLod.ToScreen(home, centre, pixel, width, height), scale);
            if (place != _place && _place >= 0)
                _alpha = 0f;
            _place = place;
        }

        /// <summary>Fades it and keeps it at its size and place on the road for this view. No allocation once it exists.</summary>
        internal void Step(float orthographicSize, float width, float height, float seconds)
        {
            _alpha = Mathf.MoveTowards(_alpha, _wanted ? 1f : 0f, seconds / FadeSeconds);
            if (_alpha <= 0f || _city < 0 || _place < 0 || _place >= _roads.Count || !MapTruckSheet.Ready)
            {
                if (_cab != null && _cab.enabled)
                    _cab.enabled = _trailer.enabled = false;
                return;
            }

            if (_cab == null)
            {
                _cab = Part("ParkedCab");
                _trailer = Part("ParkedTrailer");
            }

            var point = MapCommandLayout.PointScale(width, height) * MapMarkerLod.UnitsPerPixel(orthographicSize, height);
            Stand(_roads[_place], point, out var middle, out var ahead);
            var heading = MapTruckSheet.Heading(ahead);
            var metre = MapRouteLayer.TruckPoints / MapTruckSheet.Length * point;
            var at = middle + ahead * (MiddleBack * metre);
            Pose(_cab, MapTruckSheet.Cab(heading), at, metre, -0.002f);
            Pose(_trailer, MapTruckSheet.Trailer(heading, false), at, metre, 0f);
        }

        void Pose(SpriteRenderer part, Sprite sprite, Vector2 at, float metre, float depth)
        {
            part.enabled = true;
            if (part.sprite != sprite)
                part.sprite = sprite;
            part.transform.localPosition = new Vector3(at.x, at.y, depth);
            part.transform.localScale = new Vector3(metre, metre, 1f);
            part.color = new Color(1f, 1f, 1f, _alpha);
        }

        /// <summary>The roads that leave city <paramref name="index"/>, each from the city outwards, in map units.</summary>
        internal static void Roads(int index, List<Vector2[]> roads)
        {
            roads.Clear();
            if (index < 0 || index >= MapCities.All.Length)
                return;
            Leave(MapCities.All[index].Id, -1, new List<Vector2>(), roads);
        }

        /// <summary>
        /// Every road out of a node, after the points <paramref name="way"/> already has. One that ends at a junction goes on
        /// into the next road: Yalova's all do, a few kilometres out.
        /// </summary>
        static void Leave(string node, int came, List<Vector2> way, List<Vector2[]> roads)
        {
            var edges = MapRoadNetwork.Edges;
            for (var i = 0; i < edges.Length; i++)
            {
                var from = MapCities.Canonical(edges[i].A) == node;
                if (i == came || (!from && MapCities.Canonical(edges[i].B) != node) || edges[i].Count < 2)
                    continue;
                var road = new List<Vector2>(way);
                for (var k = way.Count > 0 ? 1 : 0; k < edges[i].Count; k++)
                {
                    var point = MapRoadNetwork.EdgePoint(edges[i], from ? k : edges[i].Count - 1 - k);
                    road.Add(MapProjection.Project(point.y, point.x));
                }

                var end = from ? edges[i].B : edges[i].A;
                if (came < 0 && !MapCities.TryGet(end, out _))
                    Leave(end, i, road, roads);
                else
                    roads.Add(road.ToArray());
            }
        }

        /// <summary>
        /// The truck's middle and way on a road that starts at the city, with <paramref name="point"/> map units to a point.
        /// False when the road ends under the truck.
        /// </summary>
        internal static bool Stand(Vector2[] road, float point, out Vector2 middle, out Vector2 ahead)
        {
            var whole = Nose(road, (Far + Reach) * point, out var front, out var next);
            var back = Tail(road, front, next, Reach * 2f * point);
            middle = (front + back) * 0.5f;
            var way = front - back;
            ahead = way.sqrMagnitude > 1e-12f ? way.normalized : Vector2.right;
            return whole;
        }

        /// <summary>Where the road first is <paramref name="far"/> from its start; its end, and false, when it never is.</summary>
        static bool Nose(Vector2[] road, float far, out Vector2 at, out int next)
        {
            for (next = 1; next < road.Length; next++)
            {
                if (Vector2.Distance(road[0], road[next]) < far)
                    continue;
                at = At(road[next - 1], road[next], road[0], far);
                return true;
            }

            next = road.Length - 1;
            at = road[next];
            return false;
        }

        /// <summary>Back along the road from the nose until <paramref name="length"/> lies between them: a road may turn round.</summary>
        static Vector2 Tail(Vector2[] road, Vector2 nose, int next, float length)
        {
            var from = nose;
            for (var i = next - 1; i >= 0; i--)
            {
                if (Vector2.Distance(nose, road[i]) >= length)
                    return At(from, road[i], nose, length);
                from = road[i];
            }

            return from;
        }

        /// <summary>
        /// Where the way from <paramref name="a"/>, nearer than <paramref name="far"/> to <paramref name="centre"/>, to
        /// <paramref name="b"/>, farther, is exactly that far (a line through a circle).
        /// </summary>
        static Vector2 At(Vector2 a, Vector2 b, Vector2 centre, float far)
        {
            var start = a - centre;
            var way = b - a;
            var square = way.sqrMagnitude;
            if (square <= 0f)
                return b;
            var half = Vector2.Dot(start, way);
            var root = Mathf.Sqrt(Mathf.Max(0f, half * half - square * (start.sqrMagnitude - far * far)));
            return Vector2.Lerp(a, b, (root - half) / square);
        }

        /// <summary>
        /// The road out of city <paramref name="index"/> where the truck covers no other city's mark and no name, with
        /// <paramref name="point"/> map units to a point; -1 without a road. It keeps <paramref name="kept"/> while that is
        /// free enough, so the truck does not hop about during a zoom.
        /// </summary>
        internal static int Pick(int index, List<Vector2[]> roads, float point, int kept, Rect[] names = null, int nameCount = 0, Vector2 homeOnScreen = default, float scale = 1f)
        {
            if (roads.Count == 0)
                return -1;
            var best = kept >= 0 && kept < roads.Count ? kept : 0;
            var room = Worth(index, roads[best], point, names, nameCount, homeOnScreen, scale);
            if (kept == best && room >= Free)
                return kept;
            for (var i = 0; i < roads.Count; i++)
            {
                var here = i == best ? room : Worth(index, roads[i], point, names, nameCount, homeOnScreen, scale);
                if (here <= room + (kept >= 0 ? Better : 0.01f))
                    continue;
                best = i;
                room = here;
            }

            return best;
        }

        static float Worth(int index, Vector2[] road, float point, Rect[] names, int nameCount, Vector2 homeOnScreen, float scale)
        {
            var whole = Stand(road, point, out var middle, out _);
            return Room(index, middle, point) - (whole ? 0f : ShortCost)
                - Covered(names, nameCount, homeOnScreen + (middle - road[0]) / point * scale, scale);
        }

        static float Covered(Rect[] names, int count, Vector2 at, float scale)
        {
            var truck = new Rect(at - Half * scale, Half * (2f * scale));
            for (var i = 0; names != null && i < count; i++)
            {
                if (names[i].Overlaps(truck))
                    return NameCost;
            }

            return 0f;
        }

        /// <summary>Points from the truck's middle to the nearest other city, no more than twice <see cref="Free"/>.</summary>
        static float Room(int index, Vector2 at, float point)
        {
            var least = Free * 2f;
            for (var i = 0; i < MapCities.All.Length; i++)
            {
                if (i == index)
                    continue;
                var other = MapProjection.Project(MapCities.All[i].Latitude, MapCities.All[i].Longitude);
                least = Mathf.Min(least, Vector2.Distance(at, other) / point);
            }

            return least;
        }

        SpriteRenderer Part(string name)
        {
            var part = new GameObject(name, typeof(SpriteRenderer)) { hideFlags = HideFlags.DontSave };
            part.transform.SetParent(transform, false);
            var renderer = part.GetComponent<SpriteRenderer>();
            renderer.sortingOrder = MapRouteLayer.VehicleOrder;
            return renderer;
        }
    }
}
