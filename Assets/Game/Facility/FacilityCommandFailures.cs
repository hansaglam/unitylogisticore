using LogistiCore.Backend;
using StaffResultValue = LogistiCore.UI.FacilityStaffResult;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The one place that turns a failed facility command (build or staff) into the code its panel shows, so both
    /// panels name the same failure the same way:
    /// <list type="bullet">
    /// <item>The backend's code when there is one (FACILITY_*, STAFF_*, LIVE_HOLD from the invoker).</item>
    /// <item>A session-gate refusal (<see cref="ClientCallableFault.ConnectionHold"/> with no code: the connection is
    /// not approved, so nothing was sent) is the live-commands hold, <see cref="LiveHoldCode"/>, the same copy path as
    /// the invoker's LIVE_HOLD ("Live commands are off (test mode)").</item>
    /// <item>A lost or unreadable response is <see cref="ResponseLostCode"/> (it may have applied); anything else without
    /// a code is <see cref="UnavailableCode"/>.</item>
    /// </list>
    /// Presentation only; nothing here is retried.
    /// </summary>
    public static class FacilityCommandFailures
    {
        /// <summary>The live-commands hold; its errors.live_hold copy names the test mode.</summary>
        public const string LiveHoldCode = "LIVE_HOLD";

        /// <summary>The code reported when a command's response was lost or unreadable and it may have applied.</summary>
        public const string ResponseLostCode = "RESPONSE_LOST";

        /// <summary>The code reported when a command failed without a backend code (offline, not signed in, no transport).</summary>
        public const string UnavailableCode = "UNAVAILABLE";

        /// <summary>The code a panel shows for a failed command: see the type's summary for the order.</summary>
        public static string Code(ClientCallableFault fault, string detailsCode, bool uncertain)
        {
            if (!string.IsNullOrEmpty(detailsCode))
                return detailsCode;
            if (fault == ClientCallableFault.ConnectionHold)
                return LiveHoldCode;
            return uncertain ? ResponseLostCode : UnavailableCode;
        }

        /// <summary>
        /// A hire or dismiss outcome for the staff screen, for a session adapter of the staff commands (hireStaff /
        /// fireStaff). The outcome's code is the backend's; a session-gate refusal is the live-commands hold.
        /// </summary>
        public static StaffResultValue StaffResult(ClientCommandOutcome outcome)
        {
            if (outcome.Ok)
                return StaffResultValue.Success();
            return StaffResultValue.Failure(Code(outcome.Fault, outcome.DetailsCode, ClientFacilityCommandFaults.IsUncertain(outcome.Fault)));
        }
    }
}
