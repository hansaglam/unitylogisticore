using System;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The facility's model slots (docs/design/model-slotlari.md): one prefab per slot for the trucks, the forklift, the
    /// workers, the pallets, the buildings and the conveyor, and (13 December) the scenery: other companies' vans and
    /// curtain-sided trailers, three trees and the gate booth. The scene setup writes the asset
    /// (<c>Assets/Game/Facility/Models/FacilityModelKit.asset</c>) with the generated primitive prefabs as defaults; to
    /// swap a model, drop another prefab or model file into its slot here (or into <c>Models/&lt;Slot&gt;.prefab|fbx|obj</c>).
    /// A model is fitted into its slot's fixed box (<see cref="Box"/>), so footprints, collision boxes and the traffic
    /// rules never depend on the model. A slot left empty, or no kit at all, builds the primitives from code.
    /// </summary>
    [CreateAssetMenu(fileName = "FacilityModelKit", menuName = "LogistiCore/Facility Model Kit")]
    public sealed class FacilityModelKit : ScriptableObject
    {
        // ----- Slots (the names are also the prefab file names) -----

        /// <summary>The truck's cab with its chassis and front wheels, front towards local −Z.</summary>
        public const string TruckCab = "TruckCab";

        /// <summary>A box trailer with its wheels, rear towards local +Z.</summary>
        public const string Trailer = "Trailer";

        /// <summary>A forklift body without forks (the forks and the carried pallet stay animated parts).</summary>
        public const string Forklift = "Forklift";

        /// <summary>A standing worker, about 1.8 m, facing local +Z.</summary>
        public const string Worker = "Worker";

        /// <summary>One loaded pallet (pallet and load).</summary>
        public const string Pallet = "Pallet";

        /// <summary>The base warehouse: walls, roof and plinth on the building cells.</summary>
        public const string WarehouseBase = "WarehouseBase";

        /// <summary>The building wing an extra ramp adds.</summary>
        public const string Wing = "Wing";

        /// <summary>The roll-up door leaf of a ramp, in a unit box; it is stretched to the door and rolls up by shrinking.</summary>
        public const string RampDoor = "RampDoor";

        /// <summary>The cold room with its refrigeration unit.</summary>
        public const string ColdRoom = "ColdRoom";

        /// <summary>The belt conveyor beside every ramp door; renderers named "Belt…" scroll, "Roller…" spin.</summary>
        public const string Conveyor = "Conveyor";

        /// <summary>A curtain-sided trailer of another company (parked scenery), rear towards local +Z; the trailer's box.</summary>
        public const string CurtainTrailer = "CurtainTrailer";

        /// <summary>A delivery van of another company (parked scenery), front towards local −Z.</summary>
        public const string Van = "Van";

        /// <summary>A broadleaf tree with a round crown, before the tree's own scale.</summary>
        public const string TreeRound = "TreeRound";

        /// <summary>A conifer, before the tree's own scale.</summary>
        public const string TreeConifer = "TreeConifer";

        /// <summary>A tall, narrow poplar, before the tree's own scale.</summary>
        public const string TreePoplar = "TreePoplar";

        /// <summary>The security booth inside the gate: window to the lanes (local +Z), door to the east (local +X).</summary>
        public const string Booth = "Booth";

        public static readonly string[] Slots =
        {
            TruckCab, Trailer, Forklift, Worker, Pallet, WarehouseBase, Wing, RampDoor, ColdRoom, Conveyor,
            CurtainTrailer, Van, TreeRound, TreeConifer, TreePoplar, Booth
        };

        /// <summary>Name prefix of a placed model's root, so tests and the scene can tell it from loose primitives.</summary>
        public const string ModelPrefix = "Model_";

        [SerializeField] GameObject truckCab;
        [SerializeField] GameObject trailer;
        [SerializeField] GameObject forklift;
        [SerializeField] GameObject worker;
        [SerializeField] GameObject pallet;
        [SerializeField] GameObject warehouseBase;
        [SerializeField] GameObject wing;
        [SerializeField] GameObject rampDoor;
        [SerializeField] GameObject coldRoom;
        [SerializeField] GameObject conveyor;
        [SerializeField] GameObject curtainTrailer;
        [SerializeField] GameObject van;
        [SerializeField] GameObject treeRound;
        [SerializeField] GameObject treeConifer;
        [SerializeField] GameObject treePoplar;
        [SerializeField] GameObject booth;

        /// <summary>True for a known slot name.</summary>
        public static bool IsSlot(string slot)
        {
            return Array.IndexOf(Slots, slot) >= 0;
        }

        /// <summary>The slot's prefab, or null when it is empty (the caller then builds primitives).</summary>
        public GameObject Get(string slot)
        {
            switch (slot)
            {
                case TruckCab: return truckCab;
                case Trailer: return trailer;
                case Forklift: return forklift;
                case Worker: return worker;
                case Pallet: return pallet;
                case WarehouseBase: return warehouseBase;
                case Wing: return wing;
                case RampDoor: return rampDoor;
                case ColdRoom: return coldRoom;
                case Conveyor: return conveyor;
                case CurtainTrailer: return curtainTrailer;
                case Van: return van;
                case TreeRound: return treeRound;
                case TreeConifer: return treeConifer;
                case TreePoplar: return treePoplar;
                case Booth: return booth;
                default: return null;
            }
        }

        /// <summary>Puts <paramref name="prefab"/> in a slot (the scene setup and tests; designers use the Inspector).</summary>
        internal void Set(string slot, GameObject prefab)
        {
            switch (slot)
            {
                case TruckCab: truckCab = prefab; break;
                case Trailer: trailer = prefab; break;
                case Forklift: forklift = prefab; break;
                case Worker: worker = prefab; break;
                case Pallet: pallet = prefab; break;
                case WarehouseBase: warehouseBase = prefab; break;
                case Wing: wing = prefab; break;
                case RampDoor: rampDoor = prefab; break;
                case ColdRoom: coldRoom = prefab; break;
                case Conveyor: conveyor = prefab; break;
                case CurtainTrailer: curtainTrailer = prefab; break;
                case Van: van = prefab; break;
                case TreeRound: treeRound = prefab; break;
                case TreeConifer: treeConifer = prefab; break;
                case TreePoplar: treePoplar = prefab; break;
                case Booth: booth = prefab; break;
                default: throw new ArgumentException("Unknown model slot " + slot, nameof(slot));
            }
        }

        /// <summary><paramref name="kit"/>'s prefab for a slot, or null with no kit or an empty slot.</summary>
        public static GameObject Resolve(FacilityModelKit kit, string slot)
        {
            return kit != null ? kit.Get(slot) : null;
        }

        /// <summary>
        /// How a model without a <see cref="FacilityModelPrefab"/> marker fills its box: the buildings, the booth, the door
        /// and the conveyor are stretched to fill it (a building fills its footprint); vehicles, workers, pallets and trees
        /// keep their proportions.
        /// </summary>
        public static FacilityModelFit DefaultFit(string slot)
        {
            switch (slot)
            {
                case WarehouseBase:
                case Wing:
                case RampDoor:
                case ColdRoom:
                case Conveyor:
                case Booth:
                    return FacilityModelFit.Stretch;
                default:
                    return FacilityModelFit.Uniform;
            }
        }

        // ----- Slot boxes: fixed, data-driven, in the anchor's local space (metres) -----

        /// <summary>The box a cab model fills, cab-local: from the cab's front (−1.2) back over the chassis.</summary>
        public static readonly Vector3 CabCenter = new Vector3(0f, 1.85f, 0.6f);
        public static readonly Vector3 CabSize = new Vector3(2.5f, 3.7f, 3.6f);

        /// <summary>The cab anchor's place on the truck root: its front at the truck's front overhang.</summary>
        public static readonly Vector3 CabOffset = new Vector3(0f, 0f, -7.6f);

        /// <summary>The box a trailer model fills, trailer-local: 12 m long, 2.5 m wide, 4 m high.</summary>
        public static readonly Vector3 TrailerCenter = new Vector3(0f, 2f, 0f);
        public static readonly Vector3 TrailerSize = new Vector3(2.5f, 4f, 12f);

        /// <summary>The box a forklift model fills (the forks stay animated parts in front of it).</summary>
        public static readonly Vector3 ForkliftCenter = new Vector3(0f, 1.1f, 0.5f);
        public static readonly Vector3 ForkliftSize = new Vector3(1.2f, 2.2f, 1.6f);

        /// <summary>The box a worker model fills, body-local.</summary>
        public static readonly Vector3 WorkerCenter = new Vector3(0f, 0.9f, 0f);
        public static readonly Vector3 WorkerSize = new Vector3(0.6f, 1.8f, 0.4f);

        /// <summary>The box one stacked pallet fills, layer-local: the decor pallet's square, about 1 m high.</summary>
        public static Vector3 PalletCenter => new Vector3(0f, PalletHeight * 0.5f, 0f);
        public static Vector3 PalletSize => new Vector3(FacilityYardDecor.PalletHalfSize * 2f, PalletHeight, FacilityYardDecor.PalletHalfSize * 2f);
        public const float PalletHeight = 0.98f;

        /// <summary>The box of the pallet on the forks, forks-local (just ahead of the backrest).</summary>
        public static readonly Vector3 CarriedPalletCenter = new Vector3(0f, 0.465f, -0.6f);
        public static readonly Vector3 CarriedPalletSize = new Vector3(1.1f, 0.88f, 1.1f);

        /// <summary>The door leaf's box: a unit cube the ramp stretches to the opening.</summary>
        public static readonly Vector3 RampDoorCenter = Vector3.zero;
        public static readonly Vector3 RampDoorSize = Vector3.one;

        /// <summary>The conveyor's box, conveyor-local: 0.7 m wide, 0.8 m high, 2.6 m long along local Z.</summary>
        public static readonly Vector3 ConveyorCenter = new Vector3(0f, 0.4f, 0f);
        public static readonly Vector3 ConveyorSize = new Vector3(0.7f, 0.8f, 2.6f);

        /// <summary>The box a van model fills, van-local (its root is the van's centre on the ground): 5.6 m long, 2.1 m wide.</summary>
        public static readonly Vector3 VanCenter = new Vector3(0f, 1.3f, 0f);
        public static readonly Vector3 VanSize = new Vector3(2.1f, 2.6f, 5.6f);

        /// <summary>The boxes of the three trees at scale 1, standing on the ground (the decor scales each tree).</summary>
        public static readonly Vector3 TreeRoundCenter = new Vector3(0f, 2.2f, 0f);
        public static readonly Vector3 TreeRoundSize = new Vector3(3f, 4.4f, 3f);
        public static readonly Vector3 TreeConiferCenter = new Vector3(0f, 2.45f, 0f);
        public static readonly Vector3 TreeConiferSize = new Vector3(2.6f, 4.9f, 2.6f);
        public static readonly Vector3 TreePoplarCenter = new Vector3(0f, 3.1f, 0f);
        public static readonly Vector3 TreePoplarSize = new Vector3(1.8f, 6.2f, 1.8f);

        /// <summary>
        /// The booth's box, booth-local (centred on its footprint, FacilityYardScenery's booth box): the footprint with the
        /// roof's 0.3 m overhang on every side, 2.9 m high.
        /// </summary>
        public static Vector3 BoothCenter => new Vector3(0f, BoothHeight * 0.5f, 0f);
        public static Vector3 BoothSize => new Vector3(FacilityYardScenery.BoothWidth + 2f * BoothRoofOverhang, BoothHeight, FacilityYardScenery.BoothDepth + 2f * BoothRoofOverhang);
        public const float BoothHeight = 2.9f;
        public const float BoothRoofOverhang = 0.3f;

        /// <summary>Height of the cold room's box: the body, the roof and the refrigeration unit on it.</summary>
        public const float ColdRoomTop = FacilityStructureModels.ColdRoomHeight + 1.45f;

        /// <summary>
        /// The box a building slot fills over a footprint <paramref name="footprintX"/> × <paramref name="footprintZ"/>
        /// metres, centred on the footprint and standing on the ground: the base warehouse with its roof overhang, a wing,
        /// or the cold room.
        /// </summary>
        public static void BuildingBox(string slot, float footprintX, float footprintZ, out Vector3 center, out Vector3 size)
        {
            switch (slot)
            {
                case WarehouseBase:
                    size = new Vector3(footprintX + 0.6f, FacilityStructureModels.WarehouseHeight + 0.4f, footprintZ + 0.6f);
                    break;
                case Wing:
                    size = new Vector3(footprintX + 0.2f, FacilityStructureModels.WingHeight + 0.3f, footprintZ + 0.3f);
                    break;
                case ColdRoom:
                    size = new Vector3(footprintX, ColdRoomTop, footprintZ);
                    break;
                default:
                    throw new ArgumentException(slot + " is not a building slot.", nameof(slot));
            }

            center = new Vector3(0f, size.y * 0.5f, 0f);
        }

        /// <summary>
        /// The fixed box of a slot whose box does not depend on a footprint (vehicles, worker, pallet, door, conveyor,
        /// trees, booth).
        /// False for the building slots (<see cref="BuildingBox"/>).
        /// </summary>
        public static bool TryGetBox(string slot, out Vector3 center, out Vector3 size)
        {
            switch (slot)
            {
                case TruckCab: center = CabCenter; size = CabSize; return true;
                case Trailer: center = TrailerCenter; size = TrailerSize; return true;
                case Forklift: center = ForkliftCenter; size = ForkliftSize; return true;
                case Worker: center = WorkerCenter; size = WorkerSize; return true;
                case Pallet: center = PalletCenter; size = PalletSize; return true;
                case RampDoor: center = RampDoorCenter; size = RampDoorSize; return true;
                case Conveyor: center = ConveyorCenter; size = ConveyorSize; return true;
                case CurtainTrailer: center = TrailerCenter; size = TrailerSize; return true;
                case Van: center = VanCenter; size = VanSize; return true;
                case TreeRound: center = TreeRoundCenter; size = TreeRoundSize; return true;
                case TreeConifer: center = TreeConiferCenter; size = TreeConiferSize; return true;
                case TreePoplar: center = TreePoplarCenter; size = TreePoplarSize; return true;
                case Booth: center = BoothCenter; size = BoothSize; return true;
                default: center = Vector3.zero; size = Vector3.zero; return false;
            }
        }
    }

    /// <summary>How a model fills its slot box.</summary>
    public enum FacilityModelFit
    {
        /// <summary>Scaled uniformly to fit inside the box, centred on it and standing on its floor.</summary>
        Uniform = 0,

        /// <summary>Scaled per axis so its authored box becomes the slot box.</summary>
        Stretch = 1,

        /// <summary>Placed as authored in the anchor's space: the generated defaults of the vehicles and the worker.</summary>
        AsAuthored = 2
    }
}
