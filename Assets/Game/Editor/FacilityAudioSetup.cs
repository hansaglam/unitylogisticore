using System;
using LogistiCore.Facility;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Adds the Facility's scene sound to a freshly generated Facility scene (<see cref="Build"/>, called once at the end of
    /// <see cref="FacilitySceneSetup"/>'s scene build, after the effects): an "Audio" object under the site with
    /// <see cref="FacilityAudio"/>, whose clips are serialized references to the files in <see cref="AudioFolder"/> (added
    /// 13 December, see docs/design/ses-adaylari.md). Nothing is loaded from Resources at run time. The audio files and
    /// their import settings are not changed here.
    /// </summary>
    public static class FacilityAudioSetup
    {
        public const string AudioFolder = "Assets/Game/Audio";
        public const string AudioName = "Audio";

        public const string EnginePath = AudioFolder + "/Sfx/sfx_engine_idle_gen_loop_01.wav";
        public const string BeeperPath = AudioFolder + "/Sfx/sfx_reverse_beeper_gen_loop_01.wav";
        public const string ForkliftPath = AudioFolder + "/Sfx/sfx_forklift_motor_gen_loop_01.wav";
        public const string AmbiencePath = AudioFolder + "/Ambience/amb_warehouse_gen_loop_01.wav";
        public const string AirBrakePath = AudioFolder + "/Sfx/sfx_air_brake_gen_01.wav";

        public static readonly string[] PalletDropPaths =
        {
            AudioFolder + "/Sfx/sfx_pallet_drop_01.ogg",
            AudioFolder + "/Sfx/sfx_pallet_drop_02.ogg",
            AudioFolder + "/Sfx/sfx_pallet_drop_03.ogg",
            AudioFolder + "/Sfx/sfx_pallet_drop_04.ogg",
            AudioFolder + "/Sfx/sfx_pallet_drop_05.ogg"
        };

        public static readonly string[] DoorClankPaths =
        {
            AudioFolder + "/Sfx/sfx_metal_clank_01.ogg",
            AudioFolder + "/Sfx/sfx_metal_clank_02.ogg",
            AudioFolder + "/Sfx/sfx_metal_clank_03.ogg"
        };

        /// <summary>Adds the sound layer to the scene that holds <paramref name="siteRoot"/>, replacing an earlier one.</summary>
        public static FacilityAudio Build(Transform siteRoot)
        {
            if (siteRoot == null)
                throw new ArgumentNullException(nameof(siteRoot));

            var existing = siteRoot.Find(AudioName);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            var root = new GameObject(AudioName);
            root.transform.SetParent(siteRoot, false);
            var audio = root.AddComponent<FacilityAudio>();
            audio.Configure(
                Clip(EnginePath),
                Clip(BeeperPath),
                Clip(ForkliftPath),
                Clip(AmbiencePath),
                Clip(AirBrakePath),
                Clips(PalletDropPaths),
                Clips(DoorClankPaths),
                FindCamera(siteRoot.gameObject.scene));
            EditorUtility.SetDirty(audio);
            return audio;
        }

        static AudioClip Clip(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null)
                throw new InvalidOperationException("The Facility sound " + path + " was not found.");
            return clip;
        }

        static AudioClip[] Clips(string[] paths)
        {
            var clips = new AudioClip[paths.Length];
            for (var i = 0; i < paths.Length; i++)
                clips[i] = Clip(paths[i]);
            return clips;
        }

        static Camera FindCamera(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;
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
    }
}
