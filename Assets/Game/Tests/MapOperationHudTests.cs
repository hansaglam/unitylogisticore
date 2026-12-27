using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    public sealed class MapOperationHudTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";
        const string SceneSha = "e437dc5fbf47f9e7f55b7d76e347fdce63fe1c06bd4506ba931ecfff8bd678a0";

        /// <summary>
        /// These checks are about the "no session" screens: the backend is held Unconfigured/offline for each test,
        /// whatever this editor's LocalClientEnvironment or emulator sign-in is, and restored afterwards.
        /// </summary>
        [SetUp]
        public void HoldNoSession()
        {
            ClientJobsRuntime.HoldNoSessionForTests();
        }

        [TearDown]
        public void ReleaseNoSession()
        {
            ClientJobsRuntime.ReleaseNoSessionForTests();
        }

        [TearDown]
        public void ClearStrip()
        {
            MapOperationStrip.ClearOverride();
        }

        [Test]
        public void FromBackend_NeverInventsActiveOperations()
        {
            Assert.AreEqual(MapOperationStatus.Unconfigured, MapOperationStrip.FromBackend(Phase(ClientBackendPhase.Idle)).Status);
            Assert.AreEqual(MapOperationStatus.Unconfigured, MapOperationStrip.FromBackend(Phase(ClientBackendPhase.Offline)).Status);
            Assert.AreEqual(MapOperationStatus.Unconfigured, MapOperationStrip.FromBackend(Phase(ClientBackendPhase.Refused)).Status);
            Assert.AreEqual(MapOperationStatus.Loading, MapOperationStrip.FromBackend(Phase(ClientBackendPhase.Starting)).Status);
            Assert.AreEqual(MapOperationStatus.Unconfigured, MapOperationStrip.FromBackend(Phase(ClientBackendPhase.Ready)).Status);
            Assert.AreEqual(MapOperationStatus.Error, MapOperationStrip.FromBackend(Phase(ClientBackendPhase.Failed)).Status);
            var ready = MapOperationStrip.FromBackend(Phase(ClientBackendPhase.Ready));
            Assert.AreEqual(0, ready.ActiveCount);
            Assert.IsFalse(ready.CanOpenJobs);
            Assert.IsFalse(ready.Synthetic);
            Assert.IsFalse(ready.Verified);
            Assert.IsFalse(ready.TrustedRead);
            var live = MapOperationStrip.Current;
            Assert.IsFalse(MapOperationStrip.HasOverride);
            Assert.IsFalse(live.CanOpenJobs);
            Assert.IsFalse(live.Synthetic);
            Assert.IsFalse(live.Verified);
            Assert.IsTrue(
                live.Status == MapOperationStatus.Unconfigured
                || live.Status == MapOperationStatus.Loading
                || live.Status == MapOperationStatus.Error,
                live.Status.ToString());
        }

        [Test]
        public void Strip_NamesTheDeliveryOnTheRoad()
        {
            Assert.AreEqual(MapOperationStatus.Idle, MapOperationStrip.FromDeliveries(Road()).Status);

            var one = MapOperationStrip.FromDeliveries(Road("a"));
            Assert.AreEqual(MapOperationStatus.SingleActive, one.Status);
            Assert.AreEqual("Ankara", one.Origin);
            Assert.AreEqual("Konya", one.Destination);
            Assert.IsTrue(one.CanOpenJobs);

            var two = MapOperationStrip.FromDeliveries(Road("a", "b"));
            Assert.AreEqual(MapOperationStatus.MultipleActive, two.Status);
            Assert.AreEqual(2, two.ActiveCount);
        }

        [Test]
        public void Strip_NeverSaysNone_ForAListThatWasNotRead()
        {
            MapOperationStrip.ClearOverride();
            Assert.AreEqual(MapOperationStatus.Loading, MapOperationStrip.Settled(MapRoadDeliverySnapshot.Loading()).Status);
            Assert.AreEqual(MapOperationStatus.Error, MapOperationStrip.Settled(MapRoadDeliverySnapshot.Error()).Status);
            Assert.AreEqual(MapOperationStatus.Loading, MapOperationStrip.Settled(MapRoadDeliverySnapshot.Loading()).Status, "a failed read is no last answer");
            Assert.AreEqual(MapOperationStatus.SingleActive, MapOperationStrip.Settled(Road("a")).Status);
            Assert.AreEqual(MapOperationStatus.SingleActive, MapOperationStrip.Settled(MapRoadDeliverySnapshot.Loading()).Status, "read again: the last answer stays");
            Assert.AreEqual(MapOperationStatus.Idle, MapOperationStrip.Settled(Road()).Status);
            MapOperationStrip.ClearOverride();
        }

        static MapRoadDeliverySnapshot Road(params string[] ids)
        {
            var items = System.Array.ConvertAll(ids, id => new MapRoadDeliveryItem(
                id, "contract_" + id, MapRoadLifecycle.Active, "tr-06-ankara", "tr-42-konya", "truck_" + id, "", false));
            return new MapRoadDeliverySnapshot(
                items.Length == 0 ? MapRoadDeliveryStatus.Empty : MapRoadDeliveryStatus.Ready, items, "", false);
        }

        [Test]
        public void OpsStrip_HasTrEnDeWithoutInventedCounts()
        {
            MapSceneSetup.EnsureLocalization();
            var collection = LocalizationEditorSettings.GetStringTableCollection(OpsContent.Table);
            Assert.AreEqual("Checking operations…", Value(collection, "en", OpsContent.StripLoading));
            Assert.AreEqual("Operasyonlar kontrol ediliyor…", Value(collection, "tr", OpsContent.StripLoading));
            Assert.AreEqual("Operationen werden geprüft…", Value(collection, "de", OpsContent.StripLoading));
            Assert.AreEqual("Operations could not be loaded.", Value(collection, "en", OpsContent.StripError));
            Assert.AreEqual("Operasyonlar yüklenemedi.", Value(collection, "tr", OpsContent.StripError));
            Assert.AreEqual("Operationen konnten nicht geladen werden.", Value(collection, "de", OpsContent.StripError));
            Assert.AreEqual("No active operations.", Value(collection, "en", OpsContent.StripIdle));
            Assert.AreEqual("Aktif operasyon yok.", Value(collection, "tr", OpsContent.StripIdle));
            Assert.AreEqual("Keine aktiven Operationen.", Value(collection, "de", OpsContent.StripIdle));
            Assert.AreEqual("One active operation.", Value(collection, "en", OpsContent.StripSingle));
            Assert.AreEqual("Bir aktif operasyon.", Value(collection, "tr", OpsContent.StripSingle));
            Assert.AreEqual("Eine aktive Operation.", Value(collection, "de", OpsContent.StripSingle));
            Assert.AreEqual("Several active operations.", Value(collection, "en", OpsContent.StripMultiple));
            Assert.AreEqual("Birden fazla aktif operasyon.", Value(collection, "tr", OpsContent.StripMultiple));
            Assert.AreEqual("Mehrere aktive Operationen.", Value(collection, "de", OpsContent.StripMultiple));
            var keys = new[]
            {
                OpsContent.StripLoading,
                OpsContent.StripError,
                OpsContent.StripIdle,
                OpsContent.StripSingle,
                OpsContent.StripMultiple
            };
            for (var i = 0; i < keys.Length; i++)
            {
                AssertNoDigits(Value(collection, "en", keys[i]));
                AssertNoDigits(Value(collection, "tr", keys[i]));
                AssertNoDigits(Value(collection, "de", keys[i]));
            }
        }

        [Test]
        public void HeaderAndFooter_PreserveBrandRegionAndTruthfulUnconfiguredState()
        {
            Assert.AreEqual(SceneSha, Sha(ScenePath));
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                shell.Apply(2868f, 1320f, Phone());
                Assert.AreEqual("Logisti", Find(shell.transform, "Brand").GetComponent<Text>().text);
                Assert.AreEqual("Core", Find(shell.transform, "BrandCore").GetComponent<Text>().text);
                Assert.IsNull(Find(shell.transform, "Brand").GetComponent<Button>());
                Assert.IsNotNull(shell.RegionButton);
                Assert.IsTrue(shell.SelectRegion(5));
                Assert.AreEqual(5, shell.RegionIndex);
                Assert.AreEqual(1, Count<MapCommandShell>(scene));
                Assert.AreEqual(1, Count<EventSystem>(scene));
                Assert.IsFalse(MapOperationStrip.HasOverride);
                Assert.AreNotEqual(MapOperationStatus.Idle, shell.StripStatus);
                Assert.AreNotEqual(MapOperationStatus.SingleActive, shell.StripStatus);
                Assert.AreNotEqual(MapOperationStatus.MultipleActive, shell.StripStatus);
                Assert.IsFalse(shell.StripActionEnabled);
                Assert.IsTrue(string.IsNullOrEmpty(shell.StripActionText));
                // Visual identity step 6 (owner, 17 December): unconfigured operations say nothing at all. The
                // truthful state is silence: no line, so no count, city or amount can be claimed.
                Assert.AreEqual(MapOperationStatus.Unconfigured, shell.StripStatus);
                Assert.IsFalse(shell.SummaryVisible);
                Assert.AreEqual(string.Empty, shell.SummaryText);
                StringAssert.DoesNotContain("Ankara", shell.SummaryText);
                StringAssert.DoesNotContain("$", shell.SummaryText);
                var german = MapCommandLayout.LongestSummary;
                var metrics = MapCommandLayout.Evaluate(2868f, 1320f, Phone(), false);
                Assert.IsTrue(MapCommandLayout.LabelFits(german, metrics.FontPixels, Phone().width - 48f));
                Assert.IsTrue(MapCommandLayout.LabelFits("Nordamerika", metrics.CanvasFont, 280f)
                    || "Nordamerika".Length * metrics.CanvasFont * 0.55f <= 280f);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }

            Assert.AreEqual(SceneSha, Sha(ScenePath));
        }

        [Test]
        public void FooterStates_UseFixturesOnlyAndJobsCtaOpensExistingPanel()
        {
            Assert.AreEqual(SceneSha, Sha(ScenePath));
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                Assert.IsTrue(shell.SelectRegion(1));
                shell.ShowCity("izmir");
                var rig = Find<MapCameraRig>(scene);
                var camera = rig.GetComponent<Camera>();
                var pos = camera.transform.position;
                var size = camera.orthographicSize;
                var mapId = FindNamed(scene, "Map").GetInstanceID();

                Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.Loading));
                Assert.AreEqual(MapOperationStatus.Loading, shell.StripStatus);
                Assert.IsFalse(shell.StripActionEnabled);
                shell.OpenJobsFromStrip();
                Assert.IsFalse(shell.ManagementOpen);

                Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.Error));
                Assert.AreEqual(MapOperationStatus.Error, shell.StripStatus);
                AssertNoDigits(shell.SummaryText);

                Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.Idle));
                Assert.AreEqual(MapOperationStatus.Idle, shell.StripStatus);
                Assert.IsFalse(shell.StripActionEnabled);

                Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.SingleActive, 1, "Ankara", "İzmir", ""));
                Assert.AreEqual(MapOperationStatus.SingleActive, shell.StripStatus);
                StringAssert.Contains("Ankara", shell.SummaryText);
                StringAssert.Contains("İzmir", shell.SummaryText);
                Assert.IsTrue(shell.StripActionEnabled);
                shell.OpenJobsFromStrip();
                Assert.IsTrue(shell.ManagementOpen);
                Assert.AreEqual(MapModule.Jobs, shell.ActiveModule);
                Assert.AreEqual(ScenePath, scene.path);
                Assert.AreEqual(1, Count<MapManagementPanel>(scene));

                Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.MultipleActive, 3));
                Assert.AreEqual(MapOperationStatus.MultipleActive, shell.StripStatus);
                Assert.IsTrue(shell.StripActionEnabled);
                AssertNoDigits(shell.SummaryText);

                // The backend's own list: how many trucks are on the road.
                shell.PresentStripForTests(MapOperationSnapshot.VerifiedRead(MapOperationStatus.MultipleActive, 3));
                Assert.AreEqual("Trucks on the road: 3", shell.SummaryText);
                Assert.IsTrue(shell.StripActionEnabled);

                shell.CloseContext();
                MapOperationStrip.ClearOverride();
                shell.RefreshStrip();
                Assert.AreNotEqual(MapOperationStatus.SingleActive, shell.StripStatus);
                Assert.AreNotEqual(MapOperationStatus.MultipleActive, shell.StripStatus);
                Assert.IsFalse(shell.StripActionEnabled);
                StringAssert.DoesNotContain("Ankara", shell.SummaryText);

                Assert.AreEqual(1, shell.RegionIndex);
                Assert.AreEqual("izmir", shell.ShownCity);
                Assert.AreEqual(pos.x, camera.transform.position.x, 0.0001f);
                Assert.AreEqual(size, camera.orthographicSize, 0.0001f);
                Assert.AreEqual(mapId, FindNamed(scene, "Map").GetInstanceID());
                Assert.AreEqual(1, Count<EventSystem>(scene));
                Assert.AreEqual(1, Count<MapCommandShell>(scene));
            }
            finally
            {
                MapOperationStrip.ClearOverride();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }

            Assert.AreEqual(SceneSha, Sha(ScenePath));
        }

        [Test]
        public void StatusChip_DoesNotOverlapPanelAndLeavesNoStrip()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var frames = new[]
                {
                    new Vector4(2868f, 1320f, Phone().x, Phone().y),
                    new Vector4(1920f, 1080f, 0f, 0f),
                    new Vector4(1280f, 720f, 0f, 0f),
                    new Vector4(932f, 430f, 32f, 16f)
                };
                var safes = new[]
                {
                    Phone(),
                    new Rect(0f, 0f, 1920f, 1080f),
                    new Rect(0f, 0f, 1280f, 720f),
                    new Rect(32f, 16f, 868f, 398f)
                };
                for (var i = 0; i < frames.Length; i++)
                {
                    var width = frames[i].x;
                    var height = frames[i].y;
                    var safe = safes[i];
                    shell.Apply(width, height, safe);
                    Assert.LessOrEqual(shell.SummaryRect.yMax, shell.Viewport.yMin + 0.5f, width + "x" + height);
                    Assert.GreaterOrEqual(shell.HeaderRect.yMin, shell.Viewport.yMax - 0.5f, width + "x" + height);
                    // Visual identity (16 Dec): the status is a chip over the map, shown while deliveries run.
                    Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.SingleActive, 1, "A", "B", ""));
                    Assert.IsTrue(shell.SummaryVisible, width + "x" + height + " the chip shows over the map");
                    shell.OpenManagement(MapModule.Fleet);
                    // A panel covers the map: the chip goes, so the two never overlap.
                    Assert.IsFalse(shell.SummaryVisible, width + "x" + height + " no chip under a panel");
                    var panel = shell.Management.PanelRect;
                    var scale = MapHudLayout.CanvasScale(width, height);
                    var y = safe.yMin + panel.anchoredPosition.y * scale;
                    var h = panel.sizeDelta.y * scale;
                    Assert.GreaterOrEqual(y, shell.SummaryRect.yMax - 1f, width + "x" + height);
                    Assert.LessOrEqual(y + h, shell.HeaderRect.yMin + 1f, width + "x" + height);
                    shell.SetManagementExpanded(true);
                    y = safe.yMin + panel.anchoredPosition.y * scale;
                    h = panel.sizeDelta.y * scale;
                    Assert.GreaterOrEqual(y, shell.SummaryRect.yMax - 1f, width + " expanded");
                    Assert.IsFalse(shell.SummaryVisible, width + " expanded: no chip under a panel");
                    shell.CloseContext();
                    Assert.IsTrue(shell.SummaryVisible, width + "x" + height + " the chip is back with the map");
                    // No strip is kept at the bottom: the map viewport starts where the layout's (empty) summary
                    // band ends, and the chip is 26 pt high inside the map viewport.
                    Assert.AreEqual(shell.Viewport.yMin, shell.SummaryRect.yMax, 0.5f, width + "x" + height + " no strip");
                    var chip = Find(shell.transform, "SummaryBar") as RectTransform;
                    var chipBottom = shell.SummaryRect.yMax + chip.anchoredPosition.y * scale;
                    var chipHeight = chip.sizeDelta.y * scale;
                    TestContext.WriteLine(width + "x" + height + " chipH=" + chipHeight.ToString("0.0"));
                    Assert.AreEqual(UiMetrics.StatusHeight * UiScale.Screen(height), chipHeight, 1f, width + "x" + height);
                    Assert.GreaterOrEqual(chipBottom, shell.Viewport.yMin - 0.5f, width + "x" + height);
                    Assert.LessOrEqual(chipBottom + chipHeight, shell.Viewport.yMax + 0.5f, width + "x" + height);
                }
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void RepeatedStripTransitions_StayCheapAndDoNotSpawnHudRoots()
        {
            MapSceneSetup.EnsureLocalization();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                shell.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
                var clock = Stopwatch.StartNew();
                var ticks = 0L;
                for (var i = 0; i < 40; i++)
                {
                    clock.Restart();
                    Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.Loading));
                    Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.Error));
                    Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.Idle));
                    Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.SingleActive, 1, "A", "B", ""));
                    Pose(shell, MapOperationSnapshot.Fixture(MapOperationStatus.MultipleActive, 2));
                    MapOperationStrip.ClearOverride();
                    shell.RefreshStrip();
                    clock.Stop();
                    ticks += clock.ElapsedTicks;
                    Assert.AreEqual(1, Count<MapCommandShell>(scene));
                    Assert.AreEqual(1, Count<EventSystem>(scene));
                }

                var avgMs = ticks / 40.0 * 1000.0 / Stopwatch.Frequency;
                TestContext.WriteLine("Strip cycle avg ms=" + avgMs.ToString("0.000"));
                Assert.Less(avgMs, 25.0);
            }
            finally
            {
                MapOperationStrip.ClearOverride();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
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

        static void AssertNoDigits(string value)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value));
            for (var i = 0; i < value.Length; i++)
                Assert.IsFalse(char.IsDigit(value[i]), value);
        }

        static Rect Phone()
        {
            return new Rect(186f, 60f, 2496f, 1200f);
        }

        static string Value(StringTableCollection collection, string code, string key)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code == code)
                    return table.GetEntry(key).Value;
            }

            Assert.Fail(code);
            return null;
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name)
                return root;
            for (var i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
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
