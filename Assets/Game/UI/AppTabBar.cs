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
    /// Shared five-tab bottom bar: World Map, Facility, Jobs, Fleet, Company. A compact glass bar that floats
    /// centred at the bottom (<see cref="AppTabBarLayout"/>); the tab you are on is a lit cell with a cyan line.
    /// It is built at play from code under a full-screen canvas rect and is not written into a scene.
    /// Taps go through <see cref="AppNavigation.ShowTab"/>. The bar checks the screen and safe area
    /// while enabled and does no work when they and the highlighted tab are unchanged.
    /// A tab that loads another screen answers in the frame it is tapped: the tab lights up and a light,
    /// wordless glass veil covers the screen being left. The load is asked for on the next frame: asking for
    /// it in the tapped frame holds that frame for tens of milliseconds, and the answer would come that much
    /// later. Tabs that stay on this screen show no veil.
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
            "TabCompany",
            "TabShop"
        };

        static readonly int[] TabIcons =
        {
            MapRailIcons.Map,
            MapRailIcons.Warehouse,
            MapRailIcons.Clipboard,
            MapRailIcons.Truck,
            MapRailIcons.Company,
            MapRailIcons.Shop
        };

        public const string CellName = "Cell";
        public const string CellLineName = "CellLine";
        public const string VeilName = "SwitchVeil";
        public const string RewardMarkName = "RewardMark";
        public const string DailyMarkName = "DailyMark";
        public const string GrowthDotName = "GrowthDot";
        public const string ShopLightName = "ShopLight";

        /// <summary>The warm light behind the Shop: quiet enough that the lit cell stays the brightest thing on the bar.</summary>
        const float ShopLightAlpha = 0.34f;

        readonly Button[] _buttons = new Button[AppNavigation.TabCount];
        readonly Image[] _icons = new Image[AppNavigation.TabCount];
        readonly Image[] _cells = new Image[AppNavigation.TabCount];
        readonly Image[] _cellLines = new Image[AppNavigation.TabCount];
        readonly Text[] _labels = new Text[AppNavigation.TabCount];
        readonly float[] _labelPixels = new float[AppNavigation.TabCount];
        readonly LocalizedString[] _sources = new LocalizedString[AppNavigation.TabCount];
        readonly UnityEngine.Localization.LocalizedString.ChangeHandler[] _handlers =
            new UnityEngine.Localization.LocalizedString.ChangeHandler[AppNavigation.TabCount];
        readonly UnityAction[] _clicks = new UnityAction[AppNavigation.TabCount];

        RectTransform _rect;
        Image _background;
        bool _built;
        bool _subscribed;
        bool _applied;
        int _width = -1;
        int _height = -1;
        float _screenWidth;
        float _screenHeight;
        Rect _safe;
        AppTab _active = AppTab.None;
        AppTab _painted = AppTab.None;
        bool _paintedOnce;
        Func<AppTab> _activeSource;
        AppTabBarLayout.Metrics _metrics;
        AppTab _leaving = AppTab.None;
        int _leaveFrame;
        bool _leaveAsked;
        Image _veil;
        Image _mark;
        Text _markText;
        int _markCount;
        Image _dailyMark;
        Text _dailyMarkText;
        int _dailyCount;
        Image _growthDot;
        Image _shopLight;
        bool _shopPainted;
        float _unit = 1f;

        /// <summary>The light behind the Shop tab (owner, 28 Dec: the Shop should catch the eye); off while the Shop is open.</summary>
        internal Image ShopLight => _shopLight;

        /// <summary>How many delivery rewards the Jobs tab's mark shows waiting; 0 hides it.</summary>
        internal int RewardMark => _mark != null && _mark.gameObject.activeSelf ? _markCount : 0;

        /// <summary>How many daily rewards the Company tab's mark shows waiting; 0 hides it.</summary>
        internal int DailyMark => _dailyMark != null && _dailyMark.gameObject.activeSelf ? _dailyCount : 0;

        /// <summary>The Facility tab's small dot: a new part of the facility opened since the player was last there.</summary>
        internal bool GrowthDot => _growthDot != null && _growthDot.gameObject.activeSelf;

        /// <summary>The lit tab: the one a tap is leaving for while its screen loads, else the screen's own.</summary>
        public AppTab Active => _leaving != AppTab.None ? _leaving : _activeSource != null ? _activeSource() : _active;

        /// <summary>The tab whose screen a tap is loading; <see cref="AppTab.None"/> when no switch is on its way.</summary>
        internal AppTab Leaving => _leaving;

        /// <summary>The veil over the screen being left; null until the first switch to another screen.</summary>
        internal Image Veil => _veil;

        /// <summary>True while the veil covers the screen being left.</summary>
        internal bool VeilShown => _veil != null && _veil.gameObject.activeSelf;
        public AppTabBarLayout.Metrics Metrics => _metrics;

        /// <summary>
        /// The bar's geometry as laid out for this screen, with its cells as wide as the labels make them.
        /// False when the bar has not been laid out for that screen yet.
        /// </summary>
        internal bool TryMetrics(float screenWidth, float screenHeight, out AppTabBarLayout.Metrics metrics)
        {
            metrics = _metrics;
            return _applied
                && Mathf.Approximately(_screenWidth, screenWidth)
                && Mathf.Approximately(_screenHeight, screenHeight);
        }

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

        /// <summary>The lit cell behind tab <paramref name="tab"/>; shown only while that tab is the one you are on.</summary>
        internal Image Cell(AppTab tab)
        {
            var index = (int)tab;
            return index >= 0 && index < _cells.Length ? _cells[index] : null;
        }

        internal Text LabelText(AppTab tab)
        {
            var index = (int)tab;
            return index >= 0 && index < _labels.Length ? _labels[index] : null;
        }

        internal Image Icon(AppTab tab)
        {
            var index = (int)tab;
            return index >= 0 && index < _icons.Length ? _icons[index] : null;
        }

        /// <summary>Edit Mode tests name the tabs without waiting for the localization tables.</summary>
        internal void SetLabelForTests(AppTab tab, string value)
        {
            SetLabel((int)tab, value);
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
            FirstRunVeil.Put(item);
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
        /// Contracts, Fleet and Shop, or the tab of the screen already open) plays it here, before the panels it opens or
        /// closes, whose sounds the tab sound then holds back. A tab that loads another scene plays it as that
        /// screen starts (<see cref="AppMoments"/>), because this screen's sounds stop with it.
        /// That tab is lit and the veil shown at once, and the switch itself is made on the next frame
        /// (<see cref="StepLeave"/>); taps that arrive meanwhile are dropped.
        /// </summary>
        public void Select(AppTab tab)
        {
            if (_leaving != AppTab.None)
                return;

            var here = TabSoundHere(tab, SceneManager.GetActiveScene().name);
            if (Application.isPlaying && here)
                UiSoundPlayer.Play(this, TabCue(tab));
            if (Application.isPlaying && !here && isActiveAndEnabled)
            {
                BeginLeave(tab, Time.frameCount);
                return;
            }

            AppNavigation.ShowTab(tab);
        }

        /// <summary>Lights <paramref name="tab"/> and veils the screen in frame <paramref name="frame"/>; the switch follows.</summary>
        internal void BeginLeave(AppTab tab, int frame)
        {
            _leaving = tab;
            _leaveFrame = frame;
            _leaveAsked = false;
            ShowVeil(true);
            Paint();
        }

        /// <summary>
        /// Asks for the switch on the first frame after the tap (once the screen left before has finished
        /// unloading). While the screen asked for loads, the veil stays; the arriving screen switches this bar's
        /// screen off or replaces it (<see cref="OnDisable"/> clears the leave). When the bar is still here two
        /// frames later and nothing is loading, nothing was loaded (the screen is not in the build), so the veil
        /// goes and the bar shows the screen's own tab again. Nothing is asked for twice.
        /// </summary>
        internal void StepLeave(int frame)
        {
            if (_leaving == AppTab.None || frame <= _leaveFrame)
                return;

            if (!_leaveAsked)
            {
                if (AppNavigation.Unloading)
                    return;

                _leaveAsked = true;
                _leaveFrame = frame;
                AppNavigation.ShowTab(_leaving);
                return;
            }

            if (AppNavigation.Loading || frame <= _leaveFrame + 1)
                return;

            EndLeave();
        }

        /// <summary>Takes the veil away and shows the screen's own tab again.</summary>
        void EndLeave()
        {
            _leaving = AppTab.None;
            _leaveAsked = false;
            ShowVeil(false);
            if (_built)
                Paint();
        }

        void ShowVeil(bool shown)
        {
            if (!shown)
            {
                if (_veil != null)
                    _veil.gameObject.SetActive(false);
                return;
            }

            if (_veil == null)
            {
                var parent = transform.parent;
                if (parent == null)
                    return;

                // Takes the touch, so nothing on the screen being left can be tapped while it goes.
                _veil = OverlayWidgets.Image(parent, VeilName, MapHudPalette.Veil, false, true);
                OverlayWidgets.Stretch(_veil.rectTransform);
            }

            _veil.gameObject.SetActive(true);
            // Over the whole screen, under the bar: the lit tab stays clear.
            _veil.transform.SetSiblingIndex(transform.GetSiblingIndex());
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
            // The screen is switched off behind the one that arrived (the map stays loaded): when it shows again
            // it starts without the veil and with its own tab.
            if (_leaving != AppTab.None)
                EndLeave();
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

            if (_leaving != AppTab.None)
                StepLeave(Time.frameCount);
            ApplyCurrentScreen();
            if (!_paintedOnce || Active != _painted)
                Paint();
            if (_applied && (_markCount != MapDeliveryClaim.Count || _dailyCount != WantsDailyMark))
                PaintRewardMark();
            if (_applied && GrowthDot != WantsGrowthDot)
                PaintGrowthDot();
        }

        /// <summary>Not on the Facility itself, where the new part is shown.</summary>
        bool WantsGrowthDot => LogistiCore.Facility.FacilityGrowth.Unseen && Active != AppTab.Facility;

        /// <summary>The cyan dot at the Facility icon's corner (amber stays with the rewards).</summary>
        internal void PaintGrowthDot()
        {
            const float size = 8f;
            var icon = _icons[(int)AppTab.Facility];
            var wanted = WantsGrowthDot;
            if (icon == null || (_growthDot == null && !wanted))
                return;
            if (_growthDot == null)
                _growthDot = UiGlass.Plate(icon.transform, GrowthDotName, MapHudPalette.Cyan, size * 0.5f, _unit, false);
            _growthDot.gameObject.SetActive(wanted);
            if (!wanted)
                return;
            UiShapes.Round(_growthDot, UiShapes.Fill(), size * 0.5f * _unit);
            var rect = _growthDot.rectTransform;
            rect.anchorMin = Vector2.one;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(2f * _unit, -2f * _unit);
            rect.sizeDelta = new Vector2(size * _unit, size * _unit);
        }

        /// <summary>Not on the Company screen itself, where the Daily card says it.</summary>
        int WantsDailyMark => Active != AppTab.Company ? DailyWaiting.Count : 0;

        /// <summary>
        /// The amber marks: at the Jobs icon's corner the number of delivery rewards waiting to be collected, at the Company
        /// icon's the daily rewards (2 Jan 2027).
        /// </summary>
        internal void PaintRewardMark()
        {
            _markCount = MapDeliveryClaim.Count;
            PaintMark(AppTab.Contracts, RewardMarkName, _markCount, ref _mark, ref _markText);
            _dailyCount = WantsDailyMark;
            PaintMark(AppTab.Company, DailyMarkName, _dailyCount, ref _dailyMark, ref _dailyMarkText);
        }

        void PaintMark(AppTab tab, string name, int count, ref Image mark, ref Text text)
        {
            const float size = 16f;
            var icon = _icons[(int)tab];
            if (icon == null || (mark == null && count == 0))
                return;
            if (mark == null)
            {
                mark = UiGlass.Plate(icon.transform, name, MapHudPalette.Amber, size * 0.5f, _unit, false);
                text = UiGlass.Label(mark.transform, "Count", UiType.BadgeStrong, _unit);
                text.color = MapHudPalette.AmberInk;
                text.alignment = TextAnchor.MiddleCenter;
                OverlayWidgets.Stretch(text.rectTransform);
            }

            mark.gameObject.SetActive(count > 0);
            if (count == 0)
                return;
            UiShapes.Round(mark, UiShapes.Fill(), size * 0.5f * _unit);
            var rect = mark.rectTransform;
            rect.anchorMin = Vector2.one;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(3f * _unit, -4f * _unit);
            rect.sizeDelta = new Vector2(size * _unit, size * _unit);
            text.fontSize = UiType.BadgeStrong.FontSize(_unit);
            text.text = count > 9 ? "9+" : count.ToString(LocaleService.CurrentCulture);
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
            _rect = (RectTransform)transform;
            _rect.anchorMin = Vector2.zero;
            _rect.anchorMax = Vector2.zero;
            _rect.pivot = Vector2.zero;
            _background = gameObject.GetComponent<Image>();
            if (_background == null)
                _background = gameObject.AddComponent<Image>();
            // The bar owns its own area; map drags and taps must not pass through it. What is beside it is free.
            _background.color = OverlayWidgets.Clear;
            _background.raycastTarget = true;
            // The glass: shadow, plate, line and top light, fitted to the screen in Apply.
            UiGlass.Shadow(transform, UiMetrics.RadiusTabBar, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, MapHudPalette.Shadow, 1f);
            UiGlass.Plate(transform, "Fill", MapHudPalette.Glass, UiMetrics.RadiusTabBar, 1f, false);
            UiGlass.Outline(transform, MapHudPalette.Line, UiMetrics.RadiusTabBar, UiMetrics.LineWidth, 1f);
            UiGlass.TopLight(transform, MapHudPalette.TopLight, UiMetrics.RadiusTabBar, 1f);

            for (var i = 0; i < _buttons.Length; i++)
            {
                BuildTab(i);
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

        void BuildTab(int index)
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

            // The lit cell of the tab you are on: a cyan wash with a cyan line, inside the bar's 4 pt.
            _cells[index] = OverlayWidgets.Image(item.transform, CellName, MapHudPalette.CyanFill, false, false);
            UiShapes.Round(_cells[index], UiShapes.Fill(), UiMetrics.RadiusTabCell);
            _cellLines[index] = OverlayWidgets.Image(item.transform, CellLineName, MapHudPalette.CyanLine, false, false);
            UiShapes.Round(_cellLines[index], UiShapes.Line(UiMetrics.RadiusTabCell, UiMetrics.LineWidth), UiMetrics.RadiusTabCell);

            var shop = index == (int)AppTab.Shop;
            if (shop)
            {
                _shopLight = OverlayWidgets.Image(item.transform, ShopLightName, new Color(MapHudPalette.Amber.r, MapHudPalette.Amber.g, MapHudPalette.Amber.b, ShopLightAlpha), false, false);
                _shopLight.sprite = UiShapes.Light();
            }

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            icon.hideFlags = HideFlags.DontSave;
            icon.transform.SetParent(item.transform, false);
            var iconRect = (RectTransform)icon.transform;
            iconRect.anchorMin = new Vector2(0.5f, 1f);
            iconRect.anchorMax = new Vector2(0.5f, 1f);
            iconRect.pivot = new Vector2(0.5f, 1f);
            iconRect.sizeDelta = new Vector2(20f, 20f);
            _icons[index] = icon.GetComponent<Image>();
            // Until the Shop's picture is painted its icon stands there in the light's colour.
            var picture = shop ? UiPictures.Get(UiPictures.ShopTab) : null;
            _shopPainted |= picture != null;
            _icons[index].sprite = picture != null ? picture : MapRailIcons.Get(TabIcons[index]);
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
            text.font = UiFonts.Regular;
            text.fontStyle = FontStyle.Normal;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.text = string.Empty;
            _labels[index] = text;
        }

        float _rightInset;

        /// <summary>The screen pixels of the safe area's right side a panel takes (0 when none); see <see cref="SetRightInset"/>.</summary>
        internal float RightInset => _rightInset;

        /// <summary>
        /// Visual identity step 5: a right-hand panel (the city panel) takes <paramref name="pixels"/> of the safe
        /// area's right side, and the bar centres itself in the rest (0 puts it back in the middle). Returns
        /// whether the bar has room beside the panel; when it has not, it stays in the middle.
        /// </summary>
        internal bool SetRightInset(float pixels)
        {
            pixels = Mathf.Max(0f, pixels);
            if (Mathf.Abs(pixels - _rightInset) > 0.25f)
            {
                _rightInset = pixels;
                if (_applied)
                    Apply(_screenWidth, _screenHeight, _safe);
            }

            if (!_applied || pixels <= 0f)
                return false;
            return AppTabBarLayout.FitsBeside(_screenHeight, _safe.width < 1f ? new Rect(0f, 0f, _screenWidth, _screenHeight) : _safe, _metrics.Bar.width, pixels);
        }

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            BuildIfNeeded();
            var canvasScale = MapHudLayout.CanvasScale(Mathf.Max(1f, screenWidth), Mathf.Max(1f, screenHeight));
            if (canvasScale < 0.0001f)
                canvasScale = 1f;
            var unit = UiScale.Unit(screenHeight, canvasScale);
            var labelSize = UiType.Tab.FontSize(unit);
            // Cells are shared out by the labels as drawn. The selected label is the heavier one, so every label
            // is measured in that weight and a cell keeps its width when the selection moves.
            var named = true;
            for (var i = 0; i < _labels.Length; i++)
            {
                var text = _labels[i];
                text.resizeTextForBestFit = false;
                text.font = UiFonts.SemiBold;
                text.fontSize = labelSize;
                _labelPixels[i] = string.IsNullOrEmpty(text.text) ? 0f : text.preferredWidth * canvasScale;
                named &= _labelPixels[i] > 0f;
            }

            _metrics = AppTabBarLayout.Evaluate(screenWidth, screenHeight, safeArea, named ? _labelPixels : null, _rightInset);
            var scale = _metrics.CanvasScale;
            Place(_rect, _metrics.Bar, scale);
            UiGlass.Refit(transform, UiMetrics.RadiusTabBar, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur, unit);

            var icon = _metrics.IconPixels / scale;
            var pad = _metrics.Padding / scale;
            var line = UiType.Tab.LineHeight(unit);
            // 1 pt, the icon, the label and 2 pt fill the 40 pt cell; the icons and the type have their own air inside.
            var above = pad + unit;
            var inset = pad + 2f * unit;
            var cellRadius = UiMetrics.RadiusTabCell * unit;
            for (var i = 0; i < _buttons.Length; i++)
            {
                if (_buttons[i] == null)
                    continue;

                var touch = _metrics.Touch(i);
                Place(
                    (RectTransform)_buttons[i].transform,
                    new Rect(touch.xMin - _metrics.Bar.xMin, touch.yMin - _metrics.Bar.yMin, touch.width, touch.height),
                    scale);
                FitCell(_cells[i], pad, cellRadius);
                FitCell(_cellLines[i], pad, cellRadius);
                var iconRect = _icons[i].rectTransform;
                iconRect.sizeDelta = new Vector2(icon, icon);
                iconRect.anchoredPosition = new Vector2(0f, -above);
                var labelRect = _labels[i].rectTransform;
                labelRect.sizeDelta = new Vector2(0f, line);
                labelRect.anchoredPosition = new Vector2(0f, inset);
            }

            if (_shopLight != null)
            {
                // Round the icon, inside the bar: its rim is gone before the glass ends.
                var light = _shopLight.rectTransform;
                light.anchorMin = new Vector2(0.5f, 1f);
                light.anchorMax = new Vector2(0.5f, 1f);
                light.pivot = new Vector2(0.5f, 0.5f);
                light.anchoredPosition = new Vector2(0f, -(above + icon * 0.5f));
                light.sizeDelta = new Vector2(_metrics.CellWidth((int)AppTab.Shop) / scale, (above + icon * 0.5f) * 2f);
            }

            _width = screenWidth < 1f ? 0 : Mathf.RoundToInt(screenWidth);
            _height = screenHeight < 1f ? 0 : Mathf.RoundToInt(screenHeight);
            _screenWidth = screenWidth;
            _screenHeight = screenHeight;
            _safe = safeArea;
            _applied = true;
            _unit = unit;
            PaintRewardMark();
            PaintGrowthDot();
            transform.SetAsLastSibling();
            RaiseOpenOverlays(transform.parent);
            Paint();
        }

        /// <summary>
        /// Keeps an open Settings panel, message dialog, reward popup and first-run guide above the bar after it moves itself
        /// last (a resize or a safe-area change while one is open would otherwise put the tabs over the dim and make them
        /// tappable). Settings goes first, then the dialogs in the order they were opened, so a dialog, a popup or the guide
        /// (which Settings opens) stays above it.
        /// Runs only on a re-layout.
        /// </summary>
        internal static void RaiseOpenOverlays(Transform parent)
        {
            if (parent == null)
                return;

            var settings = parent.Find(AppSettingsPanel.ObjectName);
            if (settings != null && settings.gameObject.activeSelf)
                settings.SetAsLastSibling();
            // The account, help and connection dialogs open over Settings, so they stay above it and keep their own order.
            var at = 0;
            for (var left = parent.childCount; left > 0; left--)
            {
                var child = parent.GetChild(at);
                if (child.gameObject.activeSelf && child.TryGetComponent<MessageDialog>(out _))
                    child.SetAsLastSibling();
                else
                    at++;
            }

            var reward = parent.Find(RewardOverlay.ObjectName);
            if (reward != null && reward.gameObject.activeSelf)
                reward.SetAsLastSibling();
            var guide = parent.Find(AppTutorial.ObjectName);
            if (guide != null && guide.gameObject.activeSelf)
                guide.SetAsLastSibling();
            var firstJob = parent.Find(MapFirstJobGuide.ObjectName);
            if (firstJob != null && firstJob.gameObject.activeSelf)
                firstJob.SetAsLastSibling();
            var rewards = parent.Find(RewardGuide.ObjectName);
            if (rewards != null && rewards.gameObject.activeSelf)
                rewards.SetAsLastSibling();
        }

        void Paint()
        {
            var active = Active;
            for (var i = 0; i < _buttons.Length; i++)
            {
                if (_buttons[i] == null)
                    continue;

                // Selected: the lit cell, a cyan icon and the heavier label. The rest stay quiet.
                var selected = (int)active == i;
                if (_cells[i] != null)
                    _cells[i].enabled = selected;
                if (_cellLines[i] != null)
                    _cellLines[i].enabled = selected;
                // The Shop alone has colour of its own (owner, 28 Dec): its picture, a warm light and a clear label.
                var shop = i == (int)AppTab.Shop;
                if (_icons[i] != null)
                    _icons[i].color = shop && _shopPainted ? Color.white : selected ? MapHudPalette.Cyan : shop ? MapHudPalette.Amber : MapHudPalette.InkMuted;
                if (shop && _shopLight != null)
                    _shopLight.enabled = !selected;
                if (_labels[i] != null)
                {
                    var style = selected ? UiType.TabSelected : UiType.Tab;
                    _labels[i].color = shop ? MapHudPalette.Ink : style.Color;
                    _labels[i].font = UiFonts.For(style.SemiBold);
                    _labels[i].fontStyle = FontStyle.Normal;
                }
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
            if (index < 0 || index >= _labels.Length || _labels[index] == null)
                return;

            var text = value ?? string.Empty;
            if (_labels[index].text == text)
                return;

            _labels[index].text = text;
            // The cells are shared out by the labels: a name that arrives (or a language change) lays the bar out again.
            if (_applied)
                Apply(_screenWidth, _screenHeight, _safe);
        }

        static void FitCell(Image cell, float pad, float radiusUnits)
        {
            if (cell == null)
                return;

            var rect = cell.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0f, pad);
            rect.offsetMax = new Vector2(0f, -pad);
            cell.pixelsPerUnitMultiplier = UiShapes.MasterRadius / Mathf.Max(0.01f, radiusUnits);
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
