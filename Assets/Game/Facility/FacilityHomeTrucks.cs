using System;
using System.Globalization;
using LogistiCore.Backend;
using LogistiCore.Map;

namespace LogistiCore.Facility
{
    /// <summary>
    /// How many of the player's trucks stand at the Facility (owner, 2 January 2027): every truck that waits for work, as the
    /// fleet, delivery and contract reads say, and for a moment the one that has just set off from the headquarters. Counted
    /// from the reads, never made up; with no read nothing is known and the yard shows none. Does not allocate.
    /// </summary>
    public readonly struct FacilityHomeTrucks
    {
        /// <summary>A truck that left the headquarters this recently is still seen pulling out when the Facility opens, seconds.</summary>
        public const double JustLeftSeconds = 45d;

        public FacilityHomeTrucks(int waiting, int justLeft)
        {
            Known = true;
            Waiting = waiting < 0 ? 0 : waiting;
            JustLeft = justLeft < 0 ? 0 : justLeft;
        }

        /// <summary>False until the fleet was read.</summary>
        public bool Known { get; }

        /// <summary>Trucks without work.</summary>
        public int Waiting { get; }

        /// <summary>Trucks that set off from the headquarters in the last <see cref="JustLeftSeconds"/>.</summary>
        public int JustLeft { get; }

        public static FacilityHomeTrucks Read()
        {
            return From(MapDispatch.Fleet, MapDispatch.Road, MapDispatch.Jobs, MapCityStore.Current.HeadquartersCityId, ClientServerClock.UtcNow);
        }

        public static FacilityHomeTrucks From(MapFleetSnapshot fleet, MapRoadDeliverySnapshot road, MapJobsSnapshot jobs, string headquarters, DateTime utcNow)
        {
            if (fleet.Status != MapFleetStatus.Ready || fleet.Synthetic || fleet.Assets == null || string.IsNullOrEmpty(headquarters))
                return default;
            var waiting = 0;
            for (var i = 0; i < fleet.Assets.Length; i++)
            {
                if (fleet.Assets[i].IsVehicle && MapFleetDuties.Of(fleet, fleet.Assets[i], road) == MapFleetDuty.Idle)
                    waiting++;
            }

            // A contract that is accepted but has not left yet has its own truck at the ramp (FacilityContractShipmentSource).
            for (var i = 0; jobs.Items != null && i < jobs.Items.Length; i++)
            {
                if (FacilityContractShipmentSource.Qualifies(jobs.Items[i], out _))
                    waiting--;
            }

            var left = 0;
            for (var i = 0; road.Items != null && i < road.Items.Length; i++)
            {
                var item = road.Items[i];
                if (item.Lifecycle != MapRoadLifecycle.Active || !MapCities.Same(item.OriginCityId, headquarters)
                    || !DateTime.TryParse(item.StartedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var started))
                    continue;
                var seconds = (utcNow - started).TotalSeconds;
                if (seconds >= 0d && seconds <= JustLeftSeconds)
                    left++;
            }

            return new FacilityHomeTrucks(waiting, left);
        }
    }
}
