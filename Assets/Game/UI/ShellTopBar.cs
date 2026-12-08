using System;
using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Top bar for the screens outside the map (Home, Company). It hosts the same
    /// <see cref="MapTopHud"/> clusters as the map header — level and XP, LGC, the Altın slot with
    /// its "+" button, notifications, settings — on a strip with the map header's height.
    /// Owned by its shell; nothing here is written into a scene.
    /// </summary>
    public sealed class ShellTopBar
    {
        public const string ObjectName = "ShellTopBar";

        static readonly Color Surface = new Color(0.016f, 0.036f, 0.062f, 1f);

        readonly string[] _keys =
        {
            OpsContent.HudLevel,
            OpsContent.HudXp,
            OpsContent.HudLoading,
            OpsContent.HudUnavailable,
            OpsContent.HudReputation,
            OpsContent.HudGold
        };

        readonly string[] _copy = new string[6];
        readonly LocalizedString[] _sources = new LocalizedString[6];
        readonly UnityEngine.Localization.LocalizedString.ChangeHandler[] _handlers =
            new UnityEngine.Localization.LocalizedString.ChangeHandler[6];

        RectTransform _header;
        MapTopHud _hud;
        MapCommandLayout.Metrics _metrics;
        float _scale = 1f;
        float _leftPad;
        float _rightPad;
        float _topPad;
        bool _subscribed;
        bool _placed;

        public RectTransform Header => _header;
        public MapTopHud Hud => _hud;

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

        public void Apply(float screenWidth, float screenHeight, Rect safeArea)
        {
            if (_header == null)
                return;

            var safe = safeArea.width < 1f || safeArea.height < 1f
                ? new Rect(0f, 0f, Mathf.Max(1f, screenWidth), Mathf.Max(1f, screenHeight))
                : safeArea;
            _metrics = MapCommandLayout.Evaluate(screenWidth, screenHeight, safe, false);
            _scale = MapHudLayout.CanvasScale(screenWidth, screenHeight);
            if (_scale < 0.0001f)
                _scale = 1f;

            var header = _metrics.Header;
            _header.anchoredPosition = new Vector2(header.x / _scale, header.y / _scale);
            _header.sizeDelta = new Vector2(header.width / _scale, header.height / _scale);
            _leftPad = Mathf.Max(0f, safe.xMin) / _scale;
            _rightPad = Mathf.Max(0f, screenWidth - safe.xMax) / _scale;
            _topPad = Mathf.Max(0f, screenHeight - safe.yMax) / _scale;
            _placed = true;
            Present();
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
            _hud.Present();
        }

        void Layout()
        {
            if (!_placed || _hud == null || _header == null)
                return;

            _hud.Layout(_header, null, _leftPad, _rightPad, _topPad, _metrics, _scale, 8f);
        }
    }
}
