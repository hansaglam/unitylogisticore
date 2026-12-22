using LogistiCore.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The short first-run guide (v2.0): five steps that point at the bottom tabs in play order — World map,
    /// accept a contract, Facility (ramps and cold room), Fleet, Company and daily rewards. Each step dims the
    /// screen except its tab and shows a card with Skip and Next; the last step's Next reads "Let's go".
    /// It shows once: the first time the world map opens (<see cref="AppMoments"/>), and again whenever the
    /// player opens it from Settings ("Game guide"). Whether it was seen is a local display preference in
    /// PlayerPrefs, not game state; nothing is sent to the backend.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AppTutorial : MonoBehaviour
    {
        public const string ObjectName = "TutorialOverlay";

        /// <summary>The PlayerPrefs key that records the guide was finished or skipped on this device.</summary>
        public const string SeenKey = "logisticore.tutorial.v2_0.seen";

        public readonly struct Step
        {
            public readonly AppTab Tab;
            public readonly string Icon;
            public readonly string TitleKey;
            public readonly string BodyKey;

            public Step(AppTab tab, string icon, string titleKey, string bodyKey)
            {
                Tab = tab;
                Icon = icon;
                TitleKey = titleKey;
                BodyKey = bodyKey;
            }
        }

        public static readonly Step[] Steps =
        {
            new Step(AppTab.WorldMap, UiIcons.Map, OpsContent.TutorialMapTitle, OpsContent.TutorialMapBody),
            new Step(AppTab.Contracts, UiIcons.Contracts, OpsContent.TutorialContractsTitle, OpsContent.TutorialContractsBody),
            new Step(AppTab.Facility, UiIcons.Warehouse, OpsContent.TutorialFacilityTitle, OpsContent.TutorialFacilityBody),
            new Step(AppTab.Fleet, UiIcons.Truck, OpsContent.TutorialFleetTitle, OpsContent.TutorialFleetBody),
            new Step(AppTab.Company, UiIcons.Daily, OpsContent.TutorialCompanyTitle, OpsContent.TutorialCompanyBody)
        };

        static readonly Color CardFace = new Color(0.035f, 0.075f, 0.11f, 0.98f);
        static readonly Color SkipFace = new Color(0.07f, 0.13f, 0.18f, 1f);

        /// <summary>
        /// False turns off the automatic first-run open (play-mode test runs set it so a guide never covers
        /// the screens they drive). Opening from Settings is not affected.
        /// </summary>
        internal static bool AutoOpenEnabled { get; set; } = true;

        int _index;
        bool _open;
        bool _replay;
        bool _built;
        bool _copyPending;
        string _culture = string.Empty;
        Vector2Int _screen;
        Rect _safe;
        bool _placed;
        AppTutorialLayout.Metrics _metrics;

        Image _blocker;
        readonly Image[] _dims = new Image[4];
        readonly Image[] _frame = new Image[4];
        RectTransform _card;
        AppTabBar _tabBar;
        Image _icon;
        Text _step;
        Text _title;
        Text _body;
        Button _skip;
        Text _skipLabel;
        Button _next;
        Text _nextLabel;

        public bool IsOpen => _open;

        static AppTutorial _shown;

        /// <summary>
        /// A guide is open on any screen. The first run asks this, not one screen's own reference, so the welcome
        /// never opens over an open guide (device bug, 22 Dec).
        /// </summary>
        public static bool AnyOpen => _shown != null && _shown._open && _shown.gameObject.activeInHierarchy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetShown()
        {
            _shown = null;
        }

        void OnDestroy()
        {
            if (_shown == this)
                _shown = null;
        }
        public int StepIndex => _index;
        public int StepCount => Steps.Length;
        public AppTab Highlighted => _open ? Steps[_index].Tab : AppTab.None;
        public Button SkipButton => _skip;
        public Button NextButton => _next;
        public string StepText => Shown(_step);
        public string TitleText => Shown(_title);
        public string BodyText => Shown(_body);
        public string NextText => Shown(_nextLabel);
        public string SkipText => Shown(_skipLabel);
        public AppTutorialLayout.Metrics Metrics => _metrics;
        internal RectTransform CardRect => _card;

        /// <summary>True while a line still waits for its string table (tests poll <see cref="RefreshCopy"/>).</summary>
        internal bool CopyPending => _copyPending;

        /// <summary>Writes the copy again (Edit Mode tests; in play LateUpdate does it).</summary>
        internal void RefreshCopy()
        {
            PresentCopy();
        }

        public static bool HasSeen()
        {
            return PlayerPrefs.GetInt(SeenKey, 0) == 1;
        }

        public static void MarkSeen()
        {
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Forgets that the guide was seen, so the next world map opens it again.</summary>
        public static void ResetSeen()
        {
            PlayerPrefs.DeleteKey(SeenKey);
            PlayerPrefs.Save();
        }

        /// <summary>The guide under <paramref name="root"/> (a full-screen rect), created once, hidden until opened.</summary>
        public static AppTutorial Attach(RectTransform root)
        {
            if (root == null)
                return null;

            var existing = root.Find(ObjectName);
            if (existing != null && existing.TryGetComponent<AppTutorial>(out var found))
                return found;

            var item = new GameObject(ObjectName, typeof(RectTransform));
            ShellWidgets.Mark(item);
            item.SetActive(false);
            item.transform.SetParent(root, false);
            OverlayWidgets.Stretch((RectTransform)item.transform);
            return item.AddComponent<AppTutorial>();
        }

        /// <summary>Opens the guide on the screen of <paramref name="anchor"/> (any transform under its root canvas).</summary>
        public static AppTutorial OpenOn(Transform anchor)
        {
            if (anchor == null)
                return null;

            var canvas = anchor.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform as RectTransform : anchor.root as RectTransform;
            var tutorial = Attach(root);
            if (tutorial != null)
                tutorial.Open();
            return tutorial;
        }

        /// <summary>Opens at the first step.</summary>
        public void Open()
        {
            Build();
            _replay = HasSeen();
            _open = true;
            _shown = this;
            _index = 0;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (!_placed)
                Apply(Screen.width, Screen.height, Screen.safeArea);
            else
                Apply(_screen.x, _screen.y, _safe);
            PresentCopy();
            AppAnalytics.Events.TutorialStep(_index, Steps.Length, Steps[_index].Tab, _replay);
        }

        /// <summary>Next step; after the last one the guide closes and is marked seen.</summary>
        public void Next()
        {
            if (!_open)
                return;

            if (_index >= Steps.Length - 1)
            {
                AppAnalytics.Events.TutorialComplete(Steps.Length, _replay);
                Finish();
                return;
            }

            _index++;
            Apply(_screen.x, _screen.y, _safe);
            PresentCopy();
            AppAnalytics.Events.TutorialStep(_index, Steps.Length, Steps[_index].Tab, _replay);
        }

        /// <summary>Closes the guide and marks it seen.</summary>
        public void Skip()
        {
            if (!_open)
                return;

            AppAnalytics.Events.TutorialSkip(_index, Steps.Length, _replay);
            Finish();
        }

        void Finish()
        {
            MarkSeen();
            _open = false;
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        /// <summary>The tab bar this guide points at: the one on the same root.</summary>
        AppTabBar TabBar()
        {
            if (_tabBar == null && transform.parent != null)
            {
                var bar = transform.parent.Find(AppTabBar.ObjectName);
                _tabBar = bar != null ? bar.GetComponent<AppTabBar>() : null;
            }

            return _tabBar;
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            Build();
            _screen = new Vector2Int(Mathf.RoundToInt(screenWidth), Mathf.RoundToInt(screenHeight));
            _safe = safeArea;
            _placed = true;
            var m = TabBar() != null && _tabBar.TryMetrics(screenWidth, screenHeight, out var tabs)
                ? AppTutorialLayout.Evaluate(screenWidth, screenHeight, safeArea, Steps[_index].Tab, tabs)
                : AppTutorialLayout.Evaluate(screenWidth, screenHeight, safeArea, Steps[_index].Tab);
            _metrics = m;
            var scale = m.CanvasScale;
            for (var i = 0; i < _dims.Length; i++)
                OverlayWidgets.Place(_dims[i].rectTransform, m.Dim(i), scale);

            var hole = m.Hole;
            var line = AppTutorialLayout.FramePoints * m.Point;
            OverlayWidgets.Place(_frame[0].rectTransform, new Rect(hole.xMin, hole.yMin, hole.width, line), scale);
            OverlayWidgets.Place(_frame[1].rectTransform, new Rect(hole.xMin, hole.yMax - line, hole.width, line), scale);
            OverlayWidgets.Place(_frame[2].rectTransform, new Rect(hole.xMin, hole.yMin, line, hole.height), scale);
            OverlayWidgets.Place(_frame[3].rectTransform, new Rect(hole.xMax - line, hole.yMin, line, hole.height), scale);

            var card = m.Card;
            OverlayWidgets.Place(_card, card, scale);
            OverlayWidgets.PlaceIn(_icon.rectTransform, card, m.Icon, scale);
            OverlayWidgets.PlaceIn(_step.rectTransform, card, m.Step, scale);
            OverlayWidgets.PlaceIn(_title.rectTransform, card, m.Title, scale);
            OverlayWidgets.PlaceIn(_body.rectTransform, card, m.Body, scale);
            OverlayWidgets.PlaceIn((RectTransform)_skip.transform, card, m.Skip, scale);
            OverlayWidgets.PlaceIn((RectTransform)_next.transform, card, m.Next, scale);
            _step.fontSize = m.CanvasFont(AppTutorialLayout.StepTextPoints);
            _title.fontSize = m.CanvasFont(AppTutorialLayout.TitleTextPoints);
            _body.fontSize = m.CanvasFont(AppTutorialLayout.BodyTextPoints);
            _skipLabel.fontSize = m.CanvasFont(AppTutorialLayout.ButtonTextPoints, false);
            _nextLabel.fontSize = _skipLabel.fontSize;
        }

        void LateUpdate()
        {
            if (!_open)
                return;

            if (Application.isPlaying)
            {
                var safe = Screen.safeArea;
                if (Screen.width != _screen.x || Screen.height != _screen.y || safe != _safe)
                    Apply(Screen.width, Screen.height, safe);
            }

            var culture = LocaleService.CurrentCulture;
            var name = culture != null ? culture.Name : string.Empty;
            if (_copyPending || name != _culture)
                PresentCopy();
        }

        void PresentCopy()
        {
            if (!_built || !_open)
                return;

            var culture = LocaleService.CurrentCulture;
            _culture = culture != null ? culture.Name : string.Empty;
            var pending = false;
            var step = Steps[_index];
            _icon.sprite = UiIcons.Get(step.Icon);
            _step.text = OverlayWidgets.Format(
                Copy(OpsContent.TutorialStep, ref pending),
                (_index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                Steps.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
            _title.text = Copy(step.TitleKey, ref pending);
            _body.text = Body(step.BodyKey, Copy(step.BodyKey, ref pending));
            _skipLabel.text = Copy(OpsContent.TutorialSkip, ref pending);
            _nextLabel.text = Copy(_index >= Steps.Length - 1 ? OpsContent.TutorialDone : OpsContent.TutorialNext, ref pending);
            // The last step has nothing left to skip.
            _skip.gameObject.SetActive(_index < Steps.Length - 1);
            _copyPending = pending;
        }

        /// <summary>
        /// The facility step names the starting and the largest ramp count: the game's own numbers, not digits in the
        /// copy (8 Dec rule: 2 ramps at start, at most 5).
        /// </summary>
        internal static string Body(string key, string text)
        {
            return Body(key, text, HeadquartersName());
        }

        /// <summary>
        /// Ş11: the map step names the player's headquarters from the backend's city state (Ankara, v2.0's start
        /// city, until the read arrives; the guide opens after the headquarters screen).
        /// </summary>
        internal static string Body(string key, string text, string headquarters)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            if (key == OpsContent.TutorialMapBody)
                return OverlayWidgets.Format(text, headquarters ?? string.Empty);
            if (key != OpsContent.TutorialFacilityBody)
                return text;
            return OverlayWidgets.Format(
                text,
                LogistiCore.Facility.FacilityTruckYard.DefaultRamps.ToString(System.Globalization.CultureInfo.InvariantCulture),
                LogistiCore.Facility.FacilityTruckYard.MaxRamps.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        static string HeadquartersName()
        {
            var id = LogistiCore.Map.MapCityStore.HeadquartersOrFallback;
            return LogistiCore.Map.MapCities.TryGet(id, out var city) ? LogistiCore.Map.MapCities.Name(city, LocaleService.CurrentCode) : string.Empty;
        }

        static string Copy(string key, ref bool pending)
        {
            var text = FacilityHud.Lookup(OpsContent.Table, key);
            if (text.Length == 0)
                pending = true;
            return text;
        }

        void Build()
        {
            if (_built)
                return;

            _built = true;
            var font = ShellWidgets.Builtin();
            var root = (RectTransform)transform;
            OverlayWidgets.Stretch(root);
            // A clear full-screen blocker: the highlighted tab is shown, not pressed, while the guide is open.
            _blocker = gameObject.AddComponent<Image>();
            _blocker.color = OverlayWidgets.Clear;
            _blocker.raycastTarget = true;
            for (var i = 0; i < _dims.Length; i++)
                _dims[i] = OverlayWidgets.Image(root, "TutorialDim" + i, OverlayWidgets.Dim, false, false);
            for (var i = 0; i < _frame.Length; i++)
                _frame[i] = OverlayWidgets.Image(root, "TutorialFrame" + i, ShellPalette.Accent, false, false);

            var face = OverlayWidgets.Image(root, "TutorialCard", CardFace, true, true);
            _card = face.rectTransform;
            LogistiCore.Map.MapPanelCover.Mark(_card);
            var outline = face.gameObject.AddComponent<Outline>();
            outline.effectColor = ShellPalette.BorderStrong;
            outline.effectDistance = new Vector2(2f, -2f);
            _icon = OverlayWidgets.Icon(_card, "TutorialIcon", UiIcons.Map, ShellPalette.Accent);
            _step = OverlayWidgets.Label(_card, "TutorialStep", font, FontStyle.Normal, ShellPalette.TextMuted, TextAnchor.MiddleRight);
            _title = OverlayWidgets.Label(_card, "TutorialTitle", font, FontStyle.Bold, ShellPalette.Text, TextAnchor.MiddleLeft);
            _body = OverlayWidgets.Label(_card, "TutorialBody", font, FontStyle.Normal, ShellPalette.TextSecondary, TextAnchor.UpperLeft);
            _skip = OverlayWidgets.Button(_card, "TutorialSkip", font, SkipFace, ShellPalette.TextSecondary, out _skipLabel);
            _skip.onClick.AddListener(Skip);
            _next = OverlayWidgets.Button(_card, "TutorialNext", font, ShellPalette.Accent, ShellPalette.Background, out _nextLabel);
            _next.onClick.AddListener(Next);
        }

        static string Shown(Text text)
        {
            return text != null && text.gameObject.activeInHierarchy ? text.text : string.Empty;
        }
    }
}
