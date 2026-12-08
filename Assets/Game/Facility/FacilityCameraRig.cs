using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Fixed isometric orthographic camera over the facility ground (world XZ).
    /// Pitch and yaw never change; pan moves the ground focus point and pinch or wheel changes the
    /// orthographic size. Both stay inside the serialized bounds. Requests landscape while enabled.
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

        Camera _camera;
        Vector2 _focus;
        float _size;
        bool _initialized;

        public float Pitch => pitch;
        public float Yaw => yaw;
        public Vector2 Focus => _focus;
        public float OrthographicSize => _size;
        public Vector2 BoundsMin => boundsMin;
        public Vector2 BoundsMax => boundsMax;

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
                ResetView();
        }

        /// <summary>Returns to the authored start focus and size.</summary>
        public void ResetView()
        {
            _focus = startFocus;
            _size = startOrthographicSize;
            _initialized = true;
            ApplyView();
        }

        public void PanScreenDelta(Vector2 screenDelta)
        {
            if (!EnsureCamera())
                return;

            var moved = _focus - GroundOffset(screenDelta, _size, Screen.height, pitch, yaw);
            _focus = ClampFocus(moved, boundsMin, boundsMax);
            ApplyView();
        }

        /// <summary>Zooms by <paramref name="zoomInFactor"/> (above 1 zooms in) keeping the ground under the screen point still.</summary>
        public void ZoomAtScreen(Vector2 screen, float zoomInFactor)
        {
            if (!EnsureCamera())
                return;

            var offset = new Vector2(screen.x - Screen.width * 0.5f, screen.y - Screen.height * 0.5f);
            ZoomAbout(
                _focus,
                _size,
                offset,
                zoomInFactor,
                Screen.height,
                pitch,
                yaw,
                minOrthographicSize,
                maxOrthographicSize,
                boundsMin,
                boundsMax,
                out _focus,
                out _size);
            ApplyView();
        }

        public void FocusOn(Vector3 world)
        {
            if (!EnsureCamera())
                return;

            _focus = ClampFocus(new Vector2(world.x, world.z), boundsMin, boundsMax);
            ApplyView();
        }

        bool EnsureCamera()
        {
            if (_camera == null)
                _camera = GetComponent<Camera>();
            if (_camera == null)
                return false;

            if (!_initialized)
            {
                _focus = startFocus;
                _size = startOrthographicSize;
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
