using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Landscape geometry for the company overview, inside the same frame as Home (between the
    /// shared top bar and the tab bar). The overview frame sits under the title; the Home and
    /// Market actions share one row under that frame.
    /// </summary>
    public static class CompanyShellLayout
    {
        public readonly struct Metrics
        {
            public readonly float CanvasScale;
            public readonly float Padding;
            public readonly float PaddingY;
            public readonly Rect Frame;
            public readonly Rect Content;
            public readonly Rect Notice;
            public readonly Rect HomeButton;
            public readonly Rect MarketButton;
            public readonly int BrandSize;
            public readonly int HeadingSize;
            public readonly int BodySize;
            public readonly int StatusSize;
            public readonly int ButtonLabelSize;
            public readonly float ButtonHeight;
            public readonly bool Overflow;

            public Metrics(
                float canvasScale,
                float padding,
                float paddingY,
                Rect frame,
                Rect content,
                Rect notice,
                Rect homeButton,
                Rect marketButton,
                int brandSize,
                int headingSize,
                int bodySize,
                int statusSize,
                int buttonLabelSize,
                float buttonHeight,
                bool overflow)
            {
                CanvasScale = canvasScale;
                Padding = padding;
                PaddingY = paddingY;
                Frame = frame;
                Content = content;
                Notice = notice;
                HomeButton = homeButton;
                MarketButton = marketButton;
                BrandSize = brandSize;
                HeadingSize = headingSize;
                BodySize = bodySize;
                StatusSize = statusSize;
                ButtonLabelSize = buttonLabelSize;
                ButtonHeight = buttonHeight;
                Overflow = overflow;
            }
        }

        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea)
        {
            var home = HomeShellLayout.Evaluate(screenWidth, screenHeight, safeArea);
            var scale = home.CanvasScale < 0.0001f ? 1f : home.CanvasScale;
            var content = home.Content;
            var header = ShellTypography.TitleBlock * scale;
            var buttonHeight = ShellTypography.ActionHeight * scale;
            var gap = ShellTypography.BlockGap * scale;
            var reserved = header + buttonHeight + gap * 2f;
            var room = Mathf.Max(0f, content.height - reserved);
            var overview = Mathf.Clamp(
                content.height * 0.42f,
                Mathf.Min(ShellTypography.OverviewMin * scale, room),
                Mathf.Min(ShellTypography.OverviewMax * scale, room));
            var overflow = overview + reserved > content.height + 1f;
            var top = content.yMax - header - gap;
            var notice = new Rect(content.xMin, top - overview, content.width, overview);
            var buttonWidth = Mathf.Max(1f, (content.width - gap) * 0.5f);
            var button = new Rect(
                content.xMin,
                notice.yMin - gap - buttonHeight,
                buttonWidth,
                buttonHeight);
            var market = new Rect(button.xMax + gap, button.y, buttonWidth, buttonHeight);
            return new Metrics(
                home.CanvasScale,
                home.Padding,
                home.PaddingY,
                home.Frame,
                content,
                notice,
                button,
                market,
                ShellTypography.Brand,
                ShellTypography.Heading,
                ShellTypography.Body,
                ShellTypography.Section,
                ShellTypography.Button,
                buttonHeight,
                overflow);
        }
    }
}
