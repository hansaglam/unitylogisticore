using System;
using System.Collections.Generic;
using LogistiCore.Facility;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>The shape of one part of a low-poly model (<see cref="FacilityModelPart"/>).</summary>
    public enum FacilityModelShape
    {
        /// <summary>A box filling the part's size.</summary>
        Box = 0,

        /// <summary>A box whose top edge on the −Z side is pushed back by <see cref="FacilityModelPart.Taper"/> metres (raked windshield, roof fairing).</summary>
        Wedge = 1,

        /// <summary>A triangular prism, its ridge along the part's local Z, filling the size (a gable roof).</summary>
        Gable = 2,

        /// <summary>A cylinder with its axis along the part's local X, <see cref="FacilityModelPart.Sides"/> sides (a wheel or roller).</summary>
        Cylinder = 3,

        /// <summary>An upright cylinder (axis along Y), <see cref="FacilityModelPart.Sides"/> sides: a faceted trunk or tree crown.</summary>
        Column = 4,

        /// <summary>An upright cone, apex up, <see cref="FacilityModelPart.Sides"/> sides: a conifer tier or the top of a crown.</summary>
        Cone = 5,

        /// <summary>
        /// Only the +X side of a box filling the part's size (the −X side at yaw 180): a wheel's lug, black on the black
        /// tyre, whose other sides stand out a centimetre and cannot be told apart.
        /// </summary>
        Plate = 6
    }

    /// <summary>
    /// One part of a low-poly model: a shape filling a box of <see cref="Size"/> (part-local axes) centred on
    /// <see cref="Center"/> (model space: the slot anchor's), turned <see cref="Yaw"/> degrees about Y, in one of the
    /// facility's shared palette materials (<see cref="Material"/>, the generated material's name without the
    /// "Facility" prefix).
    /// </summary>
    public readonly struct FacilityModelPart
    {
        public FacilityModelPart(FacilityModelShape shape, Vector3 center, Vector3 size, string material, float yaw = 0f, float taper = 0f, int sides = 10)
        {
            Shape = shape;
            Center = center;
            Size = size;
            Material = material;
            Yaw = yaw;
            Taper = taper;
            Sides = sides;
        }

        /// <summary>The fewest sides an upright column or cone is built with.</summary>
        public const int MinUprightSides = 5;

        public FacilityModelShape Shape { get; }
        public Vector3 Center { get; }
        public Vector3 Size { get; }
        public string Material { get; }
        public float Yaw { get; }
        public float Taper { get; }
        public int Sides { get; }

        /// <summary>The part's axis-aligned bounds in model space (exact for yaw 0, 90, 180 and 270, which is all the blueprints use).</summary>
        public Bounds Bounds
        {
            get
            {
                var quarter = Mathf.RoundToInt(Yaw / 90f);
                var across = (quarter & 1) != 0;
                return new Bounds(Center, across ? new Vector3(Size.z, Size.y, Size.x) : Size);
            }
        }
    }

    /// <summary>
    /// A named group of parts that becomes one mesh object in the model (one renderer), with its pivot at
    /// <see cref="Pivot"/> (model space). Moving parts are their own group, so the views can find them by name: wheels
    /// ("Wheel…", front ones "WheelFront…"), the forklift's "Mast" and "Beacon".
    /// </summary>
    public sealed class FacilityModelGroup
    {
        readonly List<FacilityModelPart> _parts = new List<FacilityModelPart>();

        public FacilityModelGroup(string name, Vector3 pivot)
        {
            Name = name;
            Pivot = pivot;
        }

        public string Name { get; }
        public Vector3 Pivot { get; }
        public IReadOnlyList<FacilityModelPart> Parts => _parts;

        internal FacilityModelGroup Add(FacilityModelPart part)
        {
            _parts.Add(part);
            return this;
        }

        internal FacilityModelGroup Box(Vector3 min, Vector3 max, string material)
        {
            return Add(new FacilityModelPart(FacilityModelShape.Box, (min + max) * 0.5f, max - min, material));
        }

        internal FacilityModelGroup Wedge(Vector3 min, Vector3 max, float taper, string material)
        {
            return Add(new FacilityModelPart(FacilityModelShape.Wedge, (min + max) * 0.5f, max - min, material, taper: taper));
        }

        /// <summary>An upright column on the ground plan centre (x, z), <paramref name="diameter"/> wide from <paramref name="bottom"/> to <paramref name="top"/>.</summary>
        internal FacilityModelGroup Column(float x, float z, float diameter, float bottom, float top, int sides, string material)
        {
            return Add(new FacilityModelPart(FacilityModelShape.Column, new Vector3(x, (bottom + top) * 0.5f, z), new Vector3(diameter, top - bottom, diameter), material, sides: sides));
        }

        /// <summary>An upright cone on the ground plan centre (x, z), base <paramref name="diameter"/> wide at <paramref name="bottom"/>, apex at <paramref name="top"/>.</summary>
        internal FacilityModelGroup Cone(float x, float z, float diameter, float bottom, float top, int sides, string material)
        {
            return Add(new FacilityModelPart(FacilityModelShape.Cone, new Vector3(x, (bottom + top) * 0.5f, z), new Vector3(diameter, top - bottom, diameter), material, sides: sides));
        }
    }

    /// <summary>A model slot's low-poly model as data: its groups, how it fills its slot box, and the box it was authored for.</summary>
    public sealed class FacilityModelBlueprint
    {
        readonly List<FacilityModelGroup> _groups = new List<FacilityModelGroup>();

        public FacilityModelBlueprint(string slot, FacilityModelFit fit, Vector3 boxCenter, Vector3 boxSize)
        {
            Slot = slot;
            Fit = fit;
            BoxCenter = boxCenter;
            BoxSize = boxSize;
        }

        public string Slot { get; }
        public FacilityModelFit Fit { get; }
        public Vector3 BoxCenter { get; }
        public Vector3 BoxSize { get; }
        public IReadOnlyList<FacilityModelGroup> Groups => _groups;

        internal FacilityModelGroup Group(string name, Vector3 pivot)
        {
            var group = new FacilityModelGroup(name, pivot);
            _groups.Add(group);
            return group;
        }

        internal FacilityModelGroup Group(string name)
        {
            return Group(name, Vector3.zero);
        }

        public FacilityModelGroup Find(string name)
        {
            for (var i = 0; i < _groups.Count; i++)
            {
                if (_groups[i].Name == name)
                    return _groups[i];
            }

            return null;
        }

        /// <summary>The bounds of every part, model space.</summary>
        public Bounds Bounds
        {
            get
            {
                var any = false;
                var bounds = default(Bounds);
                foreach (var group in _groups)
                {
                    foreach (var part in group.Parts)
                    {
                        if (!any)
                        {
                            bounds = part.Bounds;
                            any = true;
                        }
                        else
                        {
                            bounds.Encapsulate(part.Bounds);
                        }
                    }
                }

                return bounds;
            }
        }

        public int PartCount
        {
            get
            {
                var count = 0;
                foreach (var group in _groups)
                    count += group.Parts.Count;
                return count;
            }
        }
    }

    /// <summary>
    /// The facility's own low-poly models (12 December, owner's decision: ProBuilder, not Kenney), as data that
    /// <see cref="FacilityModelBuilder"/> turns into ProBuilder meshes: the base warehouse and the wing, the ramp's roll-up
    /// door leaf, the truck's cab and trailer, and the forklift; and (13 December) the loaded pallet, other companies'
    /// van and curtain-sided trailer, three trees and the gate booth. Each is authored in its slot anchor's space and box
    /// (docs/design/model-slotlari.md): vehicles as authored (wheels a little outside their box, like the primitive
    /// defaults), buildings and the door stretched from the box at the standard footprint. Flat colours from the shared
    /// palette materials, no bevels; the parts stay clear of the ramp door openings on the dock face. Pure data: tests
    /// check it without the editor.
    /// </summary>
    public static class FacilityModelBlueprints
    {
        /// <summary>The built slots: the first round (12 December), then pallets, decor vehicles, trees and the booth (13 December).</summary>
        public static readonly string[] Slots =
        {
            FacilityModelKit.WarehouseBase,
            FacilityModelKit.Wing,
            FacilityModelKit.RampDoor,
            FacilityModelKit.TruckCab,
            FacilityModelKit.Trailer,
            FacilityModelKit.Forklift,
            FacilityModelKit.Pallet,
            FacilityModelKit.CurtainTrailer,
            FacilityModelKit.Van,
            FacilityModelKit.TreeRound,
            FacilityModelKit.TreeConifer,
            FacilityModelKit.TreePoplar,
            FacilityModelKit.Booth
        };

        // Palette material names (FacilitySceneSetup writes Generated/Facility<name>.mat).
        public const string Cab = "TruckCab";
        public const string TrailerPaint = "TruckTrailer";
        public const string Glass = "TruckGlass";
        public const string Machine = "Machine";
        public const string Rubber = "Rubber";
        public const string Lamp = "DockLight";
        public const string TailLamp = "Barrier";
        public const string Safety = "SafetyYellow";
        public const string Dark = "DockDoor";
        public const string Wall = "WarehouseWall";
        public const string Roof = "WarehouseRoof";
        public const string Concrete = "Concrete";
        public const string RollDoor = "RollDoor";
        public const string Marking = "Marking";
        public const string Wood = "PalletWood";
        public const string Cargo = "Cargo";
        public const string Foliage = "Foliage";
        public const string Window = "WindowLit";
        public const string Vest = "WorkerVest";
        public const string Workwear = "WorkerWorkwear";
        public const string Skin = "WorkerSkin";
        public const string EaveLight = "EaveLight";

        public static readonly string[] Materials =
        {
            Cab, TrailerPaint, Glass, Machine, Rubber, Lamp, TailLamp, Safety, Dark, Wall, Roof, Concrete, RollDoor, Marking,
            Wood, Cargo, Foliage, Window, Vest, Workwear, Skin, EaveLight
        };

        /// <summary>The blueprint of a built slot, or null for a slot not built (yet).</summary>
        public static FacilityModelBlueprint For(string slot)
        {
            switch (slot)
            {
                case FacilityModelKit.TruckCab: return TruckCab();
                case FacilityModelKit.Trailer: return Trailer();
                case FacilityModelKit.Forklift: return Forklift();
                case FacilityModelKit.WarehouseBase: return Warehouse();
                case FacilityModelKit.Wing: return Wing();
                case FacilityModelKit.RampDoor: return RampDoor();
                case FacilityModelKit.Pallet: return Pallet();
                case FacilityModelKit.CurtainTrailer: return CurtainTrailer();
                case FacilityModelKit.Van: return Van();
                case FacilityModelKit.TreeRound: return TreeRound();
                case FacilityModelKit.TreeConifer: return TreeConifer();
                case FacilityModelKit.TreePoplar: return TreePoplar();
                case FacilityModelKit.Booth: return Booth();
                default: return null;
            }
        }

        public static bool IsBuilt(string slot)
        {
            return Array.IndexOf(Slots, slot) >= 0;
        }

        // ----- Truck -----

        /// <summary>Radius and width of a truck wheel (as the primitive default: 1 m tyre).</summary>
        public const float TruckWheelRadius = FacilityTruckView.WheelRadius;
        public const float TruckWheelWidth = 0.45f;

        /// <summary>
        /// The cab, cab-local (front −Z, face at −1.2 so the truck stays inside its footprint): a lower body, a raked
        /// greenhouse with windshield and side windows, a roof fairing, grille, bumper, headlights, mirrors, steps, the
        /// chassis rails running back under the trailer's nose, fifth wheel, fuel tank, exhaust stack and mudguards; four
        /// wheels (front ones steer).
        /// </summary>
        static FacilityModelBlueprint TruckCab()
        {
            var b = new FacilityModelBlueprint(FacilityModelKit.TruckCab, FacilityModelFit.AsAuthored, FacilityModelKit.CabCenter, FacilityModelKit.CabSize);
            var body = b.Group("Body");
            body.Box(new Vector3(-1.25f, 0.9f, -1.12f), new Vector3(1.25f, 2.2f, 1.1f), Cab);
            body.Wedge(new Vector3(-1.22f, 2.2f, -1.08f), new Vector3(1.22f, 3.3f, 1.1f), 0.42f, Cab);
            // The windshield with its frame and sun visor follows the greenhouse's rake, 2 cm proud of it (its back is hidden
            // inside the cab); the door windows' front edge leans with it.
            body.Wedge(new Vector3(-1.12f, 2.3f, -1.062f), new Vector3(1.12f, 3.28f, -0.55f), 0.374f, Glass);
            body.Wedge(new Vector3(-1.24f, 2.4f, -0.98f), new Vector3(-1.22f, 3.05f, -0.04f), 0.25f, Glass);
            body.Wedge(new Vector3(1.22f, 2.4f, -0.98f), new Vector3(1.24f, 3.05f, -0.04f), 0.25f, Glass);
            body.Wedge(new Vector3(-1.1f, 3.3f, -0.55f), new Vector3(1.1f, 3.7f, 1.05f), 0.75f, Cab);
            body.Box(new Vector3(-0.78f, 1.0f, -1.18f), new Vector3(0.78f, 1.95f, -1.1f), Machine);
            body.Box(new Vector3(-1.25f, 0.45f, -1.2f), new Vector3(1.25f, 0.9f, -1.04f), Rubber);
            body.Box(new Vector3(-1.15f, 0.95f, -1.19f), new Vector3(-0.82f, 1.15f, -1.12f), Lamp);
            body.Box(new Vector3(0.82f, 0.95f, -1.19f), new Vector3(1.15f, 1.15f, -1.12f), Lamp);
            body.Box(new Vector3(-1.3f, 2.25f, -1.0f), new Vector3(-1.25f, 2.75f, -0.86f), Rubber);
            body.Box(new Vector3(1.25f, 2.25f, -1.0f), new Vector3(1.3f, 2.75f, -0.86f), Rubber);
            body.Box(new Vector3(-1.24f, 0.42f, 0.14f), new Vector3(-0.9f, 0.9f, 1.1f), Machine);
            body.Box(new Vector3(0.9f, 0.42f, 0.14f), new Vector3(1.24f, 0.9f, 1.1f), Machine);
            body.Box(new Vector3(-0.78f, 0.55f, -0.9f), new Vector3(0.78f, 0.85f, 3.8f), Rubber);
            body.Box(new Vector3(-0.62f, 0.95f, 2.15f), new Vector3(0.62f, 1.05f, 3.05f), Machine);
            body.Box(new Vector3(-1.2f, 0.5f, 1.2f), new Vector3(-0.8f, 1.0f, 2.0f), Machine);
            body.Box(new Vector3(0.92f, 1.0f, 1.16f), new Vector3(1.08f, 3.45f, 1.32f), Machine);
            body.Box(new Vector3(-1.3f, 1.05f, 2.0f), new Vector3(-0.85f, 1.15f, 3.2f), Rubber);
            body.Box(new Vector3(0.85f, 1.05f, 2.0f), new Vector3(1.3f, 1.15f, 3.2f), Rubber);

            Wheel(b, "WheelFrontLeft", new Vector3(-1.05f, TruckWheelRadius, -0.4f), TruckWheelRadius, TruckWheelWidth);
            Wheel(b, "WheelFrontRight", new Vector3(1.05f, TruckWheelRadius, -0.4f), TruckWheelRadius, TruckWheelWidth);
            Wheel(b, "WheelDriveLeft", new Vector3(-1.05f, TruckWheelRadius, 2.6f), TruckWheelRadius, TruckWheelWidth);
            Wheel(b, "WheelDriveRight", new Vector3(1.05f, TruckWheelRadius, 2.6f), TruckWheelRadius, TruckWheelWidth);
            return b;
        }

        /// <summary>
        /// The box trailer, trailer-local (rear +Z at 6 m): the body (its sides carry the livery quads the scene adds just
        /// outside them), roof rails, rear door frame, seam and hinge bars, tail lamps, underride bar, chassis, side skirts,
        /// landing legs and mudflaps; two axles.
        /// </summary>
        static FacilityModelBlueprint Trailer()
        {
            var b = new FacilityModelBlueprint(FacilityModelKit.Trailer, FacilityModelFit.AsAuthored, FacilityModelKit.TrailerCenter, FacilityModelKit.TrailerSize);
            var body = b.Group("Body");
            body.Box(new Vector3(-1.25f, 1.25f, -6f), new Vector3(1.25f, 3.95f, 5.94f), TrailerPaint);
            // The rails end where the body's sides begin: overlapping in one plane, the two flickered along the edge.
            body.Box(new Vector3(-1.25f, 3.95f, -6f), new Vector3(-1.13f, 4f, 5.94f), Machine);
            body.Box(new Vector3(1.13f, 3.95f, -6f), new Vector3(1.25f, 4f, 5.94f), Machine);
            body.Box(new Vector3(-1.25f, 1.15f, -6f), new Vector3(1.25f, 1.25f, 5.94f), Machine);
            body.Box(new Vector3(-1.25f, 1.15f, 5.94f), new Vector3(-1.12f, 4f, 6f), Machine);
            body.Box(new Vector3(1.12f, 1.15f, 5.94f), new Vector3(1.25f, 4f, 6f), Machine);
            body.Box(new Vector3(-1.12f, 3.86f, 5.94f), new Vector3(1.12f, 4f, 6f), Machine);
            body.Box(new Vector3(-0.03f, 1.3f, 5.94f), new Vector3(0.03f, 3.85f, 5.99f), Machine);
            body.Box(new Vector3(-0.62f, 1.3f, 5.94f), new Vector3(-0.56f, 3.85f, 5.99f), Machine);
            body.Box(new Vector3(0.56f, 1.3f, 5.94f), new Vector3(0.62f, 3.85f, 5.99f), Machine);
            body.Box(new Vector3(-1.1f, 0.9f, 5.9f), new Vector3(-0.78f, 1.08f, 6f), TailLamp);
            body.Box(new Vector3(0.78f, 0.9f, 5.9f), new Vector3(1.1f, 1.08f, 6f), TailLamp);
            body.Box(new Vector3(-1.15f, 0.5f, 5.75f), new Vector3(1.15f, 0.68f, 5.92f), Rubber);
            body.Box(new Vector3(-0.55f, 0.95f, -5.8f), new Vector3(0.55f, 1.15f, 5.8f), Rubber);
            body.Box(new Vector3(-1.24f, 0.7f, -3.9f), new Vector3(-1.19f, 1.15f, 2.1f), Machine);
            body.Box(new Vector3(1.19f, 0.7f, -3.9f), new Vector3(1.24f, 1.15f, 2.1f), Machine);
            body.Box(new Vector3(-0.98f, 0.3f, -3.5f), new Vector3(-0.84f, 1.0f, -3.36f), Machine);
            body.Box(new Vector3(0.84f, 0.3f, -3.5f), new Vector3(0.98f, 1.0f, -3.36f), Machine);
            body.Box(new Vector3(-1.2f, 0.3f, 5.0f), new Vector3(-0.85f, 0.95f, 5.05f), Rubber);
            body.Box(new Vector3(0.85f, 0.3f, 5.0f), new Vector3(1.2f, 0.95f, 5.05f), Rubber);

            Wheel(b, "WheelRearLeft", new Vector3(-1.02f, TruckWheelRadius, 3f), TruckWheelRadius, 0.5f);
            Wheel(b, "WheelRearRight", new Vector3(1.02f, TruckWheelRadius, 3f), TruckWheelRadius, 0.5f);
            Wheel(b, "WheelLastLeft", new Vector3(-1.02f, TruckWheelRadius, 4.4f), TruckWheelRadius, 0.5f);
            Wheel(b, "WheelLastRight", new Vector3(1.02f, TruckWheelRadius, 4.4f), TruckWheelRadius, 0.5f);
            return b;
        }

        /// <summary>Sides of a tyre: round enough close up, and still fewer triangles than the ten-sided tyre with its own hub was.</summary>
        public const int WheelSides = 16;

        /// <summary>
        /// A wheel group: one faceted tyre with its axis along X. The rim is a picture on its face
        /// (<see cref="FacilityPaint"/>), so a truck takes other rims without another model.
        /// </summary>
        static void Wheel(FacilityModelBlueprint b, string name, Vector3 center, float radius, float width)
        {
            b.Group(name, center).Add(new FacilityModelPart(FacilityModelShape.Cylinder, center, new Vector3(width, radius * 2f, radius * 2f), Rubber, sides: WheelSides));
        }

        // ----- Forklift -----

        /// <summary>Where the forklift's mast stands (body-local): its foot, the point it tilts back about while carrying.</summary>
        public static readonly Vector3 MastPivot = new Vector3(0f, 0.2f, -0.45f);

        public const float ForkliftFrontWheelRadius = 0.3f;
        public const float ForkliftRearWheelRadius = 0.25f;

        /// <summary>
        /// The forklift body, body-local (forks towards −Z, the forks and the carried pallet stay animated scene parts):
        /// chassis, counterweight, engine hood, seat, steering wheel, overhead guard, headlights; the mast as its own group
        /// (it tilts back with the load), the beacon (it flashes while driving) and four wheels.
        /// </summary>
        static FacilityModelBlueprint Forklift()
        {
            var b = new FacilityModelBlueprint(FacilityModelKit.Forklift, FacilityModelFit.AsAuthored, FacilityModelKit.ForkliftCenter, FacilityModelKit.ForkliftSize);
            var body = b.Group("Body");
            body.Box(new Vector3(-0.55f, 0.25f, -0.28f), new Vector3(0.55f, 0.95f, 1.0f), Safety);
            body.Box(new Vector3(-0.6f, 0.25f, 1.0f), new Vector3(0.6f, 1.15f, 1.3f), Dark);
            body.Box(new Vector3(-0.45f, 0.95f, 0.55f), new Vector3(0.45f, 1.12f, 1.0f), Safety);
            body.Box(new Vector3(-0.28f, 1.12f, 0.42f), new Vector3(0.28f, 1.28f, 0.8f), Rubber);
            body.Box(new Vector3(-0.28f, 1.28f, 0.74f), new Vector3(0.28f, 1.75f, 0.84f), Rubber);
            body.Box(new Vector3(-0.05f, 0.95f, -0.05f), new Vector3(0.05f, 1.42f, 0.05f), Rubber);
            body.Box(new Vector3(-0.18f, 1.42f, -0.1f), new Vector3(0.18f, 1.47f, 0.18f), Rubber);
            body.Box(new Vector3(-0.56f, 0.95f, -0.24f), new Vector3(-0.49f, 2.0f, -0.17f), Dark);
            body.Box(new Vector3(0.49f, 0.95f, -0.24f), new Vector3(0.56f, 2.0f, -0.17f), Dark);
            body.Box(new Vector3(-0.56f, 1.15f, 0.92f), new Vector3(-0.49f, 2.0f, 0.99f), Dark);
            body.Box(new Vector3(0.49f, 1.15f, 0.92f), new Vector3(0.56f, 2.0f, 0.99f), Dark);
            body.Box(new Vector3(-0.58f, 2.0f, -0.26f), new Vector3(0.58f, 2.07f, 1.02f), Dark);
            body.Box(new Vector3(-0.5f, 1.78f, -0.27f), new Vector3(-0.36f, 1.9f, -0.24f), Lamp);
            body.Box(new Vector3(0.36f, 1.78f, -0.27f), new Vector3(0.5f, 1.9f, -0.24f), Lamp);
            body.Box(new Vector3(-0.5f, 0.25f, -0.3f), new Vector3(0.5f, 0.32f, -0.2f), Machine);

            // The driver, as on the forklift's picture: turquoise vest, dark blue clothes and a red cap. Arms to the wheel.
            body.Box(new Vector3(-0.22f, 1.26f, 0.44f), new Vector3(0.22f, 1.64f, 0.7f), Vest);
            body.Box(new Vector3(-0.12f, 1.64f, 0.46f), new Vector3(0.12f, 1.84f, 0.68f), Skin);
            body.Box(new Vector3(-0.14f, 1.82f, 0.34f), new Vector3(0.14f, 1.93f, 0.7f), TailLamp);
            body.Box(new Vector3(-0.2f, 1.2f, 0.06f), new Vector3(0.2f, 1.32f, 0.5f), Workwear);
            body.Box(new Vector3(-0.3f, 1.42f, 0.14f), new Vector3(-0.2f, 1.54f, 0.62f), Workwear);
            body.Box(new Vector3(0.2f, 1.42f, 0.14f), new Vector3(0.3f, 1.54f, 0.62f), Workwear);

            var mast = b.Group("Mast", MastPivot);
            mast.Box(MastPivot + new Vector3(-0.43f, 0f, -0.06f), MastPivot + new Vector3(-0.34f, 1.95f, 0.06f), Rubber);
            mast.Box(MastPivot + new Vector3(0.34f, 0f, -0.06f), MastPivot + new Vector3(0.43f, 1.95f, 0.06f), Rubber);
            mast.Box(MastPivot + new Vector3(-0.43f, 1.87f, -0.06f), MastPivot + new Vector3(0.43f, 1.97f, 0.06f), Rubber);
            mast.Box(MastPivot + new Vector3(-0.43f, 0.9f, -0.05f), MastPivot + new Vector3(0.43f, 0.98f, 0.05f), Rubber);
            mast.Box(MastPivot + new Vector3(-0.05f, 0.05f, 0.04f), MastPivot + new Vector3(0.05f, 1.5f, 0.14f), Machine);

            // The beacon on the guard, inside the slot's 2.2 m height.
            var beacon = b.Group("Beacon", new Vector3(0f, 2.135f, 0.85f));
            beacon.Box(new Vector3(-0.08f, 2.07f, 0.77f), new Vector3(0.08f, 2.2f, 0.93f), Lamp);

            Wheel(b, "WheelFrontLeft", new Vector3(-0.52f, ForkliftFrontWheelRadius, -0.12f), ForkliftFrontWheelRadius, 0.2f);
            Wheel(b, "WheelFrontRight", new Vector3(0.52f, ForkliftFrontWheelRadius, -0.12f), ForkliftFrontWheelRadius, 0.2f);
            Wheel(b, "WheelRearLeft", new Vector3(-0.52f, ForkliftRearWheelRadius, 0.95f), ForkliftRearWheelRadius, 0.18f);
            Wheel(b, "WheelRearRight", new Vector3(0.52f, ForkliftRearWheelRadius, 0.95f), ForkliftRearWheelRadius, 0.18f);
            return b;
        }

        // ----- Buildings -----

        /// <summary>Clear width either side of a ramp door's centre on a dock face: the door frame plus a little.</summary>
        public static float DoorClearHalfWidth(float moduleWidth)
        {
            return (FacilityStructureModels.DoorWidth(moduleWidth) + 0.5f) * 0.5f + 0.25f;
        }

        /// <summary>Top of the walls' dark base band: just under the dock height.</summary>
        public const float BandTop = FacilityStructureModels.DockHeight - 0.05f;

        /// <summary>Height up to which the dock face stays clear in front of a door: the ramp's canopy and a little.</summary>
        public const float DoorClearHeight = FacilityStructureModels.CanopyHeight + 0.3f;

        /// <summary>The dock door centres (building-local x) on the base building's south wall: the starter ramps.</summary>
        public static float[] BaseDoorCenters()
        {
            var layout = FacilityPlotLayout.Default;
            var building = layout.RectCenter(FacilityV3Layout.Building);
            var centers = new float[FacilityV3Layout.FixedRamps];
            for (var slot = 1; slot <= FacilityV3Layout.FixedRamps; slot++)
                centers[slot - 1] = layout.RectCenter(FacilityV3Layout.Ramp(slot)).x - building.x;
            return centers;
        }

        /// <summary>The dock door centre (wing-local x) on a wing's south wall: its ramp.</summary>
        public static float WingDoorCenter()
        {
            var layout = FacilityPlotLayout.Default;
            var slot = FacilityV3Layout.FixedRamps + 1;
            FacilityV3Layout.TryGetWing(slot, out var wing);
            return layout.RectCenter(FacilityV3Layout.Ramp(slot)).x - layout.RectCenter(wing).x;
        }

        static float RampModuleWidth => FacilityV3Layout.Ramp(1).W * FacilityPlotLayout.DefaultCellSize;

        /// <summary>
        /// The base warehouse in its box at the standard footprint (24 × 16 m): plinth, walls with a dark base band and
        /// pilasters, a high ribbon of windows, a cornice, a shallow gable roof with skylight strips and two roof units, corner
        /// downpipes, a personnel door with its canopy and the board of the lit sign on the dock face. The dock face (south, −Z)
        /// stays clear in front of the starter ramps' doors.
        /// </summary>
        static FacilityModelBlueprint Warehouse()
        {
            var footprint = FacilityModelKitSetup.DefaultFootprint(FacilityModelKit.WarehouseBase);
            FacilityModelKit.BuildingBox(FacilityModelKit.WarehouseBase, footprint.x, footprint.y, out var center, out var size);
            var b = new FacilityModelBlueprint(FacilityModelKit.WarehouseBase, FacilityModelFit.Stretch, center, size);
            Building(b, footprint.x, footprint.y, size, FacilityStructureModels.WarehouseHeight - 0.6f, BaseDoorCenters(), true);
            return b;
        }

        /// <summary>The wing in its box at the standard wing footprint (8 × 12 m): the same style, a gable along its length, its ramp's door kept clear.</summary>
        static FacilityModelBlueprint Wing()
        {
            var footprint = FacilityModelKitSetup.DefaultFootprint(FacilityModelKit.Wing);
            FacilityModelKit.BuildingBox(FacilityModelKit.Wing, footprint.x, footprint.y, out var center, out var size);
            var b = new FacilityModelBlueprint(FacilityModelKit.Wing, FacilityModelFit.Stretch, center, size);
            Building(b, footprint.x, footprint.y, size, FacilityStructureModels.WingHeight - 0.7f, new[] { WingDoorCenter() }, false);
            return b;
        }

        /// <summary>
        /// A warehouse block on footprint <paramref name="lx"/> × <paramref name="lz"/> in box <paramref name="box"/> (centred
        /// on the footprint, standing on the ground): walls up to <paramref name="eaves"/>, the gable roof filling the rest of
        /// the box. <paramref name="doors"/> are the dock door centres on the south wall to keep clear.
        /// </summary>
        static void Building(FacilityModelBlueprint b, float lx, float lz, Vector3 box, float eaves, float[] doors, bool sign)
        {
            var g = b.Group("Building");
            var hx = lx * 0.5f;
            var hz = lz * 0.5f;
            var bx = box.x * 0.5f;
            var bz = box.z * 0.5f;
            var clear = DoorClearHalfWidth(RampModuleWidth);
            // What the box leaves around the walls (0.3 m for the base, 0.1 m on the wing's sides): plinth and pipes stay inside it.
            var margin = Mathf.Min(bx - hx, bz - hz);
            var plinth = Mathf.Min(0.12f, margin);

            g.Box(new Vector3(-hx - plinth, 0f, -hz - plinth), new Vector3(hx + plinth, 0.5f, hz + plinth), Concrete);
            Walls(g, hx, hz, eaves, doors);
            // A dark base band, kept below the dock height so it never crosses a door opening.
            g.Box(new Vector3(-hx - 0.03f, 0.5f, -hz - 0.03f), new Vector3(hx + 0.03f, BandTop, hz + 0.03f), Machine);
            g.Box(new Vector3(-bx + 0.15f, eaves - 0.3f, -bz + 0.15f), new Vector3(bx - 0.15f, eaves + 0.1f, bz - 0.15f), Concrete);

            // The gable: ridge along the longer side, eaves overhanging to the box's edge.
            var roofHeight = box.y - (eaves + 0.1f);
            var ridgeAlongX = lx >= lz;
            g.Add(new FacilityModelPart(
                FacilityModelShape.Gable,
                new Vector3(0f, eaves + 0.1f + roofHeight * 0.5f, 0f),
                ridgeAlongX ? new Vector3(box.z, roofHeight, box.x) : new Vector3(box.x, roofHeight, box.z),
                Roof,
                yaw: ridgeAlongX ? 90f : 0f));

            // Skylight strips along the ridge, just above the roof's slopes near it.
            var along = (ridgeAlongX ? lx : lz) * 0.8f;
            var across = (ridgeAlongX ? box.z : box.x) * 0.5f;
            var stripOffset = across * 0.35f;
            var stripTop = eaves + 0.1f + roofHeight * (1f - stripOffset / across) + 0.06f;
            for (var s = -1; s <= 1; s += 2)
            {
                var offset = s * stripOffset;
                var stripSize = ridgeAlongX ? new Vector3(along, 0.08f, 0.9f) : new Vector3(0.9f, 0.08f, along);
                var stripCenter = ridgeAlongX ? new Vector3(0f, stripTop - 0.04f, offset) : new Vector3(offset, stripTop - 0.04f, 0f);
                g.Add(new FacilityModelPart(FacilityModelShape.Box, stripCenter, stripSize, Glass));
            }

            // Two roof units on the north slope, below the ridge.
            var unitZ = ridgeAlongX ? bz * 0.55f : 0f;
            var unitX = ridgeAlongX ? 0f : bx * 0.55f;
            var slopeAt = eaves + 0.1f + roofHeight * (1f - 0.55f);
            for (var u = 0; u < (sign ? 2 : 1); u++)
            {
                var ux = ridgeAlongX ? (u == 0 ? -hx * 0.45f : hx * 0.3f) : unitX;
                var uz = ridgeAlongX ? unitZ : (u == 0 ? -hz * 0.3f : hz * 0.3f);
                var top = Mathf.Min(box.y - 0.05f, slopeAt + 0.55f);
                g.Box(new Vector3(ux - 0.8f, slopeAt - 0.2f, uz - 0.6f), new Vector3(ux + 0.8f, top, uz + 0.6f), Machine);
            }

            // Pilasters every ~6 m on every wall; on the dock face only where no door is.
            Pilasters(g, -hx, hx, hz, eaves, true, null, clear);
            Pilasters(g, -hx, hx, -hz, eaves, true, doors, clear);
            Pilasters(g, -hz, hz, -hx, eaves, false, null, clear);
            Pilasters(g, -hz, hz, hx, eaves, false, null, clear);

            // A ribbon of windows high on each wall, above the ramp canopies (on the dock face, not behind the sign).
            var signX = SignCenter.x;
            var signHalf = sign ? SignHalfWidth + 0.2f : 0f;
            Windows(g, -hx, hx, -hz, true, eaves, signX - signHalf, signX + signHalf);
            Windows(g, -hx, hx, hz, true, eaves);
            Windows(g, -hz, hz, -hx, false, eaves);
            Windows(g, -hz, hz, hx, false, eaves);

            // A thin line of light under the eaves on the two faces the camera sees, as on the depot's own pictures.
            var lineOut = Mathf.Min(0.14f, bz - hz);
            g.Box(new Vector3(-hx, eaves - 0.41f, -hz - lineOut), new Vector3(hx, eaves - 0.33f, -hz), EaveLight);
            if (sign)
                g.Box(new Vector3(-hx - lineOut, eaves - 0.41f, -hz - lineOut), new Vector3(-hx, eaves - 0.33f, hz), EaveLight);

            // Downpipes at the corners.
            for (var i = 0; i < 4; i++)
            {
                var pipe = Mathf.Min(0.07f, margin * 0.5f);
                var x = (i & 1) == 0 ? -hx - pipe : hx + pipe;
                var z = (i & 2) == 0 ? -hz - pipe : hz + pipe;
                g.Box(new Vector3(x - pipe, 0.5f, z - pipe), new Vector3(x + pipe, eaves, z + pipe), Machine);
            }

            if (!sign)
                return;

            // The personnel door and the sign's board on the dock face, clear of the ramp doors.
            var doorX = FreeSpot(-hx + 1.6f, hx - 1.6f, doors, clear + 0.9f, -1f);
            g.Box(new Vector3(doorX - 0.55f, 0.5f, -hz - 0.06f), new Vector3(doorX + 0.55f, 2.7f, -hz), Dark);
            g.Box(new Vector3(doorX - 0.85f, 2.85f, -bz), new Vector3(doorX + 0.85f, 2.97f, -hz), Roof);
            var half = new Vector3(SignHalfWidth, SignSize.y * 0.5f + 0.1f, 0f);
            g.Box(new Vector3(signX - half.x, SignCenter.y - half.y, -hz - 0.1f), new Vector3(signX + half.x, SignCenter.y + half.y, -hz), Machine);
        }

        /// <summary>How deep the hall behind the dock doors is: from the camera's height the floor is in view for 3.9 m through an open door.</summary>
        public const float HallDepth = 4.4f;

        /// <summary>How far the hall reaches east of its last door: the camera looks north-east through it.</summary>
        const float HallEast = 4.2f;

        /// <summary>
        /// The walls with a real opening behind every dock door (25 December: a door that is up used to show a dark board)
        /// and one hall behind them with its floor at dock height, so the forklift is seen driving in and out. In the hall
        /// stand yellow lane lines, a loaded pallet beside each lane and a row of goods at the back, all clear of the lanes.
        /// </summary>
        static void Walls(FacilityModelGroup g, float hx, float hz, float eaves, float[] doors)
        {
            const float Skin = 0.25f;
            var half = FacilityStructureModels.DoorWidth(RampModuleWidth) * 0.5f;
            var floor = FacilityStructureModels.DockHeight;
            var top = FacilityStructureModels.DoorHeight;
            var back = -hz + HallDepth;
            var west = doors[0] - half;
            var east = Mathf.Min(doors[doors.Length - 1] + half + HallEast, hx - Skin);

            g.Box(new Vector3(-hx, 0.5f, -hz), new Vector3(hx, BandTop, hz), Wall);
            g.Box(new Vector3(-hx, BandTop, -hz), new Vector3(west, eaves, hz), Wall);
            g.Box(new Vector3(east, BandTop, -hz), new Vector3(hx, eaves, hz), Wall);
            g.Box(new Vector3(west, BandTop, back), new Vector3(east, eaves, hz), Wall);
            g.Box(new Vector3(west, top, -hz), new Vector3(east, eaves, back), Wall);
            g.Box(new Vector3(west, BandTop, -hz), new Vector3(east, floor, back), Machine);
            for (var i = 0; i < doors.Length; i++)
            {
                // The front wall between this door and the next one, or the hall's east end.
                var from = doors[i] + half;
                var to = i + 1 < doors.Length ? doors[i + 1] - half : east;
                g.Box(new Vector3(from, floor, -hz), new Vector3(to, top, -hz + Skin), Wall);

                for (var side = -1; side <= 1; side += 2)
                {
                    var line = doors[i] + side * 1.2f;
                    g.Box(new Vector3(line - 0.06f, floor, -hz + 0.1f), new Vector3(line + 0.06f, floor + 0.015f, back), Safety);
                }

                Goods(g, doors[i] + 2.15f, -hz + 1.45f, floor, 1.15f);
            }

            for (var x = west + 1.6f; x < east - 0.7f; x += 1.5f)
            {
                // Behind the lanes, past where the forklift stops.
                Goods(g, x, back - 0.65f, floor, 1.0f);
            }
        }

        /// <summary>One loaded pallet on the hall floor: the board and two boxes of different height.</summary>
        static void Goods(FacilityModelGroup g, float x, float z, float floor, float height)
        {
            g.Box(new Vector3(x - 0.6f, floor, z - 0.5f), new Vector3(x + 0.6f, floor + 0.14f, z + 0.5f), Wood);
            g.Box(new Vector3(x - 0.55f, floor + 0.14f, z - 0.45f), new Vector3(x + 0.05f, floor + 0.14f + height, z + 0.45f), Cargo);
            g.Box(new Vector3(x + 0.08f, floor + 0.14f, z - 0.45f), new Vector3(x + 0.55f, floor + 0.14f + height * 0.62f, z + 0.45f), Cargo);
        }

        /// <summary>Pilasters along a wall from <paramref name="from"/> to <paramref name="to"/> at <paramref name="at"/> (z for a wall along x).</summary>
        static void Pilasters(FacilityModelGroup g, float from, float to, float at, float eaves, bool alongX, float[] doors, float clear)
        {
            var length = to - from;
            var count = Mathf.Max(1, Mathf.RoundToInt(length / 6f));
            var outward = at < 0f ? -1f : 1f;
            for (var i = 1; i < count; i++)
            {
                var p = from + length * i / count;
                if (doors != null && NearDoor(p, doors, clear + 0.2f))
                    continue;
                var inner = at;
                var outer = at + outward * 0.1f;
                var lo = Mathf.Min(inner, outer);
                var hi = Mathf.Max(inner, outer);
                if (alongX)
                    g.Box(new Vector3(p - 0.18f, BandTop, lo), new Vector3(p + 0.18f, eaves - 0.3f, hi), Concrete);
                else
                    g.Box(new Vector3(lo, BandTop, p - 0.18f), new Vector3(hi, eaves - 0.3f, p + 0.18f), Concrete);
            }
        }

        /// <summary>Half the width of the sign's board on the base building's dock face.</summary>
        public const float SignHalfWidth = 3.4f;

        /// <summary>The lit sign (the picture is 4 : 1) on the dock face west of ramp 1, under the eaves and above the personnel door, building-local.</summary>
        public static readonly Vector3 SignSize = new Vector3(6.6f, 1.65f, 1f);
        public static readonly Vector3 SignCenter = new Vector3(-8.4f, 6.6f, -8.12f);

        /// <summary>Windows 2 m wide every 3 m along a wall, 1 m tall, just under the cornice, most of them lit; none between <paramref name="skipFrom"/> and <paramref name="skipTo"/>.</summary>
        static void Windows(FacilityModelGroup g, float from, float to, float at, bool alongX, float eaves, float skipFrom = 0f, float skipTo = 0f)
        {
            var bottom = Mathf.Max(DoorClearHeight + 0.2f, eaves - 1.9f);
            var top = Mathf.Min(bottom + 1f, eaves - 0.5f);
            if (top <= bottom)
                return;
            var outward = at < 0f ? -1f : 1f;
            var inner = at;
            var outer = at + outward * 0.04f;
            var lo = Mathf.Min(inner, outer);
            var hi = Mathf.Max(inner, outer);
            var length = to - from;
            var count = Mathf.Max(1, Mathf.FloorToInt((length - 1f) / 3f));
            var start = from + (length - (count * 3f - 1f)) * 0.5f;
            for (var i = 0; i < count; i++)
            {
                var a = start + i * 3f;
                if (skipTo > skipFrom && a < skipTo && a + 2f > skipFrom)
                    continue;
                // Someone is always at work: every fourth window is dark.
                var pane = i % 4 == 2 ? Glass : Window;
                if (alongX)
                    g.Box(new Vector3(a, bottom, lo), new Vector3(a + 2f, top, hi), pane);
                else
                    g.Box(new Vector3(lo, bottom, a), new Vector3(hi, top, a + 2f), pane);
            }
        }

        static bool NearDoor(float x, float[] doors, float clear)
        {
            for (var i = 0; i < doors.Length; i++)
            {
                if (Mathf.Abs(x - doors[i]) < clear)
                    return true;
            }

            return false;
        }

        /// <summary>The spot between <paramref name="from"/> and <paramref name="to"/> farthest from every door, preferring the side of <paramref name="lean"/> (−1 west) on ties.</summary>
        static float FreeSpot(float from, float to, float[] doors, float clear, float lean)
        {
            var best = from;
            var bestGap = float.NegativeInfinity;
            for (var i = 0; i <= 96; i++)
            {
                var x = Mathf.Lerp(from, to, i / 96f);
                var gap = float.PositiveInfinity;
                for (var d = 0; d < doors.Length; d++)
                    gap = Mathf.Min(gap, Mathf.Abs(x - doors[d]));
                gap += lean * x * 0.001f;
                if (gap > bestGap + 1e-5f)
                {
                    bestGap = gap;
                    best = x;
                }
            }

            return best;
        }

        // ----- Ramp door -----

        /// <summary>Horizontal ribs across the door leaf.</summary>
        public const int DoorRibs = 6;

        /// <summary>
        /// The roll-up door leaf in its unit box (stretched to the opening; it rolls up by shrinking): the panel, raised ribs
        /// on the yard side (−Z), a band of small windows and a dark bottom bar.
        /// </summary>
        static FacilityModelBlueprint RampDoor()
        {
            var b = new FacilityModelBlueprint(FacilityModelKit.RampDoor, FacilityModelFit.Stretch, FacilityModelKit.RampDoorCenter, FacilityModelKit.RampDoorSize);
            var leaf = b.Group("Leaf");
            leaf.Box(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f), RollDoor);
            for (var i = 1; i <= DoorRibs; i++)
            {
                var y = -0.5f + i / (DoorRibs + 1f);
                leaf.Box(new Vector3(-0.48f, y - 0.012f, -0.85f), new Vector3(0.48f, y + 0.012f, -0.5f), Dark);
            }

            for (var w = 0; w < 4; w++)
            {
                var x = -0.33f + w * 0.22f;
                leaf.Box(new Vector3(x - 0.07f, 0.12f, -0.7f), new Vector3(x + 0.07f, 0.22f, -0.5f), Glass);
            }

            leaf.Box(new Vector3(-0.5f, -0.5f, -0.95f), new Vector3(0.5f, -0.45f, -0.5f), Rubber);
            return b;
        }

        // ----- Pallet (13 December) -----

        /// <summary>
        /// One loaded pallet filling its box (1.2 m square, 0.98 m high), stretched from that box (so the placement never
        /// depends on the mesh's bounds) to the stacks' box at scale 1 and to the slightly smaller box on the forks: three
        /// runners and a deck in pallet wood and two carton blocks of different heights. Cartons, tape and strap are painted.
        /// </summary>
        static FacilityModelBlueprint Pallet()
        {
            var b = new FacilityModelBlueprint(FacilityModelKit.Pallet, FacilityModelFit.Stretch, FacilityModelKit.PalletCenter, FacilityModelKit.PalletSize);
            var h = FacilityModelKit.PalletSize.x * 0.5f;
            var top = FacilityModelKit.PalletHeight;
            var g = b.Group("Pallet");
            for (var i = -1; i <= 1; i++)
            {
                var x = i * (h - 0.08f);
                g.Box(new Vector3(x - 0.07f, 0f, -h), new Vector3(x + 0.07f, 0.1f, h), Wood);
            }

            g.Box(new Vector3(-h, 0.1f, -h), new Vector3(h, 0.14f, h), Wood);
            g.Box(new Vector3(-h + 0.03f, 0.14f, -h + 0.05f), new Vector3(0f, top, h - 0.05f), Cargo);
            g.Box(new Vector3(0.02f, 0.14f, -h + 0.05f), new Vector3(h - 0.03f, top - 0.18f, h - 0.05f), Cargo);
            return b;
        }

        // ----- Parked vehicles of other companies (13 December) -----

        /// <summary>
        /// A curtain-sided trailer, trailer-local (rear +Z at 6 m), for the parked scenery: the curtain body in the trailer
        /// paint (the scene repaints it per company), roof and floor rails, a front bulkhead (the
        /// curtain's folds and straps are painted), the rear door frame and tail lamps, the chassis and landing legs; two axles.
        /// </summary>
        static FacilityModelBlueprint CurtainTrailer()
        {
            var b = new FacilityModelBlueprint(FacilityModelKit.CurtainTrailer, FacilityModelFit.AsAuthored, FacilityModelKit.TrailerCenter, FacilityModelKit.TrailerSize);
            var body = b.Group("Body");
            body.Box(new Vector3(-1.22f, 1.27f, -5.9f), new Vector3(1.22f, 3.86f, 5.9f), TrailerPaint);
            body.Box(new Vector3(-1.25f, 3.86f, -6f), new Vector3(1.25f, 4f, 6f), Machine);
            body.Box(new Vector3(-1.25f, 1.12f, -6f), new Vector3(1.25f, 1.27f, 6f), Machine);
            body.Box(new Vector3(-1.25f, 1.27f, -6f), new Vector3(1.25f, 3.86f, -5.9f), Machine);
            body.Box(new Vector3(-1.25f, 1.27f, 5.9f), new Vector3(1.25f, 3.86f, 6f), Machine);
            body.Box(new Vector3(-1.1f, 0.9f, 5.9f), new Vector3(-0.78f, 1.08f, 6f), TailLamp);
            body.Box(new Vector3(0.78f, 0.9f, 5.9f), new Vector3(1.1f, 1.08f, 6f), TailLamp);
            body.Box(new Vector3(-1.15f, 0.5f, 5.75f), new Vector3(1.15f, 0.68f, 5.92f), Rubber);
            body.Box(new Vector3(-0.55f, 0.95f, -5.8f), new Vector3(0.55f, 1.12f, 5.8f), Rubber);
            body.Box(new Vector3(-0.98f, 0.3f, -3.5f), new Vector3(-0.84f, 1.0f, -3.36f), Machine);
            body.Box(new Vector3(0.84f, 0.3f, -3.5f), new Vector3(0.98f, 1.0f, -3.36f), Machine);

            Wheel(b, "WheelRearLeft", new Vector3(-1.02f, TruckWheelRadius, 3f), TruckWheelRadius, 0.5f);
            Wheel(b, "WheelRearRight", new Vector3(1.02f, TruckWheelRadius, 3f), TruckWheelRadius, 0.5f);
            Wheel(b, "WheelLastLeft", new Vector3(-1.02f, TruckWheelRadius, 4.4f), TruckWheelRadius, 0.5f);
            Wheel(b, "WheelLastRight", new Vector3(1.02f, TruckWheelRadius, 4.4f), TruckWheelRadius, 0.5f);
            return b;
        }

        /// <summary>Radius and width of a van wheel.</summary>
        public const float VanWheelRadius = 0.38f;
        public const float VanWheelWidth = 0.26f;

        /// <summary>
        /// A delivery van, van-local (front −Z at −2.8 m, rear +2.8 m, standing on the ground): the cargo box and the nose in
        /// the cab paint (the scene repaints it per company), a raked windshield, bumpers, head and tail lamps, the
        /// rear door seam; side windows, doors and wheel arches are painted; four wheels.
        /// </summary>
        static FacilityModelBlueprint Van()
        {
            var b = new FacilityModelBlueprint(FacilityModelKit.Van, FacilityModelFit.AsAuthored, FacilityModelKit.VanCenter, FacilityModelKit.VanSize);
            var body = b.Group("Body");
            body.Box(new Vector3(-1.05f, 0.45f, -1.6f), new Vector3(1.05f, 2.5f, 2.8f), Cab);
            body.Box(new Vector3(-1.0f, 0.45f, -2.72f), new Vector3(1.0f, 1.35f, -1.6f), Cab);
            body.Wedge(new Vector3(-0.98f, 1.35f, -2.2f), new Vector3(0.98f, 2.4f, -1.6f), 0.45f, Glass);
            body.Box(new Vector3(-1.05f, 0.32f, -2.8f), new Vector3(1.05f, 0.58f, -2.66f), Rubber);
            body.Box(new Vector3(-1.05f, 0.32f, 2.74f), new Vector3(1.05f, 0.55f, 2.86f), Rubber);
            body.Box(new Vector3(-0.95f, 0.95f, -2.76f), new Vector3(-0.62f, 1.15f, -2.7f), Lamp);
            body.Box(new Vector3(0.62f, 0.95f, -2.76f), new Vector3(0.95f, 1.15f, -2.7f), Lamp);
            body.Box(new Vector3(-1.02f, 1.2f, 2.8f), new Vector3(-0.86f, 1.6f, 2.84f), TailLamp);
            body.Box(new Vector3(0.86f, 1.2f, 2.8f), new Vector3(1.02f, 1.6f, 2.84f), TailLamp);
            body.Box(new Vector3(-0.02f, 0.5f, 2.8f), new Vector3(0.02f, 2.45f, 2.83f), Machine);

            Wheel(b, "WheelFrontLeft", new Vector3(-0.92f, VanWheelRadius, -1.85f), VanWheelRadius, VanWheelWidth);
            Wheel(b, "WheelFrontRight", new Vector3(0.92f, VanWheelRadius, -1.85f), VanWheelRadius, VanWheelWidth);
            Wheel(b, "WheelRearLeft", new Vector3(-0.92f, VanWheelRadius, 1.9f), VanWheelRadius, VanWheelWidth);
            Wheel(b, "WheelRearRight", new Vector3(0.92f, VanWheelRadius, 1.9f), VanWheelRadius, VanWheelWidth);
            return b;
        }

        // ----- Passing cars (24 December) -----

        /// <summary>
        /// A small passenger car for the main road (<see cref="FacilityRoadTraffic"/>), car-local (front −Z, standing on the
        /// ground, 4.2 × 1.75 m): body and roof in the paint the scene gives it, a raked glass cabin, bumpers, lamps and four
        /// plain wheels. Not a model slot: the scene setup bakes it into one mesh per car, so the wheels do not turn.
        /// </summary>
        public static FacilityModelBlueprint RoadCar()
        {
            var b = new FacilityModelBlueprint("RoadCar", FacilityModelFit.AsAuthored, new Vector3(0f, 0.75f, 0f), new Vector3(1.75f, 1.5f, 4.2f));
            var body = b.Group("Body");
            body.Box(new Vector3(-0.87f, 0.32f, -2.02f), new Vector3(0.87f, 0.86f, 2.02f), Cab);
            body.Wedge(new Vector3(-0.78f, 0.86f, -0.95f), new Vector3(0.78f, 1.38f, 1.7f), 0.6f, Glass);
            body.Box(new Vector3(-0.74f, 1.36f, -0.3f), new Vector3(0.74f, 1.47f, 1.6f), Cab);
            body.Box(new Vector3(-0.8f, 0.28f, -2.1f), new Vector3(0.8f, 0.48f, -2f), Rubber);
            body.Box(new Vector3(-0.8f, 0.28f, 2f), new Vector3(0.8f, 0.48f, 2.1f), Rubber);
            body.Box(new Vector3(-0.8f, 0.6f, -2.06f), new Vector3(-0.48f, 0.76f, -2f), Lamp);
            body.Box(new Vector3(0.48f, 0.6f, -2.06f), new Vector3(0.8f, 0.76f, -2f), Lamp);
            body.Box(new Vector3(-0.82f, 0.6f, 2f), new Vector3(-0.5f, 0.76f, 2.06f), TailLamp);
            body.Box(new Vector3(0.5f, 0.6f, 2f), new Vector3(0.82f, 0.76f, 2.06f), TailLamp);
            for (var i = 0; i < 4; i++)
            {
                var center = new Vector3((i & 1) == 0 ? -0.78f : 0.78f, 0.33f, i < 2 ? -1.3f : 1.3f);
                body.Add(new FacilityModelPart(FacilityModelShape.Cylinder, center, new Vector3(0.24f, 0.66f, 0.66f), Rubber, sides: 8));
            }

            return b;
        }

        // ----- The quarter and the east margin (24 December) -----

        /// <summary>
        /// A 20-foot container, standing on the ground, its long side along X and its doors at −X: the box in the paint the
        /// scene gives it, its ribs painted on, a dark base and the doors' bars. Not a model slot: the scene merges it.
        /// </summary>
        public static FacilityModelBlueprint Container()
        {
            var size = new Vector3(FacilityYardDecor.ContainerLength, FacilityYardDecor.ContainerHeight, FacilityYardDecor.ContainerWidth);
            var h = size * 0.5f;
            var b = new FacilityModelBlueprint("Container", FacilityModelFit.AsAuthored, new Vector3(0f, h.y, 0f), size);
            var g = b.Group("Body");
            g.Box(new Vector3(-h.x + 0.02f, 0.14f, -h.z), new Vector3(h.x, size.y, h.z), Cab);
            g.Box(new Vector3(-h.x, 0f, -h.z), new Vector3(h.x, 0.14f, h.z), Machine);
            for (var side = -1; side <= 1; side += 2)
                g.Box(new Vector3(-h.x, 0.3f, side * 0.35f - 0.04f), new Vector3(-h.x + 0.02f, size.y - 0.2f, side * 0.35f + 0.04f), Marking);
            return b;
        }

        /// <summary>
        /// An empty flatbed trailer in the trailers' space (front −Z, 12 × 2.5 m, standing on its legs): a wooden deck on a
        /// dark frame, the headboard, tail lamps and four plain wheels. Low, so it hides nothing.
        /// </summary>
        public static FacilityModelBlueprint FlatTrailer()
        {
            var b = new FacilityModelBlueprint("FlatTrailer", FacilityModelFit.AsAuthored, new Vector3(0f, 1.2f, 0f), new Vector3(2.5f, 2.4f, 12f));
            var body = b.Group("Body");
            body.Box(new Vector3(-1.25f, 1.05f, -6f), new Vector3(1.25f, 1.25f, 6f), Machine);
            body.Box(new Vector3(-1.13f, 1.25f, -5.88f), new Vector3(1.13f, 1.3f, 5.9f), Wood);
            body.Box(new Vector3(-1.25f, 1.25f, -6f), new Vector3(1.25f, 2.4f, -5.88f), Machine);
            body.Box(new Vector3(-0.5f, 0.75f, -5.4f), new Vector3(0.5f, 1.05f, 5.6f), Rubber);
            body.Box(new Vector3(-1f, 0f, -3.55f), new Vector3(1f, 1.05f, -3.35f), Machine);
            body.Box(new Vector3(-1.15f, 0.8f, 5.9f), new Vector3(1.15f, 1f, 6f), TailLamp);
            for (var i = 0; i < 4; i++)
            {
                var center = new Vector3((i & 1) == 0 ? -1f : 1f, TruckWheelRadius, i < 2 ? 3f : 4.4f);
                body.Add(new FacilityModelPart(FacilityModelShape.Cylinder, center, new Vector3(0.5f, TruckWheelRadius * 2f, TruckWheelRadius * 2f), Rubber, sides: 8));
            }

            return b;
        }

        /// <summary>
        /// A neighbour's depot as a dark silhouette, centred on its footprint (<paramref name="lx"/> × <paramref name="lz"/>
        /// metres): walls, a low gable roof along the longer side with a light strip and two units on it, closed dock doors on
        /// the south face and a few dim windows on the two faces the camera sees (−Z and −X). Plainer than our own building.
        /// </summary>
        public static FacilityModelBlueprint Depot(float lx, float lz, float eaves)
        {
            var rise = FacilitySurroundings.DepotRoofRise;
            var b = new FacilityModelBlueprint("Depot", FacilityModelFit.AsAuthored, new Vector3(0f, (eaves + rise) * 0.5f, 0f), new Vector3(lx, eaves + rise, lz));
            var hx = lx * 0.5f;
            var hz = lz * 0.5f;
            var g = b.Group("Depot");
            g.Box(new Vector3(-hx + 0.1f, 0f, -hz + 0.1f), new Vector3(hx - 0.1f, eaves, hz - 0.1f), Wall);
            var alongX = lx >= lz;
            g.Add(new FacilityModelPart(
                FacilityModelShape.Gable,
                new Vector3(0f, eaves + rise * 0.5f, 0f),
                alongX ? new Vector3(lz, rise, lx) : new Vector3(lx, rise, lz),
                Roof,
                yaw: alongX ? 90f : 0f));
            for (var side = -1; side <= 1; side += 2)
            {
                var unit = alongX ? new Vector3(side * hx * 0.45f, 0f, 0f) : new Vector3(0f, 0f, side * hz * 0.45f);
                g.Box(unit + new Vector3(-0.9f, eaves + rise - 0.5f, -0.9f), unit + new Vector3(0.9f, eaves + rise + 0.5f, 0.9f), Wall);
            }

            var doors = Mathf.Max(2, Mathf.FloorToInt(lx / 6f));
            for (var i = 0; i < doors; i++)
            {
                var x = Mathf.Lerp(-hx, hx, (i + 0.5f) / doors);
                g.Box(new Vector3(x - 1.4f, 0.9f, -hz), new Vector3(x + 1.4f, 3.6f, -hz + 0.1f), Dark);
                if (i % 3 != 1)
                    g.Box(new Vector3(x - 0.9f, eaves - 0.9f, -hz + 0.02f), new Vector3(x + 0.9f, eaves - 0.35f, -hz + 0.1f), Window);
            }

            for (var i = 0; i < 3; i++)
            {
                var z = Mathf.Lerp(-hz, hz, (i + 0.5f) / 3f);
                g.Box(new Vector3(-hx + 0.02f, eaves - 1.5f, z - 0.9f), new Vector3(-hx + 0.1f, eaves - 0.8f, z + 0.9f), i == 1 ? Dark : Window);
            }

            return b;
        }

        /// <summary>A street lamp, its foot at the origin and its arm along +Z: post, arm, head and the lamp under it.</summary>
        public static FacilityModelBlueprint StreetLamp()
        {
            var h = FacilitySurroundings.LampHeight;
            var arm = FacilitySurroundings.LampArm;
            var b = new FacilityModelBlueprint("StreetLamp", FacilityModelFit.AsAuthored, new Vector3(0f, h * 0.5f, arm * 0.5f), new Vector3(0.4f, h, arm + 0.6f));
            var g = b.Group("Lamp");
            g.Box(new Vector3(-0.1f, 0f, -0.1f), new Vector3(0.1f, h, 0.1f), Machine);
            g.Box(new Vector3(-0.06f, h - 0.14f, 0.1f), new Vector3(0.06f, h, arm - 0.35f), Machine);
            g.Box(new Vector3(-0.2f, h - 0.1f, arm - 0.45f), new Vector3(0.2f, h + 0.04f, arm + 0.45f), Machine);
            g.Box(new Vector3(-0.17f, h - 0.24f, arm - 0.4f), new Vector3(0.17f, h - 0.1f, arm + 0.4f), Lamp);
            return b;
        }

        // ----- Growth stages (24 December) -----

        /// <summary>A stage's own colours, named for what they are; the scene gives each one a palette material.</summary>
        public const string Cloth = "Cloth";
        public const string ClothBand = "ClothBand";
        public const string Petals = "Petals";
        public const string PetalsToo = "PetalsToo";
        public const string Soil = "Soil";
        public const string Panel = "Panel";

        /// <summary>The company's flag on its pole, blowing along −X in three soft folds; the pole stands at the origin.</summary>
        public static FacilityModelBlueprint GrowthFlag()
        {
            var h = FacilityGrowthLayout.FlagHeight;
            var b = new FacilityModelBlueprint("GrowthFlag", FacilityModelFit.AsAuthored, new Vector3(-1.5f, h * 0.5f, 0f), new Vector3(3.6f, h, 0.6f));
            var g = b.Group("Flag");
            g.Box(new Vector3(-0.35f, 0f, -0.35f), new Vector3(0.35f, 0.3f, 0.35f), Concrete);
            g.Box(new Vector3(-0.07f, 0.3f, -0.07f), new Vector3(0.07f, h, 0.07f), Marking);
            const float fold = 1.05f;
            const float band = 0.62f;
            var x = 0.07f;
            for (var i = 0; i < 3; i++)
            {
                // Each fold swings the other way and hangs a little lower than the one before.
                var yaw = i == 1 ? -16f : 14f;
                var step = fold * Mathf.Cos(yaw * Mathf.Deg2Rad);
                var z = i == 1 ? 0f : -0.02f;
                for (var row = 0; row < 3; row++)
                {
                    g.Add(new FacilityModelPart(
                        FacilityModelShape.Box,
                        new Vector3(-x - step * 0.5f, h - 0.25f - band * (row + 0.5f) - 0.07f * i, z),
                        new Vector3(fold, band, 0.05f),
                        row == 1 ? ClothBand : Cloth,
                        yaw: yaw));
                }

                x += step;
            }

            return b;
        }

        /// <summary>A low round shrub.</summary>
        public static FacilityModelBlueprint GrowthShrub()
        {
            var h = FacilityGrowthLayout.ShrubHeight;
            var b = new FacilityModelBlueprint("GrowthShrub", FacilityModelFit.AsAuthored, new Vector3(0f, h * 0.5f, 0f), new Vector3(1.4f, h, 1.4f));
            b.Group("Shrub")
                .Column(0f, 0f, 1.4f, 0f, h * 0.6f, TreeSides, Foliage)
                .Cone(0f, 0f, 1.4f, h * 0.6f, h, TreeSides, Foliage);
            return b;
        }

        /// <summary>A flower bed: dark soil with five little bushes of flowers in two colours.</summary>
        public static FacilityModelBlueprint GrowthBed()
        {
            var size = FacilityGrowthLayout.BedSize;
            var x = size.x * 0.5f;
            var z = size.y * 0.5f;
            var b = new FacilityModelBlueprint("GrowthBed", FacilityModelFit.AsAuthored, new Vector3(0f, 0.3f, 0f), new Vector3(size.x, 0.6f, size.y));
            var g = b.Group("Bed");
            g.Box(new Vector3(-x, 0f, -z), new Vector3(x, 0.14f, z), Soil);
            for (var i = 0; i < 5; i++)
            {
                var at = -x + size.x * (i + 0.5f) / 5f;
                g.Cone(at, (i & 1) == 0 ? -0.12f : 0.14f, 0.72f, 0.14f, (i & 1) == 0 ? 0.62f : 0.52f, FacilityModelPart.MinUprightSides, (i & 1) == 0 ? Petals : PetalsToo);
            }

            return b;
        }

        /// <summary>
        /// The entrance's frame across both lanes (along Z, centred): two posts, a beam over every truck, a lit strip under it
        /// and lamps down the posts.
        /// </summary>
        public static FacilityModelBlueprint GrowthGate()
        {
            var half = (FacilityGrowthLayout.FrameSouth - FacilityGrowthLayout.FrameNorth) * 0.5f;
            var clear = FacilityGrowthLayout.FrameClear;
            var top = FacilityGrowthLayout.FrameTop;
            var b = new FacilityModelBlueprint("GrowthGate", FacilityModelFit.AsAuthored, new Vector3(0f, top * 0.5f, 0f), new Vector3(0.6f, top, half * 2f + 0.5f));
            var g = b.Group("Gate");
            for (var side = -1; side <= 1; side += 2)
            {
                g.Box(new Vector3(-0.2f, 0f, side * half - 0.2f), new Vector3(0.2f, clear, side * half + 0.2f), Roof);
                g.Box(new Vector3(-0.23f, 1.2f, side * half - 0.23f), new Vector3(-0.1f, clear - 0.3f, side * half - 0.05f), Lamp);
            }

            g.Box(new Vector3(-0.25f, clear, -half - 0.25f), new Vector3(0.25f, top, half + 0.25f), Roof);
            g.Box(new Vector3(-0.29f, clear + 0.02f, -half + 0.3f), new Vector3(-0.25f, clear + 0.16f, half - 0.3f), Lamp);
            return b;
        }

        /// <summary>A knee-high lamp beside a lane.</summary>
        public static FacilityModelBlueprint GrowthLaneLamp()
        {
            var h = FacilityGrowthLayout.LaneLampHeight;
            var b = new FacilityModelBlueprint("GrowthLaneLamp", FacilityModelFit.AsAuthored, new Vector3(0f, h * 0.5f, 0f), new Vector3(0.3f, h, 0.3f));
            var g = b.Group("Lamp");
            g.Box(new Vector3(-0.1f, 0f, -0.1f), new Vector3(0.1f, h - 0.3f, 0.1f), Machine);
            g.Box(new Vector3(-0.15f, h - 0.3f, -0.15f), new Vector3(0.15f, h, 0.15f), Lamp);
            return b;
        }

        /// <summary>The drivers' corner, long side along Z, centred: a slatted wooden roof on four posts over two benches and a table.</summary>
        public static FacilityModelBlueprint GrowthRestCorner()
        {
            var size = FacilityGrowthLayout.RestMax - FacilityGrowthLayout.RestMin;
            var x = size.y * 0.5f;
            var z = size.x * 0.5f;
            var h = FacilityGrowthLayout.RestHeight;
            var b = new FacilityModelBlueprint("GrowthRestCorner", FacilityModelFit.AsAuthored, new Vector3(0f, h * 0.5f, 0f), new Vector3(size.y, h, size.x));
            var g = b.Group("RestCorner");
            g.Box(new Vector3(-x, 0f, -z), new Vector3(x, 0.1f, z), Concrete);
            for (var i = 0; i < 4; i++)
            {
                var px = (i & 1) == 0 ? -x + 0.2f : x - 0.2f;
                var pz = (i & 2) == 0 ? -z + 0.25f : z - 0.25f;
                g.Box(new Vector3(px - 0.08f, 0.1f, pz - 0.08f), new Vector3(px + 0.08f, h - 0.24f, pz + 0.08f), Machine);
            }

            for (var side = -1; side <= 1; side += 2)
                g.Box(new Vector3(side * (x - 0.2f) - 0.08f, h - 0.24f, -z + 0.05f), new Vector3(side * (x - 0.2f) + 0.08f, h - 0.1f, z - 0.05f), Machine);
            const int slats = 7;
            for (var i = 0; i < slats; i++)
            {
                var at = Mathf.Lerp(-z + 0.3f, z - 0.3f, i / (slats - 1f));
                g.Box(new Vector3(-x, h - 0.1f, at - 0.2f), new Vector3(x, h, at + 0.2f), Wood);
            }

            // Benches on the open −X side and at the table, where the camera looks under the roof.
            g.Box(new Vector3(-x + 0.45f, 0.42f, -z + 0.6f), new Vector3(-x + 0.95f, 0.54f, z - 0.6f), Wood);
            g.Box(new Vector3(-x + 0.55f, 0.1f, -z + 0.9f), new Vector3(-x + 0.85f, 0.42f, z - 0.9f), Machine);
            g.Box(new Vector3(0.1f, 0.72f, -z + 1.2f), new Vector3(0.95f, 0.82f, z - 1.2f), Marking);
            g.Box(new Vector3(0.4f, 0.1f, -0.4f), new Vector3(0.65f, 0.72f, 0.4f), Machine);
            return b;
        }

        /// <summary>A row of solar panels lying in the XZ plane, centred, the sun side up: a light frame, the dark panel and its cells' lines.</summary>
        public static FacilityModelBlueprint GrowthSolar()
        {
            var count = FacilityGrowthLayout.Panels;
            var pitch = FacilityGrowthLayout.PanelPitch;
            var size = FacilityGrowthLayout.PanelSize;
            var width = pitch * (count - 1) + size.x;
            var b = new FacilityModelBlueprint("GrowthSolar", FacilityModelFit.AsAuthored, new Vector3(0f, 0.09f, 0f), new Vector3(width, 0.18f, size.y));
            var g = b.Group("Solar");
            for (var i = 0; i < count; i++)
            {
                var x = (i - (count - 1) * 0.5f) * pitch;
                g.Box(new Vector3(x - size.x * 0.5f, 0f, -size.y * 0.5f), new Vector3(x + size.x * 0.5f, 0.14f, size.y * 0.5f), Marking);
                // Two rows of cells, the frame showing between and round them.
                for (var row = 0; row < 2; row++)
                {
                    var z0 = row == 0 ? -size.y * 0.5f + 0.12f : 0.05f;
                    var z1 = row == 0 ? -0.05f : size.y * 0.5f - 0.12f;
                    g.Box(new Vector3(x - size.x * 0.5f + 0.12f, 0.1f, z0), new Vector3(x + size.x * 0.5f - 0.12f, 0.18f, z1), Panel);
                }
            }

            return b;
        }

        // ----- Trees (13 December) -----

        /// <summary>Sides of the trees' faceted columns and cones: few, for the low-poly look and the triangle budget.</summary>
        public const int TreeSides = 6;

        /// <summary>
        /// A broadleaf tree in its box (3 × 4.4 m at scale 1): a trunk, a six-sided crown and a low cone on top, in the
        /// light foliage (the scene repaints half the trees dark). 48 triangles.
        /// </summary>
        static FacilityModelBlueprint TreeRound()
        {
            var b = new FacilityModelBlueprint(FacilityModelKit.TreeRound, FacilityModelFit.Stretch, FacilityModelKit.TreeRoundCenter, FacilityModelKit.TreeRoundSize);
            var g = b.Group("Tree");
            g.Box(new Vector3(-0.2f, 0f, -0.2f), new Vector3(0.2f, 2f, 0.2f), Wood);
            g.Column(0f, 0f, 3f, 1.8f, 3.5f, TreeSides, Foliage);
            g.Cone(0f, 0f, 3f, 3.5f, 4.4f, TreeSides, Foliage);
            return b;
        }

        /// <summary>A conifer in its box (2.6 × 4.9 m at scale 1): a trunk and three stacked cones. 48 triangles.</summary>
        static FacilityModelBlueprint TreeConifer()
        {
            var b = new FacilityModelBlueprint(FacilityModelKit.TreeConifer, FacilityModelFit.Stretch, FacilityModelKit.TreeConiferCenter, FacilityModelKit.TreeConiferSize);
            var g = b.Group("Tree");
            g.Box(new Vector3(-0.17f, 0f, -0.17f), new Vector3(0.17f, 1.2f, 0.17f), Wood);
            g.Cone(0f, 0f, 2.6f, 0.9f, 3.0f, TreeSides, Foliage);
            g.Cone(0f, 0f, 2.0f, 2.2f, 4.0f, TreeSides, Foliage);
            g.Cone(0f, 0f, 1.3f, 3.3f, 4.9f, TreeSides, Foliage);
            return b;
        }

        /// <summary>A poplar in its box (1.8 × 6.2 m at scale 1): a short trunk, a tall six-sided crown and a pointed top. 48 triangles.</summary>
        static FacilityModelBlueprint TreePoplar()
        {
            var b = new FacilityModelBlueprint(FacilityModelKit.TreePoplar, FacilityModelFit.Stretch, FacilityModelKit.TreePoplarCenter, FacilityModelKit.TreePoplarSize);
            var g = b.Group("Tree");
            g.Box(new Vector3(-0.15f, 0f, -0.15f), new Vector3(0.15f, 1.4f, 0.15f), Wood);
            g.Column(0f, 0f, 1.8f, 1.2f, 4.9f, TreeSides, Foliage);
            g.Cone(0f, 0f, 1.8f, 4.9f, 6.2f, TreeSides, Foliage);
            return b;
        }

        // ----- Gate booth (13 December) -----

        /// <summary>
        /// The security booth in its box (the 2.6 × 1.6 m footprint with a 0.3 m roof overhang, 2.9 m high), booth-local:
        /// a plinth, the walls, a window band to the lanes (+Z) and one to the gate (−X), the door on the east side (+X), a
        /// red band under the window and the flat roof. The walls stay inside the footprint the trucks keep clear of.
        /// </summary>
        static FacilityModelBlueprint Booth()
        {
            var b = new FacilityModelBlueprint(FacilityModelKit.Booth, FacilityModelFit.Stretch, FacilityModelKit.BoothCenter, FacilityModelKit.BoothSize);
            var hx = FacilityYardScenery.BoothWidth * 0.5f;
            var hz = FacilityYardScenery.BoothDepth * 0.5f;
            var o = FacilityModelKit.BoothRoofOverhang;
            var top = FacilityModelKit.BoothHeight;
            var g = b.Group("Booth");
            g.Box(new Vector3(-hx, 0f, -hz), new Vector3(hx, 0.15f, hz), Concrete);
            g.Box(new Vector3(-hx + 0.03f, 0.15f, -hz + 0.03f), new Vector3(hx - 0.03f, top - 0.3f, hz - 0.03f), Wall);
            g.Box(new Vector3(-hx + 0.2f, 1.35f, hz - 0.03f), new Vector3(hx - 0.2f, 2.15f, hz), Glass);
            g.Box(new Vector3(-hx, 1.35f, -hz + 0.3f), new Vector3(-hx + 0.03f, 2.15f, hz - 0.3f), Glass);
            g.Box(new Vector3(hx - 0.03f, 0.15f, -hz + 0.4f), new Vector3(hx, 2.25f, hz - 0.4f), Dark);
            g.Box(new Vector3(-hx + 0.2f, 1.18f, hz - 0.03f), new Vector3(hx - 0.2f, 1.3f, hz), TailLamp);
            g.Box(new Vector3(-hx - o, top - 0.3f, -hz - o), new Vector3(hx + o, top, hz + o), Roof);
            return b;
        }
    }
}
