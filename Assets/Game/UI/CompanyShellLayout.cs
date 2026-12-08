using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Landscape geometry for the company overview, in the frame between the shared top bar and
    /// the tab bar. The overview card fills the top of the frame; the Market action sits under it.
    /// The top bar carries the brand, so the column has no title block of its own.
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
            public readonly Rect MarketButton;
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
                Rect marketButton,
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
                MarketButton = marketButton;
                BodySize = bodySize;
                StatusSize = statusSize;
                ButtonLabelSize = buttonLabelSize;
                ButtonHeight = buttonHeight;
                Overflow = overflow;
            }
        }

        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea)
        {
            var scale = ShellFrameLayout.CanvasScale(screenWidth, screenHeight);
            if (scale < 0.0001f)
                scale = 1f;

            var frame = ShellFrameLayout.Frame(screenWidth, screenHeight, safeArea);
            var padding = ShellTypography.Padding * scale;
            // Landscape height is the scarce side, so the vertical inset is the header gap, not the block gap.
            var paddingY = ShellTypography.HeaderGap * scale;
            var content = new Rect(
                frame.xMin + padding,
                frame.yMin + paddingY,
                Mathf.Max(1f, frame.width - padding * 2f),
                Mathf.Max(1f, frame.height - paddingY * 2f));
            var buttonHeight = Mathf.Max(ShellTypography.ActionHeight * scale, ShellFrameLayout.MinButtonPixels);
            var gap = ShellTypography.BlockGap * scale;
            var reserved = buttonHeight + gap;
            var room = Mathf.Max(0f, content.height - reserved);
            var overview = Mathf.Clamp(
                room,
                Mathf.Min(ShellTypography.OverviewMin * scale, room),
                Mathf.Min(ShellTypography.OverviewMax * scale, room));
            var overflow = ShellTypography.OverviewMin * scale + reserved > content.height + 1f;
            var notice = new Rect(content.xMin, content.yMax - overview, content.width, overview);
            var market = new Rect(content.xMin, notice.yMin - gap - buttonHeight, content.width, buttonHeight);
            return new Metrics(
                scale,
                padding,
                paddingY,
                frame,
                content,
                notice,
                market,
                ShellTypography.Body,
                ShellTypography.Section,
                ShellTypography.Button,
                buttonHeight,
                overflow);
        }
    }
}
