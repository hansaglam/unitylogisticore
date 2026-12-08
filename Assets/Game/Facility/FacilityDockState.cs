namespace LogistiCore.Facility
{
    /// <summary>
    /// State of the loading ramp. Part of the shared shape the facility HUD reads: it does not change
    /// meaning without updating that HUD's adapter.
    /// </summary>
    public enum FacilityDockState
    {
        /// <summary>No truck at or on its way to the ramp.</summary>
        Free = 0,

        /// <summary>A truck drives in and backs onto the ramp.</summary>
        Arriving = 1,

        /// <summary>The truck stands at the ramp and the forklift loads it.</summary>
        Docked = 2,

        /// <summary>The loaded truck drives away.</summary>
        Departing = 3
    }

    /// <summary>What the dock forklift is doing. It parks at the pickup point while idle.</summary>
    public enum FacilityForkliftState
    {
        Idle = 0,

        /// <summary>At the pickup point, lifting a pallet.</summary>
        Picking = 1,

        /// <summary>Driving the pallet to the truck.</summary>
        ToTruck = 2,

        /// <summary>Setting the pallet down in the trailer.</summary>
        Dropping = 3,

        /// <summary>Driving back to the pickup point with empty forks.</summary>
        Returning = 4
    }
}
