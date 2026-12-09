using LogistiCore.UI;
using UnityEditor;
using UnityEngine;

namespace LogistiCore.EditorTools
{
    /// <summary>
    /// Play Mode demo triggers for the reward popup, the level-up screen and the first-run guide, on whichever
    /// screen is open (World Map, Company or Facility). No session or backend is needed: the demo moments carry
    /// sample values and say "Demo" on screen. Nothing is sent and no game state changes.
    /// </summary>
    static class RewardDemoMenu
    {
        const string Root = "LogistiCore/UI/";

        [MenuItem(Root + "Demo Reward Popup (Play Mode)")]
        static void DemoReward()
        {
            var overlay = Overlay();
            if (overlay != null)
                overlay.Show(RewardMoments.DemoReward());
        }

        [MenuItem(Root + "Demo Level-Up Screen (Play Mode)")]
        static void DemoLevelUp()
        {
            var overlay = Overlay();
            if (overlay != null)
                overlay.Show(RewardMoments.DemoLevelUp());
        }

        [MenuItem(Root + "Show Game Guide (Play Mode)")]
        static void ShowGuide()
        {
            var root = ScreenRoot();
            var guide = root != null ? AppTutorial.Attach(root) : null;
            if (guide != null)
                guide.Open();
        }

        [MenuItem(Root + "Reset Game Guide (show on next World Map)")]
        static void ResetGuide()
        {
            AppTutorial.ResetSeen();
            Debug.Log("LogistiCore: the game guide will open the next time the World Map is shown.");
        }

        [MenuItem(Root + "Demo Reward Popup (Play Mode)", true)]
        [MenuItem(Root + "Demo Level-Up Screen (Play Mode)", true)]
        [MenuItem(Root + "Show Game Guide (Play Mode)", true)]
        static bool InPlay()
        {
            return Application.isPlaying && ScreenRoot() != null;
        }

        static RewardOverlay Overlay()
        {
            var root = ScreenRoot();
            return root != null ? RewardOverlay.Attach(root) : null;
        }

        /// <summary>The open screen's root: the parent of its bottom tab bar.</summary>
        static RectTransform ScreenRoot()
        {
            var bar = Object.FindFirstObjectByType<AppTabBar>();
            return bar != null ? bar.transform.parent as RectTransform : null;
        }
    }
}
