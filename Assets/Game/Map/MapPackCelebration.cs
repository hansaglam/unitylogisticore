using System;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>What a purchase brought, as claimStorePurchase answered it; display only.</summary>
    public sealed class MapPackGrant
    {
        /// <summary>"" for an Altın product.</summary>
        public string PackId = "";
        public int OpenedCities;

        /// <summary>The cities it opened, for "See on the map".</summary>
        public string[] OpenedCityIds = new string[0];
        public string LgcMinor = "0";
        public int Gold;
        public bool HasBadge;

        /// <summary>The player bought or restored it just now; otherwise the store delivered it later and the moment waits for a calm screen.</summary>
        public bool Asked;
    }

    /// <summary>
    /// The moment after a purchase: the pack's picture (or the Altın pile), its name, and what came in as tiles that land one
    /// after another over a short confetti. Under two seconds; a tap ends the motion, never the window. On closing, the
    /// LGC and the Altın fly to the top bar (<see cref="RewardFly"/>). Effects quality Low shows it still. It is built when
    /// it opens and moves without allocating.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapPackCelebration : MonoBehaviour
    {
        public const string ObjectName = "PackCelebration";
        public const float TileDelay = 0.3f;
        public const float TileStagger = 0.13f;
        public const float TileSeconds = 0.34f;
        const float Width = 520f;
        const float Pad = 14f;
        const int MaxTiles = 4;

        readonly RectTransform[] _tiles = new RectTransform[MaxTiles];
        MapPackGrant _grant;
        Action _onMap;
        UiCelebration _confetti;
        FacilityEffectsSettings _effects;
        RectTransform _window;
        Text _title;
        Button _close;
        Button _map;
        int _count;
        float _time;
        bool _moving;

        static MapPackCelebration _shown;

        /// <summary>Test seam: the Effects quality (the game: Settings → Effects).</summary>
        internal static Func<FacilityEffectsQuality> Quality;

        public static bool AnyOpen => _shown != null && _shown.gameObject.activeInHierarchy;

        public bool Moving => _moving;
        public int TileCount => _count;
        internal RectTransform Window => _window;
        internal Text Title => _title;
        internal Button CloseButton => _close;
        internal Button MapButton => _map;
        internal RectTransform Tile(int index) => _tiles[index];

        /// <summary>Opens over everything on the canvas of <paramref name="anchor"/>; <paramref name="onMap"/> shows the new cities.</summary>
        public static MapPackCelebration Open(Transform anchor, MapPackGrant grant, MapPackShopSnapshot shop, float screenWidth, float screenHeight, Action onMap = null)
        {
            if (anchor == null || grant == null)
                return null;
            var canvas = anchor.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform : anchor.root;
            var old = root.Find(ObjectName);
            if (old != null)
                Discard(old.gameObject);
            var item = new GameObject(ObjectName, typeof(RectTransform));
            ShellWidgets.Mark(item);
            item.transform.SetParent(root, false);
            OverlayWidgets.Stretch((RectTransform)item.transform);
            var moment = item.AddComponent<MapPackCelebration>();
            moment._grant = grant;
            moment._onMap = onMap;
            moment.Build(shop, screenWidth, screenHeight);
            moment.Begin();
            _shown = moment;
            return moment;
        }

        void Build(MapPackShopSnapshot shop, float screenWidth, float screenHeight)
        {
            var root = (RectTransform)transform;
            var unit = Mathf.Max(0.01f, UiScale.Unit(screenHeight, Mathf.Max(0.0001f, MapHudLayout.CanvasScale(screenWidth, screenHeight))));
            var veil = OverlayWidgets.Image(root, "Veil", OverlayWidgets.PanelBackdrop, false, true);
            OverlayWidgets.Stretch(veil.rectTransform);
            var skip = veil.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(Finish);
            var safe = OverlayWidgets.Node(root, "Safe");
            OverlayWidgets.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaRect>();
            var pack = _grant.PackId.Length > 0;
            var hostW = safe.rect.width / unit;
            var hostH = safe.rect.height / unit;
            var w = Mathf.Min(pack ? Width : 360f, hostW - UiMetrics.Edge * 2f);
            var h = Mathf.Min(pack ? 312f : 284f, hostH - UiMetrics.Edge * 2f);
            _window = UiGlass.Panel(safe, "Window", unit, out var fill);
            fill.color = MapPackWidgets.Base;
            fill.raycastTarget = true;
            MapPackWidgets.Put(_window, (hostW - w) * 0.5f, (hostH - h) * 0.5f, w, h, unit);
            // It grows from its middle.
            var middle = _window.anchoredPosition + new Vector2(w * 0.5f * unit, -h * 0.5f * unit);
            _window.pivot = new Vector2(0.5f, 0.5f);
            _window.anchoredPosition = middle;
            MapPanelCover.Mark(_window);

            const float tileH = 46f;
            var foot = 34f + tileH + 12f + UiMetrics.PrimaryHeight + Pad;
            var pictureH = h - foot;
            var frame = MapPackWidgets.Window(_window, "PictureWindow", 1f, 1f, w - 2f, h - 2f, UiMetrics.RadiusPanel - 1f, MapPackWidgets.Base, unit);
            if (pack)
            {
                MapPackWidgets.Scene(frame, _grant.PackId, w - 2f, pictureH - 8f, h - 2f, 0.5f, unit);
            }
            else
            {
                var pileH = pictureH - 6f;
                MapPackWidgets.Picture(frame, "Pile", MapPackPictures.Pile(_grant.Gold), (w - 2f - pileH * 1.5f) * 0.5f, 6f, pileH * 1.5f, pileH, 0.5f, 0.5f, unit);
            }

            _title = UiGlass.Label(_window, "Title", new UiTextStyle(22f, 26f, true, MapHudPalette.Amber), unit);
            _title.alignment = TextAnchor.MiddleCenter;
            _title.text = pack ? MapPackCopy.Fill(OpsContent.StoreDonePack, MapPackCopy.Name(_grant.PackId)) : MapPackCopy.Line(OpsContent.StoreDoneGold);
            MapPackWidgets.Put(_title.rectTransform, Pad, pictureH + 2f, w - Pad * 2f, 28f, unit);
            Middle(_title.rectTransform);
            MapPackWidgets.FitLine(_title, 15f, unit);

            var texts = new string[MaxTiles];
            var icons = new string[MaxTiles];
            if (_grant.OpenedCities > 0)
                Add(texts, icons, MapPackCopy.Fill(_grant.OpenedCities == 1 ? OpsContent.StoreDoneCity : OpsContent.StoreDoneCities, MapPackCopy.Number(_grant.OpenedCities)), UiIcons.City);
            var lgc = MapPackCopy.Amounts(_grant.LgcMinor, 0, shop);
            if (lgc.Length > 0)
                Add(texts, icons, lgc, UiIcons.Wallet);
            if (_grant.Gold > 0)
                Add(texts, icons, MapPackCopy.Gold(_grant.Gold), null);
            if (_grant.HasBadge)
                Add(texts, icons, MapPackCopy.Line(OpsContent.StoreBadge), UiIcons.SpeedPremium);
            const float gap = 8f;
            var columns = Mathf.Max(1, _count);
            var tileW = Mathf.Min(190f, (w - Pad * 2f - gap * (columns - 1)) / columns);
            var x = (w - tileW * columns - gap * (columns - 1)) * 0.5f;
            var y = pictureH + 34f;
            for (var i = 0; i < _count; i++)
                Tile(i, texts[i], icons[i], x + i * (tileW + gap), y, tileW, tileH, unit);

            var by = h - Pad - UiMetrics.PrimaryHeight;
            var cities = _grant.OpenedCities > 0 && _onMap != null;
            var buttonW = cities ? (w - Pad * 2f - 10f) * 0.5f : Mathf.Min(220f, w - Pad * 2f);
            _close = cities ? UiButtons.Secondary(_window, "Close", unit) : UiButtons.Primary(_window, "Close", unit);
            _close.onClick.AddListener(Close);
            if (cities)
            {
                MapPackWidgets.Put((RectTransform)_close.transform, Pad, by + (UiMetrics.PrimaryFace - UiMetrics.SecondaryHeight) * 0.5f, buttonW, UiMetrics.SecondaryHeight, unit);
                _map = UiButtons.Primary(_window, "ShowOnMap", unit);
                _map.onClick.AddListener(ShowOnMap);
                MapPackWidgets.Put((RectTransform)_map.transform, Pad + buttonW + 10f, by, buttonW, UiMetrics.PrimaryHeight, unit);
                _map.GetComponent<UiButtonFace>().FitTouch();
                Face(_map, OpsContent.StoreDoneMap, unit);
            }
            else
            {
                MapPackWidgets.Put((RectTransform)_close.transform, (w - buttonW) * 0.5f, by, buttonW, UiMetrics.PrimaryHeight, unit);
            }

            _close.GetComponent<UiButtonFace>().FitTouch();
            // The label is fitted to the button's placed width.
            Face(_close, OpsContent.CityUnlockOk, unit);
            _confetti = UiCelebration.Attach(safe);
        }

        static void Face(Button button, string key, float unit)
        {
            var label = button.GetComponent<UiButtonFace>().Label;
            label.text = MapPackCopy.Line(key);
            MapPackWidgets.FitLine(label, UiType.MinPoints, unit);
        }

        void Add(string[] texts, string[] icons, string text, string icon)
        {
            texts[_count] = text;
            icons[_count++] = icon;
        }

        void Tile(int index, string text, string icon, float x, float y, float w, float h, float unit)
        {
            var tile = UiGlass.Card(_window, "Tile" + index, unit, out var fill);
            fill.color = new Color(MapHudPalette.Ground.r, MapHudPalette.Ground.g, MapHudPalette.Ground.b, 0.72f);
            MapPackWidgets.Put(tile, x, y, w, h, unit);
            Middle(tile);
            const float size = 22f;
            var style = new UiTextStyle(16f, 20f, true, MapHudPalette.Ink);
            var label = UiGlass.Label(tile, "Text", style, unit);
            label.text = text;
            MapPackWidgets.Put(label.rectTransform, 0f, 0f, w - size - 20f, h, unit);
            MapPackWidgets.FitLine(label, UiType.MinPoints, unit);
            var textW = MapTextFit.Width(label, label.text) / unit + 1f;
            var from = (w - size - 6f - textW) * 0.5f;
            if (icon == null)
            {
                MapPackWidgets.Gold(tile, "Icon", from, (h - size) * 0.5f, size, unit);
            }
            else
            {
                var image = UiGlass.Icon(tile, "Icon", icon, size, MapHudPalette.Cyan, unit);
                MapPackWidgets.Put(image.rectTransform, from, (h - size) * 0.5f, size, size, unit);
            }

            MapPackWidgets.Put(label.rectTransform, from + size + 6f, 0f, textW, h, unit);
            _tiles[index] = tile;
        }

        /// <summary>The same place, turned round its middle.</summary>
        static void Middle(RectTransform rect)
        {
            var size = rect.sizeDelta;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition += new Vector2(size.x * 0.5f, -size.y * 0.5f);
        }

        void Begin()
        {
            transform.SetAsLastSibling();
            var quality = Quality != null ? Quality() : UiFeel.Read(ref _effects);
            UiSoundPlayer.Play(this, UiSoundCue.LevelUp);
            UiSoundPlayer.Pulse(this, UiHapticMoment.LevelUp);
            if (!UiFeel.Celebration(quality))
                return;
            _confetti.Play(_window, _title.rectTransform, quality);
            _time = 0f;
            _moving = true;
            Pose();
        }

        void Update()
        {
            if (_moving)
                Step(Time.unscaledDeltaTime);
        }

        internal void Step(float seconds)
        {
            if (!_moving)
                return;
            // A long first frame does not swallow the entrance.
            _time += Mathf.Min(seconds, 0.05f);
            Pose();
            if (_time >= TileDelay + TileStagger * (_count - 1) + TileSeconds)
                _moving = false;
        }

        void Pose()
        {
            var open = 0.92f + 0.08f * UiFeel.EaseOutBack(Mathf.Clamp01(_time / 0.3f));
            _window.localScale = new Vector3(open, open, 1f);
            for (var i = 0; i < _count; i++)
            {
                var t = Mathf.Clamp01((_time - TileDelay - TileStagger * i) / TileSeconds);
                var s = t <= 0f ? 0f : UiFeel.EaseOutBack(t);
                _tiles[i].localScale = new Vector3(s, s, 1f);
            }
        }

        /// <summary>A tap beside the window: everything in its place at once.</summary>
        public void Finish()
        {
            _moving = false;
            _window.localScale = Vector3.one;
            for (var i = 0; i < _count; i++)
                _tiles[i].localScale = Vector3.one;
            _confetti.Stop();
        }

        public void Close()
        {
            Finish();
            var fly = Application.isPlaying ? RewardFly.For(this) : null;
            if (fly != null)
                fly.Launch(_window, _grant.LgcMinor != "0", false, _grant.Gold > 0);
            Discard(gameObject);
        }

        void ShowOnMap()
        {
            var go = _onMap;
            Close();
            go?.Invoke();
        }

        static void Discard(GameObject item)
        {
            item.SetActive(false);
            item.transform.SetParent(null, false);
            if (Application.isPlaying)
                Destroy(item);
            else
                DestroyImmediate(item);
        }
    }
}
