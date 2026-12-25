using System;
using System.Collections.Generic;
using LogistiCore.Backend;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The moments without a session (contract §9), with the contract's own rewards: three at a time, the next one coming as
    /// one is solved. It answers a solve itself and never calls the backend; the top bar's balance stays the demo's.
    /// </summary>
    public sealed class FacilityMomentsDemo : IFacilityMomentsSource
    {
        public const string Pallet = "fm-1";
        public const string Truck = "fm-2";
        public const string Break = "fm-3";
        public const string Door = "fm-4";
        public const string Forklift = "fm-5";

        readonly List<ClientFacilityMoment> _later = new List<ClientFacilityMoment>(2);
        readonly List<ClientFacilityMoment> _moments = new List<ClientFacilityMoment>(ClientFacilityMoments.MaxMoments);

        public FacilityMomentsDemo(DateTime now)
        {
            var ends = now.AddMinutes(30);
            _moments.Add(new ClientFacilityMoment(Pallet, ClientFacilityMomentType.PalletTipped, 0, ends));
            _moments.Add(new ClientFacilityMoment(Truck, ClientFacilityMomentType.TruckAtGate, 0, ends));
            _moments.Add(new ClientFacilityMoment(Break, ClientFacilityMomentType.StaffBreak, 0, ends));
        }

        FacilityMomentsDemo(DateTime ends, params (string id, ClientFacilityMomentType type)[] all)
        {
            for (var i = 0; i < all.Length; i++)
                (i < ClientFacilityMoments.MaxMoments ? _moments : _later).Add(new ClientFacilityMoment(all[i].id, all[i].type, 0, ends));
        }

        /// <summary>All five kinds, the faults first: what a player without a session finds in the yard.</summary>
        public static FacilityMomentsDemo AllKinds(DateTime now)
        {
            return new FacilityMomentsDemo(now.AddMinutes(30),
                (Door, ClientFacilityMomentType.DoorStuck),
                (Forklift, ClientFacilityMomentType.ForkliftFault),
                (Break, ClientFacilityMomentType.StaffBreak),
                (Pallet, ClientFacilityMomentType.PalletTipped),
                (Truck, ClientFacilityMomentType.TruckAtGate));
        }

        public bool IsDemo => true;
        public IReadOnlyList<ClientFacilityMoment> Moments => _moments;
        public int Version { get; private set; }
        public bool Busy => false;

        public void Refresh()
        {
        }

        public bool Resolve(string momentId, Action<FacilityMomentResult> done)
        {
            for (var i = 0; i < _moments.Count; i++)
            {
                if (_moments[i].MomentId != momentId)
                    continue;
                var small = _moments[i].Type == ClientFacilityMomentType.TruckAtGate || _moments[i].Type == ClientFacilityMomentType.StaffBreak;
                _moments.RemoveAt(i);
                if (_later.Count > 0)
                {
                    _moments.Add(_later[0]);
                    _later.RemoveAt(0);
                }

                Version++;
                done?.Invoke(new FacilityMomentResult(
                    FacilityMomentOutcome.Resolved,
                    new ClientClaimReward(small ? "10000" : "15000", "LGC", 2, small ? 3 : 5, 0, 0)));
                return true;
            }

            return false;
        }
    }
}
