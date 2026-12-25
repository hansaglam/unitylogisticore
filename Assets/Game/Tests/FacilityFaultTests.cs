using System.Collections.Generic;
using System.Linq;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The two faults among the facility moments (25 December): the jammed dock door and the smoking forklift, the marks'
    /// points, the company's name on the building, and the scene's meshes that live in one asset file.
    /// </summary>
    public sealed class FacilityFaultTests
    {
        readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (var i = _made.Count - 1; i >= 0; i--)
            {
                if (_made[i] != null)
                    Object.DestroyImmediate(_made[i]);
            }

            _made.Clear();
        }

        [TestCase("door_stuck", ClientFacilityMomentType.DoorStuck)]
        [TestCase("forklift_fault", ClientFacilityMomentType.ForkliftFault)]
        public void Parser_KnowsTheFaults(string name, ClientFacilityMomentType type)
        {
            var result = new Dictionary<string, object>
            {
                { "resolvedToday", 0L }, { "dailyLimit", 6L },
                {
                    "moments", new List<object>
                    {
                        new Dictionary<string, object>
                        {
                            { "momentId", "fm-7" }, { "type", name }, { "endsAt", "2026-12-25T09:37:00.000Z" },
                            { "anchor", new Dictionary<string, object> { { "kind", "ramp" }, { "index", 1L } } }
                        }
                    }
                }
            };
            Assert.IsTrue(ClientFacilityMomentParser.TryParse(result, out var parsed));
            Assert.AreEqual(1, parsed.Moments.Length);
            Assert.AreEqual(type, parsed.Moments[0].Type);
            Assert.AreEqual(1, parsed.Moments[0].AnchorIndex);
            Assert.AreEqual(UiIcons.Maintenance, FacilityMomentView.IconOf(type), "both faults carry the wrench");
        }

        [Test]
        public void Demo_BringsAllFiveKinds_ThreeAtATime()
        {
            var demo = FacilityMomentsDemo.AllKinds(ClientServerClock.UtcNow);
            var seen = new HashSet<ClientFacilityMomentType>();
            for (var solved = 0; solved < 5; solved++)
            {
                Assert.AreEqual(Mathf.Min(3, 5 - solved), demo.Moments.Count);
                Assert.AreEqual(demo.Moments.Count, demo.Moments.Select(m => m.Type).Distinct().Count());
                var next = demo.Moments[0];
                FacilityMomentResult answer = default;
                Assert.IsTrue(demo.Resolve(next.MomentId, r => answer = r));
                var small = next.Type == ClientFacilityMomentType.TruckAtGate || next.Type == ClientFacilityMomentType.StaffBreak;
                Assert.AreEqual(small ? "10000" : "15000", answer.Reward.RewardMinor, next.Type + ": the contract's reward");
                Assert.AreEqual(small ? 3 : 5, answer.Reward.RewardXp);
                seen.Add(next.Type);
            }

            Assert.AreEqual(5, seen.Count);
            Assert.AreEqual(0, demo.Moments.Count);
        }

        [Test]
        public void JammedDoor_HangsCrooked_AndRollsAgainOnceMended()
        {
            var door = Door(out var leaf);
            door.Tick(0.1f);
            Assert.AreEqual(0f, door.Openness);

            door.SetStuck(true);
            for (var i = 0; i < 60; i++)
            {
                door.Tick(0.05f);
                Assert.LessOrEqual(door.Openness, FacilityDockDoor.JamHigh + 0.001f);
            }

            Assert.IsTrue(door.Stuck);
            Assert.AreEqual(FacilityDockDoor.JamLow, door.Openness, 0.001f, "it stops half way instead of shutting");
            Assert.AreEqual(FacilityDockDoor.JamDegrees, Mathf.DeltaAngle(0f, leaf.localEulerAngles.z), 2.5f, "and hangs crooked");

            door.SetStuck(false);
            for (var i = 0; i < 60; i++)
                door.Tick(0.05f);
            Assert.AreEqual(0f, door.Openness);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, leaf.localEulerAngles.z), 0.01f, "straight again");
        }

        [Test]
        public void JammedDoor_ShakesOnlyWhenEffectsMove()
        {
            var door = Door(out var leaf);
            door.SetStuck(true, moves: false);
            for (var i = 0; i < 40; i++)
                door.Tick(0.05f);
            for (var i = 0; i < 80; i++)
            {
                door.Tick(0.05f);
                Assert.AreEqual(FacilityDockDoor.JamDegrees, Mathf.DeltaAngle(0f, leaf.localEulerAngles.z), 0.01f);
            }
        }

        [Test]
        public void ForkliftUnderAJammedDoor_StillFits()
        {
            var bottom = FacilityStructureModels.DoorHeight - FacilityDockDoor.DoorBlockHeight(FacilityDockDoor.DisplayOpenness(FacilityDockDoor.JamHigh));
            var mast = FacilityStructureModels.DockHeight + FacilityModelKit.ForkliftCenter.y + FacilityModelKit.ForkliftSize.y * 0.5f;
            Assert.GreaterOrEqual(bottom + 0.1f, mast, "the ramp's own forklift goes on working under the crooked door");
        }

        // ----- The marks' point -----

        [Test]
        public void Pointer_TurnsToItsThing_AndIsAwayWhenTheMarkIsOnIt()
        {
            var item = new GameObject("Mark", typeof(RectTransform));
            _made.Add(item);
            var pointer = FacilityMarkPointer.Create((RectTransform)item.transform, 20f, Color.cyan, 1f);
            pointer.Aim(new Vector2(0f, -50f));
            Assert.AreEqual(50f, pointer.Length, 0.01f);
            Assert.AreEqual(-90f, Mathf.DeltaAngle(0f, pointer.transform.localEulerAngles.z), 0.01f);
            pointer.Aim(new Vector2(40f, 0f));
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, pointer.transform.localEulerAngles.z), 0.01f);
            pointer.Aim(new Vector2(5f, 5f));
            Assert.AreEqual(0f, pointer.Length, "the mark is on the thing already");
            Assert.IsFalse(pointer.raycastTarget);
        }

        // ----- The company's name -----

        [Test]
        public void Sign_ShowsTheName_OnOneLine_AndTheBrandWithoutOne()
        {
            var item = new GameObject("Sign");
            _made.Add(item);
            var sign = item.AddComponent<FacilityNameSign>();
            sign.Configure(new Vector2(6.6f, 1.65f));
            sign.Show("Anka Lojistik");
            StringAssert.AreEqualIgnoringCase("Anka\u00A0Lojistik", sign.Label.text);
            Assert.IsFalse(sign.Label.supportRichText, "a player's name is shown as typed");
            sign.Show("<b>X</b>");
            Assert.AreEqual("<b>X</b>", sign.Label.text);
            sign.Show("");
            Assert.AreEqual(FacilityNameSign.Brand, sign.Label.text);
            Assert.IsTrue(sign.Label.supportRichText);
        }

        [TestCase("WWWWWWWWWWWWWWWWWWWW")]
        [TestCase("Doğu Karadeniz Taşım")]
        [TestCase("İ")]
        public void Sign_FitsEveryNameTheServerAllows(string name)
        {
            var item = new GameObject("Sign");
            _made.Add(item);
            var sign = item.AddComponent<FacilityNameSign>();
            sign.Configure(new Vector2(6.6f, 1.65f));
            sign.Show(name);
            var label = sign.Label;
            var rect = label.rectTransform.rect;
            var settings = label.GetGenerationSettings(rect.size);
            var written = new TextGenerator();
            Assert.IsTrue(written.Populate(label.text, settings));
            Assert.AreEqual(1, written.lineCount, name);
            Assert.AreEqual(label.text.Length, written.characterCountVisible, name + " is written whole");
        }

        [Test]
        public void SignCover_FollowsTheBoardsSlope()
        {
            // A board that climbs to the right, as the camera sees it.
            var board = new[] { new Vector2(0f, 0f), new Vector2(100f, 50f), new Vector2(0f, 30f), new Vector2(100f, 80f) };
            Assert.IsTrue(FacilityNameSign.Covers(board, new Vector2(50f, 40f), 10f));
            Assert.IsFalse(FacilityNameSign.Covers(board, new Vector2(90f, 10f), 20f), "under the raised end, inside the board's box");
            Assert.IsTrue(FacilityNameSign.Covers(board, new Vector2(90f, 30f), 20f));
            Assert.IsFalse(FacilityNameSign.Covers(board, new Vector2(-30f, 10f), 20f));
        }

        // ----- The first opening -----

        [Test]
        public void TruckLoop_UsesTheRoutesPreparedBehindTheMap()
        {
            var scene = EditorSceneManager.OpenScene(FacilitySceneSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                var loop = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FacilityTruckLoopDriver>(true)).Single();
                Assert.AreSame(FacilityTruckYard.DefaultRoutes(FacilityLoopTimings.Default), loop.Yard.Routes,
                    "other speeds in the scene would work the routes out again, on the first opening's frame");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void Routes_CanBeWorkedOutOnAThread()
        {
            FacilityYardRoutes made = null;
            System.Exception failed = null;
            var work = new System.Threading.Thread(() =>
            {
                try
                {
                    made = new FacilityYardRoutes(FacilityPlotLayout.Default);
                }
                catch (System.Exception e)
                {
                    failed = e;
                }
            });
            work.Start();
            Assert.IsTrue(work.Join(20000));
            Assert.IsNull(failed, "nothing of Unity's scene may be asked for there");
            var here = new FacilityYardRoutes(FacilityPlotLayout.Default);
            CollectionAssert.AreEqual(here.GateToBay(2).Claim.Full, made.GateToBay(2).Claim.Full);
        }

        [Test]
        public void Claims_MarkEveryZoneTheirSamplesTouch()
        {
            var routes = FacilityTruckYard.DefaultRoutes(FacilityLoopTimings.Default);
            foreach (var move in new[] { routes.GateToBay(0), routes.WaitingToBay(4, 1), routes.Departure(3) })
            {
                var all = routes.Zones.NewBits();
                for (var k = 0; k < FacilityYardClaim.Chunks; k++)
                    FacilityYardZones.Or(all, move.Claim.Chunk(k));
                CollectionAssert.AreEqual(all, move.Claim.Full, "a move claims what its parts claim");

                // Each sample on its own empty page, so nothing is skipped as marked already.
                for (var i = 0; i <= 200; i++)
                {
                    move.Path.SampleSeconds(move.Duration * i / 200f, out var root, out var heading, out var cab);
                    var page = routes.Zones.NewBits();
                    routes.Zones.Mark(FacilityYardBox.Trailer(root, heading, FacilityYardRoutes.ClaimInflate), page);
                    routes.Zones.Mark(FacilityYardBox.Cab(root, heading, cab, FacilityYardRoutes.ClaimInflate), page);
                    for (var w = 0; w < page.Length; w++)
                        Assert.AreEqual(0UL, page[w] & ~move.Claim.Full[w], "sample " + i);
                }
            }
        }

        // ----- The scene -----

        [Test]
        public void Scene_KeepsNoMeshOfItsOwn_AndHasTheMomentsThings()
        {
            var own = System.IO.File.ReadLines(FacilitySceneSetup.ScenePath).Count(line => line.StartsWith("--- !u!43 ", System.StringComparison.Ordinal));
            Assert.AreEqual(0, own, "a mesh in the scene file is made anew by every visit and stays in memory after it");
            Assert.IsTrue(AssetDatabase.LoadAllAssetsAtPath(FacilitySceneSetup.SceneMeshesPath).OfType<Mesh>().Count() > 50, "they live in one asset file");

            var scene = EditorSceneManager.OpenScene(FacilitySceneSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var made = roots.SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true))
                    .Where(f => f.sharedMesh != null && !EditorUtility.IsPersistent(f.sharedMesh) && f.GetComponent<FacilityGridView>() == null)
                    .Select(f => f.name).ToArray();
                Assert.IsEmpty(made, "made as the scene opened: " + string.Join(", ", made));
                Assert.AreEqual(1, roots.SelectMany(r => r.GetComponentsInChildren<FacilityMeshRelease>(true)).Count());
                Assert.AreEqual(1, roots.SelectMany(r => r.GetComponentsInChildren<FacilityNameSign>(true)).Count());
                foreach (var name in new[] { FacilityMomentView.TruckTemplateName, FacilityMomentView.PalletTemplateName, FacilityMomentView.ForkliftTemplateName })
                {
                    var thing = roots.SingleOrDefault(r => r.name == name);
                    Assert.IsNotNull(thing, name);
                    Assert.IsFalse(thing.activeSelf, name + " waits switched off");
                    // A part with a script of its own (ProBuilder's) would make a new mesh for every copy.
                    Assert.IsEmpty(thing.GetComponentsInChildren<MonoBehaviour>(true), name + " is plain meshes");
                }

                Assert.IsNotNull(roots.Single(r => r.name == FacilityMomentView.ForkliftTemplateName).transform.Find(FacilityMomentView.BeaconName));
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        FacilityDockDoor Door(out Transform leaf)
        {
            var root = new GameObject("Ramp");
            _made.Add(root);
            leaf = new GameObject("Leaf").transform;
            leaf.SetParent(root.transform, false);
            var door = root.AddComponent<FacilityDockDoor>();
            door.Configure(leaf, null);
            // Its own ramp is known, so it does not look for the open scene's yard.
            door.Bind(null, 0);
            return door;
        }
    }
}
