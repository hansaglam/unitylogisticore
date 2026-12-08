using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The truck paths of the v3 yard, built once from the plot layout (<see cref="FacilityV3Layout"/>): trucks enter
    /// from the west along the truck lane, back into a dock bay or a waiting slot, pull forward out of a waiting slot
    /// and drive west along the lane to back into a bay or the next slot, and leave east along the lane.
    /// Docked and waiting trucks stand with the cab south (<see cref="FacilityTruckRoute.DockedHeading"/>) and the
    /// trailer's rear at the ramp edge. Ramp and slot arguments are 0-based (ramp 0 is dock slot 1).
    /// Presentation only; sampling a route does not allocate.
    /// </summary>
    public sealed class FacilityYardRoutes
    {
        public const float DefaultTurnRadius = 4f;
        public const float DefaultOffPlotDistance = 10f;

        /// <summary>Half the trailer length: the truck root sits this far in front of the trailer's rear.</summary>
        public const float TruckHalfLength = 6f;

        /// <summary>Gap between the trailer's rear and the ramp edge while docked.</summary>
        public const float DockGap = 0.1f;

        readonly FacilityTruckRoute[] _gateToBay = new FacilityTruckRoute[FacilityV3Layout.MaxRamps];
        readonly FacilityTruckRoute[] _gateToWait = new FacilityTruckRoute[FacilityV3Layout.MaxRamps];
        readonly FacilityTruckRoute[] _waitToBay = new FacilityTruckRoute[FacilityV3Layout.MaxRamps];
        readonly FacilityTruckRoute[] _moveUp = new FacilityTruckRoute[FacilityV3Layout.MaxRamps - 1];
        readonly FacilityTruckRoute[] _departure = new FacilityTruckRoute[FacilityV3Layout.MaxRamps];
        readonly Vector3[] _docked = new Vector3[FacilityV3Layout.MaxRamps];
        readonly Vector3[] _waiting = new Vector3[FacilityV3Layout.MaxRamps];
        readonly Vector3[] _forkliftDrop = new Vector3[FacilityV3Layout.MaxRamps];
        readonly Vector3[] _forkliftPickup = new Vector3[FacilityV3Layout.MaxRamps];

        public FacilityYardRoutes(FacilityPlotLayout layout, float turnRadius = DefaultTurnRadius, float offPlotDistance = DefaultOffPlotDistance)
        {
            if (!(turnRadius >= FacilityTruckRoute.MinSegmentLength) || float.IsInfinity(turnRadius))
                throw new ArgumentOutOfRangeException(nameof(turnRadius));
            if (!(offPlotDistance >= FacilityTruckRoute.MinSegmentLength) || float.IsInfinity(offPlotDistance))
                throw new ArgumentOutOfRangeException(nameof(offPlotDistance));

            Layout = layout;
            TurnRadius = turnRadius;
            var lane = FacilityV3Layout.TruckLane;
            LaneZ = layout.RowZ(lane.Y + lane.H * 0.5f);
            EntryX = layout.ColumnX(0f) - offPlotDistance;
            ExitX = layout.ColumnX(FacilityV3Layout.GridWidth) + offPlotDistance;
            var y = layout.Origin.y;

            for (var i = 0; i < FacilityV3Layout.MaxRamps; i++)
            {
                var bay = FacilityV3Layout.Bay(i + 1);
                var bayX = layout.ColumnX(bay.X + bay.W * 0.5f);
                var rampEdge = layout.RowZ(bay.Y);
                _docked[i] = new Vector3(bayX, y, rampEdge - DockGap - TruckHalfLength);
                _forkliftDrop[i] = new Vector3(bayX, y + FacilityStructureModels.DockHeight, rampEdge + 0.5f);
                _forkliftPickup[i] = _forkliftDrop[i] + new Vector3(0f, 0f, 6f);

                var wait = FacilityV3Layout.Waiting(i + 1);
                var waitX = layout.ColumnX(wait.X + wait.W * 0.5f);
                _waiting[i] = new Vector3(waitX, y, layout.RowZ(wait.Y) - DockGap - TruckHalfLength);
            }

            var entry = new Vector3(EntryX, y, LaneZ);
            for (var i = 0; i < FacilityV3Layout.MaxRamps; i++)
            {
                _gateToBay[i] = BackIn(new FacilityTruckRoute.Builder(entry), _docked[i]).Build();
                _gateToWait[i] = BackIn(new FacilityTruckRoute.Builder(entry), _waiting[i]).Build();
                _waitToBay[i] = PullOutWest(_waiting[0], _docked[i]);
                _departure[i] = Departure(_docked[i]);
                if (i < _moveUp.Length)
                    _moveUp[i] = PullOutWest(_waiting[i + 1], _waiting[i]);
            }
        }

        public FacilityPlotLayout Layout { get; }

        public float TurnRadius { get; }

        /// <summary>World Z of the truck lane's centre line.</summary>
        public float LaneZ { get; }

        /// <summary>World X where trucks appear, west of the plot.</summary>
        public float EntryX { get; }

        /// <summary>World X where trucks disappear, east of the plot.</summary>
        public float ExitX { get; }

        public Vector3 Docked(int ramp) => _docked[ClampRamp(ramp)];

        public Vector3 Waiting(int slot) => _waiting[ClampRamp(slot)];

        public Vector3 ForkliftPickup(int ramp) => _forkliftPickup[ClampRamp(ramp)];

        public Vector3 ForkliftDrop(int ramp) => _forkliftDrop[ClampRamp(ramp)];

        public FacilityTruckRoute GateToBay(int ramp) => _gateToBay[ClampRamp(ramp)];

        public FacilityTruckRoute GateToWaiting(int slot) => _gateToWait[ClampRamp(slot)];

        /// <summary>From the first waiting slot to a ramp.</summary>
        public FacilityTruckRoute WaitingToBay(int ramp) => _waitToBay[ClampRamp(ramp)];

        /// <summary>From waiting slot <paramref name="slot"/> + 1 up to <paramref name="slot"/>.</summary>
        public FacilityTruckRoute MoveUp(int slot) => _moveUp[Mathf.Clamp(slot, 0, _moveUp.Length - 1)];

        public FacilityTruckRoute Departure(int ramp) => _departure[ClampRamp(ramp)];

        /// <summary>
        /// Drive east along the lane past the target, then back round a quarter turn and straight in, so the truck
        /// ends at <paramref name="parked"/> with the cab south.
        /// </summary>
        FacilityTruckRoute.Builder BackIn(FacilityTruckRoute.Builder builder, Vector3 parked)
        {
            var r = TurnRadius;
            return builder
                .LineTo(new Vector3(parked.x + r, parked.y, LaneZ))
                .ArcAround(new Vector3(parked.x + r, parked.y, LaneZ + r), -90f, reverse: true)
                .LineTo(parked, reverse: true);
        }

        /// <summary>Pull forward out of a slot, turn west onto the lane, drive past the target and back into it.</summary>
        FacilityTruckRoute PullOutWest(Vector3 from, Vector3 to)
        {
            var r = TurnRadius;
            return new FacilityTruckRoute.Builder(from)
                .LineTo(new Vector3(from.x, from.y, LaneZ + r))
                .ArcAround(new Vector3(from.x - r, from.y, LaneZ + r), -90f)
                .LineTo(new Vector3(to.x - r, to.y, LaneZ))
                .ArcAround(new Vector3(to.x - r, to.y, LaneZ + r), 90f, reverse: true)
                .LineTo(to, reverse: true)
                .Build();
        }

        /// <summary>Pull forward out of the bay, turn east onto the lane and drive off the plot.</summary>
        FacilityTruckRoute Departure(Vector3 docked)
        {
            var r = TurnRadius;
            return new FacilityTruckRoute.Builder(docked)
                .LineTo(new Vector3(docked.x, docked.y, LaneZ + r))
                .ArcAround(new Vector3(docked.x + r, docked.y, LaneZ + r), 90f)
                .LineTo(new Vector3(ExitX, docked.y, LaneZ))
                .Build();
        }

        static int ClampRamp(int index)
        {
            return Mathf.Clamp(index, 0, FacilityV3Layout.MaxRamps - 1);
        }
    }
}
