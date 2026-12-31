using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// The top chips that show the company, used by the map header and by the shared top bar off the map
    /// (Company, Facility). Each is a separate glass chip (visual identity, 16 Dec; <see cref="UiTopChips"/>):
    /// the level chip (the level on a disc, its name over a thin XP bar, the XP) after the region chip on the
    /// left; on the right the balance chip (wallet, whole LGC, a "Demo" badge while the demo company shows)
    /// and the settings chip. Uses trusted economy only. The Altın (gold) slot, its "+" and the notification
    /// bell are built but not shown in v2.0: gold has no backend read yet and a control that does nothing when
    /// tapped is not shown. There is no fuel or energy slot (fuel is a per-delivery cost), and reputation stays
    /// out of the bar so it is not read as a currency. No invented XP requirement, clock, weather, or
    /// notification badges.
    /// </summary>
    public sealed class MapTopHud
    {
        public const string LevelRootName = "HudLevel";
        public const string BalanceRootName = "HudBalance";
        public const string ReputationRootName = "HudReputation";
        public const string GoldRootName = "HudGold";
        public const string GoldAddName = "HudGoldAdd";
        public const string NotificationsName = "HudNotifications";
        public const string SettingsName = "HudSettings";
        public const string RuleName = "HudRule";
        public const string DemoBadgeName = "HudDemoBadge";

        /// <summary>The level disc and the least width of the XP bar under the level's name, in points.</summary>
        public const float DiscPoints = 20f;
        public const float XpBarPoints = 62f;
        public const float XpBarHeightPoints = 3f;
        public const string GoldPlaceholder = "—";

        static readonly Color GoldInk = new Color(0.96f, 0.78f, 0.34f, 1f);

        RectTransform _levelRoot;
        RectTransform _balanceRoot;
        RectTransform _reputationRoot;
        RectTransform _rule;
        RectTransform _xpTrack;
        RectTransform _xpFill;
        float _xpProgress;
        bool _showXpBar;
        RectTransform _demoBadge;
        Text _demoText;
        Image _xpFillImage;
        Text _levelValue;
        Text _levelLabel;
        Text _xpLabel;
        Text _balanceText;
        Text _reputationLabel;
        Text _reputationValue;
        RectTransform _goldRoot;
        RawImage _goldSign;
        Text _goldLabel;
        Text _goldValue;
        Button _goldAdd;
        Button _notifications;
        Button _settings;
        string _goldCopy = "";
        string _levelCopy = "";
        string _xpCopy = "";
        string _levelShortCopy = "";
        string _loadingCopy = "";
        string _unavailableCopy = "";
        string _demoCopy = "";
        bool _showsDemo;
        string _reputationCopy = "";
        MapHudCountUp _balanceCount;
        MapHudCountUp _xpCount;
        MapTopHudMotion _balanceMotion;
        MapTopHudMotion _levelMotion;
        FacilityEffectsSettings _effects;
        UiSoundPlayer _sound;
        string _countCurrency = "";
        int _countScale;
        System.Globalization.CultureInfo _countCulture = System.Globalization.CultureInfo.InvariantCulture;

        /// <summary>Edit Mode tests let the numbers count without play mode (the count is display only).</summary>
        internal bool CountUpForTests { get; set; }

        /// <summary>Tests pick the Effects quality the count reads.</summary>
        internal FacilityEffectsSettings EffectsSettings
        {
            get => _effects;
            set => _effects = value;
        }

        internal MapHudCountUp BalanceCount => _balanceCount;
        internal MapHudCountUp XpCount => _xpCount;

        /// <summary>The LGC slot, where reward coins land.</summary>
        public RectTransform BalanceSlot => _balanceRoot;

        /// <summary>The level slot, where reward XP lands.</summary>
        public RectTransform LevelSlot => _levelRoot;

        public MapTopHudMotion BalanceMotion => _balanceMotion;
        public MapTopHudMotion LevelMotion => _levelMotion;

        public Text BalanceText => _balanceText;
        public Text ProgressText => _xpLabel;
        public Text GoldText => _goldValue;

        /// <summary>The "Demo" badge beside the balance; shown only while the bar shows the demo company.</summary>
        public RectTransform DemoBadge => _demoBadge;
        public string DemoBadgeText => _demoText != null ? _demoText.text : string.Empty;
        public Text GoldLabel => _goldLabel;

        /// <summary>
        /// The only "+" in the bar. It is a placeholder until a store exists and does nothing when tapped.
        /// </summary>
        public Button GoldAddButton => _goldAdd;

        /// <summary>
        /// Placeholder; tapping it does nothing yet.
        /// </summary>
        public Button NotificationsButton => _notifications;

        /// <summary>
        /// Opens the settings overlay (language today).
        /// </summary>
        public Button SettingsButton => _settings;

        public bool Intact =>
            _levelRoot != null && _balanceRoot != null && _reputationRoot != null
            && _balanceText != null && _xpLabel != null && _levelValue != null
            && _goldRoot != null && _goldValue != null && _goldLabel != null && _goldAdd != null
            && _notifications != null && _settings != null
            && _demoBadge != null && _demoText != null;

        public static MapTopHud Build(RectTransform header, Font font)
        {
            var hud = new MapTopHud();
            hud._rule = Hairline(header, RuleName);
            hud._rule.gameObject.SetActive(false);
            hud._levelRoot = Cluster(header, LevelRootName, true);
            hud._balanceRoot = Cluster(header, BalanceRootName, true);
            hud._reputationRoot = Cluster(header, ReputationRootName, false);

            // A lit disc with the level number on it; the number is the badge, not an icon.
            var badge = Bar(hud._levelRoot, "LevelBadge", MapHudPalette.CyanFill);
            UiShapes.Round(badge.GetComponent<Image>(), UiShapes.Fill(), DiscPoints * 0.5f);
            var badgeLine = Bar(badge, "Line", MapHudPalette.CyanLine);
            OverlayWidgets.Stretch(badgeLine);
            UiShapes.Round(badgeLine.GetComponent<Image>(), UiShapes.Line(DiscPoints * 0.5f, UiMetrics.LineWidth), DiscPoints * 0.5f);
            hud._levelValue = Label(hud._levelRoot, "LevelValue", font, UiType.BadgeStrong);
            hud._levelValue.alignment = TextAnchor.MiddleCenter;
            hud._levelLabel = Label(hud._levelRoot, "LevelLabel", font, UiTopChips.ChipText);
            hud._xpLabel = Label(hud._levelRoot, "Progress", font, UiType.Label);
            hud._xpTrack = Bar(hud._levelRoot, "XpTrack", MapHudPalette.Well);
            hud._xpFill = Bar(hud._levelRoot, "XpFill", MapHudPalette.Cyan);
            hud._xpFillImage = hud._xpFill.GetComponent<Image>();
            // Without a sprite an Image ignores its fill amount and is always drawn full.
            hud._xpFillImage.sprite = PlainSprite();
            hud._xpFillImage.type = Image.Type.Filled;
            hud._xpFillImage.fillMethod = Image.FillMethod.Horizontal;
            hud._xpFillImage.fillAmount = 0f;
            hud._xpTrack.gameObject.SetActive(false);
            hud._xpFill.gameObject.SetActive(false);

            Icon(hud._balanceRoot, "BalanceIcon", MapHudIcons.Get(MapHudIcons.Wallet), MapHudPalette.InkSecondary);
            hud._balanceText = Label(hud._balanceRoot, "Economy", font, UiType.Balance);
            hud._balanceText.horizontalOverflow = HorizontalWrapMode.Overflow;
            hud._demoBadge = UiGlass.Badge(hud._balanceRoot, DemoBadgeName, 1f, out _);
            var demoLine = Bar(hud._demoBadge, "Line", MapHudPalette.WarnLine);
            OverlayWidgets.Stretch(demoLine);
            UiShapes.Round(demoLine.GetComponent<Image>(), UiShapes.Line(UiMetrics.RadiusBadge, UiMetrics.LineWidth), UiMetrics.RadiusBadge);
            hud._demoText = Label(hud._demoBadge, "Label", font, UiType.Reason);
            hud._demoText.alignment = TextAnchor.MiddleCenter;
            OverlayWidgets.Stretch(hud._demoText.rectTransform);
            hud._demoBadge.gameObject.SetActive(false);

            hud._reputationLabel = Label(hud._reputationRoot, "ReputationLabel", font, UiType.Label);
            hud._reputationValue = Label(hud._reputationRoot, "ReputationValue", font, UiTopChips.ChipText);
            hud._reputationRoot.gameObject.SetActive(false);

            hud._goldRoot = Cluster(header, GoldRootName, true);
            // The one Gold sign: the bar, as in the Shop and the city panel (owner, 25 Dec).
            hud._goldSign = MapPackWidgets.Gold(hud._goldRoot, "GoldSign", 0f, 0f, UiTopChips.GlyphPoints, 1f);
            hud._goldLabel = Label(hud._goldRoot, "GoldLabel", font, UiType.Label);
            hud._goldValue = Label(hud._goldRoot, "GoldValue", font, UiTopChips.ChipText);
            hud._goldValue.text = GoldPlaceholder;
            hud._goldAdd = IconButton(hud._goldRoot, GoldAddName, MapHudIcons.Get(MapHudIcons.Plus), GoldInk);
            hud._notifications = IconButton(header, NotificationsName, MapHudIcons.Get(MapHudIcons.Bell), MapHudPalette.InkSecondary);
            hud._settings = IconButton(header, SettingsName, MapHudIcons.Get(MapHudIcons.Gear), MapHudPalette.InkSecondary);
            UiTopChips.Glass(OverlayWidgets.Node(hud._settings.transform, UiTopChips.FaceName), false).parent.SetAsFirstSibling();
            // v2.0 shows no control that does nothing when tapped: the gold slot, its "+" and the bell wait.
            hud._goldRoot.gameObject.SetActive(false);
            hud._notifications.gameObject.SetActive(false);
            // The gear opens the settings overlay; language moved there from the editor's game-view menu.
            hud._settings.onClick.AddListener(() => LogistiCore.UI.AppSettingsPanel.Toggle(header));
            hud._balanceCount = new MapHudCountUp(hud.FormatWholeCount);
            hud._xpCount = new MapHudCountUp(hud.FormatXpCount);
            hud._balanceMotion = MapTopHudMotion.Add(hud._balanceRoot.gameObject, hud, true);
            hud._levelMotion = MapTopHudMotion.Add(hud._levelRoot.gameObject, hud, false);
            // A new player has nothing to read in them yet: they wait behind the first run's curtain.
            FirstRunVeil.Put(hud._levelRoot.gameObject);
            FirstRunVeil.Put(hud._balanceRoot.gameObject);
            FirstRunVeil.Put(hud._goldRoot.gameObject);
            return hud;
        }

        public bool Owns(Text text)
        {
            if (text == null)
                return false;
            return text == _balanceText || text == _xpLabel || text == _levelLabel
                || text == _levelValue || text == _reputationLabel || text == _reputationValue
                || text == _goldLabel || text == _goldValue || text == _demoText;
        }

        public void BindGoldCopy(string gold)
        {
            _goldCopy = gold ?? "";
        }

        /// <summary>The "Demo" mark the balance carries while the bar shows the demo company.</summary>
        public void BindDemoCopy(string demo)
        {
            _demoCopy = demo ?? "";
        }

        /// <summary>
        /// Test seam: true when there is no live session (the bar then shows the demo company). Null: play mode with
        /// no signed-in session on the approved backend. Edit mode without the seam keeps the dashes.
        /// </summary>
        internal static System.Func<bool> DemoProbeForTests { get; set; }

        /// <summary>True while the bar shows the demo company's values instead of dashes.</summary>
        public bool ShowsDemo => _showsDemo;

        internal static bool NoLiveSession()
        {
            if (DemoProbeForTests != null)
                return DemoProbeForTests();
            return Application.isPlaying && !ClientFacilityFunctionsInvoker.SessionReady();
        }

        /// <summary>The demo company is what the player plays: no live session, and Firebase is not about to bring one.</summary>
        internal static bool DemoCompany()
        {
            return NoLiveSession() && !MapCompanyStore.HasTrusted && !SessionCanCome();
        }

        /// <summary>
        /// The game has a server the player can sign in to (first minutes, 31 Dec): a new player saw "95,000 LGC · Demo"
        /// behind the welcome card. Only a build without a server, or one that could not start it, plays the demo company.
        /// </summary>
        internal static bool SessionCanCome()
        {
            return DemoProbeForTests == null && CanCome(FirebaseClient.Current.Phase, ClientJobsRuntime.Settings != null);
        }

        internal static bool CanCome(ClientBackendPhase phase, bool hasSettings)
        {
            return hasSettings && (phase == ClientBackendPhase.Idle || phase == ClientBackendPhase.Starting || phase == ClientBackendPhase.Ready);
        }

        /// <summary>
        /// The demo company (owner fb8 8): the demo panels' own values (<see cref="RewardMoments"/>: level, XP, LGC),
        /// display only. Never written to a store and never sent.
        /// </summary>
        internal static ClientEconomyState DemoEconomy => new ClientEconomyState(
            true,
            true,
            "demo",
            MapDispatchDemo.BalanceMinor,
            RewardMoments.DemoCurrency,
            RewardMoments.DemoScale,
            MapDispatchDemo.Xp,
            RewardMoments.DemoLevel,
            "demo",
            "demo",
            0,
            RewardMoments.DemoNextLevelXp);

        public void BindCopy(string level, string xp, string loading, string unavailable, string reputation)
        {
            _levelCopy = level ?? "";
            _xpCopy = xp ?? "";
            _loadingCopy = loading ?? "";
            _unavailableCopy = unavailable ?? "";
            _reputationCopy = reputation ?? "";
        }

        /// <summary>
        /// Short level word ("Lv", "Sv", "St.") for the label when there is no level to show.
        /// </summary>
        public void BindLevelShortCopy(string levelShort)
        {
            _levelShortCopy = levelShort ?? "";
        }

        public string LevelLabelText => _levelLabel != null ? _levelLabel.text : string.Empty;

        /// <summary>
        /// The bar shows again after being switched off (the map hidden behind another screen): what changed
        /// meanwhile is shown as it is now, as a newly opened screen shows it, not counted up from the old value.
        /// </summary>
        internal void ForgetCounts()
        {
            _balanceCount?.Reset();
            _xpCount?.Reset();
        }

        public void Present()
        {
            if (!Intact)
                return;

            // Without a trusted economy the bar asks for it again (throttled; nothing happens signed out or once
            // loaded). Asked before the store is read, so an answer that lands at once is the one shown.
            if (!MapCompanyStore.HasTrusted)
                MapCompanyEconomyRead.TryRefresh();

            // Without a store read the slot (hidden, see Layout) holds its name and a placeholder, never an invented amount.
            _goldLabel.text = _goldCopy;
            _goldValue.text = MapPackShopStore.Current.HasWallet ? MapPackCopy.Number(MapPackShopStore.Current.GoldBalance) : GoldPlaceholder;

            _showsDemo = !MapCompanyStore.HasTrusted && NoLiveSession() && !SessionCanCome();
            // The "Demo" mark is a badge beside the amount, in the warning colour, never part of the number.
            _demoText.text = _demoCopy;
            var showBadge = _showsDemo && !string.IsNullOrEmpty(_demoCopy);
            if (_demoBadge.gameObject.activeSelf != showBadge)
                _demoBadge.gameObject.SetActive(showBadge);
            if (_showsDemo)
            {
                // Owner fb8 8: without a live session the bar shows the demo company, marked "Demo", not dashes.
                _xpCount?.Reset();
                var demo = DemoEconomy;
                // Only a purchase counts in the demo; everything else shows at once.
                _balanceText.text = PresentBalance(demo, _balanceCount != null && _balanceCount.DownAllowed);
                _levelValue.text = demo.Level.ToString();
                _levelLabel.text = Join(_levelCopy, demo.Level.ToString());
                _xpLabel.text = Join(_xpCopy, demo.Xp.ToString());
                _xpProgress = 0f;
                _xpFillImage.fillAmount = demo.LevelProgress;
                ShowXpBar();
                _reputationRoot.gameObject.SetActive(false);
                return;
            }

            if (!MapCompanyStore.HasTrusted)
            {
                // No trusted read (loading, signed out or failed): the LGC icon with a dash, never a
                // word such as "Unavailable" and never an invented amount.
                _balanceCount?.Reset();
                _xpCount?.Reset();
                _balanceText.text = NoValue;
                // No trusted read: the badge and bar keep their shape with a dash, never an invented level.
                _levelValue.text = "–";
                _levelLabel.text = Join(FirstNonEmpty(_levelShortCopy, _levelCopy), NoValue);
                _xpLabel.text = Join(_xpCopy, NoValue);
                // Progress belongs to the account that was read; drop it on sign-out or switch.
                _xpProgress = 0f;
                _xpFillImage.fillAmount = 0f;
                ShowXpBar();
                _reputationRoot.gameObject.SetActive(false);
                return;
            }

            var economy = MapCompanyStore.Economy;
            _balanceText.text = PresentBalance(economy, true);
            if (economy.Level > 0)
            {
                _levelValue.text = economy.Level.ToString();
                _levelLabel.text = Join(_levelCopy, economy.Level.ToString());
            }
            else
            {
                _levelValue.text = "–";
                _levelLabel.text = Join(FirstNonEmpty(_levelShortCopy, _levelCopy), NoValue);
            }

            _xpLabel.text = PresentXp(economy);
            // The server's level band fills the line; an older backend sends none and it stays at what
            // SetXpProgress was given (0).
            _xpFillImage.fillAmount = economy.HasLevelBand ? economy.LevelProgress : _xpProgress;
            ShowXpBar();
            _reputationRoot.gameObject.SetActive(false);
            if (_reputationLabel != null)
                _reputationLabel.text = _reputationCopy;
            if (_reputationValue != null)
                _reputationValue.text = NoValue;
        }

        /// <summary>
        /// Fraction of the current level's XP band (0–1). Only a trusted backend value belongs here.
        /// </summary>
        public void SetXpProgress(float progress)
        {
            _xpProgress = Mathf.Clamp01(progress);
            if (_xpFillImage != null && MapCompanyStore.HasTrusted)
                _xpFillImage.fillAmount = _xpProgress;
        }

        public float XpFill => _xpFillImage != null ? _xpFillImage.fillAmount : 0f;
        public bool XpBarVisible => _xpTrack != null && _xpTrack.gameObject.activeSelf;
        public string LevelText => _levelValue != null ? _levelValue.text : string.Empty;

        void ShowXpBar()
        {
            var show = _showXpBar && _levelRoot != null && _levelRoot.gameObject.activeSelf;
            if (_xpTrack.gameObject.activeSelf != show)
                _xpTrack.gameObject.SetActive(show);
            if (_xpFill.gameObject.activeSelf != show)
                _xpFill.gameObject.SetActive(show);
        }

        /// <summary>
        /// What a value slot shows when there is no trusted value for it.
        /// </summary>
        public const string NoValue = "—";

        public const int MinReadableFont = 12;

        /// <summary>
        /// fb14 (owner test at 89a0863): a screen shorter than this, in points, is a short viewport (a landscape phone:
        /// 390 pt at 844×390, 430 pt at 932×430, 440 pt at 2868×1320). Its top-bar glyphs are sized in points.
        /// </summary>
        public const float CompactBarMaxPoints = 600f;

        /// <summary>fb14: the "+", bell and gear glyphs on a short viewport, in points (Material Symbols' 24).</summary>
        public const float CompactGlyphPoints = 24f;

        /// <summary>fb14: the wallet and coin icons beside the values on a short viewport, in points.</summary>
        public const float CompactValueIconPoints = 20f;

        /// <summary>fb14: true when a <paramref name="screenWidth"/> × <paramref name="screenHeight"/> screen is a short viewport.</summary>
        public static bool CompactBar(float screenWidth, float screenHeight)
        {
            return screenHeight > 1f
                && screenHeight / MapCommandLayout.PointScale(screenWidth, screenHeight) < CompactBarMaxPoints;
        }

        public void Layout(
            RectTransform header,
            RectTransform regionChip,
            float leftPad,
            float rightPad,
            float topPad,
            MapCommandLayout.Metrics metrics,
            float scale,
            float trailingReserve)
        {
            if (!Intact || header == null)
                return;

            Present();
            // Measure with the final numbers so a running count never outgrows its chip.
            var counting = ShowCountTargets();
            var canvasScale = Mathf.Max(0.01f, scale);
            var unit = UiScale.Unit(metrics.Header.yMax, canvasScale);
            var headerW = header.rect.width;
            if (headerW < 8f)
                headerW = metrics.Header.width / canvasScale;
            var edge = UiMetrics.Edge * unit;
            var gap = UiMetrics.TopChipGap * unit;
            var pad = UiMetrics.TopChipPad * unit;
            var chip = UiMetrics.TopChipHeight * unit;

            UiTopChips.Style(_balanceText, UiType.Balance, unit);
            UiTopChips.Style(_levelValue, UiType.BadgeStrong, unit);
            UiTopChips.Style(_levelLabel, UiTopChips.ChipText, unit);
            UiTopChips.Style(_xpLabel, UiType.Label, unit);
            UiTopChips.Style(_demoText, UiType.Reason, unit);
            // Counting numbers stay right-aligned in a box as wide as the final number.
            _balanceText.alignment = TextAnchor.MiddleRight;
            _balanceText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _xpLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _levelLabel.horizontalOverflow = HorizontalWrapMode.Overflow;

            // The Gold chip shows once the store read has a wallet; the reputation slot stays out of the bar.
            var gold = MapPackShopStore.Current.HasWallet;
            if (!gold)
                Hide(_goldRoot);
            Hide(_notifications != null ? _notifications.transform : null);
            Hide(_reputationRoot);
            HideRule();

            var start = leftPad + edge;
            if (regionChip != null && regionChip.gameObject.activeSelf)
                start = UiTopChips.FaceRight(regionChip) + gap;

            // From the right edge inward: settings, then the balance.
            var right = headerW - Mathf.Max(0f, rightPad) - edge - Mathf.Max(0f, trailingReserve);
            var settings = (RectTransform)_settings.transform;
            var settingsX = right - chip;
            UiTopChips.PlaceButton(settings, settingsX, chip, unit);
            SizeGlyph(settings, UiTopChips.ButtonGlyphPoints * unit);
            right = settingsX - gap;

            var icon = UiTopChips.GlyphPoints * unit;
            var demo = _demoBadge.gameObject.activeSelf;
            var goldW = gold ? LayoutGold(icon, pad, unit) + gap : 0f;
            var room = Mathf.Max(0f, right - start - goldW);
            var balanceW = FitBalanceFont(icon, pad, gap, demo, unit, room);
            var balanceX = Mathf.Max(start, right - balanceW);
            UiTopChips.Place(_balanceRoot, balanceX, balanceW, unit);
            LayoutBalance(icon, pad, gap, demo, unit);
            if (gold)
            {
                balanceX = Mathf.Max(start, balanceX - goldW);
                UiTopChips.Place(_goldRoot, balanceX, goldW - gap, unit);
            }

            // The level chip takes what is left after the region chip: all of it, without the XP amount, or not at all.
            var levelRoom = balanceX - gap - start;
            var disc = DiscPoints * unit;
            var labelW = _levelLabel.preferredWidth;
            var xpW = _xpLabel.preferredWidth;
            var column = Mathf.Max(XpBarPoints * unit, labelW);
            var withoutXp = pad + disc + gap + column + pad;
            var withXp = withoutXp + gap + xpW;
            var showLevel = levelRoom >= withoutXp;
            var showXp = showLevel && levelRoom >= withXp;
            _levelLabel.gameObject.SetActive(showLevel);
            _xpLabel.gameObject.SetActive(showXp);
            HideLevelGroup(showLevel);
            _showXpBar = showLevel;
            ShowXpBar();
            if (showLevel)
            {
                UiTopChips.Place(_levelRoot, start, showXp ? withXp : withoutXp, unit);
                LayoutLevel(disc, column, pad, gap, xpW, unit);
            }

            if (counting)
                ShowCountFrames();
        }

        /// <summary>The Gold chip: the sign and the number, nothing else; left of the LGC. Returns its width.</summary>
        float LayoutGold(float icon, float pad, float unit)
        {
            if (!_goldRoot.gameObject.activeSelf)
                _goldRoot.gameObject.SetActive(true);
            Hide(_goldLabel.transform);
            Hide(_goldAdd.transform);
            UiTopChips.Style(_goldValue, UiType.Balance, unit);
            _goldValue.horizontalOverflow = HorizontalWrapMode.Overflow;
            _goldValue.alignment = TextAnchor.MiddleLeft;
            // The bar fills its small sign better than a line icon does its box, so it gets a little more room.
            var size = icon * 1.2f;
            var sign = _goldSign.rectTransform;
            sign.anchorMin = new Vector2(0f, 0.5f);
            sign.anchorMax = new Vector2(0f, 0.5f);
            sign.pivot = new Vector2(0f, 0.5f);
            sign.sizeDelta = new Vector2(size, size);
            sign.anchoredPosition = new Vector2(pad, 0f);
            var textX = pad + size + 5f * unit;
            var textW = Mathf.Max(1f, _goldValue.preferredWidth);
            Band(_goldValue, textX, textW, UiMetrics.TopChipHeight * unit, 0f);
            return textX + textW + pad;
        }

        static void Hide(Transform item)
        {
            if (item != null && item.gameObject.activeSelf)
                item.gameObject.SetActive(false);
        }

        /// <summary>
        /// The balance text for a trusted read: the backend's value, counting up to it when it rose (play mode,
        /// Effects quality above Low). The count works in whole LGC, as the bar shows them; nothing is rounded up.
        /// </summary>
        string PresentBalance(ClientEconomyState economy, bool mayCount)
        {
            var target = FormatBalance(economy);
            if (_balanceCount == null)
                return target;
            var known = TryWholeBalance(economy, out var whole);
            if (known)
            {
                _countCurrency = economy.Currency;
                _countScale = economy.Scale;
                _countCulture = LocaleService.CurrentCulture;
            }

            var text = _balanceCount.Present(economy.CompanyId, known, whole, target, mayCount && CountUpAllowed());
            WakeIfCounting(_balanceCount, _balanceMotion);
            return text;
        }

        string PresentXp(ClientEconomyState economy)
        {
            var target = Join(_xpCopy, economy.Xp.ToString());
            if (_xpCount == null)
                return target;
            var text = _xpCount.Present(economy.CompanyId, true, economy.Xp, target, CountUpAllowed());
            WakeIfCounting(_xpCount, _levelMotion);
            return text;
        }

        static void WakeIfCounting(MapHudCountUp count, MapTopHudMotion motion)
        {
            if (count.Busy && motion != null)
                motion.Wake();
        }

        bool CountUpAllowed()
        {
            if (CountUpForTests)
                return UiFeel.CountUp(_effects != null ? _effects.Current : FacilityEffectsQuality.High);
            return Application.isPlaying && UiFeel.CountUp(UiFeel.Read(ref _effects));
        }

        /// <summary>The whole-LGC part of the backend's minor-unit balance, for the count. False when it is not a plain number.</summary>
        static bool TryWholeBalance(ClientEconomyState economy, out long whole)
        {
            whole = 0;
            if (!economy.HasBalance)
                return false;
            var digits = economy.Balance;
            var scale = economy.Scale;
            if (string.IsNullOrEmpty(digits) || scale < 0)
                return false;
            for (var i = 0; i < digits.Length; i++)
            {
                if (digits[i] < '0' || digits[i] > '9')
                    return false;
            }

            if (digits.Length <= scale)
                return true;
            return long.TryParse(
                digits.Substring(0, digits.Length - scale),
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out whole);
        }

        /// <summary>One step of a balance count, formatted like the bar's own value.</summary>
        string FormatWholeCount(long whole)
        {
            var minor = whole.ToString(System.Globalization.CultureInfo.InvariantCulture) + new string('0', Mathf.Max(0, _countScale));
            return MapJobsMoney.TryFormatWhole(minor, _countCurrency, _countScale, _countCulture, out var display)
                ? display
                : NoValue;
        }

        string FormatXpCount(long xp)
        {
            return Join(_xpCopy, xp.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        bool ShowCountTargets()
        {
            var counting = false;
            if (_balanceCount != null && _balanceCount.Busy && (MapCompanyStore.HasTrusted || _showsDemo))
            {
                _balanceText.text = _balanceCount.TargetText;
                counting = true;
            }

            if (_xpCount != null && _xpCount.Busy && MapCompanyStore.HasTrusted)
            {
                _xpLabel.text = _xpCount.TargetText;
                counting = true;
            }

            return counting;
        }

        void ShowCountFrames()
        {
            if (_balanceCount != null && _balanceCount.Busy)
                _balanceText.text = _balanceCount.ShownText;
            if (_xpCount != null && _xpCount.Busy)
                _xpLabel.text = _xpCount.ShownText;
        }

        /// <summary>The player bought something: the next lower balance counts down.</summary>
        internal void CountNextSpend()
        {
            _balanceCount?.AllowDown();
        }

        internal void HoldCount(bool balance, float seconds)
        {
            var count = balance ? _balanceCount : _xpCount;
            if (count != null && MapCompanyStore.HasTrusted && CountUpAllowed())
                count.Hold(seconds);
        }

        internal void ReleaseCount(bool balance)
        {
            var count = balance ? _balanceCount : _xpCount;
            count?.Release();
        }

        /// <summary>Advances one slot's count and writes its text; true while it still runs.</summary>
        internal bool TickCount(bool balance, float seconds)
        {
            var count = balance ? _balanceCount : _xpCount;
            if (count == null || !count.Busy)
                return false;
            if (!MapCompanyStore.HasTrusted && !_showsDemo)
            {
                count.Reset();
                return false;
            }

            if (count.Tick(seconds))
            {
                var text = balance ? _balanceText : _xpLabel;
                if (text != null)
                    text.text = count.ShownText;
                // A short tick while the LGC number counts (the player throttles it to a few per second).
                if (balance)
                    TickSound();
            }

            return count.Busy;
        }

        void TickSound()
        {
            if (_sound == null)
                _sound = UiSoundPlayer.For(_balanceRoot);
            if (_sound != null)
                _sound.Play(UiSoundCue.CountTick);
        }

        static void SizeGlyph(RectTransform button, float icon)
        {
            var glyph = button.Find("Glyph") as RectTransform;
            if (glyph == null)
                return;

            glyph.anchorMin = new Vector2(0.5f, 0.5f);
            glyph.anchorMax = new Vector2(0.5f, 0.5f);
            glyph.pivot = new Vector2(0.5f, 0.5f);
            glyph.sizeDelta = new Vector2(icon, icon);
            glyph.anchoredPosition = Vector2.zero;
        }

        /// <summary>
        /// The room to keep free at the header's right end, in canvas units: what a language control drawn on the
        /// header band takes, 0 when there is none (the chips then end 8 pt from the safe edge).
        /// </summary>
        public static float MeasureTrailing(
            RectTransform header,
            MapCommandLayout.Metrics metrics,
            float scale,
            Canvas canvas)
        {
            if (header == null)
                return 0f;
            if (scale < 0.0001f)
                scale = 1f;

            var headerW = header.rect.width;
            if (headerW < 1f)
                headerW = metrics.Header.width / scale;
            var fromLocale = 0f;
            var root = canvas != null ? canvas.transform : header.root;
            if (root != null)
            {
                var headerWorld = World(header);
                var texts = root.GetComponentsInChildren<Text>(true);
                for (var i = 0; i < texts.Length; i++)
                {
                    var text = texts[i];
                    if (text == null || !text.gameObject.activeInHierarchy || !IsLocaleChrome(text))
                        continue;
                    var target = text.rectTransform;
                    var button = text.GetComponentInParent<Button>();
                    if (button != null)
                        target = (RectTransform)button.transform;
                    var box = World(target);
                    if (box.yMax < headerWorld.yMin + 0.5f || box.yMin > headerWorld.yMax - 0.5f)
                        continue;
                    if (box.xMax < headerWorld.xMin + 8f)
                        continue;
                    var local = header.InverseTransformPoint(new Vector3(box.xMin, box.center.y, 0f)).x;
                    fromLocale = Mathf.Max(fromLocale, headerW - local + 8f);
                }
            }

            return fromLocale;
        }

        static bool IsLocaleChrome(Text text)
        {
            if (text == null)
                return false;
            var name = text.gameObject.name ?? "";
            var parent = text.transform.parent != null ? text.transform.parent.name : "";
            if (ContainsLocaleName(name) || ContainsLocaleName(parent))
                return true;
            var value = text.text ?? "";
            return value == "Turkish" || value == "English" || value == "German"
                || value == "Türkçe" || value == "Deutsch";
        }

        static bool ContainsLocaleName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            return name.IndexOf("Locale", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Language", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool Overlaps(RectTransform a, RectTransform b)
        {
            if (a == null || b == null || !a.gameObject.activeInHierarchy || !b.gameObject.activeInHierarchy)
                return false;
            var left = World(a);
            var right = World(b);
            return left.xMin < right.xMax - 0.5f && left.xMax > right.xMin + 0.5f
                && left.yMin < right.yMax - 0.5f && left.yMax > right.yMin + 0.5f;
        }

        float DemoWidth(bool demo, float unit)
        {
            return demo ? _demoText.preferredWidth + UiMetrics.RadiusBadge * unit * 2f : 0f;
        }

        float MeasureBalance(float icon, float pad, float gap, bool demo, float unit)
        {
            var width = pad + icon + gap + Mathf.Max(1f, _balanceText.preferredWidth) + pad;
            return demo ? width + gap + DemoWidth(true, unit) : width;
        }

        /// <summary>
        /// The balance chip's width with the whole amount. An amount too long for <paramref name="room"/> gets a
        /// smaller size, never under 12 pt, and never an ellipsis.
        /// </summary>
        float FitBalanceFont(float icon, float pad, float gap, bool demo, float unit, float room)
        {
            var size = _balanceText.fontSize;
            var least = Mathf.Max(1, Mathf.RoundToInt(UiType.MinPoints * unit));
            var width = MeasureBalance(icon, pad, gap, demo, unit);
            while (size > least && width > room)
            {
                size--;
                SetFont(_balanceText, size);
                width = MeasureBalance(icon, pad, gap, demo, unit);
            }

            return width;
        }

        void LayoutLevel(float disc, float column, float pad, float gap, float xpWidth, float unit)
        {
            var badgeRect = _levelRoot.Find("LevelBadge") as RectTransform;
            if (badgeRect != null)
            {
                badgeRect.anchorMin = new Vector2(0f, 0.5f);
                badgeRect.anchorMax = new Vector2(0f, 0.5f);
                badgeRect.pivot = new Vector2(0f, 0.5f);
                badgeRect.sizeDelta = new Vector2(disc, disc);
                badgeRect.anchoredPosition = new Vector2(pad, 0f);
                Corner(badgeRect, disc * 0.5f);
                Corner(badgeRect.Find("Line"), disc * 0.5f);
            }

            _levelValue.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _levelValue.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _levelValue.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _levelValue.rectTransform.sizeDelta = new Vector2(disc, disc);
            _levelValue.rectTransform.anchoredPosition = new Vector2(pad + disc * 0.5f, 0f);

            // The level's name over the thin XP bar: a 16 pt line, 3 pt, the 3 pt bar, centred in the 34 pt chip.
            var x = pad + disc + gap;
            var line = UiTopChips.ChipText.LineHeight(unit);
            var bar = XpBarHeightPoints * unit;
            var block = line + 3f * unit + bar;
            var top = block * 0.5f;
            Band(_levelLabel, x, column, line, top - line * 0.5f);
            PlaceBar(_xpTrack, x, -top + bar * 0.5f, column, bar);
            PlaceBar(_xpFill, x, -top + bar * 0.5f, column, bar);
            if (_xpLabel.gameObject.activeSelf)
                Band(_xpLabel, x + column + gap, xpWidth + 2f, UiMetrics.TopChipHeight * unit, 0f);
        }

        void LayoutBalance(float icon, float pad, float gap, bool demo, float unit)
        {
            var iconRect = _balanceRoot.Find("BalanceIcon") as RectTransform;
            if (iconRect != null)
            {
                iconRect.anchorMin = new Vector2(0f, 0.5f);
                iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.sizeDelta = new Vector2(icon, icon);
                iconRect.anchoredPosition = new Vector2(pad, 0f);
            }

            var textW = Mathf.Max(1f, _balanceText.preferredWidth);
            Band(_balanceText, pad + icon + gap, textW, UiMetrics.TopChipHeight * unit, 0f);
            if (!demo)
                return;

            _demoBadge.anchorMin = new Vector2(0f, 0.5f);
            _demoBadge.anchorMax = new Vector2(0f, 0.5f);
            _demoBadge.pivot = new Vector2(0f, 0.5f);
            _demoBadge.sizeDelta = new Vector2(DemoWidth(true, unit), UiMetrics.BadgeHeight * unit);
            _demoBadge.anchoredPosition = new Vector2(pad + icon + gap + textW + gap, 0f);
            Corner(_demoBadge, UiMetrics.RadiusBadge * unit);
            Corner(_demoBadge.Find("Line"), UiMetrics.RadiusBadge * unit);
        }

        static void Corner(Transform part, float radiusUnits)
        {
            var image = part != null ? part.GetComponent<Image>() : null;
            if (image != null)
                image.pixelsPerUnitMultiplier = UiShapes.MasterRadius / Mathf.Max(0.01f, radiusUnits);
        }

        static void PlaceBar(RectTransform bar, float x, float centerY, float width, float height)
        {
            if (bar == null)
                return;

            bar.anchorMin = new Vector2(0f, 0.5f);
            bar.anchorMax = new Vector2(0f, 0.5f);
            bar.pivot = new Vector2(0f, 0.5f);
            bar.sizeDelta = new Vector2(width, height);
            bar.anchoredPosition = new Vector2(x, centerY);
        }

        static void Band(Text text, float x, float width, float height, float y)
        {
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        void HideLevelGroup(bool show)
        {
            if (_levelRoot != null)
            {
                _levelRoot.gameObject.SetActive(show);
                if (!show)
                {
                    _levelRoot.sizeDelta = new Vector2(0f, _levelRoot.sizeDelta.y);
                    _levelRoot.anchoredPosition = new Vector2(-1000f, _levelRoot.anchoredPosition.y);
                }
            }

            if (_levelLabel != null)
                _levelLabel.gameObject.SetActive(show && _levelLabel.gameObject.activeSelf);
            if (_xpLabel != null)
                _xpLabel.gameObject.SetActive(show && _xpLabel.gameObject.activeSelf);
            var badge = _levelRoot != null ? _levelRoot.Find("LevelBadge") : null;
            if (badge != null)
                badge.gameObject.SetActive(show);
            if (_levelValue != null)
                _levelValue.gameObject.SetActive(show);
            if (!show)
                HideRule();
        }

        void HideRule()
        {
            if (_rule == null)
                return;
            _rule.gameObject.SetActive(false);
            _rule.sizeDelta = new Vector2(0f, 0f);
        }

        static string FormatBalance(ClientEconomyState economy)
        {
            if (!economy.HasBalance)
                return "—";
            string display;
            // The top bar shows whole LGC ("65 LGC") like every other money line (12 Dec).
            if (!MapJobsMoney.TryFormatWhole(economy.Balance, economy.Currency, economy.Scale, LocaleService.CurrentCulture, out display))
                return "—";
            return display;
        }

        static string Join(string label, string value)
        {
            if (string.IsNullOrEmpty(label))
                return value ?? "";
            if (string.IsNullOrEmpty(value))
                return label;
            return label + " " + value;
        }

        static string FirstNonEmpty(string a, string b)
        {
            return string.IsNullOrEmpty(a) ? b ?? "" : a;
        }

        static void SetFont(Text text, int size)
        {
            if (text != null)
                text.fontSize = size;
        }

        /// <summary>A chip's root. With <paramref name="glass"/> it is a glass chip that stops touches reaching the map.</summary>
        static RectTransform Cluster(RectTransform parent, string name, bool glass)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = false;
            if (glass)
                UiTopChips.Glass(item.transform, true);
            return (RectTransform)item.transform;
        }

        static RectTransform Hairline(RectTransform parent, string name)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = MapHudPalette.Rule;
            image.raycastTarget = false;
            return (RectTransform)item.transform;
        }

        static Sprite _plain;

        static Sprite PlainSprite()
        {
            if (_plain == null)
            {
                var texture = Texture2D.whiteTexture;
                _plain = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                _plain.hideFlags = HideFlags.HideAndDontSave;
            }

            return _plain;
        }

        static RectTransform Bar(RectTransform parent, string name, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return (RectTransform)item.transform;
        }

        static Button IconButton(RectTransform parent, string name, Sprite sprite, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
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
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            Icon((RectTransform)item.transform, "Glyph", sprite, color);
            return button;
        }

        static void Icon(RectTransform parent, string name, Sprite sprite, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.preserveAspect = true;
        }

        static Text Label(RectTransform parent, string name, Font font, UiTextStyle style)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            // The role's own typeface (Barlow); the caller's font is what it falls back to.
            text.font = font;
            UiTopChips.Style(text, style, 1f);
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            // Truncate draws nothing when the line is taller than its band, which hid the level copy
            // in the stacked layout. Fonts are fitted to their bands in Layout instead.
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = string.Empty;
            return text;
        }

        static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var minX = corners[0].x;
            var minY = corners[0].y;
            var maxX = corners[0].x;
            var maxY = corners[0].y;
            for (var i = 1; i < 4; i++)
            {
                minX = Mathf.Min(minX, corners[i].x);
                minY = Mathf.Min(minY, corners[i].y);
                maxX = Mathf.Max(maxX, corners[i].x);
                maxY = Mathf.Max(maxY, corners[i].y);
            }

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }
    }
}
