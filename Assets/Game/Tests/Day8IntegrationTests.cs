using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day 8 cross-side checks: the reward popup and the first-run guide stay above the bottom tab bar even when
    /// the bar lays itself out again (a resize or safe-area change while one is open), take no taps while hidden,
    /// and the removed market code is gone from the runtime.
    /// </summary>
    public sealed class Day8IntegrationTests
    {
        GameObject _root;
        bool _hadKey;
        int _savedValue;

        [SetUp]
        public void SetUp()
        {
            _hadKey = PlayerPrefs.HasKey(AppTutorial.SeenKey);
            _savedValue = PlayerPrefs.GetInt(AppTutorial.SeenKey, 0);
            _root = new GameObject("Day8Root", typeof(RectTransform), typeof(Canvas));
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            if (_hadKey)
                PlayerPrefs.SetInt(AppTutorial.SeenKey, _savedValue);
            else
                PlayerPrefs.DeleteKey(AppTutorial.SeenKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void HiddenOverlays_AreInactive_SoTheyBlockNoTaps()
        {
            var root = (RectTransform)_root.transform;
            var reward = RewardOverlay.Attach(root);
            var guide = AppTutorial.Attach(root);
            Assert.IsFalse(reward.gameObject.activeSelf, "the popup takes no raycasts until shown");
            Assert.IsFalse(guide.gameObject.activeSelf, "the guide takes no raycasts until opened");
            Assert.AreSame(reward, RewardOverlay.Attach(root), "one popup per screen root");
            Assert.AreSame(guide, AppTutorial.Attach(root), "one guide per screen root");
        }

        [Test]
        public void TabBarReLayout_KeepsAnOpenGuideAndPopupAboveIt()
        {
            var root = (RectTransform)_root.transform;
            var bar = AppTabBar.Attach(root);
            var reward = RewardOverlay.Attach(root);
            var guide = AppTutorial.Attach(root);

            bar.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual(root.childCount - 1, bar.transform.GetSiblingIndex(), "the bar is last while nothing is open");

            Assert.IsTrue(reward.Show(RewardMoment.LevelUp(3, null)));
            guide.Open();
            bar.Apply(2868f, 1320f, new Rect(132f, 63f, 2604f, 1257f));
            var last = root.childCount - 1;
            Assert.AreEqual(last, guide.transform.GetSiblingIndex(), "the guide stays on top");
            Assert.AreEqual(last - 1, reward.transform.GetSiblingIndex(), "the popup under it");
            Assert.Less(bar.transform.GetSiblingIndex(), reward.transform.GetSiblingIndex(), "the tabs stay under the dim");

            guide.Skip();
            reward.Close();
            bar.Apply(932f, 430f, new Rect(0f, 0f, 932f, 430f));
            Assert.AreEqual(root.childCount - 1, bar.transform.GetSiblingIndex(), "closed overlays leave the bar on top");
        }

        [Test]
        public void RemovedMarketCode_IsGoneFromTheRuntime()
        {
            foreach (var type in typeof(AppTabBar).Assembly.GetTypes())
                Assert.IsFalse(type.Name.StartsWith("MapMarket", System.StringComparison.Ordinal), type.FullName);
        }
    }
}
