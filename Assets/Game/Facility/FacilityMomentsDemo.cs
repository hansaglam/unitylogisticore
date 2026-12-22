using System;
using System.Collections.Generic;
using LogistiCore.Backend;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The three moments without a session (contract §9): a tipped pallet, a truck at the gate and a worker who wants a
    /// break, with the contract's own rewards. It answers a solve itself and never calls the backend; the top bar's
    /// balance stays the demo's.
    /// </summary>
    public sealed class FacilityMomentsDemo : IFacilityMomentsSource
    {
        public const string Pallet = "fm-1";
        public const string Truck = "fm-2";
        public const string Break = "fm-3";

        readonly List<ClientFacilityMoment> _moments = new List<ClientFacilityMoment>(ClientFacilityMoments.MaxMoments);

        public FacilityMomentsDemo(DateTime now)
        {
            var ends = now.AddMinutes(30);
            _moments.Add(new ClientFacilityMoment(Pallet, ClientFacilityMomentType.PalletTipped, 0, ends));
            _moments.Add(new ClientFacilityMoment(Truck, ClientFacilityMomentType.TruckAtGate, 0, ends));
            _moments.Add(new ClientFacilityMoment(Break, ClientFacilityMomentType.StaffBreak, 0, ends));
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
                var pallet = _moments[i].Type == ClientFacilityMomentType.PalletTipped;
                _moments.RemoveAt(i);
                Version++;
                done?.Invoke(new FacilityMomentResult(
                    FacilityMomentOutcome.Resolved,
                    new ClientClaimReward(pallet ? "15000" : "10000", "LGC", 2, pallet ? 5 : 3, 0, 0)));
                return true;
            }

            return false;
        }
    }
}
