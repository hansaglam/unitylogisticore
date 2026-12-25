using System;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// The top of the screens outside the map (Company, Facility). It is the map header again: the same
    /// separate glass chips (<see cref="UiTopChips"/>) with the LogistiCore brand, the region selector and the
    /// <see cref="MapTopHud"/> chips (level and XP, LGC, settings), in the map header's band and places; the
    /// scene shows between them. The region selector names the region the map showed last and opens the map
    /// with its region menu. Owned by its shell; nothing here is written into a scene.
    /// </summary>
    public sealed class ShellTopBar
    {
        public const string ObjectName = "ShellTopBar";
        public const string RegionChipName = "RegionChip";

        readonly string[] _keys =
        {
            OpsContent.HudLevel,
            OpsContent.HudXp,
            OpsContent.HudLoading,
            OpsContent.HudUnavailable,
            OpsContent.HudReputation,
            OpsContent.HudGold,
            OpsContent.HudLevelShort,
            OpsContent.HudDemo
        };

        readonly string[] _copy = new string[8];
        readonly LocalizedString[] _sources = new LocalizedString[8];
        readonly UnityEngine.Localization.LocalizedString.ChangeHandler[] _handlers =
            new UnityEngine.Localization.LocalizedString.ChangeHandler[8];

        RectTransform _header;
        MapTopHud _hud;
        Text _brandLead;
        Text _brandTail;
        RectTransform _brandChip;
        Button _regionChip;
        Text _regionLabel;
        string _regionName = string.Empty;
        RectTransform _regionFace;
        RectTransform _regionGlyph;
        RectTransform _regionChevron;
        LocalizedString _regionSource;
        UnityEngine.Localization.LocalizedString.ChangeHandler _regionHandler;
        Rect _safe;
        float _screenWidth;
        float _screenHeight;
        MapCommandLayout.Metrics _metrics;
        float _scale = 1f;
        float _leftPad;
        float _rightPad;
        float _topPad;
        bool _subscribed;
        bool _placed;
        Canvas _canvas;
        float _measuredScale;

        /// <summary>
        /// True when the canvas scale has changed since the chips were measured. Text measures by whole pixels,
        /// so a chip sized before the canvas scaler ran no longer hugs its text; the shell lays out again.
        /// </summary>
        internal bool MeasuredAtAnotherScale =>
            _placed && _canvas != null && Mathf.Abs(_canvas.scaleFactor - _measuredScale) > 0.0001f;

        public RectTransform Header => _header;
        public MapTopHud Hud => _hud;
        public Button RegionChip => _regionChip;
        public string RegionLabel => _regionLabel != null ? _regionLabel.text : string.Empty;
        public string BrandText => _brandLead != null && _brandTail != null ? _brandLead.text + _brandTail.text : string.Empty;

        /// <summary>
        /// Screen y of the bar's lower edge. Content below the bar ends here.
        /// </summary>
        public float Bottom => _metrics.Header.yMin;

        public static ShellTopBar Build(RectTransform root, Font font)
        {
            var bar = new ShellTopBar();
            var item = new GameObject(ObjectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(root, false);
            bar._header = (RectTransform)item.transform;
            bar._header.anchorMin = Vector2.zero;
            bar._header.anchorMax = Vector2.zero;
            bar._header.pivot = Vector2.zero;
            // No bar behind the chips: the header only holds them.
            var image = item.GetComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = false;
            var brandChip = new GameObject(UiTopChips.BrandChipName, typeof(RectTransform));
            brandChip.hideFlags = HideFlags.DontSave;
            brandChip.transform.SetParent(item.transform, false);
            bar._brandChip = (RectTransform)brandChip.transform;
            UiTopChips.Glass(bar._brandChip, true);

            bar._brandLead = Line(bar._header, "Brand", font, MapHudPalette.Text);
            bar._brandTail = Line(bar._header, "BrandCore", font, MapHudPalette.Accent);
            bar._brandLead.text = "Logisti";
            bar._brandTail.text = "Core";
            bar.BuildRegionChip(font);
            bar._hud = MapTopHud.Build(bar._header, font);
            for (var i = 0; i < bar._keys.Length; i++)
            {
                bar._copy[i] = string.Empty;
                bar._sources[i] = new LocalizedString(OpsContent.Table, bar._keys[i]);
                var slot = i;
                bar._handlers[i] = value => bar.OnCopy(slot, value);
            }

            bar.Present();
            return bar;
        }

        void BuildRegionChip(Font font)
        {
            var chip = new GameObject(RegionChipName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            chip.hideFlags = HideFlags.DontSave;
            chip.transform.SetParent(_header, false);
            var hit = chip.GetComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.raycastTarget = true;
            _regionChip = chip.GetComponent<Button>();
            _regionChip.targetGraphic = hit;
            _regionChip.transition = Selectable.Transition.None;
            _regionChip.navigation = new Navigation { mode = Navigation.Mode.None };
            _regionChip.onClick.AddListener(AppNavigation.ShowMapRegions);

            // The face is a glass chip like the others; the button around it keeps the 44 pt touch area.
            var face = new GameObject(UiTopChips.FaceName, typeof(RectTransform));
            face.hideFlags = HideFlags.DontSave;
            face.transform.SetParent(chip.transform, false);
            _regionFace = (RectTransform)face.transform;
            UiTopChips.Glass(_regionFace, false);

            _regionGlyph = Glyph(chip.transform, "Glyph", MapRegionGlyphs.Globe, new Vector2(0f, 0.5f));
            _regionGlyph.GetComponent<Image>().color = MapHudPalette.InkSecondary;
            _regionChevron = Glyph(chip.transform, "Chevron", MapRegionGlyphs.Chevron, new Vector2(1f, 0.5f));
            _regionChevron.GetComponent<Image>().color = MapHudPalette.InkMuted;
            _regionLabel = Line(chip.transform, "Name", font, MapHudPalette.Text);
            _regionLabel.alignment = TextAnchor.MiddleLeft;
            var nameRect = _regionLabel.rectTransform;
            nameRect.anchorMin = Vector2.zero;
            nameRect.anchorMax = Vector2.one;

            var region = AppNavigation.LastRegion;
            if (region < 0 || region >= MapContent.RegionViews.Length)
                region = AppNavigation.DefaultRegion;
            _regionSource = new LocalizedString(MapContent.Table, MapContent.RegionViews[region]);
            _regionHandler = value =>
            {
                _regionName = value ?? string.Empty;
                if (_regionLabel != null)
                    _regionLabel.text = _regionName;
                PlaceBrandAndChip();
                Layout();
            };
        }

        static Text Line(Transform parent, string name, Font font, Color color)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var text = item.GetComponent<Text>();
            text.font = font;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            // Same settings as the map header's brand and chip name (MapCommandShell.Line).
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        static RectTransform Glyph(Transform parent, string name, Sprite sprite, Vector2 anchor)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            item.hideFlags = HideFlags.DontSave;
            item.transform.SetParent(parent, false);
            var image = item.GetComponent<Image>();
            image.sprite = sprite;
            image.color = MapHudPalette.Accent;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var rect = (RectTransform)item.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            return rect;
        }

        /// <summary>
        /// The brand chip and the region chip, placed as the map header places them (<see cref="UiTopChips"/>).
        /// </summary>
        void PlaceBrandAndChip()
        {
            if (!_placed || _brandLead == null || _brandTail == null || _regionChip == null)
                return;

            var scale = Mathf.Max(0.01f, _scale);
            var unit = UiScale.Unit(_screenHeight, scale);
            var brandEnd = UiTopChips.PlaceBrand(_brandChip, _brandLead, _brandTail, _leftPad, unit);
            var label = _regionName ?? string.Empty;
            _regionLabel.text = label;
            var x = brandEnd + UiMetrics.TopChipGap * unit;
            var room = _metrics.Header.width / scale - _rightPad - UiMetrics.Edge * unit - x;
            var chip = (RectTransform)_regionChip.transform;
            var face = UiTopChips.RegionFaceWidth(_regionLabel, room, unit);
            UiTopChips.PlaceButton(chip, x, face, unit);
            UiTopChips.PlaceRegionParts(chip, face, _regionGlyph, _regionLabel, _regionChevron, unit);

            // Like the map: a name wider than its room is shortened so it never covers the chevron.
            var budget = UiTopChips.RegionNameRoom(face, unit);
            if (_regionLabel.preferredWidth > budget + 1f)
                _regionLabel.text = MapManagementLayout.ClipLine(_regionLabel, label, budget);
        }

        /// <summary>
        /// The safe band the map lays its header out in while the tab bar is attached: the safe area
        /// above the tab bar (MapCommandShell.LayoutSafe). Header height and every type size derive
        /// from this band, so the bar off the map uses the same one to match the map exactly.
        /// </summary>
        public static Rect ChromeSafe(float screenWidth, float screenHeight, Rect safeArea)
        {
            return AppTabBarLayout.Above(screenWidth, screenHeight, safeArea);
        }

        /// <summary>
        /// Header metrics identical to the map's with its tab bar: same band, no context panel.
        /// </summary>
        public static MapCommandLayout.Metrics HeaderMetrics(float screenWidth, float screenHeight, Rect safeArea)
        {
            return MapCommandLayout.Evaluate(screenWidth, screenHeight, ChromeSafe(screenWidth, screenHeight, safeArea), false);
        }

        public Text RegionText => _regionLabel;
        public Text BrandLeadText => _brandLead;

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            if (_header == null)
                return;

            var safe = ChromeSafe(screenWidth, screenHeight, safeArea);
            _metrics = HeaderMetrics(screenWidth, screenHeight, safeArea);
            _scale = MapHudLayout.CanvasScale(screenWidth, screenHeight);
            if (_scale < 0.0001f)
                _scale = 1f;

            var header = _metrics.Header;
            _header.anchoredPosition = new Vector2(header.x / _scale, header.y / _scale);
            _header.sizeDelta = new Vector2(header.width / _scale, header.height / _scale);
            _leftPad = Mathf.Max(0f, safe.xMin) / _scale;
            _rightPad = Mathf.Max(0f, screenWidth - safe.xMax) / _scale;
            _topPad = Mathf.Max(0f, screenHeight - safe.yMax) / _scale;
            _safe = safe;
            _screenWidth = screenWidth;
            _screenHeight = screenHeight;
            _placed = true;
            var canvas = _header.GetComponentInParent<Canvas>();
            _canvas = canvas != null ? canvas.rootCanvas : null;
            _measuredScale = _canvas != null ? _canvas.scaleFactor : 0f;
            Present();
            PlaceBrandAndChip();
            Layout();
        }

        public void Subscribe()
        {
            if (_subscribed)
                return;

            for (var i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] != null && _handlers[i] != null)
                    _sources[i].StringChanged += _handlers[i];
            }

            if (_regionSource != null && _regionHandler != null)
                _regionSource.StringChanged += _regionHandler;
            MapCompanyEconomyRead.Applied -= OnEconomy;
            MapCompanyEconomyRead.Applied += OnEconomy;
            MapPackShopStore.Changed -= OnEconomy;
            MapPackShopStore.Changed += OnEconomy;
            _subscribed = true;
        }

        public void Unsubscribe()
        {
            MapPackShopStore.Changed -= OnEconomy;
            MapCompanyEconomyRead.Applied -= OnEconomy;
            if (!_subscribed)
                return;

            for (var i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] != null && _handlers[i] != null)
                    _sources[i].StringChanged -= _handlers[i];
            }

            if (_regionSource != null && _regionHandler != null)
                _regionSource.StringChanged -= _regionHandler;
            _subscribed = false;
        }

        public void Dispose()
        {
            Unsubscribe();
            for (var i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] == null)
                    continue;

                ((IDisposable)_sources[i]).Dispose();
                _sources[i] = null;
            }

            if (_regionSource != null)
            {
                ((IDisposable)_regionSource).Dispose();
                _regionSource = null;
            }

            if (_regionChip != null)
                _regionChip.onClick.RemoveListener(AppNavigation.ShowMapRegions);
        }

        void OnCopy(int slot, string value)
        {
            _copy[slot] = value ?? string.Empty;
            Present();
            Layout();
        }

        void OnEconomy()
        {
            Present();
            Layout();
        }

        void Present()
        {
            if (_hud == null)
                return;

            _hud.BindCopy(_copy[0], _copy[1], _copy[2], _copy[3], _copy[4]);
            _hud.BindGoldCopy(_copy[5]);
            _hud.BindLevelShortCopy(_copy[6]);
            _hud.BindDemoCopy(_copy[7]);
            _hud.Present();
        }

        void Layout()
        {
            if (!_placed || _hud == null || _header == null)
                return;

            _hud.Layout(
                _header,
                _regionChip != null ? (RectTransform)_regionChip.transform : null,
                _leftPad,
                _rightPad,
                _topPad,
                _metrics,
                _scale,
                MapTopHud.MeasureTrailing(_header, _metrics, _scale, _header.GetComponentInParent<Canvas>()));
        }
    }
}
