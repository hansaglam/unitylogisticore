using System;
using LogistiCore.Facility;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The round mark over a truck whose road moment waits for an answer (<see cref="MapRoadMoments"/>): the moment's
    /// picture in a glass ring that breathes a little. It follows the truck, and a tap brings the question back after the
    /// player put it away. It hides under open panels, strips and the bars as the road events' pictures do, and no name
    /// reads under it. Built on the map canvas in play mode, like <see cref="MapRoadEventChip"/>; a frame only places the
    /// marks, so it allocates nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapRoadMomentBubble : MonoBehaviour
    {
        public const string ObjectName = "MapRoadMomentBubble";
        public const int Max = 3;
        public const float SizePoints = 38f;
        const float PicturePoints = 30f;
        const float IconPoints = 20f;

        /// <summary>From the truck to the mark's middle, points.</summary>
        const float LiftPoints = 34f;
        const float Breath = 0.05f;
        const float StepPoints = 8f;

        static readonly Rect[] Covers = new Rect[MapPanelCover.Max];
        static MapRoadMomentBubble _current;

        readonly RectTransform[] _marks = new RectTransform[Max];
        readonly Image[] _pictures = new Image[Max];
        readonly Image[] _icons = new Image[Max];
        readonly string[] _ids = new string[Max];
        readonly Vector2[] _screen = new Vector2[Max];
        FacilityEffectsSettings _effects;
        Camera _camera;
        RectTransform _root;
        Canvas _canvas;
        int _count;
        float _unit;
        float _time;
        bool _dirty = true;
        DateTime _next = DateTime.MinValue;

        internal int Count => _count;
        internal bool VisibleAt(int index) => index >= 0 && index < _count && _marks[index].gameObject.activeSelf;
        internal string DeliveryAt(int index) => index >= 0 && index < _count ? _ids[index] : "";
        internal Vector2 ScreenAt(int index) => _screen[index];
        internal static MapRoadMomentBubble Current => _current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _current = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            var active = SceneManager.GetActiveScene();
            if (active.IsValid())
                AttachTo(active);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            AttachTo(scene);
        }

        /// <summary>The map scene's marks, created once under the map canvas (play mode).</summary>
        public static MapRoadMomentBubble AttachTo(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.path != MapRibbonPresenter.MapScenePath)
                return null;
            Camera camera = null;
            Canvas canvas = null;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var existing = roots[i].GetComponentInChildren<MapRoadMomentBubble>(true);
                if (existing != null)
                    return existing;
                if (camera == null)
                {
                    var rig = roots[i].GetComponentInChildren<MapCameraRig>(true);
                    if (rig != null)
                        camera = rig.GetComponent<Camera>();
                }

                // The map canvas is the one that holds the city labels.
                if (canvas == null && roots[i].transform.Find("CityLabels") != null)
                    canvas = roots[i].GetComponent<Canvas>();
            }

            if (camera == null || canvas == null)
                return null;
            var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(canvas.transform, false);
            return Create(item, camera);
        }

        internal static MapRoadMomentBubble Create(GameObject item, Camera camera)
        {
            var bubble = item.GetComponent<MapRoadMomentBubble>();
            if (bubble == null)
                bubble = item.AddComponent<MapRoadMomentBubble>();
            bubble._camera = camera;
            bubble._root = (RectTransform)item.transform;
            OverlayWidgets.Stretch(bubble._root);
            bubble._canvas = item.GetComponentInParent<Canvas>();
            _current = bubble;
            return bubble;
        }

        /// <summary>The marks' screen rectangles, for the map's names to keep out of. No allocation.</summary>
        internal static int Collect(Scene scene, float width, float height, Rect[] destination, int start)
        {
            var count = start;
            if (_current == null || _current.gameObject.scene != scene)
                return count;
            // In steps: the truck creeps on every frame, the names need not be placed again for each of its pixels.
            var step = StepPoints * MapCommandLayout.PointScale(width, height);
            var size = SizePoints / StepPoints * step + step;
            for (var i = 0; i < _current._count && count < destination.Length; i++)
            {
                if (!_current.VisibleAt(i))
                    continue;
                var at = _current._screen[i];
                destination[count++] = new Rect(Mathf.Round(at.x / step) * step - size * 0.5f, Mathf.Round(at.y / step) * step - size * 0.5f, size, size);
            }

            return count;
        }

        /// <summary>A tap on a mark brings its question back to the strip.</summary>
        public static bool TapAt(Vector2 screen)
        {
            return _current != null && _current.Tap(screen, Screen.width, Screen.height);
        }

        internal bool Tap(Vector2 screen, float width, float height)
        {
            var reach = UiMetrics.MinTouch * 0.5f * MapCommandLayout.PointScale(width, height);
            for (var i = 0; i < _count; i++)
            {
                if (!VisibleAt(i) || (_screen[i] - screen).sqrMagnitude > reach * reach)
                    continue;
                MapRoadMoments.Reopen(_ids[i]);
                return true;
            }

            return false;
        }

        void OnEnable()
        {
            _current = this;
            MapRoadMoments.Changed += MarkDirty;
            MapDispatch.Changed += MarkDirty;
            MapDispatchDemo.Changed += MarkDirty;
            _dirty = true;
        }

        void OnDisable()
        {
            if (_current == this)
                _current = null;
            MapRoadMoments.Changed -= MarkDirty;
            MapDispatch.Changed -= MarkDirty;
            MapDispatchDemo.Changed -= MarkDirty;
        }

        void MarkDirty()
        {
            _dirty = true;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || _camera == null)
                return;
            Tick(Time.unscaledDeltaTime, Screen.width, Screen.height, Screen.safeArea);
        }

        /// <summary>One frame (tests call it).</summary>
        internal void Tick(float seconds, float width, float height, Rect safe)
        {
            var now = MapRoadMoments.ServerNow;
            if (_dirty || now >= _next)
                Find(now);
            if (_count == 0)
                return;
            var point = MapCommandLayout.PointScale(width, height);
            if (_canvas == null)
                _canvas = _root.GetComponentInParent<Canvas>();
            var unit = point / Mathf.Max(0.05f, _canvas != null ? _canvas.scaleFactor : 1f);
            if (Mathf.Abs(unit - _unit) > 0.0001f || _marks[0] == null)
                Build(unit);
            _time += seconds;
            var calm = !UiFeel.RoadEventMotion(UiFeel.Read(ref _effects));
            var scale = calm ? 1f : 1f + Breath * Mathf.Sin(_time * 3.2f);
            var covers = MapPanelCover.Collect(gameObject.scene, width, height, Covers, 0);
            MapPlayArea.Chrome(width, height, safe, point, out var top, out var tabBar);
            var layer = MapRouteLayer.Current;
            var eventCamera = _canvas != null && _canvas.renderMode == RenderMode.ScreenSpaceCamera ? _canvas.worldCamera : null;
            var size = SizePoints * point;
            for (var i = 0; i < _count; i++)
            {
                var on = layer != null && layer.TryVehicle(_ids[i], out var world) && Place(i, world, point, eventCamera);
                if (on)
                {
                    var rect = new Rect(_screen[i].x - size * 0.5f, _screen[i].y - size * 0.5f, size, size);
                    on = !MapPanelCover.Touches(rect, Covers, covers) && !top.Overlaps(rect) && !tabBar.Overlaps(rect);
                }

                if (_marks[i].gameObject.activeSelf != on)
                    _marks[i].gameObject.SetActive(on);
                if (on)
                    _marks[i].localScale = new Vector3(scale, scale, 1f);
            }
        }

        bool Place(int index, Vector2 world, float point, Camera eventCamera)
        {
            var at = _camera.WorldToScreenPoint(new Vector3(world.x, world.y, 0f));
            _screen[index] = new Vector2(at.x, at.y + LiftPoints * point);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, _screen[index], eventCamera, out var local))
                return false;
            if ((_marks[index].anchoredPosition - local).sqrMagnitude > 0.01f)
                _marks[index].anchoredPosition = local;
            return true;
        }

        void Find(DateTime now)
        {
            _dirty = false;
            var road = MapDispatch.Road;
            _next = MapRoadMoments.NextChange(road, now);
            var before = _count;
            _count = 0;
            for (var i = 0; road.Items != null && (!road.Synthetic || MapDispatch.Demo) && i < road.Items.Length && _count < Max; i++)
            {
                if (!MapRoadMoments.IsOpen(road.Items[i], now))
                    continue;
                _ids[_count] = road.Items[i].DeliveryId;
                if (_marks[_count] != null)
                    Dress(_count, road.Items[i].Moment.Type);
                _count++;
            }

            for (var i = _count; i < before; i++)
            {
                if (_marks[i] != null)
                    _marks[i].gameObject.SetActive(false);
            }
        }

        void Dress(int index, Backend.ClientRoadMomentType type)
        {
            var picture = MapRoadMomentCopy.Picture(type);
            _pictures[index].gameObject.SetActive(picture != null);
            _icons[index].gameObject.SetActive(picture == null);
            if (picture != null)
                _pictures[index].sprite = picture;
            else
                _icons[index].sprite = UiIcons.Get(MapRoadMomentCopy.Icon(type));
        }

        void Build(float unit)
        {
            _unit = unit;
            for (var i = 0; i < Max; i++)
            {
                if (_marks[i] != null)
                {
                    if (Application.isPlaying)
                        Destroy(_marks[i].gameObject);
                    else
                        DestroyImmediate(_marks[i].gameObject);
                }

                var mark = UiGlass.Chip(_root, "Mark" + i, unit, SizePoints * 0.5f, out var fill);
                fill.raycastTarget = false;
                fill.color = new Color(MapHudPalette.Glass.r, MapHudPalette.Glass.g, MapHudPalette.Glass.b, 1f);
                UiGlass.Outline(mark, MapHudPalette.Cyan, SizePoints * 0.5f, 1.6f, unit);
                mark.anchorMin = mark.anchorMax = mark.pivot = new Vector2(0.5f, 0.5f);
                mark.sizeDelta = Vector2.one * (SizePoints * unit);
                _marks[i] = mark;
                _pictures[i] = OverlayWidgets.Image(mark, "Picture", Color.white, false, false);
                _pictures[i].preserveAspect = true;
                Centre(_pictures[i].rectTransform, PicturePoints * unit);
                _icons[i] = UiGlass.Icon(mark, "Icon", UiIcons.RoadEvent, IconPoints, MapHudPalette.Cyan, unit);
                Centre(_icons[i].rectTransform, IconPoints * unit);
                mark.gameObject.SetActive(false);
            }

            Find(MapRoadMoments.ServerNow);
        }

        static void Centre(RectTransform rect, float size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * size;
        }
    }
}
