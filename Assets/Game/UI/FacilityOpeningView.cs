using System.Collections.Generic;
using LogistiCore.Facility;
using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// The camera view the facility opens with, worked out for the screen, its safe area, the HUD panels on it and the
    /// number of ramps (24 December), so the first look shows the whole flow: the main road, the gate with a truck driving
    /// in, the waiting places, every ramp with its label, and the turning area at the lanes' end.
    /// <para>
    /// The angle never changes; the view is the closest one that keeps:
    /// </para>
    /// <list type="bullet">
    /// <item>a truck at the gate whole inside the safe area's left edge and above the screen's bottom edge;</item>
    /// <item>the gate's booth clear of the tab bar: left of it, or above it on narrow screens;</item>
    /// <item>every ramp's label under the top bar, right of the ramp summary, and left of the shipment card or under it;</item>
    /// <item>the turning area's lines and arrows under the shipment card, never behind it;</item>
    /// <item>a truck at the last ramp inside the safe area's right edge.</item>
    /// </list>
    /// A world point lands on the screen at centre + (view point − view centre) × pixels per unit, so each rule is a
    /// straight line in the view's centre and scale, and the closest view is found directly, without searching. Pure: the
    /// same screen always gives the same view.
    /// </summary>
    public static class FacilityOpeningView
    {
        /// <summary>
        /// Room between the scene's edge pieces and the screen's (safe) edges, points. This and <see cref="TabGapPoints"/> are
        /// small on purpose: on a 16:9 phone the truck at the gate and the booth share the narrow strip left of the tab bar,
        /// and every point there moves the camera away from the ramps (six tabs, 5 ramps: 6 + 8 points gave a view so wide
        /// that labels hid and a tap on a door answered for the next ramp).
        /// </summary>
        public const float EdgePoints = 5f;

        /// <summary>Room between a scene piece or label and a HUD panel, points.</summary>
        public const float PanelGapPoints = 6f;
        public const float TabGapPoints = 5f;

        /// <summary>Half the widest ramp label ("R2 · Yanaşıyor" with its dot and padding, 100 points at 1920×1080), points.</summary>
        public const float LabelHalfPoints = 50.5f;

        /// <summary>The ramp summary as drawn with a long count line ("1 yükleniyor · 1 yanaşıyor"), points from the panel's left.</summary>
        public const float SummaryPoints = 165f;

        /// <summary>Where the view sits inside the room the rules leave: 0 shows more of the road and the gate, 1 more of the ramps.</summary>
        const float SideShare = 0.3f;
        const float HeightShare = 0.2f;

        /// <summary>How far a truck's cab has come when it stands at the lowered entry barrier: its front just short of the gate.</summary>
        const float BarrierStop = 0.6f;

        struct Rule
        {
            /// <summary>The scene point's view-plane coordinate on this axis (world units).</summary>
            public float View;

            /// <summary>The screen coordinate it must stay beyond, from the screen's centre (pixels).</summary>
            public float Pixel;

            public Rule(float view, float pixel)
            {
                View = view;
                Pixel = pixel;
            }
        }

        /// <summary>Everything the rules need of one screen.</summary>
        struct Panels
        {
            public float Width;
            public float Height;
            public Rect Safe;
            public Rect Frame;
            public Rect Card;
            public Rect Tab;
            public float SummaryRight;
            public float Point;
        }

        /// <summary>
        /// The opening view's ground focus (world XZ) and orthographic size on a <paramref name="screenWidth"/> ×
        /// <paramref name="screenHeight"/> screen with <paramref name="ramps"/> active ramps. False when no view keeps every
        /// rule (a window far from any phone or tablet); the caller then keeps the view it has.
        /// </summary>
        public static bool TryEvaluate(
            float screenWidth,
            float screenHeight,
            Rect safeArea,
            int ramps,
            FacilityYardRoutes routes,
            float pitchDegrees,
            float yawDegrees,
            out Vector2 focus,
            out float size)
        {
            focus = default;
            size = 0f;
            if (routes == null || screenWidth < 1f || screenHeight < 1f)
                return false;

            ramps = Mathf.Clamp(ramps, 1, FacilityYardRoutes.MaxRamps);
            var hud = FacilityHudLayout.Evaluate(screenWidth, screenHeight, safeArea);
            var screen = new Panels
            {
                Width = screenWidth,
                Height = screenHeight,
                Safe = safeArea.width < 1f || safeArea.height < 1f ? new Rect(0f, 0f, screenWidth, screenHeight) : safeArea,
                Frame = hud.Frame,
                Card = hud.CardEmpty,
                Tab = AppTabBarLayout.Evaluate(screenWidth, screenHeight, safeArea).Bar,
                SummaryRight = hud.Ramp.xMin + Mathf.Min(hud.Ramp.width, SummaryPoints * hud.Point),
                Point = hud.Point
            };

            var found = false;
            var centre = Vector2.zero;
            for (var option = 0; option < 4; option++)
            {
                if (!TrySolve(screen, ramps, routes, pitchDegrees, yawDegrees, (option & 1) != 0, (option & 2) != 0, out var c, out var s) || (found && s >= size))
                    continue;
                found = true;
                centre = c;
                size = s;
            }

            if (!found)
                return false;

            var origin = routes.Layout.Origin;
            focus = FacilityCameraFraming.GroundUnder(centre, pitchDegrees, yawDegrees);
            focus += new Vector2(origin.x, origin.z);
            return true;
        }

        static bool TrySolve(
            Panels screen,
            int ramps,
            FacilityYardRoutes routes,
            float pitch,
            float yaw,
            bool boothAboveTabs,
            bool labelUnderCard,
            out Vector2 centre,
            out float size)
        {
            var left = new List<Rule>();
            var right = new List<Rule>();
            var bottom = new List<Rule>();
            var top = new List<Rule>();
            var pt = screen.Point;
            var middle = new Vector2(screen.Width * 0.5f, screen.Height * 0.5f);
            var edge = EdgePoints * pt;
            var gap = PanelGapPoints * pt;
            var origin = routes.Layout.Origin;
            var floor = Mathf.Max(edge, screen.Safe.yMin) - middle.y;

            Vector2 View(Vector2 yard, float height)
            {
                return FacilityCameraFraming.ViewOffset(routes.ToWorld(yard, height), new Vector2(origin.x, origin.z), origin.y, pitch, yaw);
            }

            // The truck at the gate.
            GateTruck(routes, out var gateRoot, out var gateHeading);
            var side = new Vector2(-gateHeading.y, gateHeading.x) * FacilityYardRoutes.HalfWidth;
            var gateMin = new Vector2(float.MaxValue, float.MaxValue);
            for (var i = 0; i < 8; i++)
            {
                var along = (i & 1) == 0 ? FacilityYardRoutes.FrontOverhang : -FacilityYardRoutes.RearOverhang;
                var corner = gateRoot + gateHeading * along + ((i & 2) == 0 ? side : -side);
                gateMin = Vector2.Min(gateMin, View(corner, (i & 4) == 0 ? 0f : FacilityCameraFraming.TruckHeight));
            }

            left.Add(new Rule(gateMin.x, screen.Safe.xMin + edge - middle.x));
            bottom.Add(new Rule(gateMin.y, floor));

            // The booth with its roof, and the guard beside it.
            var booth = FacilityYardScenery.Box(FacilityYardScenery.BoothIndex, routes.Layout.CellSize);
            var guard = FacilityYardDecor.GuardSpot(routes.Layout.CellSize);
            var boothMin = booth.Center - booth.HalfExtents - Vector2.one * FacilityModelKit.BoothRoofOverhang;
            var boothMax = Vector2.Max(booth.Center + booth.HalfExtents, guard) + Vector2.one * FacilityModelKit.BoothRoofOverhang;
            var boothRight = Mathf.Max(View(boothMax, 0f).x, View(boothMax, FacilityModelKit.BoothHeight).x);
            var boothBottom = View(new Vector2(boothMin.x, boothMax.y), 0f).y;
            if (boothAboveTabs)
            {
                bottom.Add(new Rule(boothBottom, screen.Tab.yMax + gap - middle.y));
            }
            else
            {
                bottom.Add(new Rule(boothBottom, floor));
                right.Add(new Rule(boothRight, screen.Tab.xMin - TabGapPoints * pt - middle.x));
            }

            // The ramps' labels.
            var labelTop = (FacilityHudLayout.GaugeGapPoints + FacilityHudLayout.GaugeHeightPoints) * pt;
            var labelHalf = LabelHalfPoints * pt;
            for (var r = 0; r < ramps; r++)
            {
                var door = FacilityCameraFraming.ViewOffset(routes.Door(r), new Vector2(origin.x, origin.z), origin.y, pitch, yaw);
                top.Add(new Rule(door.y, screen.Frame.yMax - 2f * pt - labelTop - middle.y));
                if (r == 0)
                    left.Add(new Rule(door.x, screen.SummaryRight + gap + labelHalf - middle.x));
                if (r != ramps - 1)
                    continue;
                if (labelUnderCard)
                    top.Add(new Rule(door.y, screen.Card.yMin - gap - labelTop - middle.y));
                else
                    right.Add(new Rule(door.x, screen.Card.xMin - gap - labelHalf - middle.x));
            }

            // A truck at the last ramp, and the turning area's painted half circle.
            var last = routes.ParkedRoot(FacilityYardRoutes.BayPlace(ramps - 1));
            right.Add(new Rule(View(last + new Vector2(FacilityYardRoutes.HalfWidth, FacilityYardRoutes.FrontOverhang), 0f).x, screen.Safe.xMax - TabGapPoints * pt - middle.x));
            var turn = new Vector2(FacilityYardRoutes.TurnX(ramps), (routes.EntryLaneY + routes.ExitLaneY) * 0.5f);
            // Its highest point on the screen is the one farthest north-east.
            var turnTop = View(turn + new Vector2(1f, -1f).normalized * FacilityYardRoutes.TurnRadius, 0f);
            top.Add(new Rule(turnTop.y, screen.Card.yMin - gap - middle.y));

            centre = default;
            size = 0f;
            var least = 0f;
            var most = float.MaxValue;
            if (!Scale(left, right, ref least, ref most) || !Scale(bottom, top, ref least, ref most) || least > most || !(least > 0f))
                return false;

            // World units per pixel is settled; the centre may still move a little: see SideShare and HeightShare.
            centre = new Vector2(Middle(left, right, least, SideShare), Middle(bottom, top, least, HeightShare));
            size = least * screen.Height * 0.5f;
            return true;
        }

        /// <summary>
        /// The ground this view keeps for a truck driving in, its cab's front at the entry barrier (yard metres): halfway round
        /// a quarter circle from its lane on the main road onto the entry lane.
        /// </summary>
        internal static void GateTruck(FacilityYardRoutes routes, out Vector2 root, out Vector2 heading)
        {
            const float radius = FacilityYardRoutes.TruckLaneOffset;
            var turn = new Vector2(routes.GateX, routes.EntryLaneY - radius);
            root = default;
            heading = Vector2.up;
            for (var degrees = 0; degrees <= 90; degrees++)
            {
                var a = degrees * Mathf.Deg2Rad;
                heading = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                root = turn + new Vector2(-Mathf.Cos(a), Mathf.Sin(a)) * radius;
                if (root.x + heading.x * FacilityYardRoutes.FrontOverhang >= routes.GateX - BarrierStop)
                    return;
            }
        }

        /// <summary>
        /// Narrows the scale (world units per pixel) so that one centre can keep every rule on this axis: each point that
        /// must stay beyond a low edge against each that must stay short of a high edge.
        /// </summary>
        static bool Scale(List<Rule> low, List<Rule> high, ref float least, ref float most)
        {
            for (var i = 0; i < low.Count; i++)
            {
                for (var j = 0; j < high.Count; j++)
                {
                    var world = high[j].View - low[i].View;
                    var pixels = high[j].Pixel - low[i].Pixel;
                    if (pixels > 0.01f)
                        least = Mathf.Max(least, world / pixels);
                    else if (world > 0f)
                        return false;
                    else if (pixels < -0.01f)
                        most = Mathf.Min(most, world / pixels);
                }
            }

            return true;
        }

        /// <summary>The view centre on one axis, <paramref name="share"/> of the way through the room the rules leave at this scale.</summary>
        static float Middle(List<Rule> low, List<Rule> high, float unitsPerPixel, float share)
        {
            var from = float.MinValue;
            var to = float.MaxValue;
            for (var i = 0; i < high.Count; i++)
                from = Mathf.Max(from, high[i].View - high[i].Pixel * unitsPerPixel);
            for (var i = 0; i < low.Count; i++)
                to = Mathf.Min(to, low[i].View - low[i].Pixel * unitsPerPixel);
            return Mathf.Lerp(from, to, share);
        }
    }
}
