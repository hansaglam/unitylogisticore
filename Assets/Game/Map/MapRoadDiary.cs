using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>One thing that happened on a finished trip: its picture and a few words.</summary>
    public readonly struct MapRoadDiaryEntry
    {
        public MapRoadDiaryEntry(Sprite picture, Color tint, string words, string shortWords)
        {
            Picture = picture;
            Tint = tint;
            Words = words ?? "";
            ShortWords = shortWords ?? "";
        }

        public Sprite Picture { get; }
        public Color Tint { get; }

        /// <summary>With the place: "Bolu Dağı · Kar +54sn".</summary>
        public string Words { get; }

        /// <summary>Without it, for a card with more to tell: "Kar +54sn".</summary>
        public string ShortWords { get; }
    }

    /// <summary>
    /// The road diary of the reward card (owner, 26 Dec): what happened on the way in small chips beside the route — the
    /// road moment and what it paid, the events that cost or saved time, a changed route. All of it is the delivery's own
    /// row from the server. A trip with a single delay keeps its sentence (<see cref="MapDelayNote"/>) and needs no diary.
    /// </summary>
    public static class MapRoadDiary
    {
        public static List<MapRoadDiaryEntry> Entries(MapDeliveryResult result, CultureInfo culture, Func<string, string> line,
            string moneyOpen = "", string moneyClose = "")
        {
            var entries = new List<MapRoadDiaryEntry>();
            var moment = result.Moment;
            var told = moment != null && moment.Answer.Present
                && (moment.Answer.ExtraMs != 0 || moment.Answer.RewardMinor != 0 || moment.Answer.RewardXp != 0);
            var delays = 0;
            for (var i = 0; result.Delays != null && i < result.Delays.Length; i++)
                delays += Counts(result.Delays[i]) ? 1 : 0;
            if (!told && result.Reroutes == 0 && delays < 2)
                return entries;
            if (told)
            {
                var picture = MapRoadMomentCopy.Picture(moment.Type, moment.Answer.ChoiceId);
                var money = MapRoadMomentCopy.Money(moment.Answer.RewardMinor, moment.Currency, moment.Scale, culture);
                if (moment.Answer.RewardMinor > 0 && money.Length > 0)
                    money = moneyOpen + money + moneyClose;
                // A stop for tea pays in experience: the chip tells that too, not only the time it took.
                if (money.Length == 0)
                    money = MapRoadMomentCopy.Xp(moment.Answer.RewardXp, culture, line);
                var time = MapRoadMomentCopy.Time(moment.Answer.ExtraMs, culture);
                var name = line(MapRoadMomentCopy.ShortKey(moment.Type));
                entries.Add(new MapRoadDiaryEntry(
                    picture != null ? picture : UiIcons.Get(MapRoadMomentCopy.Icon(moment.Type)),
                    picture != null ? Color.white : MapHudPalette.Cyan,
                    Pair(name, MapDispatchCopy.Join(money, time)),
                    Pair(name, money.Length > 0 ? money : time)));
            }

            var sorted = new List<MapRouteDelay>();
            for (var i = 0; result.Delays != null && i < result.Delays.Length; i++)
            {
                if (Counts(result.Delays[i]))
                    sorted.Add(result.Delays[i]);
            }

            sorted.Sort((a, b) => Math.Abs(b.ExtraMs).CompareTo(Math.Abs(a.ExtraMs)));
            for (var i = 0; i < sorted.Count; i++)
            {
                var name = line(MapDispatchCopy.EventKey(sorted[i].Type));
                var time = MapRoadMomentCopy.Time(sorted[i].ExtraMs, culture);
                entries.Add(new MapRoadDiaryEntry(
                    MapDispatchCopy.EventPicture(sorted[i].Type),
                    MapDispatchCopy.EventPictureTint(sorted[i].Type),
                    Pair(MapDispatchCopy.Join(MapRoadEventChip.Place(sorted[i].PlaceKey, sorted[i].EdgeId), name), time),
                    Pair(name, time)));
            }

            if (result.Reroutes > 0)
            {
                var words = line(OpsContent.DiaryRerouted);
                entries.Add(new MapRoadDiaryEntry(UiIcons.Get(UiIcons.Reroute), MapHudPalette.Cyan, words, words));
            }

            return entries;
        }

        static bool Counts(MapRouteDelay delay)
        {
            return delay.ExtraMs != 0 && delay.ExtraMs != ClientRouteDelay.NoExtraMs;
        }

        static string Pair(string name, string value)
        {
            return value.Length == 0 ? name : name + " " + value;
        }
    }

    /// <summary>The diary's chips in one row, right-aligned; what has no room is counted ("+2").</summary>
    public sealed class MapRoadDiaryRow
    {
        public const float HeightPoints = 22f;
        const float PicturePoints = 18f;
        const float PadPoints = 6f;
        const float GapPoints = 5f;

        readonly RectTransform _root;
        readonly List<Text> _labels = new List<Text>(4);

        public MapRoadDiaryRow(Transform parent)
        {
            _root = OverlayWidgets.Node(parent, "DeliveryResultDiary");
            _root.gameObject.SetActive(false);
        }

        internal RectTransform Root => _root;
        internal IReadOnlyList<Text> Labels => _labels;

        /// <summary>Rebuilds the row for <paramref name="width"/> points; its rect is placed by the caller.</summary>
        internal void Show(List<MapRoadDiaryEntry> entries, float width, float unit)
        {
            for (var i = _root.childCount - 1; i >= 0; i--)
            {
                var old = _root.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    old.SetActive(false);
                    UnityEngine.Object.Destroy(old);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(old);
                }
            }

            _labels.Clear();
            _root.gameObject.SetActive(entries.Count > 0);
            if (entries.Count == 0)
                return;
            // Whole words when all of them fit, then without the places, then as many as fit and a count.
            var shorter = false;
            var shown = entries.Count;
            if (Total(entries, shown, false, unit) > width)
            {
                shorter = true;
                while (shown > 1 && Total(entries, shown, true, unit) > width)
                    shown--;
            }

            var x = Mathf.Max(0f, width - Total(entries, shown, shorter, unit));
            for (var i = 0; i < shown; i++)
                x = Chip(entries[i].Picture, entries[i].Tint, shorter ? entries[i].ShortWords : entries[i].Words, x, width, unit);
            if (shown < entries.Count)
                Chip(null, Color.clear, More(entries.Count - shown), x, width, unit);
        }

        static string More(int count) => "+" + count.ToString(LocaleService.CurrentCulture);

        float Total(List<MapRoadDiaryEntry> entries, int shown, bool shorter, float unit)
        {
            var total = (shown - 1) * GapPoints;
            for (var i = 0; i < shown; i++)
                total += PadPoints * 2f + PicturePoints + 4f + Measure(shorter ? entries[i].ShortWords : entries[i].Words, unit);
            if (shown < entries.Count)
                total += GapPoints + PadPoints * 2f + Measure(More(entries.Count - shown), unit);
            return total;
        }

        Text _ruler;

        float Measure(string text, float unit)
        {
            if (_ruler == null)
            {
                _ruler = UiGlass.Label(_root.parent, "DeliveryResultDiaryRuler", UiType.Label, unit);
                _ruler.supportRichText = true;
                _ruler.gameObject.SetActive(false);
            }

            _ruler.fontSize = UiType.Label.FontSize(unit);
            _ruler.text = text;
            return Mathf.Ceil(_ruler.preferredWidth / unit) + 1f;
        }

        float Chip(Sprite picture, Color tint, string words, float x, float limit, float unit)
        {
            var text = Measure(words, unit);
            var lead = picture != null ? PicturePoints + 4f : 0f;
            var width = Mathf.Min(PadPoints * 2f + lead + text, Mathf.Max(1f, limit - x));
            var plate = UiGlass.Plate(_root, "Entry", MapHudPalette.CardGlass, UiMetrics.RadiusBadge, unit, false);
            Set(plate.rectTransform, x, 0f, width, HeightPoints, unit);
            if (picture != null)
            {
                var image = OverlayWidgets.Image(plate.transform, "Picture", tint, false, false);
                image.sprite = picture;
                image.preserveAspect = true;
                Set(image.rectTransform, PadPoints, (HeightPoints - PicturePoints) * 0.5f, PicturePoints, PicturePoints, unit);
            }

            var label = UiGlass.Label(plate.transform, "Words", UiType.Label, unit);
            label.supportRichText = true;
            label.color = MapHudPalette.InkSecondary;
            label.alignment = TextAnchor.MiddleLeft;
            Set(label.rectTransform, PadPoints + lead, 0f, width - PadPoints * 2f - lead, HeightPoints, unit);
            MapTextFit.Line(label, words, UiType.Label.FontSize(unit), Mathf.RoundToInt(11f * unit));
            label.verticalOverflow = VerticalWrapMode.Overflow;
            _labels.Add(label);
            return x + width + GapPoints;
        }

        static void Set(RectTransform rect, float x, float y, float width, float height, float unit)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x * unit, -y * unit);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, width) * unit, height * unit);
        }
    }
}
