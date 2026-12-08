using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the landscape Home shell.
    /// The shared top bar takes the top of the safe area and the tab bar takes the bottom; the
    /// column sits in the frame between them: header, then the World Map and Company cards side
    /// by side (the map card is wider), then the offline notice.
    /// Type and card sizes are canvas units. CanvasScaler (1920×1080, match 0.5, the map's
    /// reference) converts them to screen pixels, so a rotated phone renders the same point sizes
    /// the portrait 1080×1920 reference did.
    /// </summary>
    public static class HomeShellLayout
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;
        public const float Match = 0.5f;
        public const float MinButtonPixels = 48f;
        public const float ButtonGapPixels = 12f;
        public const float MapCardShare = 0.58f;

        public readonly struct Metrics
        {
            public readonly float CanvasScale;
            public readonly float Padding;
            public readonly float PaddingY;
            public readonly Rect Frame;
            public readonly Rect Content;
            public readonly Rect Button;
            public readonly Rect CompanyButton;
            public readonly Rect Notice;
            public readonly int BrandSize;
            public readonly int HeadingSize;
            public readonly int BodySize;
            public readonly int ButtonLabelSize;
            public readonly int CaptionSize;
            public readonly float ButtonHeight;
            public readonly bool Overflow;

            public Metrics(
                float canvasScale,
                float padding,
                float paddingY,
                Rect frame,
                Rect content,
                Rect button,
                Rect companyButton,
                Rect notice,
                int brandSize,
                int headingSize,
                int bodySize,
                int buttonLabelSize,
                int captionSize,
                float buttonHeight,
                bool overflow)
            {
                CanvasScale = canvasScale;
                Padding = padding;
                PaddingY = paddingY;
                Frame = frame;
                Content = content;
                Button = button;
                CompanyButton = companyButton;
                Notice = notice;
                BrandSize = brandSize;
                HeadingSize = headingSize;
                BodySize = bodySize;
                ButtonLabelSize = buttonLabelSize;
                CaptionSize = captionSize;
                ButtonHeight = buttonHeight;
                Overflow = overflow;
            }
        }

        /// <summary>
        /// The safe band between the shared top bar and the bottom tab bar, in screen pixels.
        /// </summary>
        public static Rect Frame(float screenWidth, float screenHeight, Rect safeArea)
        {
            var safe = Normalize(screenWidth, screenHeight, safeArea);
            var top = MapCommandLayout.Evaluate(screenWidth, screenHeight, safe, false).Header.yMin;
            var bottom = AppTabBarLayout.Evaluate(screenWidth, screenHeight, safe).Top;
            if (top < bottom + 1f)
                top = bottom + 1f;
            return Rect.MinMaxRect(safe.xMin, bottom, safe.xMax, top);
        }

        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea)
        {
            var scale = CanvasScale(screenWidth, screenHeight);
            if (scale < 0.0001f)
                scale = 1f;

            var frame = Frame(screenWidth, screenHeight, safeArea);
            var padding = ShellTypography.Padding * scale;
            // Landscape height is the scarce side, so the vertical inset is the header gap, not the block gap.
            var paddingY = ShellTypography.HeaderGap * scale;
            var content = new Rect(
                frame.xMin + padding,
                frame.yMin + paddingY,
                Mathf.Max(1f, frame.width - padding * 2f),
                Mathf.Max(1f, frame.height - paddingY * 2f));

            var gap = ShellTypography.BlockGap * scale;
            var cardHeight = ShellTypography.MapCard * scale;
            var noticeHeight = ShellTypography.NoticeCard * scale;
            var header = ShellTypography.HeaderBlock * scale;
            // Floors keep two body lines in the notice and the motif plus padding in a card, and
            // never drop a card below one comfortable touch target.
            var noticeFloor = (ShellTypography.Body * 2f + 36f) * scale;
            var cardFloor = Mathf.Max(
                MinButtonPixels * 2f,
                Mathf.Max(cardHeight * 0.4f, (ShellTypography.Motif + ShellTypography.CardPad * 2f) * scale));
            var overflow = false;
            var spare = content.height - (header + gap * 2f + cardHeight + noticeHeight);
            if (spare < 0f)
            {
                var needed = -spare;
                var noticeSlack = Mathf.Max(0f, noticeHeight - noticeFloor);
                var cardSlack = Mathf.Max(0f, cardHeight - cardFloor);
                var take = Mathf.Min(needed, noticeSlack);
                noticeHeight -= take;
                needed -= take;
                take = Mathf.Min(needed, cardSlack);
                cardHeight -= take;
                needed -= take;
                overflow = needed > 1f;
            }

            var mapWidth = Mathf.Max(1f, (content.width - gap) * MapCardShare);
            var companyWidth = Mathf.Max(1f, content.width - gap - mapWidth);
            var y = content.yMax - header - gap;
            var map = new Rect(content.xMin, y - cardHeight, mapWidth, cardHeight);
            var company = new Rect(map.xMax + gap, y - cardHeight, companyWidth, cardHeight);
            var notice = new Rect(content.xMin, map.yMin - gap - noticeHeight, content.width, noticeHeight);
            return new Metrics(
                scale,
                padding,
                paddingY,
                frame,
                content,
                map,
                company,
                notice,
                ShellTypography.Brand,
                ShellTypography.Heading,
                ShellTypography.Body,
                ShellTypography.Button,
                ShellTypography.Caption,
                cardHeight,
                overflow);
        }

        public static float CanvasScale(float screenWidth, float screenHeight)
        {
            return MapHudLayout.CanvasScale(
                screenWidth,
                screenHeight,
                new Vector2(ReferenceWidth, ReferenceHeight),
                Match);
        }

        public static bool Contains(Rect outer, Rect inner)
        {
            return inner.xMin >= outer.xMin - 0.5f &&
                   inner.yMin >= outer.yMin - 0.5f &&
                   inner.xMax <= outer.xMax + 0.5f &&
                   inner.yMax <= outer.yMax + 0.5f;
        }

        public static bool LabelFits(string text, int canvasFontSize, float canvasWidth)
        {
            return MapHudLayout.FitsOneLine(text, canvasFontSize, canvasWidth);
        }

        /// <summary>
        /// Canvas width left for a card's title and caption after the motif and padding.
        /// </summary>
        public static float CardTextWidth(float cardWidth, float canvasScale)
        {
            var scale = canvasScale < 0.0001f ? 1f : canvasScale;
            return cardWidth / scale - ShellTypography.Motif - ShellTypography.CardPad * 2f - 16f;
        }

        static Rect Normalize(float screenWidth, float screenHeight, Rect safeArea)
        {
            if (safeArea.width < 1f || safeArea.height < 1f)
                return new Rect(0f, 0f, Mathf.Max(1f, screenWidth), Mathf.Max(1f, screenHeight));

            return safeArea;
        }
    }
}
