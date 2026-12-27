using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Landscape geometry for the Company tab, in the frame between the shared top bar and the tab bar, in screen
    /// pixels (y up). One design pattern (owner, 21 Dec, item 2): the Company screen is one Fleet-style card. While
    /// it shows, the season notice ("The weekly leaderboard returns soon with a new season", v2.0) is a thin
    /// strip above the card (<see cref="Metrics.Band"/>, <see cref="Metrics.Announcement"/>). The card
    /// (<see cref="Metrics.Notice"/>) opens with the company's own depot at dusk, from its upper left corner to the
    /// right column (<see cref="Metrics.Scene"/>, 25 Dec); the words stand on its dark left side: the title row
    /// (<see cref="Metrics.Header"/>) over the company's identity (<see cref="Metrics.Identity"/>: badges, name, level
    /// and XP bar, headquarters, founded). On the right a tall Daily rewards card with its picture and countdown
    /// (<see cref="Metrics.DailyButton"/>), over the locked Marketplace (<see cref="Metrics.MarketButton"/>) once that
    /// shows (<see cref="Marketplace"/>); at the bottom, across the whole card under both columns, one row of four stat tiles (<see cref="Metrics.Tiles"/>, the
    /// Company Score tile first, <see cref="Metrics.Score"/>; owner's decision 5, 21 Dec). Sizes are design points
    /// (<see cref="UiScale.Factor(float)"/> pixels each), as on the map's Fleet card; 844×390 is exactly the design.
    /// Pure arithmetic.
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

            /// <summary>Where the depot's picture shows: the card's upper left, down to just above the tiles.</summary>
            public readonly Rect Scene;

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
                Rect tiles,
                Rect scene)
            {
                Scene = scene;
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

        /// <summary>
        /// How the depot's picture (<see cref="CompanyPictures"/>, its whole size) lies over <see cref="Metrics.Scene"/>:
        /// against the scene's right edge, as large as it can be while its trucks and its name board stay clear of the
        /// words and the roof line in sight. What it does not cover on its left is the card's own dark; a high scene shows more of its sky.
        /// </summary>
        public static Rect Picture(Metrics m)
        {
            const float shape = CompanyPictures.Width / (float)CompanyPictures.Yard;
            var scene = m.Scene;
            var clear = scene.xMax - m.Identity.xMax - WordsClear * m.Point;
            var wide = Mathf.Min(clear / (1f - CompanyPictures.TrucksFrom), scene.height * shape / LeastSeen);
            wide = Mathf.Max(wide, scene.height * shape * 0.5f);
            var high = wide / shape;
            var below = Mathf.Max(0f, high - scene.height) * CutBelow;
            return new Rect(scene.xMax - wide, scene.yMin - below, wide, wide * CompanyPictures.Height / CompanyPictures.Width);
        }

        /// <summary>The company's name board in the picture, on the screen.</summary>
        public static Rect Board(Metrics m)
        {
            var picture = Picture(m);
            var share = CompanyPictures.Board;
            return new Rect(picture.xMin + share.x * picture.width, picture.yMin + share.y * picture.height, share.width * picture.width, share.height * picture.height);
        }

        /// <summary>
        /// The badges' button at the scene's upper right, as high as the Daily card beside it: with its caption
        /// (<paramref name="full"/>, <paramref name="wide"/> points) while that stays clear of the name board and the
        /// words, else <paramref name="narrow"/>.
        /// </summary>
        public static Rect Badges(Metrics m, float wide, float narrow, out bool full)
        {
            var p = m.Point;
            var high = UiMetrics.MinTouch * p;
            var right = m.Scene.xMax - 4f * p;
            var bottom = m.Notice.yMax - CardPad * p - high;
            var board = Board(m);
            var from = bottom >= board.yMax + BadgesClear * p ? m.Identity.xMax + BadgesClear * p : board.xMax + BadgesClear * p;
            full = right - wide * p >= from;
            var w = (full ? wide : narrow) * p;
            return new Rect(right - w, bottom, w, high);
        }

        const float BadgesClear = 5f;

        /// <summary>Points between the words' column and the first truck; the least share of the yard's height that shows; how much of the cut is at its foot.</summary>
        const float WordsClear = 5f;
        const float LeastSeen = 0.8f;
        const float CutBelow = 0.2f;

        /// <summary>
        /// Whether the locked Marketplace shows under the Daily card. Off until the market itself comes (v2.3; owner,
        /// 27 Dec): the Daily card has the whole column.
        /// </summary>
        public static bool Marketplace { get; internal set; }

        /// <summary>The stat tiles: Company Score, this week, trucks, drivers (the data the client really has).</summary>
        public const int TileCount = 4;

        /// <summary>Design points: the frame's inset, the strip, the card's padding, its title row and gaps.</summary>
        public const float InsetX = 12f;
        public const float InsetY = 8f;
        public const float StripHeight = 32f;
        public const float StripGap = 6f;
        public const float CardPad = 12f;
        public const float HeaderHeight = 16f;
        public const float ColumnGap = 12f;
        public const float TileGap = 8f;
        public const float StackGap = 8f;

        /// <summary>
        /// The identity block at its fullest: a row of badges, the name, level and XP bar, then headquarters and
        /// founded as label over value.
        /// </summary>
        public const float IdentityHeight = 117f;
        public const float TileMin = 44f;
        public const float TileMax = 54f;

        /// <summary>The Daily card shows the reward's picture beside three lines; it never gets lower than this.</summary>
        public const float DailyMin = 80f;

        /// <summary>
        /// The right column's width: this share of the card, between the two bounds (points). The lower one holds
        /// "Marketplace · Coming soon" beside its lock and the Daily card's lines beside its picture in every language.
        /// </summary>
        public const float RightShare = 0.325f;
        public const float RightMin = 248f;
        public const float RightMax = 272f;

        /// <summary>The column the words take on the picture's dark side: this share of the picture, between the bounds.</summary>
        public const float WordsShare = 0.40f;
        public const float WordsMin = 176f;
        public const float WordsMax = 232f;

        /// <summary>The least a vertical gap (frame inset, strip gap) shrinks to on a short frame, in points.</summary>
        public const float MinGap = 2f;

        /// <summary>Points taken from each vertical gap so a <paramref name="framePoints"/> high frame still holds the body.</summary>
        internal readonly struct GapSqueeze
        {
            public readonly float InsetY;
            public readonly float StripGap;

            public GapSqueeze(float insetY, float stripGap)
            {
                InsetY = insetY;
                StripGap = stripGap;
            }
        }

        /// <summary>
        /// The body needs its top row (the words beside the Daily card and the Marketplace), a gap and the smallest
        /// tiles. When the frame is shorter than that with the natural gaps, the shortfall is taken from the frame's
        /// two insets first, then the strip's gap, neither below <see cref="MinGap"/>.
        /// </summary>
        internal static GapSqueeze Squeeze(float framePoints, bool announcement, float point = 1f)
        {
            var need = TopRowHeight(point) + StackGap + TileMin;
            var strip = announcement ? StripHeight + StripGap : 0f;
            var natural = framePoints - InsetY * 2f - strip - CardPad * 2f;
            var shortfall = need - natural;
            if (shortfall <= 0f)
                return default;

            var inset = Mathf.Min(shortfall * 0.5f, InsetY - MinGap);
            shortfall -= inset * 2f;
            var stripGap = 0f;
            if (announcement && shortfall > 0f)
            {
                stripGap = Mathf.Min(shortfall, StripGap - MinGap);
            }

            return new GapSqueeze(inset, stripGap);
        }

        /// <summary>
        /// The top row's least height in points at <paramref name="point"/> pixels per point: the title over the
        /// identity, or the Daily card (over the Marketplace while that shows).
        /// </summary>
        public static float TopRowHeight(float point)
        {
            return Mathf.Max(HeaderHeight + IdentityHeight, Marketplace ? DailyMin + StackGap + MarketHeight(point) : DailyMin);
        }

        /// <summary>The Marketplace's height in points: a touch target of at least <see cref="ShellFrameLayout.MinButtonPixels"/>.</summary>
        static float MarketHeight(float point)
        {
            return Mathf.Max(UiMetrics.MinTouch, ShellFrameLayout.MinButtonPixels / Mathf.Max(0.0001f, point));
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

            // The tiles: one row across the whole card at the bottom; the picture and the column above them.
            var tilesH = Mathf.Clamp(inner.height - TopRowHeight(p) * p - StackGap * p, TileMin * p, TileMax * p);
            var tiles = new Rect(inner.xMin, inner.yMin, inner.width, tilesH);
            var top = Rect.MinMaxRect(inner.xMin, Mathf.Min(inner.yMax - 1f, tiles.yMax + StackGap * p), inner.xMax, inner.yMax);

            var rightW = Mathf.Clamp(top.width * RightShare, RightMin * p, RightMax * p);
            var right = new Rect(top.xMax - rightW, top.yMin, rightW, top.height);
            var marketH = MarketHeight(p) * p;
            var market = Marketplace ? new Rect(right.xMin, right.yMin, right.width, marketH) : new Rect(right.xMin, right.yMin, 0f, 0f);
            var dailyBottom = Marketplace ? market.yMax + StackGap * p : right.yMin;
            var daily = Rect.MinMaxRect(right.xMin, dailyBottom, right.xMax, Mathf.Max(dailyBottom + 1f, right.yMax));

            // The picture runs out of the card's corner; the words keep the card's padding.
            var scene = Rect.MinMaxRect(card.xMin, top.yMin, Mathf.Max(card.xMin + 1f, right.xMin - ColumnGap * p), card.yMax);
            var wordsW = Mathf.Min(Mathf.Clamp(scene.width * WordsShare, WordsMin * p, WordsMax * p), scene.xMax - inner.xMin);
            var header = new Rect(inner.xMin, top.yMax - HeaderHeight * p, wordsW, HeaderHeight * p);
            var identity = Rect.MinMaxRect(inner.xMin, top.yMin, inner.xMin + wordsW, Mathf.Max(top.yMin + 1f, header.yMin));
            var overflow = identity.height < IdentityHeight * p - 0.5f || daily.height < DailyMin * p - 0.5f;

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
                marketH,
                overflow,
                p,
                header,
                identity,
                tiles,
                scene);
        }
    }
}
