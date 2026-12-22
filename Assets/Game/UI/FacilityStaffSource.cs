using System;
using LogistiCore.Localization;

namespace LogistiCore.UI
{
    /// <summary>
    /// Facility staff roles (STAFF_CONTRACT §2), their names and the error keys the staff screen shows.
    /// The role id is the backend's verbatim; the order is the catalog's fixed order.
    /// </summary>
    public static class FacilityStaffRoles
    {
        public const string Worker = "warehouse_worker";
        public const string Operator = "forklift_operator";
        public const string Manager = "warehouse_manager";

        public const string BlockedLocked = "locked";
        public const string BlockedLimit = "limit_reached";
        public const string BlockedFunds = "insufficient_funds";

        /// <summary>The Ops key of a role's name; empty for an unknown role.</summary>
        public static string NameKey(string role)
        {
            switch (role)
            {
                case Worker:
                    return OpsContent.StaffRoleWorker;
                case Operator:
                    return OpsContent.StaffRoleOperator;
                case Manager:
                    return OpsContent.StaffRoleManager;
                default:
                    return string.Empty;
            }
        }

        /// <summary>The Ops key for a hire option the backend marked as blocked; empty when it is not.</summary>
        public static string BlockedKey(string blockedReason)
        {
            switch (blockedReason)
            {
                case BlockedLocked:
                    return OpsContent.StaffBlockedLocked;
                case BlockedLimit:
                    return OpsContent.StaffBlockedLimit;
                case BlockedFunds:
                    return OpsContent.StaffBlockedFunds;
                default:
                    return string.Empty;
            }
        }
    }

    /// <summary>
    /// What one employee (or a hire option) does, as getMyStaff / getStaffHiringOptions state it:
    /// only the non-zero effects are there. Display data only.
    /// </summary>
    public readonly struct FacilityStaffEffects
    {
        public readonly int PrepLoadsPerHour;
        public readonly int RampLoadsPerHour;
        public readonly bool OfflineCapBonus;

        public FacilityStaffEffects(int prepLoadsPerHour, int rampLoadsPerHour, bool offlineCapBonus)
        {
            PrepLoadsPerHour = prepLoadsPerHour < 0 ? 0 : prepLoadsPerHour;
            RampLoadsPerHour = rampLoadsPerHour < 0 ? 0 : rampLoadsPerHour;
            OfflineCapBonus = offlineCapBonus;
        }
    }

    /// <summary>One hired employee (getMyStaff employees[]). Money is minor units as a decimal string.</summary>
    public readonly struct FacilityStaffEmployee
    {
        public readonly string StaffId;
        public readonly string Role;
        public readonly int Level;
        public readonly string SalaryPerHour;
        public readonly FacilityStaffEffects Effects;

        public FacilityStaffEmployee(string staffId, string role, int level, string salaryPerHour, FacilityStaffEffects effects)
        {
            StaffId = staffId ?? string.Empty;
            Role = role ?? string.Empty;
            Level = level;
            SalaryPerHour = salaryPerHour ?? string.Empty;
            Effects = effects;
        }
    }

    /// <summary>
    /// One hire option (getStaffHiringOptions roles[].options[]): a level of a role with the backend's
    /// price, salary, effect and verdict. <see cref="CanHire"/> and <see cref="BlockedReason"/> are the
    /// server's information only; the hire command checks everything again.
    /// </summary>
    public readonly struct FacilityStaffOption
    {
        public readonly int Level;
        public readonly int RequiredLevel;
        public readonly string HirePrice;
        public readonly string SalaryPerHour;
        public readonly FacilityStaffEffects Effects;
        public readonly bool CanHire;
        public readonly string BlockedReason;

        public FacilityStaffOption(
            int level,
            int requiredLevel,
            string hirePrice,
            string salaryPerHour,
            FacilityStaffEffects effects,
            bool canHire,
            string blockedReason)
        {
            Level = level;
            RequiredLevel = requiredLevel;
            HirePrice = hirePrice ?? string.Empty;
            SalaryPerHour = salaryPerHour ?? string.Empty;
            Effects = effects;
            CanHire = canHire;
            BlockedReason = blockedReason ?? string.Empty;
        }
    }

    /// <summary>A role with how many are hired, the backend's limit for it and its hire options.</summary>
    public readonly struct FacilityStaffRole
    {
        static readonly FacilityStaffOption[] NoOptions = new FacilityStaffOption[0];

        public readonly string Role;
        public readonly int Hired;
        public readonly int Limit;
        public readonly FacilityStaffOption[] Options;

        public FacilityStaffRole(string role, int hired, int limit, FacilityStaffOption[] options)
        {
            Role = role ?? string.Empty;
            Hired = hired < 0 ? 0 : hired;
            Limit = limit < 0 ? 0 : limit;
            Options = options ?? NoOptions;
        }
    }

    /// <summary>
    /// The staff screen's whole read: hired employees, the roles with their limits and hire options,
    /// the totals and the roster sequence the next command must carry. All numbers come from the
    /// backend (or the demo); nothing is computed in the client.
    /// </summary>
    public sealed class FacilityStaffRoster
    {
        static readonly FacilityStaffEmployee[] NoEmployees = new FacilityStaffEmployee[0];
        static readonly FacilityStaffRole[] NoRoles = new FacilityStaffRole[0];

        public FacilityStaffRoster(
            FacilityStaffEmployee[] employees,
            FacilityStaffRole[] roles,
            int totalHired,
            int maxStaffTotal,
            string salaryPerHour,
            int staffSeq,
            string currency,
            int scale)
        {
            Employees = employees ?? NoEmployees;
            Roles = roles ?? NoRoles;
            TotalHired = totalHired < 0 ? 0 : totalHired;
            MaxStaffTotal = maxStaffTotal < 0 ? 0 : maxStaffTotal;
            SalaryPerHour = salaryPerHour ?? string.Empty;
            StaffSeq = staffSeq;
            Currency = currency ?? string.Empty;
            Scale = scale;
        }

        public FacilityStaffEmployee[] Employees { get; }
        public FacilityStaffRole[] Roles { get; }
        public int TotalHired { get; }
        public int MaxStaffTotal { get; }

        /// <summary>Total salaries per hour, minor units as a decimal string (getMyStaff totals.salaryPerHour).</summary>
        public string SalaryPerHour { get; }
        public int StaffSeq { get; }
        public string Currency { get; }
        public int Scale { get; }
    }

    /// <summary>A hire or dismiss outcome: success, or the backend's error code and messageKey.</summary>
    public readonly struct FacilityStaffResult
    {
        public readonly bool Ok;
        public readonly string ErrorCode;
        public readonly string MessageKey;

        FacilityStaffResult(bool ok, string errorCode, string messageKey)
        {
            Ok = ok;
            ErrorCode = errorCode ?? string.Empty;
            MessageKey = messageKey ?? string.Empty;
        }

        public static FacilityStaffResult Success()
        {
            return new FacilityStaffResult(true, string.Empty, string.Empty);
        }

        /// <summary>A failure the client has its own words for (a lost answer is no backend code).</summary>
        public static FacilityStaffResult Failure(string errorCode, string messageKey)
        {
            return new FacilityStaffResult(false, errorCode, messageKey);
        }

        /// <summary>A failure; the messageKey is errors.&lt;lowercase code&gt; (the backend's convention).</summary>
        public static FacilityStaffResult Failure(string errorCode)
        {
            var code = errorCode ?? string.Empty;
            return new FacilityStaffResult(false, code, code.Length > 0 ? "errors." + code.ToLowerInvariant() : string.Empty);
        }
    }

    /// <summary>
    /// What the staff screen reads and the two intents it sends. CLIENT SENDS INTENT: "hire this role
    /// at this level" or "dismiss this employee"; price, salary, limits and the verdict are the
    /// backend's. Hire is a financial command and dismissal freezes offline accrual: neither is ever
    /// retried automatically. A session adapter (getMyStaff / getStaffHiringOptions / hireStaff /
    /// fireStaff) plugs in here; without a session <see cref="FacilityDemoStaffSource"/> stands in.
    /// </summary>
    public interface IFacilityStaffSource
    {
        /// <summary>True for local demo data.</summary>
        bool IsDemo { get; }

        /// <summary>
        /// True when hire and dismiss intents can be sent (a session exists). While false the screen
        /// shows the actions disabled with a note. Live commands may still answer LIVE_HOLD.
        /// </summary>
        bool CommandsAvailable { get; }

        /// <summary>The first read is on its way: nothing to show yet, and nothing wrong.</summary>
        bool Loading => false;

        /// <summary>Reads the staff again (one read in flight at most).</summary>
        void Refresh()
        {
        }

        /// <summary>The roster as last read; false while there is none yet.</summary>
        bool TryGetRoster(out FacilityStaffRoster roster);

        void Hire(string role, int level, Action<FacilityStaffResult> done);

        void Fire(string staffId, Action<FacilityStaffResult> done);
    }
}
