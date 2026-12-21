using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Landscape geometry for the Company tab, in the frame between the shared top bar and the tab bar, in screen
    /// pixels (y up). One design pattern (owner, 21 Dec, item 2): the Company screen is one Fleet-style card. While
    /// it shows, the season notice ("The weekly leaderboard returns with a new season in January", v2.0) is a thin
    /// strip above the card (<see cref="Metrics.Band"/>, <see cref="Metrics.Announcement"/>). In the card
    /// (<see cref="Metrics.Notice"/>): the title row on top (<see cref="Metrics.Header"/>); under it on the left the
    /// company's identity (<see cref="Metrics.Identity"/>: name, level and XP bar, headquarters, founded), on the
    /// right Daily rewards with its countdown (<see cref="Metrics.DailyButton"/>) over the locked Marketplace
    /// (<see cref="Metrics.MarketButton"/>); at the bottom, across the whole card under both columns, one row of
    /// four stat tiles (<see cref="Metrics.Tiles"/>, the Company Score tile first, <see cref="Metrics.Score"/>;
    /// owner's decision 5, 21 Dec: on notch phones, 16:9 and 4:3 the tiles beside the column left no room for their
    /// captions or for "Marketplace · Coming soon"). Sizes are design points (<see cref="UiScale.Factor(float)"/>
    /// pixels each), as on the map's Fleet card; 844×390 is exactly the design. Pure arithmetic.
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
            public readonly float Point;
            public readonly Rect Header;
            public readonly Rect Identity;
            public readonly Rect Tiles;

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
                bool overflow,
                float point,
                Rect header,
                Rect identity,
                Rect tiles)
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
                Point = point;
                Header = header;
                Identity = identity;
                Tiles = tiles;
            }

            /// <summary>Canvas units per design point.</summary>
            public float Unit => Point / (CanvasScale < 0.0001f ? 1f : CanvasScale);

            /// <summary>The stat tile <paramref name="index"/> (0 to <see cref="TileCount"/> - 1) of the tiles row.</summary>
            public Rect Tile(int index)
            {
                var gap = TileGap * Point;
                var width = Mathf.Max(1f, (Tiles.width - gap * (TileCount - 1)) / TileCount);
                return new Rect(Tiles.xMin + index * (width + gap), Tiles.yMin, width, Tiles.height);
            }
        }

        /// <summary>The stat tiles: Company Score, this week, trucks, drivers (the data the client really has).</summary>
        public const int TileCount = 4;

        /// <summary>Design points: the frame's inset, the strip, the card's padding, its title row and gaps.</summary>
        public const float InsetX = 12f;
        public const float InsetY = 8f;
        public const float StripHeight = 32f;
        public const float StripGap = 6f;
        public const float CardPad = 12f;
        public const float HeaderHeight = 36f;
        public const float HeaderGap = 6f;
        public const float ColumnGap = 12f;
        public const float TileGap = 8f;
        public const float StackGap = 8f;

        /// <summary>The identity block: name, level and XP bar, then headquarters and founded as label over value.</summary>
        public const float IdentityHeight = 98f;
        public const float TileMin = 44f;
        public const float TileMax = 64f;

        /// <summary>
        /// The right column's width: this share of the card, between the two bounds (points), and never narrower
        /// than <see cref="LongestButtonLabel"/> needs beside its icon, while the identity keeps
        /// <see cref="IdentityMinWidth"/>.
        /// </summary>
        public const float RightShare = 0.36f;
        public const float RightMin = 200f;
        public const float RightMax = 320f;

        /// <summary>The longest label on the right column's buttons, in any language ("Marketplace · Coming soon").</summary>
        public const string LongestButtonLabel = "Marketplace \u00b7 Coming soon";

        /// <summary>Points beside a button's label: 12 before its 20 pt icon, 8 after it, 12 after the label.</summary>
        public const float ButtonLabelInset = 52f;

        /// <summary>The least width the identity keeps beside the right column (points).</summary>
        public const float IdentityMinWidth = 160f;

        /// <summary>The least a vertical gap (frame inset, strip gap, title gap) shrinks to on a short frame, in points.</summary>
        public const float MinGap = 2f;

        /// <summary>Points taken from each vertical gap so a <paramref name="framePoints"/> high frame still holds the body.</summary>
        internal readonly struct GapSqueeze
        {
            public readonly float InsetY;
            public readonly float StripGap;
            public readonly float HeaderGap;

            public GapSqueeze(float insetY, float stripGap, float headerGap)
            {
                InsetY = insetY;
                StripGap = stripGap;
                HeaderGap = headerGap;
            }
        }

        /// <summary>
        /// The body needs its top row (the identity beside two touch-high buttons and their gap), a gap and the
        /// smallest tiles. When the frame is shorter than that with the natural gaps, the shortfall is taken from the
        /// frame's two insets first, then the strip's gap, then the title's gap, none below <see cref="MinGap"/>.
        /// </summary>
        internal static GapSqueeze Squeeze(float framePoints, bool announcement, float point = 1f)
        {
            var need = TopRowHeight(point) + StackGap + TileMin;
            var strip = announcement ? StripHeight + StripGap : 0f;
            var natural = framePoints - InsetY * 2f - strip - CardPad * 2f - HeaderHeight - HeaderGap;
            var shortfall = need - natural;
            if (shortfall <= 0f)
                return default;

            var inset = Mathf.Min(shortfall * 0.5f, InsetY - MinGap);
            shortfall -= inset * 2f;
            var stripGap = 0f;
            if (announcement && shortfall > 0f)
            {
                stripGap = Mathf.Min(shortfall, StripGap - MinGap);
                shortfall -= stripGap;
            }

            var headerGap = shortfall > 0f ? Mathf.Min(shortfall, HeaderGap - MinGap) : 0f;
            return new GapSqueeze(inset, stripGap, headerGap);
        }

        /// <summary>
        /// The top row's least height in points at <paramref name="point"/> pixels per point: the identity, or the two
        /// buttons and their gap, each button a touch target and at least <see cref="ShellFrameLayout.MinButtonPixels"/>.
        /// </summary>
        public static float TopRowHeight(float point)
        {
            var button = Mathf.Max(UiMetrics.MinTouch, ShellFrameLayout.MinButtonPixels / Mathf.Max(0.0001f, point));
            return Mathf.Max(IdentityHeight, button * 2f + StackGap);
        }

        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea, bool announcement = false)
        {
            var scale = ShellFrameLayout.CanvasScale(screenWidth, screenHeight);
            if (scale < 0.0001f)
                scale = 1f;
            var p = UiScale.Factor(screenHeight);
            var unit = p / scale;

            var frame = ShellFrameLayout.Frame(screenWidth, screenHeight, safeArea);
            var padding = InsetX * p;
            // A frame shortened by the safe area (2868×1320 with 60 px insets top and bottom) gives back the
            // vertical gaps first, down to MinGap each, so the identity and the tiles keep their sizes.
            var squeeze = Squeeze(frame.height / p, announcement, p);
            var insetY = InsetY - squeeze.InsetY;
            var stripGap = StripGap - squeeze.StripGap;
            var headerGap = HeaderGap - squeeze.HeaderGap;
            var paddingY = insetY * p;
            var content = new Rect(
                frame.xMin + padding,
                frame.yMin + paddingY,
                Mathf.Max(1f, frame.width - padding * 2f),
                Mathf.Max(1f, frame.height - paddingY * 2f));

            // The season strip on top while it shows; the card takes the rest.
            var stripH = announcement ? StripHeight * p : 0f;
            var band = new Rect(content.xMin, content.yMax - stripH, content.width, stripH);
            var cardTop = announcement ? band.yMin - stripGap * p : content.yMax;
            var card = Rect.MinMaxRect(content.xMin, content.yMin, content.xMax, Mathf.Max(content.yMin + 1f, cardTop));

            var pad = CardPad * p;
            var inner = Rect.MinMaxRect(card.xMin + pad, card.yMin + pad, card.xMax - pad, Mathf.Max(card.yMin + pad + 1f, card.yMax - pad));
            var header = new Rect(inner.xMin, inner.yMax - HeaderHeight * p, inner.width, HeaderHeight * p);
            var body = Rect.MinMaxRect(inner.xMin, inner.yMin, inner.xMax, Mathf.Max(inner.yMin + 1f, header.yMin - headerGap * p));

            // The tiles: one row across the whole card at the bottom; the identity and the column above them.
            var tilesH = Mathf.Clamp(body.height - TopRowHeight(p) * p - StackGap * p, TileMin * p, TileMax * p);
            var tiles = new Rect(body.xMin, body.yMin, body.width, tilesH);
            var top = Rect.MinMaxRect(body.xMin, Mathf.Min(body.yMax - 1f, tiles.yMax + StackGap * p), body.xMax, body.yMax);

            var buttonLabelSize = UiType.CardTitleStrong.FontSize(unit);
            var labelNeed = (LongestButtonLabel.Length * buttonLabelSize * 0.62f + ButtonLabelInset * unit) * scale + 1f;
            var rightW = Mathf.Clamp(top.width * RightShare, RightMin * p, RightMax * p);
            rightW = Mathf.Max(rightW, labelNeed);
            rightW = Mathf.Min(rightW, top.width - (ColumnGap + IdentityMinWidth) * p);
            var right = new Rect(top.xMax - rightW, top.yMin, rightW, top.height);
            var identity = Rect.MinMaxRect(top.xMin, top.yMin, Mathf.Max(top.xMin + 1f, right.xMin - ColumnGap * p), top.yMax);
            var stackH = Mathf.Max(1f, (right.height - StackGap * p) * 0.5f);
            var daily = new Rect(right.xMin, right.yMax - stackH, right.width, stackH);
            var market = new Rect(right.xMin, right.yMin, right.width, stackH);
            var overflow = identity.height < IdentityHeight * p - 0.5f
                || stackH < Mathf.Max(UiMetrics.MinTouch * p, ShellFrameLayout.MinButtonPixels) - 0.5f;

            var gap = TileGap * p;
            var tileW = Mathf.Max(1f, (tiles.width - gap * (TileCount - 1)) / TileCount);
            var score = new Rect(tiles.xMin, tiles.yMin, tileW, tiles.height);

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
                band,
                stripH,
                UiType.Body.FontSize(unit),
                UiType.Balance.FontSize(unit),
                UiType.CardTitleStrong.FontSize(unit),
                stackH,
                overflow,
                p,
                header,
                identity,
                tiles);
        }
    }
}
