using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// LogistiCore/Map/Bake Türkiye Network: bakes data/geo (İ2 city catalog and road network) into
    /// <see cref="MapTurkeyNetworkBake.OutputPath"/> and seeds the city names into the Map tables.
    /// Setup World Map runs the same bake. Deterministic: an unchanged data/geo leaves the file untouched.
    /// </summary>
    public static class MapTurkeyNetworkMenu
    {
        [MenuItem("LogistiCore/Map/Bake Türkiye Network")]
        public static void BakeFromMenu()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[LogistiCore] Exit Play mode before baking the Türkiye network.");
                return;
            }

            var changed = EnsureBaked();
            AssetDatabase.SaveAssets();
            Debug.Log(changed
                ? "[LogistiCore] Türkiye network baked; Unity recompiles the map catalog."
                : "[LogistiCore] Türkiye network is up to date.");
        }

        /// <summary>Bakes when the committed catalog differs from data/geo. Returns true when it wrote the file.</summary>
        public static bool EnsureBaked()
        {
            var root = ProjectRoot();
            var cities = File.ReadAllText(Path.Combine(root, MapTurkeyNetworkBake.CitiesJsonPath), Encoding.UTF8);
            var roads = File.ReadAllText(Path.Combine(root, MapTurkeyNetworkBake.RoadsJsonPath), Encoding.UTF8);
            var network = MapTurkeyNetworkBake.Read(cities, roads);
            var text = MapTurkeyNetworkBake.Write(network);
            MapSceneSetup.SeedCityNames(network);

            var output = Path.Combine(root, MapTurkeyNetworkBake.OutputPath);
            if (File.Exists(output) && string.Equals(File.ReadAllText(output, Encoding.UTF8), text, StringComparison.Ordinal))
                return false;

            File.WriteAllText(output, text, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(MapTurkeyNetworkBake.OutputPath, ImportAssetOptions.ForceUpdate);
            return true;
        }

        static string ProjectRoot()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }
    }
}
