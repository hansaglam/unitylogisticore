using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Akış 9 (owner): the welcome's "Sign in with Apple" and "Sign in with Google" buttons, drawn by their owners'
    /// published rules so App Review and Google's verification have nothing to object to. The two brand logos are
    /// the only artwork outside Material Symbols (owner decision); every number below is quoted from the guideline
    /// it comes from (docs/release/giris-dugmeleri.md lists the pages and how each rule is met).
    ///
    /// Google: the custom button, Dark theme (developers.google.com/identity/branding-guidelines): fill #131314, a 1 px
    /// inside stroke #8E918F, Google Sans Medium 14 in #E3E3E3, the standard colour "G" from Google's download bundle
    /// at its fixed 20 pt, iOS padding (16 pt sides, 12 pt between the G and the text), 44 pt tall as the bundle's iOS
    /// buttons, 4 pt corners as the bundle's square shape.
    ///
    /// Apple: a custom button with logo and text, white style (dark background), per the HIG "Sign in with Apple"
    /// page: the title at 43% of the button height, the logo file's height equal to the button's, logo and title both
    /// black, at least 140 x 30 pt, a right margin of at least 8% of the width, corners as the other buttons. The logo
    /// file comes only from Apple Design Resources; until it is in <c>Resources/Brand</c> (its licence must be accepted
    /// by the account holder first) the logo slot stays empty and is reported by <see cref="AppleLogo"/>.
    /// </summary>
    public static class SignInBrandButtons
    {
        public const string GoogleLogoPath = "Brand/google_g";
        public const string GoogleFontPath = "Brand/GoogleSans-Medium";
        public const string AppleLogoPath = "Brand/apple_logo_white";

        /// <summary>Both buttons are 44 pt tall: the iOS height of Google's bundle and Apple's recommended height.</summary>
        public const float Height = 44f;

        public const float GooglePad = 16f;
        public const float GoogleGap = 12f;
        public const float GoogleLogo = 20f;
        public const float GoogleFontSize = 14f;
        public const float GoogleLineHeight = 20f;
        public const float Radius = 4f;
        public const float GoogleStroke = 1f;

        public static readonly Color GoogleFill = Rgb(0x131314);
        public static readonly Color GoogleStrokeColor = Rgb(0x8E918F);
        public static readonly Color GoogleInk = Rgb(0xE3E3E3);

        /// <summary>HIG: the title is 43% of the button's height.</summary>
        public const float AppleTitleShare = 0.43f;

        /// <summary>HIG: the margin between the title and the right edge is at least 8% of the button's width.</summary>
        public const float AppleRightMarginShare = 0.08f;

        public const float AppleMinWidth = 140f;
        public const float AppleMinHeight = 30f;

        /// <summary>HIG: white style on dark backgrounds; logo and title black.</summary>
        public static readonly Color AppleFill = Color.white;
        public static readonly Color AppleInk = Color.black;

        static Sprite _googleLogo;
        static Sprite _appleLogo;
        static Font _googleFont;
        static bool _appleSearched;

        /// <summary>Google's standard colour "G", cut from its download bundle (see the licence row).</summary>
        public static Sprite GoogleLogoSprite => _googleLogo != null ? _googleLogo : _googleLogo = Load(GoogleLogoPath);

        /// <summary>Apple's logo file from Apple Design Resources, or null while it is not in the project.</summary>
        public static Sprite AppleLogo
        {
            get
            {
                if (_appleLogo == null && !_appleSearched)
                {
                    _appleSearched = true;
                    _appleLogo = Load(AppleLogoPath);
                }

                return _appleLogo;
            }
        }

        /// <summary>Google Sans Medium (SIL OFL 1.1), the font Google's guideline names for the button.</summary>
        public static Font GoogleFont => _googleFont != null ? _googleFont : _googleFont = Resources.Load<Font>(GoogleFontPath);

        /// <summary>The Google button: fill, stroke, the "G" and the label (placed by <see cref="FitGoogle"/>).</summary>
        public static Button Google(Transform parent, string name, out Text label, out Image logo)
        {
            var button = Root(parent, name, GoogleFill, out _);
            // The 1 px inside stroke, over the fill (named "Line" so UiGlass.Refit keeps its corners).
            UiGlass.Outline(button.transform, GoogleStrokeColor, Radius, GoogleStroke, 1f);
            logo = OverlayWidgets.Image(button.transform, "Logo", Color.white, false, false);
            logo.sprite = GoogleLogoSprite;
            logo.preserveAspect = true;
            label = Label(button.transform, GoogleFont, GoogleInk);
            return button;
        }

        /// <summary>The Apple button: white fill, the logo file (when present) and the black title.</summary>
        public static Button Apple(Transform parent, string name, out Text label, out Image logo)
        {
            var button = Root(parent, name, AppleFill, out _);
            logo = OverlayWidgets.Image(button.transform, "Logo", Color.white, false, false);
            logo.sprite = AppleLogo;
            logo.preserveAspect = true;
            logo.gameObject.SetActive(logo.sprite != null);
            label = Label(button.transform, ShellWidgets.Builtin(), AppleInk);
            label.fontStyle = FontStyle.Bold;
            return button;
        }

        /// <summary>Lays the Google button out at <paramref name="unit"/> canvas units per point: the G and the text centred together.</summary>
        public static void FitGoogle(Button button, Text label, Image logo, float unit)
        {
            Refit(button, unit);
            label.fontSize = Mathf.RoundToInt(GoogleFontSize * unit);
            label.lineSpacing = 1f;
            var width = ((RectTransform)button.transform).rect.width;
            var room = Mathf.Max(1f, width - (GooglePad * 2f + GoogleLogo + GoogleGap) * unit);
            var text = Mathf.Min(room, label.preferredWidth + 1f);
            var group = GoogleLogo * unit + GoogleGap * unit + text;
            var left = Mathf.Max(GooglePad * unit, (width - group) * 0.5f);
            Place(logo.rectTransform, left, GoogleLogo * unit, GoogleLogo * unit);
            Place(label.rectTransform, left + (GoogleLogo + GoogleGap) * unit, text, GoogleLineHeight * unit);
        }

        /// <summary>Lays the Apple button out: the logo file at the button's height, the title at 43% of it, centred together.</summary>
        public static void FitApple(Button button, Text label, Image logo, float unit)
        {
            Refit(button, unit);
            var rect = ((RectTransform)button.transform).rect;
            label.fontSize = Mathf.RoundToInt(rect.height * AppleTitleShare);
            var logoWidth = 0f;
            if (logo.sprite != null)
            {
                var aspect = logo.sprite.rect.width / Mathf.Max(1f, logo.sprite.rect.height);
                logoWidth = rect.height * aspect;
            }

            var margin = rect.width * AppleRightMarginShare;
            var text = Mathf.Min(rect.width - logoWidth - margin * 2f, label.preferredWidth + 1f);
            var group = logoWidth + text;
            var left = Mathf.Max(margin, (rect.width - group) * 0.5f);
            if (logo.sprite != null)
                Place(logo.rectTransform, left, logoWidth, rect.height);
            Place(label.rectTransform, left + logoWidth, text, rect.height);
        }

        static Button Root(Transform parent, string name, Color color, out Image fill)
        {
            var root = OverlayWidgets.Node(parent, name);
            var hit = OverlayWidgets.Image(root, "Hit", OverlayWidgets.Clear, false, true);
            OverlayWidgets.Stretch(hit.rectTransform);
            fill = UiGlass.Plate(root, "Fill", color, Radius, 1f, false);
            OverlayWidgets.Stretch(fill.rectTransform);
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            var colors = button.colors;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            button.colors = colors;
            return button;
        }

        static void Refit(Button button, float unit)
        {
            // The fill's and the stroke's corners follow this layout's unit.
            UiGlass.Refit(button.transform, Radius, 0f, 0f, unit);
        }

        static Text Label(Transform parent, Font font, Color color)
        {
            var label = OverlayWidgets.Label(parent, "Label", font != null ? font : ShellWidgets.Builtin(), FontStyle.Normal, color, TextAnchor.MiddleLeft);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        static void Place(RectTransform rect, float left, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(left, 0f);
        }

        static Sprite Load(string path)
        {
            var texture = Resources.Load<Texture2D>(path);
            if (texture == null)
                return null;
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = texture.name;
            return sprite;
        }

        static Color Rgb(int hex)
        {
            return new Color(((hex >> 16) & 0xFF) / 255f, ((hex >> 8) & 0xFF) / 255f, (hex & 0xFF) / 255f, 1f);
        }

        internal static void ResetForTests()
        {
            _appleSearched = false;
            _appleLogo = null;
        }
    }
}
