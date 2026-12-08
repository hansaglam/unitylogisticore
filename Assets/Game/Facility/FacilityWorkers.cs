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
    }

    /// <summary>
    /// Walks the yard workers along their loops (<see cref="FacilityYardDecor.WorkerLoop"/>): short, fixed paths that
    /// stay off the trucks' ground. Cheap on purpose: one position and rotation per worker per frame and a small bob of
    /// the body; no allocation after Awake, no physics, no animator.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityWorkers : MonoBehaviour
    {
        public const float BobHeight = 0.05f;
        public const float StepsPerSecond = 2f;

        [Tooltip("One per FacilityYardDecor worker, in order.")]
        [SerializeField] Transform[] workers = Array.Empty<Transform>();

        [Tooltip("The body each worker bobs while walking; optional.")]
        [SerializeField] Transform[] bodies = Array.Empty<Transform>();

        [SerializeField] Vector3 plotOrigin = FacilityPlotLayout.DefaultOrigin;
        [SerializeField] float speed = FacilityYardDecor.WorkerSpeed;

        FacilityWorkerLoop[] _loops;
        float[] _bodyBase;
        float _elapsed;

        public int WorkerCount => workers == null ? 0 : workers.Length;

        void Awake()
        {
            EnsureLoops();
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Advances the walk by <paramref name="deltaSeconds"/> and places every worker. Does not allocate.</summary>
        internal void Tick(float deltaSeconds)
        {
            if (deltaSeconds > 0f && deltaSeconds < 1f)
                _elapsed += deltaSeconds;
            Place(_elapsed, true);
        }

        /// <summary>
        /// Puts every worker where it stands after <paramref name="seconds"/> of walking; with <paramref name="bob"/> the
        /// body bobs over its resting height. The scene setup places them with no bob.
        /// </summary>
        internal void Place(float seconds, bool bob)
        {
            EnsureLoops();
            for (var i = 0; i < workers.Length; i++)
            {
                var worker = workers[i];
                if (worker == null || i >= FacilityYardDecor.WorkerCount)
                    continue;

                Pose(i, seconds, out var position, out var heading);
                worker.SetPositionAndRotation(
                    new Vector3(plotOrigin.x + position.x, plotOrigin.y, plotOrigin.z - position.y),
                    Quaternion.LookRotation(new Vector3(heading.x, 0f, -heading.y), Vector3.up));

                if (bodies != null && i < bodies.Length && bodies[i] != null)
                {
                    var local = bodies[i].localPosition;
                    local.y = _bodyBase[i] + (bob ? Bob(seconds + i * 0.37f) : 0f);
                    bodies[i].localPosition = local;
                }
            }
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
        }

        void OnValidate()
        {
            speed = speed > 0.1f ? speed : FacilityYardDecor.WorkerSpeed;
        }
    }
}
