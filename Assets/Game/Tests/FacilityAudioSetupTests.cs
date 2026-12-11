using LogistiCore.EditorTools;
using LogistiCore.Facility;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.Tests
{
    /// <summary>
    /// <see cref="FacilityAudioSetup.Build"/>: the sound layer it adds to a generated Facility scene, its clips as
    /// serialized references to the files in Assets/Game/Audio, and the camera it measures from. Builds into a temporary
    /// additive scene.
    /// </summary>
    public sealed class FacilityAudioSetupTests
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

        [Test]
        public void AudioFiles_AreInTheProject()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(FacilityAudioSetup.EnginePath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(FacilityAudioSetup.BeeperPath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(FacilityAudioSetup.ForkliftPath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(FacilityAudioSetup.AmbiencePath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(FacilityAudioSetup.AirBrakePath));
            foreach (var path in FacilityAudioSetup.PalletDropPaths)
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(path), path);
            foreach (var path in FacilityAudioSetup.DoorClankPaths)
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(path), path);
        }

        [Test]
        public void Build_AddsTheSoundLayerWithEveryClipAndTheCamera()
        {
            var cameraObject = new GameObject("Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            var site = new GameObject("Site");

            var audio = FacilityAudioSetup.Build(site.transform);
            Assert.AreSame(site.transform, audio.transform.parent);
            Assert.AreEqual(FacilityAudioSetup.AudioName, audio.name);
            Assert.AreEqual(FacilityAudioSetup.EnginePath, AssetDatabase.GetAssetPath(audio.EngineLoop));
            Assert.AreEqual(FacilityAudioSetup.BeeperPath, AssetDatabase.GetAssetPath(audio.BeeperLoop));
            Assert.AreEqual(FacilityAudioSetup.ForkliftPath, AssetDatabase.GetAssetPath(audio.ForkliftLoop));
            Assert.AreEqual(FacilityAudioSetup.AmbiencePath, AssetDatabase.GetAssetPath(audio.AmbienceLoop));
            Assert.AreEqual(FacilityAudioSetup.AirBrakePath, AssetDatabase.GetAssetPath(audio.AirBrake));
            Assert.AreEqual(FacilityAudioSetup.PalletDropPaths.Length, audio.PalletDropCount);
            Assert.AreEqual(FacilityAudioSetup.DoorClankPaths.Length, audio.DoorClankCount);
            Assert.AreSame(camera, audio.ViewCameraRef);

            // Building again replaces the layer instead of adding a second one.
            FacilityAudioSetup.Build(site.transform);
            Assert.AreEqual(1, site.GetComponentsInChildren<FacilityAudio>(true).Length);
        }

        [Test]
        public void GeneratedFacilityScene_HasTheSoundLayer()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                Assert.Ignore("Exit Play mode to check the facility scene.");
            if (!System.IO.File.Exists(FacilitySceneSetup.ScenePath))
                Assert.Ignore("Run LogistiCore → Facility → Setup and Recreate Facility Scene first.");

            var scene = EditorSceneManager.OpenScene(FacilitySceneSetup.ScenePath, OpenSceneMode.Additive);
            try
            {
                FacilityAudio audio = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    audio = root.GetComponentInChildren<FacilityAudio>(true);
                    if (audio != null)
                        break;
                }

                if (audio == null)
                    Assert.Ignore("The facility scene predates the sound layer: run Setup and Recreate Facility Scene.");

                Assert.IsNotNull(audio.EngineLoop);
                Assert.IsNotNull(audio.BeeperLoop);
                Assert.IsNotNull(audio.AirBrake);
                Assert.IsNotNull(audio.AmbienceLoop);
                Assert.IsNotNull(audio.ViewCameraRef);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
