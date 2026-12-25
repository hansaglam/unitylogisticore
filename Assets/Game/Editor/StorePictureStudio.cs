using System;
using System.Collections.Generic;
using LogistiCore.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Editor only: draws the store's Altın, the bar and its piles, from simple shapes (the pack landscapes are
    /// <see cref="EveningPictures"/>). Everything is built in a preview scene, rendered once and thrown away: no
    /// scene, prefab or setting of the project changes. The game shows only the finished pictures.
    /// </summary>
    public static class StorePictureStudio
    {
        // ------------------------------------------------------------------ shapes

        /// <summary>Flat-shaded triangles sorted by colour: one mesh, one material per colour.</summary>
        sealed class Sculpt
        {
            sealed class Part { public readonly List<Vector3> At = new List<Vector3>(); }
            readonly Dictionary<Color32, Part> _parts = new Dictionary<Color32, Part>();
            public Matrix4x4 Turn = Matrix4x4.identity;

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                Color32 key = color;
                if (!_parts.TryGetValue(key, out var part))
                    _parts[key] = part = new Part();
                part.At.Add(Turn.MultiplyPoint3x4(a));
                part.At.Add(Turn.MultiplyPoint3x4(b));
                part.At.Add(Turn.MultiplyPoint3x4(c));
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            {
                Tri(a, b, c, color);
                Tri(a, c, d, color);
            }

            /// <summary>A box standing on <paramref name="foot"/> (the middle of its bottom); the top may be smaller (<paramref name="taper"/>).</summary>
            public void Box(Vector3 foot, Vector3 size, Color color, float yaw = 0f, float taper = 1f, Color? top = null)
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                var h = size * 0.5f;
                Vector3 P(float x, float y, float z) => foot + q * new Vector3(x, y, z);
                var a = P(-h.x, 0, -h.z); var b = P(h.x, 0, -h.z); var c = P(h.x, 0, h.z); var d = P(-h.x, 0, h.z);
                var e = P(-h.x * taper, size.y, -h.z * taper); var f = P(h.x * taper, size.y, -h.z * taper);
                var g = P(h.x * taper, size.y, h.z * taper); var i = P(-h.x * taper, size.y, h.z * taper);
                Quad(a, e, f, b, color); Quad(b, f, g, c, color); Quad(c, g, i, d, color); Quad(d, i, e, a, color);
                Quad(e, i, g, f, top ?? color); Quad(a, b, c, d, color);
            }

            public GameObject Finish(Scene scene, string name, List<UnityEngine.Object> made, float smooth = 0.05f, bool castShadows = true)
            {
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
                made.Add(mesh);
                var all = new List<Vector3>();
                foreach (var part in _parts.Values)
                    all.AddRange(part.At);
                mesh.SetVertices(all);
                mesh.subMeshCount = _parts.Count;
                var materials = new Material[_parts.Count];
                var from = 0; var n = 0;
                foreach (var pair in _parts)
                {
                    var ids = new int[pair.Value.At.Count];
                    for (var i = 0; i < ids.Length; i++) ids[i] = from + i;
                    mesh.SetTriangles(ids, n);
                    from += ids.Length;
                    var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.HideAndDontSave };
                    material.SetColor("_BaseColor", pair.Key);
                    material.SetFloat("_Smoothness", smooth);
                    material.SetFloat("_Metallic", 0f);
                    made.Add(material);
                    materials[n++] = material;
                }

                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var item = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(item, scene);
                item.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = item.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                made.Add(item);
                return item;
            }
        }

        static Color C(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f);

        // ------------------------------------------------------------------ the stage

        sealed class Stage : IDisposable
        {
            public readonly Scene Scene = EditorSceneManager.NewPreviewScene();
            public readonly List<UnityEngine.Object> Made = new List<UnityEngine.Object>();
            public readonly Camera Camera;
            public readonly Light Sun;

            public Stage()
            {
                var camera = new GameObject("StoreCamera") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(camera, Scene);
                Made.Add(camera);
                Camera = camera.AddComponent<Camera>();
                Camera.scene = Scene;
                Camera.cameraType = CameraType.Game;
                Camera.enabled = false;
                Camera.allowHDR = false;
                Camera.nearClipPlane = 0.5f;
                Camera.farClipPlane = 900f;
                var data = camera.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.SetRenderer(1);
                data.renderPostProcessing = false;
                data.renderShadows = true;
                var sun = new GameObject("StoreSun") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(sun, Scene);
                Made.Add(sun);
                Sun = sun.AddComponent<Light>();
                Sun.type = LightType.Directional;
                Sun.shadows = LightShadows.Soft;
                Sun.shadowStrength = 0.75f;
                Sun.shadowBias = 0.6f;
                Sun.shadowNormalBias = 0.8f;
            }

            public void Light(Vector3 euler, Color color, float intensity, Color sky, Color equator, Color ground)
            {
                Sun.transform.rotation = Quaternion.Euler(euler);
                Sun.color = color;
                Sun.intensity = intensity;
                _sky = sky; _equator = equator; _ground = ground;
            }

            Color _sky, _equator, _ground;
            public void Look(Vector3 from, Vector3 at, float fov)
            {
                Camera.transform.position = from;
                Camera.transform.rotation = Quaternion.LookRotation(at - from, Vector3.up);
                Camera.fieldOfView = fov;
            }

            public Color32[] Shoot(int width, int height, int over)
            {
                var w = width * over; var h = height * over;
                var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Camera.clearFlags = CameraClearFlags.SolidColor;
                Camera.backgroundColor = new Color(0, 0, 0, 0);
                Camera.targetTexture = target;
                Unsupported.SetOverrideLightingSettings(Scene);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = _sky;
                RenderSettings.ambientEquatorColor = _equator;
                RenderSettings.ambientGroundColor = _ground;
                RenderSettings.fog = false;
                RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
                RenderSettings.reflectionIntensity = 0f;
                var async = ShaderUtil.allowAsyncCompilation;
                ShaderUtil.allowAsyncCompilation = false;
                try { Camera.Render(); }
                finally { ShaderUtil.allowAsyncCompilation = async; Unsupported.RestoreOverrideLightingSettings(); }

                var before = RenderTexture.active;
                RenderTexture.active = target;
                var big = new Texture2D(w, h, TextureFormat.RGBA32, false);
                big.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                big.Apply();
                RenderTexture.active = before;
                Camera.targetTexture = null;
                var from = big.GetPixels32();
                UnityEngine.Object.DestroyImmediate(big);
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                var result = new Color32[width * height];
                for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (var j = 0; j < over; j++)
                    for (var i = 0; i < over; i++)
                    {
                        var p = from[(y * over + j) * w + x * over + i];
                        var k = p.a / 255f;
                        r += p.r * k; g += p.g * k; b += p.b * k; a += k;
                    }

                    result[y * width + x] = a <= 0.0001f ? new Color32(0, 0, 0, 0)
                        : new Color32((byte)Mathf.Clamp(r / a + 0.5f, 0, 255), (byte)Mathf.Clamp(g / a + 0.5f, 0, 255), (byte)Mathf.Clamp(b / a + 0.5f, 0, 255), (byte)Mathf.Clamp(a / (over * over) * 255f + 0.5f, 0, 255));
                }

                return result;
            }

            public void Dispose()
            {
                for (var i = Made.Count - 1; i >= 0; i--)
                    if (Made[i] != null) UnityEngine.Object.DestroyImmediate(Made[i]);
                EditorSceneManager.ClosePreviewScene(Scene);
            }
        }

        static void Save(string path, Color32[] pixels, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, path.EndsWith(".jpg", StringComparison.Ordinal) ? texture.EncodeToJPG(93) : texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }

        // ------------------------------------------------------------------ Altın: one bar, and piles of them

        /// <summary>
        /// One gold bar, long side along X, standing on <paramref name="foot"/>. The face colours are given, not left to the
        /// light alone: a pale top, a full front and a deep end keep the bar readable at 16 points.
        /// </summary>
        static void Bar(Sculpt s, Vector3 foot, float yaw, bool sign = false)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 P(float x, float y, float z) => foot + q * new Vector3(x, y, z);
            // The sign's bar is stubbier than a pile's, so it fills its square at 16 points.
            var l = sign ? 0.98f : 1.12f; var w = sign ? 0.66f : 0.56f; var h = sign ? 0.86f : 0.62f; var tl = sign ? 0.72f : 0.86f; var tw = sign ? 0.38f : 0.33f; const float e = 0.07f;
            var top = C(0xFFE98A); var rim = C(0xFFF6C4); var front = C(0xFFCB2E); var back = C(0xE0A012); var end = C(0xD08A0C);
            // The sides, up to a thin bright bevel round the top.
            Vector3 A(float x, float z) => P(x * l, 0f, z * w);
            Vector3 B(float x, float z) => P(x * tl, h, z * tw);
            Vector3 D(float x, float z) => P(x * (tl - e), h + e * 0.55f, z * (tw - e));
            var c = new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) };
            var side = new[] { front, end, back, end };
            for (var i = 0; i < 4; i++)
            {
                var (x0, z0) = c[i]; var (x1, z1) = c[(i + 1) % 4];
                s.Quad(A(x0, z0), B(x0, z0), B(x1, z1), A(x1, z1), side[i]);
                s.Quad(B(x0, z0), D(x0, z0), D(x1, z1), B(x1, z1), rim);
            }

            s.Quad(D(-1, -1), D(-1, 1), D(1, 1), D(1, -1), top);
            s.Quad(A(-1, -1), A(1, -1), A(1, 1), A(-1, 1), end);
        }

        static void GoldLight(Stage stage)
        {
            stage.Light(new Vector3(52f, 24f, 0f), C(0xFFF9EA), 1.15f, C(0xB9BDC4), C(0x8F8A80), C(0x5E4A2A));
        }

        static void Aim(Stage stage, Vector3 at, float yaw, float pitch, float size)
        {
            var turn = Quaternion.Euler(pitch, yaw, 0f);
            stage.Camera.orthographic = true;
            stage.Camera.orthographicSize = size;
            stage.Look(at - turn * Vector3.forward * 30f, at, 20f);
        }

        /// <summary>The Altın sign: one bar, seen from a little above, turned so its front and one end show.</summary>
        public static void Sign(string path, int size, float yaw, float pitch, float fit)
        {
            using (var stage = new Stage())
            {
                GoldLight(stage);
                var bar = new Sculpt();
                Bar(bar, Vector3.zero, 0f, true);
                bar.Finish(stage.Scene, "Bar", stage.Made, 0.2f);
                Aim(stage, new Vector3(0f, 0.42f, 0f), yaw, pitch, fit);
                Save(path, stage.Shoot(size, size, 4), size, size);
            }
        }

        /// <summary>A pile: one bar for every ten Altın (ten open one city): 2, 5 and 13 bars.</summary>
        public static void Pile(string path, int bars, int width, int height, float fit, Vector3 at)
        {
            using (var stage = new Stage())
            {
                GoldLight(stage);
                var pile = new Sculpt();
                const float up = 0.665f, dz = 1.16f, dx = 2.3f;
                if (bars == 2) { Bar(pile, new Vector3(0f, 0f, 0f), 0f); Bar(pile, new Vector3(0.1f, up, 0.02f), 62f); }
                else if (bars == 5)
                {
                    for (var i = -1; i <= 1; i++) Bar(pile, new Vector3(0f, 0f, i * dz), 0f);
                    for (var i = 0; i < 2; i++) Bar(pile, new Vector3(0.03f, up, (i - 0.5f) * dz), 0f);
                }
                else
                {
                    for (var j = 0; j < 2; j++) for (var i = -1; i <= 1; i++) Bar(pile, new Vector3((j - 0.5f) * dx, 0f, i * dz), 0f);
                    for (var j = 0; j < 2; j++) for (var i = 0; i < 2; i++) Bar(pile, new Vector3((j - 0.5f) * dx, up, (i - 0.5f) * dz), 0f);
                    for (var j = 0; j < 2; j++) Bar(pile, new Vector3((j - 0.5f) * dx * 0.98f, up * 2f, 0f), 0f);
                    Bar(pile, new Vector3(0.05f, up * 3f, 0f), 0f);
                }

                pile.Finish(stage.Scene, "Pile", stage.Made, 0.2f);
                Aim(stage, at, 28f, 24f, fit);
                Save(path, stage.Shoot(width, height, 4), width, height);
            }
        }

        static void Gold(string folder)
        {
            Sign(folder + "/gold.png", 192, 28f, 26f, 1.2f);
            Pile(folder + "/gold_20.png", 2, 480, 320, 2.2f, new Vector3(0f, 0.95f, 0f));
            Pile(folder + "/gold_50.png", 5, 480, 320, 2.2f, new Vector3(0f, 0.95f, 0f));
            Pile(folder + "/gold_130.png", 13, 480, 320, 2.2f, new Vector3(0f, 0.95f, 0f));
        }

        // ------------------------------------------------------------------ files

        public const string Folder = "Assets/Game/Map/Resources/" + MapPackPictures.Folder;

        [MenuItem("LogistiCore/Store/Draw Gold Pictures")]
        public static void DrawAll()
        {
            Gold(Folder.TrimEnd('/'));
            AssetDatabase.Refresh();
            foreach (var name in new[] { "gold.png", "gold_20.png", "gold_50.png", "gold_130.png" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + name);
                importer.textureType = TextureImporterType.Default;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                // The sign and the piles are shown much smaller than they are drawn on a small screen.
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
        }
    }
}
