using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// A card of the Facility panel with a painted picture at one side that fades into the card: a structure's at the left,
    /// a role's along the top. What the card says is put on <see cref="Rect"/>, measured in design points from the card's
    /// upper left (<see cref="Put"/>).
    /// </summary>
    internal sealed class FacilityPictureCard
    {
        /// <summary>A picture of something not open yet is a little darker; it still shows what is waited for.</summary>
        static readonly Color Closed = new Color(0.60f, 0.64f, 0.70f, 1f);

        readonly float _unit;
        readonly RectTransform _window;
        readonly RawImage _picture;
        readonly Image _fade;
        readonly UiVerticalGradient _gradient;
        readonly Image _icon;
        readonly Image _wanted;
        string _shown;
        Vector2 _box;
        bool _sideways;

        public RectTransform Rect { get; }
        public bool HasPicture => _picture.texture != null;

        /// <summary>Whether the card has the cyan frame of the one the player is pointed to.</summary>
        public bool Wanted
        {
            get => _wanted.enabled;
            set => _wanted.enabled = value;
        }

        public FacilityPictureCard(Transform parent, string name, float unit)
        {
            _unit = unit;
            Rect = OverlayWidgets.Node(parent, name);
            var ground = UiGlass.Plate(Rect, "Fill", MapHudPalette.CardTone, UiMetrics.RadiusCard, unit, false);
            ground.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _window = ground.rectTransform;
            var item = new GameObject("Picture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            ShellWidgets.Mark(item);
            item.transform.SetParent(_window, false);
            _picture = item.GetComponent<RawImage>();
            _picture.raycastTarget = false;
            _picture.enabled = false;
            _fade = OverlayWidgets.Image(_window, "Fade", Color.white, false, false);
            _gradient = _fade.gameObject.AddComponent<UiVerticalGradient>();
            _fade.enabled = false;
            _icon = UiGlass.Icon(_window, "Icon", UiIcons.Warehouse, UiMetrics.IconTitle, MapHudPalette.InkMuted, unit);
            _icon.enabled = false;
            UiGlass.Outline(Rect, MapHudPalette.LineQuiet, UiMetrics.RadiusCard, UiMetrics.LineWidth, unit);
            _wanted = UiGlass.Outline(Rect, MapHudPalette.Cyan, UiMetrics.RadiusCard, UiMetrics.LineSelected, unit);
            _wanted.name = "Wanted";
            _wanted.enabled = false;
        }

        /// <summary>Where the picture lies: a box from the card's upper left, fading away from <paramref name="from"/> (0–1) of its way.</summary>
        public void Layout(float width, float height, bool sideways, float from)
        {
            _box = new Vector2(width, height);
            _sideways = sideways;
            var clear = MapHudPalette.CardTone;
            clear.a = 0f;
            Put(_picture.rectTransform, 0f, 0f, width, height);
            if (sideways)
            {
                Put(_fade.rectTransform, width * from, 0f, width * (1f - from) + 0.5f, height);
                _gradient.SetSideways(clear, MapHudPalette.CardTone);
            }
            else
            {
                Put(_fade.rectTransform, 0f, height * from, width, height * (1f - from) + 0.5f);
                _gradient.Set(clear, MapHudPalette.CardTone);
            }

            Crop();
        }

        /// <summary>The picture (<see cref="FacilityPictures"/>), or the icon while there is none.</summary>
        public void Show(string picture, string icon, bool open)
        {
            if (_shown != picture)
            {
                _shown = picture;
                _picture.texture = FacilityPictures.Get(picture);
                Crop();
            }

            var has = _picture.texture != null;
            _picture.enabled = has;
            _picture.color = open ? Color.white : Closed;
            _fade.enabled = has;
            _icon.sprite = has ? null : UiIcons.Get(icon);
            _icon.enabled = _icon.sprite != null;
        }

        /// <summary>Fills the box without stretching: what does not fit is cut evenly at both sides.</summary>
        void Crop()
        {
            var size = UiMetrics.IconTitle;
            Put(_icon.rectTransform, _sideways ? (_box.x - size) * 0.5f : UiMetrics.Edge, _sideways ? (_box.y - size) * 0.5f : UiMetrics.Edge, size, size);
            var texture = _picture.texture;
            if (texture == null || _box.x <= 0f || _box.y <= 0f)
                return;
            var slot = _box.x / _box.y;
            var shape = texture.width / (float)texture.height;
            _picture.uvRect = slot < shape
                ? new Rect((1f - slot / shape) * 0.5f, 0f, slot / shape, 1f)
                : new Rect(0f, (1f - shape / slot) * 0.5f, 1f, shape / slot);
        }

        void Put(RectTransform rect, float x, float y, float width, float height)
        {
            MapPackWidgets.Put(rect, x, y, width, height, _unit);
        }

        /// <summary>
        /// Puts something on a card <paramref name="card"/> units high: <paramref name="x"/> and <paramref name="y"/> points from
        /// its upper left. Anchored at the lower left, like every placed rect of these panels.
        /// </summary>
        public static void Put(RectTransform rect, float card, float x, float y, float width, float height, float unit)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x * unit, card - (y + height) * unit);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, width) * unit, Mathf.Max(0f, height) * unit);
        }

        /// <summary>A small dark plate that keeps words readable on a picture.</summary>
        public static Image Plate(Transform parent, string name, float unit)
        {
            var color = MapHudPalette.Glass;
            color.a = 0.84f;
            var plate = OverlayWidgets.Image(parent, name, color, false, false);
            UiShapes.Round(plate, UiShapes.Fill(), UiMetrics.RadiusBadge * unit);
            return plate;
        }
    }
}
