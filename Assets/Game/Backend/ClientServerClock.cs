using System;

namespace LogistiCore.Backend
{
    /// <summary>
    /// The backend's clock as the client last saw it: every successful read or command envelope carries
    /// <c>serverTime</c>, and the difference to the device's UTC clock is kept. Countdowns (offer expiry, arrival)
    /// count against <see cref="UtcNow"/>, so a device clock that is minutes off does not move them. Everything is UTC;
    /// no device time zone is involved. Before the first envelope the device UTC clock is used as is.
    /// </summary>
    public static class ClientServerClock
    {
        static double _offsetMs;
        static bool _known;

        /// <summary>The device UTC clock (tests replace it).</summary>
        internal static Func<DateTime> DeviceUtc = DefaultDeviceUtc;

        public static bool Known => _known;
        public static double OffsetMilliseconds => _known ? _offsetMs : 0d;

        /// <summary>The backend's current UTC time, estimated from the last envelope.</summary>
        public static DateTime UtcNow => DeviceUtc().AddMilliseconds(OffsetMilliseconds);

        /// <summary>Records an envelope's <c>serverTime</c>; an empty or unreadable value changes nothing.</summary>
        public static void Observe(string serverTime)
        {
            if (string.IsNullOrEmpty(serverTime) || !ClientIsoTime.TryParse(serverTime, out var server))
                return;
            _offsetMs = (server - DeviceUtc()).TotalMilliseconds;
            _known = true;
        }

        /// <summary>Time left until <paramref name="utc"/> by the backend's clock (negative once it passed).</summary>
        public static TimeSpan Until(DateTime utc)
        {
            return utc - UtcNow;
        }

        /// <summary>Forgets the offset (a new play session reads the backend again).</summary>
        public static void Reset()
        {
            _offsetMs = 0d;
            _known = false;
        }

        internal static void ResetForTests()
        {
            Reset();
            DeviceUtc = DefaultDeviceUtc;
        }

        static DateTime DefaultDeviceUtc()
        {
            return DateTime.UtcNow;
        }
    }
}
