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
        /// <summary>The read names no place for the next build (no free dock slot or no cold room slot).</summary>
        NoSlot = 5,
        OutOfBounds = 6,
        /// <summary>On a zone closed to building, such as the truck lane. Never valid.</summary>
        ClosedZone = 7,
        /// <summary>On the building or another structure.</summary>
        Occupied = 8,
        /// <summary>Another construction is still running (one build queue).</summary>
        QueueBusy = 9,
        /// <summary>Not on the place the server assigned for this build (v3 places are fixed).</summary>
        OutsideSlot = 10
    }

    /// <summary>
    /// Green/red ghost check from the geometry and hints of the last getMyFacilityState read (v3, FACILITY_CONTRACT §0).
    /// The server assigns every place: the next extra ramp goes into the next free dock slot, the cold room into its slot.
    /// The ghost is green only on that place; anything touching a closed zone (the truck lane) is red, always.
    /// Funds are not checked here; the client does not decide affordability. Nothing here allocates.
    /// </summary>
    public static class FacilityPlacementPreview
    {
        public static FacilityPlacementVerdict Evaluate(
            ClientFacilityState state,
            string structureType,
            ClientFacilityRect rect,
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
            if (!state.TryGetTarget(build, out var target))
                return FacilityPlacementVerdict.NoSlot;
            return EvaluateGeometry(state, target, rect, constructionActive);
        }

        /// <summary>The geometry part only (plot, closed zones, overlap, assigned place, queue) for a known target.</summary>
        public static FacilityPlacementVerdict EvaluateGeometry(
            ClientFacilityState state,
            ClientFacilityRect target,
            ClientFacilityRect rect,
            bool constructionActive)
        {
            if (rect.W <= 0 || rect.H <= 0 || !state.Plot.Contains(rect))
                return FacilityPlacementVerdict.OutOfBounds;
            if (IsClosed(state, rect))
                return FacilityPlacementVerdict.ClosedZone;
            if (Overlaps(state, rect))
                return FacilityPlacementVerdict.Occupied;
            if (!rect.Equals(target))
                return FacilityPlacementVerdict.OutsideSlot;
            if (constructionActive)
                return FacilityPlacementVerdict.QueueBusy;
            return FacilityPlacementVerdict.Valid;
        }

        /// <summary>True when the rectangle touches any zone closed to building (the truck lane, the apron, the waiting yard).</summary>
        public static bool IsClosed(ClientFacilityState state, ClientFacilityRect rect)
        {
            var zones = state.ClosedZones;
            for (var i = 0; i < zones.Length; i++)
            {
                if (zones[i].Rect.Overlaps(rect))
                    return true;
            }

            return false;
        }

        /// <summary>True when the rectangle touches the building, a starter ramp, a built ramp or any placed structure.</summary>
        public static bool Overlaps(ClientFacilityState state, ClientFacilityRect rect)
        {
            if (state.Building.Overlaps(rect))
                return true;

            var slots = state.DockSlots;
            for (var i = 0; i < slots.Length; i++)
            {
                if (slots[i].IsFixed && slots[i].Ramp.Overlaps(rect))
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
    }
}
