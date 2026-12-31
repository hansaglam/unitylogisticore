using System;
using System.Collections.Generic;
using System.Text;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The headquarters screen's frame and rows (Ş9), as plain arithmetic so it also runs without Unity. The card is
    /// the management panel's compact frame (<see cref="MapManagementLayout.Compact"/>, the side panel Fleet and the
    /// city panel use), so the map stays in view on the left, down to the screen's lower edge: the tab bar waits behind
    /// the first run's curtain (<see cref="LogistiCore.UI.FirstRunCurtain"/>). Its rows are in design points from the
    /// card's top. Two faces (first minutes, 31 Dec): the list (title, one or two lines of copy dropped first on a short
    /// screen, the search field and the city pictures, two beside each other) and the chosen city (title, its large
    /// picture, what it is known for, the two free neighbours' pictures and the one primary button at the foot).
    /// </summary>
    public readonly struct MapHeadquartersLayout
    {
        public const float Pad = UiMetrics.PanelPad;
        public const float Gap = UiMetrics.GapCards;
        public const float TitleHeight = 25f;
        public const float BodyHeight = 30f;
        public const float SearchHeight = UiMetrics.SecondaryHeight;
        public const float StatusHeight = 16f;
        public const float ButtonHeight = UiMetrics.ActionHeight;

        /// <summary>A city's picture card in the list: at a phone's width nearly the whole banner shows.</summary>
        public const float Row = 68f;

        /// <summary>City cards beside each other.</summary>
        public const int Columns = 2;

        /// <summary>The line with the cargo the chosen city is known for.</summary>
        public const float FactsHeight = 20f;

        /// <summary>A free neighbour's picture: its name over its bonus.</summary>
        public const float NeighbourHeight = 50f;

        /// <summary>Two lines for a refusal, in the neighbours' place.</summary>
        public const float RefusalHeight = 32f;

        /// <summary>
        /// The card's least width in design points: the longest button label ("Kahramanmaraş merkezim olsun", 28
        /// characters of the 16 pt primary label at 0.62 em), and two city pictures wide enough for "Kahramanmaraş".
        /// </summary>
        public const float MinWidth = 340f;

        /// <summary>The most of the map's viewport the card may take, so the map stays in view on the left.</summary>
        public const float MaxViewportShare = 0.62f;

        /// <summary>The part of a row that must be in view for its name (on its upper edge) to read whole.</summary>
        public const float ReadableRow = NameTop + NameHeight + 4f;

        /// <summary>The name tag on a city's picture.</summary>
        public const float NameTop = 5f;
        public const float NameHeight = 20f;

        /// <summary>The fewest list rows the card keeps in view: one whole card and the next one down to its name.</summary>
        public const float MinListRows = 1f + ReadableRow / Row;

        /// <summary>One row and the gap under it.</summary>
        public const float RowStep = Row + Gap;

        /// <summary>
        /// Owner, 22 Dec: the list's height out of the <paramref name="available"/> room, so that no nameless strip of a
        /// row shows at its lower edge: whole rows, and one more only when its name reads.
        /// </summary>
        public static float FitList(float available)
        {
            if (available <= Row)
                return Mathf.Max(0f, available);
            var steps = Mathf.FloorToInt(available / RowStep);
            var rest = available - steps * RowStep;
            if (rest < ReadableRow)
                return steps * RowStep - Gap;
            return steps * RowStep + Mathf.Min(rest, Row);
        }

        /// <summary>
        /// Where the list comes to rest nearest to <paramref name="y"/>: a row at its top edge, or the list's end
        /// (<paramref name="max"/>). <paramref name="step"/> is a row with its gap, in the content's units.
        /// </summary>
        public static float RestAt(float y, float step, float max)
        {
            if (max <= 0f || step <= 0.0001f)
                return 0f;
            y = Mathf.Clamp(y, 0f, max);
            var row = Mathf.Round(y / step) * step;
            return row > max || max - y < Mathf.Abs(row - y) ? max : row;
        }

        MapHeadquartersLayout(Rect card, float pointPixels, bool body, float listHeight)
        {
            Card = card;
            PointPixels = pointPixels;
            ShowsBody = body;
            ListHeight = listHeight;
        }

        /// <summary>The card in screen pixels (y up), inside the map's viewport.</summary>
        public Rect Card { get; }

        /// <summary>Screen pixels per design point.</summary>
        public float PointPixels { get; }

        /// <summary>The card's width and height in design points.</summary>
        public float Width => Card.width / PointPixels;
        public float Height => Card.height / PointPixels;

        /// <summary>False on a short screen: the copy under the title gives its room to the list.</summary>
        public bool ShowsBody { get; }

        public float TitleTop => Pad;
        public float BodyTop => TitleTop + TitleHeight;
        public float SearchTop => ShowsBody ? BodyTop + BodyHeight + Gap : BodyTop + Gap;
        public float ListTop => SearchTop + SearchHeight + Gap;
        public float ListHeight { get; }

        // The chosen city, from the foot up: the button, the neighbours, their heading, the cargo; the picture gets the rest.
        public float ButtonTop => Height - Pad - ButtonHeight;
        public float NeighboursTop => ButtonTop - Gap - 2f - NeighbourHeight;
        public float PictureTop => BodyTop + 4f;

        /// <summary>The heading over the neighbours; without them the line (or a refusal) sits on the button.</summary>
        public float StatusTop(bool neighbours) => neighbours ? NeighboursTop - 3f - StatusHeight : ButtonTop - Gap - RefusalHeight;

        public float FactsTop(bool neighbours) => StatusTop(neighbours) - 4f - FactsHeight;

        public float PictureHeight(bool neighbours) => FactsTop(neighbours) - Gap - PictureTop;

        /// <summary>One of the two columns, in points.</summary>
        public float ColumnWidth => (Inner - Gap) / Columns;

        /// <summary>The width the rows, the search field and the button get: the card less its padding.</summary>
        public float Inner => Width - Pad * 2f;

        /// <summary>The list's least height: <see cref="MinListRows"/> cards with the gap between them.</summary>
        public static float MinList => Row * MinListRows + Gap;

        /// <summary>
        /// Akış-2 (2): where the chosen city and its two free neighbours must sit, in screen pixels: the map the HUD
        /// leaves free (<see cref="MapPlayArea.FreeMap"/>) left of this card, with the city panel's room for a dot's
        /// rings and its name (<see cref="MapCommandShell.CityWindow"/>).
        /// </summary>
        public static Rect MapWindow(float screenWidth, float screenHeight, Rect safeArea, float pointPixels)
        {
            var point = pointPixels > 0.0001f ? pointPixels : 1f;
            var free = MapPlayArea.FreeMap(screenWidth, screenHeight, safeArea, point);
            var card = Evaluate(screenWidth, screenHeight, safeArea, point).Card;
            var side = (MapCommandShell.CityNameRoomPoints + UiMetrics.Edge) * point;
            var top = (MapCityMarks.OuterRingPoints * 0.5f + MapMarkerLayer.SelectedName.Line + UiMetrics.Edge) * point;
            var right = card.width > 0f ? Mathf.Min(free.xMax, card.xMin) : free.xMax;
            var window = Rect.MinMaxRect(free.xMin + side, free.yMin + side, right - side, free.yMax - top);
            return window.width < 1f || window.height < 1f ? free : window;
        }

        /// <summary>
        /// The layout for a <paramref name="screenWidth"/> × <paramref name="screenHeight"/> screen at
        /// <paramref name="pointPixels"/> screen pixels per design point (<see cref="UiScale.Screen"/> in the game).
        /// </summary>
        public static MapHeadquartersLayout Evaluate(float screenWidth, float screenHeight, Rect safeArea, float pointPixels)
        {
            var safe = safeArea.width < 1f || safeArea.height < 1f ? new Rect(0f, 0f, screenWidth, screenHeight) : safeArea;
            var metrics = MapCommandLayout.Evaluate(screenWidth, screenHeight, safe, false);
            var card = MapManagementLayout.Compact(metrics.Viewport, metrics.FontPixels, MapCommandLayout.TouchPixels(screenWidth, screenHeight));
            var point = pointPixels > 0.0001f ? pointPixels : 1f;
            var width = Mathf.Min(Mathf.Max(card.width, MinWidth * point), metrics.Viewport.width * MaxViewportShare);
            if (width > card.width)
                card = new Rect(card.xMax - width, card.y, width, card.height);
            var height = card.height / point;
            var fixedRows = Pad + TitleHeight + Gap + SearchHeight + Gap + Pad;
            var body = height - fixedRows - BodyHeight - Gap >= MinList;
            var list = height - fixedRows - (body ? BodyHeight + Gap : 0f);
            return new MapHeadquartersLayout(card, point, body, FitList(list));
        }
    }

    /// <summary>The city list's order and search (Ş9): presentation only, every rule stays with the backend.</summary>
    public static class MapHeadquartersList
    {
        /// <summary>
        /// Folds <paramref name="text"/> for matching and ordering: lower case, Turkish and German letters to their
        /// plain Latin base (ç→c, ğ→g, ı/İ→i, ö→o, ş→s, ü→u, â→a, ä→a, ß→ss), so "izmir", "İzmir" and "IZMIR" match
        /// and Çanakkale sorts with the Cs whatever the player types.
        /// </summary>
        public static string Fold(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            var builder = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                switch (c)
                {
                    case 'İ':
                    case 'I':
                    case 'ı':
                    case 'Î':
                    case 'î':
                        builder.Append('i');
                        continue;
                    case 'Ç':
                    case 'ç':
                        builder.Append('c');
                        continue;
                    case 'Ğ':
                    case 'ğ':
                        builder.Append('g');
                        continue;
                    case 'Ö':
                    case 'ö':
                        builder.Append('o');
                        continue;
                    case 'Ş':
                    case 'ş':
                        builder.Append('s');
                        continue;
                    case 'Ü':
                    case 'ü':
                    case 'Û':
                    case 'û':
                        builder.Append('u');
                        continue;
                    case 'Â':
                    case 'â':
                    case 'Ä':
                    case 'ä':
                        builder.Append('a');
                        continue;
                    case 'ß':
                        builder.Append("ss");
                        continue;
                    case '̇':
                        continue;
                }

                builder.Append(char.ToLowerInvariant(c));
            }

            return builder.ToString().Trim();
        }

        /// <summary>
        /// True when <paramref name="city"/> matches the search <paramref name="query"/>: an empty query matches every
        /// city; otherwise the folded name in <paramref name="localeCode"/> or in Turkish contains it, or the plate
        /// starts with it ("06", "6").
        /// </summary>
        public static bool Matches(MapCity city, string query, string localeCode)
        {
            var folded = Fold(query);
            if (folded.Length == 0)
                return true;
            if (Fold(MapCities.Name(city, localeCode)).Contains(folded) || Fold(city.NameTr).Contains(folded))
                return true;
            if (city.Plate.StartsWith(folded, StringComparison.Ordinal))
                return true;
            var digits = folded.TrimStart('0');
            return digits.Length > 0 && city.Plate.TrimStart('0').StartsWith(digits, StringComparison.Ordinal);
        }

        /// <summary>The indexes into <see cref="MapCities.All"/> in alphabetical order of the name in <paramref name="localeCode"/>.</summary>
        public static int[] Order(string localeCode)
        {
            var cities = MapCities.All;
            var keys = new string[cities.Length];
            var order = new int[cities.Length];
            for (var i = 0; i < cities.Length; i++)
            {
                keys[i] = Fold(MapCities.Name(cities[i], localeCode));
                order[i] = i;
            }

            Array.Sort(order, (a, b) =>
            {
                var byName = string.CompareOrdinal(keys[a], keys[b]);
                return byName != 0 ? byName : a.CompareTo(b);
            });
            return order;
        }

        /// <summary>The <paramref name="order"/> entries that match <paramref name="query"/>, in order.</summary>
        public static List<int> Filter(int[] order, string query, string localeCode, List<int> into = null)
        {
            var result = into ?? new List<int>(order.Length);
            result.Clear();
            for (var i = 0; i < order.Length; i++)
            {
                if (Matches(MapCities.All[order[i]], query, localeCode))
                    result.Add(order[i]);
            }

            return result;
        }
    }
}
