using LogistiCore.Facility;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The shared glass surfaces and the four button kinds of the art direction guide (chapter 2, approved 16 Dec).
    /// Sizes are asked in canvas units per design point, so the tests do not depend on the Game view size.
    /// </summary>
    public sealed class UiComponentsTests
    {
        const float Unit = 2f;

        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("UiComponentsTests", typeof(RectTransform), typeof(Canvas));
            _root.hideFlags = HideFlags.HideAndDontSave;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
        }

        static Image Child(Transform parent, string name)
        {
            var child = parent.Find(name);
            Assert.IsNotNull(child, name + " is missing");
            return child.GetComponent<Image>();
        }

        [Test]
        public void Shapes_FillIsACachedRoundedNineSlice()
        {
            var fill = UiShapes.Fill();
            Assert.IsNotNull(fill);
            Assert.AreSame(fill, UiShapes.Fill(), "cached");
            var r = UiShapes.MasterRadius;
            Assert.AreEqual(new Vector4(r, r, r, r), fill.border);
            var texture = fill.texture;
            Assert.AreEqual(0f, UiShapes.Alpha(fill, 0, 0), 0.01f, "the corner is clear");
            Assert.AreEqual(1f, UiShapes.Alpha(fill, texture.width / 2, texture.height / 2), 0.01f, "the middle is solid");
            Assert.AreEqual(1f, UiShapes.Alpha(fill, texture.width / 2, 0), 0.01f, "the edge is solid");
        }

        [Test]
        public void Shapes_LineIsARingThatStaysOnePointAtItsRadius()
        {
            var line = UiShapes.Line(UiMetrics.RadiusPanel, UiMetrics.LineWidth);
            Assert.AreSame(line, UiShapes.Line(UiMetrics.RadiusPanel, UiMetrics.LineWidth), "cached per radius and width");
            Assert.AreNotSame(line, UiShapes.Line(UiMetrics.RadiusBadge, UiMetrics.LineWidth));
            var middle = line.texture.width / 2;
            Assert.AreEqual(0f, UiShapes.Alpha(line, middle, middle), 0.01f, "hollow");
            // Master radius 48 px stands for 14 pt, so a 1 pt line is 48 / 14 = 3.4 px: row 2 is inside it, row 5 is not.
            Assert.AreEqual(1f, UiShapes.Alpha(line, middle, 0), 0.01f, "the edge is drawn");
            Assert.Greater(UiShapes.Alpha(line, middle, 2), 0.9f);
            Assert.AreEqual(0f, UiShapes.Alpha(line, middle, 5), 0.01f);
        }

        [Test]
        public void Shapes_TopEdgeIsLitAlongTheTopOnly()
        {
            var edge = UiShapes.TopEdge(UiMetrics.RadiusPanel, UiMetrics.LineWidth);
            Assert.AreSame(edge, UiShapes.TopEdge(UiMetrics.RadiusPanel, UiMetrics.LineWidth), "cached");
            var middle = edge.texture.width / 2;
            var top = edge.texture.height - 1;
            Assert.AreEqual(1f, UiShapes.Alpha(edge, middle, top), 0.01f, "the top row is lit");
            Assert.AreEqual(0f, UiShapes.Alpha(edge, middle, top - 5), 0.01f, "one point thick");
            Assert.AreEqual(0f, UiShapes.Alpha(edge, middle, 0), 0.01f, "the bottom edge is dark");
            Assert.AreEqual(0f, UiShapes.Alpha(edge, 0, middle), 0.01f, "the sides are dark");
        }

        [Test]
        public void Shapes_ShadowFallsBelowThePlate_AndIsHollowUnderIt()
        {
            var shadow = UiShapes.Shadow(UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur);
            Assert.AreSame(shadow, UiShapes.Shadow(UiMetrics.RadiusPanel, UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur), "cached");
            Assert.AreEqual(11f, UiShapes.ShadowSide(UiShapes.PanelShadowBlur));
            Assert.AreEqual(3f, UiShapes.ShadowTop(UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur));
            Assert.AreEqual(19f, UiShapes.ShadowBottom(UiShapes.PanelShadowOffset, UiShapes.PanelShadowBlur));

            var texture = shadow.texture;
            var border = shadow.border;
            var middle = texture.width / 2;
            var plateBottom = Mathf.RoundToInt(border.y) - UiShapes.MasterRadius;
            Assert.AreEqual(0f, UiShapes.Alpha(shadow, middle, plateBottom + UiShapes.MasterRadius), 0.01f, "nothing under the glass");
            Assert.Greater(UiShapes.Alpha(shadow, middle, plateBottom - 3), 0.8f, "darkest right under the plate");
            Assert.AreEqual(0f, UiShapes.Alpha(shadow, middle, 0), 0.02f, "fades out at the bottom");
            Assert.Less(UiShapes.Alpha(shadow, middle, texture.height - 1), 0.05f, "almost nothing above");
        }

        [Test]
        public void Shapes_Round_SetsTheCornerInCanvasUnits()
        {
            var image = new GameObject("Image", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(_root.transform, false);
            UiShapes.Round(image, UiShapes.Fill(), 14f * Unit);
            Assert.AreSame(UiShapes.Fill(), image.sprite);
            Assert.AreEqual(Image.Type.Sliced, image.type);
            Assert.AreEqual(UiShapes.MasterRadius / (14f * Unit), image.pixelsPerUnitMultiplier, 1e-4f);
        }

        [Test]
        public void Glass_Panel_IsTranslucentGlassWithShadowLineAndTopLight()
        {
            var panel = UiGlass.Panel(_root.transform, "Panel", Unit, out var fill);
            Assert.AreEqual(MapHudPalette.Glass, fill.color);
            Assert.IsTrue(fill.raycastTarget, "the panel stops touches from reaching the map");
            Assert.AreEqual(UiShapes.MasterRadius / (UiMetrics.RadiusPanel * Unit), fill.pixelsPerUnitMultiplier, 1e-4f);

            var shadow = Child(panel, "Shadow");
            var line = Child(panel, "Line");
            var light = Child(panel, "TopLight");
            Assert.AreEqual(MapHudPalette.Shadow, shadow.color);
            Assert.AreEqual(MapHudPalette.Line, line.color);
            Assert.AreEqual(MapHudPalette.TopLight, light.color);
            Assert.IsFalse(shadow.raycastTarget);
            Assert.IsFalse(line.raycastTarget);
            Assert.IsFalse(light.raycastTarget);
            Assert.Less(shadow.transform.GetSiblingIndex(), fill.transform.GetSiblingIndex(), "the shadow is behind the glass");
            Assert.IsFalse(shadow.fillCenter, "the shadow is not drawn under the glass");
            var shadowRect = (RectTransform)shadow.transform;
            Assert.AreEqual(-19f * Unit, shadowRect.offsetMin.y, 1e-3f, "the shadow reaches 19 pt below");
            Assert.AreEqual(11f * Unit, shadowRect.offsetMax.x, 1e-3f);
            Assert.AreSame(UiShapes.TopEdge(UiMetrics.RadiusPanel, UiMetrics.LineWidth), light.sprite);
        }

        [Test]
        public void Glass_CardAndBadge_UseTheirOwnSurfaceAndRadius()
        {
            var cardRoot = UiGlass.Card(_root.transform, "Card", Unit, out var card);
            Assert.AreEqual(MapHudPalette.CardGlass, card.color);
            Assert.AreEqual(UiShapes.MasterRadius / (UiMetrics.RadiusCard * Unit), card.pixelsPerUnitMultiplier, 1e-4f);
            Assert.AreEqual(MapHudPalette.LineQuiet, Child(cardRoot, "Line").color);
            Assert.IsNull(cardRoot.Find("Shadow"), "a card has no shadow");

            UiGlass.Badge(_root.transform, "Badge", Unit, out var badge);
            Assert.AreEqual(MapHudPalette.Well, badge.color);
            Assert.AreEqual(UiShapes.MasterRadius / (UiMetrics.RadiusBadge * Unit), badge.pixelsPerUnitMultiplier, 1e-4f);
            Assert.IsFalse(badge.raycastTarget);
        }

        [Test]
        public void Label_UsesTheRoleFontSizeAndColour_WithoutFakeBold()
        {
            var title = UiGlass.Label(_root.transform, "Title", UiType.PanelTitle, Unit);
            Assert.AreSame(UiFonts.SemiBold, title.font);
            Assert.AreEqual(FontStyle.Normal, title.fontStyle, "SemiBold is its own file; Unity's Bold would fake it");
            Assert.AreEqual(36, title.fontSize);
            Assert.AreEqual(UiType.PanelTitle.Color, title.color);
            Assert.IsFalse(title.raycastTarget);
            Assert.IsFalse(title.supportRichText);

            var body = UiGlass.Label(_root.transform, "Body", UiType.Body, Unit);
            Assert.AreSame(UiFonts.Regular, body.font);
            Assert.AreEqual(28, body.fontSize);
        }

        [Test]
        public void PrimaryButton_IsAmberWithADarkEdge_AndAlwaysTakes43Points()
        {
            var button = UiButtons.Primary(_root.transform, "Go", Unit);
            var rect = (RectTransform)button.transform;
            Assert.AreEqual(UiMetrics.PrimaryHeight * Unit, rect.sizeDelta.y, 1e-3f);

            var view = button.GetComponent<UiButtonFace>();
            Assert.IsNotNull(view);
            Assert.AreEqual(UiButtonKind.Primary, view.Kind);
            Assert.AreEqual(UiMetrics.PrimaryFace * Unit, view.Face.sizeDelta.y, 1e-3f);
            Assert.AreEqual(0f, view.Face.anchoredPosition.y, 1e-3f, "at rest the face sits at the top");
            Assert.AreEqual(MapHudPalette.AmberEdge, Child(button.transform, "Edge").color);

            var gradient = view.Face.GetComponent<UiVerticalGradient>();
            Assert.IsNotNull(gradient);
            Assert.AreEqual(MapHudPalette.AmberTop, gradient.Top);
            Assert.AreEqual(MapHudPalette.AmberBottom, gradient.Bottom);

            Assert.AreSame(UiFonts.SemiBold, view.Label.font);
            Assert.AreEqual(MapHudPalette.AmberInk, view.Label.color);
            Assert.AreEqual(32, view.Label.fontSize);
            Assert.AreEqual(Selectable.Transition.None, button.transition);
        }

        [Test]
        public void EveryButtonKind_HasATouchAreaOfAtLeast44Points()
        {
            var primary = UiButtons.Primary(_root.transform, "Primary", Unit);
            var secondary = UiButtons.Secondary(_root.transform, "Secondary", Unit);
            var link = UiButtons.Link(_root.transform, "Link", Unit);
            var icon = UiButtons.Icon(_root.transform, "Close", UiIcons.Close, Unit);
            ((RectTransform)primary.transform).sizeDelta = new Vector2(200f * Unit, UiMetrics.PrimaryHeight * Unit);
            ((RectTransform)secondary.transform).sizeDelta = new Vector2(120f * Unit, UiMetrics.SecondaryHeight * Unit);
            ((RectTransform)link.transform).sizeDelta = new Vector2(30f * Unit, 17f * Unit);

            foreach (var button in new[] { primary, secondary, link, icon })
            {
                var hit = UiButtons.TouchSize(button);
                Assert.GreaterOrEqual(hit.x, UiMetrics.MinTouch * Unit - 1e-3f, button.name + " width");
                Assert.GreaterOrEqual(hit.y, UiMetrics.MinTouch * Unit - 1e-3f, button.name + " height");
            }

            var box = (RectTransform)icon.transform;
            Assert.AreEqual(UiMetrics.IconButtonBox * Unit, box.sizeDelta.x, 1e-3f, "the visible box stays 30 pt");
            var glyph = icon.GetComponent<UiButtonFace>().Icon;
            Assert.AreEqual(UiMetrics.IconNav * Unit, ((RectTransform)glyph.transform).sizeDelta.x, 1e-3f, "the icon is 20 pt");
            Assert.AreEqual(MapHudPalette.Ink, glyph.color, "the close icon takes the text colour");
        }

        [Test]
        public void PrimaryButton_PressDropsTheFaceThreePoints_WithoutShrinking()
        {
            var button = UiButtons.Primary(_root.transform, "Go", Unit);
            var view = button.GetComponent<UiButtonFace>();
            var feel = button.GetComponent<UiPressFeel>();
            Assert.IsNotNull(feel);
            feel.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);

            feel.Press(true);
            feel.Step(1f);
            Assert.AreEqual(-UiMetrics.PrimaryEdge * Unit, view.Face.anchoredPosition.y, 1e-3f);
            Assert.AreEqual(Vector3.one, button.transform.localScale, "the primary button does not shrink");
            Assert.AreEqual(UiMetrics.PrimaryHeight * Unit, ((RectTransform)button.transform).sizeDelta.y, 1e-3f);

            feel.Press(false);
            feel.Step(1f);
            Assert.AreEqual(0f, view.Face.anchoredPosition.y, 1e-3f);
        }

        [Test]
        public void PrimaryButton_OnLowEffects_DoesNotMove()
        {
            var button = UiButtons.Primary(_root.transform, "Go", Unit);
            var view = button.GetComponent<UiButtonFace>();
            var feel = button.GetComponent<UiPressFeel>();
            feel.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Low);

            feel.Press(true);
            Assert.AreEqual(0f, view.Face.anchoredPosition.y, 1e-3f, "Low keeps the colour change only");
            feel.Press(false);
        }

        [Test]
        public void SecondaryAndLink_ShrinkTo97Percent_IconButtonTo94()
        {
            var secondary = UiButtons.Secondary(_root.transform, "Secondary", Unit);
            var icon = UiButtons.Icon(_root.transform, "Close", UiIcons.Close, Unit);
            var link = UiButtons.Link(_root.transform, "Link", Unit);
            Assert.AreEqual(UiFeel.SoftPressScale, Pressed(secondary), 1e-4f);
            Assert.AreEqual(UiFeel.SoftPressScale, Pressed(link), 1e-4f);
            Assert.AreEqual(UiPressFeel.PressedScale, Pressed(icon), 1e-4f);
        }

        static float Pressed(Button button)
        {
            var feel = button.GetComponent<UiPressFeel>();
            feel.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            feel.Press(true);
            feel.Step(1f);
            return button.transform.localScale.x;
        }

        [Test]
        public void PrimaryButton_Disabled_TurnsToGlassStaysDownAndShowsItsReason()
        {
            var button = UiButtons.Primary(_root.transform, "Go", Unit);
            var view = button.GetComponent<UiButtonFace>();
            view.Label.text = "İşe Git";

            view.Disable("Bu şehirden çıkan açık iş yok");
            Assert.AreEqual(UiButtonState.Disabled, view.State);
            Assert.IsFalse(button.interactable);
            Assert.IsFalse(view.Face.GetComponent<UiVerticalGradient>().enabled);
            Assert.AreEqual(MapHudPalette.CardGlass, view.Face.GetComponent<Image>().color);
            Assert.AreEqual(-UiMetrics.PrimaryEdge * Unit, view.Face.anchoredPosition.y, 1e-3f, "a disabled button stays down");
            Assert.AreEqual(MapHudPalette.InkMuted, view.Label.color);
            Assert.IsTrue(view.Reason.gameObject.activeSelf);
            Assert.AreEqual("Bu şehirden çıkan açık iş yok", view.Reason.text);
            Assert.AreEqual(MapHudPalette.Warn, view.Reason.color);
            Assert.AreEqual(24, view.Reason.fontSize);

            view.Enable();
            Assert.AreEqual(UiButtonState.Normal, view.State);
            Assert.IsTrue(button.interactable);
            Assert.IsTrue(view.Face.GetComponent<UiVerticalGradient>().enabled);
            Assert.AreEqual(0f, view.Face.anchoredPosition.y, 1e-3f);
            Assert.AreEqual(MapHudPalette.AmberInk, view.Label.color);
            Assert.IsFalse(view.Reason.gameObject.activeSelf);
            Assert.AreEqual("İşe Git", view.Label.text);
        }

        [Test]
        public void PrimaryButton_Loading_StaysDownShowsTheSpinnerAndTakesNoSecondTap()
        {
            var button = UiButtons.Primary(_root.transform, "Accept", Unit);
            var view = button.GetComponent<UiButtonFace>();
            view.Label.text = "Kabul Et";

            view.Load("Gönderiliyor…");
            Assert.AreEqual(UiButtonState.Loading, view.State);
            Assert.IsFalse(button.interactable, "a command in flight is never sent twice");
            Assert.AreEqual("Gönderiliyor…", view.Label.text);
            Assert.IsTrue(view.Spinner.gameObject.activeSelf);
            Assert.AreSame(UiIcons.Get(UiIcons.Spinner), view.Spinner.GetComponent<Image>().sprite);
            Assert.AreEqual(-UiMetrics.PrimaryEdge * Unit, view.Face.anchoredPosition.y, 1e-3f);
            Assert.IsTrue(view.Face.GetComponent<UiVerticalGradient>().enabled, "still amber while it sends");

            view.Enable();
            Assert.AreEqual("Kabul Et", view.Label.text, "the caller's label comes back");
            Assert.IsFalse(view.Spinner.gameObject.activeSelf);
            Assert.IsTrue(button.interactable);
        }

        [Test]
        public void Spinner_TurnsOnceIn800Milliseconds_Clockwise()
        {
            var button = UiButtons.Primary(_root.transform, "Accept", Unit);
            var spinner = button.GetComponent<UiButtonFace>().Spinner;
            spinner.Angle = 0f;
            spinner.Step(UiFeel.SpinnerTurnSeconds / 4f);
            Assert.AreEqual(-90f, spinner.Angle, 1e-2f);
            spinner.Step(UiFeel.SpinnerTurnSeconds);
            Assert.AreEqual(-90f, spinner.Angle, 1e-2f, "a whole turn comes back to the same place");
        }

        [Test]
        public void SecondaryButton_IsQuietGlass_AndLinkIsCyanTextOnly()
        {
            var secondary = UiButtons.Secondary(_root.transform, "Secondary", Unit);
            var view = secondary.GetComponent<UiButtonFace>();
            Assert.AreEqual(UiButtonKind.Secondary, view.Kind);
            Assert.AreEqual(UiMetrics.SecondaryHeight * Unit, ((RectTransform)secondary.transform).sizeDelta.y, 1e-3f);
            Assert.AreEqual(MapHudPalette.CardGlass, view.Face.GetComponent<Image>().color);
            Assert.AreEqual(MapHudPalette.Ink, view.Label.color);
            Assert.AreSame(UiFonts.SemiBold, view.Label.font);
            Assert.IsNull(view.Face.GetComponent<UiVerticalGradient>(), "amber is the primary button's alone");

            var delete = UiButtons.Secondary(_root.transform, "Delete", Unit, true).GetComponent<UiButtonFace>();
            Assert.AreEqual(MapHudPalette.Warn, delete.Label.color, "work that cannot be undone is pink");
            Assert.AreEqual(MapHudPalette.WarnLine, Child(delete.Face, "Line").color);
            delete.Load("Siliniyor…");
            delete.Enable();
            Assert.AreEqual(MapHudPalette.Warn, delete.Label.color, "and stays pink after a state change");

            var link = UiButtons.Link(_root.transform, "Link", Unit);
            var text = link.GetComponent<UiButtonFace>();
            Assert.AreEqual(UiButtonKind.Link, text.Kind);
            Assert.AreEqual(MapHudPalette.Cyan, text.Label.color);
            Assert.IsNull(text.Face, "a text button has no plate");

            text.Disable(null);
            Assert.IsFalse(link.interactable);
            Assert.AreEqual(MapHudPalette.InkMuted, text.Label.color);
        }

        [Test]
        public void Gradient_ColoursTheMeshFromTopToBottom()
        {
            var image = new GameObject("Face", typeof(RectTransform), typeof(Image), typeof(UiVerticalGradient)).GetComponent<Image>();
            image.transform.SetParent(_root.transform, false);
            var gradient = image.GetComponent<UiVerticalGradient>();
            gradient.Set(Color.white, Color.black);

            using (var helper = new VertexHelper())
            {
                helper.AddVert(new Vector3(0f, -20f), Color.white, Vector2.zero);
                helper.AddVert(new Vector3(0f, 20f), Color.white, Vector2.zero);
                helper.AddVert(new Vector3(0f, 0f), Color.white, Vector2.zero);
                helper.AddTriangle(0, 1, 2);
                gradient.ModifyMesh(helper);
                var vertex = default(UIVertex);
                helper.PopulateUIVertex(ref vertex, 0);
                Assert.AreEqual(0, vertex.color.r, "bottom");
                helper.PopulateUIVertex(ref vertex, 1);
                Assert.AreEqual(255, vertex.color.r, "top");
                helper.PopulateUIVertex(ref vertex, 2);
                Assert.AreEqual(127.5f, vertex.color.r, 1.5f, "middle");
            }
        }
    }
}
