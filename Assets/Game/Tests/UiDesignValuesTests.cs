using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The shared design values of the art direction guide (docs/design/ui-gorsel-cila/gorsel-kimlik.md,
    /// approved 16 Dec). A value changes here only together with the guide.
    /// </summary>
    public sealed class UiDesignValuesTests
    {
        static void AssertColor(int rgb, float alpha, Color actual, string name)
        {
            var got = (Color32)actual;
            Assert.AreEqual((rgb >> 16) & 0xFF, got.r, name + " red");
            Assert.AreEqual((rgb >> 8) & 0xFF, got.g, name + " green");
            Assert.AreEqual(rgb & 0xFF, got.b, name + " blue");
            Assert.AreEqual(alpha, actual.a, 0.001f, name + " alpha");
        }

        static void AssertStyle(UiTextStyle style, float size, float line, bool semiBold, Color color, string name)
        {
            Assert.AreEqual(size, style.Size, name + " size");
            Assert.AreEqual(line, style.Line, name + " line height");
            Assert.AreEqual(semiBold, style.SemiBold, name + " weight");
            Assert.AreEqual(color, style.Color, name + " colour");
        }

        /// <summary>
        /// A translucent colour: the guide's RGB, and an alpha that over <paramref name="backdrop"/> gives, in
        /// the game's linear colour space, the look the guide's percentage has in the approved drawings.
        /// </summary>
        static void AssertLooksLike(int rgb, float designAlpha, Color backdrop, Color actual, string name)
        {
            AssertColor(rgb, actual.a, actual, name);
            var drawn = Color.Lerp(backdrop, new Color(actual.r, actual.g, actual.b, 1f), designAlpha);
            var shown = new Color(Shown(actual.r, backdrop.r, actual.a), Shown(actual.g, backdrop.g, actual.a), Shown(actual.b, backdrop.b, actual.a));
            Assert.AreEqual(Brightness(drawn), Brightness(shown), 1.5f / 255f, name + " brightness over its backdrop");
            Assert.AreEqual(drawn.r, shown.r, 12f / 255f, name + " red over its backdrop");
            Assert.AreEqual(drawn.g, shown.g, 12f / 255f, name + " green over its backdrop");
            Assert.AreEqual(drawn.b, shown.b, 12f / 255f, name + " blue over its backdrop");
        }

        /// <summary>One channel of a colour mixed over a backdrop the way a linear-space frame buffer mixes it.</summary>
        static float Shown(float color, float backdrop, float alpha)
        {
            return Mathf.LinearToGammaSpace(Mathf.Lerp(Mathf.GammaToLinearSpace(backdrop), Mathf.GammaToLinearSpace(color), alpha));
        }

        static float Brightness(Color color)
        {
            return Mathf.LinearToGammaSpace(
                0.2126f * Mathf.GammaToLinearSpace(color.r) + 0.7152f * Mathf.GammaToLinearSpace(color.g) + 0.0722f * Mathf.GammaToLinearSpace(color.b));
        }

        [Test]
        public void Palette_MatchesTheGuide()
        {
            AssertColor(0x0B1622, 1f, MapHudPalette.Ground, "Ground");
            AssertColor(0xF2F7FB, 1f, MapHudPalette.Ink, "Ink");
            AssertColor(0xB4C6D4, 1f, MapHudPalette.InkSecondary, "InkSecondary");
            AssertColor(0x8499AB, 1f, MapHudPalette.InkMuted, "InkMuted");
            AssertColor(0x5CD6F2, 1f, MapHudPalette.Cyan, "Cyan");
            AssertColor(0xFFB347, 1f, MapHudPalette.Amber, "Amber");
            AssertColor(0xFFC56B, 1f, MapHudPalette.AmberTop, "AmberTop");
            AssertColor(0xF5953F, 1f, MapHudPalette.AmberBottom, "AmberBottom");
            AssertColor(0xA9501D, 1f, MapHudPalette.AmberEdge, "AmberEdge");
            AssertColor(0x2A1608, 1f, MapHudPalette.AmberInk, "AmberInk");
            AssertColor(0xE2B470, 1f, MapHudPalette.AmberBusyTop, "AmberBusyTop");
            AssertColor(0xCF8A4A, 1f, MapHudPalette.AmberBusyBottom, "AmberBusyBottom");
            AssertColor(0xCFEFFF, 1f, MapHudPalette.Ice, "Ice");
            AssertColor(0xF2A0B4, 1f, MapHudPalette.Warn, "Warn");
        }

        [Test]
        public void Palette_TranslucentColours_CarryTheGuidesPercentages()
        {
            Assert.AreEqual(0.80f, MapHudPalette.GlassAlpha);
            Assert.AreEqual(0.72f, MapHudPalette.CardGlassAlpha);
            Assert.AreEqual(0.62f, MapHudPalette.WellAlpha);
            Assert.AreEqual(0.22f, MapHudPalette.LineAlpha);
            Assert.AreEqual(0.13f, MapHudPalette.LineQuietAlpha);
            Assert.AreEqual(0.07f, MapHudPalette.TopLightAlpha);
            Assert.AreEqual(0.50f, MapHudPalette.ShadowAlpha);
            Assert.AreEqual(0.55f, MapHudPalette.AmberShineAlpha);
            Assert.AreEqual(0.42f, MapHudPalette.WarnLineAlpha);
        }

        [Test]
        public void Palette_TranslucentColours_LookLikeTheGuideInLinearColourSpace()
        {
            Assert.AreEqual(ColorSpace.Linear, QualitySettings.activeColorSpace, "the alphas are tuned for linear colour space");
            AssertLooksLike(0x0D1926, MapHudPalette.GlassAlpha, MapHudPalette.MapLight, MapHudPalette.Glass, "Glass");
            AssertLooksLike(0x1C2E40, MapHudPalette.CardGlassAlpha, MapHudPalette.GlassTone, MapHudPalette.CardGlass, "CardGlass");
            AssertLooksLike(0x050C14, MapHudPalette.WellAlpha, MapHudPalette.GlassTone, MapHudPalette.Well, "Well");
            AssertLooksLike(0x96CDEB, MapHudPalette.LineAlpha, MapHudPalette.GlassTone, MapHudPalette.Line, "Line");
            AssertLooksLike(0x96CDEB, MapHudPalette.LineQuietAlpha, MapHudPalette.CardTone, MapHudPalette.LineQuiet, "LineQuiet");
            AssertLooksLike(0xFFFFFF, MapHudPalette.TopLightAlpha, MapHudPalette.GlassTone, MapHudPalette.TopLight, "TopLight");
            AssertLooksLike(0x02060C, MapHudPalette.ShadowAlpha, MapHudPalette.MapTone, MapHudPalette.Shadow, "Shadow");
            AssertLooksLike(0xFFFFFF, MapHudPalette.AmberShineAlpha, MapHudPalette.AmberTop, MapHudPalette.AmberShine, "AmberShine");
            AssertLooksLike(0xF2A0B4, MapHudPalette.WarnLineAlpha, MapHudPalette.CardTone, MapHudPalette.WarnLine, "WarnLine");

            // Dark glass needs more than its percentage, a light line far less; the plain number would be wrong both ways.
            Assert.Greater(MapHudPalette.Glass.a, 0.88f);
            Assert.Less(MapHudPalette.Line.a, 0.10f);
        }

        [Test]
        public void Palette_ReferenceTones_AreTheSurfacesTheLayersSitOn()
        {
            AssertColor(0x5A7882, 1f, MapHudPalette.MapLight, "MapLight");
            AssertColor(0x2E4656, 1f, MapHudPalette.MapTone, "MapTone");
            // A glass panel as drawn over the map's middle tone, and a card as drawn on that panel.
            var glass = Color.Lerp(MapHudPalette.MapTone, new Color(0x0D / 255f, 0x19 / 255f, 0x26 / 255f), MapHudPalette.GlassAlpha);
            Assert.AreEqual(glass.g, MapHudPalette.GlassTone.g, 1.5f / 255f);
            var card = Color.Lerp(MapHudPalette.GlassTone, new Color(0x1C / 255f, 0x2E / 255f, 0x40 / 255f), MapHudPalette.CardGlassAlpha);
            Assert.AreEqual(card.g, MapHudPalette.CardTone.g, 1.5f / 255f);
        }

        [Test]
        public void GlassPanel_NeverLooksMoreSeeThroughThanEightyPercent()
        {
            // The map shows through a panel; past 80 % the text on it stops being readable.
            Assert.GreaterOrEqual(MapHudPalette.GlassAlpha, 0.80f);
            Assert.GreaterOrEqual(MapHudPalette.Glass.a, MapHudPalette.GlassAlpha);
        }

        [Test]
        public void Scale_IsHeightOver390_AndNeverBelowOne()
        {
            Assert.AreEqual(390f, UiScale.DesignHeight);
            Assert.AreEqual(1f, UiScale.Factor(390f), 1e-4f);
            Assert.AreEqual(1.1026f, UiScale.Factor(430f), 1e-3f);
            Assert.AreEqual(2.7692f, UiScale.Factor(1080f), 1e-3f);
            Assert.AreEqual(3f, UiScale.Factor(1170f), 1e-4f);
            Assert.AreEqual(3.3846f, UiScale.Factor(1320f), 1e-3f);
            Assert.AreEqual(1f, UiScale.Factor(320f), "a small window keeps the design size");
            Assert.AreEqual(1f, UiScale.Factor(0f));
        }

        [Test]
        public void Scale_OnADevice_IsCappedByDensity()
        {
            // iPhone 13 class: 1170 px high at 460 dpi. The cap (1.25 × 460 / 160 = 3.59) is above 3: untouched.
            Assert.AreEqual(3f, UiScale.Factor(1170f, 460f), 1e-4f);
            // iPad Pro 12.9": 2048 px high at 264 dpi. 5.25 is capped to 1.25 × 264 / 160.
            Assert.AreEqual(2.0625f, UiScale.Factor(2048f, 264f), 1e-4f);
            // No density (the editor's Game view): no cap.
            Assert.AreEqual(UiScale.Factor(2048f), UiScale.Factor(2048f, 0f), 1e-4f);
            // A cap below 1 never shrinks the design.
            Assert.AreEqual(1f, UiScale.Factor(600f, 96f), 1e-4f);
        }

        [Test]
        public void Scale_Unit_TurnsPointsIntoCanvasUnits()
        {
            // 1080 px high with the shells' 1920×1080 reference: canvas scale 1, so a point is 2.77 units.
            Assert.AreEqual(2.7692f, UiScale.Unit(1080f, 1f), 1e-3f);
            // 844×390 with the same reference: canvas scale 0.398; a point is one pixel, 2.51 units.
            Assert.AreEqual(1f / 0.398f, UiScale.Unit(390f, 0.398f), 1e-3f);
            Assert.AreEqual(UiScale.Factor(390f), UiScale.Unit(390f, 0f), "a missing canvas scale counts as 1");
        }

        [Test]
        public void PanelWidth_Is35PercentOfTheScreen_AtMost360Points()
        {
            Assert.AreEqual(0.35f, UiMetrics.PanelWidthShare);
            Assert.AreEqual(360f, UiMetrics.PanelMaxWidth);
            Assert.AreEqual(295.4f, UiMetrics.PanelWidthPixels(844f, 1f), 0.01f);
            // 1920×1080: 672 px, which is the accepted 243 pt.
            Assert.AreEqual(672f, UiMetrics.PanelWidthPixels(1920f, UiScale.Factor(1080f)), 0.01f);
            Assert.AreEqual(242.7f, 672f / UiScale.Factor(1080f), 0.1f);
            // iPad Pro 12.9": 35 % would be 956 px; 360 pt at the capped scale is 742.5 px.
            Assert.AreEqual(742.5f, UiMetrics.PanelWidthPixels(2732f, 2.0625f), 0.01f);
        }

        [Test]
        public void TypeScale_MatchesScaleB()
        {
            var ink = MapHudPalette.Ink;
            var secondary = MapHudPalette.InkSecondary;
            var muted = MapHudPalette.InkMuted;
            AssertStyle(UiType.ScreenTitle, 22f, 26f, true, ink, "ScreenTitle");
            AssertStyle(UiType.CityName, 22f, 24f, true, ink, "CityName");
            AssertStyle(UiType.PanelTitle, 18f, 22f, true, ink, "PanelTitle");
            AssertStyle(UiType.Section, 13f, 16f, true, secondary, "Section");
            AssertStyle(UiType.Label, 12f, 14f, false, muted, "Label");
            AssertStyle(UiType.CardTitle, 15f, 18f, false, secondary, "CardTitle");
            AssertStyle(UiType.CardTitleStrong, 15f, 18f, true, ink, "CardTitleStrong");
            AssertStyle(UiType.Body, 14f, 17f, false, ink, "Body");
            AssertStyle(UiType.Secondary, 13f, 16f, false, secondary, "Secondary");
            AssertStyle(UiType.Badge, 12f, 18f, false, secondary, "Badge");
            AssertStyle(UiType.BadgeStrong, 12f, 18f, true, ink, "BadgeStrong");
            AssertStyle(UiType.Reward, 16f, 19f, true, MapHudPalette.Amber, "Reward");
            AssertStyle(UiType.Balance, 15f, 18f, true, ink, "Balance");
            AssertStyle(UiType.Duration, 13f, 16f, false, secondary, "Duration");
            AssertStyle(UiType.ButtonPrimary, 16f, 19f, true, MapHudPalette.AmberInk, "ButtonPrimary");
            AssertStyle(UiType.ButtonSecondary, 15f, 18f, true, ink, "ButtonSecondary");
            AssertStyle(UiType.Link, 14f, 17f, true, MapHudPalette.Cyan, "Link");
            AssertStyle(UiType.Tab, 12f, 14f, false, muted, "Tab");
            AssertStyle(UiType.TabSelected, 12f, 14f, true, ink, "TabSelected");
            AssertStyle(UiType.MapCity, 12f, 14f, false, ink, "MapCity");
            AssertStyle(UiType.MapCityStrong, 13f, 16f, true, ink, "MapCityStrong");
            AssertStyle(UiType.Reason, 12f, 14f, false, MapHudPalette.Warn, "Reason");
        }

        [Test]
        public void NoTextRole_IsBelowTwelvePoints_AndAmberTextIsOnlyTheReward()
        {
            Assert.AreEqual(12f, UiType.MinPoints);
            var all = UiType.All;
            Assert.AreEqual(22, all.Length);
            var amber = 0;
            for (var i = 0; i < all.Length; i++)
            {
                Assert.GreaterOrEqual(all[i].Size, UiType.MinPoints, "role " + i);
                Assert.GreaterOrEqual(all[i].Line, all[i].Size, "role " + i + " line height");
                if (all[i].Color == MapHudPalette.Amber)
                    amber++;
            }

            Assert.AreEqual(1, amber, "amber text is the reward amount only");
            Assert.AreEqual(MapHudPalette.Amber, UiType.Reward.Color);
        }

        [Test]
        public void TextStyle_RoundsToWholeUnits_AndNeverGoesBelowOne()
        {
            Assert.AreEqual(14, UiType.Body.FontSize(1f));
            Assert.AreEqual(39, UiType.Body.FontSize(2.7692f));
            Assert.AreEqual(47.08f, UiType.Body.LineHeight(2.7692f), 0.01f);
            Assert.AreEqual(1, UiType.Body.FontSize(0f));
        }

        [Test]
        public void Fonts_AreBarlowRegularAndSemiBold_WithTurkishAndGermanLetters()
        {
            Assert.IsNotNull(UiFonts.Regular);
            Assert.IsNotNull(UiFonts.SemiBold);
            Assert.AreEqual("Barlow-Regular", UiFonts.Regular.name);
            Assert.AreEqual("Barlow-SemiBold", UiFonts.SemiBold.name);
            Assert.AreSame(UiFonts.Regular, UiFonts.For(false));
            Assert.AreSame(UiFonts.SemiBold, UiFonts.For(true));
            const string letters = "ğüşıöçĞÜŞİÖÇäöüßÄÖÜ›‹…·";
            for (var i = 0; i < letters.Length; i++)
            {
                Assert.IsTrue(UiFonts.Regular.HasCharacter(letters[i]), "Regular lacks " + letters[i]);
                Assert.IsTrue(UiFonts.SemiBold.HasCharacter(letters[i]), "SemiBold lacks " + letters[i]);
            }
        }

        [Test]
        public void Metrics_MatchTheGuide()
        {
            Assert.AreEqual(8f, UiMetrics.Edge);
            Assert.AreEqual(4f, UiMetrics.GapIcon);
            Assert.AreEqual(6f, UiMetrics.GapCards);
            Assert.AreEqual(10f, UiMetrics.PanelPad);
            Assert.AreEqual(44f, UiMetrics.MinTouch);
            Assert.AreEqual(14f, UiMetrics.RadiusPanel);
            Assert.AreEqual(16f, UiMetrics.RadiusTabBar);
            Assert.AreEqual(11f, UiMetrics.RadiusPrimary);
            Assert.AreEqual(10f, UiMetrics.RadiusCard);
            Assert.AreEqual(9f, UiMetrics.RadiusIconButton);
            Assert.AreEqual(6f, UiMetrics.RadiusBadge);
            Assert.AreEqual(1f, UiMetrics.LineWidth);
            Assert.AreEqual(1.4f, UiMetrics.LineSelected);
            Assert.AreEqual(34f, UiMetrics.TopChipHeight);
            Assert.AreEqual(44f, UiMetrics.CardHeight);
            Assert.AreEqual(18f, UiMetrics.BadgeHeight);
            Assert.AreEqual(40f, UiMetrics.PrimaryFace);
            Assert.AreEqual(3f, UiMetrics.PrimaryEdge);
            Assert.AreEqual(43f, UiMetrics.PrimaryHeight, "the primary button always takes 43 pt");
            Assert.AreEqual(36f, UiMetrics.SecondaryHeight);
            Assert.AreEqual(30f, UiMetrics.IconButtonBox);
            Assert.AreEqual(344f, UiMetrics.TabBarWidth);
            Assert.AreEqual(48f, UiMetrics.TabBarHeight);
            Assert.AreEqual(6f, UiMetrics.StatusDot);
            Assert.AreEqual(12f, UiMetrics.IconInline);
            Assert.AreEqual(16f, UiMetrics.IconRow);
            Assert.AreEqual(20f, UiMetrics.IconNav);
            Assert.AreEqual(24f, UiMetrics.IconTitle);
            Assert.AreEqual(32f, UiMetrics.IconReward);
        }

        [Test]
        public void Motion_MatchesTheGuide()
        {
            Assert.AreEqual(0.07f, UiPressFeel.PressSeconds);
            Assert.AreEqual(0.14f, UiPressFeel.ReleaseSeconds);
            Assert.AreEqual(0.12f, UiFeel.CloseSeconds);
            Assert.AreEqual(0.18f, UiFeel.TransitionSeconds);
            Assert.AreEqual(0.20f, UiFeel.TabBarSlideSeconds);
            Assert.AreEqual(0.35f, RewardOverlay.AnimationSeconds);
            Assert.AreEqual(0.35f, UiFeel.RoutePreviewSeconds);
            Assert.AreEqual(0.48f, MapCameraRig.RegionTransitionSeconds);
            Assert.AreEqual(0.80f, UiFeel.CountUpSeconds);
            Assert.AreEqual(0.40f, UiFeel.CountDownSeconds);
            Assert.AreEqual(1.20f, MapRouteLayer.DrawSeconds);
            Assert.AreEqual(0.62f, RewardFly.FlightSeconds);
            Assert.AreEqual(3f, UiFeel.ToastSeconds);
            Assert.AreEqual(4f, UiFeel.ErrorToastSeconds);
            Assert.AreEqual(0.35f, UiFeel.ToastOutSeconds);
            Assert.AreEqual(16f, UiFeel.PanelSlidePoints);
            Assert.AreEqual(0.97f, UiFeel.SoftPressScale);
            Assert.AreEqual(0.94f, UiPressFeel.PressedScale);
            Assert.AreEqual(0.80f, UiFeel.SpinnerTurnSeconds);
            Assert.AreEqual(0.30f, UiFeel.LoadingDelaySeconds);
        }

        [Test]
        public void SpinnerAndOfflineIcons_AreInTheSet()
        {
            Assert.AreEqual("progress_activity", UiIcons.Spinner);
            Assert.AreEqual("cloud_off", UiIcons.Offline);
            Assert.IsNotNull(UiIcons.Get(UiIcons.Spinner));
            Assert.IsNotNull(UiIcons.Get(UiIcons.Offline));
        }
    }
}
