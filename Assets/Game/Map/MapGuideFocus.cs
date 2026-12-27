using LogistiCore.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Map
{
    /// <summary>
    /// Owner, 28 Dec: when the first-run guide opens, the map shows the player's headquarters in the part of the map its
    /// card leaves free. Both guides (<see cref="AppTutorial"/>, <see cref="MapFirstJobGuide"/>) put their card above the
    /// tab bar in the middle of the screen, and neither moved the camera at its first step: they opened over the view the
    /// headquarters screen had left (<see cref="MapHeadquartersPanel"/>: the city and its neighbours left of its own
    /// card, which is east of the opening view, and a view of the player's own, so it stays) or over the opening view,
    /// where a southern city lies under the card. At its first step each guide now asks for the least slide that brings
    /// the headquarters beside, above or below its card (<see cref="MapCameraRig.RevealInAny"/>). Without a known
    /// headquarters nothing moves.
    /// </summary>
    public static class MapGuideFocus
    {
        /// <summary>The most windows <see cref="Windows"/> writes: the map above, below, left and right of the card.</summary>
        public const int MaxWindows = 4;

        static readonly Rect[] Open = new Rect[MaxWindows];
        static readonly Vector2[] Points = new Vector2[1];

        /// <summary>
        /// Writes into <paramref name="into"/> the parts of <paramref name="free"/> (screen pixels: the map the HUD leaves,
        /// <see cref="MapPlayArea.FreeMap"/>) that <paramref name="card"/> does not cover, each less the room a city's
        /// dot needs at <paramref name="point"/> screen pixels per design point: its rings below (<see cref="Below"/>),
        /// its rings and its name above (<see cref="Above"/>), the name's room at the sides
        /// (<see cref="MapCommandShell.CityNameRoomPoints"/>), and returns how many. A card clear of the map leaves the
        /// whole of it. Pure, no allocation.
        /// </summary>
        public static int Windows(Rect free, Rect card, float point, Rect[] into)
        {
            if (into == null || into.Length == 0 || free.width < 1f || free.height < 1f)
                return 0;
            if (point < 1f)
                point = 1f;

            var side = (MapCommandShell.CityNameRoomPoints + UiMetrics.Edge) * point;
            var below = Below * point;
            var above = Above * point;
            var count = 0;
            if (card.width < 1f || card.height < 1f || !card.Overlaps(free))
            {
                Add(free, side, below, above, into, ref count);
                return count;
            }

            Add(Rect.MinMaxRect(free.xMin, Mathf.Max(free.yMin, card.yMax), free.xMax, free.yMax), side, below, above, into, ref count);
            Add(Rect.MinMaxRect(free.xMin, free.yMin, free.xMax, Mathf.Min(free.yMax, card.yMin)), side, below, above, into, ref count);
            Add(Rect.MinMaxRect(free.xMin, free.yMin, Mathf.Min(free.xMax, card.xMin), free.yMax), side, below, above, into, ref count);
            Add(Rect.MinMaxRect(Mathf.Max(free.xMin, card.xMax), free.yMin, free.xMax, free.yMax), side, below, above, into, ref count);
            return count;
        }

        /// <summary>Design points kept under a dot's centre: its outer ring and half an edge.</summary>
        public static float Below => MapCityMarks.OuterRingPoints * 0.5f + UiMetrics.Edge * 0.5f;

        /// <summary>Design points kept over a dot's centre: its outer ring and its name, which stands above it.</summary>
        public static float Above => MapCityMarks.OuterRingPoints * 0.5f + MapMarkerLayer.SelectedName.Line;

        static void Add(Rect part, float side, float below, float above, Rect[] into, ref int count)
        {
            if (count >= into.Length)
                return;
            var window = Rect.MinMaxRect(part.xMin + side, part.yMin + below, part.xMax - side, part.yMax - above);
            if (window.width >= 1f && window.height >= 1f)
                into[count++] = window;
        }

        /// <summary>
        /// The view that shows <paramref name="city"/> clear of <paramref name="card"/> (pure; what
        /// <see cref="ShowHeadquarters"/> asks the camera for): the same view when the city already sits in the free
        /// map, else the least slide (<see cref="MapCameraRig.RevealAnyStep"/>). False, and the same view, when no
        /// view shows it.
        /// </summary>
        public static bool Step(
            MapScope scope,
            Vector2 city,
            Vector2 center,
            float size,
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            float point,
            Rect card,
            Vector2 worldMin,
            Vector2 worldMax,
            out Vector2 newCenter,
            out float newSize)
        {
            var windows = new Rect[MaxWindows];
            var count = Windows(MapPlayArea.FreeMap(screenWidth, screenHeight, safeArea, point), card, point, windows);
            var aspect = screenHeight < 1f ? 1f : screenWidth / screenHeight;
            return MapCameraRig.RevealAnyStep(scope, new[] { city }, 1, center, size, aspect, screenWidth, screenHeight, safeArea, windows, count, worldMin, worldMax, out newCenter, out newSize) >= 0;
        }

        /// <summary>
        /// Brings the headquarters into the map <paramref name="card"/> (screen pixels) leaves free, when a guide opens in
        /// <paramref name="scene"/> and that scene's map knows the headquarters; nothing happens otherwise. True when the
        /// city is shown (it may already have been).
        /// </summary>
        public static bool ShowHeadquarters(Scene scene, Rect card)
        {
            if (!Application.isPlaying)
                return false;
            var store = MapCityStore.Current;
            if (!store.HasHeadquarters || !MapCities.TryGet(MapCities.Canonical(store.HeadquartersCityId), out var city))
                return false;
            var rig = Object.FindAnyObjectByType<MapCameraRig>();
            if (rig == null || rig.gameObject.scene != scene)
                return false;

            var point = UiScale.Screen(Screen.height);
            var count = Windows(MapPlayArea.FreeMap(Screen.width, Screen.height, Screen.safeArea, point), card, point, Open);
            Points[0] = MapProjection.Project(city.Latitude, city.Longitude);
            return rig.RevealInAny(Points, 1, Open, count);
        }
    }
}
