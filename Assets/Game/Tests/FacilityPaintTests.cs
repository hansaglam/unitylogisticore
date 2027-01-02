using System.Collections.Generic;
using System.Linq;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The Facility's painted surfaces (2 January 2027, <see cref="FacilityPaint"/>): every picture lies on the sheet beside
    /// the others, the truck's pictures start at its front on both sides, a part painted in a company's colour takes that
    /// colour and another company's truck does not wear our stripes.
    /// </summary>
    public class FacilityPaintTests
    {
        const float Tolerance = 0.0006f;

        static readonly string[] PaintedSlots =
        {
            FacilityModelKit.TruckCab, FacilityModelKit.Trailer, FacilityModelKit.WarehouseBase, FacilityModelKit.Wing, FacilityModelKit.RampDoor,
            FacilityModelKit.Forklift, FacilityModelKit.Pallet, FacilityModelKit.CurtainTrailer, FacilityModelKit.Van, FacilityModelKit.Booth
        };

        /// <summary>The painted models: the slots' and the scenery's (a neighbour's depot, a container, an empty trailer).</summary>
        static IEnumerable<FacilityModelBlueprint> Painted()
        {
            foreach (var slot in PaintedSlots)
                yield return FacilityModelBlueprints.For(slot);
            for (var i = 0; i < FacilitySurroundings.DepotCount; i++)
            {
                var depot = FacilitySurroundings.Depot(i);
                yield return FacilityModelBlueprints.Depot(depot.Size.x, depot.Size.y, depot.Eaves);
            }

            yield return FacilityModelBlueprints.Container();
            yield return FacilityModelBlueprints.FlatTrailer();
        }

        static readonly Vector3[] Sides = { Vector3.left, Vector3.right, Vector3.up, Vector3.back, Vector3.forward };

        [Test]
        public void Pictures_LieOnTheSheet_ApartFromEachOther()
        {
            var cells = FacilityPaint.Cells.ToArray();
            for (var i = 0; i < cells.Length; i++)
            {
                var a = cells[i].Pixels;
                Assert.GreaterOrEqual(a.xMin, 0);
                Assert.GreaterOrEqual(a.yMin, 0);
                Assert.LessOrEqual(a.xMax, FacilityPaint.SheetSize);
                Assert.LessOrEqual(a.yMax, FacilityPaint.SheetSize);
                for (var j = i + 1; j < cells.Length; j++)
                    Assert.IsFalse(a.Overlaps(cells[j].Pixels), "cells " + i + " and " + j);
            }

            var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(FacilityPaint.SheetPath);
            Assert.IsNotNull(sheet);
            Assert.AreEqual(FacilityPaint.SheetSize, sheet.width);
            Assert.AreEqual(FacilityPaint.SheetSize, sheet.height);
            Assert.IsFalse(sheet.isReadable, "no second copy in memory");
            Assert.Greater(sheet.mipmapCount, 1, "calm from afar");
        }

        [Test]
        public void EveryPaintedFace_LandsInsideOnePicture()
        {
            var cells = FacilityPaint.Cells.Select(c => c.Uv).ToArray();
            foreach (var model in Painted())
            {
                var slot = model.Slot;
                Assert.IsTrue(model.Groups.SelectMany(g => g.Parts).Any(p => FacilityPaint.MaterialOf(slot, p) != null), slot + " is painted");
                foreach (var part in model.Groups.SelectMany(g => g.Parts))
                {
                    if (FacilityPaint.MaterialOf(slot, part) == null)
                        continue;
                    var box = part.Bounds;
                    foreach (var side in Sides)
                    {
                        // The face's corners fall into the same picture, so nothing smears across its neighbours.
                        var homes = new HashSet<int>();
                        for (var corner = 0; corner < 8; corner++)
                        {
                            var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                            if (Vector3.Dot(sign, side) < 0f)
                                continue;
                            var uv = FacilityPaint.UvOf(slot, part, box.center + Vector3.Scale(box.extents, sign), side);
                            homes.Add(System.Array.FindIndex(cells, c => c.Contains(uv)));
                        }

                        Assert.AreEqual(1, homes.Count, slot + " " + part.Material + " at " + part.Center + " side " + side);
                        Assert.GreaterOrEqual(homes.First(), 0, slot + " " + part.Material + " at " + part.Center + " side " + side);
                    }
                }
            }
        }

        [Test]
        public void TheTrucksPictures_StartAtItsFront_OnBothSides()
        {
            var body = FacilityModelBlueprints.For(FacilityModelKit.Trailer).Find("Body").Parts[0];
            foreach (var x in new[] { -1.25f, 1.25f })
            {
                var side = new Vector3(Mathf.Sign(x), 0f, 0f);
                var front = FacilityPaint.UvOf(FacilityModelKit.Trailer, body, new Vector3(x, 1.25f, -6f), side);
                var rear = FacilityPaint.UvOf(FacilityModelKit.Trailer, body, new Vector3(x, 3.95f, 5.94f), side);
                Assert.AreEqual(FacilityPaint.TrailerSide.Uv.xMin, front.x, Tolerance);
                Assert.Greater(rear.x, front.x + 0.5f, "the rear is the picture's far end");
                Assert.Greater(rear.y, front.y, "up is up");
            }
        }

        [Test]
        public void OnlyPaintTakesTheCompanysColour_TheGrilleAndTheGlassStayTheirOwn()
        {
            var parts = FacilityModelBlueprints.For(FacilityModelKit.TruckCab).Groups.SelectMany(g => g.Parts).ToArray();
            foreach (var part in parts)
            {
                var wears = FacilityPaint.MaterialOf(FacilityModelKit.TruckCab, part);
                if (part.Material == FacilityModelBlueprints.Lamp)
                    Assert.IsNull(wears, "the headlights keep their light");
                else if (part.Material == FacilityModelBlueprints.Cab)
                    Assert.AreEqual(FacilityPaint.CabTint, wears);
                else if (part.Material == FacilityModelBlueprints.Glass || part.Shape == FacilityModelShape.Cylinder)
                    Assert.AreEqual(FacilityPaint.Plain, wears);
            }
        }

        [Test]
        public void ThePrefabs_KeepTheirPaint_WhenTheyAreMadeAgain()
        {
            foreach (var slot in PaintedSlots)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FacilityModelBuilder.PrefabPath(slot));
                var copy = Object.Instantiate(prefab);
                try
                {
                    foreach (var filter in copy.GetComponentsInChildren<MeshFilter>())
                    {
                        var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                        var mesh = filter.sharedMesh;
                        var uv = mesh.uv;
                        for (var sub = 0; sub < mesh.subMeshCount; sub++)
                        {
                            if (!materials[sub].name.StartsWith("FacilityPaint"))
                                continue;
                            foreach (var index in mesh.GetIndices(sub))
                                Assert.IsTrue(FacilityPaint.Cells.Any(c => c.Uv.Contains(uv[index])), slot + " " + filter.name + " " + uv[index]);
                        }
                    }
                }
                finally
                {
                    Object.DestroyImmediate(copy);
                }
            }
        }

        [Test]
        public void TheGrounds_Repeat_AndKeepTheirColourFromAfar()
        {
            foreach (var (path, mean, size) in new[] { (FacilityPaint.ConcretePath, FacilityPaint.ConcreteMean, 512), (FacilityPaint.AsphaltPath, FacilityPaint.AsphaltMean, 512) })
            {
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.AreEqual(size, texture.width, path);
                Assert.AreEqual(TextureWrapMode.Repeat, texture.wrapMode, path);
                Assert.IsFalse(texture.isReadable, path);
                var drawn = new Texture2D(2, 2);
                drawn.LoadImage(System.IO.File.ReadAllBytes(path));
                Assert.AreEqual(mean, drawn.GetPixels().Average(c => (c.r + c.g + c.b) / 3f), 0.01f, path + ": its brightness is what its colour is divided by");
                Object.DestroyImmediate(drawn);
            }
        }

        // ----- What of the truck can change on its own -----

        [Test]
        public void TheRims_LieOneMoveApart_OnTheSheet()
        {
            Assert.AreEqual(FacilityTruckLook.RimCount, FacilityPaint.Rims.Length);
            for (var i = 0; i < FacilityPaint.Rims.Length; i++)
            {
                var apart = FacilityPaint.Rims[i].Uv.position - FacilityPaint.Rims[0].Uv.position;
                Assert.AreEqual(FacilityPaint.Rims[0].Uv.size, FacilityPaint.Rims[i].Uv.size);
                Assert.AreEqual(apart.x, FacilityTruckLook.RimOffset(i).x, 1e-6f, "rims " + i);
                Assert.AreEqual(apart.y, FacilityTruckLook.RimOffset(i).y, 1e-6f, "rims " + i);
            }
        }

        [Test]
        public void EveryFaceOfATrucksWheel_LiesInItsRimsPicture()
        {
            var rim = FacilityPaint.Rims[0].Uv;
            foreach (var slot in new[] { FacilityModelKit.TruckCab, FacilityModelKit.Trailer })
            {
                var copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(FacilityModelBuilder.PrefabPath(slot)));
                try
                {
                    var wheels = copy.GetComponentsInChildren<MeshFilter>().Where(f => f.name.StartsWith("Wheel")).ToArray();
                    Assert.AreEqual(4, wheels.Length, slot);
                    foreach (var wheel in wheels)
                    {
                        Assert.AreEqual(1, wheel.sharedMesh.subMeshCount, slot + " " + wheel.name + ": one piece, one material");
                        foreach (var uv in wheel.sharedMesh.uv)
                            Assert.IsTrue(rim.Contains(uv), slot + " " + wheel.name + " " + uv);
                    }
                }
                finally
                {
                    Object.DestroyImmediate(copy);
                }
            }
        }

        [Test]
        public void TheSpots_LieOnTheCabsSkin_InsideItsFootprint()
        {
            var cab = new Bounds(FacilityModelKit.CabCenter, FacilityModelKit.CabSize);
            cab.Expand(0.1f);
            foreach (FacilityTruckSpot spot in System.Enum.GetValues(typeof(FacilityTruckSpot)))
                Assert.IsTrue(cab.Contains(FacilityTruckLook.Spot(spot)), spot + " " + FacilityTruckLook.Spot(spot));
            Assert.AreEqual(-FacilityTruckLook.Spot(FacilityTruckSpot.SideLeft).x, FacilityTruckLook.Spot(FacilityTruckSpot.SideRight).x);
        }

        [Test]
        public void ATruck_TakesOtherRims_Lights_AndParts_WithoutANewMaterial()
        {
            var scene = AssetDatabase.LoadAssetAtPath<GameObject>(FacilityModelBuilder.PrefabPath(FacilityModelKit.TruckCab));
            var root = new GameObject("Truck");
            var truck = root.AddComponent<FacilityTruckView>();
            try
            {
                var cab = Object.Instantiate(scene, root.transform);
                var view = new SerializedObject(truck);
                view.FindProperty("cab").objectReferenceValue = cab.transform;
                view.ApplyModifiedPropertiesWithoutUndo();
                var wheel = cab.GetComponentsInChildren<Renderer>().First(r => r.name.StartsWith("Wheel"));
                var material = wheel.sharedMaterial;
                var block = new MaterialPropertyBlock();

                truck.SetRims(2);
                wheel.GetPropertyBlock(block);
                var moved = block.GetVector("_BaseMap_ST");
                Assert.AreEqual(FacilityTruckLook.RimOffset(2).x, moved.z, 1e-6f);
                Assert.AreEqual(FacilityTruckLook.RimOffset(2).y, moved.w, 1e-6f);
                truck.SetRims(0);
                Assert.IsFalse(wheel.HasPropertyBlock(), "its own rims again");
                Assert.AreSame(material, wheel.sharedMaterial);

                truck.ShowHeadlights(false, 0f, true);
                Assert.AreEqual(0f, truck.Headlights);
                truck.ShowHeadlights(true, FacilityTruckView.HeadlightSeconds * 0.5f, false);
                Assert.AreEqual(0.5f, truck.Headlights, 1e-4f, "they come on softly");
                truck.ShowHeadlights(true, 1f, false);
                Assert.AreEqual(1f, truck.Headlights);

                var spot = truck.Spot(FacilityTruckSpot.RoofLights);
                Assert.AreSame(cab.transform, spot.parent, "it moves with the cab");
                Assert.AreSame(spot, truck.Spot(FacilityTruckSpot.RoofLights), "made once");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OurTruckInAnotherColour_KeepsItsStripes()
        {
            var root = new GameObject("Truck");
            var truck = root.AddComponent<FacilityTruckView>();
            var paint = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) { name = FacilityTruckView.PaintedCabMaterial };
            try
            {
                var cab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cab.transform.SetParent(root.transform, false);
                cab.GetComponent<Renderer>().sharedMaterial = paint;
                var stripes = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<MeshRenderer>();
                stripes.transform.SetParent(root.transform, false);
                var view = new SerializedObject(truck);
                view.FindProperty("cab").objectReferenceValue = cab.transform;
                var slots = view.FindProperty("liveryRenderers");
                slots.arraySize = 1;
                slots.GetArrayElementAtIndex(0).objectReferenceValue = stripes;
                view.ApplyModifiedPropertiesWithoutUndo();

                truck.SetCabPaint(Color.cyan, ownStripes: true);
                Assert.IsTrue(truck.CabPainted);
                Assert.IsTrue(stripes.enabled);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(paint);
            }
        }

        [Test]
        public void AVisitor_WearsItsOwnColour_AndNotOurStripes()
        {
            var truck = new GameObject("Truck").AddComponent<FacilityTruckView>();
            var paint = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")) { name = FacilityTruckView.PaintedCabMaterial };
            try
            {
                var cab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cab.transform.SetParent(truck.transform, false);
                cab.GetComponent<Renderer>().sharedMaterial = paint;
                var stripes = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<MeshRenderer>();
                stripes.transform.SetParent(truck.transform, false);
                var view = new SerializedObject(truck);
                view.FindProperty("cab").objectReferenceValue = cab.transform;
                var slots = view.FindProperty("liveryRenderers");
                slots.arraySize = 1;
                slots.GetArrayElementAtIndex(0).objectReferenceValue = stripes;
                view.ApplyModifiedPropertiesWithoutUndo();

                truck.SetCabPaint(Color.green);
                Assert.IsTrue(truck.CabPainted);
                Assert.IsFalse(stripes.enabled, "another company's trailer is plain");
                truck.ClearCabPaint();
                Assert.IsFalse(truck.CabPainted);
                Assert.IsTrue(stripes.enabled, "our own again");
            }
            finally
            {
                Object.DestroyImmediate(truck.gameObject);
                Object.DestroyImmediate(paint);
            }
        }
    }
}
