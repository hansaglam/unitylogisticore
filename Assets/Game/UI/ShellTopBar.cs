using System;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Top bar for the screens outside the map (Company, later Facility). It is the map header
    /// again: the LogistiCore brand, the region selector, and the same <see cref="MapTopHud"/>
    /// clusters (level and XP, LGC, the Altın slot with its "+" button, notifications, settings) on
    /// a strip with the map header's height and placement. The region selector names the region the
    /// map showed last and opens the map with its region menu. Owned by its shell; nothing here is
    /// written into a scene.
    /// </summary>
    public sealed class ShellTopBar
    {
        public const string ObjectName = "ShellTopBar";
        public const string RegionChipName = "RegionChip";

        static readonly Color Surface = new Color(0.016f, 0.036f, 0.062f, 1f);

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
            var image = item.GetComponent<Image>();
            image.color = Surface;
            image.raycastTarget = false;
            var rule = new GameObject("TopBarRule", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rule.hideFlags = HideFlags.DontSave;
            rule.transform.SetParent(item.transform, false);
            var ruleRect = (RectTransform)rule.transform;
            ruleRect.anchorMin = new Vector2(0f, 0f);
            ruleRect.anchorMax = new Vector2(1f, 0f);
            ruleRect.pivot = new Vector2(0.5f, 0f);
            ruleRect.sizeDelta = new Vector2(0f, 2f);
            var ruleImage = rule.GetComponent<Image>();
            ruleImage.color = new Color(0.47f, 0.76f, 0.84f, 0.38f);
            ruleImage.raycastTarget = false;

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

            var face = new GameObject("Face", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            face.hideFlags = HideFlags.DontSave;
            face.transform.SetParent(chip.transform, false);
            var faceImage = face.GetComponent<Image>();
            faceImage.sprite = MapRegionGlyphs.Plate;
            faceImage.type = Image.Type.Sliced;
            faceImage.color = MapHudPalette.Button;
            faceImage.raycastTarget = false;
            var outline = face.GetComponent<Outline>();
            outline.effectColor = MapHudPalette.Accent;
            outline.effectDistance = new Vector2(1f, -1f);
            outline.useGraphicAlpha = true;
            _regionFace = (RectTransform)face.transform;
            _regionFace.anchorMin = new Vector2(0.5f, 0.5f);
            _regionFace.anchorMax = new Vector2(0.5f, 0.5f);
            _regionFace.pivot = new Vector2(0.5f, 0.5f);

            _regionGlyph = Glyph(chip.transform, "Glyph", MapRegionGlyphs.Globe, new Vector2(0f, 0.5f));
            _regionChevron = Glyph(chip.transform, "Chevron", MapRegionGlyphs.Chevron, new Vector2(1f, 0.5f));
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
        /// Brand and region chip with the map header's sizes (see MapCommandShell.PlaceBrand and PlaceRegion).
        /// </summary>
        void PlaceBrandAndChip()
        {
            if (!_placed || _brandLead == null || _brandTail == null || _regionChip == null)
                return;

            var title = _metrics.CanvasTitle;
            _brandLead.fontSize = title;
            _brandTail.fontSize = title;
            var leadWidth = Mathf.Max(1f, _brandLead.preferredWidth);
            var tailWidth = Mathf.Max(1f, _brandTail.preferredWidth);
            var glyphPad = MapCommandLayout.BrandGlyphPadCanvas(title);
            var x = _leftPad + 12f;
            AnchorLeft(_brandLead, x, leadWidth, _topPad);
            AnchorLeft(_brandTail, x + leadWidth, tailWidth + glyphPad, _topPad);
            var brandEnd = x + leadWidth + tailWidth + glyphPad;

            var scale = Mathf.Max(0.01f, _scale);
            var header = _metrics.Header;
            var typePixels = MapCommandLayout.MenuTypePixels(header.xMax, header.yMax);
            var label = _regionName ?? string.Empty;
            _regionLabel.text = label;
            // The map sizes the chip name as menu type, not body type (MapCommandShell.Place).
            _regionLabel.fontSize = MapCommandLayout.MenuCanvasSize(_screenWidth, _screenHeight, scale);
            var textWidth = Mathf.Max(typePixels * 2.4f, MapCommandLayout.TextWidth(label, typePixels)) / scale;
            var safeBand = header.height - Mathf.Max(0f, header.yMax - _safe.yMax);
            var visual = Mathf.Min(safeBand, Mathf.Max(MapCommandLayout.MinTouchPixels, _metrics.FontPixels * 1.15f));
            if (visual < 28f)
                visual = Mathf.Max(28f, safeBand);
            var touch = MapCommandLayout.TouchPixels(_screenWidth, _screenHeight);
            var hitScreen = Mathf.Min(safeBand, Mathf.Max(visual, touch));
            var icon = Mathf.Clamp(visual * 0.42f, 16f, 22f) / scale;
            var chevron = Mathf.Clamp(visual * 0.28f, 12f, 16f) / scale;
            var gap = MapCommandLayout.BrandChipGapCanvas(title);
            var room = header.width / scale - brandEnd - gap - 8f;
            var width = 10f + icon + 6f + textWidth + 6f + chevron + 10f;
            if (width * scale < touch)
                width = touch / scale;
            if (width > room)
                width = Mathf.Max(72f, room);

            var chip = (RectTransform)_regionChip.transform;
            chip.anchorMin = Vector2.zero;
            chip.anchorMax = Vector2.zero;
            chip.pivot = Vector2.zero;
            chip.sizeDelta = new Vector2(width, hitScreen / scale);
            chip.anchoredPosition = new Vector2(brandEnd + gap, (safeBand - hitScreen) * 0.5f / scale);
            _regionFace.sizeDelta = new Vector2(width, visual / scale);
            _regionFace.anchoredPosition = Vector2.zero;
            _regionGlyph.sizeDelta = new Vector2(icon, icon);
            _regionGlyph.anchoredPosition = new Vector2(10f, 0f);
            _regionChevron.sizeDelta = new Vector2(chevron, chevron);
            _regionChevron.anchoredPosition = new Vector2(-10f, 0f);
            var nameRect = _regionLabel.rectTransform;
            nameRect.offsetMin = new Vector2(10f + icon + 6f, 0f);
            nameRect.offsetMax = new Vector2(-(10f + chevron + 4f), 0f);

            // Like the map: a name wider than its room is shortened so it never covers the chevron.
            var budget = width - (10f + icon + 6f) - (10f + chevron + 4f);
            if (MapCommandLayout.TextWidth(label, _regionLabel.fontSize) > budget + 1f)
                _regionLabel.text = MapManagementLayout.ClipLine(_regionLabel, label, budget);
        }

        static void AnchorLeft(Text text, float x, float width, float topInset)
        {
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, -topInset);
            rect.anchoredPosition = new Vector2(x, -topInset * 0.5f);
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
            _subscribed = true;
        }

        public void Unsubscribe()
        {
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
