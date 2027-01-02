using System;
using System.Collections.Generic;
using System.IO;
using LogistiCore.Facility;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Adds the Facility's effects, light and colour to a freshly generated Facility scene (<see cref="Build"/>, called
    /// once at the end of <see cref="FacilitySceneSetup"/>'s scene build): exhaust, dust and dock-light glow particle
    /// systems driven by <see cref="FacilityEffects"/>, the sun with soft shadows kept to the main objects (building, ramps,
    /// trucks, forklift), ambient light with a light haze, and a gentle colour grading volume. The values are
    /// <see cref="FacilityLight.BlueHour"/>'s.
    /// <para>
    /// Only the Facility scene changes. The post-processing runs on the Facility camera's own Universal renderer
    /// (<see cref="FacilitySceneSetup.RendererPath"/>, which already carries post-process data); the world map's 2D
    /// renderer, the pipeline asset and the other scenes' cameras (post-processing off) are untouched. Generated
    /// assets (one soft dot texture, two particle materials, one volume profile) live in <see cref="GeneratedFolder"/>
    /// and are rewritten in place, keeping their GUIDs.
    /// </para>
    /// </summary>
    public static class FacilityEffectsSetup
    {
        public const string EffectsFolder = "Assets/Game/Facility/Effects";
        public const string GeneratedFolder = EffectsFolder + "/Generated";
        public const string SoftDotPath = GeneratedFolder + "/FacilitySoftDot.png";
        public const string SmokeMaterialPath = GeneratedFolder + "/FacilitySmoke.mat";
        public const string GlowMaterialPath = GeneratedFolder + "/FacilityGlow.mat";
        public const string LampMaterialPath = GeneratedFolder + "/FacilityRampLamp.mat";
        public const string ProfilePath = GeneratedFolder + "/FacilityPostProfile.asset";

        public const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";

        public const string EffectsName = "Effects";
        public const string ExhaustName = "Exhaust";
        public const string DustName = "Dust";
        public const string GlowName = "DockGlow";
        public const string VolumeName = "FacilityPostVolume";

        public const int SoftDotSize = 64;

        /// <summary>
        /// The warm light of a ramp's lamp on the wall, the dock floor and the ground (no real light). Laid over them brighter
        /// than white rather than added: added to the blue ground it turned pink.
        /// </summary>
        public static readonly Color RampLampColor = new Color(1.35f, 0.92f, 0.45f, 0.5f);

        static FacilityLight Look => FacilityLight.BlueHour;

        /// <summary>
        /// Root and folder names whose renderers keep casting shadows: the building, the ramps (doors and canopies are
        /// part of the building), and the parked trucks. Live trucks and forklifts are recognised by their components.
        /// </summary>
        static readonly string[] ShadowRoots = { "Warehouse", "Ramp ", "ParkedVehicles", "Wing", "ColdRoom" };

        /// <summary>Adds the effects, light and colour setup to the scene that holds <paramref name="siteRoot"/>.</summary>
        public static void Build(Transform siteRoot)
        {
            if (siteRoot == null)
                throw new ArgumentNullException(nameof(siteRoot));

            var scene = siteRoot.gameObject.scene;
            EnsureFolder(GeneratedFolder);
            var dot = EnsureSoftDot();
            var smoke = EnsureParticleMaterial(SmokeMaterialPath, dot, additive: false);
            var glow = EnsureParticleMaterial(GlowMaterialPath, dot, additive: true);
            var profile = EnsureProfile();

            var sun = FindSun(scene);
            if (sun != null)
                ConfigureSun(sun);
            var camera = FindCamera(scene);
            if (camera != null)
                ConfigureCamera(camera);
            ConfigureEnvironment(sun, camera);

            LimitShadowCasters(scene);

            var existing = siteRoot.Find(EffectsName);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var root = new GameObject(EffectsName);
            root.transform.SetParent(siteRoot, false);
            var exhaust = CreateSystem(ExhaustName, root.transform, smoke, FacilityEffects.ExhaustCap, 1.6f, 2.4f, 0.55f, 0.9f, 2.6f, 0f);
            var dust = CreateSystem(DustName, root.transform, smoke, FacilityEffects.DustCap, 0.8f, 1.3f, 0.6f, 1.0f, 2.2f, 0.35f);
            var dockGlow = CreateGlow(root.transform, glow);
            var volume = CreateVolume(root.transform, profile);

            var effects = root.AddComponent<FacilityEffects>();
            effects.Configure(exhaust, dust, dockGlow, sun, volume, camera);
            WireBuildMode(scene, effects);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The build mode's and the growth stages' appear effect puts its dust and flash into these effects (13 and 24 December).</summary>
        static void WireBuildMode(Scene scene, FacilityEffects effects)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var buildMode in root.GetComponentsInChildren<FacilityBuildMode>(true))
                {
                    buildMode.ConfigureEffects(effects);
                    EditorUtility.SetDirty(buildMode);
                }

                foreach (var growth in root.GetComponentsInChildren<FacilityGrowthView>(true))
                {
                    growth.ConfigureEffects(effects);
                    EditorUtility.SetDirty(growth);
                }
            }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static string AbsoluteAsset(string assetPath)
        {
            return Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, assetPath);
        }

        /// <summary>White round dot whose alpha falls off smoothly to the edge: the shared particle sprite.</summary>
        internal static Color32[] SoftDotPixels(int size)
        {
            var pixels = new Color32[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x + 0.5f - half) / half;
                    var dy = (y + 0.5f - half) / half;
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var falloff = Mathf.Clamp01(1f - r);
                    var alpha = falloff * falloff * (3f - 2f * falloff);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            return pixels;
        }

        static Texture2D EnsureSoftDot()
        {
            if (!File.Exists(AbsoluteAsset(SoftDotPath)))
            {
                var texture = new Texture2D(SoftDotSize, SoftDotSize, TextureFormat.RGBA32, false);
                texture.SetPixels32(SoftDotPixels(SoftDotSize));
                texture.Apply(false);
                File.WriteAllBytes(AbsoluteAsset(SoftDotPath), texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(SoftDotPath, ImportAssetOptions.ForceSynchronousImport);
            }

            if (AssetImporter.GetAtPath(SoftDotPath) is TextureImporter importer)
            {
                var changed = importer.textureType != TextureImporterType.Default
                    || importer.wrapMode != TextureWrapMode.Clamp
                    || !importer.alphaIsTransparency
                    || importer.isReadable
                    || !importer.mipmapEnabled
                    || importer.maxTextureSize != SoftDotSize;
                if (changed)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = true;
                    importer.isReadable = false;
                    importer.maxTextureSize = SoftDotSize;
                    importer.SaveAndReimport();
                }
            }

            var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(SoftDotPath);
            if (asset == null)
                throw new InvalidOperationException("The particle texture could not be written to " + SoftDotPath + ".");
            return asset;
        }

        /// <summary>The ramp lamps' material: the soft dot in the lamp's warm colour.</summary>
        internal static Material EnsureLampMaterial()
        {
            EnsureFolder(GeneratedFolder);
            var material = EnsureParticleMaterial(LampMaterialPath, EnsureSoftDot(), additive: false);
            material.SetColor("_BaseColor", RampLampColor);
            EditorUtility.SetDirty(material);
            return material;
        }

        public const string HeadlightMaterialPath = GeneratedFolder + "/FacilityHeadlight.mat";

        /// <summary>A truck's headlights on the ground before it: nearly white and weaker than the ramps' lamps.</summary>
        public static readonly Color HeadlightColor = new Color(1.1f, 1f, 0.78f, 0.34f);

        /// <summary>The headlights' light: the soft dot, alpha blended like the ramp lamps'.</summary>
        internal static Material EnsureHeadlightMaterial()
        {
            EnsureFolder(GeneratedFolder);
            var material = EnsureParticleMaterial(HeadlightMaterialPath, EnsureSoftDot(), additive: false);
            material.SetColor("_BaseColor", HeadlightColor);
            EditorUtility.SetDirty(material);
            return material;
        }

        public const string StreetLightMaterialPath = GeneratedFolder + "/FacilityStreetLight.mat";

        /// <summary>A street lamp's light on the ground: cool and weak, so the warm ramps stay the brightest place.</summary>
        public static readonly Color StreetLightColor = new Color(0.62f, 0.74f, 0.95f, 0.26f);

        /// <summary>The street lamps' light: the soft dot, alpha blended like the ramp lamps' but cool.</summary>
        internal static Material EnsureStreetLightMaterial()
        {
            EnsureFolder(GeneratedFolder);
            var material = EnsureParticleMaterial(StreetLightMaterialPath, EnsureSoftDot(), additive: false);
            material.SetColor("_BaseColor", StreetLightColor);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>A transparent URP particle material (alpha blended, or additive for the glow), as an asset.</summary>
        static Material EnsureParticleMaterial(string path, Texture texture, bool additive)
        {
            var shader = Shader.Find(ParticleShader);
            if (shader == null)
                throw new InvalidOperationException("The URP particle shader '" + ParticleShader + "' was not found.");

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            ConfigureParticleMaterial(material, texture, additive);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static void ConfigureParticleMaterial(Material material, Texture texture, bool additive)
        {
            material.SetTexture("_BaseMap", texture);
            material.mainTexture = texture;
            material.SetColor("_BaseColor", Color.white);
            SetIfPresent(material, "_Surface", 1f);
            SetIfPresent(material, "_Blend", additive ? 2f : 0f);
            SetIfPresent(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
            SetIfPresent(material, "_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            SetIfPresent(material, "_SrcBlendAlpha", (float)BlendMode.One);
            SetIfPresent(material, "_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            SetIfPresent(material, "_ZWrite", 0f);
            SetIfPresent(material, "_SoftParticlesEnabled", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_SOFTPARTICLES_ON");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.enableInstancing = false;
        }

        static void SetIfPresent(Material material, string property, float value)
        {
            if (material.HasProperty(property))
                material.SetFloat(property, value);
        }

        /// <summary>The colour grading profile: a touch cooler, a little more contrast, a faint vignette. No bloom.</summary>
        static VolumeProfile EnsureProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            ConfigureProfile(profile, component => AssetDatabase.AddObjectToAsset(component, profile));
            EditorUtility.SetDirty(profile);
            return profile;
        }

        internal static void ConfigureProfile(VolumeProfile profile, Action<VolumeComponent> added)
        {
            var colour = Ensure<ColorAdjustments>(profile, added);
            colour.postExposure.Override(Look.Exposure);
            colour.contrast.Override(Look.Contrast);
            colour.saturation.Override(Look.Saturation);
            colour.colorFilter.Override(Look.Filter);

            var balance = Ensure<WhiteBalance>(profile, added);
            balance.temperature.Override(Look.Temperature);

            var vignette = Ensure<Vignette>(profile, added);
            vignette.intensity.Override(Look.Vignette);
            vignette.smoothness.Override(0.45f);
        }

        static T Ensure<T>(VolumeProfile profile, Action<VolumeComponent> added) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var component))
                return component;
            component = profile.Add<T>(false);
            component.name = typeof(T).Name;
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            added?.Invoke(component);
            return component;
        }

        static Light FindSun(Scene scene)
        {
            if (RenderSettings.sun != null && RenderSettings.sun.gameObject.scene == scene)
                return RenderSettings.sun;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    if (light.type == LightType.Directional)
                        return light;
                }
            }

            return null;
        }

        internal static void ConfigureSun(Light sun)
        {
            sun.transform.rotation = Quaternion.Euler(Look.SunEuler);
            sun.color = Look.Sun;
            sun.intensity = Look.SunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = Look.ShadowStrength;
        }

        /// <summary>Trilight ambient and a light linear haze in the camera's sky colour. Applies to the active scene.</summary>
        static void ConfigureEnvironment(Light sun, Camera camera)
        {
            if (sun != null)
                RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Look.AmbientSky;
            RenderSettings.ambientEquatorColor = Look.AmbientEquator;
            RenderSettings.ambientGroundColor = Look.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = Look.FogStart;
            RenderSettings.fogEndDistance = Look.FogEnd;
            RenderSettings.fogColor = camera != null ? camera.backgroundColor : Look.Sky;
        }

        static Camera FindCamera(Scene scene)
        {
            Camera fallback = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                {
                    if (camera.CompareTag("MainCamera"))
                        return camera;
                    if (fallback == null)
                        fallback = camera;
                }
            }

            return fallback;
        }

        /// <summary>Post-processing on for the Facility camera only (its renderer is the Facility's Universal renderer).</summary>
        static void ConfigureCamera(Camera camera)
        {
            var data = camera.GetComponent<UniversalAdditionalCameraData>();
            if (data == null)
                data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            data.stopNaN = false;
            data.dithering = false;
        }

        /// <summary>True when the renderer under <paramref name="item"/> is part of a main object that keeps its shadow.</summary>
        internal static bool KeepsShadow(Transform item)
        {
            for (var t = item; t != null; t = t.parent)
            {
                if (t.GetComponent<FacilityTruckView>() != null || t.GetComponent<FacilityForkliftView>() != null)
                    return true;
                for (var i = 0; i < ShadowRoots.Length; i++)
                {
                    if (t.name.StartsWith(ShadowRoots[i], StringComparison.Ordinal))
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Leaves shadows on the main objects only: every other renderer (fence, trees, pallets, workers, barriers, booth)
        /// stops casting. Returns how many were switched off. Fewer casters also make the shadow pass cheaper.
        /// </summary>
        internal static int LimitShadowCasters(Scene scene)
        {
            var off = 0;
            var renderers = new List<MeshRenderer>();
            foreach (var root in scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(true, renderers);
                for (var i = 0; i < renderers.Count; i++)
                {
                    var renderer = renderers[i];
                    if (renderer.shadowCastingMode == ShadowCastingMode.Off || KeepsShadow(renderer.transform))
                        continue;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    off++;
                }
            }

            return off;
        }

        static ParticleSystem CreateSystem(
            string name,
            Transform parent,
            Material material,
            int cap,
            float lifeMin,
            float lifeMax,
            float sizeMin,
            float sizeMax,
            float grow,
            float shapeRadius)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            var system = item.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.duration = 5f;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0f;
            main.maxParticles = cap;
            main.cullingMode = ParticleSystemCullingMode.Automatic;

            var emission = system.emission;
            emission.enabled = false;

            var shape = system.shape;
            shape.enabled = shapeRadius > 0f;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Max(0.01f, shapeRadius);

            var colour = system.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = new ParticleSystem.MinMaxGradient(fade);

            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, grow));

            var rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

            ConfigureRenderer(item.GetComponent<ParticleSystemRenderer>(), material);
            return system;
        }

        static ParticleSystem CreateGlow(Transform parent, Material material)
        {
            var item = new GameObject(GlowName);
            item.transform.SetParent(parent, false);
            var system = item.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.duration = 5f;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 10f;
            main.startSpeed = 0f;
            main.startSize = FacilityEffects.GlowSize;
            main.maxParticles = FacilityEffects.MaxGlowParticles;
            main.cullingMode = ParticleSystemCullingMode.Automatic;

            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            ConfigureRenderer(item.GetComponent<ParticleSystemRenderer>(), material);
            return system;
        }

        static void ConfigureRenderer(ParticleSystemRenderer renderer, Material material)
        {
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.maxParticleSize = 0.25f;
        }

        static GameObject CreateVolume(Transform parent, VolumeProfile profile)
        {
            var item = new GameObject(VolumeName);
            item.transform.SetParent(parent, false);
            var volume = item.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            return item;
        }
    }
}
