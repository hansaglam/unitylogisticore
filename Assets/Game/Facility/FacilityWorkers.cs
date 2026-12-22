using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// A closed walking loop in yard metres, sampled by distance. Built once; sampling does not allocate.
    /// </summary>
    public sealed class FacilityWorkerLoop
    {
        readonly Vector2[] _points;
        readonly float[] _starts;

        public FacilityWorkerLoop(Vector2[] corners)
        {
            if (corners == null || corners.Length < 2)
                throw new ArgumentException("A loop needs at least two corners.", nameof(corners));

            _points = (Vector2[])corners.Clone();
            _starts = new float[_points.Length + 1];
            for (var i = 0; i < _points.Length; i++)
                _starts[i + 1] = _starts[i] + Vector2.Distance(_points[i], _points[(i + 1) % _points.Length]);
            Length = _starts[_points.Length];
        }

        public float Length { get; }

        /// <summary>Where a walker <paramref name="distance"/> metres along the loop stands and which way it faces.</summary>
        public void Sample(float distance, out Vector2 position, out Vector2 heading)
        {
            if (!(Length > 0f))
            {
                position = _points[0];
                heading = Vector2.up;
                return;
            }

            var d = distance % Length;
            if (d < 0f)
                d += Length;

            var segment = 0;
            while (segment < _points.Length - 1 && d >= _starts[segment + 1])
                segment++;

            var a = _points[segment];
            var b = _points[(segment + 1) % _points.Length];
            var span = _starts[segment + 1] - _starts[segment];
            var t = span > 0f ? (d - _starts[segment]) / span : 0f;
            position = Vector2.Lerp(a, b, t);
            heading = span > 0f ? (b - a) / span : Vector2.up;
        }

        /// <summary>
        /// The heading a walker turns to at <paramref name="distance"/>: the mean of the headings
        /// <paramref name="turnDistance"/> metres behind and ahead, so it turns smoothly through a corner instead of snapping
        /// (on a straight stretch it is the plain heading). Does not allocate.
        /// </summary>
        public Vector2 TurningHeading(float distance, float turnDistance)
        {
            Sample(distance - turnDistance, out _, out var behind);
            Sample(distance + turnDistance, out _, out var ahead);
            var mean = behind + ahead;
            if (mean.sqrMagnitude < 1e-6f)
            {
                Sample(distance, out _, out var heading);
                return heading;
            }

            return mean.normalized;
        }
    }

    /// <summary>
    /// Walks the yard workers along their loops (<see cref="FacilityYardDecor.WorkerLoop"/>): short, fixed paths that
    /// stay off the trucks' ground. As many walk as the company has hired staff (<see cref="BindHiredCount"/>: the staff
    /// read's total, the demo roster's without a session), at most <see cref="MaxVisible"/> for mobile performance; the
    /// rest of the pool is inactive. Until a count is bound every worker of the pool shows (the generated scene in the
    /// editor). Cheap on purpose: one position and rotation per shown worker per frame and a small bob of the body; no
    /// allocation after Awake, no physics, no animator. The body (the <see cref="FacilityModelKit.Worker"/> slot's anchor)
    /// bobs, sways onto each foot and leans into the walk, whatever model the slot holds; walkers turn smoothly through
    /// corners and swing their legs and arms (parts named <see cref="LimbNames"/>), unless <see cref="DetailMotion"/> is off.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityWorkers : MonoBehaviour
    {
        public const float BobHeight = 0.05f;
        public const float StepsPerSecond = 2f;

        /// <summary>Side-to-side sway of a walking body, degrees each way (one sway per two steps).</summary>
        public const float SwayDegrees = 3f;

        /// <summary>Forward lean of a walking body, degrees.</summary>
        public const float LeanDegrees = 2.5f;

        /// <summary>The most walkers shown, however many are hired.</summary>
        public const int MaxVisible = 8;

        /// <summary>How often the bound hired count is read again, seconds.</summary>
        public const float CountPollSeconds = 0.5f;

        /// <summary>How far before and after a corner a walker turns, metres along the loop.</summary>
        public const float TurnDistance = 0.45f;

        /// <summary>How far legs and arms swing each way while walking, degrees.</summary>
        public const float LimbSwingDegrees = 22f;

        /// <summary>Names of the limbs that swing (the primitive default worker's parts; a model with parts of these names swings too).</summary>
        internal static readonly string[] LimbNames = { "LegLeft", "LegRight", "ArmLeft", "ArmRight" };

        [Tooltip("One per FacilityYardDecor worker, in order.")]
        [SerializeField] Transform[] workers = Array.Empty<Transform>();

        [Tooltip("The body each worker bobs while walking; optional.")]
        [SerializeField] Transform[] bodies = Array.Empty<Transform>();

        [SerializeField] Vector3 plotOrigin = FacilityPlotLayout.DefaultOrigin;
        [SerializeField] float speed = FacilityYardDecor.WorkerSpeed;

        [Tooltip("Smooth corner turns and limb swing; the old-device quality setting turns them off.")]
        [SerializeField] bool detailMotion = true;

        FacilityWorkerLoop[] _loops;
        float[] _bodyBase;
        // Limbs per worker (LimbNames order), their rest pose and the hip/shoulder they swing about; bound once.
        Transform[] _limbs;
        Vector3[] _limbBase;
        Quaternion[] _limbRotation;
        Vector3[] _limbPivot;
        float _elapsed;
        Func<int> _hiredCount;
        float _sincePoll;
        int _visible = -1;
        // Tesis Anları: a worker who asks for a break stands still; the walk goes on from there afterwards.
        bool[] _waiting;
        float[] _stood;

        public int WorkerCount => workers == null ? 0 : workers.Length;

        /// <summary>Smooth corner turns and limb swing (on by default; off on the old-device quality setting).</summary>
        public bool DetailMotion
        {
            get => detailMotion;
            set => detailMotion = value;
        }

        /// <summary>Workers shown now: the bound hired count clamped to the pool and <see cref="MaxVisible"/>; the whole pool while unbound.</summary>
        public int VisibleCount => _visible < 0 ? Mathf.Min(WorkerCount, FacilityYardDecor.WorkerCount) : _visible;

        /// <summary>True once <see cref="BindHiredCount"/> gave a source.</summary>
        public bool IsBound => _hiredCount != null;

        /// <summary>Walkers shown for <paramref name="hired"/> hired staff: 0..<see cref="MaxVisible"/>.</summary>
        public static int VisibleFor(int hired)
        {
            return Mathf.Clamp(hired, 0, MaxVisible);
        }

        /// <summary>
        /// Follows a hired staff count from now on (read at once, then every <see cref="CountPollSeconds"/>). The function
        /// must not allocate; it reads a cached roster. Null shows the whole pool again.
        /// </summary>
        public void BindHiredCount(Func<int> hiredCount)
        {
            _hiredCount = hiredCount;
            _sincePoll = 0f;
            if (hiredCount == null)
            {
                _visible = -1;
                ApplyVisibility();
                return;
            }

            SetVisible(VisibleFor(hiredCount()));
        }

        void Awake()
        {
            EnsureLoops();
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Advances the walk by <paramref name="deltaSeconds"/> and places every shown worker. Does not allocate.</summary>
        internal void Tick(float deltaSeconds)
        {
            if (deltaSeconds > 0f && deltaSeconds < 1f)
                _elapsed += deltaSeconds;
            PollCount(deltaSeconds);
            if (_waiting != null && deltaSeconds > 0f && deltaSeconds < 1f)
            {
                for (var i = 0; i < _waiting.Length; i++)
                {
                    if (_waiting[i])
                        _stood[i] += deltaSeconds;
                }
            }

            Place(_elapsed, true);
        }

        /// <summary>Worker <paramref name="worker"/> stands and waits (a break moment), or walks on from the same spot.</summary>
        public void SetWaiting(int worker, bool waiting)
        {
            if (worker < 0 || worker >= WorkerCount)
                return;
            if (_waiting == null)
            {
                if (!waiting)
                    return;
                _waiting = new bool[WorkerCount];
                _stood = new float[WorkerCount];
            }

            _waiting[worker] = waiting;
        }

        internal bool IsWaiting(int worker) => _waiting != null && worker >= 0 && worker < _waiting.Length && _waiting[worker];

        /// <summary>Where a shown worker stands now; false for one that is not shown.</summary>
        public bool TryGetPosition(int worker, out Vector3 position)
        {
            position = default;
            if (worker < 0 || worker >= WorkerCount || worker >= VisibleCount || workers[worker] == null)
                return false;
            position = workers[worker].position;
            return true;
        }

        void PollCount(float deltaSeconds)
        {
            if (_hiredCount == null)
                return;
            if (deltaSeconds > 0f)
                _sincePoll += deltaSeconds;
            if (_sincePoll < CountPollSeconds)
                return;
            _sincePoll = 0f;
            SetVisible(VisibleFor(_hiredCount()));
        }

        void SetVisible(int count)
        {
            if (count == _visible)
                return;
            _visible = count;
            ApplyVisibility();
        }

        /// <summary>Activates the first <see cref="VisibleCount"/> workers and deactivates the rest; only on a change.</summary>
        void ApplyVisibility()
        {
            if (workers == null)
                return;
            var shown = VisibleCount;
            for (var i = 0; i < workers.Length; i++)
            {
                var worker = workers[i];
                var show = i < shown;
                if (worker != null && worker.gameObject.activeSelf != show)
                    worker.gameObject.SetActive(show);
            }
        }

        /// <summary>
        /// Puts every shown worker where it stands after <paramref name="seconds"/> of walking; with <paramref name="bob"/>
        /// the body bobs over its resting height. The scene setup places them with no bob.
        /// </summary>
        internal void Place(float seconds, bool bob)
        {
            EnsureLoops();
            var shown = VisibleCount;
            for (var i = 0; i < workers.Length && i < shown; i++)
            {
                var worker = workers[i];
                if (worker == null || i >= FacilityYardDecor.WorkerCount)
                    continue;

                var walked = _stood != null ? seconds - _stood[i] : seconds;
                var moving = bob && !IsWaiting(i);
                Pose(i, walked, out var position, out var heading);
                if (bob && detailMotion)
                    heading = TurningHeading(i, walked);
                worker.SetPositionAndRotation(
                    new Vector3(plotOrigin.x + position.x, plotOrigin.y, plotOrigin.z - position.y),
                    Quaternion.LookRotation(new Vector3(heading.x, 0f, -heading.y), Vector3.up));

                if (bodies != null && i < bodies.Length && bodies[i] != null)
                {
                    var phase = walked + i * 0.37f;
                    var local = bodies[i].localPosition;
                    local.y = _bodyBase[i] + (moving ? Bob(phase) : 0f);
                    bodies[i].localPosition = local;
                    bodies[i].localRotation = moving ? Quaternion.Euler(LeanDegrees, 0f, Sway(phase)) : Quaternion.identity;
                    SwingLimbs(i, moving && detailMotion ? LimbSwing(phase) : 0f);
                }
            }
        }

        /// <summary>The heading worker <paramref name="worker"/> turns to after <paramref name="seconds"/>: smooth through corners (<see cref="FacilityWorkerLoop.TurningHeading"/>).</summary>
        internal Vector2 TurningHeading(int worker, float seconds)
        {
            EnsureLoops();
            var loop = _loops[FacilityYardDecor.WorkerLoopOf(worker)];
            return loop.TurningHeading(FacilityYardDecor.WorkerPhase(worker) * loop.Length + seconds * speed, TurnDistance);
        }

        /// <summary>
        /// The limb swing, degrees: one swing forward and back per two steps, in time with <see cref="Sway"/>; legs and arms
        /// on opposite sides swing together.
        /// </summary>
        internal static float LimbSwing(float seconds)
        {
            return Mathf.Sin(seconds * Mathf.PI * StepsPerSecond) * LimbSwingDegrees;
        }

        /// <summary>Swings worker <paramref name="worker"/>'s limbs <paramref name="degrees"/> about their tops (left leg and right arm one way). Does not allocate.</summary>
        void SwingLimbs(int worker, float degrees)
        {
            if (_limbs == null)
                return;
            for (var k = 0; k < LimbNames.Length; k++)
            {
                var index = worker * LimbNames.Length + k;
                var limb = _limbs[index];
                if (limb == null)
                    continue;
                // LegLeft and ArmRight swing forward together, LegRight and ArmLeft the other way.
                var sign = k == 0 || k == 3 ? 1f : -1f;
                var turn = Quaternion.Euler(sign * degrees, 0f, 0f);
                var pivot = _limbPivot[index];
                limb.localPosition = pivot + turn * (_limbBase[index] - pivot);
                limb.localRotation = turn * _limbRotation[index];
            }
        }

        /// <summary>Finds each worker's limbs by name under its body, with their rest pose and their top (hip or shoulder) as the swing pivot.</summary>
        void BindLimbs()
        {
            _limbs = new Transform[workers.Length * LimbNames.Length];
            _limbBase = new Vector3[_limbs.Length];
            _limbRotation = new Quaternion[_limbs.Length];
            _limbPivot = new Vector3[_limbs.Length];
            for (var i = 0; i < workers.Length; i++)
            {
                var body = bodies != null && i < bodies.Length ? bodies[i] : null;
                if (body == null)
                    continue;
                for (var k = 0; k < LimbNames.Length; k++)
                {
                    var limb = FindDeep(body, LimbNames[k]);
                    if (limb == null)
                        continue;
                    var index = i * LimbNames.Length + k;
                    _limbs[index] = limb;
                    _limbBase[index] = limb.localPosition;
                    _limbRotation[index] = limb.localRotation;
                    // A block's pivot is its centre: the top is half its height up.
                    _limbPivot[index] = limb.localPosition + limb.localRotation * new Vector3(0f, limb.localScale.y * 0.5f, 0f);
                }
            }
        }

        static Transform FindDeep(Transform root, string name)
        {
            for (var i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child.name == name)
                    return child;
                var found = FindDeep(child, name);
                if (found != null)
                    return found;
            }

            return null;
        }

        /// <summary>Yard position and heading of worker <paramref name="worker"/> after <paramref name="seconds"/> of walking.</summary>
        internal void Pose(int worker, float seconds, out Vector2 position, out Vector2 heading)
        {
            EnsureLoops();
            var loop = _loops[FacilityYardDecor.WorkerLoopOf(worker)];
            loop.Sample(FacilityYardDecor.WorkerPhase(worker) * loop.Length + seconds * speed, out position, out heading);
        }

        /// <summary>The walking bob: two steps a second, never below the resting height.</summary>
        internal static float Bob(float seconds)
        {
            return Mathf.Abs(Mathf.Sin(seconds * Mathf.PI * StepsPerSecond)) * BobHeight;
        }

        /// <summary>The walking sway, degrees: the body rocks onto each foot in step with <see cref="Bob"/>.</summary>
        internal static float Sway(float seconds)
        {
            return Mathf.Sin(seconds * Mathf.PI * StepsPerSecond) * SwayDegrees;
        }

        void EnsureLoops()
        {
            if (_loops != null)
                return;

            _loops = new FacilityWorkerLoop[FacilityYardDecor.LoopCount];
            for (var i = 0; i < _loops.Length; i++)
                _loops[i] = new FacilityWorkerLoop(FacilityYardDecor.WorkerLoop(i));

            if (workers == null)
                workers = Array.Empty<Transform>();
            _bodyBase = new float[workers.Length];
            for (var i = 0; i < _bodyBase.Length; i++)
                _bodyBase[i] = bodies != null && i < bodies.Length && bodies[i] != null ? bodies[i].localPosition.y : 0f;
            BindLimbs();
        }

        void OnValidate()
        {
            speed = speed > 0.1f ? speed : FacilityYardDecor.WorkerSpeed;
        }
    }
}
