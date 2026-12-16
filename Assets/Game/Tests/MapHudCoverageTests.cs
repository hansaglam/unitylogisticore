using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    public sealed class MapHudCoverageTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";
        const string SceneSha = "e437dc5fbf47f9e7f55b7d76e347fdce63fe1c06bd4506ba931ecfff8bd678a0";

        [TearDown]
        public void Clear()
        {
            MapWarehouseStore.ClearOverride();
            MapFleetStore.ClearOverride();
            MapJobsStore.ClearOverride();
            MapOperationStrip.ClearOverride();
        }

        [Test]
        public void HoleAlpha251_IsOpaqueOnlyAboveTwoFifty()
        {
            Assert.IsFalse(MapHudCoverage.OpaqueUiCover(250, 8, 90));
            Assert.IsTrue(MapHudCoverage.OpaqueUiCover(251, 8, 90));
            Assert.IsTrue(MapHudCoverage.HoleCoverageAllowed(MapHudSampleKind.Map, 250, 8, 90));
            Assert.IsFalse(MapHudCoverage.HoleCoverageAllowed(MapHudSampleKind.Map, 251, 8, 90));
            Assert.IsTrue(MapHudCoverage.HoleCoverageAllowed(MapHudSampleKind.Panel, 251, 8, 90));
            Assert.IsTrue(MapHudCoverage.HoleCoverageAllowed(MapHudSampleKind.Blocker, 251, 8, 90));
            Assert.IsFalse(MapHudCoverage.HoleCoverageAllowed(MapHudSampleKind.Map, 255, 8, 90));
        }

        [Test]
        public void Panel932_ExpandedHoleIsIntendedOverlay_CompactAndMapAreMap()
        {
            var compactSafe = CompactSafe();
            var hole = MapHudCoverage.HolePixel(932, 430);
            Assert.AreEqual(466f, hole.x, 0.01f);
            Assert.AreEqual(215f, hole.y, 0.01f);
            var metrics = MapCommandLayout.Evaluate(932f, 430f, compactSafe, false);
            var touch = MapCommandLayout.TouchPixels(932f, 430f);
            Assert.AreEqual(MapHudSampleKind.Map, MapHudCoverage.Classify(metrics, touch, false, false, hole));
            Assert.AreEqual(MapHudSampleKind.Map, MapHudCoverage.Classify(metrics, touch, true, false, hole));
            var expandedKind = MapHudCoverage.Classify(metrics, touch, true, true, hole);
            Assert.IsTrue(MapHudCoverage.IntendedManagement(expandedKind), expandedKind.ToString());
            MapHudCoverage.OverlayRects(metrics.Viewport, metrics.FontPixels, touch, true, true, out var panel, out var blocker);
            Assert.IsTrue(MapHudCoverage.Contains(panel, hole) || MapHudCoverage.Contains(blocker, hole));
            Assert.IsFalse(Overlaps(panel, metrics.Header), "panel vs header");
            Assert.IsFalse(Overlaps(panel, metrics.Summary), "panel vs footer");
            Assert.IsFalse(Overlaps(panel, metrics.Rail), "panel vs rail");
            Assert.IsFalse(Overlaps(blocker, metrics.Header), "blocker vs header");
            Assert.IsFalse(Overlaps(blocker, metrics.Summary), "blocker vs footer");
            Assert.IsFalse(Overlaps(blocker, metrics.Rail), "blocker vs rail");
            Assert.IsTrue(ContainsInclusive(metrics.Viewport, panel));
            Assert.AreEqual(metrics.Viewport, blocker);
            var mapProbe = new Vector2(metrics.Viewport.xMin + 12f, metrics.Viewport.center.y);
            MapHudCoverage.OverlayRects(metrics.Viewport, metrics.FontPixels, touch, true, false, out var compact, out var compactBlocker);
            Assert.AreEqual(0f, compactBlocker.width);
            Assert.IsFalse(MapHudCoverage.Contains(compact, mapProbe));
            Assert.AreEqual(MapHudSampleKind.Map, MapHudCoverage.Classify(metrics, touch, true, false, mapProbe));
            Assert.AreEqual(MapHudSampleKind.Header, MapHudCoverage.Classify(metrics, touch, true, true, metrics.Header.center));
            Assert.AreEqual(MapHudSampleKind.Footer, MapHudCoverage.Classify(metrics, touch, true, true, metrics.Summary.center));
            // No left rail any more: the left edge of the viewport is map, right at the safe-area edge.
            Assert.AreEqual(0f, metrics.Rail.width, 0.01f);
            Assert.AreEqual(compactSafe.xMin, metrics.Viewport.xMin, 0.5f);
            var leftEdge = new Vector2(metrics.Viewport.xMin + 1f, metrics.Viewport.center.y);
            Assert.AreEqual(MapHudSampleKind.Map, MapHudCoverage.Classify(metrics, touch, false, false, leftEdge));
            TestContext.WriteLine("932 viewport=" + metrics.Viewport + " panel=" + panel + " blocker=" + blocker + " hole=" + hole + " kind=" + expandedKind);
        }

        [Test]
        public void Expanded2868And1920_HoleStaysInsideManagement()
        {
            AssertFrame(2868f, 1320f, Phone(), true);
            AssertFrame(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f), true);
            AssertFrame(932f, 430f, CompactSafe(), true);
        }

        [Test]
        public void FooterCta_TrustedReadContract_KeepsLiveRuntimeClosed()
        {
            var ready = MapOperationStrip.FromBackend(Phase(ClientBackendPhase.Ready));
            Assert.IsFalse(ready.Synthetic);
            Assert.IsFalse(ready.Verified);
            Assert.IsFalse(ready.TrustedRead);
            Assert.IsFalse(ready.CanOpenJobs);
            Assert.IsFalse(MapOperationSnapshot.Unconfigured().CanOpenJobs);
            Assert.IsFalse(MapOperationSnapshot.Fixture(MapOperationStatus.Idle).CanOpenJobs);
            Assert.IsTrue(MapOperationSnapshot.Fixture(MapOperationStatus.SingleActive, 1, "A", "B", "").CanOpenJobs);
            Assert.IsTrue(MapOperationSnapshot.VerifiedRead(MapOperationStatus.SingleActive, 1, "A", "B", "").CanOpenJobs);
            Assert.IsTrue(MapOperationSnapshot.VerifiedRead(MapOperationStatus.SingleActive, 1).Verified);
            Assert.IsFalse(MapOperationSnapshot.VerifiedRead(MapOperationStatus.SingleActive, 1).Synthetic);
            Assert.IsFalse(MapOperationSnapshot.Fixture(MapOperationStatus.SingleActive, 1).Verified);
        }

        [Test]
        public void StatusChip_ReplacesTheFooterStripAndTakesTouchesOverFortyFourPoints()
        {
            // Visual identity (16 Dec): the footer strip is gone. The layout keeps nothing above the safe
            // area's lower edge, so there is no strip left that is shorter than a touch target.
            var screens = new[] { new Vector2(2868f, 1320f), new Vector2(932f, 430f), new Vector2(1920f, 1080f) };
            var safes = new[] { Phone(), CompactSafe(), new Rect(0f, 0f, 1920f, 1080f) };
            for (var s = 0; s < screens.Length; s++)
            {
                var metrics = MapCommandLayout.Evaluate(screens[s].x, screens[s].y, safes[s], false);
                Assert.AreEqual(safes[s].yMin, metrics.Summary.yMax, 0.5f, screens[s] + " no strip");
                Assert.AreEqual(safes[s].yMin, metrics.Viewport.yMin, 0.5f, screens[s] + " the map reaches the safe bottom");
            }

            // The status is a 26 pt glass chip. While it opens the jobs it is a control: its touch area is one
            // touch target each way (it was a strip shorter than 44 pt before).
            var root = new GameObject("StatusChipRoot", typeof(RectTransform), typeof(Canvas), typeof(MapCommandShell));
            try
            {
                var shell = root.GetComponent<MapCommandShell>();
                for (var s = 0; s < screens.Length; s++)
                {
                    var w = screens[s].x;
                    var h = screens[s].y;
                    var label = w + "x" + h;
                    shell.Apply(w, h, safes[s]);
                    Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.SingleActive, 1, "A", "B", ""));
                    Assert.IsTrue(shell.SummaryVisible, label);
                    var chip = FindIn(shell.transform, "SummaryBar") as RectTransform;
                    Assert.IsNotNull(chip, label);
                    var button = chip.GetComponent<Button>();
                    Assert.IsNotNull(button, label);
                    Assert.IsTrue(button.interactable, label + " opens the jobs");
                    var hit = chip.GetComponent<Image>();
                    Assert.IsTrue(hit.raycastTarget, label);

                    var scale = MapHudLayout.CanvasScale(w, h);
                    var point = UiScale.Screen(h);
                    var need = Mathf.Max(MapCommandLayout.TouchPixels(w, h), UiMetrics.MinTouch * point);
                    // raycastPadding is left, bottom, right, top; a negative value grows the touch area.
                    var pad = hit.raycastPadding;
                    var touchWidth = (chip.rect.width - pad.x - pad.z) * scale;
                    var touchHeight = (chip.rect.height - pad.y - pad.w) * scale;
                    TestContext.WriteLine(label + " chip=" + (chip.rect.height * scale).ToString("0.0") + " touch=" + touchHeight.ToString("0.0") + " need=" + need.ToString("0.0"));
                    Assert.AreEqual(UiMetrics.StatusHeight * point, chip.rect.height * scale, 1f, label + " 26 pt chip");
                    Assert.GreaterOrEqual(touchHeight, need - 1f, label + " touch height");
                    Assert.GreaterOrEqual(touchWidth, need - 1f, label + " touch width");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OverlayScene_PreservesCameraAndRejectsCompactMapRaycast()
        {
            Assert.AreEqual(SceneSha, Sha(ScenePath));
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                shell.Apply(932f, 430f, CompactSafe());
                Assert.IsTrue(shell.SelectRegion(1));
                shell.ShowCity("izmir");
                var rig = Find<MapCameraRig>(scene);
                var camera = rig.GetComponent<Camera>();
                var pos = camera.transform.position;
                var size = camera.orthographicSize;
                var mapId = FindNamed(scene, "Map").GetInstanceID();
                MapWarehouseStore.Override(MapWarehouseFixtures.Mixed());
                shell.OpenManagement(MapModule.Warehouses);
                shell.SetManagementExpanded(false);
                var metrics = MapCommandLayout.Evaluate(932f, 430f, CompactSafe(), shell.ContextOpen);
                var touch = MapCommandLayout.TouchPixels(932f, 430f);
                var hole = MapHudCoverage.HolePixel(932, 430);
                Assert.AreEqual(MapHudSampleKind.Map, MapHudCoverage.Classify(metrics, touch, true, false, hole));
                var mapProbe = new Vector2(shell.Viewport.xMin + 16f, shell.Viewport.center.y);
                Assert.IsFalse(MapHudCoverage.Contains(MapManagementLayout.Compact(shell.Viewport, metrics.FontPixels, touch), mapProbe));
                Assert.IsFalse(shell.Management.ContainsScreenPoint(new Vector2(-4096f, -4096f)));

                shell.SetManagementExpanded(true);
                Assert.IsTrue(MapHudCoverage.IntendedManagement(MapHudCoverage.Classify(metrics, touch, true, true, hole)));
                Assert.IsTrue(shell.Management.BlockerRect.gameObject.activeSelf);
                Assert.IsTrue(shell.Management.BlockerRect.GetComponent<Image>().raycastTarget);

                shell.OpenManagement(MapModule.Fleet);
                shell.OpenManagement(MapModule.Jobs);
                shell.OpenManagement(MapModule.Warehouses);
                var clock = Stopwatch.StartNew();
                var ticks = 0L;
                for (var i = 0; i < 20; i++)
                {
                    clock.Restart();
                    shell.OpenManagement(MapModule.Fleet);
                    shell.SetManagementExpanded(true);
                    shell.OpenManagement(MapModule.Jobs);
                    shell.OpenManagement(MapModule.Warehouses);
                    shell.CloseContext();
                    clock.Stop();
                    ticks += clock.ElapsedTicks;
                    Assert.AreEqual(1, Count<EventSystem>(scene), "cycle " + i);
                    Assert.AreEqual(1, Count<MapManagementPanel>(scene), "cycle " + i);
                }

                TestContext.WriteLine("R1 cycle avg ms=" + (ticks / 20.0 * 1000.0 / Stopwatch.Frequency).ToString("0.000"));
                shell.CloseContext();
                Assert.AreEqual(pos.x, camera.transform.position.x, 0.01f);
                Assert.AreEqual(size, camera.orthographicSize, 0.01f);
                Assert.AreEqual("izmir", shell.ShownCity);
                Assert.AreEqual(1, shell.RegionIndex);
                Assert.AreEqual(mapId, FindNamed(scene, "Map").GetInstanceID());
                Assert.IsFalse(shell.StripActionEnabled);
                Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.SingleActive, 1, "Ankara", "İzmir", ""));
                Assert.IsTrue(shell.StripActionEnabled);
                MapOperationStrip.ClearOverride();
                shell.RefreshStrip();
                Assert.IsFalse(shell.StripActionEnabled);
            }
            finally
            {
                MapOperationStrip.ClearOverride();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }

            Assert.AreEqual(SceneSha, Sha(ScenePath));
        }

        static void AssertFrame(float width, float height, Rect safe, bool expanded)
        {
            var metrics = MapCommandLayout.Evaluate(width, height, safe, false);
            var touch = MapCommandLayout.TouchPixels(width, height);
            var hole = MapHudCoverage.HolePixel(Mathf.RoundToInt(width), Mathf.RoundToInt(height));
            var kind = MapHudCoverage.Classify(metrics, touch, true, expanded, hole);
            Assert.IsTrue(MapHudCoverage.IntendedManagement(kind), width + "x" + height + " " + kind);
            MapHudCoverage.OverlayRects(metrics.Viewport, metrics.FontPixels, touch, true, expanded, out var panel, out var blocker);
            Assert.IsFalse(Overlaps(panel, metrics.Header));
            Assert.IsFalse(Overlaps(panel, metrics.Summary));
            Assert.IsFalse(Overlaps(panel, metrics.Rail));
            Assert.IsTrue(ContainsInclusive(metrics.Viewport, panel));
            Assert.IsTrue(MapHudCoverage.Contains(panel, hole) || MapHudCoverage.Contains(blocker, hole));
        }

        static Transform FindIn(Transform root, string name)
        {
            if (root.name == name)
                return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var hit = FindIn(root.GetChild(i), name);
                if (hit != null)
                    return hit;
            }

            return null;
        }

        static void Pose(MapCommandShell shell, MapOperationSnapshot snapshot)
        {
            MapOperationStrip.Override(snapshot);
            shell.RefreshStrip();
        }

        static ClientBackendStatus Phase(ClientBackendPhase phase)
        {
            return new ClientBackendStatus(ClientBackendEnvironment.Unconfigured, ClientConnectionDecision.StayOffline, phase, "");
        }

        static bool Overlaps(Rect a, Rect b)
        {
            return a.width > 1f && b.width > 1f && a.Overlaps(b);
        }

        static bool ContainsInclusive(Rect outer, Rect inner)
        {
            return inner.xMin >= outer.xMin - 0.5f
                && inner.yMin >= outer.yMin - 0.5f
                && inner.xMax <= outer.xMax + 0.5f
                && inner.yMax <= outer.yMax + 0.5f;
        }

        static Rect CompactSafe()
        {
            return new Rect(32f, 16f, 868f, 398f);
        }

        static Rect Phone()
        {
            return new Rect(186f, 60f, 2496f, 1200f);
        }

        static T Find<T>(Scene scene) where T : Component
        {
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                var found = roots[i].GetComponentInChildren<T>(true);
                if (found != null)
                    return found;
            }

            return null;
        }

        static GameObject FindNamed(Scene scene, string name)
        {
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == name)
                    return roots[i];
                var transforms = roots[i].GetComponentsInChildren<Transform>(true);
                for (var t = 0; t < transforms.Length; t++)
                {
                    if (transforms[t].name == name)
                        return transforms[t].gameObject;
                }
            }

            return null;
        }

        static int Count<T>(Scene scene) where T : Object
        {
            var count = 0;
            var roots = scene.GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
                count += roots[i].GetComponentsInChildren<T>(true).Length;
            return count;
        }

        static string Sha(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(stream);
                var text = new System.Text.StringBuilder(hash.Length * 2);
                for (var i = 0; i < hash.Length; i++)
                    text.Append(hash[i].ToString("x2"));
                return text.ToString();
            }
        }
    }
}
