using LogistiCore.Map;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Rides on every screen's bottom tab bar and opens the screen-wide moments lazily, without adding widgets
    /// until they are needed:
    /// - the first-run guide (<see cref="AppTutorial"/>) the first time the world map is shown on this device;
    /// - a level-up popup (<see cref="RewardOverlay"/>) when a trusted getMyEconomyState read in this scene shows
    ///   the same company at a higher level than the previous read (the first read is only a baseline, so
    ///   opening a screen never celebrates an old level). Claims that already showed the level are not repeated.
    /// Play mode only; a few integer compares per frame, no allocation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AppMoments : MonoBehaviour
    {
        AppTabBar _bar;
        bool _guideChecked;
        string _companyId;
        int _level;

        public static AppMoments Attach(AppTabBar bar)
        {
            if (bar == null)
                return null;

            var moments = bar.GetComponent<AppMoments>();
            if (moments == null)
                moments = bar.gameObject.AddComponent<AppMoments>();
            moments._bar = bar;
            return moments;
        }

        RectTransform ScreenRoot => transform.parent as RectTransform;

        void LateUpdate()
        {
            if (!Application.isPlaying)
                return;

            CheckGuide();
            WatchLevel(MapCompanyStore.HasTrusted, MapCompanyStore.HasTrusted ? MapCompanyStore.Economy.CompanyId : null, MapCompanyStore.HasTrusted ? MapCompanyStore.Economy.Level : 0);
        }

        void CheckGuide()
        {
            if (_guideChecked || _bar == null)
                return;

            _guideChecked = true;
            if (!AppTutorial.AutoOpenEnabled || _bar.Active != AppTab.WorldMap || AppTutorial.HasSeen())
                return;

            var tutorial = AppTutorial.Attach(ScreenRoot);
            if (tutorial != null && !tutorial.IsOpen)
                tutorial.Open();
        }

        /// <summary>
        /// One economy observation; true when it opened a level-up. The first trusted read of a company is the
        /// baseline. Tests call it directly.
        /// </summary>
        internal bool WatchLevel(bool trusted, string companyId, int level)
        {
            if (!trusted || string.IsNullOrEmpty(companyId) || level <= 0)
            {
                if (!trusted)
                    _companyId = null;
                return false;
            }

            if (_companyId != companyId)
            {
                _companyId = companyId;
                _level = level;
                return false;
            }

            if (level <= _level)
                return false;

            var before = _level;
            _level = level;
            if (!RewardMoments.LeveledUp(before, level))
                return false;

            var overlay = RewardOverlay.Attach(ScreenRoot);
            return overlay != null && overlay.Show(RewardMoment.LevelUp(level, null));
        }
    }
}
