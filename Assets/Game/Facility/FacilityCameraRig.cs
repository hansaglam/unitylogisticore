using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Fixed isometric orthographic camera over the facility ground (world XZ).
    /// Pitch and yaw never change; pan moves the ground focus point and pinch or wheel changes the
    /// orthographic size. Both stay inside the serialized bounds. Requests landscape while enabled.
    /// <para>
    /// Feel (12 December): wheel and pinch set a target size the camera eases to (<see cref="wheelSmoothing"/>,
    /// <see cref="pinchSmoothing"/>), always about the zoom point, so the ground under the cursor or fingers stays put.
    /// Letting go of a pinch or a pan keeps its speed and lets it die away (<see cref="inertiaDamping"/>). Opening the
    /// facility glides in from a slightly wider view onto the start framing (<see cref="introSeconds"/>). Bounds hold at
    /// every step. <see cref="Step"/> moves it all (from Update, unscaled time); it does not allocate.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class FacilityCameraRig : MonoBehaviour
    {
        public const float DefaultPitch = 30f;
        public const float DefaultYaw = 45f;
        public const float DefaultDistance = 80f;
        public const float WheelZoomStep = 1.12f;

        /// <summary>Keeps the ground math finite if pitch is set close to horizontal.</summary>
        const float MinSinPitch = 0.1f;

        public const float DefaultWheelSmoothing = 0.12f;
        public const float DefaultPinchSmoothing = 0.05f;
        public const float DefaultInertiaDamping = 0.28f;
        public const float DefaultIntroSeconds = 0.9f;
        /// <summary>How far short of its length (seconds) a glide's summed frame time may be and still count as arrived.</summary>
        const float GlideEndTolerance = 1e-4f;
        public const float DefaultIntroZoomOut = 1.3f;

        /// <summary>Seconds of the glide onto a new opening view while the player has not moved the camera (a ramp more).</summary>
        public const float OpeningChangeSeconds = 0.6f;

        /// <summary>A new opening view this early in the opening glide starts the glide again instead of bending it.</summary>
        const float OpeningRestartSeconds = 0.15f;

        /// <summary>Fastest zoom inertia, in e-folds of size per second, and fastest pan inertia, in screen heights per second.</summary>
        public const float MaxZoomVelocity = 3f;
        public const float MaxPanScreensPerSecond = 3f;

        /// <summary>A pan or pinch not moved for this long before the finger lifts leaves no inertia.</summary>
        public const float ReleaseWindow = 0.08f;

        [SerializeField] float pitch = DefaultPitch;
        [SerializeField] float yaw = DefaultYaw;
        [SerializeField] float distance = DefaultDistance;
        [SerializeField] float groundHeight;
        [SerializeField] Vector2 boundsMin = new Vector2(-24f, -16f);
        [SerializeField] Vector2 boundsMax = new Vector2(24f, 16f);
        [SerializeField] float minOrthographicSize = 8f;
        [SerializeField] float maxOrthographicSize = 26f;
        [SerializeField] Vector2 startFocus;
        [SerializeField] float startOrthographicSize = 18f;

        [Header("Feel")]
        [Tooltip("Seconds for a wheel zoom step to settle (time constant).")]
        [SerializeField] float wheelSmoothing = DefaultWheelSmoothing;
        [Tooltip("Seconds the zoom trails the fingers in a pinch (time constant).")]
        [SerializeField] float pinchSmoothing = DefaultPinchSmoothing;
        [Tooltip("Seconds for pan and zoom inertia to die away after letting go (time constant). 0 turns inertia off.")]
        [SerializeField] float inertiaDamping = DefaultInertiaDamping;
        [Tooltip("Seconds of the glide onto the start framing when the facility opens. 0 opens on it directly.")]
        [SerializeField] float introSeconds = DefaultIntroSeconds;
        [Tooltip("How much wider the opening glide starts than the start framing.")]
        [SerializeField] float introZoomOut = DefaultIntroZoomOut;

        Camera _camera;
        Vector2 _focus;
        float _size;
        bool _initialized;

        float _clock;
        float _targetSize;
        float _smoothing = DefaultWheelSmoothing;
        Vector2 _zoomAnchor;
        bool _zoomHeld;
        float _zoomVelocity;
        float _lastPinchTime = -1f;
        bool _panHeld;
        Vector2 _panVelocity;
        float _lastPanTime = -1f;
        bool _gliding;
        float _glideElapsed;
        float _glideSeconds;
        Vector2 _glideFromFocus;
        Vector2 _glideToFocus;
        float _glideFromSize;
        float _glideToSize;

        // The opening view in use: the authored one until SetOpening gives the one worked out for this screen.
        bool _openingSet;
        Vector2 _openingFocus;
        float _openingSize;
        bool _openingGlide;
        bool _moved;

        public float Pitch => pitch;
        public float Yaw => yaw;
        public Vector2 Focus => _focus;
        public float OrthographicSize => _size;
        public Vector2 BoundsMin => boundsMin;
        public Vector2 BoundsMax => boundsMax;

        /// <summary>The size the zoom is easing to.</summary>
        public float TargetOrthographicSize => _targetSize;

        /// <summary>Where the facility opens and <see cref="ResetView"/> returns to.</summary>
        public Vector2 OpeningFocus => _openingSet ? _openingFocus : startFocus;
        public float OpeningSize => _openingSet ? _openingSize : startOrthographicSize;

        /// <summary>True once the player (or a panel) moved the camera away from the opening view.</summary>
        public bool HasMoved => _moved;

        /// <summary>True while the opening glide (or another <see cref="GlideTo"/>) runs.</summary>
        public bool IsGliding => _gliding;

        /// <summary>Pan inertia now, ground units per second.</summary>
        public Vector2 PanVelocity => _panVelocity;

        /// <summary>Zoom inertia now, e-folds of size per second (positive zooms out).</summary>
        public float ZoomVelocity => _zoomVelocity;

        void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            ScreenLayouts.Apply(ScreenLayoutMode.Landscape);
            if (!_initialized)
                OpenView();
        }

        void Update()
        {
            Step(Time.unscaledDeltaTime);
        }

        /// <summary>Returns to the opening focus and size at once (no glide, no inertia).</summary>
        public void ResetView()
        {
            _focus = OpeningFocus;
            _size = OpeningSize;
            _targetSize = _size;
            _initialized = true;
            _moved = false;
            StopMotion();
            ApplyView();
        }

        /// <summary>
        /// Sets where the facility opens on this screen (<c>FacilityOpeningView</c>: the gate, the ramps and their labels
        /// clear of the panels). The camera goes there only while the player has not moved it: during the opening glide the
        /// glide ends there, later (another ramp, another screen size) it eases over. Setting the same view does nothing.
        /// </summary>
        public void SetOpening(Vector2 focus, float size)
        {
            if (!EnsureCamera())
                return;

            focus = ClampFocus(focus, boundsMin, boundsMax);
            size = ClampSize(size, minOrthographicSize, maxOrthographicSize);
            if (_openingSet && focus == _openingFocus && size == _openingSize)
                return;

            _openingSet = true;
            _openingFocus = focus;
            _openingSize = size;
            if (_moved)
                return;

            if (_openingGlide && _gliding && _glideElapsed <= OpeningRestartSeconds)
            {
                OpenView();
                return;
            }

            var seconds = _openingGlide && _gliding ? Mathf.Max(OpeningChangeSeconds, _glideSeconds - _glideElapsed) : OpeningChangeSeconds;
            Glide(focus, size, introSeconds > 0f ? seconds : 0f);
            _openingGlide = true;
        }

        /// <summary>
        /// Opens the facility: starts <see cref="introZoomOut"/> wider on the opening focus and glides onto the opening view
        /// over <see cref="introSeconds"/> (straight onto it when that is 0).
        /// </summary>
        public void OpenView()
        {
            ResetView();
            if (introSeconds > 0f && introZoomOut > 1f)
            {
                _size = ClampSize(OpeningSize * introZoomOut, minOrthographicSize, maxOrthographicSize);
                _targetSize = _size;
                ApplyView();
                Glide(OpeningFocus, OpeningSize, introSeconds);
                _openingGlide = true;
            }
        }

        /// <summary>Eases the view onto <paramref name="world"/> at <paramref name="size"/> over <paramref name="seconds"/> (ease in and out).</summary>
        public void GlideTo(Vector3 world, float size, float seconds)
        {
            if (!EnsureCamera())
                return;

            _moved = true;
            Glide(new Vector2(world.x, world.z), size, seconds);
        }

        void Glide(Vector2 focus, float size, float seconds)
        {
            StopMotion();
            var to = ClampFocus(focus, boundsMin, boundsMax);
            var toSize = ClampSize(size, minOrthographicSize, maxOrthographicSize);
            if (!(seconds > 0f))
            {
                _focus = to;
                _size = toSize;
                _targetSize = toSize;
                ApplyView();
                return;
            }

            _gliding = true;
            _glideElapsed = 0f;
            _glideSeconds = seconds;
            _glideFromFocus = _focus;
            _glideToFocus = to;
            _glideFromSize = _size;
            _glideToSize = toSize;
        }

        /// <summary>Moves the view by a finger or mouse drag at once; the speed is kept for the inertia on <see cref="ReleasePan"/>.</summary>
        public void PanScreenDelta(Vector2 screenDelta)
        {
            if (!EnsureCamera())
                return;

            _gliding = false;
            _moved = true;
            var ground = GroundOffset(screenDelta, _size, Screen.height, pitch, yaw);
            var moved = _focus - ground;
            _focus = ClampFocus(moved, boundsMin, boundsMax);
            RecordPan(-ground);
            ApplyView();
        }

        /// <summary>The finger or mouse that panned let go: the view keeps the drag's speed and slows to a stop.</summary>
        public void ReleasePan()
        {
            _panHeld = false;
            if (inertiaDamping <= 0f || _lastPanTime < 0f || _clock - _lastPanTime > ReleaseWindow)
                _panVelocity = Vector2.zero;
        }

        /// <summary>A finger touched down: inertia stops where it is.</summary>
        public void HoldStill()
        {
            _panVelocity = Vector2.zero;
            _zoomVelocity = 0f;
            // A touch that stops the opening glide keeps the view where the player stopped it.
            _moved |= _gliding;
            _gliding = false;
            _targetSize = _size;
        }

        /// <summary>Zooms by <paramref name="zoomInFactor"/> (above 1 zooms in) about the screen point, eased (the mouse wheel).</summary>
        public void ZoomAtScreen(Vector2 screen, float zoomInFactor)
        {
            if (!EnsureCamera())
                return;

            _gliding = false;
            _moved = true;
            _zoomVelocity = 0f;
            _smoothing = wheelSmoothing;
            SetZoomTarget(screen, zoomInFactor);
        }

        /// <summary>One step of a pinch: zooms by <paramref name="zoomInFactor"/> about the fingers' midpoint, lightly eased; the speed is kept for <see cref="ReleasePinch"/>.</summary>
        public void PinchAtScreen(Vector2 screen, float zoomInFactor)
        {
            if (!EnsureCamera())
                return;

            _gliding = false;
            _moved = true;
            _smoothing = pinchSmoothing;
            SetZoomTarget(screen, zoomInFactor);
            var factor = zoomInFactor > 0.0001f ? zoomInFactor : 0.0001f;
            var dt = _lastPinchTime >= 0f ? Mathf.Max(_clock - _lastPinchTime, 1f / 120f) : 1f / 60f;
            var sample = -Mathf.Log(factor) / dt;
            _zoomVelocity = _zoomHeld ? Mathf.Lerp(_zoomVelocity, sample, 0.5f) : sample;
            _zoomVelocity = Mathf.Clamp(_zoomVelocity, -MaxZoomVelocity, MaxZoomVelocity);
            _zoomHeld = true;
            _lastPinchTime = _clock;
        }

        /// <summary>The pinch ended: the zoom keeps its speed and slows to a stop.</summary>
        public void ReleasePinch()
        {
            _zoomHeld = false;
            if (inertiaDamping <= 0f || _lastPinchTime < 0f || _clock - _lastPinchTime > ReleaseWindow)
                _zoomVelocity = 0f;
        }

        public void FocusOn(Vector3 world)
        {
            if (!EnsureCamera())
                return;

            _moved = true;
            StopMotion();
            _focus = ClampFocus(new Vector2(world.x, world.z), boundsMin, boundsMax);
            ApplyView();
        }

        /// <summary>
        /// Advances the glide, the zoom easing and the inertia by <paramref name="deltaSeconds"/> and applies the view when
        /// it moved. Called from Update with unscaled time; tests call it directly. Does not allocate.
        /// </summary>
        internal void Step(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f) || !_initialized)
                return;

            _clock += deltaSeconds;
            var moved = false;
            if (_gliding)
            {
                _glideElapsed += deltaSeconds;
                // Frame steps summed in float fall a hair short of the length (54 × 1/60 s is 0.8999998 s, not 0.9 s),
                // which kept the glide going one frame too long; within the tolerance it has arrived.
                var arrived = _glideElapsed >= _glideSeconds - GlideEndTolerance;
                var k = arrived ? 1f : GlideEase(_glideElapsed / _glideSeconds);
                _focus = Vector2.Lerp(_glideFromFocus, _glideToFocus, k);
                _size = Mathf.Exp(Mathf.Lerp(Mathf.Log(_glideFromSize), Mathf.Log(_glideToSize), k));
                _targetSize = _size;
                if (arrived)
                    _gliding = false;
                ApplyView();
                return;
            }

            if (!_zoomHeld && _zoomVelocity != 0f)
            {
                var target = _targetSize * Mathf.Exp(_zoomVelocity * deltaSeconds);
                var clamped = ClampSize(target, minOrthographicSize, maxOrthographicSize);
                _zoomVelocity = clamped != target ? 0f : DecayVelocity(_zoomVelocity, deltaSeconds, inertiaDamping);
                if (Mathf.Abs(_zoomVelocity) < 0.01f)
                    _zoomVelocity = 0f;
                _targetSize = clamped;
                _smoothing = pinchSmoothing;
            }

            if (Mathf.Abs(_size - _targetSize) > 1e-4f)
            {
                var next = EaseToward(_size, _targetSize, deltaSeconds, _smoothing);
                if (Mathf.Abs(next - _targetSize) <= 1e-4f)
                    next = _targetSize;
                ZoomAbout(_focus, _size, _zoomAnchor, _size / next, ScreenHeight, pitch, yaw, minOrthographicSize, maxOrthographicSize, boundsMin, boundsMax, out _focus, out _size);
                moved = true;
            }

            if (!_panHeld && _panVelocity != Vector2.zero)
            {
                var before = _focus;
                var wanted = _focus + _panVelocity * deltaSeconds;
                _focus = ClampFocus(wanted, boundsMin, boundsMax);
                // An axis that hit the bounds stops; the other keeps gliding.
                if (Mathf.Abs(_focus.x - wanted.x) > 1e-5f)
                    _panVelocity.x = 0f;
                if (Mathf.Abs(_focus.y - wanted.y) > 1e-5f)
                    _panVelocity.y = 0f;
                _panVelocity = DecayVelocity(_panVelocity, deltaSeconds, inertiaDamping);
                if (_panVelocity.sqrMagnitude < 0.0004f)
                    _panVelocity = Vector2.zero;
                moved |= before != _focus;
            }

            if (moved)
                ApplyView();
        }

        void SetZoomTarget(Vector2 screen, float zoomInFactor)
        {
            var factor = zoomInFactor > 0.0001f ? zoomInFactor : 0.0001f;
            _zoomAnchor = new Vector2(screen.x - Screen.width * 0.5f, screen.y - Screen.height * 0.5f);
            _targetSize = ClampSize(_targetSize / factor, minOrthographicSize, maxOrthographicSize);
            if (!(_smoothing > 0f))
            {
                ZoomAbout(_focus, _size, _zoomAnchor, _size / _targetSize, ScreenHeight, pitch, yaw, minOrthographicSize, maxOrthographicSize, boundsMin, boundsMax, out _focus, out _size);
                ApplyView();
            }
        }

        void RecordPan(Vector2 groundMove)
        {
            var dt = _lastPanTime >= 0f ? Mathf.Max(_clock - _lastPanTime, 1f / 120f) : 1f / 60f;
            var sample = groundMove / dt;
            var max = MaxPanScreensPerSecond * _size * 2f / Mathf.Max(MinSinPitch, Mathf.Sin(pitch * Mathf.Deg2Rad));
            if (sample.sqrMagnitude > max * max)
                sample = sample.normalized * max;
            _panVelocity = _panHeld && _clock - _lastPanTime <= ReleaseWindow ? Vector2.Lerp(_panVelocity, sample, 0.5f) : sample;
            _panHeld = true;
            _lastPanTime = _clock;
        }

        void StopMotion()
        {
            _gliding = false;
            _openingGlide = false;
            _panHeld = false;
            _zoomHeld = false;
            _panVelocity = Vector2.zero;
            _zoomVelocity = 0f;
            _targetSize = _size;
        }

        static float ScreenHeight => Screen.height;

        /// <summary>Exponential easing of <paramref name="current"/> towards <paramref name="target"/> with time constant <paramref name="timeConstant"/> (0 snaps).</summary>
        internal static float EaseToward(float current, float target, float deltaSeconds, float timeConstant)
        {
            if (!(timeConstant > 0f) || !(deltaSeconds > 0f))
                return timeConstant > 0f ? current : target;
            return current + (target - current) * (1f - Mathf.Exp(-deltaSeconds / timeConstant));
        }

        /// <summary>A velocity after <paramref name="deltaSeconds"/> of exponential damping with time constant <paramref name="timeConstant"/> (0 stops it).</summary>
        internal static float DecayVelocity(float velocity, float deltaSeconds, float timeConstant)
        {
            return timeConstant > 0f ? velocity * Mathf.Exp(-deltaSeconds / timeConstant) : 0f;
        }

        internal static Vector2 DecayVelocity(Vector2 velocity, float deltaSeconds, float timeConstant)
        {
            return timeConstant > 0f ? velocity * Mathf.Exp(-deltaSeconds / timeConstant) : Vector2.zero;
        }

        /// <summary>The glide's ease in and out (smootherstep) for progress <paramref name="t"/>, clamped to 0..1.</summary>
        internal static float GlideEase(float t)
        {
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        /// <summary>Sets the feel at once (tests and the quality setting): smoothing, inertia and the opening glide, seconds.</summary>
        internal void ConfigureFeel(float wheel, float pinch, float inertia, float intro)
        {
            wheelSmoothing = Mathf.Max(0f, wheel);
            pinchSmoothing = Mathf.Max(0f, pinch);
            inertiaDamping = Mathf.Max(0f, inertia);
            introSeconds = Mathf.Max(0f, intro);
        }

        bool EnsureCamera()
        {
            if (_camera == null)
                _camera = GetComponent<Camera>();
            if (_camera == null)
                return false;

            if (!_initialized)
            {
                _focus = OpeningFocus;
                _size = OpeningSize;
                _targetSize = _size;
                _initialized = true;
            }

            return true;
        }

        void ApplyView()
        {
            if (_camera == null)
                _camera = GetComponent<Camera>();
            if (_camera == null)
                return;

            _size = ClampSize(_size, minOrthographicSize, maxOrthographicSize);
            _focus = ClampFocus(_focus, boundsMin, boundsMax);
            _camera.orthographic = true;
            _camera.orthographicSize = _size;
            transform.SetPositionAndRotation(
                CameraPosition(_focus, groundHeight, distance, pitch, yaw),
                Quaternion.Euler(pitch, yaw, 0f));
        }

        /// <summary>
        /// Ground (XZ) displacement for a screen offset in pixels on an orthographic camera at
        /// <c>Quaternion.Euler(pitch, yaw, 0)</c>. Screen right follows the camera right on the ground;
        /// screen up follows the flattened forward, stretched by 1 / sin(pitch).
        /// </summary>
        internal static Vector2 GroundOffset(Vector2 screenOffset, float orthographicSize, float screenHeight, float pitchDegrees, float yawDegrees)
        {
            var height = screenHeight < 1f ? 1f : screenHeight;
            var unitsPerPixel = orthographicSize * 2f / height;
            var sinPitch = Mathf.Sin(pitchDegrees * Mathf.Deg2Rad);
            if (sinPitch < MinSinPitch)
                sinPitch = MinSinPitch;

            var yawRadians = yawDegrees * Mathf.Deg2Rad;
            var sin = Mathf.Sin(yawRadians);
            var cos = Mathf.Cos(yawRadians);
            var right = screenOffset.x * unitsPerPixel;
            var forward = screenOffset.y * unitsPerPixel / sinPitch;
            return new Vector2(cos * right + sin * forward, -sin * right + cos * forward);
        }

        internal static Vector2 ClampFocus(Vector2 focus, Vector2 min, Vector2 max)
        {
            return new Vector2(ClampAxis(focus.x, min.x, max.x), ClampAxis(focus.y, min.y, max.y));
        }

        internal static float ClampSize(float size, float min, float max)
        {
            if (min <= 0f)
                min = 0.01f;
            if (max < min)
                max = min;

            return Mathf.Clamp(size, min, max);
        }

        internal static void ZoomAbout(
            Vector2 focus,
            float size,
            Vector2 screenOffset,
            float zoomInFactor,
            float screenHeight,
            float pitchDegrees,
            float yawDegrees,
            float minSize,
            float maxSize,
            Vector2 boundsMin,
            Vector2 boundsMax,
            out Vector2 newFocus,
            out float newSize)
        {
            var factor = zoomInFactor > 0.0001f ? zoomInFactor : 0.0001f;
            newSize = ClampSize(size / factor, minSize, maxSize);
            var anchor = GroundOffset(screenOffset, size, screenHeight, pitchDegrees, yawDegrees);
            var keep = size > 0f ? 1f - newSize / size : 0f;
            newFocus = ClampFocus(focus + anchor * keep, boundsMin, boundsMax);
        }

        internal static Vector3 CameraPosition(Vector2 focus, float groundHeight, float distance, float pitchDegrees, float yawDegrees)
        {
            var target = new Vector3(focus.x, groundHeight, focus.y);
            return target - Quaternion.Euler(pitchDegrees, yawDegrees, 0f) * Vector3.forward * distance;
        }

        static float ClampAxis(float value, float min, float max)
        {
            if (max < min)
                return (min + max) * 0.5f;

            return value < min ? min : (value > max ? max : value);
        }
    }
}
