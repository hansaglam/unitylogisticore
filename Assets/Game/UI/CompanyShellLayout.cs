using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Landscape geometry for the company overview, in the frame between the shared top bar and
    /// the tab bar. The top bar carries the brand, so the column has no title block of its own.
    /// A band at the top holds the Company Score tile (total and this week's score, day 7) and, while
    /// it shows, the weekly leaderboard notice next to it (v2.0: "The weekly leaderboard returns with a
    /// new season in January", where the leaderboard will be). The overview card fills the middle; the
    /// Daily rewards and Market actions sit side by side under it.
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
            public readonly Rect DailyButton;
            public readonly Rect Score;
            public readonly Rect Band;
            public readonly Rect Announcement;
            public readonly float AnnouncementHeight;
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
                Rect dailyButton,
                Rect score,
                Rect band,
                Rect announcement,
                float announcementHeight,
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
                DailyButton = dailyButton;
                Score = score;
                Band = band;
                Announcement = announcement;
                AnnouncementHeight = announcementHeight;
                BodySize = bodySize;
                StatusSize = statusSize;
                ButtonLabelSize = buttonLabelSize;
                ButtonHeight = buttonHeight;
                Overflow = overflow;
            }
        }

        /// <summary>The notice band: two lines of body type with its padding.</summary>
        public const float AnnouncementCanvasHeight = ShellTypography.NoticeCard;

        /// <summary>The score tile's width: the icon and two caption-over-number columns.</summary>
        public const float ScoreCanvasWidth = 720f;

        /// <summary>The most of the band the score tile takes, so the notice keeps two readable lines.</summary>
        public const float ScoreMaxShare = 0.42f;

        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea, bool announcement = false)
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
            // The top band is always there: it holds the score tile, and the notice beside it while it shows.
            var bandH = Mathf.Max(AnnouncementCanvasHeight * scale, ShellFrameLayout.MinButtonPixels);
            var announcementH = announcement ? bandH : 0f;
            var reserved = buttonHeight + gap + bandH + gap;
            var room = Mathf.Max(0f, content.height - reserved);
            var overview = Mathf.Clamp(
                room,
                Mathf.Min(ShellTypography.OverviewMin * scale, room),
                Mathf.Min(ShellTypography.OverviewMax * scale, room));
            var overflow = ShellTypography.OverviewMin * scale + reserved > content.height + 1f;
            var band = new Rect(content.xMin, content.yMax - bandH, content.width, bandH);
            var scoreW = Mathf.Min(ScoreCanvasWidth * scale, content.width * ScoreMaxShare);
            var score = new Rect(content.xMin, band.yMin, scoreW, bandH);
            var notice = announcement
                ? new Rect(score.xMax + gap, band.yMin, Mathf.Max(1f, content.xMax - score.xMax - gap), bandH)
                : new Rect(score.xMax + gap, content.yMax, Mathf.Max(1f, content.xMax - score.xMax - gap), 0f);
            var overviewTop = band.yMin - gap;
            var card = new Rect(content.xMin, overviewTop - overview, content.width, overview);
            var half = Mathf.Max(1f, (content.width - gap) * 0.5f);
            var actionsY = card.yMin - gap - buttonHeight;
            var daily = new Rect(content.xMin, actionsY, half, buttonHeight);
            var market = new Rect(daily.xMax + gap, actionsY, Mathf.Max(1f, content.xMax - daily.xMax - gap), buttonHeight);
            return new Metrics(
                scale,
                padding,
                paddingY,
                frame,
                content,
                card,
                market,
                daily,
                score,
                band,
                notice,
                announcementH,
                ShellTypography.Body,
                ShellTypography.Section,
                ShellTypography.Button,
                buttonHeight,
                overflow);
        }
    }
}
