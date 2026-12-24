using LogistiCore.EditorTools;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// <see cref="FacilityEffectsSetup.Build"/>: what it adds to a generated Facility scene (particle systems with shared
    /// material assets, the effects driver, the warm sun, haze, the colour grading volume, post-processing on the
    /// Facility camera only) and that shadows stay on the main objects. Builds into a temporary additive scene.
    /// </summary>
    public sealed class FacilityEffectsSetupTests
    {
        Scene _scene;
        Scene _previous;

        [SetUp]
        public void SetUp()
        {
            _previous = SceneManager.GetActiveScene();
            _scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(_scene);
        }

        [TearDown]
        public void TearDown()
        {
            if (_previous.IsValid() && _previous.isLoaded)
                SceneManager.SetActiveScene(_previous);
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        static GameObject Block(string name, Transform parent, bool castShadows)
        {
            var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = name;
            Object.DestroyImmediate(item.GetComponent<Collider>());
            if (parent != null)
                item.transform.SetParent(parent, false);
            item.GetComponent<MeshRenderer>().shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return item;
        }

        [Test]
        public void SoftDot_IsOpaqueInTheMiddleAndClearAtTheEdge()
        {
            var size = FacilityEffectsSetup.SoftDotSize;
            var pixels = FacilityEffectsSetup.SoftDotPixels(size);
            Assert.AreEqual(size * size, pixels.Length);
            Assert.Greater(pixels[size / 2 * size + size / 2].a, 240);
            Assert.AreEqual(0, pixels[0].a, "corner");
            Assert.AreEqual(0, pixels[size / 2 * size].a, "left edge");
            Assert.AreEqual(255, pixels[size / 2 * size + size / 2].r, "white, tinted per particle");
        }

        [Test]
        public void ShadowRule_KeepsTheBuildingRampsAndVehicles_DropsTheRest()
        {
            var warehouse = new GameObject("Warehouse").transform;
            var wall = Block("Wall", warehouse, true);
            var ramp = new GameObject("Ramp 0").transform;
            var canopy = Block("Canopy", ramp, true);
            var parked = new GameObject("ParkedVehicles").transform;
            var parkedTruck = Block("Merged", parked, true);
            var truck = new GameObject("Truck");
            truck.AddComponent<FacilityTruckView>();
            var cab = Block("CabBody", truck.transform, true);
            var forklift = new GameObject("Forklift");
            forklift.AddComponent<FacilityForkliftView>();
            var mast = Block("Mast", forklift.transform, true);
            var trees = new GameObject("Trees").transform;
            var tree = Block("Crown", trees, true);
            var fence = Block("FencePost", null, true);
            var marking = Block("Marking", null, false);

            Assert.IsTrue(FacilityEffectsSetup.KeepsShadow(wall.transform));
            Assert.IsFalse(FacilityEffectsSetup.KeepsShadow(tree.transform));

            var off = FacilityEffectsSetup.LimitShadowCasters(_scene);
            Assert.AreEqual(2, off, "the tree and the fence post");
            Assert.AreEqual(ShadowCastingMode.On, wall.GetComponent<MeshRenderer>().shadowCastingMode);
            Assert.AreEqual(ShadowCastingMode.On, canopy.GetComponent<MeshRenderer>().shadowCastingMode);
            Assert.AreEqual(ShadowCastingMode.On, parkedTruck.GetComponent<MeshRenderer>().shadowCastingMode);
            Assert.AreEqual(ShadowCastingMode.On, cab.GetComponent<MeshRenderer>().shadowCastingMode);
            Assert.AreEqual(ShadowCastingMode.On, mast.GetComponent<MeshRenderer>().shadowCastingMode);
            Assert.AreEqual(ShadowCastingMode.Off, tree.GetComponent<MeshRenderer>().shadowCastingMode);
            Assert.AreEqual(ShadowCastingMode.Off, fence.GetComponent<MeshRenderer>().shadowCastingMode);
            Assert.AreEqual(ShadowCastingMode.Off, marking.GetComponent<MeshRenderer>().shadowCastingMode);
        }

        [Test]
        public void Profile_CoolsAndGradesGently_WithoutBloom()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            try
            {
                FacilityEffectsSetup.ConfigureProfile(profile, null);
                FacilityEffectsSetup.ConfigureProfile(profile, null);
                Assert.AreEqual(3, profile.components.Count, "running twice adds nothing");
                Assert.IsTrue(profile.TryGet<ColorAdjustments>(out var colour));
                Assert.IsTrue(colour.contrast.overrideState);
                Assert.That(colour.contrast.value, NUnit.Framework.Is.InRange(0f, 15f), "light grading");
                Assert.IsTrue(profile.TryGet<WhiteBalance>(out var balance));
                Assert.That(balance.temperature.value, NUnit.Framework.Is.InRange(-12f, -1f), "a touch cooler: blue hour");
                Assert.IsTrue(profile.TryGet<Vignette>(out var vignette));
                Assert.That(vignette.intensity.value, NUnit.Framework.Is.InRange(0.05f, 0.25f));
                Assert.IsFalse(profile.Has<Bloom>(), "no bloom on mobile");
            }
            finally
            {
                foreach (var component in profile.components)
                    Object.DestroyImmediate(component);
                Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void Build_AddsTheEffectsLightAndColourToTheFacilityScene()
        {
            var sunObject = new GameObject("Directional Light");
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Hard;
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.backgroundColor = new Color(0.62f, 0.76f, 0.86f, 1f);
            var site = new GameObject("Site");
            var tree = Block("Tree", null, true);

            FacilityEffectsSetup.Build(site.transform);
            FacilityEffectsSetup.Build(site.transform);

            var effectsRoot = site.transform.Find(FacilityEffectsSetup.EffectsName);
            Assert.IsNotNull(effectsRoot);
            Assert.AreEqual(1, CountChildren(site.transform, FacilityEffectsSetup.EffectsName), "a rebuild replaces, never stacks");
            var effects = effectsRoot.GetComponent<FacilityEffects>();
            Assert.IsNotNull(effects);
            Assert.AreSame(sun, effects.Sun);
            Assert.IsNotNull(effects.PostVolume);
            Assert.IsTrue(effects.PostVolume.GetComponent<Volume>().isGlobal);
            Assert.IsNotNull(effects.PostVolume.GetComponent<Volume>().sharedProfile);
            Assert.IsTrue(AssetDatabase.Contains(effects.PostVolume.GetComponent<Volume>().sharedProfile), "profile is an asset");

            foreach (var system in new[] { effects.Exhaust, effects.Dust, effects.Glow })
            {
                Assert.IsNotNull(system);
                var main = system.main;
                Assert.AreEqual(ParticleSystemSimulationSpace.World, main.simulationSpace, system.name);
                Assert.IsFalse(system.emission.enabled, system.name + " is emitted from script");
                Assert.LessOrEqual(main.maxParticles, FacilityEffects.ExhaustCap, system.name);
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                Assert.IsTrue(AssetDatabase.Contains(renderer.sharedMaterial), system.name + " uses a material asset");
                Assert.AreEqual(ShadowCastingMode.Off, renderer.shadowCastingMode, system.name);
                Assert.IsFalse(renderer.receiveShadows, system.name);
            }

            Assert.AreSame(effects.Exhaust.GetComponent<ParticleSystemRenderer>().sharedMaterial, effects.Dust.GetComponent<ParticleSystemRenderer>().sharedMaterial, "smoke and dust share one material");

            Assert.AreEqual(LightShadows.Soft, sun.shadows);
            Assert.AreEqual(FacilityLight.BlueHour.SunIntensity, sun.intensity, 0.001f);
            Assert.Greater(sun.color.b, sun.color.r, "cool: blue hour");
            Assert.IsTrue(RenderSettings.fog);
            Assert.AreEqual(FogMode.Linear, RenderSettings.fogMode);
            Assert.AreEqual(camera.backgroundColor, RenderSettings.fogColor);
            Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode);

            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            Assert.IsNotNull(data);
            Assert.IsTrue(data.renderPostProcessing, "post-processing on the Facility camera");
            Assert.AreEqual(ShadowCastingMode.Off, tree.GetComponent<MeshRenderer>().shadowCastingMode, "decor casts no shadow");
        }

        [Test]
        public void GeneratedFacilityScene_HasTheEffectsWhenTheHookIsInstalled()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                Assert.Ignore("Exit Play mode to check the facility scene.");
            if (!System.IO.File.Exists(FacilitySceneSetup.ScenePath))
                Assert.Ignore("Run LogistiCore → Facility → Setup and Recreate Facility Scene first.");

            var scene = EditorSceneManager.OpenScene(FacilitySceneSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                FacilityEffects effects = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    effects = root.GetComponentInChildren<FacilityEffects>(true);
                    if (effects != null)
                        break;
                }

                if (effects == null)
                    Assert.Ignore("FacilitySceneSetup does not call FacilityEffectsSetup.Build yet (added at integration).");

                Assert.IsNotNull(effects.Exhaust);
                Assert.IsNotNull(effects.Dust);
                Assert.IsNotNull(effects.Glow);
                Assert.IsNotNull(effects.Sun);
                Assert.IsNotNull(effects.PostVolume);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static int CountChildren(Transform parent, string name)
        {
            var count = 0;
            for (var i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i).name == name)
                    count++;
            }

            return count;
        }
    }
}
