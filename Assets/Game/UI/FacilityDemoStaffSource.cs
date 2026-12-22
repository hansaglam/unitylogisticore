using System;
using System.Collections.Generic;
using System.Globalization;
using LogistiCore.Map;

namespace LogistiCore.UI
{
    /// <summary>
    /// The staff screen's demo while there is no session. It plays the server with the synthetic emulator catalog
    /// (STAFF_CONTRACT §2 and §14, lc_dev_staff_v3) for the starting facility (2 ramps, no cold room): one warehouse worker
    /// and one forklift operator hired at first. Hiring spends the demo company's LGC and dismissing is free, so both can be
    /// tried to the end; nothing is ever sent. The roster lasts as long as the play session, like the demo shop.
    /// </summary>
    public sealed class FacilityDemoStaffSource : IFacilityStaffSource
    {
        public const string DemoWorkerId = "st_demo_worker_1";
        public const string DemoOperatorId = "st_demo_operator_1";
        public const string Currency = "LGC";
        public const int Scale = 2;
        const int MaxStaff = 16;

        static readonly List<FacilityStaffEmployee> Staff = new List<FacilityStaffEmployee>();
        static FacilityStaffRoster _roster;
        static string _rosterBalance;
        static int _seq;

        static FacilityDemoStaffSource()
        {
            Reset();
        }

        /// <summary>How many work in the demo facility.</summary>
        public static int Hired => Staff.Count;

        /// <summary>LGC the demo company spent on hiring, minor units.</summary>
        public static long Spent { get; private set; }

        public static void Reset()
        {
            Staff.Clear();
            Staff.Add(new FacilityStaffEmployee(DemoWorkerId, FacilityStaffRoles.Worker, 1, "30000", new FacilityStaffEffects(4, 0, false)));
            Staff.Add(new FacilityStaffEmployee(DemoOperatorId, FacilityStaffRoles.Operator, 1, "45000", new FacilityStaffEffects(0, 6, false)));
            Spent = 0;
            _seq = 2;
            _roster = null;
        }

        public bool IsDemo => true;
        public bool CommandsAvailable => true;

        public bool TryGetRoster(out FacilityStaffRoster roster)
        {
            // The same roster until something changes: the screen compares it to know when to draw again.
            var balance = MapDispatchDemo.BalanceMinor;
            if (_roster == null || _rosterBalance != balance)
            {
                _rosterBalance = balance;
                _roster = Build(long.Parse(balance, CultureInfo.InvariantCulture));
            }

            roster = _roster;
            return true;
        }

        static FacilityStaffRoster Build(long balance)
        {
            var roles = new[]
            {
                Role(FacilityStaffRoles.Worker, 2, balance, new[]
                {
                    new FacilityStaffOption(1, 2, "300000", "30000", new FacilityStaffEffects(4, 0, false), true, null),
                    new FacilityStaffOption(2, 5, "600000", "45000", new FacilityStaffEffects(6, 0, false), false, FacilityStaffRoles.BlockedLocked),
                    new FacilityStaffOption(3, 8, "1000000", "60000", new FacilityStaffEffects(8, 0, false), false, FacilityStaffRoles.BlockedLocked)
                }),
                Role(FacilityStaffRoles.Operator, 2, balance, new[]
                {
                    new FacilityStaffOption(1, 3, "400000", "45000", new FacilityStaffEffects(0, 6, false), true, null),
                    new FacilityStaffOption(2, 6, "800000", "65000", new FacilityStaffEffects(0, 8, false), false, FacilityStaffRoles.BlockedLocked),
                    new FacilityStaffOption(3, 9, "1300000", "85000", new FacilityStaffEffects(0, 10, false), false, FacilityStaffRoles.BlockedLocked)
                }),
                Role(FacilityStaffRoles.Manager, 1, balance, new[]
                {
                    new FacilityStaffOption(1, 6, "1500000", "90000", new FacilityStaffEffects(0, 0, true), false, FacilityStaffRoles.BlockedLocked)
                })
            };
            var salaries = 0L;
            for (var i = 0; i < Staff.Count; i++)
                salaries += Minor(Staff[i].SalaryPerHour);
            return new FacilityStaffRoster(
                Staff.ToArray(), roles, Staff.Count, MaxStaff, salaries.ToString(CultureInfo.InvariantCulture), _seq, Currency, Scale);
        }

        /// <summary>The demo server's verdict on the options its level opens: the role's limit, then the money.</summary>
        static FacilityStaffRole Role(string role, int limit, long balance, FacilityStaffOption[] options)
        {
            var hired = 0;
            for (var i = 0; i < Staff.Count; i++)
            {
                if (Staff[i].Role == role)
                    hired++;
            }

            for (var i = 0; i < options.Length; i++)
            {
                var o = options[i];
                var reason = !o.CanHire ? o.BlockedReason
                    : hired >= limit ? FacilityStaffRoles.BlockedLimit
                    : balance < Minor(o.HirePrice) ? FacilityStaffRoles.BlockedFunds : null;
                options[i] = new FacilityStaffOption(o.Level, o.RequiredLevel, o.HirePrice, o.SalaryPerHour, o.Effects, reason == null, reason);
            }

            return new FacilityStaffRole(role, hired, limit, options);
        }

        static long Minor(string value)
        {
            return long.Parse(value, CultureInfo.InvariantCulture);
        }

        public void Hire(string role, int level, Action<FacilityStaffResult> done)
        {
            TryGetRoster(out var roster);
            foreach (var row in roster.Roles)
            {
                foreach (var option in row.Options)
                {
                    if (row.Role != role || option.Level != level || !option.CanHire)
                        continue;
                    Staff.Add(new FacilityStaffEmployee("st_demo_" + ++_seq, role, level, option.SalaryPerHour, option.Effects));
                    Spent += Minor(option.HirePrice);
                    Changed(done);
                    return;
                }
            }

            done?.Invoke(FacilityStaffResult.Failure("STAFF_LIMIT_REACHED"));
        }

        public void Fire(string staffId, Action<FacilityStaffResult> done)
        {
            if (Staff.RemoveAll(employee => employee.StaffId == staffId) == 0)
            {
                done?.Invoke(FacilityStaffResult.Failure("STAFF_NOT_FOUND"));
                return;
            }

            _seq++;
            Changed(done);
        }

        static void Changed(Action<FacilityStaffResult> done)
        {
            _roster = null;
            MapCompanyEconomyRead.RepaintDemo();
            done?.Invoke(FacilityStaffResult.Success());
        }
    }
}
