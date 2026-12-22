using System;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner addition 9 (akış): the welcome shows the dimmed map behind it and the top bar's "LogistiCore" mark, and its
    /// Apple and Google buttons follow their owners' published rules (docs/release/giris-dugmeleri.md): Google's custom
    /// Dark button (fill, stroke, Google Sans Medium 14, the standard "G" at 20 pt, 16 / 12 pt padding) and Apple's
    /// custom white button (title at 43% of the height, at least 140 x 30 pt, an 8% right margin, black logo and
    /// title), the same size, Apple first, all 44 pt; at 844x390, 1920x1080 and 2868x1320 in tr/en/de.
    /// </summary>
    public sealed class AccountWelcomeBrandTests
    {
        static readonly Vector2[] Screens = { new Vector2(844f, 390f), new Vector2(1920f, 1080f), new Vector2(2868f, 1320f) };

        static readonly string[][] Wording =
        {
            new[] { LocaleCodes.Turkish, "Apple ile giriş yap", "Google ile oturum açın" },
            new[] { LocaleCodes.English, "Sign in with Apple", "Sign in with Google" },
            new[] { LocaleCodes.German, "Mit Apple anmelden", "Über Google anmelden" }
        };

        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocalizationSettings.StringDatabase.GetTableAsync(ShellContent.Table).WaitForCompletion();
            AccountFeatures.SignIn = true;
            AccountWelcome.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            AccountFeatures.SignIn = AccountFeatures.V20Default;
            AccountWelcome.ResetForTests();
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        [Test]
        public void BrandAssets_AreInTheProject()
        {
            var g = SignInBrandButtons.GoogleLogoSprite;
            Assert.IsNotNull(g, "Google's standard colour G (Resources/Brand/google_g.png)");
            Assert.AreEqual(80, (int)g.rect.width, "cut at 4x from the bundle's 20 pt G");
            Assert.AreEqual(80, (int)g.rect.height);
            var font = SignInBrandButtons.GoogleFont;
            Assert.IsNotNull(font, "Google Sans Medium (Resources/Brand/GoogleSans-Medium.ttf)");
            Assert.IsNotNull(Resources.Load<TextAsset>("Brand/GoogleSans-OFL"), "the font's licence travels with it");
        }

        [Test]
        public void Welcome_DimmedMapWordmarkAndBrandButtons_844_1920_2868_TrEnDe()
        {
            foreach (var screen in Screens)
            {
                foreach (var words in Wording)
                {
                    Assert.IsTrue(LocaleService.TrySelect(words[0]), words[0]);
                    var label = words[0] + " " + screen.x + "x" + screen.y;
                    var scale = Root(screen.x, screen.y);
                    var point = UiScale.Factor(screen.y);
                    var panel = AccountSignInPanel.OpenWelcome(_root.transform);
                    Assert.IsNotNull(panel, label);
                    panel.UseAuthenticator(new Both());
                    panel.Fit(screen.x, screen.y);
                    Canvas.ForceUpdateCanvases();

                    // The map shows through, dimmed: not a flat colour.
                    Assert.AreEqual(OverlayWidgets.Dim, panel.Backdrop.color, label);
                    Assert.Less(panel.Backdrop.color.a, 1f, label + " the map shows through");

                    // The top bar's brand mark, larger: "Logisti" in ink, "Core" in cyan, the brand's font.
                    Assert.IsTrue(panel.WordLead.gameObject.activeInHierarchy, label);
                    Assert.AreEqual("Logisti", panel.WordLead.text, label);
                    Assert.AreEqual("Core", panel.WordTail.text, label);
                    Assert.AreEqual(UiTopChips.Brand.Color, panel.WordLead.color, label);
                    Assert.AreEqual(MapHudPalette.Cyan, panel.WordTail.color, label);
                    Assert.AreEqual(UiFonts.For(UiTopChips.Brand.SemiBold), panel.WordLead.font, label + " the top bar's font");
                    Assert.AreEqual(UiTopChips.Brand.FontSize(panel.Unit * AccountSignInPanel.WordScale), panel.WordLead.fontSize, label);
                    var card = World(panel.CardRect);
                    AssertInside(card, World(panel.WordLead.rectTransform), label + " wordmark");
                    Assert.LessOrEqual(card.height, screen.y + 0.5f, label + " the card fits the screen");

                    var apple = World((RectTransform)panel.AppleButton.transform);
                    var google = World((RectTransform)panel.GoogleButton.transform);
                    var guest = World((RectTransform)panel.GuestButton.transform);
                    foreach (var b in new[] { apple, google, guest })
                    {
                        Assert.AreEqual(SignInBrandButtons.Height * point, b.height, 1f, label + " 44 pt");
                        AssertInside(card, b, label + " inside the card");
                    }

                    // Equal prominence: the same size, Apple first.
                    Assert.AreEqual(apple.width, google.width, 0.5f, label + " the same width");
                    Assert.GreaterOrEqual(apple.width, SignInBrandButtons.AppleMinWidth * point - 0.5f, label + " Apple's 140 pt minimum");
                    Assert.Greater(apple.yMin, google.yMax - 0.5f, label + " Apple above Google");
                    Assert.Greater(google.yMin, guest.yMax - 0.5f, label + " the guest below");
                    Assert.GreaterOrEqual(apple.yMin - google.yMax, 44f * point * 0.1f - 0.5f, label + " Apple's margin: 1/10 of the height");

                    AssertGoogle(panel, words[2], scale, point, label);
                    AssertApple(panel, words[1], scale, point, label);
                    panel.SetOpen(false);
                }
            }
        }

        static void AssertGoogle(AccountSignInPanel panel, string text, float scale, float point, string label)
        {
            var button = (RectTransform)panel.GoogleButton.transform;
            Assert.AreEqual(SignInBrandButtons.GoogleFill, button.Find("Fill").GetComponent<Image>().color, label + " Dark fill #131314");
            Assert.AreEqual(SignInBrandButtons.GoogleStrokeColor, button.Find("Line").GetComponent<Image>().color, label + " stroke #8E918F");
            var g = panel.GoogleLabel;
            Assert.AreEqual(text, g.text, label + " Google's wording");
            Assert.AreEqual(SignInBrandButtons.GoogleInk, g.color, label + " #E3E3E3");
            Assert.AreSame(SignInBrandButtons.GoogleFont, g.font, label + " Google Sans Medium");
            Assert.AreEqual(SignInBrandButtons.GoogleFontSize * point, g.fontSize * scale, 1f, label + " 14 pt");
            Assert.LessOrEqual(g.preferredWidth, g.rectTransform.rect.width + 0.5f, label + " whole");

            var logo = panel.GoogleLogo;
            Assert.IsTrue(logo.gameObject.activeInHierarchy, label);
            Assert.AreSame(SignInBrandButtons.GoogleLogoSprite, logo.sprite, label + " the standard colour G");
            var rect = World(button);
            var mark = World(logo.rectTransform);
            var words = World(g.rectTransform);
            Assert.AreEqual(SignInBrandButtons.GoogleLogo * point, mark.width, 0.5f, label + " G 20 pt");
            Assert.AreEqual(SignInBrandButtons.GoogleLogo * point, mark.height, 0.5f, label);
            Assert.GreaterOrEqual(mark.xMin - rect.xMin, SignInBrandButtons.GooglePad * point - 0.5f, label + " 16 pt before the G");
            Assert.AreEqual(SignInBrandButtons.GoogleGap * point, words.xMin - mark.xMax, 0.5f, label + " 12 pt between");
            Assert.GreaterOrEqual(rect.xMax - words.xMax, SignInBrandButtons.GooglePad * point - 0.5f, label + " 16 pt after the text");
            Assert.AreEqual(rect.center.y, mark.center.y, 0.5f, label + " the G centred");
        }

        static void AssertApple(AccountSignInPanel panel, string text, float scale, float point, string label)
        {
            var button = (RectTransform)panel.AppleButton.transform;
            Assert.AreEqual(SignInBrandButtons.AppleFill, button.Find("Fill").GetComponent<Image>().color, label + " white style on dark");
            var title = panel.AppleLabel;
            Assert.AreEqual(text, title.text, label + " Apple's wording");
            Assert.AreEqual(SignInBrandButtons.AppleInk, title.color, label + " black title");
            var rect = World(button);
            Assert.AreEqual(Mathf.RoundToInt(button.rect.height * SignInBrandButtons.AppleTitleShare), title.fontSize, label + " 43% of the height");
            Assert.LessOrEqual(title.preferredWidth, title.rectTransform.rect.width + 0.5f, label + " whole");
            var words = World(title.rectTransform);
            Assert.GreaterOrEqual(rect.xMax - words.xMax, rect.width * SignInBrandButtons.AppleRightMarginShare - 0.5f, label + " 8% right margin");
            var logo = panel.AppleLogo;
            if (SignInBrandButtons.AppleLogo != null)
            {
                Assert.IsTrue(logo.gameObject.activeInHierarchy, label);
                Assert.AreEqual(rect.height, World(logo.rectTransform).height, 0.5f, label + " the logo file's height = the button's");
                Assert.AreEqual(Color.white, logo.color, label + " Apple's file as drawn, never tinted");
            }
            else
            {
                Assert.IsFalse(logo.gameObject.activeSelf, label + " no stand-in logo while Apple's file is not in the project");
            }
        }

        float Root(float width, float height)
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = new GameObject("WelcomeRoot", typeof(RectTransform), typeof(Canvas));
            var canvas = _root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scale = MapHudLayout.CanvasScale(width, height);
            canvas.scaleFactor = scale;
            return scale;
        }

        static Rect World(RectTransform rect)
        {
            Assert.IsNotNull(rect);
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        static void AssertInside(Rect outer, Rect inner, string what)
        {
            Assert.GreaterOrEqual(inner.xMin, outer.xMin - 0.5f, what);
            Assert.LessOrEqual(inner.xMax, outer.xMax + 0.5f, what);
            Assert.GreaterOrEqual(inner.yMin, outer.yMin - 0.5f, what);
            Assert.LessOrEqual(inner.yMax, outer.yMax + 0.5f, what);
        }

        sealed class Both : IAccountAuthenticator
        {
            public bool IsAvailable(AccountProvider provider) => true;
            public bool IsSignedIn => false;
            public AccountLink Link => AccountLink.None;

            public void SignIn(AccountProvider provider, Action<AccountSignInResult> done)
            {
            }

            public void SignInAsGuest(Action<AccountSignInResult> done)
            {
            }

            public void SignOut()
            {
            }
        }
    }
}
