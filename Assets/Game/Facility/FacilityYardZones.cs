using System;
using System.Collections.Generic;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// A truck's footprint in yard space (metres, x east, y south): an oriented box around the trailer and cab
    /// (<see cref="Truck"/>), or, for an articulated truck, one box for the trailer (<see cref="Trailer"/>) and one for
    /// the cab turned about the kingpin (<see cref="Cab"/>); with the cab in line the two cover exactly the one box. Used
    /// for the yard's claims and by tests that check trucks against each other and against structures.
    /// </summary>
    public readonly struct FacilityYardBox
    {
        public FacilityYardBox(Vector2 center, Vector2 axis, float halfLength, float halfWidth)
        {
            Center = center;
            Axis = axis.sqrMagnitude > 1e-8f ? axis.normalized : Vector2.right;
            HalfLength = halfLength;
            HalfWidth = halfWidth;
        }

        public Vector2 Center { get; }

        /// <summary>Unit vector along the box's length (the cab heading for a truck).</summary>
        public Vector2 Axis { get; }

        public float HalfLength { get; }
        public float HalfWidth { get; }

        public Vector2 Side => new Vector2(-Axis.y, Axis.x);

        /// <summary>The footprint of a truck whose root is <paramref name="root"/> and cab points along <paramref name="heading"/>.</summary>
        public static FacilityYardBox Truck(Vector2 root, Vector2 heading, float inflate = 0f)
        {
            var axis = heading.sqrMagnitude > 1e-8f ? heading.normalized : Vector2.down;
            var center = root + axis * ((FacilityYardRoutes.FrontOverhang - FacilityYardRoutes.RearOverhang) * 0.5f);
            return new FacilityYardBox(
                center,
                axis,
                (FacilityYardRoutes.FrontOverhang + FacilityYardRoutes.RearOverhang) * 0.5f + inflate,
                FacilityYardRoutes.HalfWidth + inflate);
        }

        /// <summary>How far the cab's box reaches behind the kingpin: over the drive axle under the trailer's nose.</summary>
        public const float CabBehindKingpin = 0.6f;

        /// <summary>Farthest corner of the cab's box from the kingpin.</summary>
        public static float CabReach => Mathf.Sqrt(
            (FacilityYardRoutes.FrontOverhang - FacilityYardPath.KingpinAhead) * (FacilityYardRoutes.FrontOverhang - FacilityYardPath.KingpinAhead)
            + FacilityYardRoutes.HalfWidth * FacilityYardRoutes.HalfWidth);

        /// <summary>The trailer's footprint: <see cref="FacilityYardRoutes.RearOverhang"/> behind the root to as far in front of it.</summary>
        public static FacilityYardBox Trailer(Vector2 root, Vector2 heading, float inflate = 0f)
        {
            var axis = heading.sqrMagnitude > 1e-8f ? heading.normalized : Vector2.down;
            return new FacilityYardBox(root, axis, FacilityYardRoutes.RearOverhang + inflate, FacilityYardRoutes.HalfWidth + inflate);
        }

        /// <summary>
        /// The cab's footprint: from <see cref="CabBehindKingpin"/> behind the kingpin (<see cref="FacilityYardPath.KingpinAhead"/>
        /// in front of the root along the trailer's <paramref name="heading"/>) to the cab's front, along <paramref name="cabHeading"/>.
        /// </summary>
        public static FacilityYardBox Cab(Vector2 root, Vector2 heading, Vector2 cabHeading, float inflate = 0f)
        {
            var axis = heading.sqrMagnitude > 1e-8f ? heading.normalized : Vector2.down;
            var cabAxis = cabHeading.sqrMagnitude > 1e-8f ? cabHeading.normalized : axis;
            var kingpin = root + axis * FacilityYardPath.KingpinAhead;
            var front = FacilityYardRoutes.FrontOverhang - FacilityYardPath.KingpinAhead;
            var center = kingpin + cabAxis * ((front - CabBehindKingpin) * 0.5f);
            return new FacilityYardBox(center, cabAxis, (front + CabBehindKingpin) * 0.5f + inflate, FacilityYardRoutes.HalfWidth + inflate);
        }

        /// <summary>True when either box of an articulated truck overlaps <paramref name="other"/>.</summary>
        public static bool TruckOverlaps(FacilityYardBox trailer, FacilityYardBox cab, FacilityYardBox other)
        {
            return trailer.Overlaps(other) || cab.Overlaps(other);
        }

        /// <summary>The least gap between either box of an articulated truck and <paramref name="other"/>.</summary>
        public static float TruckGap(FacilityYardBox trailer, FacilityYardBox cab, FacilityYardBox other)
        {
            return Mathf.Min(trailer.Gap(other), cab.Gap(other));
        }

        /// <summary>An axis-aligned box over [min, max].</summary>
        public static FacilityYardBox Rect(Vector2 min, Vector2 max)
        {
            return new FacilityYardBox((min + max) * 0.5f, Vector2.right, (max.x - min.x) * 0.5f, (max.y - min.y) * 0.5f);
        }

        public void Corners(out Vector2 a, out Vector2 b, out Vector2 c, out Vector2 d)
        {
            var along = Axis * HalfLength;
            var side = Side * HalfWidth;
            a = Center + along + side;
            b = Center + along - side;
            c = Center - along - side;
            d = Center - along + side;
        }

        /// <summary>Half the box's extent along world x and y.</summary>
        public Vector2 HalfExtents => new Vector2(
            Mathf.Abs(Axis.x) * HalfLength + Mathf.Abs(Axis.y) * HalfWidth,
            Mathf.Abs(Axis.y) * HalfLength + Mathf.Abs(Axis.x) * HalfWidth);

        /// <summary>True when the boxes share area (touching edges do not count). Separating axis test.</summary>
        public bool Overlaps(FacilityYardBox other)
        {
            var delta = other.Center - Center;
            return !Separated(delta, Axis, other) && !Separated(delta, Side, other)
                && !other.Separated(-delta, other.Axis, this) && !other.Separated(-delta, other.Side, this);
        }

        /// <summary>Distance between the boxes along the best separating axis of the four (0 when they overlap).</summary>
        public float Gap(FacilityYardBox other)
        {
            var delta = other.Center - Center;
            var gap = Mathf.Max(
                Mathf.Max(SeparatedBy(delta, Axis, other), SeparatedBy(delta, Side, other)),
                Mathf.Max(other.SeparatedBy(-delta, other.Axis, this), other.SeparatedBy(-delta, other.Side, this)));
            return gap > 0f ? gap : 0f;
        }

        bool Separated(Vector2 delta, Vector2 axis, FacilityYardBox other)
        {
            return SeparatedBy(delta, axis, other) >= 0f;
        }

        float SeparatedBy(Vector2 delta, Vector2 axis, FacilityYardBox other)
        {
            var mine = Mathf.Abs(Vector2.Dot(Axis, axis)) * HalfLength + Mathf.Abs(Vector2.Dot(Side, axis)) * HalfWidth;
            var theirs = Mathf.Abs(Vector2.Dot(other.Axis, axis)) * other.HalfLength + Mathf.Abs(Vector2.Dot(other.Side, axis)) * other.HalfWidth;
            return Mathf.Abs(Vector2.Dot(delta, axis)) - mine - theirs;
        }
    }

    /// <summary>
    /// The yard's ground cut into zones, for the trucks' claims: grids of axis-aligned rectangles in yard space over the
    /// waiting places and bays (one narrow zone per parked truck's place and one per gap between places), the two lanes
    /// (2 m columns) and the main road outside the gate. A truck move claims every zone its footprint touches on the way;
    /// two moves may run together only when their claims share no zone. Built once; marking does not allocate.
    /// </summary>
    public sealed class FacilityYardZones
    {
        readonly struct ZoneGrid
        {
            public ZoneGrid(float[] xs, float[] ys, int first)
            {
                Xs = xs;
                Ys = ys;
                First = first;
            }

            public float[] Xs { get; }
            public float[] Ys { get; }
            public int First { get; }
            public int Columns => Xs.Length - 1;
            public int Rows => Ys.Length - 1;
            public int Count => Columns * Rows;
        }

        readonly List<ZoneGrid> _grids = new List<ZoneGrid>();
        int _count;

        /// <summary>Adds a grid of zones with column edges <paramref name="xs"/> and row edges <paramref name="ys"/> (both ascending).</summary>
        public void AddGrid(float[] xs, float[] ys)
        {
            if (xs == null || ys == null || xs.Length < 2 || ys.Length < 2)
                throw new ArgumentException("A zone grid needs at least one column and one row.");
            for (var i = 1; i < xs.Length; i++)
            {
                if (!(xs[i] > xs[i - 1]))
                    throw new ArgumentException("Column edges must ascend.", nameof(xs));
            }

            for (var i = 1; i < ys.Length; i++)
            {
                if (!(ys[i] > ys[i - 1]))
                    throw new ArgumentException("Row edges must ascend.", nameof(ys));
            }

            var grid = new ZoneGrid((float[])xs.Clone(), (float[])ys.Clone(), _count);
            _grids.Add(grid);
            _count += grid.Count;
        }

        /// <summary>Uniform edges from <paramref name="from"/> to <paramref name="to"/> about <paramref name="step"/> apart.</summary>
        public static float[] Edges(float from, float to, float step)
        {
            var count = Mathf.Max(1, Mathf.CeilToInt((to - from) / step - 0.001f));
            var edges = new float[count + 1];
            for (var i = 0; i <= count; i++)
                edges[i] = from + (to - from) * i / count;
            return edges;
        }

        public int Count => _count;

        /// <summary>ulongs in a claim bitset.</summary>
        public int Words => (_count + 63) / 64;

        public ulong[] NewBits()
        {
            return new ulong[Words];
        }

        /// <summary>Sets the bit of every zone <paramref name="box"/> overlaps.</summary>
        public void Mark(FacilityYardBox box, ulong[] bits)
        {
            var half = box.HalfExtents;
            var min = box.Center - half;
            var max = box.Center + half;
            for (var g = 0; g < _grids.Count; g++)
            {
                var grid = _grids[g];
                if (max.x <= grid.Xs[0] || min.x >= grid.Xs[grid.Xs.Length - 1] || max.y <= grid.Ys[0] || min.y >= grid.Ys[grid.Ys.Length - 1])
                    continue;
                var c0 = Lower(grid.Xs, min.x);
                var c1 = Upper(grid.Xs, max.x);
                var r0 = Lower(grid.Ys, min.y);
                var r1 = Upper(grid.Ys, max.y);
                for (var r = r0; r <= r1; r++)
                {
                    for (var c = c0; c <= c1; c++)
                    {
                        // A claim's samples lie centimetres apart, so most of their zones are marked already.
                        var index = grid.First + r * grid.Columns + c;
                        var bit = 1UL << (index & 63);
                        if ((bits[index >> 6] & bit) != 0UL)
                            continue;
                        var cell = FacilityYardBox.Rect(new Vector2(grid.Xs[c], grid.Ys[r]), new Vector2(grid.Xs[c + 1], grid.Ys[r + 1]));
                        if (box.Overlaps(cell))
                            bits[index >> 6] |= bit;
                    }
                }
            }
        }

        /// <summary>True when <paramref name="point"/> lies in some zone.</summary>
        public bool Covers(Vector2 point)
        {
            for (var g = 0; g < _grids.Count; g++)
            {
                var grid = _grids[g];
                if (point.x >= grid.Xs[0] && point.x <= grid.Xs[grid.Xs.Length - 1] && point.y >= grid.Ys[0] && point.y <= grid.Ys[grid.Ys.Length - 1])
                    return true;
            }

            return false;
        }

        /// <summary>The rectangle of zone <paramref name="index"/> (for tests and debugging).</summary>
        public void ZoneRect(int index, out Vector2 min, out Vector2 max)
        {
            for (var g = 0; g < _grids.Count; g++)
            {
                var grid = _grids[g];
                if (index < grid.First || index >= grid.First + grid.Count)
                    continue;
                var local = index - grid.First;
                var r = local / grid.Columns;
                var c = local % grid.Columns;
                min = new Vector2(grid.Xs[c], grid.Ys[r]);
                max = new Vector2(grid.Xs[c + 1], grid.Ys[r + 1]);
                return;
            }

            throw new ArgumentOutOfRangeException(nameof(index));
        }

        /// <summary>Index of the edge interval holding <paramref name="value"/> from below (clamped).</summary>
        static int Lower(float[] edges, float value)
        {
            var i = 0;
            while (i < edges.Length - 2 && edges[i + 1] <= value)
                i++;
            return i;
        }

        static int Upper(float[] edges, float value)
        {
            var i = edges.Length - 2;
            while (i > 0 && edges[i] >= value)
                i--;
            return i;
        }

        public static bool Intersects(ulong[] a, ulong[] b)
        {
            var n = Mathf.Min(a.Length, b.Length);
            for (var i = 0; i < n; i++)
            {
                if ((a[i] & b[i]) != 0UL)
                    return true;
            }

            return false;
        }

        public static void Or(ulong[] into, ulong[] from)
        {
            var n = Mathf.Min(into.Length, from.Length);
            for (var i = 0; i < n; i++)
                into[i] |= from[i];
        }

        public static bool IsEmpty(ulong[] bits)
        {
            for (var i = 0; i < bits.Length; i++)
            {
                if (bits[i] != 0UL)
                    return false;
            }

            return true;
        }
    }

    /// <summary>
    /// The zones one truck move touches: all of them (<see cref="Full"/>) and, for the part still ahead, per time chunk
    /// (<see cref="Chunks"/> slices of the move's duration). A truck that is <c>p</c> of the way through a move still
    /// claims the chunks from <see cref="ChunkAt"/>(p) on. Built once with the routes.
    /// </summary>
    public sealed class FacilityYardClaim
    {
        public const int Chunks = 24;

        readonly ulong[][] _chunks;

        public FacilityYardClaim(ulong[] full, ulong[][] chunks)
        {
            Full = full ?? throw new ArgumentNullException(nameof(full));
            _chunks = chunks ?? throw new ArgumentNullException(nameof(chunks));
            if (_chunks.Length != Chunks)
                throw new ArgumentException("A claim needs " + Chunks + " chunks.", nameof(chunks));
        }

        public ulong[] Full { get; }

        public ulong[] Chunk(int index) => _chunks[index];

        /// <summary>The chunk a move <paramref name="progress"/> (0..1) of the way through is in.</summary>
        public static int ChunkAt(float progress)
        {
            if (!(progress > 0f))
                return 0;
            var chunk = (int)(progress * Chunks);
            return chunk >= Chunks ? Chunks - 1 : chunk;
        }

        /// <summary>True when chunks <paramref name="chunk"/>.. of this move share a zone with <paramref name="bits"/>.</summary>
        public bool RemainingIntersectsFrom(int chunk, ulong[] bits)
        {
            for (var k = chunk < 0 ? 0 : chunk; k < Chunks; k++)
            {
                if (FacilityYardZones.Intersects(_chunks[k], bits))
                    return true;
            }

            return false;
        }

        /// <summary>True when the part of this move from <paramref name="progress"/> on shares a zone with <paramref name="bits"/>.</summary>
        public bool RemainingIntersects(float progress, ulong[] bits)
        {
            for (var k = ChunkAt(progress); k < Chunks; k++)
            {
                if (FacilityYardZones.Intersects(_chunks[k], bits))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Builds the claim of <paramref name="path"/>: its articulated footprint (trailer and cab boxes), inflated by
        /// <paramref name="inflate"/> plus the distance any corner moves between two samples, marked at small time steps.
        /// </summary>
        /// <summary>
        /// Whether a move that starts now would ever stand in a zone while another, under way in its chunk
        /// <paramref name="otherChunk"/>, is there too. A started move never stops, so each one's place at any time is known
        /// ahead: a truck may set off towards ground another will have left by then (27 December; before, it waited until the
        /// whole way was free). Times are taken to whole chunks of the other move, on the safe side, so the answer changes only
        /// at its chunk boundaries. A move that ends on site keeps the zones of its place from then on
        /// (<paramref name="nextParked"/>, <paramref name="otherParked"/>; null when it leaves the site).
        /// </summary>
        public static bool Meet(FacilityYardMove next, ulong[] nextParked, FacilityYardMove other, ulong[] otherParked, int otherChunk)
        {
            if (otherParked != null && FacilityYardZones.Intersects(next.Claim.Full, otherParked))
                return true;
            var step = next.Duration / Chunks;
            var otherStep = other.Duration / Chunks;
            for (var b = Mathf.Max(0, otherChunk); b < Chunks; b++)
            {
                var from = (b - otherChunk - 1) * otherStep;
                var to = (b - otherChunk + 1) * otherStep;
                var bits = other.Claim._chunks[b];
                if (nextParked != null && to > next.Duration && FacilityYardZones.Intersects(nextParked, bits))
                    return true;
                for (var a = 0; a < Chunks; a++)
                {
                    if (a * step > to)
                        break;
                    if ((a + 1) * step < from)
                        continue;
                    if (FacilityYardZones.Intersects(next.Claim._chunks[a], bits))
                        return true;
                }
            }

            return false;
        }

        public static FacilityYardClaim Build(FacilityYardPath path, FacilityYardZones zones, float inflate, float samplesPerSecond = 80f)
        {
            var full = zones.NewBits();
            var chunks = new ulong[Chunks][];
            for (var k = 0; k < Chunks; k++)
                chunks[k] = zones.NewBits();

            var samples = Mathf.Max(Chunks * 8, Mathf.CeilToInt(path.Duration * samplesPerSecond));
            path.SampleSeconds(0f, out var previousRoot, out var previousHeading, out var previousCab);
            for (var i = 0; i <= samples; i++)
            {
                var t = i / (float)samples;
                path.SampleSeconds(t * path.Duration, out var root, out var heading, out var cabHeading);
                // Any point of the truck moves at most this far between two samples: the root's travel, plus the turn
                // of the trailer times its reach, plus the cab's own turn times its reach from the kingpin.
                var move = Vector2.Distance(root, previousRoot)
                    + Vector2.Distance(heading, previousHeading) * FacilityYardRoutes.CornerReach
                    + Vector2.Distance(cabHeading, previousCab) * FacilityYardBox.CabReach;
                var trailer = FacilityYardBox.Trailer(root, heading, inflate + move);
                var cab = FacilityYardBox.Cab(root, heading, cabHeading, inflate + move);
                // A sample on a chunk boundary belongs to both chunks.
                var chunk = ChunkAt(t);
                zones.Mark(trailer, chunks[chunk]);
                zones.Mark(cab, chunks[chunk]);
                var exact = t * Chunks;
                if (chunk > 0 && Mathf.Abs(exact - chunk) < 1e-4f)
                {
                    zones.Mark(trailer, chunks[chunk - 1]);
                    zones.Mark(cab, chunks[chunk - 1]);
                }

                previousRoot = root;
                previousHeading = heading;
                previousCab = cabHeading;
            }

            for (var k = 0; k < Chunks; k++)
                FacilityYardZones.Or(full, chunks[k]);
            return new FacilityYardClaim(full, chunks);
        }
    }
}
