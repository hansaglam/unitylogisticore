using LogistiCore.Map;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Play Mode demo of the map's route lines: one route of every transport mode between real cities (road
    /// Ankara–İstanbul, rail Ankara–İzmir, sea Antalya–İzmir, air İstanbul–Diyarbakır), drawn in with their
    /// vehicles. No session, delivery or backend is involved; nothing is sent. v2.0 deliveries use road only.
    /// </summary>
    static class MapRouteDemoMenu
    {
        const string Root = "LogistiCore/UI/";

        [MenuItem(Root + "Demo Route Lines (Play Mode)")]
        static void ShowDemo()
        {
            var layer = Layer();
            if (layer != null)
                layer.ShowDemo();
        }

        [MenuItem(Root + "Clear Demo Route Lines (Play Mode)")]
        static void ClearDemo()
        {
            var layer = Layer();
            if (layer != null)
                layer.ClearDemo();
        }

        [MenuItem(Root + "Demo Route Lines (Play Mode)", true)]
        [MenuItem(Root + "Clear Demo Route Lines (Play Mode)", true)]
        static bool InPlay()
        {
            return Application.isPlaying && SceneManager.GetActiveScene().path == MapRibbonPresenter.MapScenePath;
        }

        static MapRouteLayer Layer()
        {
            var layer = MapRouteLayer.AttachTo(SceneManager.GetActiveScene());
            if (layer == null)
                Debug.LogWarning("LogistiCore: open the World Map in Play Mode to see the route demo.");
            return layer;
        }
    }
}
