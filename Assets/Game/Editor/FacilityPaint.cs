using System;
using System.Collections.Generic;
using LogistiCore.Facility;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// The Facility's painted surfaces (2 January 2027, docs/design/telefon-notlari/plan.md 2.6): which part of a low-poly
    /// model wears which piece of the one painted sheet. The sheet (<see cref="SheetPath"/>) is drawn by
    /// <c>tools/tesis-boya/boya.py</c>; the truck's faces on it come from the same pictures the Shop and the Fleet show, so
    /// the truck in the yard is that truck; the forklift, the cartons and the vest come from the cargo's and the staff's. Shapes and sizes stay the blueprints'; only colours become pictures. A piece that
    /// must take a company's colour is painted grey, and its material gives the colour. Pure data: tests check it.
    /// </summary>
    public static class FacilityPaint
    {
        public const string SheetPath = "Assets/Game/Facility/Models/FacilityPaint.png";

        /// <summary>The sheet's side in pixels.</summary>
        public const int SheetSize = 2048;

        // The sheet's materials (Generated/Facility<name>.mat): as painted, and tinted in a part's own colour.
        public const string Plain = "Paint";
        public const string CabTint = "PaintedCab";
        public const string TrailerTint = "PaintedTrailer";
        public const string DoorTint = "PaintedRollDoor";

        /// <summary>The neighbours' dark walls and roofs, and a container in the colour the scene gives it.</summary>
        public const string DepotWallTint = "PaintedDepotWall";
        public const string DepotRoofTint = "PaintedDepotRoof";
        public const string BoxTint = "PaintedBox";

        /// <summary>The materials our own models wear; the neighbours' and the containers' are the scene's to give.</summary>
        public static readonly string[] ModelMaterials = { Plain, CabTint, TrailerTint, DoorTint };

        /// <summary>A picture on the sheet, in pixels from its top left corner (as boya.py lists them).</summary>
        public readonly struct Cell
        {
            public Cell(int x, int y, int width, int height)
            {
                Pixels = new RectInt(x, y, width, height);
            }

            public RectInt Pixels { get; }

            /// <summary>The cell on the sheet, 0..1 from the sheet's lower left corner.</summary>
            public Rect Uv => new Rect((float)Pixels.x / SheetSize, 1f - (float)(Pixels.y + Pixels.height) / SheetSize, (float)Pixels.width / SheetSize, (float)Pixels.height / SheetSize);

            /// <summary>The point <paramref name="u"/>, <paramref name="v"/> (0..1, up) of the cell on the sheet, never past its edge.</summary>
            public Vector2 At(float u, float v)
            {
                var uv = Uv;
                const float Half = 0.5f / SheetSize;
                return new Vector2(
                    Mathf.Clamp(uv.x + u * uv.width, uv.xMin + Half, uv.xMax - Half),
                    Mathf.Clamp(uv.y + v * uv.height, uv.yMin + Half, uv.yMax - Half));
            }
        }

        public static readonly Cell Wall = new Cell(8, 8, 1750, 584);
        public static readonly Cell Livery = new Cell(8, 600, 1152, 274);
        public static readonly Cell TrailerSide = new Cell(8, 882, 1152, 274);
        public static readonly Cell TrailerRoof = new Cell(8, 1164, 1152, 240);
        public static readonly Cell CabSide = new Cell(1176, 600, 317, 322);
        public static readonly Cell CabFront = new Cell(1501, 600, 250, 322);
        public static readonly Cell CabTop = new Cell(1759, 600, 250, 317);
        public static readonly Cell CabBack = new Cell(1176, 930, 250, 322);
        public static readonly Cell TrailerRear = new Cell(1434, 930, 240, 274);
        public static readonly Cell TrailerFront = new Cell(1682, 930, 240, 274);
        public static readonly Cell Wheel = new Cell(1434, 1212, 128, 128);
        public static readonly Cell DockFront = new Cell(8, 1412, 384, 116);
        public static readonly Cell DockTop = new Cell(400, 1412, 288, 288);
        public static readonly Cell Door = new Cell(1068, 1412, 256, 256);
        public static readonly Cell Canopy = new Cell(696, 1412, 364, 120);
        public static readonly Cell Roof = new Cell(8, 1716, 1100, 324);
        public static readonly Cell Skylight = new Cell(1176, 1260, 250, 40);
        public static readonly Cell RoofUnit = new Cell(1576, 1268, 128, 128);
        public static readonly Cell Wood = new Cell(1176, 1308, 250, 40);
        public static readonly Cell Carton = new Cell(1340, 1548, 144, 144);
        public static readonly Cell CartonTop = new Cell(1492, 1548, 144, 144);
        public static readonly Cell Load = new Cell(1644, 1548, 228, 144);
        public static readonly Cell LoadTop = new Cell(1880, 1548, 144, 144);
        public static readonly Cell LiftSide = new Cell(1542, 1924, 196, 116);
        public static readonly Cell LiftFront = new Cell(1712, 1268, 128, 128);
        public static readonly Cell SmallWheel = new Cell(1748, 1412, 128, 128);
        public static readonly Cell Vest = new Cell(1884, 1412, 128, 128);
        public static readonly Cell Curtain = new Cell(1116, 1716, 924, 200);
        public static readonly Cell VanSide = new Cell(1116, 1924, 300, 116);
        public static readonly Cell VanFront = new Cell(1424, 1924, 110, 116);
        public static readonly Cell SteelBox = new Cell(8, 1536, 384, 164);
        public static readonly Cell ColdPanel = new Cell(1746, 1924, 294, 116);

        /// <summary>
        /// The truck's rims, all the same size on the sheet: every face of a wheel lies inside its rim's picture, so a wheel
        /// takes other rims by moving its texture (<see cref="FacilityTruckLook.RimOffset"/>). The first is the truck's own.
        /// </summary>
        public static readonly Cell[] Rims = { Wheel, new Cell(1476, 1412, 128, 128), new Cell(1612, 1412, 128, 128) };

        /// <summary>The plain colours on the sheet, for small parts without a picture of their own.</summary>
        public static readonly Cell Steel = Swatch(0);
        public static readonly Cell Dark = Swatch(1);
        public static readonly Cell Rubber = Swatch(2);
        public static readonly Cell Tail = Swatch(3);
        public static readonly Cell White = Swatch(4);
        public static readonly Cell Navy = Swatch(7);
        public static readonly Cell Cap = Swatch(8);
        public static readonly Cell Skin = Swatch(9);
        public static readonly Cell Yellow = Swatch(10);

        static Cell Swatch(int index) => new Cell(1576 + index * 40 + 8, 1220, 24, 24);

        public static IEnumerable<Cell> Cells
        {
            get
            {
                yield return Wall;
                yield return Livery;
                yield return TrailerSide;
                yield return TrailerRoof;
                yield return CabSide;
                yield return CabFront;
                yield return CabTop;
                yield return CabBack;
                yield return TrailerRear;
                yield return TrailerFront;
                foreach (var rim in Rims)
                    yield return rim;
                yield return DockFront;
                yield return DockTop;
                yield return Door;
                yield return Canopy;
                yield return Roof;
                yield return Skylight;
                yield return RoofUnit;
                yield return Wood;
                yield return Carton;
                yield return CartonTop;
                yield return Load;
                yield return LoadTop;
                yield return LiftSide;
                yield return LiftFront;
                yield return SmallWheel;
                yield return Vest;
                yield return Curtain;
                yield return VanSide;
                yield return VanFront;
                yield return SteelBox;
                yield return ColdPanel;
                yield return Steel;
                yield return Dark;
                yield return Rubber;
                yield return Tail;
                yield return White;
                yield return Navy;
                yield return Cap;
                yield return Skin;
                yield return Yellow;
            }
        }

        /// <summary>The yard's concrete and the road's asphalt, tiling, and the two tracks a truck's wheels leave; drawn by the same script.</summary>
        public const string ConcretePath = "Assets/Game/Facility/Models/FacilityConcrete.png";
        public const string AsphaltPath = "Assets/Game/Facility/Models/FacilityAsphalt.png";
        public const string TyreMarkPath = "Assets/Game/Facility/Models/FacilityTyreMark.png";

        /// <summary>How bright the ground pictures are on average: a ground's colour is divided by it.</summary>
        public const float ConcreteMean = 0.852f;
        public const float AsphaltMean = 0.863f;

        /// <summary>Keeps the import settings of the sheet and of the grounds: clamped or repeating, mipmaps, full size, compressed, not readable.</summary>
        public static void EnsureImport()
        {
            EnsureImport(SheetPath, SheetSize, TextureWrapMode.Clamp, TextureImporterAlphaSource.None);
            EnsureImport(ConcretePath, 512, TextureWrapMode.Repeat, TextureImporterAlphaSource.None);
            EnsureImport(AsphaltPath, 512, TextureWrapMode.Repeat, TextureImporterAlphaSource.None);
            EnsureImport(TyreMarkPath, 128, TextureWrapMode.Repeat, TextureImporterAlphaSource.FromInput);
        }

        static void EnsureImport(string path, int size, TextureWrapMode wrap, TextureImporterAlphaSource alpha)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                throw new InvalidOperationException("The painted picture " + path + " is missing; draw it with tools/tesis-boya/boya.py.");
            if (importer.textureType == TextureImporterType.Default && importer.wrapMode == wrap && importer.mipmapEnabled && importer.alphaSource == alpha
                && !importer.isReadable && importer.maxTextureSize == size && importer.npotScale == TextureImporterNPOTScale.None)
                return;
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = alpha;
            importer.alphaIsTransparency = alpha == TextureImporterAlphaSource.FromInput;
            importer.wrapMode = wrap;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.isReadable = false;
            importer.maxTextureSize = size;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        // What the truck's pictures cover, metres in the model's space: boya.py draws to the same lines.
        const float CabHalfWidth = 1.3f;
        const float CabBottom = 0.4f;
        const float CabTopY = 3.75f;
        const float CabFrontZ = -1.25f;
        const float CabRearZ = 2.05f;
        public const float TrailerHalfLength = 6f;
        public const float TrailerBottom = 1.15f;
        public const float TrailerTop = 4f;
        const float TrailerHalfWidth = 1.25f;

        /// <summary>The wall picture: 24.3 m of it, from the ground band up, 8.1 m.</summary>
        const float WallLength = 24.3f;
        const float WallBottom = 0.45f;
        const float WallHeight = 8.1f;

        // Scenery that is no model slot, by its blueprint's name.
        const string DepotModel = "Depot";
        const string ContainerModel = "Container";
        const string FlatTrailerModel = "FlatTrailer";

        /// <summary>The sheet's material a part of slot <paramref name="slot"/> wears instead of its flat one, or null when it keeps that.</summary>
        public static string MaterialOf(string slot, in FacilityModelPart part)
        {
            switch (slot)
            {
                case FacilityModelKit.TruckCab:
                    if (part.Material == FacilityModelBlueprints.Lamp)
                        return null;
                    return part.Material == FacilityModelBlueprints.Cab || IsBumper(part) || IsSkirt(part) ? CabTint : Plain;
                case FacilityModelKit.Trailer:
                    return part.Material == FacilityModelBlueprints.TrailerPaint ? TrailerTint : Plain;
                case FacilityModelKit.CurtainTrailer:
                    return part.Material == FacilityModelBlueprints.TrailerPaint ? TrailerTint : Plain;
                case FacilityModelKit.Van:
                    return part.Material == FacilityModelBlueprints.Lamp ? null : part.Material == FacilityModelBlueprints.Cab ? CabTint : Plain;
                case FacilityModelKit.Forklift:
                    return part.Material == FacilityModelBlueprints.Lamp ? null : Plain;
                case FacilityModelKit.Pallet:
                    return Plain;
                case FacilityModelKit.WarehouseBase:
                case FacilityModelKit.Wing:
                    return part.Material == FacilityModelBlueprints.Wall || part.Material == FacilityModelBlueprints.Roof || part.Material == FacilityModelBlueprints.Wood
                        || part.Material == FacilityModelBlueprints.Cargo || IsSkylight(part) || IsRoofUnit(part) ? Plain : null;
                case FacilityModelKit.Booth:
                    return part.Material == FacilityModelBlueprints.Wall || part.Material == FacilityModelBlueprints.Roof ? Plain : null;
                case FacilityModelKit.RampDoor:
                    return part.Material == FacilityModelBlueprints.RollDoor ? DoorTint : null;
                case DepotModel:
                    return part.Material == FacilityModelBlueprints.Window ? null : part.Material == FacilityModelBlueprints.Roof ? DepotRoofTint : DepotWallTint;
                case ContainerModel:
                    return part.Material == FacilityModelBlueprints.Cab ? BoxTint : null;
                case FlatTrailerModel:
                    return part.Shape == FacilityModelShape.Cylinder ? Plain : part.Material == FacilityModelBlueprints.Wood ? BoxTint : null;
                default:
                    return null;
            }
        }

        /// <summary>Where on the sheet a point of a painted part lies: <paramref name="point"/> and the face's <paramref name="normal"/> in model space.</summary>
        public static Vector2 UvOf(string slot, in FacilityModelPart part, Vector3 point, Vector3 normal)
        {
            switch (slot)
            {
                case FacilityModelKit.TruckCab:
                    if (part.Shape == FacilityModelShape.Cylinder)
                        return WheelUv(Wheel, part, point, normal);
                    // The glass and the grille stand out a little: their thin edges are dark, only their faces carry the picture.
                    var edge = part.Material == FacilityModelBlueprints.Glass && (part.Size.x > 1f ? normal.z > -0.3f : Mathf.Abs(normal.x) < 0.7f)
                        || (IsGrille(part) && normal.z > -0.3f);
                    return edge ? Dark.At(0.5f, 0.5f) : HasCabPicture(part) ? CabUv(point, normal) : SwatchOf(part).At(0.5f, 0.5f);
                case FacilityModelKit.Trailer:
                    if (part.Shape == FacilityModelShape.Cylinder)
                        return WheelUv(Wheel, part, point, normal);
                    return part.Bounds.max.y > TrailerBottom + 0.05f && part.Material != FacilityModelBlueprints.Rubber
                        ? TrailerUv(point, normal)
                        : SwatchOf(part).At(0.5f, 0.5f);
                case FacilityModelKit.CurtainTrailer:
                    return part.Shape == FacilityModelShape.Cylinder ? WheelUv(Wheel, part, point, normal) : CurtainUv(part, point, normal);
                case FacilityModelKit.Van:
                    return part.Shape == FacilityModelShape.Cylinder ? WheelUv(SmallWheel, part, point, normal) : VanUv(part, point, normal);
                case FacilityModelKit.Forklift:
                    return part.Shape == FacilityModelShape.Cylinder ? WheelUv(SmallWheel, part, point, normal) : LiftUv(part, point, normal);
                case FacilityModelKit.Pallet:
                    return part.Material == FacilityModelBlueprints.Wood ? WoodUv(part, point, normal) : LoadUv(point, normal);
                case FacilityModelKit.RampDoor:
                    return Door.At(point.x + 0.5f, point.y + 0.5f);
                case FlatTrailerModel:
                    return part.Shape == FacilityModelShape.Cylinder ? WheelUv(Wheel, part, point, normal) : WoodUv(part, point, normal);
                case ContainerModel:
                    return BoxUv(part, point, normal);
                default:
                    return BuildingUv(slot != DepotModel, part, point, normal);
            }
        }

        /// <summary>A ramp's canopy (<paramref name="box"/>, one metre square): the roof's sheet on its top, its dark edge round it.</summary>
        public static Mesh CanopyBox(Mesh box)
        {
            var vertices = box.vertices;
            var normals = box.normals;
            var uv = new Vector2[vertices.Length];
            for (var i = 0; i < uv.Length; i++)
            {
                var p = vertices[i];
                uv[i] = normals[i].y > 0.5f ? Canopy.At(p.x + 0.5f, p.z + 0.5f) : Canopy.At(Mathf.Abs(normals[i].x) > 0.5f ? p.z + 0.5f : p.x + 0.5f, (p.y + 0.5f) * 0.1f);
            }

            box.uv = uv;
            return box;
        }

        /// <summary>The dock's block (<paramref name="box"/>, one metre square) with its yard side and its floor on their pictures.</summary>
        public static Mesh Dock(Mesh box)
        {
            var vertices = box.vertices;
            var normals = box.normals;
            var uv = new Vector2[vertices.Length];
            for (var i = 0; i < uv.Length; i++)
            {
                var p = vertices[i];
                // The sides show the bare concrete beside the loading bridge.
                uv[i] = normals[i].y > 0.5f ? DockTop.At(p.x + 0.5f, p.z + 0.5f)
                    : normals[i].z < -0.5f ? DockFront.At(p.x + 0.5f, p.y + 0.5f)
                    : DockTop.At(p.z + 0.5f, (p.y + 0.5f) * 0.3f);
            }

            box.uv = uv;
            return box;
        }

        static bool IsBumper(in FacilityModelPart part) => part.Material == FacilityModelBlueprints.Rubber && part.Size.x > 2f;

        static bool IsSkirt(in FacilityModelPart part) => part.Shape == FacilityModelShape.Box && part.Material == FacilityModelBlueprints.Machine && Mathf.Abs(part.Center.x) > 1f && part.Center.y < 0.8f && part.Center.z < 1f;

        static bool IsTank(in FacilityModelPart part) => part.Material == FacilityModelBlueprints.Machine && part.Center.x < -0.9f && part.Center.y < 0.8f && part.Center.z > 1.2f;

        static bool IsGrille(in FacilityModelPart part) => part.Material == FacilityModelBlueprints.Machine && part.Bounds.max.z < -1f;

        static bool HasCabPicture(in FacilityModelPart part)
        {
            return part.Material == FacilityModelBlueprints.Cab || part.Material == FacilityModelBlueprints.Glass
                || IsBumper(part) || IsSkirt(part) || IsTank(part) || IsGrille(part);
        }

        static Cell SwatchOf(in FacilityModelPart part)
        {
            switch (part.Material)
            {
                case FacilityModelBlueprints.Rubber: return Rubber;
                case FacilityModelBlueprints.TailLamp: return Tail;
                case FacilityModelBlueprints.Glass: return Dark;
                default: return Steel;
            }
        }

        static Vector2 CabUv(Vector3 p, Vector3 n)
        {
            var up = (p.y - CabBottom) / (CabTopY - CabBottom);
            var across = (p.x + CabHalfWidth) / (2f * CabHalfWidth);
            if (Mathf.Abs(n.x) > 0.7f)
                return CabSide.At((p.z - CabFrontZ) / (CabRearZ - CabFrontZ), up);
            // A raked face counts as the front: the camera looks at it from the yard's side.
            if (n.z < -0.3f)
                return CabFront.At(across, up);
            return n.y > 0.5f ? CabTop.At(across, (p.z - CabFrontZ) / (CabRearZ - CabFrontZ)) : CabBack.At(across, up);
        }

        static Vector2 TrailerUv(Vector3 p, Vector3 n)
        {
            var up = (p.y - TrailerBottom) / (TrailerTop - TrailerBottom);
            var along = (p.z + TrailerHalfLength) / (2f * TrailerHalfLength);
            var across = (p.x + TrailerHalfWidth) / (2f * TrailerHalfWidth);
            if (Mathf.Abs(n.x) > 0.7f)
                return TrailerSide.At(along, up);
            if (Mathf.Abs(n.y) > 0.7f)
                return TrailerRoof.At(along, across);
            return n.z > 0f ? TrailerRear.At(1f - across, up) : TrailerFront.At(across, up);
        }

        /// <summary>
        /// A wheel: its faces show the whole picture, its tread the tyre's own colour from the picture's corner. Nothing of it
        /// leaves the picture, so the truck's wheels can take other rims (<see cref="Rims"/>).
        /// </summary>
        static Vector2 WheelUv(in Cell wheel, in FacilityModelPart part, Vector3 p, Vector3 n)
        {
            if (Mathf.Abs(n.x) < 0.7f)
                return wheel.At(0.04f, 0.04f);
            return wheel.At(0.5f + (p.z - part.Center.z) / part.Size.z, 0.5f + (p.y - part.Center.y) / part.Size.y);
        }

        static Vector2 WallUv(Vector3 p, Vector3 n)
        {
            var along = Mathf.Abs(n.x) > Mathf.Abs(n.z) ? p.z : p.x;
            return Wall.At(0.5f + along / WallLength, (p.y - WallBottom) / WallHeight);
        }

        /// <summary>A part's own box, 0..1 along each axis.</summary>
        static Vector3 In(in FacilityModelPart part, Vector3 p)
        {
            var box = part.Bounds;
            return new Vector3((p.x - box.min.x) / box.size.x, (p.y - box.min.y) / box.size.y, (p.z - box.min.z) / box.size.z);
        }

        /// <summary>A side face of a part's box on the whole of <paramref name="side"/>, its top on the whole of <paramref name="top"/>.</summary>
        static Vector2 WholeUv(in Cell side, in Cell top, in FacilityModelPart part, Vector3 p, Vector3 n)
        {
            var at = In(part, p);
            return Mathf.Abs(n.y) > 0.5f ? top.At(at.x, at.z) : side.At(Mathf.Abs(n.x) > 0.5f ? at.z : at.x, at.y);
        }

        static Vector2 WoodUv(in FacilityModelPart part, Vector3 p, Vector3 n)
        {
            // The grain runs along the board.
            var at = In(part, p);
            var along = part.Bounds.size.z > part.Bounds.size.x ? at.z : at.x;
            var across = Mathf.Abs(n.y) > 0.5f ? (part.Bounds.size.z > part.Bounds.size.x ? at.x : at.z) : at.y;
            return Wood.At(along, 0.2f + across * 0.6f);
        }

        static bool IsSkylight(in FacilityModelPart part) => part.Material == FacilityModelBlueprints.Glass && part.Size.y < 0.1f;

        static bool IsRoofUnit(in FacilityModelPart part) => part.Material == FacilityModelBlueprints.Machine && Mathf.Abs(part.Size.x - 1.6f) < 0.01f && Mathf.Abs(part.Size.z - 1.2f) < 0.01f;

        /// <summary>Our own buildings, the gate booth and the neighbours' depots.</summary>
        static Vector2 BuildingUv(bool own, in FacilityModelPart part, Vector3 p, Vector3 n)
        {
            switch (part.Material)
            {
                case FacilityModelBlueprints.Roof:
                    return part.Shape == FacilityModelShape.Gable ? RoofUv(own, part, p, n) : WholeUv(Canopy, Canopy, part, p, n);
                case FacilityModelBlueprints.Wood:
                    return WoodUv(part, p, n);
                case FacilityModelBlueprints.Cargo:
                    return WholeUv(Carton, CartonTop, part, p, n);
                case FacilityModelBlueprints.Machine:
                    return UnitUv(part, p, n);
                case FacilityModelBlueprints.Glass:
                    var at = In(part, p);
                    return n.y > 0.5f ? (part.Size.x > part.Size.z ? Skylight.At(at.x, at.z) : Skylight.At(at.z, at.x)) : Dark.At(0.5f, 0.5f);
                case FacilityModelBlueprints.Dark:
                    return WholeUv(Door, Door, part, p, n);
                default:
                    // A neighbour's roof units stand in its walls' paint.
                    return part.Size.x < 2f && part.Size.z < 2f ? UnitUv(part, p, n) : WallUv(p, n);
            }
        }

        /// <summary>A roof unit: the fan on top, ribbed sheet round it.</summary>
        static Vector2 UnitUv(in FacilityModelPart part, Vector3 p, Vector3 n)
        {
            var at = In(part, p);
            return Mathf.Abs(n.y) > 0.5f ? RoofUnit.At(at.x, at.z) : SteelBox.At(0.1f + 0.14f * (Mathf.Abs(n.x) > 0.5f ? at.z : at.x), at.y);
        }

        /// <summary>A gable: each slope takes the roof's picture from the eaves (its foot) to the ridge; the gable ends are the wall's sheets, a neighbour's its roof's.</summary>
        static Vector2 RoofUv(bool own, in FacilityModelPart part, Vector3 p, Vector3 n)
        {
            var box = part.Bounds;
            var alongX = Mathf.Abs(Mathf.DeltaAngle(part.Yaw, 0f)) > 45f;
            var across = alongX ? (p.z - box.center.z) / box.extents.z : (p.x - box.center.x) / box.extents.x;
            if (n.y < 0.5f && own)
                return Wall.At(0.5f + (alongX ? p.z : p.x) / WallLength, 0.72f + 0.2f * (p.y - box.min.y) / box.size.y);
            if (n.y < 0.5f)
                return Canopy.At(0.5f + across * 0.5f, (p.y - box.min.y) / box.size.y);
            var along = alongX ? p.x - box.center.x : p.z - box.center.z;
            return Roof.At(0.5f + along / RoofLength, 1f - Mathf.Abs(across));
        }

        /// <summary>The roof's picture is this long, metres.</summary>
        const float RoofLength = 24.6f;

        static Vector2 CurtainUv(in FacilityModelPart part, Vector3 p, Vector3 n)
        {
            var box = part.Bounds;
            if (part.Material == FacilityModelBlueprints.TrailerPaint)
                return Mathf.Abs(n.x) > 0.7f ? Curtain.At((p.z - box.min.z) / box.size.z, (p.y - box.min.y) / box.size.y) : TrailerUv(p, n);
            // The roof's top, the doors and the bulkhead are the box trailer's pictures; rails and chassis are plain.
            if (n.y > 0.5f && box.min.y > 3.8f || Mathf.Abs(n.z) > 0.5f && box.size.y > 2f)
                return TrailerUv(p, n);
            return SwatchOf(part).At(0.5f, 0.5f);
        }

        static Vector2 VanUv(in FacilityModelPart part, Vector3 p, Vector3 n)
        {
            const float Bottom = 0.32f;
            const float Height = 2.18f;
            if (part.Material == FacilityModelBlueprints.Cab)
            {
                if (Mathf.Abs(n.x) > 0.7f)
                    return VanSide.At((p.z + 2.8f) / 5.66f, (p.y - Bottom) / Height);
                return Mathf.Abs(n.z) > 0.7f ? VanFront.At((p.x + 1.05f) / 2.1f, (p.y - Bottom) / Height) : White.At(0.5f, 0.5f);
            }

            if (part.Material != FacilityModelBlueprints.Glass || n.z > -0.3f)
                return SwatchOf(part).At(0.5f, 0.5f);
            // The windshield is the truck's, sun visor and all.
            var at = In(part, p);
            return CabUv(new Vector3(Mathf.Lerp(-1.1f, 1.1f, at.x), Mathf.Lerp(2.32f, 3.26f, at.y), 0f), Vector3.back);
        }

        static Vector2 LiftUv(in FacilityModelPart part, Vector3 p, Vector3 n)
        {
            switch (part.Material)
            {
                case FacilityModelBlueprints.Vest:
                    return WholeUv(Vest, Vest, part, p, n);
                case FacilityModelBlueprints.Workwear:
                    return Navy.At(0.5f, 0.5f);
                case FacilityModelBlueprints.Skin:
                    return Skin.At(0.5f, 0.5f);
                case FacilityModelBlueprints.TailLamp:
                    return Cap.At(0.5f, 0.5f);
            }

            // The body and the counterweight behind it; the guard's thin posts and its roof stay dark.
            var body = part.Material == FacilityModelBlueprints.Safety || part.Material == FacilityModelBlueprints.Dark && part.Size.x > 1f && part.Size.y > 0.5f;
            if (!body)
                return part.Material == FacilityModelBlueprints.Machine ? Steel.At(0.5f, 0.5f) : part.Material == FacilityModelBlueprints.Rubber ? Rubber.At(0.5f, 0.5f) : Dark.At(0.5f, 0.5f);
            if (Mathf.Abs(n.x) > 0.7f)
                return LiftSide.At((1.3f - p.z) / 1.58f, (p.y - 0.25f) / 0.9f);
            return n.y > 0.5f ? Yellow.At(0.5f, 0.5f) : LiftFront.At((p.x + 0.6f) / 1.2f, (p.y - 0.25f) / 0.9f);
        }

        /// <summary>A pallet's whole load is one picture, whatever block a face belongs to.</summary>
        static Vector2 LoadUv(Vector3 p, Vector3 n)
        {
            var half = FacilityModelKit.PalletSize.x * 0.5f;
            var across = 0.5f + p.x / (2f * half);
            var deep = 0.5f + p.z / (2f * half);
            if (Mathf.Abs(n.y) > 0.5f)
                return LoadTop.At(across, deep);
            return Load.At(Mathf.Abs(n.x) > 0.5f ? 1f - deep : across, (p.y - 0.14f) / (FacilityModelKit.PalletHeight - 0.14f));
        }

        static Vector2 BoxUv(in FacilityModelPart part, Vector3 p, Vector3 n)
        {
            var at = In(part, p);
            if (Mathf.Abs(n.x) > 0.5f)
                return SteelBox.At(at.z * 0.4f, at.y);
            return SteelBox.At(at.x, Mathf.Abs(n.y) > 0.5f ? 0.15f + at.z * 0.7f : at.y);
        }
    }
}
