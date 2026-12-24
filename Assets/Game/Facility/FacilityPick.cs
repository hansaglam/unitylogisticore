using System;
using LogistiCore.Backend;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>What a tap on the facility scene can ask about.</summary>
    public enum FacilityPickKind
    {
        None = 0,

        /// <summary>A ramp in use: its door, its bay and the truck on it.</summary>
        Ramp = 1,

        /// <summary>The painted place of a ramp still to be built, or its construction site.</summary>
        RampPlace = 2,

        /// <summary>The warehouse with its wings and, once built, its cold room.</summary>
        Building = 3
    }

    /// <summary>One tapped thing. <see cref="Slot"/> is the dock slot, 1..5; 0 for the building.</summary>
    public readonly struct FacilityPick : IEquatable<FacilityPick>
    {
        public readonly FacilityPickKind Kind;
        public readonly int Slot;

        public FacilityPick(FacilityPickKind kind, int slot)
        {
            Kind = kind;
            Slot = slot;
        }

        public bool Equals(FacilityPick other) => Kind == other.Kind && Slot == other.Slot;
        public override bool Equals(object other) => other is FacilityPick pick && Equals(pick);
        public override int GetHashCode() => ((int)Kind * 31) + Slot;
        public override string ToString() => Kind + " " + Slot;
    }

    /// <summary>What stands on the plot now, as far as a tap needs to know it.</summary>
    public struct FacilityPickScene
    {
        public FacilityPlotLayout Layout;

        /// <summary>Ramps in use, 2..5: dock slots 1..Ramps are ramps, the others places.</summary>
        public int Ramps;

        /// <summary>Bit i: a truck stands on (or backs onto) dock slot i + 1.</summary>
        public int Trucks;

        /// <summary>The dock slot under construction; 0 for none.</summary>
        public int SiteSlot;
        public bool ColdRoom;
    }

    /// <summary>
    /// Finds what a tap on the facility scene means. The scene has no colliders: the things are boxes on the plot's cells
    /// (<see cref="FacilityV3Layout"/>), and the first box the tap's ray meets is the answer. Before that, each dock slot
    /// answers in a circle one touch target wide (44 pt) around the middle of its bay, so a ramp is as easy to hit when
    /// the camera is far; where circles meet, the nearer one answers. Presentation only and nothing here allocates.
    /// </summary>
    public static class FacilityPicker
    {
        /// <summary>A trailer's height; an empty bay is only its floor.</summary>
        const float TruckHeight = 4f;
        const float FloorHeight = 0.1f;

        /// <summary>From the dock floor up to over the door's shelter.</summary>
        const float DoorTop = FacilityStructureModels.DoorHeight + 1f;

        /// <param name="pointPixels">Screen pixels per design point.</param>
        public static FacilityPick At(Camera camera, Vector2 screen, float width, float height, float pointPixels, in FacilityPickScene scene)
        {
            if (camera == null || width < 1f || height < 1f)
                return default;

            var reach = UiMetrics.MinTouch * 0.5f * pointPixels;
            var nearest = reach * reach;
            var slot = 0;
            for (var s = 1; s <= FacilityV3Layout.MaxRamps; s++)
            {
                var middle = FacilityHud.Project(camera, BayMiddle(scene.Layout, s), width, height);
                var distance = ((Vector2)middle - screen).sqrMagnitude;
                if (middle.z <= 0f || distance > nearest)
                    continue;
                nearest = distance;
                slot = s;
            }

            if (slot > 0)
                return Dock(slot, scene);

            var ray = camera.ViewportPointToRay(new Vector3(screen.x / width, screen.y / height, 0f));
            var first = float.MaxValue;
            var found = default(FacilityPick);
            for (var s = 1; s <= FacilityV3Layout.MaxRamps; s++)
            {
                var column = Column(s);
                if (s <= scene.Ramps)
                {
                    var truck = (scene.Trucks & (1 << (s - 1))) != 0;
                    Meet(ray, Box(scene.Layout, column.X, FacilityV3Layout.Ramp(s).Y, column.W, 2, DoorTop), Dock(s, scene), ref first, ref found);
                    Meet(ray, Box(scene.Layout, column.X, FacilityV3Layout.Bay(s).Y, column.W, 8, truck ? TruckHeight : FloorHeight), Dock(s, scene), ref first, ref found);
                }
                else
                {
                    var site = s == scene.SiteSlot ? FacilityStructureModels.ScaffoldHeight : FloorHeight;
                    Meet(ray, Box(scene.Layout, column.X, column.Y, column.W, column.H, site), Dock(s, scene), ref first, ref found);
                }
            }

            var building = new FacilityPick(FacilityPickKind.Building, 0);
            var house = FacilityV3Layout.Building;
            Meet(ray, Box(scene.Layout, house.X, house.Y, house.W, house.H, FacilityStructureModels.WarehouseHeight), building, ref first, ref found);
            for (var s = FacilityV3Layout.FixedRamps + 1; s <= scene.Ramps; s++)
            {
                if (FacilityV3Layout.TryGetWing(s, out var wing))
                    Meet(ray, Box(scene.Layout, wing.X, wing.Y, wing.W, wing.H, FacilityStructureModels.WingHeight), building, ref first, ref found);
            }

            if (scene.ColdRoom)
            {
                var cold = FacilityV3Layout.ColdRoomSlot;
                Meet(ray, Box(scene.Layout, cold.X, cold.Y, cold.W, cold.H, FacilityStructureModels.ColdRoomHeight), building, ref first, ref found);
            }

            return found;
        }

        /// <summary>The middle of dock slot <paramref name="slot"/>'s bay on the ground.</summary>
        public static Vector3 BayMiddle(FacilityPlotLayout layout, int slot)
        {
            return layout.RectCenter(FacilityV3Layout.Bay(slot));
        }

        static FacilityPick Dock(int slot, in FacilityPickScene scene)
        {
            return new FacilityPick(slot <= scene.Ramps ? FacilityPickKind.Ramp : FacilityPickKind.RampPlace, slot);
        }

        /// <summary>A dock slot's whole strip, one ramp pitch wide: the wing's ground, the ramp and the bay.</summary>
        static ClientFacilityRect Column(int slot)
        {
            var ramp = FacilityV3Layout.Ramp(slot);
            var top = FacilityV3Layout.TryGetWing(slot, out var wing) ? wing.Y : ramp.Y;
            return new ClientFacilityRect(ramp.X - 1, top, FacilityV3Layout.RampPitch, FacilityV3Layout.Bay(slot).YMax - top);
        }

        static Bounds Box(FacilityPlotLayout layout, int x, int y, int w, int h, float height)
        {
            var rect = new ClientFacilityRect(x, y, w, h);
            var size = layout.RectWorldSize(rect);
            size.y = height;
            return new Bounds(layout.RectCenter(rect) + Vector3.up * (height * 0.5f), size);
        }

        static void Meet(Ray ray, Bounds box, FacilityPick pick, ref float first, ref FacilityPick found)
        {
            if (!box.IntersectRay(ray, out var distance) || distance >= first)
                return;
            first = distance;
            found = pick;
        }
    }
}
