using System;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Shared five-tab bottom bar: World Map, Facility, Contracts, Fleet, Company.
    /// It is built at play from code under a full-screen canvas rect and is not written into a scene.
    /// Taps go through <see cref="AppNavigation.ShowTab"/>. The bar checks the screen and safe area
    /// while enabled and does no work when they and the highlighted tab are unchanged.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AppTabBar : MonoBehaviour
    {
        public const string ObjectName = "AppTabBar";

        public static readonly string[] TabNames =
        {
            "TabWorldMap",
            "TabFacility",
            "TabContracts",
            "TabFleet",
            "TabCompany"
        };

        static readonly int[] TabIcons =
        {
            MapRailIcons.Map,
            MapRailIcons.Warehouse,
            MapRailIcons.Clipboard,
            MapRailIcons.Truck,
            MapRailIcons.Company
        };

        static readonly Color Surface = new Color(0.016f, 0.036f, 0.062f, 1f);
        static readonly Color Selected = new Color(0.055f, 0.102f, 0.138f, 1f);

        readonly Button[] _buttons = new Button[AppNavigation.TabCount];
        readonly Image[] _icons = new Image[AppNavigation.TabCount];
        readonly Image[] _marks = new Image[AppNavigation.TabCount];
        readonly Text[] _labels = new Text[AppNavigation.TabCount];
        readonly LocalizedString[] _sources = new LocalizedString[AppNavigation.TabCount];
        readonly UnityEngine.Localization.LocalizedString.ChangeHandler[] _handlers =
            new UnityEngine.Localization.LocalizedString.ChangeHandler[AppNavigation.TabCount];
        readonly UnityAction[] _clicks = new UnityAction[AppNavigation.TabCount];

        RectTransform _rect;
        Image _background;
        RectTransform _rule;
        bool _built;
        bool _subscribed;
        bool _applied;
        int _width = -1;
        int _height = -1;
        Rect _safe;
        AppTab _active = AppTab.None;
        AppTab _painted = AppTab.None;
        bool _paintedOnce;
        Func<AppTab> _activeSource;
        AppTabBarLayout.Metrics _metrics;

        public AppTab Active => _activeSource != null ? _activeSource() : _active;
        public AppTabBarLayout.Metrics Metrics => _metrics;

        public int TabCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _buttons.Length; i++)
                {
                    if (_buttons[i] != null)
                        count++;
                }

                return count;
            }
        }

        public Button TabButton(AppTab tab)
        {
            var index = (int)tab;
            return index >= 0 && index < _buttons.Length ? _buttons[index] : null;
        }

        public string Label(AppTab tab)
        {
            var index = (int)tab;
            return index >= 0 && index < _labels.Length && _labels[index] != null ? _labels[index].text : string.Empty;
        }

        /// <summary>
        /// Returns the bar under <paramref name="parent"/>, creating it once. The parent must cover the whole screen.
        /// </summary>
        public static AppTabBar Attach(RectTransform parent)
        {
            if (parent == null)
                return null;

            for (var i = 0; i < parent.childCount; i++)
            {
                var existing = parent.GetChild(i).GetComponent<AppTabBar>();
                if (existing != null)
                    return existing;
            }

            var item = new GameObject(ObjectName, typeof(RectTransform));
            item.hideFlags = HideFlags.DontSave;
            item.SetActive(false);
            item.transform.SetParent(parent, false);
            var bar = item.AddComponent<AppTabBar>();
            item.SetActive(true);
            bar.BuildIfNeeded();
            item.transform.SetAsLastSibling();
            return bar;
        }

        public void SetActive(AppTab tab)
        {
            _active = tab;
            Paint();
        }

        /// <summary>
        /// The map passes its open panel here so the highlight follows panel changes.
        /// </summary>
        internal void SetActiveSource(Func<AppTab> source)
        {
            _activeSource = source;
            Paint();
        }

        /// <summary>
        /// A tab tap: exactly one tab sound, then the switch. A tab that stays in this scene (the map's World Map,
        /// Contracts and Fleet, or the tab of the screen already open) plays it here, before the panels it opens or
        /// closes, whose sounds the tab sound then holds back. A tab that loads another scene plays it as that
        /// screen starts (<see cref="AppMoments"/>), because this screen's sounds stop with it.
        /// </summary>
        public void Select(AppTab tab)
        {
            if (Application.isPlaying && TabSoundHere(tab, SceneManager.GetActiveScene().name))
                UiSoundPlayer.Play(this, TabCue(tab));
            AppNavigation.ShowTab(tab);
        }

        /// <summary>The sound of every tab: the one fixed tab-switch clip, whichever tab it is.</summary>
        internal static UiSoundCue TabCue(AppTab tab)
        {
            return UiSoundCue.TabSwitch;
        }

        /// <summary>True when <paramref name="tab"/> stays on <paramref name="activeScene"/>, so its sound plays on this screen.</summary>
        internal static bool TabSoundHere(AppTab tab, string activeScene)
        {
            return !string.IsNullOrEmpty(activeScene) && AppNavigation.TabDestination(tab).SceneName == activeScene;
        }

        void Awake()
        {
            BuildIfNeeded();
        }

        void OnEnable()
        {
            BuildIfNeeded();
            if (!Application.isPlaying)
                return;

            Subscribe();
            ApplyCurrentScreen();
        }

        void OnDisable()
        {
            Unsubscribe();
        }

        void OnDestroy()
        {
            Unsubscribe();
            for (var i = 0; i < _buttons.Length; i++)
            {
                if (_buttons[i] != null && _clicks[i] != null)
                    _buttons[i].onClick.RemoveListener(_clicks[i]);
                if (_sources[i] != null)
                {
                    ((IDisposable)_sources[i]).Dispose();
                    _sources[i] = null;
                }
            }
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            ApplyCurrentScreen();
            if (!_paintedOnce || Active != _painted)
                Paint();
        }

        void ApplyCurrentScreen()
        {
            var width = Screen.width;
            var height = Screen.height;
            var safe = Screen.safeArea;
            if (_applied && width == _width && height == _height && safe == _safe)
                return;

            Apply(width, height, safe);
        }

        public void BuildIfNeeded()
        {
            if (_built)
                return;

            _built = true;
            var font = ShellWidgets.Builtin();
            _rect = (RectTransform)transform;
            _rect.anchorMin = Vector2.zero;
            _rect.anchorMax = Vector2.zero;
            _rect.pivot = Vector2.zero;
            _background = gameObject.GetComponent<Image>();
            if (_background == null)
                _background = gameObject.AddComponent<Image>();
            _background.color = Surface;
            // The bar owns its strip of the screen; map drags and taps must not pass through it.
            _background.raycastTarget = true;

            var rule = new GameObject("TabRule", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rule.hideFlags = HideFlags.DontSave;
            rule.transform.SetParent(transform, false);
            _rule = (RectTransform)rule.transform;
            _rule.anchorMin = new Vector2(0f, 1f);
            _rule.anchorMax = new Vector2(1f, 1f);
            _rule.pivot = new Vector2(0.5f, 1f);
            _rule.sizeDelta = new Vector2(0f, 2f);
            _rule.anchoredPosition = Vector2.zero;
            var ruleImage = rule.GetComponent<Image>();
            ruleImage.color = new Color(0.47f, 0.76f, 0.84f, 0.38f);
            ruleImage.raycastTarget = false;

            for (var i = 0; i < _buttons.Length; i++)
            {
                BuildTab(i, font);
                var tab = AppNavigation.Tabs[i];
                _clicks[i] = () => Select(tab);
                _buttons[i].onClick.AddListener(_clicks[i]);
                // The press feel stays; the tab sound comes from Select, never a click on top of it.
                UiPressFeel.Silence(_buttons[i]);
                _sources[i] = new LocalizedString(ShellContent.Table, ShellContent.TabKeys[i]);
                var slot = i;
                _handlers[i] = value => SetLabel(slot, value);
            }

            Paint();
            // The first-run guide and the level-up popup ride on the tab bar every screen has.
            AppMoments.Attach(this);
        }

        void BuildTab(int index, Font font)
        {
            var item = new GameObject(
                TabNames[index],
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(transform, false);
            var rect = (RectTransform)item.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            var face = item.GetComponent<Image>();
            face.color = new Color(1f, 1f, 1f, 0f);
            face.raycastTarget = true;
            var button = item.GetComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = MapHudPalette.Highlighted;
            colors.pressedColor = MapHudPalette.Pressed;
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            _buttons[index] = button;

            var mark = new GameObject("Indicator", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            mark.hideFlags = HideFlags.DontSave;
            mark.transform.SetParent(item.transform, false);
            var markRect = (RectTransform)mark.transform;
            markRect.anchorMin = new Vector2(0.5f, 1f);
            markRect.anchorMax = new Vector2(0.5f, 1f);
            markRect.pivot = new Vector2(0.5f, 1f);
            markRect.sizeDelta = new Vector2(48f, 4f);
            markRect.anchoredPosition = Vector2.zero;
            _marks[index] = mark.GetComponent<Image>();
            _marks[index].color = MapHudPalette.Accent;
            _marks[index].raycastTarget = false;

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            icon.hideFlags = HideFlags.DontSave;
            icon.transform.SetParent(item.transform, false);
            var iconRect = (RectTransform)icon.transform;
            iconRect.anchorMin = new Vector2(0.5f, 1f);
            iconRect.anchorMax = new Vector2(0.5f, 1f);
            iconRect.pivot = new Vector2(0.5f, 1f);
            iconRect.sizeDelta = new Vector2(28f, 28f);
            _icons[index] = icon.GetComponent<Image>();
            _icons[index].sprite = MapRailIcons.Get(TabIcons[index]);
            _icons[index].preserveAspect = true;
            _icons[index].raycastTarget = false;

            var label = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            label.hideFlags = HideFlags.DontSave;
            label.transform.SetParent(item.transform, false);
            var labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.sizeDelta = new Vector2(-8f, 20f);
            var text = label.GetComponent<Text>();
            text.font = font;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.text = string.Empty;
            _labels[index] = text;
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            _metrics = AppTabBarLayout.Evaluate(screenWidth, screenHeight, safeArea);
            var scale = _metrics.CanvasScale;
            Place(_rect, _metrics.Bar, scale);
            if (_rule != null)
                _rule.sizeDelta = new Vector2(0f, Mathf.Max(1f, 2f * MapCommandLayout.PointScale(screenWidth, screenHeight) / scale));

            var icon = _metrics.IconPixels / scale;
            var labelSize = Mathf.Max(1, Mathf.RoundToInt(_metrics.LabelPixels / scale));
            var pad = _metrics.Padding / scale;
            for (var i = 0; i < _buttons.Length; i++)
            {
                if (_buttons[i] == null)
                    continue;

                var tab = _metrics.Tab(i);
                Place((RectTransform)_buttons[i].transform, tab, scale);
                var iconRect = _icons[i].rectTransform;
                iconRect.sizeDelta = new Vector2(icon, icon);
                iconRect.anchoredPosition = new Vector2(0f, -pad * 1.5f);
                var labelRect = _labels[i].rectTransform;
                labelRect.sizeDelta = new Vector2(-pad * 2f, _metrics.LabelPixels * 1.25f / scale);
                labelRect.anchoredPosition = new Vector2(0f, pad);
                _labels[i].fontSize = labelSize;
                _labels[i].resizeTextForBestFit = false;
                var markRect = _marks[i].rectTransform;
                markRect.sizeDelta = new Vector2(Mathf.Min(tab.width * 0.5f / scale, icon * 2.4f), Mathf.Max(2f, pad * 0.75f));
            }

            _width = screenWidth < 1f ? 0 : Mathf.RoundToInt(screenWidth);
            _height = screenHeight < 1f ? 0 : Mathf.RoundToInt(screenHeight);
            _safe = safeArea;
            _applied = true;
            transform.SetAsLastSibling();
            RaiseOpenOverlays(transform.parent);
            Paint();
        }

        /// <summary>
        /// Keeps an open reward popup and first-run guide above the bar after it moves itself last (a resize or a
        /// safe-area change while one is open would otherwise put the tabs over the dim and make them tappable).
        /// Runs only on a re-layout.
        /// </summary>
        internal static void RaiseOpenOverlays(Transform parent)
        {
            if (parent == null)
                return;

            var reward = parent.Find(RewardOverlay.ObjectName);
            if (reward != null && reward.gameObject.activeSelf)
                reward.SetAsLastSibling();
            var guide = parent.Find(AppTutorial.ObjectName);
            if (guide != null && guide.gameObject.activeSelf)
                guide.SetAsLastSibling();
        }

        void Paint()
        {
            var active = Active;
            for (var i = 0; i < _buttons.Length; i++)
            {
                if (_buttons[i] == null)
                    continue;

                var selected = (int)active == i;
                var face = _buttons[i].targetGraphic as Image;
                if (face != null)
                    face.color = selected ? Selected : new Color(1f, 1f, 1f, 0f);
                var ink = selected ? MapHudPalette.Accent : MapHudPalette.TextMuted;
                if (_icons[i] != null)
                    _icons[i].color = ink;
                if (_labels[i] != null)
                    _labels[i].color = selected ? MapHudPalette.Text : MapHudPalette.TextMuted;
                if (_marks[i] != null)
                    _marks[i].enabled = selected;
            }

            _painted = active;
            _paintedOnce = true;
        }

        void Subscribe()
        {
            if (_subscribed)
                return;

            for (var i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] != null && _handlers[i] != null)
                    _sources[i].StringChanged += _handlers[i];
            }

            _subscribed = true;
        }

        void Unsubscribe()
        {
            if (!_subscribed)
                return;

            for (var i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] != null && _handlers[i] != null)
                    _sources[i].StringChanged -= _handlers[i];
            }

            _subscribed = false;
        }

        void SetLabel(int index, string value)
        {
            if (index >= 0 && index < _labels.Length && _labels[index] != null)
                _labels[index].text = value ?? string.Empty;
        }

        static void Place(RectTransform rect, Rect screen, float scale)
        {
            if (rect == null)
                return;

            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(screen.x / scale, screen.y / scale);
            rect.sizeDelta = new Vector2(screen.width / scale, screen.height / scale);
        }
    }
}
