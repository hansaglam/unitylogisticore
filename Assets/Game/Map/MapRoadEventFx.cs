using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>
    /// The calm loop of each road event on the map (Canlı Yollar, design §6.1/§6.3), drawn on and round the event's
    /// picture by <see cref="MapRoadEventLayer"/>: snow falls over the firs, a closed pass lights its no-entry sign, an
    /// accident sends out a ring, dust rises at the excavator's bucket while its engine trembles, a clear road (the good
    /// surprise) sends light along its corridor, fog drifts round a car that floats in it, a storm flashes and shakes its
    /// cloud, brake lights run down a jam, confetti rises from the wedding car and the flock hops (<see cref="Sways"/>).
    /// A type the client does not know has no loop.
    /// <para>
    /// Look (serin cam): the warning pink for what slows a truck, the palette's cyan for the clear road, the cold-cargo
    /// ice and the ink white for snow, fog and dust; never amber. A part either stays inside its own picture, in front of
    /// it (<see cref="InFront"/>), or lies under the route lines, the route options and the trucks (<see cref="Order"/>)
    /// within <see cref="MaxReachPixels"/> of its road point (the clear road's light on its own corridor excepted), so
    /// the loops never cover a route, a truck or a city name that the picture does not. Shapes are the map's own marks
    /// (<see cref="MapCityMarks"/>); nothing is drawn by code.
    /// </para>
    /// <para>
    /// Cost: parts are pooled (made once per slot, the first time a slot needs them, then reused), an event off the
    /// screen draws nothing, a far camera shrinks the loops and then stops them (<see cref="LevelFor"/>), Effects Low
    /// keeps the pictures still. A frame only moves and fades existing parts: it allocates nothing. Display only: nothing
    /// about the event is computed here.
    /// </para>
    /// </summary>
    public sealed class MapRoadEventFx
    {
        public const int PartsPerSlot = 3;

        /// <summary>A part's object name before its number: the layer clears old parts by it after a script reload.</summary>
        internal const string PartName = "EventFx";

        /// <summary>Points kept per clear road corridor for its flowing light.</summary>
        public const int FlowPoints = 16;

        /// <summary>
        /// The road network's motorway order (13), a hair nearer the camera (<see cref="NearZ"/>): over the roads,
        /// under the route lines (14), the route options (15/16), the event icons (17), the city marks and the trucks.
        /// </summary>
        public const int Order = MapRoadNetworkLayer.MotorwayOrder;

        public const float NearZ = -0.01f;

        /// <summary>How far a loop reaches from its road point, as a share of the picture (the clear road's light excepted).</summary>
        public const float ReachIcons = 1.35f;

        /// <summary><see cref="ReachIcons"/> in points over Turkey.</summary>
        public const float MaxReachPixels = MapRoadEventLayer.IconPoints * ReachIcons;

        /// <summary>
        /// Camera size, relative to the Turkey frame, at which the loops have shrunk away and stop; from the Turkey
        /// frame in they play at full size.
        /// </summary>
        public const float StopRelative = 1.8f;

        const float PulseFrom = 0.75f;
        const float PulseTo = 1.4f;
        const float FlowSize = 0.62f;

        /// <summary>How long the storm's cloud shakes, as a share of its loop.</summary>
        const float ThunderShare = 0.26f;

        // Places in the pictures, shares of the cell (MapEventSheet): the no-entry sign, the excavator's bucket, the
        // bolt, and the brake lights of the three cars in the jam, front to back.
        static readonly Vector2 Sign = new Vector2(0.545f, 0.699f);
        static readonly Vector2 Bucket = new Vector2(0.80f, 0.22f);
        static readonly Vector2 Bolt = new Vector2(0.476f, 0.307f);
        static readonly Vector2 BrakesFront = new Vector2(0.424f, 0.406f);
        static readonly Vector2 BrakesMiddle = new Vector2(0.686f, 0.539f);
        static readonly Vector2 BrakesBack = new Vector2(0.930f, 0.661f);

        static float _frameAspect = -1f;
        static float _frameSize = 1f;

        readonly Transform _parent;
        readonly int _slots;
        readonly SpriteRenderer[] _parts;
        readonly float[] _partBase;
        readonly bool[] _partOn;
        readonly Vector3[] _partPose;
        readonly MapRoadEventType[] _type;
        readonly Vector2[] _center;
        readonly bool[] _inView;
        readonly float[] _size;
        float _time;
        readonly Vector2[] _points;
        readonly float[] _along;
        readonly int[] _flowCount;
        readonly Vector2[] _flowMin;
        readonly Vector2[] _flowMax;
        float _unitsPerPixel = 1f;

        public MapRoadEventFx(Transform parent, int slots)
        {
            _parent = parent;
            _slots = slots < 0 ? 0 : slots;
            _parts = new SpriteRenderer[_slots * PartsPerSlot];
            _partBase = new float[_parts.Length];
            _partOn = new bool[_parts.Length];
            _partPose = new Vector3[_parts.Length];
            _type = new MapRoadEventType[_slots];
            _center = new Vector2[_slots];
            _inView = new bool[_slots];
            _size = new float[_slots];
            _points = new Vector2[_slots * FlowPoints];
            _along = new float[_slots * FlowPoints];
            _flowCount = new int[_slots];
            _flowMin = new Vector2[_slots];
            _flowMax = new Vector2[_slots];
            for (var i = 0; i < _slots; i++)
            {
                _inView[i] = true;
                _size[i] = 1f;
            }
        }

        /// <summary>The loops' size now: 1 over Turkey and closer, falling to 0 at <see cref="StopRelative"/>.</summary>
        public float Level { get; private set; } = 1f;

        /// <summary>True while loops play (Effects not Low and the camera near enough).</summary>
        public bool Moving { get; private set; }

        /// <summary>The camera size that frames Turkey at <paramref name="aspect"/>, as the map opens on it.</summary>
        public static float TurkeyFrameSize(float aspect)
        {
            if (Mathf.Approximately(aspect, _frameAspect))
                return _frameSize;
            MapFrames.Turkey(out var min, out var max);
            MapViewMath.Fit(min, max, aspect, MapFrames.TurkeyFocusPadding, out _, out var size);
            _frameAspect = aspect;
            _frameSize = size > 1e-4f ? size : 1f;
            return _frameSize;
        }

        /// <summary>1 at the Turkey frame and closer, 0 from <see cref="StopRelative"/> times it on.</summary>
        public static float LevelFor(float orthographicSize, float aspect)
        {
            var relative = orthographicSize / TurkeyFrameSize(aspect);
            return Mathf.Clamp01((StopRelative - relative) / (StopRelative - 1f));
        }

        /// <summary>Seconds of one loop of <paramref name="type"/>; 0 for a type without a loop.</summary>
        public static float PeriodSeconds(MapRoadEventType type)
        {
            switch (type)
            {
                case MapRoadEventType.Snow:
                    return 2.6f;
                case MapRoadEventType.PassClosure:
                    return 1.4f;
                case MapRoadEventType.Accident:
                    return 1.8f;
                case MapRoadEventType.RoadWorks:
                    return 2.2f;
                case MapRoadEventType.ClearRoad:
                    return 2.8f;
                case MapRoadEventType.Fog:
                    return 5.6f;
                case MapRoadEventType.Storm:
                    return 3.4f;
                case MapRoadEventType.Flock:
                    return 2.4f;
                case MapRoadEventType.Traffic:
                    return 1.8f;
                case MapRoadEventType.Convoy:
                    return 1.6f;
                default:
                    return 0f;
            }
        }

        /// <summary>Parts a type's loop uses.</summary>
        public static int PartsOf(MapRoadEventType type)
        {
            switch (type)
            {
                case MapRoadEventType.Snow:
                case MapRoadEventType.ClearRoad:
                case MapRoadEventType.Convoy:
                case MapRoadEventType.Storm:
                case MapRoadEventType.Traffic:
                    return 3;
                case MapRoadEventType.Accident:
                case MapRoadEventType.RoadWorks:
                case MapRoadEventType.Fog:
                    return 2;
                case MapRoadEventType.PassClosure:
                    return 1;
                default:
                    return 0;
            }
        }

        /// <summary>The type's parts stand in front of its picture and stay inside it; else they lie on the road under it.</summary>
        public static bool InFront(MapRoadEventType type)
        {
            return type != MapRoadEventType.ClearRoad && type != MapRoadEventType.Accident;
        }

        /// <summary>
        /// The picture's own small move at the last frame: <paramref name="lift"/> up as a share of its size and
        /// <paramref name="turn"/> degrees. False for a type whose picture stands still.
        /// </summary>
        internal bool Sways(int slot, out float lift, out float turn)
        {
            lift = 0f;
            turn = 0f;
            var type = _type[slot];
            if (type != MapRoadEventType.Flock && type != MapRoadEventType.Convoy && type != MapRoadEventType.RoadWorks
                && type != MapRoadEventType.Fog && type != MapRoadEventType.Storm)
                return false;
            if (!Moving || !_inView[slot])
                return true;
            var u = Fraction(_time / PeriodSeconds(type));
            if (type == MapRoadEventType.Convoy)
            {
                turn = Mathf.Sin(u * Mathf.PI * 2f) * 2.4f;
                lift = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)) * 0.02f;
                return true;
            }

            if (type == MapRoadEventType.RoadWorks)
            {
                // The engine trembles while the bucket digs, then rests; whole beats, so the loop closes.
                var dig = Mathf.Clamp01(Mathf.Sin(u * Mathf.PI * 2f) * 2f);
                turn = Mathf.Sin(u * Mathf.PI * 2f * 9f) * 0.9f * dig;
                lift = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f * 9f)) * 0.012f * dig * _size[slot];
                return true;
            }

            if (type == MapRoadEventType.Fog)
            {
                lift = Mathf.Sin(u * Mathf.PI * 2f) * 0.022f * _size[slot];
                turn = Mathf.Cos(u * Mathf.PI * 2f) * 0.8f;
                return true;
            }

            if (type == MapRoadEventType.Storm)
            {
                // The thunder after the first flash shakes the cloud, less and less.
                if (u < ThunderShare)
                    turn = Mathf.Sin(u / ThunderShare * Mathf.PI * 2f * 5f) * 2.2f * (1f - u / ThunderShare);
                return true;
            }

            // Two short hops, then a rest.
            const float hop = 0.13f;
            if (u < hop)
                lift = Mathf.Sin(u / hop * Mathf.PI) * 0.055f;
            else if (u < hop * 2f)
                lift = Mathf.Sin((u - hop) / hop * Mathf.PI) * 0.030f;
            lift *= _size[slot];
            return true;
        }

        /// <summary>How large <paramref name="slot"/>'s picture is against the others'.</summary>
        internal void Size(int slot, float size)
        {
            _size[slot] = size;
        }

        internal int ActiveParts(int slot)
        {
            if (slot < 0 || slot >= _slots)
                return 0;
            var count = 0;
            for (var p = 0; p < PartsPerSlot; p++)
            {
                if (_partOn[slot * PartsPerSlot + p])
                    count++;
            }

            return count;
        }

        /// <summary>A part's world x, y and its size across in world units.</summary>
        internal Vector3 PartPose(int slot, int part) => _partPose[slot * PartsPerSlot + part];

        internal float PartAlpha(int slot, int part)
        {
            var renderer = _parts[slot * PartsPerSlot + part];
            return renderer != null ? renderer.color.a : 0f;
        }

        internal Color PartColor(int slot, int part)
        {
            var renderer = _parts[slot * PartsPerSlot + part];
            return renderer != null ? renderer.color : Color.clear;
        }

        internal int PartOrder(int slot, int part)
        {
            var renderer = _parts[slot * PartsPerSlot + part];
            return renderer != null ? renderer.sortingOrder : -1;
        }

        /// <summary>Screen pixels from the slot's icon centre to the far edge of a part, at the last frame's zoom.</summary>
        internal float PartReachPixels(int slot, int part, float screenHeight)
        {
            var pose = PartPose(slot, part);
            var reach = (new Vector2(pose.x, pose.y) - _center[slot]).magnitude + pose.z * 0.5f;
            return _unitsPerPixel > 1e-7f ? reach / _unitsPerPixel : 0f;
        }

        internal bool InView(int slot) => slot >= 0 && slot < _slots && _inView[slot];

        /// <summary>Gives <paramref name="slot"/> its event (at sync, not per frame): makes its parts the first time.</summary>
        public void Configure(int slot, MapRoadEventType type, Vector2 center, string edgeId)
        {
            if (slot < 0 || slot >= _slots)
                return;
            _type[slot] = type;
            _center[slot] = center;
            _flowCount[slot] = 0;
            if (PartsOf(type) > 0)
                EnsureParts(slot);
            if (type == MapRoadEventType.ClearRoad)
                SampleFlow(slot, edgeId, center);
            for (var p = 0; p < PartsPerSlot; p++)
                Set(slot * PartsPerSlot + p, false);
        }

        public void Clear(int slot)
        {
            if (slot < 0 || slot >= _slots)
                return;
            _type[slot] = MapRoadEventType.Unknown;
            _flowCount[slot] = 0;
            _inView[slot] = true;
            for (var p = 0; p < PartsPerSlot; p++)
                Set(slot * PartsPerSlot + p, false);
        }

        /// <summary>
        /// Which of the first <paramref name="shown"/> slots reach into the camera's view (with their loop). Without
        /// <paramref name="cull"/> (no camera known) every slot counts as in view.
        /// </summary>
        public void Cull(int shown, Vector2 cameraCenter, float orthographicSize, float aspect, float iconWorld, bool cull)
        {
            var halfHeight = orthographicSize;
            var halfWidth = orthographicSize * aspect;
            var reach = iconWorld * ReachIcons;
            for (var i = 0; i < shown && i < _slots; i++)
            {
                if (!cull)
                {
                    _inView[i] = true;
                    continue;
                }

                Vector2 min;
                Vector2 max;
                if (_type[i] == MapRoadEventType.ClearRoad && _flowCount[i] > 0)
                {
                    min = _flowMin[i];
                    max = _flowMax[i];
                }
                else
                {
                    min = _center[i];
                    max = _center[i];
                }

                _inView[i] = max.x + reach >= cameraCenter.x - halfWidth
                    && min.x - reach <= cameraCenter.x + halfWidth
                    && max.y + reach >= cameraCenter.y - halfHeight
                    && min.y - reach <= cameraCenter.y + halfHeight;
            }
        }

        /// <summary>Until the next <see cref="Cull"/>, <paramref name="slot"/> counts as out of view (it lies under the decision strip).</summary>
        internal void Hide(int slot)
        {
            if (slot >= 0 && slot < _slots)
                _inView[slot] = false;
        }

        /// <summary>
        /// Moves and fades the loops of the first <paramref name="shown"/> slots at <paramref name="time"/> seconds.
        /// <paramref name="iconWorld"/> is an icon's size in world units, <paramref name="level"/> the far-camera size
        /// (<see cref="LevelFor"/>), <paramref name="motion"/> false on Effects Low. No allocation.
        /// </summary>
        public void Animate(int shown, float time, float iconWorld, float level, bool motion, float unitsPerPixel)
        {
            Level = Mathf.Clamp01(level);
            Moving = motion && Level > 0f;
            _unitsPerPixel = unitsPerPixel;
            _time = time;
            for (var i = 0; i < _slots; i++)
            {
                var parts = i < shown && Moving && _inView[i] ? PartsOf(_type[i]) : 0;
                for (var p = 0; p < PartsPerSlot; p++)
                {
                    var index = i * PartsPerSlot + p;
                    if (p >= parts)
                    {
                        Set(index, false);
                        continue;
                    }

                    Pose(i, p, parts, time, iconWorld * _size[i], out var position, out var size, out var alpha);
                    Place(index, position, size * Level, alpha);
                }
            }
        }

        void Pose(int slot, int part, int parts, float time, float icon, out Vector2 position, out float size, out float alpha)
        {
            var type = _type[slot];
            var center = _center[slot];
            var period = PeriodSeconds(type);
            var u = Fraction(time / period + (float)part / parts);
            switch (type)
            {
                case MapRoadEventType.Snow:
                {
                    var x = part == 0 ? 0.24f : part == 1 ? 0.78f : 0.52f;
                    position = center + In(type, x + Mathf.Sin((u + part * 0.3f) * Mathf.PI * 2f) * 0.03f, Mathf.Lerp(0.92f, 0.20f, u)) * icon;
                    size = (part == 1 ? 0.075f : 0.10f) * icon;
                    alpha = Mathf.Clamp01(Mathf.Sin(u * Mathf.PI) * 1.6f);
                    return;
                }
                case MapRoadEventType.PassClosure:
                {
                    position = center + In(type, Sign) * icon;
                    size = Mathf.Lerp(0.50f, 0.58f, Mathf.Clamp01(Mathf.Sin(u * Mathf.PI * 2f))) * icon;
                    alpha = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(u * Mathf.PI * 2f)), 0.6f) * 0.85f;
                    return;
                }
                case MapRoadEventType.RoadWorks:
                {
                    position = center + In(type, Bucket + new Vector2((part == 0 ? -0.05f : 0.04f) * u, 0.16f * u)) * icon;
                    size = Mathf.Lerp(0.14f, 0.30f, u) * icon;
                    alpha = Mathf.Sin(u * Mathf.PI) * 0.6f;
                    return;
                }
                case MapRoadEventType.Accident:
                {
                    position = center;
                    size = Mathf.Lerp(PulseFrom, PulseTo, u) * icon;
                    alpha = Mathf.Clamp01(u * 6f) * (1f - u) * 0.6f;
                    return;
                }
                case MapRoadEventType.ClearRoad:
                {
                    position = FlowAt(slot, u);
                    size = FlowSize * icon;
                    alpha = Mathf.Sin(u * Mathf.PI) * 0.95f;
                    return;
                }
                case MapRoadEventType.Fog:
                {
                    var drift = Mathf.Sin(u * Mathf.PI * 2f);
                    position = center + In(type, 0.5f + drift * 0.16f, part == 0 ? 0.36f : 0.60f) * icon;
                    size = 0.62f * icon;
                    alpha = 0.34f + 0.16f * Mathf.Cos(u * Mathf.PI * 2f);
                    return;
                }
                case MapRoadEventType.Storm:
                {
                    if (part > 0)
                    {
                        // Rain between the drawn drops, three falls to a flash.
                        var fall = Fraction(time / period * 3f + part * 0.5f);
                        position = center + In(type, (part == 1 ? 0.32f : 0.86f) - fall * 0.06f, Mathf.Lerp(0.40f, 0.08f, fall)) * icon;
                        size = 0.055f * icon;
                        alpha = Mathf.Clamp01(Mathf.Sin(fall * Mathf.PI) * 1.6f);
                        return;
                    }

                    u = Fraction(time / period);
                    position = center + In(type, Bolt) * icon;
                    size = 0.66f * icon;
                    // Two quick flashes, then dark.
                    alpha = u < 0.06f ? 1f - u / 0.06f : u > 0.10f && u < 0.22f ? (0.22f - u) / 0.12f * 0.8f : 0f;
                    return;
                }
                case MapRoadEventType.Traffic:
                {
                    // The front car brakes first, the two behind it one after the other; then all three let go.
                    u = Fraction(time / period - part * 0.12f);
                    position = center + In(type, part == 0 ? BrakesFront : part == 1 ? BrakesMiddle : BrakesBack) * icon;
                    size = 0.26f * icon;
                    alpha = Mathf.Clamp01(Mathf.Sin(u * Mathf.PI * 2f) * 2f);
                    return;
                }
                case MapRoadEventType.Convoy:
                {
                    var x = part == 0 ? 0.26f : part == 1 ? 0.45f : 0.62f;
                    position = center + In(type, x + Mathf.Sin(u * 7f + part) * 0.03f, Mathf.Lerp(0.50f, 0.96f, u)) * icon;
                    size = 0.075f * icon;
                    alpha = Mathf.Clamp01(Mathf.Sin(u * Mathf.PI) * 1.5f);
                    return;
                }
                default:
                    position = center;
                    size = 0f;
                    alpha = 0f;
                    return;
            }
        }

        /// <summary>A place in the type's picture, shares of its cell, as an offset from the road point under it.</summary>
        static Vector2 In(MapRoadEventType type, Vector2 cell) => cell - MapEventSheet.RoadAt(MapEventSheet.IndexOf(type));

        static Vector2 In(MapRoadEventType type, float x, float y) => In(type, new Vector2(x, y));

        static float Fraction(float value)
        {
            return value - Mathf.Floor(value);
        }

        Vector2 FlowAt(int slot, float u)
        {
            var count = _flowCount[slot];
            if (count < 2)
                return _center[slot];
            var start = slot * FlowPoints;
            var target = u * _along[start + count - 1];
            for (var i = 1; i < count; i++)
            {
                var to = _along[start + i];
                if (target <= to || i == count - 1)
                {
                    var from = _along[start + i - 1];
                    var t = to - from > 1e-6f ? Mathf.Clamp01((target - from) / (to - from)) : 0f;
                    return Vector2.Lerp(_points[start + i - 1], _points[start + i], t);
                }
            }

            return _points[start + count - 1];
        }

        void SampleFlow(int slot, string edgeId, Vector2 center)
        {
            var start = slot * FlowPoints;
            _flowMin[slot] = center;
            _flowMax[slot] = center;
            if (string.IsNullOrEmpty(edgeId) || !MapRoadNetwork.TryGetEdge(edgeId, out var edge) || edge.Count < 2)
                return;
            var count = Mathf.Min(edge.Count, FlowPoints);
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            var length = 0f;
            for (var i = 0; i < count; i++)
            {
                var source = count == edge.Count ? i : Mathf.RoundToInt(i * (edge.Count - 1) / (float)(count - 1));
                var lonLat = MapRoadNetwork.EdgePoint(edge, source);
                var world = MapProjection.Project(lonLat.y, lonLat.x);
                if (i > 0)
                    length += (world - _points[start + i - 1]).magnitude;
                _points[start + i] = world;
                _along[start + i] = length;
                min = Vector2.Min(min, world);
                max = Vector2.Max(max, world);
            }

            _flowCount[slot] = count;
            _flowMin[slot] = min;
            _flowMax[slot] = max;
        }

        void EnsureParts(int slot)
        {
            var first = slot * PartsPerSlot;
            if (_parts[first] != null)
                return;
            for (var p = 0; p < PartsPerSlot; p++)
            {
                var item = new GameObject(PartName + (slot * PartsPerSlot + p), typeof(SpriteRenderer));
                item.hideFlags = HideFlags.DontSave;
                if (_parent != null)
                    item.transform.SetParent(_parent, false);
                var renderer = item.GetComponent<SpriteRenderer>();
                renderer.sortingOrder = Order;
                item.SetActive(false);
                _parts[first + p] = renderer;
            }
        }

        void Place(int index, Vector2 position, float size, float alpha)
        {
            var renderer = _parts[index];
            if (renderer == null)
                return;
            var slot = index / PartsPerSlot;
            var part = index % PartsPerSlot;
            Look(renderer, _type[slot], part, index);
            var color = renderer.color;
            color.a = alpha;
            renderer.color = color;
            var scale = size / (_partBase[index] > 1e-5f ? _partBase[index] : 1f);
            var transform = renderer.transform;
            transform.localPosition = new Vector3(position.x, position.y, NearZ);
            var order = InFront(_type[slot]) ? MapRoadEventLayer.IconOrder : Order;
            if (renderer.sortingOrder != order)
                renderer.sortingOrder = order;
            transform.localScale = new Vector3(scale, scale, 1f);
            _partPose[index] = new Vector3(position.x, position.y, size);
            Set(index, true);
        }

        /// <summary>The sprite and tone of a type's part; set only when it changes (no per-frame work otherwise).</summary>
        void Look(SpriteRenderer renderer, MapRoadEventType type, int part, int index)
        {
            Sprite sprite;
            Color tone;
            switch (type)
            {
                case MapRoadEventType.Snow:
                    sprite = MapCityMarks.Disc();
                    tone = MapHudPalette.Ice;
                    break;
                case MapRoadEventType.PassClosure:
                case MapRoadEventType.Traffic:
                    sprite = MapCityMarks.Halo();
                    tone = MapHudPalette.Warn;
                    break;
                case MapRoadEventType.RoadWorks:
                case MapRoadEventType.Fog:
                    sprite = MapCityMarks.Halo();
                    tone = MapHudPalette.InkSecondary;
                    break;
                case MapRoadEventType.Storm:
                    sprite = part == 0 ? MapCityMarks.Halo() : MapCityMarks.Disc();
                    tone = MapHudPalette.Ice;
                    break;
                case MapRoadEventType.Accident:
                    sprite = MapCityMarks.InnerRing();
                    tone = MapHudPalette.Warn;
                    break;
                case MapRoadEventType.ClearRoad:
                    sprite = MapCityMarks.Halo();
                    tone = MapHudPalette.Cyan;
                    break;
                case MapRoadEventType.Convoy:
                    sprite = MapCityMarks.Disc();
                    tone = part == 0 ? MapHudPalette.Warn : part == 1 ? MapHudPalette.Ink : MapHudPalette.Cyan;
                    break;
                default:
                    return;
            }

            if (renderer.sprite != sprite)
            {
                renderer.sprite = sprite;
                var height = sprite != null && sprite.bounds.size.y > 1e-5f ? sprite.bounds.size.y : 1f;
                _partBase[index] = height;
            }

            var current = renderer.color;
            if (current.r != tone.r || current.g != tone.g || current.b != tone.b)
                renderer.color = new Color(tone.r, tone.g, tone.b, current.a);
        }

        void Set(int index, bool on)
        {
            if (_partOn[index] == on)
                return;
            _partOn[index] = on;
            var renderer = _parts[index];
            if (renderer != null && renderer.gameObject.activeSelf != on)
                renderer.gameObject.SetActive(on);
        }
    }
}
