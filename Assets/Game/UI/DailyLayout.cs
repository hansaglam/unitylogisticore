using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Screen-pixel geometry for the Daily screen (günlük ödüller), opened from the Company screen over the
    /// band between the shared top bar and the tab bar (<see cref="ShellFrameLayout.Frame"/>, inside the safe
    /// area). Sizes are points, as in <see cref="FacilityStaffLayout"/>. Landscape: a header (icon, title, demo
    /// mark, close); on the left the login reward strip (title, streak line, seven day tiles, claim button);
    /// on the right the three daily quests (title with the reset countdown, one row per quest with a claim
    /// button); a note line along the bottom. Every control is at least <see cref="TouchPoints"/> square.
    /// </summary>
    public static class DailyLayout
    {
        public const int Days = 7;
        public const int Quests = 3;

        public const float MarginPoints = 10f;
        public const float TouchPoints = 44f;
        public const float HeaderPoints = 44f;
        public const float NotePoints = 22f;
        public const float PadPoints = 10f;
        public const float GapPoints = 8f;
        public const float SectionPoints = 26f;
        public const float StreakPoints = 22f;
        public const float TileGapPoints = 4f;
        public const float RowGapPoints = 6f;
        public const float ClaimButtonPoints = 44f;
        public const float RowButtonWidthPoints = 96f;
        public const float LoginShare = 0.46f;

        /// <summary>The room a quest row keeps for its longest title before its button takes its full width.</summary>
        const float TitleRoomPoints = 287f;

        /// <summary>A quest row's type icon, and the "›" of a row that leads somewhere.</summary>
        public const float QuestIconPoints = 20f;
        public const float QuestGoPoints = 16f;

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
            public readonly Rect QuestColumn;
            public readonly Rect QuestTitle;
            readonly Rect[] _tiles;
            readonly Rect[] _rows;
            readonly Rect[] _rowButtons;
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
                Rect questColumn,
                Rect questTitle,
                Rect[] tiles,
                Rect[] rows,
                Rect[] rowButtons,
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
                QuestColumn = questColumn;
                QuestTitle = questTitle;
                _tiles = tiles;
                _rows = rows;
                _rowButtons = rowButtons;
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
            var noteH = NotePoints * point;
            var note = new Rect(panel.xMin + pad, panel.yMin + pad * 0.5f, Mathf.Max(1f, panel.width - pad * 2f), noteH);

            // The quest column needs its title and three full touch rows: a low frame gives up the gaps round the body.
            var need = (SectionPoints + GapPoints * 0.5f + (Quests - 1f)) * point + touch * Quests;
            var around = Mathf.Clamp((header.yMin - note.yMax - need) * 0.5f, 0f, gap);
            var bodyTop = header.yMin - around;
            var bodyBottom = note.yMax + around;
            var bodyH = Mathf.Max(1f, bodyTop - bodyBottom);
            var bodyW = Mathf.Max(1f, panel.width - pad * 2f - gap);
            var loginW = bodyW * LoginShare;
            var login = new Rect(panel.xMin + pad, bodyBottom, loginW, bodyH);
            var quests = new Rect(login.xMax + gap, bodyBottom, bodyW - loginW, bodyH);

            // Login: title, streak line, the seven tiles, the claim button.
            var sectionH = SectionPoints * point;
            var loginTitle = new Rect(login.xMin, login.yMax - sectionH, login.width, sectionH);
            var streakH = StreakPoints * point;
            var streak = new Rect(login.xMin, loginTitle.yMin - streakH, login.width, streakH);
            var claimH = Mathf.Max(touch, ClaimButtonPoints * point);
            var claim = new Rect(login.xMin, login.yMin, login.width, claimH);
            var tileGap = TileGapPoints * point;
            var tileTop = streak.yMin - gap * 0.5f;
            var tileBottom = claim.yMax + gap;
            var tileH = Mathf.Max(1f, tileTop - tileBottom);
            var tileW = Mathf.Max(1f, (login.width - tileGap * (Days - 1)) / Days);
            var tiles = new Rect[Days];
            for (var i = 0; i < Days; i++)
                tiles[i] = new Rect(login.xMin + i * (tileW + tileGap), tileBottom, tileW, tileH);

            // Quests: title (with the reset countdown at its right), then three rows.
            var questTitle = new Rect(quests.xMin, quests.yMax - sectionH, quests.width, sectionH);
            var rowsTop = questTitle.yMin - gap * 0.5f;
            // A low frame (a phone with tall safe-area insets) takes from the gaps, never from a row's touch height.
            var rowGap = Mathf.Clamp((rowsTop - quests.yMin - touch * Quests) / (Quests - 1), point, RowGapPoints * point);
            var rowH = Mathf.Max(touch, (rowsTop - quests.yMin - rowGap * (Quests - 1)) / Quests);
            var rows = new Rect[Quests];
            var buttons = new Rect[Quests];
            var buttonW = Mathf.Max(touch, Mathf.Min(RowButtonWidthPoints * point, quests.width - pad * 0.5f - TitleRoomPoints * point));
            for (var i = 0; i < Quests; i++)
            {
                var y = rowsTop - (i + 1) * rowH - i * rowGap;
                rows[i] = new Rect(quests.xMin, y, quests.width, rowH);
                var buttonH = Mathf.Min(rowH, Mathf.Max(touch, Mathf.Min(rowH - pad, touch * 1.1f)));
                buttons[i] = new Rect(rows[i].xMax - pad * 0.5f - buttonW, y + (rowH - buttonH) * 0.5f, buttonW, buttonH);
            }

            return new Metrics(
                frame, panel, header, close, note, login, loginTitle, streak, claim, quests, questTitle,
                tiles, rows, buttons, point, scale, touch);
        }
    }
}
