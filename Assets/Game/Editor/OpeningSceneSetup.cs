using System.Collections.Generic;
using LogistiCore.Opening;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.EditorTools
{
    /// <summary>The opening's scene: one camera and <see cref="OpeningView"/>, first in the build; and how its pictures are imported.</summary>
    public static class OpeningSceneSetup
    {
        const string Folder = "Assets/Game/Opening/";
        const string Art = Folder + "Art/";

        [MenuItem("LogistiCore/Opening/Make Scene")]
        public static void EnsureAll()
        {
            Import("OpeningRoad.png", true, TextureWrapMode.Clamp, TextureImporterCompression.CompressedHQ);
            Import("OpeningTruck.png", true, TextureWrapMode.Clamp, TextureImporterCompression.CompressedHQ);
            Import("OpeningWorld.jpg", false, TextureWrapMode.Repeat, TextureImporterCompression.CompressedHQ);
            Import("OpeningLetters.png", true, TextureWrapMode.Clamp, TextureImporterCompression.Uncompressed);
            MakeScene();
            FirstInBuild();
            AssetDatabase.SaveAssets();
        }

        /// <summary>The film mixes display values, so its pictures are read as they are (no sRGB flag).</summary>
        static void Import(string file, bool cutOut, TextureWrapMode wrap, TextureImporterCompression compression)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Art + file);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = cutOut ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = cutOut;
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
            importer.wrapModeU = wrap;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = file == "OpeningWorld.jpg" ? 4 : 1;
            importer.maxTextureSize = 2048;
            importer.textureCompression = compression;
            if (file == "OpeningLetters.png")
            {
                importer.textureType = TextureImporterType.SingleChannel;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.singleChannelComponent = TextureImporterSingleChannelComponent.Alpha;
                importer.SetTextureSettings(settings);
            }

            importer.SaveAndReimport();
        }

        static void MakeScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Opening Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(11f / 255f, 40f / 255f, 51f / 255f, 1f);
            camera.cullingMask = 0;
            camera.orthographic = true;

            var view = new GameObject("Opening").AddComponent<OpeningView>();
            var serialized = new SerializedObject(view);
            Set(serialized, "art.road", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "OpeningRoad.png"));
            Set(serialized, "art.truck", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "OpeningTruck.png"));
            Set(serialized, "art.world", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "OpeningWorld.jpg"));
            Set(serialized, "art.letters", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "OpeningLetters.png"));
            Set(serialized, "art.paint", AssetDatabase.LoadAssetAtPath<Shader>(Folder + "OpeningPaint.shader"));
            Set(serialized, "art.plane", AssetDatabase.LoadAssetAtPath<Shader>(Folder + "OpeningPlane.shader"));
            Set(serialized, "show", AssetDatabase.LoadAssetAtPath<Shader>(Folder + "OpeningShow.shader"));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, OpeningView.ScenePath);
        }

        static void Set(SerializedObject target, string property, Object value)
        {
            if (value == null)
                throw new System.InvalidOperationException("The opening's " + property + " is missing.");
            target.FindProperty(property).objectReferenceValue = value;
        }

        static void FirstInBuild()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(scene => scene.path == OpeningView.ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(OpeningView.ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
