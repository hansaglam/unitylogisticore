using LogistiCore.Backend;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Where the facility camera starts and how far it may zoom out, worked out from the v3.1 plot rather than tuned by
    /// eye. The plot is fixed (backend geometry), so on a phone the camera does the work: it opens close on the dock face
    /// (the building's south wall with its doors, the starter ramps, their bays and the active waiting places), filling
    /// the screen band between the top bar and the tab bar, and zooms out far enough to show the whole site with the gate
    /// and the main road.
    /// <para>
    /// The view is <see cref="FacilityCameraRig"/>'s: orthographic at <c>Quaternion.Euler(pitch, yaw, 0)</c>. A world
    /// point projects onto the view plane at <see cref="ViewOffset"/>: x along the camera right, y along the camera up,
    /// in world units. Pure maths with Mathf only; nothing here allocates except the point lists.
    /// </para>
    /// </summary>
    public static class FacilityCameraFraming
    {
        /// <summary>
        /// The design screen band the start view fills, as fractions of the screen: between the shared top bar and the
        /// tab bar, inside the side safe areas (the worst of a 932 × 430 pt phone and a 2868 × 1320 px one with its notch).
        /// </summary>
        public const float BandBottom = 0.16f;
        public const float BandTop = 0.9f;
        public const float BandLeft = 0.07f;

        /// <summary>
        /// The start view's band begins further right, so the starter ramps' doors stand clear of the all-ramps summary
        /// in the top left corner and their gauges sit right above the doors instead of being pushed aside.
        /// </summary>
        public const float StartBandLeft = 0.2f;
        public const float BandRight = 0.93f;

        /// <summary>Landscape phones the start view is framed for (19.5:9).</summary>
        public const float DesignAspect = 932f / 430f;

        /// <summary>Share of the band the framed points fill; the rest is a small margin.</summary>
        public const float StartFill = 0.96f;

        /// <summary>Share of the band the whole site fills at the farthest zoom.</summary>
        public const float SiteFill = 0.98f;

        /// <summary>Ramps and waiting places the start view shows: the starter ramps (the active ones before any build).</summary>
        public const int StartSlots = FacilityV3Layout.FixedRamps;

        /// <summary>Height of the dock face the start view keeps in sight: the base warehouse's wall, up to its eaves.</summary>
        public const float DockFaceHeight = FacilityStructureModels.WarehouseHeight;

        /// <summary>Height of a truck's trailer roof: a parked truck stays in view up to its roof.</summary>
        public const float TruckHeight = 4f;

        /// <summary>
        /// The view-plane offset of <paramref name="world"/> from the ground point <paramref name="focus"/> (world XZ at
        /// <paramref name="groundHeight"/>): x along the camera right, y along the camera up, world units.
        /// </summary>
        public static Vector2 ViewOffset(Vector3 world, Vector2 focus, float groundHeight, float pitchDegrees, float yawDegrees)
        {
            var p = pitchDegrees * Mathf.Deg2Rad;
            var y = yawDegrees * Mathf.Deg2Rad;
            var sinYaw = Mathf.Sin(y);
            var cosYaw = Mathf.Cos(y);
            var dx = world.x - focus.x;
            var dz = world.z - focus.y;
            var dh = world.y - groundHeight;
            return new Vector2(
                cosYaw * dx - sinYaw * dz,
                Mathf.Sin(p) * (sinYaw * dx + cosYaw * dz) + Mathf.Cos(p) * dh);
        }

        /// <summary>
        /// Where <paramref name="world"/> appears on a <paramref name="screenWidth"/> × <paramref name="screenHeight"/>
        /// screen (pixels, origin bottom left) for the camera at <paramref name="focus"/> and orthographic size
        /// <paramref name="size"/>.
        /// </summary>
        public static Vector2 ScreenPoint(
            Vector3 world,
            Vector2 focus,
            float size,
            float groundHeight,
            float pitchDegrees,
            float yawDegrees,
            float screenWidth,
            float screenHeight)
        {
            var offset = ViewOffset(world, focus, groundHeight, pitchDegrees, yawDegrees);
            var pixelsPerUnit = screenHeight / (2f * size);
            return new Vector2(screenWidth * 0.5f + offset.x * pixelsPerUnit, screenHeight * 0.5f + offset.y * pixelsPerUnit);
        }

        /// <summary>
        /// The focus and orthographic size that fit <paramref name="points"/> into the band
        /// (<paramref name="bandLeft"/>..<see cref="BandRight"/>, <see cref="BandBottom"/>..<see cref="BandTop"/>) of a screen of
        /// <paramref name="aspect"/>, filling <paramref name="fill"/> of it along the tighter axis.
        /// </summary>
        public static void Fit(
            Vector3[] points,
            float groundHeight,
            float pitchDegrees,
            float yawDegrees,
            float aspect,
            float fill,
            out Vector2 focus,
            out float size,
            float bandLeft = BandLeft)
        {
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (var i = 0; i < points.Length; i++)
            {
                var v = ViewOffset(points[i], Vector2.zero, groundHeight, pitchDegrees, yawDegrees);
                min = Vector2.Min(min, v);
                max = Vector2.Max(max, v);
            }

            var a = aspect > 0.1f ? aspect : DesignAspect;
            var f = fill > 0.05f ? fill : 1f;
            var byHeight = (max.y - min.y) / (2f * (BandTop - BandBottom) * f);
            var left = Mathf.Clamp(bandLeft, 0f, BandRight - 0.1f);
            var byWidth = (max.x - min.x) / (2f * a * (BandRight - left) * f);
            size = Mathf.Max(byHeight, byWidth, 0.5f);

            // The focus is the ground point under the screen centre: put the points' centre on the band's centre.
            var centre = (min + max) * 0.5f;
            var sx = centre.x - size * a * (left + BandRight - 1f);
            var sy = centre.y - size * (BandBottom + BandTop - 1f);
            focus = GroundUnder(new Vector2(sx, sy), pitchDegrees, yawDegrees);
        }

        /// <summary>The ground point (world XZ, relative to the view origin) whose view-plane offset is <paramref name="view"/>.</summary>
        public static Vector2 GroundUnder(Vector2 view, float pitchDegrees, float yawDegrees)
        {
            var sinPitch = Mathf.Max(0.1f, Mathf.Sin(pitchDegrees * Mathf.Deg2Rad));
            var y = yawDegrees * Mathf.Deg2Rad;
            var sin = Mathf.Sin(y);
            var cos = Mathf.Cos(y);
            var depth = view.y / sinPitch;
            return new Vector2(cos * view.x + sin * depth, -sin * view.x + cos * depth);
        }

        /// <summary>
        /// What the camera opens on: the base building's dock face (its south wall up to the eaves), the starter ramps,
        /// their bays out to the entry lane and the active waiting places (<see cref="StartSlots"/>).
        /// </summary>
        public static Vector3[] StartPoints(FacilityPlotLayout layout)
        {
            var points = new Vector3[8 + StartSlots * 16];
            var n = 0;
            layout.RectWorldBounds(FacilityV3Layout.Building, out var bMin, out var bMax);
            // The dock face (z = bMin.y) at the ground and at the eaves, and the wall's depth at the ground.
            points[n++] = new Vector3(bMin.x, 0f, bMin.y);
            points[n++] = new Vector3(bMax.x, 0f, bMin.y);
            points[n++] = new Vector3(bMin.x, DockFaceHeight, bMin.y);
            points[n++] = new Vector3(bMax.x, DockFaceHeight, bMin.y);
            points[n++] = new Vector3(bMin.x, DockFaceHeight, bMin.y + 2f);
            points[n++] = new Vector3(bMax.x, DockFaceHeight, bMin.y + 2f);
            points[n++] = new Vector3(bMin.x, 0f, bMin.y + 2f);
            points[n++] = new Vector3(bMax.x, 0f, bMin.y + 2f);
            for (var slot = 1; slot <= StartSlots; slot++)
            {
                n = AddRect(points, n, layout, FacilityV3Layout.Bay(slot));
                n = AddRect(points, n, layout, FacilityV3Layout.Waiting(slot));
            }

            for (var i = 0; i < points.Length; i++)
                points[i].y += layout.Origin.y;
            return points;
        }

        /// <summary>The whole site: the plot with the building's roof, and the main road with the gate connector west of it.</summary>
        public static Vector3[] SitePoints(FacilityPlotLayout layout)
        {
            var routes = new FacilityYardRoutes(layout);
            var west = routes.ToWorld(new Vector2(routes.RoadX - FacilityYardRoutes.RoadHalfWidth, 0f)).x;
            var plot = new ClientFacilityRect(0, 0, FacilityV3Layout.GridWidth, FacilityV3Layout.GridHeight);
            layout.RectWorldBounds(plot, out var min, out var max);
            layout.RectWorldBounds(FacilityV3Layout.Building, out var bMin, out var bMax);
            var h = layout.Origin.y;
            return new[]
            {
                new Vector3(west, h, min.y),
                new Vector3(west, h, max.y),
                new Vector3(max.x, h, min.y),
                new Vector3(max.x, h, max.y),
                new Vector3(bMin.x, h + FacilityStructureModels.WarehouseHeight, bMax.y),
                new Vector3(bMax.x, h + FacilityStructureModels.WarehouseHeight, bMax.y),
                new Vector3(bMax.x, h + FacilityStructureModels.WarehouseHeight, bMin.y)
            };
        }

        static int AddRect(Vector3[] points, int n, FacilityPlotLayout layout, ClientFacilityRect rect)
        {
            layout.RectWorldBounds(rect, out var min, out var max);
            points[n++] = new Vector3(min.x, 0f, min.y);
            points[n++] = new Vector3(max.x, 0f, min.y);
            points[n++] = new Vector3(min.x, 0f, max.y);
            points[n++] = new Vector3(max.x, 0f, max.y);
            // A parked truck's height over its place, so a cab at the south end stays in view.
            points[n++] = new Vector3(min.x, TruckHeight, min.y);
            points[n++] = new Vector3(max.x, TruckHeight, min.y);
            points[n++] = new Vector3(min.x, TruckHeight, max.y);
            points[n++] = new Vector3(max.x, TruckHeight, max.y);
            return n;
        }    }
}
