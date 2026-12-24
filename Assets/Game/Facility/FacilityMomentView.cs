using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Tesis Anları in the scene (Görev 10, design §7): at most three moments, each a thing in the yard (a pallet on its
    /// side, a truck beside the gate, a worker who stands and waits) under a round glass mark. A tap on the mark or the
    /// thing solves it; the pallet may also be lifted with a finger, half way is enough. One tap sends one solve through
    /// <see cref="IFacilityMomentsSource"/>; the reward is drawn only from the server's receipt and then flies to the top
    /// bar (<see cref="RewardFly"/>). Marks keep clear of the bars, the HUD and each other and are away while the build
    /// or staff panel is open; one whose thing is out of view waits at the edge, where a tap brings the camera to it.
    /// <para>
    /// Touches come from <see cref="FacilityGestures"/> (its tap event and its one drag owner), so the marks take none
    /// themselves and the camera still pans over them. Nothing allocates per frame; Effects quality Low moves nothing.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityMomentView : MonoBehaviour, IFacilityDragTarget
    {
        public const string ObjectName = "FacilityMoments";

        /// <summary>The scene's truck for the moment at the gate, off; written by FacilitySceneSetup.</summary>
        public const string TruckTemplateName = "MomentTruck";
        public const int MaxMarks = ClientFacilityMoments.MaxMoments;
        public const int MaxAvoid = 24;

        public const float MarkPoints = 40f;
        public const float TouchPoints = 52f;
        public const float ThingTouchPoints = 56f;

        /// <summary>A finger's way that stands the pallet all the way up; half of it solves.</summary>
        public const float LiftPoints = 90f;
        public const float SolveAt = 0.5f;

        /// <summary>Every animation ends inside a second.</summary>
        public const float LiftSeconds = 0.3f;
        public const float LeaveSeconds = 0.8f;
        public const float RewardSeconds = 0.95f;
        public const float NoteSeconds = 2.5f;
        const float GlideSeconds = 0.5f;

        const float TippedDegrees = 62f;

        /// <summary>The tipped pallet is drawn larger than the stacked ones, fallen across the view on its lower edge: at 844×390 a stack lying flat reads as a plain cube.</summary>
        internal const float PalletScale = 1.7f;
        const float PalletYaw = 45f;
        const float XpFlySeconds = 0.7f;
        const float GapPoints = 8f;
        const float BobPoints = 2.5f;
        const float RisePoints = 8f;

        enum Phase
        {
            Free = 0,
            Waiting = 1,
            Sending = 2,
            Leaving = 3
        }

        sealed class Mark
        {
            public ClientFacilityMoment Moment;
            public Phase Phase;
            public int Worker = -1;
            public Vector3 Ground;
            public Transform Thing;
            public Transform Pivot;
            public float Lift;
            public float LiftTo;
            public float Left;
            public Action<FacilityMomentResult> Answer;
            public RectTransform Rect;
            public Image Icon;
            public CanvasGroup Group;
            public bool Shown;
            public bool AtEdge;
            public Rect Screen;
            public Rect Touch;
        }

        readonly Mark[] _marks = new Mark[MaxMarks];
        readonly Rect[] _avoid = new Rect[MaxAvoid];
        readonly Rect[] _placed = new Rect[MaxMarks];
        int _avoidCount;
        IFacilityMomentsSource _source;
        int _version = -1;
        bool _pendingAssign;
        FacilityGestures _gestures;
        FacilityCameraRig _rig;
        FacilityWorkers _workers;
        GameObject _truckTemplate;
        FacilityModelKit _kit;
        Camera _camera;
        Transform _things;
        FacilityEffectsSettings _effects;

        RectTransform _root;
        RectTransform _rewardChip;
        CanvasGroup _rewardGroup;
        Text _reward;
        float _rewardLeft;
        Text _xpFly;
        float _xpLeft;
        Vector2 _xpFrom;
        Vector2 _xpBend;
        Vector2 _xpTo;
        Vector2 _rewardAt;
        RectTransform _note;
        Text _noteText;
        float _noteLeft;
        string _noteKey = "";

        Rect _frame;
        Rect _tabBar;
        float _safeBottom;
        float _width;
        float _height;
        float _canvas = 1f;
        float _point = 1f;
        float _unit;
        bool _covered;
        Rect _card;
        Mark _dragging;
        Vector2 _dragFrom;
        float _time;

        public IFacilityMomentsSource Source => _source;
        internal FacilityEffectsSettings EffectsSettings { set => _effects = value; }
        internal string RewardText => _rewardChip != null && _rewardChip.gameObject.activeSelf ? _reward.text : "";
        internal string NoteKey => _noteLeft > 0f ? _noteKey : "";
        internal int RewardsShown { get; private set; }

        /// <summary>"+5 XP" on its way to the level slot; empty when nothing flies.</summary>
        internal string FlyingXp => _xpLeft > 0f && _xpFly != null ? _xpFly.text : "";

        internal int MarksShown
        {
            get
            {
                var n = 0;
                for (var i = 0; i < MaxMarks; i++)
                    n += _marks[i] != null && _marks[i].Shown ? 1 : 0;
                return n;
            }
        }

        internal bool TryGetMark(ClientFacilityMomentType type, out Rect screen, out Rect touch, out string icon)
        {
            for (var i = 0; i < MaxMarks; i++)
            {
                var mark = _marks[i];
                if (mark == null || !mark.Shown || mark.Moment.Type != type)
                    continue;
                screen = mark.Screen;
                touch = mark.Touch;
                icon = mark.Icon.sprite != null ? mark.Icon.sprite.name : "";
                return true;
            }

            screen = default;
            touch = default;
            icon = "";
            return false;
        }

        /// <summary>How far the pallet of <paramref name="momentId"/> stands up, 0 (on its side) to 1.</summary>
        internal float LiftOf(string momentId)
        {
            for (var i = 0; i < MaxMarks; i++)
            {
                if (_marks[i] != null && _marks[i].Phase != Phase.Free && _marks[i].Moment.MomentId == momentId)
                    return _marks[i].Lift;
            }

            return 0f;
        }

        public static FacilityMomentView Attach(RectTransform root)
        {
            if (root == null)
                return null;
            var found = root.GetComponentInChildren<FacilityMomentView>(true);
            if (found != null)
                return found;
            var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(root, false);
            OverlayWidgets.Stretch((RectTransform)item.transform);
            return item.AddComponent<FacilityMomentView>();
        }

        /// <summary>What the scene gives: its camera (and rig), gestures, walking workers and model slots; any may be null.</summary>
        public void BindScene(Camera camera, FacilityGestures gestures, FacilityWorkers workers, FacilityModelKit kit, GameObject truck = null)
        {
            _truckTemplate = truck;
            Unhook();
            _camera = camera;
            _rig = camera != null ? camera.GetComponent<FacilityCameraRig>() : null;
            _gestures = gestures;
            _workers = workers;
            _kit = kit;
            if (_gestures != null)
            {
                _gestures.Tapped += OnTap;
                _gestures.DragTarget = this;
            }
        }

        /// <summary>Another source (the demo, or the session's): its moments replace the ones shown.</summary>
        public void Bind(IFacilityMomentsSource source)
        {
            if (ReferenceEquals(source, _source))
                return;
            for (var i = 0; i < MaxMarks; i++)
                Free(_marks[i]);
            _source = source;
            _version = -1;
        }

        void Unhook()
        {
            if (_gestures == null)
                return;
            _gestures.Tapped -= OnTap;
            if (ReferenceEquals(_gestures.DragTarget, this))
                _gestures.DragTarget = null;
            _gestures = null;
        }

        void OnDestroy()
        {
            if (_xpFly != null)
                Remove(_xpFly.gameObject);
            Unhook();
            for (var i = 0; i < MaxMarks; i++)
                Free(_marks[i]);
            if (_things != null)
                Remove(_things.gameObject);
        }

        // ----- Layout -----

        public void Apply(float width, float height, Rect safeArea)
        {
            var metrics = FacilityHudLayout.Evaluate(width, height, safeArea);
            _frame = metrics.Frame;
            _canvas = Mathf.Max(0.0001f, metrics.CanvasScale);
            _width = Mathf.Max(1f, width);
            _height = Mathf.Max(1f, height);
            _point = metrics.Canvas(1f) * _canvas;
            var safe = safeArea.width < 1f || safeArea.height < 1f ? new Rect(0f, 0f, _width, _height) : safeArea;
            MapPlayArea.Chrome(_width, _height, safe, UiScale.Screen(_height), out _, out _tabBar);
            _safeBottom = safe.yMin;
            var unit = metrics.Canvas(1f);
            if (_root == null || Mathf.Abs(unit - _unit) > 0.0001f)
                Build(unit);
        }

        /// <summary>
        /// The surfaces the marks keep clear of (panel buttons, the HUD's cards and labels), and whether a panel or build
        /// mode has the screen: then no mark shows and no touch is taken. Copied; does not allocate.
        /// </summary>
        /// <param name="card">An open card over the scene: a mark under it waits hidden until it closes, it does not wander off over a truck.</param>
        public void SetSurroundings(Rect[] avoid, int count, bool covered, Rect card = default)
        {
            _card = card;
            _avoidCount = avoid == null ? 0 : Mathf.Clamp(count, 0, Mathf.Min(avoid.Length, MaxAvoid));
            for (var i = 0; i < _avoidCount; i++)
                _avoid[i] = avoid[i];
            _covered = covered;
        }

        void Build(float unit)
        {
            _unit = unit;
            _root = (RectTransform)transform;
            for (var i = _root.childCount - 1; i >= 0; i--)
                Remove(_root.GetChild(i).gameObject);

            for (var i = 0; i < MaxMarks; i++)
            {
                var mark = _marks[i] ?? (_marks[i] = NewMark());
                mark.Rect = UiGlass.Chip(_root, "Moment" + i, unit, MarkPoints * 0.5f, out var fill);
                fill.raycastTarget = false;
                Corner(mark.Rect, MarkPoints);
                mark.Icon = UiGlass.Icon(mark.Rect, "Icon", UiIcons.StaffWorker, 22f, MapHudPalette.Cyan, unit);
                Centre((RectTransform)mark.Icon.transform);
                if (mark.Phase != Phase.Free)
                    mark.Icon.sprite = UiIcons.Get(IconOf(mark.Moment.Type));
                mark.Group = mark.Rect.gameObject.AddComponent<CanvasGroup>();
                mark.Group.blocksRaycasts = false;
                mark.Rect.gameObject.SetActive(false);
                mark.Shown = false;
            }

            _rewardChip = UiGlass.Chip(_root, "MomentReward", unit, UiMetrics.RadiusBadge, out var rewardFill);
            rewardFill.raycastTarget = false;
            _rewardGroup = _rewardChip.gameObject.AddComponent<CanvasGroup>();
            _rewardGroup.blocksRaycasts = false;
            _reward = UiGlass.Label(_rewardChip, "Text", UiType.Reward, unit);
            _reward.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(_reward.rectTransform);
            _rewardChip.gameObject.SetActive(false);

            _note = UiGlass.Chip(_root, "MomentNote", unit, UiMetrics.RadiusBadge, out var noteFill);
            noteFill.raycastTarget = false;
            _noteText = UiGlass.Label(_note, "Text", UiType.Secondary, unit);
            _noteText.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(_noteText.rectTransform);
            _note.gameObject.SetActive(false);
        }

        Mark NewMark()
        {
            var mark = new Mark();
            // One answer handler per mark, made once.
            mark.Answer = result => OnAnswer(mark, result);
            return mark;
        }

        void Corner(RectTransform rect, float points)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(points * _unit, points * _unit);
        }

        static void Centre(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
        }

        internal static string IconOf(ClientFacilityMomentType type)
        {
            switch (type)
            {
                case ClientFacilityMomentType.PalletTipped:
                    return UiIcons.StaffWorker;
                case ClientFacilityMomentType.TruckAtGate:
                    return UiIcons.Truck;
                default:
                    return UiIcons.StaffBreak;
            }
        }

        // ----- Frame -----

        void LateUpdate()
        {
            if (Application.isPlaying)
                Tick(Time.unscaledDeltaTime);
        }

        /// <summary>One frame: follows the source, moves what moves and places the marks. Does not allocate unless the moments changed.</summary>
        internal void Tick(float seconds)
        {
            if (_root == null)
                return;
            seconds = Mathf.Clamp(seconds, 0f, 0.1f);
            _time += seconds;
            var still = UiFeel.Read(ref _effects) == FacilityEffectsQuality.Low;
            for (var i = 0; i < MaxMarks; i++)
                Move(_marks[i], seconds, still);
            if (_source != null && (_version != _source.Version || _pendingAssign))
                Assign();
            Place(still);
            StepReward(seconds, still);
            StepXp(seconds);
            if (_noteLeft > 0f)
            {
                _noteLeft -= seconds;
                if (_noteLeft <= 0f || _covered)
                {
                    _noteLeft = 0f;
                    _note.gameObject.SetActive(false);
                }
            }
        }

        void Assign()
        {
            _version = _source.Version;
            _pendingAssign = false;
            var moments = _source.Moments;
            for (var i = 0; i < MaxMarks; i++)
            {
                var mark = _marks[i];
                if ((mark.Phase == Phase.Waiting) && IndexOf(moments, mark.Moment.MomentId) < 0)
                    Free(mark);
            }

            for (var m = 0; m < moments.Count && m < MaxMarks; m++)
            {
                if (Holds(moments[m].MomentId))
                    continue;
                Mark free = null;
                for (var i = 0; i < MaxMarks && free == null; i++)
                {
                    if (_marks[i].Phase == Phase.Free)
                        free = _marks[i];
                }

                // A thing still leaving keeps its place for less than a second.
                if (free == null)
                    _pendingAssign = true;
                else
                    Begin(free, moments[m]);
            }
        }

        static int IndexOf(System.Collections.Generic.IReadOnlyList<ClientFacilityMoment> moments, string id)
        {
            for (var i = 0; i < moments.Count; i++)
            {
                if (moments[i].MomentId == id)
                    return i;
            }

            return -1;
        }

        bool Holds(string id)
        {
            for (var i = 0; i < MaxMarks; i++)
            {
                if (_marks[i].Phase != Phase.Free && _marks[i].Moment.MomentId == id)
                    return true;
            }

            return false;
        }

        void Begin(Mark mark, ClientFacilityMoment moment)
        {
            var before = 0;
            for (var i = 0; i < MaxMarks; i++)
                before += _marks[i].Phase != Phase.Free && _marks[i].Moment.Type == moment.Type ? 1 : 0;

            mark.Moment = moment;
            mark.Phase = Phase.Waiting;
            mark.Lift = 0f;
            mark.LiftTo = 0f;
            mark.Worker = -1;
            mark.Icon.sprite = UiIcons.Get(IconOf(moment.Type));
            mark.Group.alpha = 1f;
            switch (moment.Type)
            {
                case ClientFacilityMomentType.PalletTipped:
                    mark.Ground = PalletSpot(before);
                    MakePallet(mark);
                    break;
                case ClientFacilityMomentType.TruckAtGate:
                    mark.Ground = TruckSpot(before);
                    MakeTruck(mark);
                    break;
                default:
                    mark.Ground = World(35f, 19.3f);
                    AskAWorker(mark);
                    break;
            }

            PoseLift(mark);
        }

        /// <summary>Lets the break's employee stand and wait; none yet while the staff read is on its way, then it asks again.</summary>
        void AskAWorker(Mark mark)
        {
            mark.Worker = FreeWorker(mark.Moment.AnchorIndex);
            if (mark.Worker >= 0)
                _workers.SetWaiting(mark.Worker, true);
        }

        /// <summary>The employee's walker: the anchor's own when shown, else the next shown one nobody else waits on; -1 with none.</summary>
        int FreeWorker(int index)
        {
            var shown = _workers != null ? _workers.VisibleCount : 0;
            for (var k = 0; k < shown; k++)
            {
                var worker = (index + k) % shown;
                if (!_workers.IsWaiting(worker))
                    return worker;
            }

            return -1;
        }

        void Free(Mark mark)
        {
            if (mark == null || mark.Phase == Phase.Free)
                return;
            if (mark.Worker >= 0 && _workers != null)
                _workers.SetWaiting(mark.Worker, false);
            if (mark.Thing != null)
                Remove(mark.Thing.gameObject);
            mark.Thing = null;
            mark.Pivot = null;
            mark.Worker = -1;
            mark.Phase = Phase.Free;
            mark.Shown = false;
            if (mark.Rect != null)
                mark.Rect.gameObject.SetActive(false);
            if (ReferenceEquals(_dragging, mark))
                _dragging = null;
        }

        void Move(Mark mark, float seconds, bool still)
        {
            if (mark.Phase == Phase.Free)
                return;
            // The time ran out while the screen was open: it goes away without a word (design §7.2).
            if (mark.Phase == Phase.Waiting && ClientServerClock.UtcNow >= mark.Moment.EndsAtUtc)
            {
                Free(mark);
                return;
            }

            if (mark.Phase == Phase.Waiting && mark.Worker < 0 && mark.Moment.Type == ClientFacilityMomentType.StaffBreak)
                AskAWorker(mark);

            if (!ReferenceEquals(_dragging, mark) && mark.Lift != mark.LiftTo)
            {
                mark.Lift = still ? mark.LiftTo : Mathf.MoveTowards(mark.Lift, mark.LiftTo, seconds / LiftSeconds);
                PoseLift(mark);
            }

            if (mark.Phase != Phase.Leaving)
                return;
            mark.Left -= seconds;
            if (mark.Left <= 0f || still)
            {
                Free(mark);
                return;
            }

            var t = 1f - mark.Left / LeaveSeconds;
            if (mark.Moment.Type == ClientFacilityMomentType.TruckAtGate && mark.Thing != null)
            {
                // It pulls away towards the gate and is gone.
                mark.Thing.position = mark.Ground + new Vector3(0f, 0f, -7f * t * t);
                var size = t < 0.7f ? 1f : Mathf.Max(0.01f, 1f - (t - 0.7f) / 0.3f);
                mark.Thing.localScale = new Vector3(size, size, size);
            }
            else if (mark.Thing != null)
            {
                var size = t < 0.75f ? 1f : Mathf.Max(0.01f, 1f - (t - 0.75f) / 0.25f);
                mark.Thing.localScale = new Vector3(size, size, size);
            }
        }

        // ----- Things in the yard -----

        static Vector3 World(float x, float y)
        {
            var origin = FacilityPlotLayout.DefaultOrigin;
            return new Vector3(origin.x + x, origin.y, origin.z - y);
        }

        /// <summary>
        /// Before the building beside the dock, the one place no docked or waiting truck hides from the camera: whichever ramp
        /// the anchor names (the player is told none), a pallet between two ramps lies behind the trailer left of it. The rare
        /// second one lies nearer to ramp 1, the third west of the first.
        /// </summary>
        internal static Vector3 PalletSpot(int before)
        {
            return World(before == 0 ? 38f : before == 1 ? 42.2f : 30f, 20.6f);
        }

        /// <summary>How far the tipped pallet reaches from its spot to the left of the view, metres: its half width and its height leaning over.</summary>
        internal static readonly float PalletReach = PalletScale * (FacilityYardDecor.PalletHalfSize + FacilityModelKit.PalletHeight * Mathf.Sin(TippedDegrees * Mathf.Deg2Rad));

        /// <summary>
        /// Along the fence outside the yard, cab towards the gate, where the whole truck is in the opening view at 844×390;
        /// more trucks queue behind.
        /// </summary>
        internal static Vector3 TruckSpot(int before)
        {
            return World(-1.3f, FacilityV3Layout.Gate.Y * FacilityV3Layout.CellMeters - 21f - before * 17.5f);
        }

        Transform Things()
        {
            if (_things == null)
            {
                var item = new GameObject("FacilityMomentThings") { hideFlags = HideFlags.DontSave };
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(item, gameObject.scene);
                _things = item.transform;
            }

            return _things;
        }

        void MakePallet(Mark mark)
        {
            mark.Thing = Node("Pallet", Things(), mark.Ground);
            // It falls across the camera's view, so the lean shows.
            mark.Thing.rotation = Quaternion.Euler(0f, PalletYaw, 0f);
            // It turns about its own lower edge.
            var half = FacilityYardDecor.PalletHalfSize;
            mark.Pivot = Node("Tilt", mark.Thing, new Vector3(-half * PalletScale, 0f, 0f));
            mark.Pivot.localScale = new Vector3(PalletScale, PalletScale, PalletScale);
            var model = Node("Model", mark.Pivot, new Vector3(half, 0f, 0f));
            FacilityModelSlot.Place(_kit, FacilityModelKit.Pallet, model, FacilityModelKit.PalletCenter, FacilityModelKit.PalletSize);
        }

        void MakeTruck(Mark mark)
        {
            // A truck's front is local −Z; the gate is south (world −Z).
            mark.Thing = Node("Truck", Things(), mark.Ground);
            if (_truckTemplate != null)
            {
                var truck = Instantiate(_truckTemplate, mark.Thing, false);
                truck.hideFlags = HideFlags.DontSave;
                truck.transform.localPosition = Vector3.zero;
                truck.SetActive(true);
                return;
            }

            var trailer = Node("Trailer", mark.Thing, Vector3.zero);
            FacilityModelSlot.Place(_kit, FacilityModelKit.CurtainTrailer, trailer, FacilityModelKit.TrailerCenter, FacilityModelKit.TrailerSize);
            var cab = Node("Cab", mark.Thing, FacilityModelKit.CabOffset);
            FacilityModelSlot.Place(_kit, FacilityModelKit.TruckCab, cab, FacilityModelKit.CabCenter, FacilityModelKit.CabSize);
        }

        static Transform Node(string name, Transform parent, Vector3 local)
        {
            var item = new GameObject(name) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(parent, false);
            item.transform.localPosition = local;
            return item.transform;
        }

        static void PoseLift(Mark mark)
        {
            if (mark.Pivot != null)
                mark.Pivot.localRotation = Quaternion.Euler(0f, 0f, TippedDegrees * (1f - UiFeel.EaseOutCubic(mark.Lift)));
        }

        static void Remove(GameObject item)
        {
            if (Application.isPlaying)
                Destroy(item);
            else
                DestroyImmediate(item);
        }

        // ----- Marks -----

        static float HeightOf(ClientFacilityMomentType type)
        {
            switch (type)
            {
                case ClientFacilityMomentType.PalletTipped:
                    return 2.2f;
                case ClientFacilityMomentType.TruckAtGate:
                    return 4.2f;
                default:
                    return 2.1f;
            }
        }

        void Place(bool still)
        {
            var placed = 0;
            for (var i = 0; i < MaxMarks; i++)
            {
                var mark = _marks[i];
                var show = !_covered && _camera != null && (mark.Phase == Phase.Waiting || mark.Phase == Phase.Sending);
                if (show)
                {
                    if (mark.Worker >= 0 && _workers != null && _workers.TryGetPosition(mark.Worker, out var stands))
                        mark.Ground = stands;
                    show = PlaceMark(mark, placed);
                    if (show)
                    {
                        // Under the open card it keeps its place, so the other marks keep theirs.
                        _placed[placed++] = mark.Screen;
                        show = !mark.Touch.Overlaps(_card);
                    }
                }

                if (show)
                {
                    var bob = still || mark.Phase == Phase.Sending ? 0f : Mathf.Sin(_time * 3f + i) * BobPoints * _point;
                    mark.Rect.anchoredPosition = new Vector2(mark.Screen.x / _canvas, (mark.Screen.y + bob) / _canvas);
                    mark.Group.alpha = mark.Phase == Phase.Sending ? 0.55f : 1f;
                }

                if (mark.Shown != show)
                {
                    mark.Shown = show;
                    mark.Rect.gameObject.SetActive(show);
                }
            }
        }

        /// <summary>Whether a mark at <paramref name="rect"/> would cover a tipped pallet other than its own.</summary>
        bool CoversAPallet(Mark self, Rect rect)
        {
            for (var i = 0; i < MaxMarks; i++)
            {
                var mark = _marks[i];
                if (mark == self || mark.Phase == Phase.Free || mark.Moment.Type != ClientFacilityMomentType.PalletTipped)
                    continue;
                if (rect.Overlaps(PalletArea(mark)))
                    return true;
            }

            return false;
        }

        Rect PalletArea(Mark mark)
        {
            var low = FacilityHud.Project(_camera, mark.Ground, _width, _height);
            var high = FacilityHud.Project(_camera, mark.Ground + Vector3.up * HeightOf(mark.Moment.Type), _width, _height);
            var pixels = _height / (2f * _camera.orthographicSize);
            return Rect.MinMaxRect(low.x - PalletReach * pixels, low.y, low.x + PalletScale * FacilityYardDecor.PalletHalfSize * pixels, high.y);
        }

        /// <summary>
        /// Above its thing; when something is in the way beside it, then below it. The pallet's stands on the ground to its
        /// left: above it are the ramp labels, to its right the docked trucks. An employee's goes under their feet next, never
        /// onto them. No mark covers another one's pallet. A thing off the screen leaves its mark at the frame's edge. False
        /// when no free place is left.
        /// </summary>
        bool PlaceMark(Mark mark, int placed)
        {
            var size = MarkPoints * _point;
            var gap = GapPoints * _point;
            var top = FacilityHud.Project(_camera, mark.Ground + Vector3.up * HeightOf(mark.Moment.Type), _width, _height);
            var thing = FacilityHud.Project(_camera, mark.Ground + Vector3.up * (HeightOf(mark.Moment.Type) * 0.5f), _width, _height);
            var ground = FacilityHud.Project(_camera, mark.Ground, _width, _height).y;
            var margin = (TouchPoints - MarkPoints) * 0.5f * _point + BobPoints * _point;
            // The truck waits low in the corner beside the tab bar: its mark sits on the truck itself, not above it where the
            // parked ones are, so it may come down to the screen's edge there.
            var onThing = mark.Moment.Type == ClientFacilityMomentType.TruckAtGate;
            var floor = onThing ? _safeBottom : _frame.yMin;
            var area = Rect.MinMaxRect(_frame.xMin + margin, floor + margin, _frame.xMax - margin - size, _frame.yMax - margin - size);
            var beside = mark.Moment.Type == ClientFacilityMomentType.PalletTipped;
            var at = onThing ? new Vector2(thing.x - size * 0.5f, thing.y - size * 0.5f)
                : beside ? new Vector2(thing.x - PalletReach * _height / (2f * _camera.orthographicSize) - gap - size, ground)
                : new Vector2(top.x - size * 0.5f, top.y + gap);
            mark.AtEdge = thing.x < 0f || thing.x > _width || thing.y < 0f || thing.y > _height;
            var clamped = new Vector2(Mathf.Clamp(at.x, area.xMin, area.xMax), Mathf.Clamp(at.y, area.yMin, area.yMax));
            var step = size + gap;
            var underfoot = mark.Moment.Type == ClientFacilityMomentType.StaffBreak;
            for (var k = 0; k < 13; k++)
            {
                // Its own place, then rings around it: up, down (an employee's down first, from under the feet), left and
                // last right, where the docked trucks stand, one mark's width further each time.
                var ring = (k + 3) / 4;
                var side = (k + 3) % 4;
                if (underfoot && side < 2)
                    side = 1 - side;
                var shift = k == 0 ? Vector2.zero
                    : side == 0 ? new Vector2(0f, step * ring)
                    : side == 1 ? new Vector2(0f, underfoot ? ground - gap - size - clamped.y - step * (ring - 1) : -step * ring)
                    : side == 2 ? new Vector2(-step * ring, 0f)
                    : new Vector2(step * ring, 0f);
                var p = clamped + shift;
                if (p.x < area.xMin - 0.01f || p.x > area.xMax + 0.01f || p.y < area.yMin - 0.01f || p.y > area.yMax + 0.01f)
                    continue;
                var rect = new Rect(p.x, p.y, size, size);
                if (!Clear(rect, margin, placed) || CoversAPallet(mark, rect))
                    continue;
                mark.Screen = rect;
                var touch = TouchPoints * _point;
                mark.Touch = new Rect(rect.center.x - touch * 0.5f, rect.center.y - touch * 0.5f, touch, touch);
                return true;
            }

            return false;
        }

        bool Clear(Rect rect, float margin, int placed)
        {
            var wide = Rect.MinMaxRect(rect.xMin - margin, rect.yMin - margin, rect.xMax + margin, rect.yMax + margin);
            if (wide.Overlaps(_tabBar))
                return false;
            for (var i = 0; i < _avoidCount; i++)
            {
                if (_avoid[i].width > 0f && wide.Overlaps(_avoid[i]))
                    return false;
            }

            for (var i = 0; i < placed; i++)
            {
                if (wide.Overlaps(_placed[i]))
                    return false;
            }

            return true;
        }

        // ----- Touch -----

        Mark HitMark(Vector2 screen, bool palletOnly)
        {
            if (_covered)
                return null;
            for (var i = 0; i < MaxMarks; i++)
            {
                var mark = _marks[i];
                if (mark == null || !mark.Shown || mark.Phase != Phase.Waiting)
                    continue;
                if (palletOnly && (mark.Moment.Type != ClientFacilityMomentType.PalletTipped || mark.AtEdge))
                    continue;
                if (mark.Touch.Contains(screen))
                    return mark;
                if (mark.AtEdge)
                    continue;
                var thing = FacilityHud.Project(_camera, mark.Ground + Vector3.up * (HeightOf(mark.Moment.Type) * 0.5f), _width, _height);
                var reach = ThingTouchPoints * 0.5f * _point;
                if (Mathf.Abs(thing.x - screen.x) <= reach && Mathf.Abs(thing.y - screen.y) <= reach && !_tabBar.Contains(screen))
                    return mark;
            }

            return null;
        }

        /// <summary>A tap on the scene that met no moment's mark: the facility's info card may answer it.</summary>
        internal event System.Action<Vector2> TapMissed;

        internal void OnTap(Vector2 screen)
        {
            var mark = HitMark(screen, false);
            if (mark == null)
            {
                TapMissed?.Invoke(screen);
                return;
            }

            if (mark.AtEdge)
            {
                if (_rig != null)
                    _rig.GlideTo(mark.Ground, _rig.OrthographicSize, UiFeel.Read(ref _effects) == FacilityEffectsQuality.Low ? 0f : GlideSeconds);
                return;
            }

            Solve(mark);
        }

        public bool BeginDrag(Vector2 screen)
        {
            _dragging = HitMark(screen, true);
            _dragFrom = screen;
            return _dragging != null;
        }

        /// <summary>Any direction lifts: the pallet stands up with the finger's way and solves at half.</summary>
        public void Drag(Vector2 screen)
        {
            var mark = _dragging;
            if (mark == null || mark.Phase != Phase.Waiting)
                return;
            mark.Lift = Mathf.Clamp01(Vector2.Distance(screen, _dragFrom) / (LiftPoints * _point));
            PoseLift(mark);
            if (mark.Lift < SolveAt)
                return;
            _dragging = null;
            Solve(mark);
        }

        public void EndDrag(Vector2 screen)
        {
            // Let go before half: it falls back (LiftTo is still 0) and nothing is sent.
            _dragging = null;
        }

        void Solve(Mark mark)
        {
            if (_source == null || _source.Busy || mark.Phase != Phase.Waiting)
                return;
            mark.Phase = Phase.Sending;
            mark.LiftTo = 1f;
            if (!_source.Resolve(mark.Moment.MomentId, mark.Answer) && mark.Phase == Phase.Sending)
                Again(mark);
        }

        static void Again(Mark mark)
        {
            mark.Phase = Phase.Waiting;
            mark.LiftTo = 0f;
        }

        void OnAnswer(Mark mark, FacilityMomentResult result)
        {
            // The screen closed, or the source was replaced, before the answer.
            if (this == null || mark.Phase != Phase.Sending)
                return;
            switch (result.Outcome)
            {
                case FacilityMomentOutcome.Resolved:
                    mark.Phase = Phase.Leaving;
                    mark.Left = LeaveSeconds;
                    if (mark.Worker >= 0 && _workers != null)
                        _workers.SetWaiting(mark.Worker, false);
                    UiSoundPlayer.Play(this, UiSoundCue.Select);
                    ShowReward(mark, result.Reward);
                    break;
                case FacilityMomentOutcome.Gone:
                    Free(mark);
                    break;
                default:
                    Again(mark);
                    UiSoundPlayer.Play(this, UiSoundCue.Error);
                    ShowNote(result.Outcome == FacilityMomentOutcome.Hold ? OpsContent.ErrorLiveHold : OpsContent.FacilityMomentUnconfirmed);
                    break;
            }
        }

        // ----- Reward and note -----

        void ShowReward(Mark mark, ClientClaimReward reward)
        {
            var culture = LocaleService.CurrentCulture;
            var money = reward.HasMoney && MapJobsMoney.TryFormatWhole(reward.RewardMinor, reward.Currency, reward.Scale, culture, out var amount)
                ? "+" + amount
                : "";
            var xp = reward.RewardXp > 0
                ? FacilityHud.Format(FacilityHud.Lookup(OpsContent.Table, OpsContent.DailyRewardXp), reward.RewardXp.ToString("N0", culture), "")
                : "";
            _reward.text = MapDispatchCopy.Join(money, xp);
            RewardsShown++;
            _rewardLeft = RewardSeconds;
            // On its own glass beside the mark: the coins leave from the mark and the thing stays in sight.
            _rewardChip.sizeDelta = new Vector2(_reward.preferredWidth + 20f * _unit, 28f * _unit);
            var half = _rewardChip.sizeDelta.x * _canvas * 0.5f;
            _rewardAt = new Vector2(
                Mathf.Clamp(mark.Screen.xMax + 8f * _point + half, _frame.xMin + half, _frame.xMax - half),
                Mathf.Max(mark.Screen.yMin - 6f * _point, _frame.yMin + 14f * _point));
            _rewardChip.anchorMin = _rewardChip.anchorMax = Vector2.zero;
            _rewardChip.pivot = new Vector2(0.5f, 0.5f);
            _rewardChip.gameObject.SetActive(true);
            StepReward(0f, UiFeel.Read(ref _effects) == FacilityEffectsQuality.Low);
            var fly = RewardFly.For(this);
            if (fly != null)
                fly.Launch(mark.Rect, money.Length > 0, false);
            FlyXp(fly, mark, xp);
        }

        /// <summary>
        /// The XP flies as its own words: the set has no XP icon, and the cup is the Company Score's, which a moment does
        /// not give. Nothing flies on Effects Low or without the level slot on the screen.
        /// </summary>
        void FlyXp(RewardFly layer, Mark mark, string xp)
        {
            var slot = layer != null ? RewardFly.FindSlot(layer.transform.parent, MapTopHud.LevelRootName) : null;
            if (xp.Length == 0 || slot == null || !slot.gameObject.activeInHierarchy || UiFeel.Read(ref _effects) == FacilityEffectsQuality.Low)
                return;
            if (_xpFly == null)
            {
                _xpFly = UiGlass.Label(layer.transform, "MomentXp", UiType.Reward, _unit);
                _xpFly.color = MapHudPalette.Cyan;
                _xpFly.alignment = TextAnchor.MiddleCenter;
                _xpFly.raycastTarget = false;
                _xpFly.rectTransform.anchorMin = _xpFly.rectTransform.anchorMax = _xpFly.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }

            _xpFly.text = xp;
            _xpFrom = layer.LandingPoint(mark.Rect);
            _xpTo = layer.LandingPoint(slot);
            _xpBend = UiFeel.FlyControl(_xpFrom, _xpTo, 0, 1);
            _xpLeft = XpFlySeconds;
            _xpFly.gameObject.SetActive(true);
            StepXp(0f);
        }

        void StepXp(float seconds)
        {
            if (_xpLeft <= 0f || _xpFly == null)
                return;
            _xpLeft -= seconds;
            if (_xpLeft <= 0f)
            {
                _xpFly.gameObject.SetActive(false);
                return;
            }

            var t = 1f - _xpLeft / XpFlySeconds;
            _xpFly.rectTransform.anchoredPosition = UiFeel.Bezier(_xpFrom, _xpBend, _xpTo, UiFeel.EaseInOutCubic(t));
        }

        void StepReward(float seconds, bool still)
        {
            if (_rewardLeft <= 0f)
                return;
            _rewardLeft -= seconds;
            if (_rewardLeft <= 0f)
            {
                _rewardChip.gameObject.SetActive(false);
                return;
            }

            var t = 1f - _rewardLeft / RewardSeconds;
            var rise = still ? 0f : UiFeel.EaseOutCubic(t) * RisePoints * _point;
            _rewardChip.anchoredPosition = new Vector2(_rewardAt.x / _canvas, (_rewardAt.y + rise) / _canvas);
            _rewardGroup.alpha = still || t < 0.75f ? 1f : 1f - (t - 0.75f) / 0.25f;
        }

        void ShowNote(string key)
        {
            var text = FacilityHud.Lookup(OpsContent.Table, key);
            _noteKey = key;
            _noteLeft = NoteSeconds;
            _noteText.text = text;
            var width = Mathf.Min(_noteText.preferredWidth + 24f * _unit, _frame.width / _canvas - 24f * _unit);
            _note.anchorMin = _note.anchorMax = Vector2.zero;
            _note.pivot = new Vector2(0.5f, 0f);
            _note.sizeDelta = new Vector2(width, 30f * _unit);
            _note.anchoredPosition = new Vector2(_frame.center.x / _canvas, (_frame.yMin + 10f * _point) / _canvas);
            _note.gameObject.SetActive(text.Length > 0);
        }
    }
}
