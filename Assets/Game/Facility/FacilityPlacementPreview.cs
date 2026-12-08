using LogistiCore.Backend;

namespace LogistiCore.Facility
{
    /// <summary>Why the ghost is green or red. Only a preview: the server re-checks everything.</summary>
    public enum FacilityPlacementVerdict
    {
        Valid = 0,
        /// <summary>No ready facility state was read yet.</summary>
        NoFacility = 1,
        /// <summary>The structure type is not in the read's nextBuilds.</summary>
        UnknownType = 2,
        LimitReached = 3,
        /// <summary>The server marked the next tier as level-locked.</summary>
        Locked = 4,
        RotationNotAllowed = 5,
        OutOfBounds = 6,
        OutsideZone = 7,
        Occupied = 8,
        /// <summary>Another construction is still running (one build queue).</summary>
        QueueBusy = 9
    }

    /// <summary>
    /// Green/red ghost check from the geometry and hints of the last getMyFacilityState read, in the order the
    /// server checks (FACILITY_CONTRACT §5.1): limit, level lock, rotation, plot and zone, overlap, queue.
    /// Funds are not checked here; the client does not decide affordability. Nothing here allocates.
    /// </summary>
    public static class FacilityPlacementPreview
    {
        public static FacilityPlacementVerdict Evaluate(
            ClientFacilityState state,
            string structureType,
            int x,
            int y,
            int rotation,
            bool constructionActive)
        {
            if (state == null || !state.FacilityReady || state.GridWidth <= 0 || state.GridHeight <= 0)
                return FacilityPlacementVerdict.NoFacility;
            if (!state.TryGetNextBuild(structureType, out var build))
                return FacilityPlacementVerdict.UnknownType;
            if (!build.HasNext)
                return FacilityPlacementVerdict.LimitReached;
            if (build.Locked)
                return FacilityPlacementVerdict.Locked;
            return EvaluateGeometry(state, build, x, y, rotation, constructionActive);
        }

        /// <summary>The geometry part only (rotation, plot, zone, overlap, queue) for an already chosen build row.</summary>
        public static FacilityPlacementVerdict EvaluateGeometry(
            ClientFacilityState state,
            in ClientFacilityNextBuild build,
            int x,
            int y,
            int rotation,
            bool constructionActive)
        {
            if (!build.AllowsRotation(rotation))
                return FacilityPlacementVerdict.RotationNotAllowed;

            var rect = build.Footprint(x, y, rotation);
            if (!state.Plot.Contains(rect))
                return FacilityPlacementVerdict.OutOfBounds;
            if (!InsideAnyZone(state.ZonesFor(build.Zone), rect))
                return FacilityPlacementVerdict.OutsideZone;
            if (Overlaps(state, rect))
                return FacilityPlacementVerdict.Occupied;
            if (constructionActive)
                return FacilityPlacementVerdict.QueueBusy;
            return FacilityPlacementVerdict.Valid;
        }

        public static bool InsideAnyZone(ClientFacilityRect[] zones, ClientFacilityRect rect)
        {
            if (zones == null)
                return false;
            for (var i = 0; i < zones.Length; i++)
            {
                if (zones[i].Contains(rect))
                    return true;
            }

            return false;
        }

        /// <summary>True when the rectangle touches a fixed structure or any placed one (under construction included).</summary>
        public static bool Overlaps(ClientFacilityState state, ClientFacilityRect rect)
        {
            var fixedRows = state.Fixed;
            for (var i = 0; i < fixedRows.Length; i++)
            {
                if (fixedRows[i].Rect.Overlaps(rect))
                    return true;
            }

            var structures = state.Structures;
            for (var i = 0; i < structures.Length; i++)
            {
                if (structures[i].Rect.Overlaps(rect))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// The first anchor, scanning the build's zones row by row, where the footprint fits the plot, its zone and
        /// free cells (ignoring the queue). Used to drop a freshly selected ghost somewhere sensible.
        /// </summary>
        public static bool TryFindFreeAnchor(ClientFacilityState state, in ClientFacilityNextBuild build, int rotation, out int x, out int y)
        {
            x = 0;
            y = 0;
            if (state == null || !state.FacilityReady)
                return false;
            var zones = state.ZonesFor(build.Zone);
            for (var z = 0; z < zones.Length; z++)
            {
                var zone = zones[z];
                for (var ay = zone.Y; ay < zone.YMax; ay++)
                {
                    for (var ax = zone.X; ax < zone.XMax; ax++)
                    {
                        if (EvaluateGeometry(state, build, ax, ay, rotation, false) != FacilityPlacementVerdict.Valid)
                            continue;
                        x = ax;
                        y = ay;
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
