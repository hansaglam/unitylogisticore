using LogistiCore.Backend;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The v3.1 facility layout's fixed cells (FACILITY_CONTRACT §0.3, catalog <c>lc_dev_facility_v4</c>), for what the
    /// client draws before or without a facility read: the generated scene's building, starter ramps, lanes, gate and
    /// waiting places, the truck yard's paths, the demo build backend and the build plot shown before the first read.
    /// Presentation only: once the facility state is read its geometry is the server's and build mode uses that. Tests
    /// keep these equal to the contract's table.
    /// <para>
    /// Bands from north to south (cell y): 0 fence · 1..8 building (wings 3..8) · 9..10 ramps · 11..18 dock apron and
    /// waiting yard (trucks stand here, cab south) · 19..20 entry lane · 21..22 exit lane · 23 fence. The gate is in the
    /// west fence; a main road outside the plot (not part of the grid) leads to it.
    /// </para>
    /// </summary>
    public static class FacilityV3Layout
    {
        public const string CatalogVersion = "lc_dev_facility_v4";
        public const string PlotId = "starter_46x24";
        public const int GridWidth = 46;
        public const int GridHeight = 24;
        public const int CellMeters = 2;

        /// <summary>Starter ramps (slots 1 and 2, on the base building); extra ramps fill slots 3..5 in order.</summary>
        public const int FixedRamps = 2;
        public const int MaxRamps = ClientFacilityVocabulary.DockSlotCount;

        /// <summary>Ramp pitch in cells: a 2-cell ramp and a 2-cell (4 m) gap. Bays and waiting places share it.</summary>
        public const int RampPitch = 4;

        /// <summary>The base warehouse, 24 × 16 m, carrying slots 1–2. Its dock face is south (the y = 9 edge).</summary>
        public static readonly ClientFacilityRect Building = new ClientFacilityRect(17, 1, 12, 8);

        /// <summary>The cold room's place, against the base building's west face.</summary>
        public static readonly ClientFacilityRect ColdRoomSlot = new ClientFacilityRect(13, 2, 4, 6);

        /// <summary>The gate in the west fence: rows 19..20 lead into the entry lane, rows 21..22 out of the exit lane.</summary>
        public static readonly ClientFacilityRect Gate = new ClientFacilityRect(0, 19, 1, 4);

        /// <summary>Closed to building: trucks drive in from the gate along it, east, and dock from it.</summary>
        public static readonly ClientFacilityRect EntryLane = new ClientFacilityRect(0, 19, 45, 2);

        /// <summary>Closed to building: trucks drive out along it, west, to the gate.</summary>
        public static readonly ClientFacilityRect ExitLane = new ClientFacilityRect(0, 21, 45, 2);

        /// <summary>Closed to building: the five waiting places, between the gate and the ramps.</summary>
        public static readonly ClientFacilityRect WaitingYard = new ClientFacilityRect(2, 11, 18, 8);

        /// <summary>Closed to building: the bays the docked trucks stand in, and the turning room east of bay 5.</summary>
        public static readonly ClientFacilityRect DockApron = new ClientFacilityRect(20, 11, 25, 8);

        public const string ZoneEntryLane = "entry_lane";
        public const string ZoneExitLane = "exit_lane";
        public const string ZoneWaitingYard = "waiting_yard";
        public const string ZoneDockApron = "dock_apron";

        /// <summary>The door and ramp module of dock slot <paramref name="slot"/> (1..5) on the dock face.</summary>
        public static ClientFacilityRect Ramp(int slot)
        {
            return new ClientFacilityRect(18 + RampPitch * slot, 9, 2, 2);
        }

        /// <summary>Where a truck docked at slot <paramref name="slot"/> stands, from the ramp down to the entry lane.</summary>
        public static ClientFacilityRect Bay(int slot)
        {
            return new ClientFacilityRect(18 + RampPitch * slot, 11, 2, 8);
        }

        /// <summary>The waiting place of slot <paramref name="slot"/>: one per ramp; slot 1 is next to the ramps, slot 5 next to the gate.</summary>
        public static ClientFacilityRect Waiting(int slot)
        {
            return new ClientFacilityRect(22 - RampPitch * slot, 11, 2, 8);
        }

        /// <summary>The building wing an extra ramp adds (slots 3..5), east of the base building; false for the starter slots.</summary>
        public static bool TryGetWing(int slot, out ClientFacilityRect wing)
        {
            if (slot <= FixedRamps || slot > MaxRamps)
            {
                wing = default;
                return false;
            }

            wing = new ClientFacilityRect(29 + RampPitch * (slot - 3), 3, 4, 6);
            return true;
        }

        public static bool IsFixedSlot(int slot)
        {
            return slot >= 1 && slot <= FixedRamps;
        }

        /// <summary>The closed zones in the contract's order: entry lane, exit lane, waiting yard, dock apron.</summary>
        public static ClientFacilityClosedZone[] ClosedZones()
        {
            return new[]
            {
                new ClientFacilityClosedZone(ZoneEntryLane, EntryLane),
                new ClientFacilityClosedZone(ZoneExitLane, ExitLane),
                new ClientFacilityClosedZone(ZoneWaitingYard, WaitingYard),
                new ClientFacilityClosedZone(ZoneDockApron, DockApron)
            };
        }
    }
}
