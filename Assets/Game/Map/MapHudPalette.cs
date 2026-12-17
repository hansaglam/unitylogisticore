using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// Shared colors for the map shell. Cyan stays on the brand, the active control,
    /// and small rules. Panels stay dark and translucent so the map remains the hero.
    /// </summary>
    public static class MapHudPalette
    {
        public const string Brand = "LOGISTICORE";

        public static readonly Color Panel = new Color(0.027f, 0.055f, 0.094f, 0.94f);
        public static readonly Color Card = new Color(0.035f, 0.067f, 0.110f, 0.86f);
        public static readonly Color Chip = new Color(0.027f, 0.055f, 0.094f, 0.82f);
        public static readonly Color Button = new Color(0.045f, 0.086f, 0.125f, 0.82f);
        public static readonly Color ButtonActive = new Color(0.070f, 0.155f, 0.190f, 0.96f);
        public static readonly Color Text = new Color(0.910f, 0.949f, 0.973f, 1f);
        public static readonly Color TextMuted = new Color(0.620f, 0.725f, 0.780f, 1f);
        public static readonly Color Accent = new Color(0.470f, 0.760f, 0.835f, 1f);
        public static readonly Color AccentQuiet = new Color(0.470f, 0.760f, 0.835f, 0.55f);
        public static readonly Color Rule = new Color(0.470f, 0.760f, 0.835f, 0.40f);
        public static readonly Color Pressed = new Color(0.78f, 0.88f, 0.92f, 1f);
        public static readonly Color Highlighted = new Color(0.88f, 0.93f, 0.95f, 1f);

        // The "serin cam" palette of the art direction guide (docs/design/ui-gorsel-cila/gorsel-kimlik.md,
        // approved 16 Dec). The colours above are the old look; each screen moves to the ones below in its own
        // step, and the old ones go when the last screen has moved.
        //
        // Translucency: the guide's percentages are how a surface looks in the approved drawings, where colours
        // mix as drawn. The game renders in linear colour space, where the same number mixes differently: dark
        // glass at 80 % would let half the map through and a light line at 22 % would be three times too bright.
        // So each translucent colour carries the alpha that gives the guide's look over the surface it sits on
        // (LinearAlpha); the guide's own numbers are the ...Alpha constants.

        public const float GlassAlpha = 0.80f;
        public const float CardGlassAlpha = 0.72f;
        public const float WellAlpha = 0.62f;
        public const float LineAlpha = 0.22f;
        public const float LineQuietAlpha = 0.13f;
        public const float TopLightAlpha = 0.07f;
        public const float ShadowAlpha = 0.50f;
        public const float VeilAlpha = 0.45f;
        public const float AmberShineAlpha = 0.55f;
        public const float WarnLineAlpha = 0.42f;

        /// <summary>A bright stretch of the map. Glass is tuned over it, so text on a panel stays readable there too.</summary>
        public static readonly Color MapLight = Rgb(0x5A7882);

        /// <summary>The map's middle tone at the opening zoom.</summary>
        public static readonly Color MapTone = Rgb(0x2E4656);

        /// <summary>What a glass panel looks like over the map, and a card on that panel: the surfaces the inner layers sit on.</summary>
        public static readonly Color GlassTone = Rgb(0x14222F);
        public static readonly Color CardTone = Rgb(0x1A2B3B);

        /// <summary>Screen ground outside the map.</summary>
        public static readonly Color Ground = Rgb(0x0B1622);

        /// <summary>Floating panel, top chips, tab bar. Never looks more see-through than 80 %: the map shows through it.</summary>
        public static readonly Color Glass = Tuned(0x0D1926, GlassAlpha, MapLight);

        /// <summary>Card, secondary button and icon button, one tone lighter than the panel.</summary>
        public static readonly Color CardGlass = Tuned(0x1C2E40, CardGlassAlpha, GlassTone);

        /// <summary>Badge, segment and icon well.</summary>
        public static readonly Color Well = Tuned(0x050C14, WellAlpha, GlassTone);

        public static readonly Color Line = Tuned(0x96CDEB, LineAlpha, GlassTone);
        public static readonly Color LineQuiet = Tuned(0x96CDEB, LineQuietAlpha, CardTone);

        /// <summary>The 1 pt light along a panel's top edge.</summary>
        public static readonly Color TopLight = Tuned(0xFFFFFF, TopLightAlpha, GlassTone);
        public static readonly Color Shadow = Tuned(0x02060C, ShadowAlpha, MapTone);

        /// <summary>
        /// The light veil a tab tap lays over the screen it is leaving, while the next screen loads: the screen
        /// ground, see-through enough that the old screen still reads under it.
        /// </summary>
        public static readonly Color Veil = Tuned(0x0B1622, VeilAlpha, MapTone);

        public static readonly Color Ink = Rgb(0xF2F7FB);
        public static readonly Color InkSecondary = Rgb(0xB4C6D4);
        public static readonly Color InkMuted = Rgb(0x8499AB);

        /// <summary>"Selected and live": selected city, card and tab, the route, a link. Never plain text or frames.</summary>
        public static readonly Color Cyan = Rgb(0x5CD6F2);

        /// <summary>The ground and the line of what is selected on glass: the tab you are on, the level disc.</summary>
        public const float CyanFillAlpha = 0.13f;
        public const float CyanLineAlpha = 0.30f;
        public static readonly Color CyanFill = Tuned(0x5CD6F2, CyanFillAlpha, GlassTone);
        public static readonly Color CyanLine = Tuned(0x5CD6F2, CyanLineAlpha, GlassTone);

        /// <summary>Only the reward amount and the primary button.</summary>
        public static readonly Color Amber = Rgb(0xFFB347);
        public static readonly Color AmberTop = Rgb(0xFFC56B);
        public static readonly Color AmberBottom = Rgb(0xF5953F);
        public static readonly Color AmberEdge = Rgb(0xA9501D);
        public static readonly Color AmberInk = Rgb(0x2A1608);

        /// <summary>The light along the primary button's top edge, and its duller face while a command is sent.</summary>
        public static readonly Color AmberShine = Tuned(0xFFFFFF, AmberShineAlpha, AmberTop);
        public static readonly Color AmberBusyTop = Rgb(0xE2B470);
        public static readonly Color AmberBusyBottom = Rgb(0xCF8A4A);

        /// <summary>Cold cargo.</summary>
        public static readonly Color Ice = Rgb(0xCFEFFF);

        /// <summary>Warning pink: errors, "no connection", the Demo mark. Always with text or an icon.</summary>
        public static readonly Color Warn = Rgb(0xF2A0B4);

        /// <summary>The line of a secondary button that cannot be undone ("Kalıcı olarak sil").</summary>
        public static readonly Color WarnLine = Tuned(0xF2A0B4, WarnLineAlpha, CardTone);

        /// <summary>
        /// The alpha that makes <paramref name="color"/> over <paramref name="backdrop"/> look, in this game's
        /// linear colour space, the way <paramref name="designAlpha"/> looks in a drawing. Matches brightness;
        /// pure arithmetic, no engine state.
        /// </summary>
        public static float LinearAlpha(Color color, float designAlpha, Color backdrop)
        {
            var from = Luminance(backdrop);
            var to = Luminance(color);
            if (Mathf.Abs(to - from) < 1e-5f)
                return designAlpha;
            var drawn = new Color(
                Mathf.Lerp(backdrop.r, color.r, designAlpha),
                Mathf.Lerp(backdrop.g, color.g, designAlpha),
                Mathf.Lerp(backdrop.b, color.b, designAlpha),
                1f);
            return Mathf.Clamp01((Luminance(drawn) - from) / (to - from));
        }

        static float Luminance(Color color)
        {
            return 0.2126f * Mathf.GammaToLinearSpace(color.r)
                + 0.7152f * Mathf.GammaToLinearSpace(color.g)
                + 0.0722f * Mathf.GammaToLinearSpace(color.b);
        }

        static Color Tuned(int hex, float designAlpha, Color backdrop)
        {
            var color = Rgb(hex);
            color.a = LinearAlpha(color, designAlpha, backdrop);
            return color;
        }

        static Color Rgb(int hex, float alpha = 1f)
        {
            return new Color(((hex >> 16) & 0xFF) / 255f, ((hex >> 8) & 0xFF) / 255f, (hex & 0xFF) / 255f, alpha);
        }
    }
}
