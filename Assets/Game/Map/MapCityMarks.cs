using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>What a city's dot on the map says (visual identity step 6).</summary>
    public enum MapCityMark
    {
        /// <summary>Nothing to say: a small, quiet grey-blue dot.</summary>
        Quiet = 0,

        /// <summary>Open jobs leave this city: a light blue, filled dot.</summary>
        Jobs = 1,

        /// <summary>The player's warehouse is here: a small diamond with a soft halo.</summary>
        Warehouse = 2,

        /// <summary>
        /// Ş10: the backend's city state says this city is not open for the player yet: the smallest, faintest dot.
        /// Its panel shows the price, the level and "Unlock".
        /// </summary>
        Locked = 3
    }

    /// <summary>
    /// The look of the city dots and of the selected city's rings (visual identity step 6): sizes in design points,
    /// colours, the one outward spread of the outer ring, and the three shapes, made once. Which mark a city gets
    /// is read from the stores the map already has (the warehouse read and the open jobs); nothing is computed
    /// about the game here. Pure functions and cached sprites; no per-frame allocation.
    /// </summary>
    public static class MapCityMarks
    {
        /// <summary>Dot sizes across, in design points.</summary>
        public const float QuietPoints = 6f;
        public const float JobsPoints = 8.5f;
        public const float WarehousePoints = 12f;
        public const float LockedPoints = 5f;

        /// <summary>
        /// Owner decision (akış 8): a locked city carries a small lock (Material Symbols "lock") over its faint dot;
        /// its name stays. Across, in design points, and its ink.
        /// </summary>
        public const float LockPoints = 9f;

        public static readonly Color LockInk = new Color(0.72f, 0.80f, 0.86f, 0.9f);

        /// <summary>How far the mark reaches from the city's centre, across: the dot, or the lock over a locked dot.</summary>
        public static float ReachPoints(MapCityMark mark)
        {
            return mark == MapCityMark.Locked ? Mathf.Max(LockedPoints, LockPoints) : Points(mark);
        }

        /// <summary>The warehouse mark's soft halo, across.</summary>
        public const float HaloPoints = 34f;

        /// <summary>
        /// Akış 7: a city the headquarters screen previews (one of the chosen city's two free neighbours, from the
        /// backend's read): a jobs-sized cyan dot with a soft cyan halo, so both stand out before Confirm.
        /// </summary>
        public const float PreviewPoints = 10f;

        public static readonly Color Preview = MapHudPalette.Cyan;

        public static Color PreviewHaloColor
        {
            get
            {
                var color = MapHudPalette.Cyan;
                color.a = HaloAlpha;
                return color;
            }
        }

        /// <summary>The selected city's two rings, across, and their line widths.</summary>
        public const float InnerRingPoints = 17f;
        public const float OuterRingPoints = 27f;
        public const float InnerLinePoints = 1.6f;
        public const float OuterLinePoints = 1.1f;

        /// <summary>The outer ring spreads out from the inner ring once, in this long, and then stays.</summary>
        public const float SpreadSeconds = 0.4f;

        /// <summary>The dot of the selected city is this much larger than its mark's.</summary>
        public const float SelectedDotScale = 1.2f;

        /// <summary>
        /// A tap this near a dot selects the city: 24 pt around it (a 48 pt target), never fewer pixels than
        /// <see cref="MapMarkerLod.MarkerHitPixels"/>. The dot's own size never changes it.
        /// </summary>
        public const float HitRadiusPoints = 24f;

        /// <summary>A name starts this far from the rim of its dot.</summary>
        public const float NameGapPoints = 3f;

        /// <summary>Other names keep this far from a dot's rim.</summary>
        public const float ClearGapPoints = 2f;

        public static readonly Color Quiet = new Color(0.56f, 0.67f, 0.76f, 0.90f);
        public static readonly Color Jobs = new Color(0.60f, 0.88f, 0.97f, 1f);
        /// <summary>
        /// The player's own warehouse mark is amber: the one exception on the map to "amber is only rewards and
        /// the primary button" (owner's decision, 17 December; art guide section 2).
        /// </summary>
        public static readonly Color Warehouse = MapHudPalette.Amber;
        /// <summary>A locked city: the quiet dot's colour at under half its strength.</summary>
        public static readonly Color Locked = new Color(0.56f, 0.67f, 0.76f, 0.38f);
        public static readonly Color Ring = MapHudPalette.Cyan;
        public const float InnerRingAlpha = 1f;
        public const float OuterRingAlpha = 0.55f;
        public const float HaloAlpha = 0.42f;

        const int TextureSize = 128;
        static Sprite _disc;
        static Sprite _diamond;
        static Sprite _halo;
        static Sprite _innerRing;
        static Sprite _outerRing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _disc = null;
            _diamond = null;
            _halo = null;
            _innerRing = null;
            _outerRing = null;
        }

        public static float Points(MapCityMark mark)
        {
            switch (mark)
            {
                case MapCityMark.Warehouse:
                    return WarehousePoints;
                case MapCityMark.Jobs:
                    return JobsPoints;
                case MapCityMark.Locked:
                    return LockedPoints;
                default:
                    return QuietPoints;
            }
        }

        public static Color ColorOf(MapCityMark mark)
        {
            switch (mark)
            {
                case MapCityMark.Warehouse:
                    return Warehouse;
                case MapCityMark.Jobs:
                    return Jobs;
                case MapCityMark.Locked:
                    return Locked;
                default:
                    return Quiet;
            }
        }

        /// <summary>The halo behind the warehouse mark: its own colour, soft.</summary>
        public static Color HaloColor
        {
            get
            {
                var color = Warehouse;
                color.a = HaloAlpha;
                return color;
            }
        }

        /// <summary>
        /// The mark of a city: the warehouse wins over jobs. Both answers come from the reads the map already
        /// holds; a read that has not arrived leaves every city quiet.
        /// </summary>
        public static MapCityMark Of(bool warehouse, bool jobs)
        {
            return Of(warehouse, jobs, false);
        }

        /// <summary>
        /// The mark with the city state (Ş10): the warehouse and open jobs still win (an older offer may leave a city
        /// that is not open), then a locked city, then quiet. <paramref name="locked"/> is true only when the city
        /// read has arrived and says the city is not open.
        /// </summary>
        public static MapCityMark Of(bool warehouse, bool jobs, bool locked)
        {
            if (warehouse)
                return MapCityMark.Warehouse;
            if (jobs)
                return MapCityMark.Jobs;
            return locked ? MapCityMark.Locked : MapCityMark.Quiet;
        }

        /// <summary>Screen pixels around a dot that count as a tap on its city.</summary>
        public static float HitRadiusPixels(float screenHeight)
        {
            return Mathf.Max(MapMarkerLod.MarkerHitPixels, HitRadiusPoints * UiScale.Screen(screenHeight));
        }

        /// <summary>
        /// The outer ring <paramref name="elapsed"/> seconds after the city was selected: its size as a share of
        /// its resting size (it starts on the inner ring) and its opacity (it starts full and settles). After
        /// <see cref="SpreadSeconds"/> both stay at rest. With <paramref name="still"/> (effects quality Low) it is
        /// at rest at once.
        /// </summary>
        public static void Spread(float elapsed, bool still, out float size, out float alpha)
        {
            var t = still || SpreadSeconds <= 0f ? 1f : Mathf.Clamp01(elapsed / SpreadSeconds);
            // Ease out: fast off the dot, soft into place.
            var eased = 1f - (1f - t) * (1f - t) * (1f - t);
            var from = InnerRingPoints / OuterRingPoints;
            size = Mathf.Lerp(from, 1f, eased);
            alpha = Mathf.Lerp(1f, OuterRingAlpha, eased);
        }

        public static Sprite Disc()
        {
            if (_disc == null)
                _disc = Make("MapCityDisc", Shape.Disc, 0f);
            return _disc;
        }

        public static Sprite Diamond()
        {
            if (_diamond == null)
                _diamond = Make("MapCityDiamond", Shape.Diamond, 0f);
            return _diamond;
        }

        public static Sprite Halo()
        {
            if (_halo == null)
                _halo = Make("MapCityHalo", Shape.Halo, 0f);
            return _halo;
        }

        public static Sprite InnerRing()
        {
            if (_innerRing == null)
                _innerRing = Make("MapCityRingInner", Shape.Ring, InnerLinePoints / InnerRingPoints);
            return _innerRing;
        }

        public static Sprite OuterRing()
        {
            if (_outerRing == null)
                _outerRing = Make("MapCityRingOuter", Shape.Ring, OuterLinePoints / OuterRingPoints);
            return _outerRing;
        }

        enum Shape
        {
            Disc = 0,
            Diamond = 1,
            Halo = 2,
            Ring = 3
        }

        /// <summary>
        /// A white shape one world unit across, with a one-texel soft rim so it stays clean at any size.
        /// <paramref name="line"/> is a ring's line width as a share of its diameter.
        /// </summary>
        static Sprite Make(string name, Shape shape, float line)
        {
            var size = TextureSize;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.name = name;
            texture.hideFlags = HideFlags.DontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            var pixels = new Color32[size * size];
            var half = size * 0.5f;
            var radius = half - 1.5f;
            var width = Mathf.Max(1.5f, line * size);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = x + 0.5f - half;
                    var dy = y + 0.5f - half;
                    var distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha;
                    switch (shape)
                    {
                        case Shape.Ring:
                            alpha = Mathf.Clamp01(radius - distance + 0.5f) * Mathf.Clamp01(distance - (radius - width) + 0.5f);
                            break;
                        case Shape.Halo:
                            var fall = Mathf.Clamp01(1f - distance / radius);
                            alpha = fall * fall;
                            break;
                        case Shape.Diamond:
                            // A square on its corner, the corners a little round.
                            var reach = radius * 0.94f;
                            var round = radius * 0.16f;
                            var qx = Mathf.Abs(dx);
                            var qy = Mathf.Abs(dy);
                            var edge = (qx + qy - reach) * 0.70710678f;
                            var corner = Mathf.Max(qx, qy) - (reach - round);
                            alpha = Mathf.Clamp01(0.5f - Mathf.Max(edge, corner));
                            break;
                        default:
                            alpha = Mathf.Clamp01(radius - distance + 0.5f);
                            break;
                    }

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
