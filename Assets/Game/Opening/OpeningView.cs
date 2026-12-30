using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Opening
{
    /// <summary>
    /// The first thing on the screen: the opening film (<see cref="OpeningPicture"/>), over everything, while the map loads
    /// behind it. The map takes the main thread only once the picture stands still (<see cref="OpeningMotion.Calm"/>), so
    /// the film never stutters. A touch goes straight to the name. When the game is ready (<see cref="OpeningGate"/>) the
    /// film fades into it; until then the name stays, with "Loading…" under it. There is no separate loading screen.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OpeningView : MonoBehaviour
    {
        public const string SceneName = "Opening";
        public const string ScenePath = "Assets/Game/Scenes/Opening.unity";

        const float FadeSeconds = 0.45f;
        const float WaitGrace = 0.25f;
        const float LongestStep = 0.05f;
        const int GameFrames = 4;

        [SerializeField] OpeningArt art;
        [SerializeField] Shader show;

        OpeningPicture _picture;
        Material _showMaterial;
        RawImage _screen;
        Text _words;
        AsyncOperation _map;
        ThreadPriority _priority;
        Vector2Int _size;
        float _time;
        float _waited;
        float _open;
        float _waitAlpha;
        float _fade;
        int _frames;
        bool _skipped;
        bool _leaving;

        /// <summary>Whether the film is still over the game.</summary>
        public static bool Showing { get; private set; }

        /// <summary>The film's own clock, for the tests and the shots.</summary>
        internal float Clock => _time;
        internal bool GameUp => _map == null || _map.isDone;
        internal bool Waiting => _waitAlpha > 0f;
        internal bool Ready => art.Complete && show != null;
        internal OpeningArt Art => art;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            Showing = false;
        }

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Showing = true;
            BuildScreen();
        }

        void Start()
        {
            _priority = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = ThreadPriority.Low;
            _map = SceneManager.LoadSceneAsync(AppNavigation.MapSceneName, LoadSceneMode.Single);
            if (_map != null)
                _map.allowSceneActivation = false;
        }

        void OnDestroy()
        {
            Showing = false;
            _picture?.Dispose();
            _picture = null;
            if (_showMaterial != null)
                Destroy(_showMaterial);
        }

        void BuildScreen()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            // Whatever is behind the film takes no touch.
            gameObject.AddComponent<GraphicRaycaster>();

            _screen = Child<RawImage>("Film", transform);
            _screen.rectTransform.anchorMin = Vector2.zero;
            _screen.rectTransform.anchorMax = Vector2.one;
            _screen.rectTransform.offsetMin = Vector2.zero;
            _screen.rectTransform.offsetMax = Vector2.zero;
            _showMaterial = new Material(show) { hideFlags = HideFlags.HideAndDontSave };
            _screen.material = _showMaterial;

            _words = Child<Text>("Waiting", transform);
            _words.font = UiFonts.SemiBold;
            _words.alignment = TextAnchor.MiddleLeft;
            _words.horizontalOverflow = HorizontalWrapMode.Overflow;
            _words.verticalOverflow = VerticalWrapMode.Overflow;
            _words.raycastTarget = false;
            _words.color = Color.clear;
        }

        static T Child<T>(string name, Transform parent) where T : Component
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return child.AddComponent<T>();
        }

        /// <summary>The film is painted in the screen's own shape, at most this many lines high.</summary>
        internal static Vector2Int PictureSize(int width, int height, int memoryMegabytes)
        {
            var lines = Mathf.Min(height, memoryMegabytes > 0 && memoryMegabytes < 4000 ? 810 : 1080);
            return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(width * (lines / (float)Mathf.Max(1, height)))), Mathf.Max(1, lines));
        }

        void Fit()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            if (size == _size && _picture != null)
                return;
            _size = size;
            _picture?.Dispose();
            var picture = PictureSize(size.x, size.y, SystemInfo.systemMemorySize);
            _picture = new OpeningPicture(art, picture.x, picture.y);
            _screen.texture = _picture.Canvas;
        }

        static bool Touched()
        {
            var pointer = Pointer.current;
            return pointer != null && pointer.press.wasPressedThisFrame;
        }

        /// <summary>A touch: straight to the light the name comes out of.</summary>
        internal void Skip()
        {
            _skipped = true;
            _time = Mathf.Max(_time, OpeningMotion.Burst - 0.02f);
        }

        void LateUpdate()
        {
            if (!SplashScreen.isFinished)
                return;
            if (Touched())
                Skip();
            Step(Mathf.Min(LongestStep, Time.unscaledDeltaTime));
            Fit();
            var words = WriteWaiting();
            _picture.Render(_time, _waitAlpha, words);
        }

        void Step(float seconds)
        {
            _time += seconds;
            if (_leaving)
            {
                _fade += seconds / FadeSeconds;
                if (_fade >= 1f)
                {
                    Leave();
                    return;
                }

                _screen.color = new Color(1f, 1f, 1f, 1f - OpeningMotion.Ease(_fade));
                return;
            }

            if (_time < OpeningMotion.Calm)
                return;
            if (_map != null && !_map.allowSceneActivation)
            {
                Application.backgroundLoadingPriority = _priority;
                _map.allowSceneActivation = true;
            }

            if (GameUp)
            {
                _frames++;
                _waited += seconds;
                _open = OpeningGate.Open() ? _open + seconds : 0f;
            }

            var ready = _frames >= GameFrames && (_open >= OpeningGate.Settle || _waited >= OpeningGate.LongestWait);
            if (ready && (_skipped || _time >= OpeningMotion.End))
                _leaving = true;
            else if (_time > OpeningMotion.End + WaitGrace)
                _waitAlpha = Mathf.Min(1f, _waitAlpha + seconds / 0.4f);
        }

        /// <summary>The words beside the ring; returns how far left of the middle the ring stands, in the film's pixels.</summary>
        float WriteWaiting()
        {
            if (_waitAlpha <= 0f)
                return 0f;
            var scale = _size.y / (float)_picture.Canvas.height;
            var unit = OpeningMotion.Unit(_size.x, _size.y);
            if (_words.text.Length == 0)
                _words.text = FacilityHud.Lookup(OpsContent.Table, OpsContent.HudLoading);
            _words.fontSize = Mathf.RoundToInt(14f * unit);
            var ring = 9f * unit;
            var gap = _words.text.Length == 0 ? 0f : 9f * unit;
            var width = _words.text.Length == 0 ? 0f : _words.preferredWidth;
            var left = (width + 2f * ring + gap) / 2f;
            var rect = _words.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f - OpeningPicture.WaitHeight);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, 24f * unit);
            rect.anchoredPosition = new Vector2(-left + 2f * ring + gap, 0f);
            var ink = MapHudPalette.Ink;
            _words.color = new Color(ink.r, ink.g, ink.b, _waitAlpha * _screen.color.a);
            return (left - ring) / scale;
        }

        void Leave()
        {
            Showing = false;
            enabled = false;
            gameObject.SetActive(false);
            Destroy(gameObject);
            // The film is never shown again in this session: its pictures leave the memory with it.
            Resources.UnloadAsset(art.road);
            Resources.UnloadAsset(art.truck);
            Resources.UnloadAsset(art.world);
            Resources.UnloadAsset(art.letters);
        }
    }
}
