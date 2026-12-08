using LogistiCore.Backend;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The v3 facility layout's fixed cells (FACILITY_CONTRACT §0.3, catalog <c>lc_dev_facility_v3</c>), for what the
    /// client draws before or without a facility read: the generated scene's building and starter ramps, the demo truck
    /// yard's bays and waiting places, and the build plot shown before the first read. Presentation only: once the
    /// facility state is read, its geometry is the server's and build mode uses that. Tests keep these equal to the
    /// contract's table.
    /// </summary>
    public static class FacilityV3Layout
    {
        public const string PlotId = "starter_30x22";
        public const int GridWidth = 30;
        public const int GridHeight = 22;
        public const int CellMeters = 2;

        /// <summary>Starter ramps (slots 1 and 2); extra ramps fill slots 3..5 in order.</summary>
        public const int FixedRamps = 2;
        public const int MaxRamps = ClientFacilityVocabulary.DockSlotCount;

        /// <summary>The warehouse, 24 × 16 m. Its dock face is south (the y = 9 edge).</summary>
        public static readonly ClientFacilityRect Building = new ClientFacilityRect(5, 1, 12, 8);

        /// <summary>The cold room's place, against the building's west face.</summary>
        public static readonly ClientFacilityRect ColdRoomSlot = new ClientFacilityRect(1, 2, 4, 6);

        /// <summary>Closed to building: trucks enter on the west (x = 0) and leave on the east (x = 29).</summary>
        public static readonly ClientFacilityRect TruckLane = new ClientFacilityRect(0, 19, 30, 2);

        /// <summary>Closed to building: the bays the docked trucks stand in.</summary>
        public static readonly ClientFacilityRect DockApron = new ClientFacilityRect(5, 11, 12, 8);

        /// <summary>Closed to building: the waiting places.</summary>
        public static readonly ClientFacilityRect WaitingYard = new ClientFacilityRect(19, 11, 10, 8);

        public const string ZoneDockApron = "dock_apron";
        public const string ZoneWaitingYard = "waiting_yard";

        /// <summary>The door and ramp module of dock slot <paramref name="slot"/> (1..5) on the building's south face.</summary>
        public static ClientFacilityRect Ramp(int slot)
        {
            return new ClientFacilityRect(4 + 2 * slot, 9, 2, 2);
        }

        /// <summary>Where a truck docked at slot <paramref name="slot"/> stands, from the ramp down to the lane.</summary>
        public static ClientFacilityRect Bay(int slot)
        {
            return new ClientFacilityRect(4 + 2 * slot, 11, 2, 8);
        }

        /// <summary>The waiting place of slot <paramref name="slot"/>: one per ramp.</summary>
        public static ClientFacilityRect Waiting(int slot)
        {
            return new ClientFacilityRect(17 + 2 * slot, 11, 2, 8);
        }

        public static bool IsFixedSlot(int slot)
        {
            return slot >= 1 && slot <= FixedRamps;
        }

        /// <summary>The closed zones in the contract's order: lane, apron, waiting yard.</summary>
        public static ClientFacilityClosedZone[] ClosedZones()
        {
            return new[]
            {
                new ClientFacilityClosedZone(ClientFacilityVocabulary.TruckLane, TruckLane),
                new ClientFacilityClosedZone(ZoneDockApron, DockApron),
                new ClientFacilityClosedZone(ZoneWaitingYard, WaitingYard)
            };
        }
    }
}
