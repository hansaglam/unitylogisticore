using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the Daily screen (günlük ödüller), opened from the Company screen over the
    /// band between the shared top bar and the tab bar (<see cref="ShellFrameLayout.Frame"/>, inside the safe
    /// area). Sizes are points, as in <see cref="FacilityStaffLayout"/>. Landscape: a header (icon, title, the note,
    /// demo mark, close); on the left the login reward: its title with the streak, the week's seven days with what each
    /// brings, and under them today's reward large, beside its claim button; on the right the three daily quests (title
    /// with the reset countdown, one row per quest: its picture, words and claim button). Every control is at least
    /// <see cref="TouchPoints"/> square.
    /// </summary>
    public static class DailyLayout
    {
        public const int Days = 7;
        public const int Quests = 3;

        public const float MarginPoints = 10f;
        public const float TouchPoints = 44f;
        public const float HeaderPoints = 44f;
        public const float PadPoints = 10f;
        public const float GapPoints = 8f;
        public const float SectionPoints = 22f;
        public const float TileGapPoints = 4f;
        public const float RowGapPoints = 6f;
        public const float ClaimButtonPoints = 44f;
        public const float RowButtonWidthPoints = 84f;
        public const float RowButtonShare = 0.23f;
        public const float LoginShare = 0.52f;

        /// <summary>The week's share of the height under its title; today's reward takes the rest.</summary>
        public const float WeekShare = 0.45f;

        /// <summary>The seventh day is this much wider than the others: it is the big one.</summary>
        public const float LastDayWeight = 1.35f;

        /// <summary>A quest's picture takes at most this share of its row's width.</summary>
        public const float QuestPictureShare = 0.17f;

        /// <summary>The "›" of a row that leads somewhere.</summary>
        public const float QuestGoPoints = 14f;

        public const float TitlePoints = 16f;
        public const float SectionTextPoints = 14f;
        public const float BodyPoints = 13f;
        public const float CaptionPoints = 12f;
        public const float ButtonPoints = 14f;

        /// <summary>The smallest type the screen draws, in points.</summary>
        public const float MinReadablePoints = 12f;

        public readonly struct Metrics
        {
            public readonly Rect Frame;
            public readonly Rect Panel;
            public readonly Rect Header;
            public readonly Rect Close;
            public readonly Rect Note;
            public readonly Rect Login;
            public readonly Rect LoginTitle;
            public readonly Rect Streak;
            public readonly Rect Claim;

            /// <summary>Today's reward: its card, its picture and the two lines over the claim button.</summary>
            public readonly Rect Today;
            public readonly Rect TodayPicture;
            public readonly Rect TodayTitle;
            public readonly Rect TodayNext;
            public readonly Rect QuestColumn;
            public readonly Rect QuestTitle;
            readonly Rect[] _tiles;
            readonly Rect[] _rows;
            readonly Rect[] _rowButtons;
            readonly Rect[] _rowPictures;
            public readonly float Point;
            public readonly float CanvasScale;
            public readonly float Touch;

            public Metrics(
                Rect frame,
                Rect panel,
                Rect header,
                Rect close,
                Rect note,
                Rect login,
                Rect loginTitle,
                Rect streak,
                Rect claim,
                Rect today,
                Rect todayPicture,
                Rect todayTitle,
                Rect todayNext,
                Rect questColumn,
                Rect questTitle,
                Rect[] tiles,
                Rect[] rows,
                Rect[] rowButtons,
                Rect[] rowPictures,
                float point,
                float canvasScale,
                float touch)
            {
                Frame = frame;
                Panel = panel;
                Header = header;
                Close = close;
                Note = note;
                Login = login;
                LoginTitle = loginTitle;
                Streak = streak;
                Claim = claim;
                Today = today;
                TodayPicture = todayPicture;
                TodayTitle = todayTitle;
                TodayNext = todayNext;
                QuestColumn = questColumn;
                QuestTitle = questTitle;
                _tiles = tiles;
                _rows = rows;
                _rowButtons = rowButtons;
                _rowPictures = rowPictures;
                Point = point;
                CanvasScale = canvasScale;
                Touch = touch;
            }

            public Rect Tile(int index)
            {
                return _tiles != null && index >= 0 && index < _tiles.Length ? _tiles[index] : default;
            }

            public Rect Row(int index)
            {
                return _rows != null && index >= 0 && index < _rows.Length ? _rows[index] : default;
            }

            public Rect RowButton(int index)
            {
                return _rowButtons != null && index >= 0 && index < _rowButtons.Length ? _rowButtons[index] : default;
            }

            public Rect RowPicture(int index)
            {
                return _rowPictures != null && index >= 0 && index < _rowPictures.Length ? _rowPictures[index] : default;
            }

            /// <summary>Canvas units for a size given in points.</summary>
            public float Canvas(float points)
            {
                return points * Point / CanvasScale;
            }

            public int CanvasFont(float points)
            {
                return Mathf.Max(1, Mathf.RoundToInt(Canvas(points)));
            }
        }

        public static Metrics Evaluate(float screenWidth, float screenHeight, Rect safeArea)
        {
            var frame = ShellFrameLayout.Frame(screenWidth, screenHeight, safeArea);
            var point = MapCommandLayout.PointScale(screenWidth, screenHeight);
            var scale = ShellFrameLayout.CanvasScale(screenWidth, screenHeight);
            if (scale < 0.0001f)
                scale = 1f;
            var touch = TouchPoints * point;
            var margin = MarginPoints * point;
            if (margin * 2f > frame.width || margin * 2f > frame.height)
                margin = 0f;
            var panel = Rect.MinMaxRect(frame.xMin + margin, frame.yMin + margin, frame.xMax - margin, frame.yMax - margin);

            var pad = PadPoints * point;
            var gap = GapPoints * point;
            var headerH = Mathf.Max(touch, HeaderPoints * point);
            var header = new Rect(panel.xMin, panel.yMax - headerH, panel.width, headerH);
            var close = new Rect(panel.xMax - touch, panel.yMax - touch, touch, touch);
            // The header's middle: right of the title, left of the demo mark.
            var note = Rect.MinMaxRect(header.xMin + 216f * point, header.yMin, Mathf.Max(header.xMin + 217f * point, close.xMin - 62f * point), header.yMax);

            var bodyTop = header.yMin;
            var bodyBottom = panel.yMin + pad;
            var bodyH = Mathf.Max(1f, bodyTop - bodyBottom);
            var bodyW = Mathf.Max(1f, panel.width - pad * 2f - gap);
            var loginW = bodyW * LoginShare;
            var login = new Rect(panel.xMin + pad, bodyBottom, loginW, bodyH);
            var quests = new Rect(login.xMax + gap, bodyBottom, bodyW - loginW, bodyH);
            var sectionH = SectionPoints * point;
            var under = 2f * point;

            // Login: the title with the streak at its right, the week, today's reward.
            var loginTitle = new Rect(login.xMin, login.yMax - sectionH, login.width * 0.5f, sectionH);
            var streak = new Rect(loginTitle.xMax, loginTitle.yMin, login.xMax - loginTitle.xMax, sectionH);
            var between = RowGapPoints * point;
            var rest = Mathf.Max(1f, loginTitle.yMin - under - login.yMin - between);
            var tileH = rest * WeekShare;
            var tileGap = TileGapPoints * point;
            var tileW = Mathf.Max(1f, (login.width - tileGap * (Days - 1)) / (Days - 1 + LastDayWeight));
            var tileY = loginTitle.yMin - under - tileH;
            var tiles = new Rect[Days];
            for (var i = 0; i < Days; i++)
                tiles[i] = new Rect(login.xMin + i * (tileW + tileGap), tileY, i == Days - 1 ? tileW * LastDayWeight : tileW, tileH);

            var today = Rect.MinMaxRect(login.xMin, login.yMin, login.xMax, tileY - between);
            var inner = Mathf.Min(8f * point, today.height * 0.07f);
            var side = Mathf.Max(1f, today.height - inner);
            var todayPicture = new Rect(today.xMin + inner * 0.5f, today.yMin + inner * 0.5f, side, side);
            var wordsX = todayPicture.xMax + pad;
            var claimH = Mathf.Max(touch, ClaimButtonPoints * point);
            var claim = Rect.MinMaxRect(wordsX, today.yMin + inner, today.xMax - inner, today.yMin + inner + claimH);
            var words = Rect.MinMaxRect(wordsX, claim.yMax, claim.xMax, today.yMax - inner * 0.5f);
            var todayTitle = Rect.MinMaxRect(words.xMin, words.yMin + words.height * 0.44f, words.xMax, words.yMax);
            var todayNext = Rect.MinMaxRect(words.xMin, words.yMin, words.xMax, todayTitle.yMin);

            // Quests: title (with the reset countdown at its right), then three rows.
            var questTitle = new Rect(quests.xMin, quests.yMax - sectionH, quests.width, sectionH);
            var rowsTop = questTitle.yMin - under;
            // A low frame (a phone with tall safe-area insets) takes from the gaps, never from a row's touch height.
            var rowGap = Mathf.Clamp((rowsTop - quests.yMin - touch * Quests) / (Quests - 1), point, RowGapPoints * point);
            var rowH = Mathf.Max(touch, (rowsTop - quests.yMin - rowGap * (Quests - 1)) / Quests);
            var rows = new Rect[Quests];
            var buttons = new Rect[Quests];
            var pictures = new Rect[Quests];
            var buttonW = Mathf.Clamp(quests.width * RowButtonShare, touch, RowButtonWidthPoints * point);
            var pictureSize = Mathf.Min(rowH - 6f * point, quests.width * QuestPictureShare);
            for (var i = 0; i < Quests; i++)
            {
                var y = rowsTop - (i + 1) * rowH - i * rowGap;
                rows[i] = new Rect(quests.xMin, y, quests.width, rowH);
                var buttonH = Mathf.Min(rowH, touch);
                buttons[i] = new Rect(rows[i].xMax - pad * 0.5f - buttonW, y + (rowH - buttonH) * 0.5f, buttonW, buttonH);
                pictures[i] = new Rect(rows[i].xMin + 4f * point, y + (rowH - pictureSize) * 0.5f, pictureSize, pictureSize);
            }

            return new Metrics(
                frame, panel, header, close, note, login, loginTitle, streak, claim, today, todayPicture, todayTitle, todayNext, quests, questTitle,
                tiles, rows, buttons, pictures, point, scale, touch);
        }
    }
}
