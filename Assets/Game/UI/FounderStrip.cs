using LogistiCore.Localization;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// "Did you play the first game?" with the painted Founder badge (2 Jan 2027, phone notes 1.2): one line over the sign-in buttons
    /// that tells a player of the first game where the reward is. A guest's company is made without it, so it must be seen
    /// before "Continue as guest". It promises nothing to a new player and shows no amount (those are the server's).
    /// </summary>
    internal sealed class FounderStrip
    {
        const float Pad = 8f;
        const float Badge = 40f;
        const float Least = Badge + Pad;

        readonly Text _ask;
        readonly Text _waits;
        readonly Image _badge;
        readonly float _unit;

        public RectTransform Root { get; }
        public string AskText => _ask.text;
        public string WaitsText => _waits.text;

        public FounderStrip(Transform parent, float unit)
        {
            _unit = unit;
            var ground = Color.Lerp(OverlayWidgets.OpaqueCard, MapHudPalette.Amber, 0.14f);
            var plate = UiGlass.Plate(parent, "FounderStrip", ground, UiMetrics.RadiusCard, unit, false);
            Root = plate.rectTransform;
            UiGlass.Outline(Root, Color.Lerp(OverlayWidgets.OpaqueCard, MapHudPalette.Amber, 0.42f), UiMetrics.RadiusCard, UiMetrics.LineWidth, unit);
            _badge = OverlayWidgets.Image(Root, "Badge", Color.white, false, false);
            _badge.sprite = UiPictures.Get(UiPictures.FounderBadge);
            _badge.enabled = _badge.sprite != null;
            _badge.preserveAspect = true;
            _ask = Words("Ask", UiType.CardTitleStrong);
            _waits = Words("Waits", UiType.Secondary);
            _waits.color = MapHudPalette.Amber;
        }

        Text Words(string name, UiTextStyle style)
        {
            var text = UiGlass.Label(Root, name, style, _unit);
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public void Write()
        {
            _ask.text = FacilityHud.Lookup(ShellContent.Table, ShellContent.FounderAsk);
            _waits.text = FacilityHud.Lookup(ShellContent.Table, ShellContent.FounderWaits);
        }

        /// <summary>Places the strip, as tall as its words; returns where it ends.</summary>
        public float Place(float x, float y, float width)
        {
            var left = Pad + Badge + Pad;
            var words = width - left - Pad;
            var ask = Tall(_ask, words);
            var waits = Tall(_waits, words);
            var height = Mathf.Max(Least, ask + 1f + waits + Pad * 1.5f);
            MapPackWidgets.Put(Root, x, y, width, height, _unit);
            MapPackWidgets.Put(_badge.rectTransform, Pad, (height - Badge) * 0.5f, Badge, Badge, _unit);
            var top = (height - ask - 1f - waits) * 0.5f;
            MapPackWidgets.Put(_ask.rectTransform, left, top, words, ask, _unit);
            MapPackWidgets.Put(_waits.rectTransform, left, top + ask + 1f, words, waits, _unit);
            return y + height;
        }

        float Tall(Text text, float width)
        {
            MapPackWidgets.Put(text.rectTransform, 0f, 0f, width, 16f, _unit);
            return Mathf.Ceil(text.preferredHeight / _unit);
        }
    }
}
