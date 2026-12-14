using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>
    /// Shared top bar clusters, used by the map header and by the shared top bar off the map (Company, Facility).
    /// Left to right: company level and XP, the LGC balance, the Altın (gold) slot with the only
    /// "+" button, then notification and settings buttons. Uses trusted economy only. Gold has no
    /// backend read yet, so its value stays a placeholder. There is no fuel or energy slot (fuel is
    /// a per-delivery cost), and reputation stays out of the bar so it is not read as a currency.
    /// No invented XP requirement, clock, weather, or notification badges.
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
        static readonly Color BadgeInk = new Color(0.02f, 0.06f, 0.09f, 1f);
        static readonly Color TrackInk = new Color(1f, 1f, 1f, 0.14f);
        Image _xpFillImage;
        Text _levelValue;
        Text _levelLabel;
        Text _xpLabel;
        Text _balanceText;
        Text _reputationLabel;
        Text _reputationValue;
        RectTransform _goldRoot;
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
            && _notifications != null && _settings != null;

        public static MapTopHud Build(RectTransform header, Font font)
        {
            var hud = new MapTopHud();
            hud._rule = Hairline(header, RuleName);
            hud._levelRoot = Cluster(header, LevelRootName);
            hud._balanceRoot = Cluster(header, BalanceRootName);
            hud._reputationRoot = Cluster(header, ReputationRootName);

            // A solid disc with the level number on it; the number is the badge, not an icon.
            var badge = Bar(hud._levelRoot, "LevelBadge", MapHudPalette.Accent);
            var badgeImage = badge.GetComponent<Image>();
            badgeImage.sprite = MapHudGlyphs.Rounded();
            badgeImage.type = Image.Type.Sliced;
            hud._levelValue = Label(hud._levelRoot, "LevelValue", font, FontStyle.Bold, BadgeInk);
            hud._levelValue.alignment = TextAnchor.MiddleCenter;
            hud._levelLabel = Label(hud._levelRoot, "LevelLabel", font, FontStyle.Normal, MapHudPalette.TextMuted);
            hud._xpLabel = Label(hud._levelRoot, "Progress", font, FontStyle.Normal, MapHudPalette.TextMuted);
            hud._xpTrack = Bar(hud._levelRoot, "XpTrack", TrackInk);
            hud._xpFill = Bar(hud._levelRoot, "XpFill", MapHudPalette.Accent);
            hud._xpFillImage = hud._xpFill.GetComponent<Image>();
            hud._xpFillImage.type = Image.Type.Filled;
            hud._xpFillImage.fillMethod = Image.FillMethod.Horizontal;
            hud._xpFillImage.fillAmount = 0f;
            hud._xpTrack.gameObject.SetActive(false);
            hud._xpFill.gameObject.SetActive(false);

            Icon(hud._balanceRoot, "BalanceIcon", MapHudIcons.Get(MapHudIcons.Wallet), MapHudPalette.Accent);
            hud._balanceText = Label(hud._balanceRoot, "Economy", font, FontStyle.Bold, MapHudPalette.Text);
            hud._balanceText.horizontalOverflow = HorizontalWrapMode.Overflow;

            hud._reputationLabel = Label(hud._reputationRoot, "ReputationLabel", font, FontStyle.Normal, MapHudPalette.TextMuted);
            hud._reputationValue = Label(hud._reputationRoot, "ReputationValue", font, FontStyle.Bold, MapHudPalette.Text);
            hud._reputationRoot.gameObject.SetActive(false);

            hud._goldRoot = Cluster(header, GoldRootName);
            Icon(hud._goldRoot, "GoldIcon", MapHudIcons.Get(MapHudIcons.Coin), GoldInk);
            hud._goldLabel = Label(hud._goldRoot, "GoldLabel", font, FontStyle.Normal, MapHudPalette.TextMuted);
            hud._goldValue = Label(hud._goldRoot, "GoldValue", font, FontStyle.Bold, MapHudPalette.Text);
            hud._goldValue.text = GoldPlaceholder;
            hud._goldAdd = IconButton(hud._goldRoot, GoldAddName, MapHudIcons.Get(MapHudIcons.Plus), GoldInk);
            hud._notifications = IconButton(header, NotificationsName, MapHudIcons.Get(MapHudIcons.Bell), MapHudPalette.TextMuted);
            hud._settings = IconButton(header, SettingsName, MapHudIcons.Get(MapHudIcons.Gear), MapHudPalette.TextMuted);
            // The gear opens the settings overlay; language moved there from the editor's game-view menu.
            hud._settings.onClick.AddListener(() => LogistiCore.UI.AppSettingsPanel.Toggle(header));
            hud._balanceCount = new MapHudCountUp(hud.FormatWholeCount);
            hud._xpCount = new MapHudCountUp(hud.FormatXpCount);
            hud._balanceMotion = MapTopHudMotion.Add(hud._balanceRoot.gameObject, hud, true);
            hud._levelMotion = MapTopHudMotion.Add(hud._levelRoot.gameObject, hud, false);
            return hud;
        }

        public bool Owns(Text text)
        {
            if (text == null)
                return false;
            return text == _balanceText || text == _xpLabel || text == _levelLabel
                || text == _levelValue || text == _reputationLabel || text == _reputationValue
                || text == _goldLabel || text == _goldValue;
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

        static bool NoLiveSession()
        {
            if (DemoProbeForTests != null)
                return DemoProbeForTests();
            return Application.isPlaying && !ClientFacilityFunctionsInvoker.SessionReady();
        }

        /// <summary>
        /// The demo company (owner fb8 8): the demo panels' own values (<see cref="RewardMoments"/>: level, XP, LGC),
        /// display only. Never written to a store and never sent.
        /// </summary>
        internal static ClientEconomyState DemoEconomy => new ClientEconomyState(
            true,
            true,
            "demo",
            RewardMoments.DemoBalanceMinor,
            RewardMoments.DemoCurrency,
            RewardMoments.DemoScale,
            RewardMoments.DemoXp,
            RewardMoments.DemoLevel,
            "demo",
            "demo");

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

        public void Present()
        {
            if (!Intact)
                return;

            // No gold read exists yet. The slot shows its name and a placeholder, never an invented amount.
            _goldLabel.text = _goldCopy;
            _goldValue.text = GoldPlaceholder;

            _showsDemo = !MapCompanyStore.HasTrusted && NoLiveSession();
            if (_showsDemo)
            {
                // Owner fb8 8: without a live session the bar shows the demo company, marked "Demo", not dashes.
                _balanceCount?.Reset();
                _xpCount?.Reset();
                var demo = DemoEconomy;
                var balance = FormatBalance(demo);
                _balanceText.text = string.IsNullOrEmpty(_demoCopy) ? balance : balance + " · " + _demoCopy;
                _levelValue.text = demo.Level.ToString();
                _levelLabel.text = Join(_levelCopy, demo.Level.ToString());
                _xpLabel.text = Join(_xpCopy, demo.Xp.ToString());
                _xpProgress = 0f;
                _xpFillImage.fillAmount = 0f;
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
            _balanceText.text = PresentBalance(economy);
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
            // getMyEconomyState sends XP and level but not the next level's threshold, so the fill
            // stays at what SetXpProgress was given (0 until the backend sends progress).
            _xpFillImage.fillAmount = _xpProgress;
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
            // Measure with the final numbers so a running count never outgrows its slot.
            var counting = ShowCountTargets();
            var headerW = header.rect.width;
            if (headerW < 8f)
                headerW = metrics.Header.width / Mathf.Max(0.01f, scale);
            var safeLeft = Mathf.Max(10f, leftPad);
            var trailing = Mathf.Max(trailingReserve, 8f);
            var safeRight = headerW - Mathf.Max(10f, rightPad) - trailing;
            var start = safeLeft;
            if (regionChip != null && regionChip.gameObject.activeSelf)
                start = regionChip.anchoredPosition.x + regionChip.sizeDelta.x + 16f;
            if (start < safeLeft)
                start = safeLeft;
            if (safeRight < start + 48f)
                safeRight = Mathf.Min(headerW - 8f, start + 48f);

            var inner = Mathf.Max(22f, header.rect.height - topPad - 4f);
            var icon = Mathf.Clamp(inner * 0.5f, 16f, 22f);
            // fb14 (owner test at 89a0863): the clamp above is in canvas units, so on a landscape phone (canvas scale
            // about 0.4) the "+", bell and gear drew about 9 pt inside their 44 pt hit areas. A short viewport sizes
            // the glyphs in points instead; 1920×1080 and tablets keep the sizes above.
            var glyph = icon;
            if (CompactBar(metrics.Header.xMax, metrics.Header.yMax))
            {
                var canvasPerPoint = MapCommandLayout.PointScale(metrics.Header.xMax, metrics.Header.yMax) / Mathf.Max(0.01f, scale);
                var band = Mathf.Max(inner, header.rect.height - topPad);
                icon = Mathf.Max(icon, Mathf.Min(CompactValueIconPoints * canvasPerPoint, inner * 0.6f));
                glyph = Mathf.Max(icon, Mathf.Min(CompactGlyphPoints * canvasPerPoint, band * 0.6f));
            }

            var badge = Mathf.Clamp(inner * 0.72f, 20f, 28f);
            var title = Mathf.Max(MinReadableFont, metrics.CanvasFont);
            var body = Mathf.Max(MinReadableFont, Mathf.RoundToInt(metrics.CanvasFont * 0.92f));
            SetFont(_balanceText, title);
            SetFont(_levelValue, body);
            SetFont(_levelLabel, body);
            SetFont(_xpLabel, Mathf.Max(MinReadableFont, body - 1));
            SetFont(_reputationLabel, body);
            SetFont(_reputationValue, body);
            _balanceText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _xpLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _levelLabel.horizontalOverflow = HorizontalWrapMode.Overflow;

            safeRight = LayoutTrailing(header, metrics, scale, start, safeRight, inner, topPad, icon, glyph, title, body);

            var room = Mathf.Max(0f, safeRight - start);
            var stacked = inner >= 30f && room >= 420f;
            // The number sits on the disc, and in the stacked layout the label and XP copy share the
            // height, so each font is capped by its band (a Text line is about 1.15 × its size).
            SetFont(_levelValue, Fit(body, badge * 0.8f));
            if (stacked)
            {
                SetFont(_levelLabel, Fit(body, inner * 0.46f));
                SetFont(_xpLabel, Fit(body - 1, inner * 0.42f));
            }
            else
            {
                SetFont(_levelLabel, Fit(body, inner));
                SetFont(_xpLabel, Fit(body - 1, inner));
            }
            _reputationRoot.gameObject.SetActive(false);

            var pad = 8f;
            var balanceW = MeasureBalance(icon, pad);
            balanceW = FitBalanceFont(icon, pad, room, title, balanceW);

            var showCopy = stacked
                ? room >= balanceW + 180f
                : room >= balanceW + 220f;
            var showXp = room >= balanceW + 160f;
            var showLevel = room >= balanceW + badge + 48f && (showCopy || showXp);
            _levelLabel.gameObject.SetActive(showLevel && showCopy);
            _xpLabel.gameObject.SetActive(showLevel && showXp);
            if (stacked && showLevel)
            {
                _levelLabel.gameObject.SetActive(true);
                _xpLabel.gameObject.SetActive(true);
            }

            var levelW = 0f;
            if (showLevel)
            {
                levelW = badge + pad;
                if (stacked)
                {
                    var labelW = _levelLabel.gameObject.activeSelf ? _levelLabel.preferredWidth : 0f;
                    var xpW = _xpLabel.gameObject.activeSelf ? _xpLabel.preferredWidth : 0f;
                    var barW = Mathf.Max(XpBarMin, labelW);
                    var copyW = Mathf.Max(labelW, barW + XpGap + xpW);
                    levelW += Mathf.Max(36f, copyW + 8f);
                }
                else
                {
                    if (_levelLabel.gameObject.activeSelf)
                        levelW += Mathf.Max(28f, _levelLabel.preferredWidth + 8f);
                    if (_xpLabel.gameObject.activeSelf)
                        levelW += Mathf.Max(24f, _xpLabel.preferredWidth + 6f);
                }

                if (balanceW + 14f + levelW > room
                    || (!_levelLabel.gameObject.activeSelf && !_xpLabel.gameObject.activeSelf))
                {
                    showLevel = false;
                    levelW = 0f;
                }
            }

            HideLevelGroup(showLevel);
            _showXpBar = showLevel && stacked;
            ShowXpBar();

            var balanceX = safeRight - balanceW;
            if (balanceX < start)
                balanceX = start;
            Place(_balanceRoot, balanceX, balanceW, inner, topPad);
            LayoutBalance(icon, inner, pad);

            if (showLevel)
            {
                Place(_levelRoot, start, levelW, inner, topPad);
                LayoutLevel(badge, inner, pad, stacked);
                var ruleX = start + levelW + 6f;
                Place(_rule, ruleX, 1f, inner * 0.56f, topPad + inner * 0.22f);
                _rule.gameObject.SetActive(ruleX + 8f < balanceX);
            }
            else
                HideRule();

            if (counting)
                ShowCountFrames();
        }

        /// <summary>
        /// The balance text for a trusted read: the backend's value, counting up to it when it rose (play mode,
        /// Effects quality above Low). The count works in whole LGC, as the bar shows them; nothing is rounded up.
        /// </summary>
        string PresentBalance(ClientEconomyState economy)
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

            var text = _balanceCount.Present(economy.CompanyId, known, whole, target, CountUpAllowed());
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
            if (_balanceCount != null && _balanceCount.Busy && MapCompanyStore.HasTrusted)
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
            if (!MapCompanyStore.HasTrusted)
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

        /// <summary>
        /// Places settings, notifications, and the gold slot from the right edge inward and returns
        /// the right edge left for the balance and level clusters. Buttons span the header band so
        /// each hit area is at least one touch target.
        /// </summary>
        float LayoutTrailing(
            RectTransform header,
            MapCommandLayout.Metrics metrics,
            float scale,
            float start,
            float right,
            float inner,
            float topPad,
            float icon,
            float glyph,
            int title,
            int body)
        {
            var canvasScale = Mathf.Max(0.01f, scale);
            var touch = MapCommandLayout.TouchPixels(metrics.Header.xMax, metrics.Header.yMax) / canvasScale;
            var band = Mathf.Max(inner, header.rect.height - topPad);
            var side = Mathf.Max(touch, Mathf.Min(band, touch * 1.2f));
            var pad = 8f;
            var gap = 6f;
            SetFont(_goldLabel, body);
            SetFont(_goldValue, title);
            _goldLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _goldValue.horizontalOverflow = HorizontalWrapMode.Overflow;

            var valueW = Mathf.Max(24f, _goldValue.preferredWidth + 4f);
            var labelW = string.IsNullOrEmpty(_goldLabel.text) ? 0f : _goldLabel.preferredWidth + 6f;
            var balanceW = MeasureBalance(icon, pad);
            var withLabel = pad + icon + 6f + labelW + valueW + 4f + side;
            var withoutLabel = pad + icon + 6f + valueW + 4f + side;
            var buttons = side * 2f + gap;
            var showLabel = labelW > 0f && right - start - (withLabel + buttons + gap * 2f) >= balanceW + 120f;
            _goldLabel.gameObject.SetActive(showLabel);
            var goldW = showLabel ? withLabel : withoutLabel;

            var settingsX = right - side;
            var notifyX = settingsX - side;
            var goldX = notifyX - gap - goldW;
            PlaceButton((RectTransform)_settings.transform, settingsX, side, band, glyph);
            PlaceButton((RectTransform)_notifications.transform, notifyX, side, band, glyph);
            Place(_goldRoot, goldX, goldW, inner, topPad);

            var iconRect = _goldRoot.Find("GoldIcon") as RectTransform;
            if (iconRect != null)
            {
                iconRect.anchorMin = new Vector2(0f, 0.5f);
                iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.sizeDelta = new Vector2(icon, icon);
                iconRect.anchoredPosition = new Vector2(pad, 0f);
            }

            var x = pad + icon + 6f;
            if (showLabel)
            {
                Band(_goldLabel, x, labelW, inner, 0f);
                x += labelW;
            }

            Band(_goldValue, x, valueW, inner, 0f);
            var plus = (RectTransform)_goldAdd.transform;
            plus.anchorMin = new Vector2(1f, 0.5f);
            plus.anchorMax = new Vector2(1f, 0.5f);
            plus.pivot = new Vector2(1f, 0.5f);
            plus.sizeDelta = new Vector2(side, band);
            plus.anchoredPosition = Vector2.zero;
            SizeGlyph(plus, glyph);
            return goldX - gap;
        }

        static void PlaceButton(RectTransform rect, float x, float width, float height, float icon)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, 0f);
            SizeGlyph(rect, icon);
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

        public static float MeasureTrailing(
            RectTransform header,
            MapCommandLayout.Metrics metrics,
            float scale,
            Canvas canvas)
        {
            if (header == null)
                return 8f;
            if (scale < 0.0001f)
                scale = 1f;

            var headerW = header.rect.width;
            if (headerW < 1f)
                headerW = metrics.Header.width / scale;
            var fromHome = 0f;
            if (metrics.Home.width > 1f)
            {
                var homeLocal = (metrics.Home.xMin - metrics.Header.xMin) / scale;
                fromHome = Mathf.Max(0f, headerW - homeLocal);
            }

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

#if UNITY_EDITOR
            var editorMenu = MapCommandLayout.TextWidth("Turkish", Mathf.Max(12f, metrics.FontPixels)) / scale + 16f;
            fromLocale = Mathf.Max(fromLocale, editorMenu);
#endif
            return Mathf.Max(fromHome, fromLocale, 8f);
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

        float MeasureBalance(float icon, float pad)
        {
            return pad + icon + 8f + Mathf.Max(48f, _balanceText.preferredWidth + 6f) + pad;
        }

        float FitBalanceFont(float icon, float pad, float room, int startSize, float currentWidth)
        {
            var size = startSize;
            var width = currentWidth;
            while (size > MinReadableFont && width > room)
            {
                size--;
                SetFont(_balanceText, size);
                width = MeasureBalance(icon, pad);
            }

            return width;
        }

        void LayoutLevel(float badge, float inner, float pad, bool stacked)
        {
            var badgeRect = _levelRoot.Find("LevelBadge") as RectTransform;
            if (badgeRect != null)
            {
                badgeRect.anchorMin = new Vector2(0f, 0.5f);
                badgeRect.anchorMax = new Vector2(0f, 0.5f);
                badgeRect.pivot = new Vector2(0f, 0.5f);
                badgeRect.sizeDelta = new Vector2(badge, badge);
                badgeRect.anchoredPosition = new Vector2(pad, 0f);
            }

            _levelValue.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _levelValue.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _levelValue.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _levelValue.rectTransform.sizeDelta = new Vector2(badge, badge);
            _levelValue.rectTransform.anchoredPosition = new Vector2(pad + badge * 0.5f, 0f);

            var x = pad + badge + 8f;
            if (stacked)
            {
                // Level label on top; the XP bar under it with the XP amount to its right.
                var labelW = _levelLabel.gameObject.activeSelf ? _levelLabel.preferredWidth + 2f : 24f;
                if (_levelLabel.gameObject.activeSelf)
                    Band(_levelLabel, x, labelW, inner * 0.46f, inner * 0.18f);
                var barW = Mathf.Max(XpBarMin, labelW);
                var barH = Mathf.Clamp(inner * 0.16f, 4f, 8f);
                PlaceBar(_xpTrack, x, -inner * 0.16f, barW, barH);
                PlaceBar(_xpFill, x, -inner * 0.16f, barW, barH);
                if (_xpLabel.gameObject.activeSelf)
                    Band(_xpLabel, x + barW + XpGap, Mathf.Max(20f, _xpLabel.preferredWidth + 2f), inner * 0.42f, -inner * 0.16f);
                return;
            }

            if (_levelLabel.gameObject.activeSelf)
            {
                var w = Mathf.Max(24f, _levelLabel.preferredWidth + 2f);
                Band(_levelLabel, x, w, inner, 0f);
                x += w + 10f;
            }

            if (_xpLabel.gameObject.activeSelf)
            {
                var w = Mathf.Max(20f, _xpLabel.preferredWidth + 2f);
                Band(_xpLabel, x, w, inner, 0f);
            }
        }

        void LayoutBalance(float icon, float inner, float pad)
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

            Band(_balanceText, pad + icon + 8f, Mathf.Max(48f, _balanceText.preferredWidth + 6f), inner, 0f);
        }

        const float XpBarMin = 64f;
        const float XpGap = 6f;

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

        static void Place(RectTransform rect, float x, float width, float height, float topPad)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, width), -(topPad + 4f));
            rect.anchoredPosition = new Vector2(x, -topPad * 0.15f);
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

        static int Fit(int size, float band)
        {
            var cap = Mathf.FloorToInt(band / 1.15f);
            return Mathf.Max(MinReadableFont, Mathf.Min(size, cap));
        }

        static void SetFont(Text text, int size)
        {
            if (text != null)
                text.fontSize = size;
        }

        static RectTransform Cluster(RectTransform parent, string name)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.color = new Color(0.035f, 0.07f, 0.12f, 1f);
            image.raycastTarget = false;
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

        static Text Label(RectTransform parent, string name, Font font, FontStyle style, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = color;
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
