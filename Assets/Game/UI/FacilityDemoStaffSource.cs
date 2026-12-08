using System;

namespace LogistiCore.UI
{
    /// <summary>
    /// The staff screen's demo data while there is no session: the synthetic emulator catalog
    /// (STAFF_CONTRACT §2 and §14, lc_dev_staff_v3) as the backend would answer it for a company at
    /// level 4 with the starting facility (2 ramps, no cold room) and 15,000 LGC: one warehouse worker
    /// and one forklift operator hired. The verdicts (can hire, locked, limit) are fixed fixture values,
    /// not computed. Commands are not available: hire and dismiss stay disabled with a note.
    /// </summary>
    public sealed class FacilityDemoStaffSource : IFacilityStaffSource
    {
        public const string DemoWorkerId = "st_demo_worker_1";
        public const string DemoOperatorId = "st_demo_operator_1";
        public const string Currency = "LGC";
        public const int Scale = 2;

        readonly FacilityStaffRoster _roster;

        public FacilityDemoStaffSource()
        {
            var employees = new[]
            {
                new FacilityStaffEmployee(DemoWorkerId, FacilityStaffRoles.Worker, 1, "30000", new FacilityStaffEffects(4, 0, false)),
                new FacilityStaffEmployee(DemoOperatorId, FacilityStaffRoles.Operator, 1, "45000", new FacilityStaffEffects(0, 6, false))
            };
            var roles = new[]
            {
                new FacilityStaffRole(FacilityStaffRoles.Worker, 1, 2, new[]
                {
                    new FacilityStaffOption(1, 2, "300000", "30000", new FacilityStaffEffects(4, 0, false), true, null),
                    new FacilityStaffOption(2, 5, "600000", "45000", new FacilityStaffEffects(6, 0, false), false, FacilityStaffRoles.BlockedLocked),
                    new FacilityStaffOption(3, 8, "1000000", "60000", new FacilityStaffEffects(8, 0, false), false, FacilityStaffRoles.BlockedLocked)
                }),
                new FacilityStaffRole(FacilityStaffRoles.Operator, 1, 2, new[]
                {
                    new FacilityStaffOption(1, 3, "400000", "45000", new FacilityStaffEffects(0, 6, false), true, null),
                    new FacilityStaffOption(2, 6, "800000", "65000", new FacilityStaffEffects(0, 8, false), false, FacilityStaffRoles.BlockedLocked),
                    new FacilityStaffOption(3, 9, "1300000", "85000", new FacilityStaffEffects(0, 10, false), false, FacilityStaffRoles.BlockedLocked)
                }),
                new FacilityStaffRole(FacilityStaffRoles.Manager, 0, 1, new[]
                {
                    new FacilityStaffOption(1, 6, "1500000", "90000", new FacilityStaffEffects(0, 0, true), false, FacilityStaffRoles.BlockedLocked)
                })
            };
            _roster = new FacilityStaffRoster(employees, roles, 2, 16, "75000", 2, Currency, Scale);
        }

        public bool IsDemo => true;

        /// <summary>The demo sends nothing: hiring and dismissal open with live play.</summary>
        public bool CommandsAvailable => false;

        public bool TryGetRoster(out FacilityStaffRoster roster)
        {
            roster = _roster;
            return true;
        }

        public void Hire(string role, int level, Action<FacilityStaffResult> done)
        {
            done?.Invoke(FacilityStaffResult.Failure("LIVE_HOLD"));
        }

        public void Fire(string staffId, Action<FacilityStaffResult> done)
        {
            done?.Invoke(FacilityStaffResult.Failure("LIVE_HOLD"));
        }
    }
}
