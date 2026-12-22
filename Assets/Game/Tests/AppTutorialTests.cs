using System.Collections;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Day 8 first-run guide (v2.0 short version): five steps in play order (World map → accept a contract →
    /// Facility → Fleet → Company and daily rewards), each highlighting its bottom tab; Skip and Next; shown
    /// once (a local PlayerPrefs display preference), opened again from Settings → Game guide. The card stays
    /// inside the safe area above the tab bar at 2868×1320, 1920×1080 and 932×430, its buttons are touch-sized,
    /// and every line exists in English, Turkish and German. The test keeps the machine's own preference.
    /// </summary>
    public sealed class AppTutorialTests
    {
        static readonly Vector2[] Screens = DailyLayoutTests.Screens;
        static readonly Rect[] Safes = DailyLayoutTests.Safes;

        GameObject _root;
        bool _hadKey;
        int _savedValue;

        [SetUp]
        public void SetUp()
        {
            _hadKey = PlayerPrefs.HasKey(AppTutorial.SeenKey);
            _savedValue = PlayerPrefs.GetInt(AppTutorial.SeenKey, 0);
            AppTutorial.ResetSeen();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            if (_hadKey)
                PlayerPrefs.SetInt(AppTutorial.SeenKey, _savedValue);
            else
                PlayerPrefs.DeleteKey(AppTutorial.SeenKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void Steps_FollowThePlayOrderAndPointAtTheTabs()
        {
            Assert.AreEqual(5, AppTutorial.Steps.Length, "4–6 steps");
            Assert.AreEqual(AppTab.WorldMap, AppTutorial.Steps[0].Tab);
            Assert.AreEqual(AppTab.Contracts, AppTutorial.Steps[1].Tab);
            Assert.AreEqual(AppTab.Facility, AppTutorial.Steps[2].Tab);
            Assert.AreEqual(AppTab.Fleet, AppTutorial.Steps[3].Tab);
            Assert.AreEqual(AppTab.Company, AppTutorial.Steps[4].Tab);
            for (var i = 0; i < AppTutorial.Steps.Length; i++)
            {
                Assert.IsNotNull(UiIcons.Get(AppTutorial.Steps[i].Icon), "Material Symbols icon " + i);
                Day8Keys.AssertOps(new[] { AppTutorial.Steps[i].TitleKey, AppTutorial.Steps[i].BodyKey });
            }

            Day8Keys.AssertOps(new[] { OpsContent.TutorialStep, OpsContent.TutorialSkip, OpsContent.TutorialNext, OpsContent.TutorialDone });
            Day8Keys.AssertShell(new[] { ShellContent.SettingsGuide });
            // Ş11 (owner, 21 Dec): the map step names the player's headquarters, no longer a fixed Ankara.
            var map = Day8Keys.OpsLine(OpsContent.TutorialMapBody);
            StringAssert.Contains("{0}", map.English);
            StringAssert.Contains("{0}", map.Turkish);
            StringAssert.Contains("{0}", map.German);
            StringAssert.DoesNotContain("Ankara", map.English);
            // Owner decision 4 (22 Dec, final wording): contracts leave from the headquarters and go to open cities;
            // unlocking cities varies the jobs. The headquarters sentence stays before it.
            Assert.AreEqual("Şirketinin merkezi Adana. Sözleşmeler merkezinden çıkar ve açık şehirlere gider. Yeni şehir açtıkça işlerin çeşitlenir.",
                AppTutorial.Body(OpsContent.TutorialMapBody, map.Turkish, "Adana"));
            Assert.AreEqual("Your headquarters is Nevşehir. Contracts start at your headquarters and go to open cities. Each city you unlock makes your jobs more varied.",
                AppTutorial.Body(OpsContent.TutorialMapBody, map.English, "Nevşehir"));
            Assert.AreEqual("Dein Hauptsitz ist Adana. Aufträge starten an deinem Hauptsitz und gehen in offene Städte. Mit jeder neuen Stadt werden deine Aufträge vielfältiger.",
                AppTutorial.Body(OpsContent.TutorialMapBody, map.German, "Adana"));
            StringAssert.DoesNotContain("dört bir yan", map.Turkish, "not every city any more");
            StringAssert.DoesNotContain("across", map.English);
            StringAssert.DoesNotContain("ganzen", map.German);
            var facility = Day8Keys.OpsLine(OpsContent.TutorialFacilityBody);
            StringAssert.Contains("{1}", facility.Turkish, "the largest ramp count comes from the game");
            StringAssert.Contains("5", AppTutorial.Body(OpsContent.TutorialFacilityBody, facility.Turkish), "ramps up to 5");
            StringAssert.Contains("2", AppTutorial.Body(OpsContent.TutorialFacilityBody, facility.English), "starts with 2 ramps");
        }

        [Test]
        public void Layout_HighlightsTheTabAndKeepsTheCardAboveTheTabBar()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var tabs = AppTabBarLayout.Evaluate(w, h, Safes[s]);
                for (var i = 0; i < AppTutorial.Steps.Length; i++)
                {
                    var tab = AppTutorial.Steps[i].Tab;
                    var label = w + "x" + h + " step " + i;
                    var m = AppTutorialLayout.Evaluate(w, h, Safes[s], tab);
                    var tabRect = tabs.Tab((int)tab);
                    Assert.IsTrue(ShellFrameLayout.Contains(m.Hole, tabRect), label + " hole covers the tab");
                    Assert.Less(m.Hole.width, tabRect.width * 1.5f, label + " only that tab");
                    Assert.IsTrue(ShellFrameLayout.Contains(Safes[s], m.Card), label + " card in the safe area");
                    Assert.GreaterOrEqual(m.Card.yMin, tabs.Top - 0.5f, label + " card above the tab bar");
                    Assert.IsTrue(ShellFrameLayout.Contains(m.Card, m.Next), label + " next");
                    Assert.IsTrue(ShellFrameLayout.Contains(m.Card, m.Skip), label + " skip");
                    Assert.IsFalse(m.Skip.Overlaps(m.Next), label + " buttons apart");
                    Assert.GreaterOrEqual(m.Next.height, AppTutorialLayout.TouchPoints * m.Point - 0.5f, label + " touch");
                    Assert.GreaterOrEqual(m.Next.width, AppTutorialLayout.TouchPoints * m.Point - 0.5f, label + " touch");
                    Assert.GreaterOrEqual(m.Body.yMin, m.Next.yMax - 0.5f, label + " body above the buttons");
                    Assert.GreaterOrEqual(m.Title.yMin, m.Body.yMax - 0.5f, label + " title above the body");
                    Assert.GreaterOrEqual(m.CanvasFont(AppTutorialLayout.BodyTextPoints) * m.CanvasScale, 12f * m.Point - 1f, label + " readable");
                    // The four dims and the hole tile the screen.
                    var area = m.Hole.width * m.Hole.height;
                    for (var d = 0; d < 4; d++)
                        area += m.Dim(d).width * m.Dim(d).height;
                    Assert.AreEqual(w * h, area, w * h * 0.001f, label + " dims");
                }
            }
        }

        /// <summary>
        /// The body box truncates (VerticalWrapMode.Truncate): every step's copy in every language, with the longest
        /// headquarters names, must fit it on every screen, or its last line would vanish without a trace.
        /// </summary>
        [Test]
        public void EveryBody_FitsItsBox_InEveryLanguage_WithTheLongestHeadquarters()
        {
            var host = new GameObject("TutorialBodyFit", typeof(RectTransform));
            try
            {
                var text = host.AddComponent<Text>();
                text.font = ShellWidgets.Builtin();
                text.fontStyle = FontStyle.Normal;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.alignment = TextAnchor.UpperLeft;
                var rect = text.rectTransform;
                for (var s = 0; s < Screens.Length; s++)
                {
                    for (var i = 0; i < AppTutorial.Steps.Length; i++)
                    {
                        var m = AppTutorialLayout.Evaluate(Screens[s].x, Screens[s].y, Safes[s], AppTutorial.Steps[i].Tab);
                        rect.sizeDelta = new Vector2(m.Body.width / m.CanvasScale, m.Body.height / m.CanvasScale);
                        text.fontSize = m.CanvasFont(AppTutorialLayout.BodyTextPoints);
                        var line = Day8Keys.OpsLine(AppTutorial.Steps[i].BodyKey);
                        foreach (var copy in new[] { line.English, line.Turkish, line.German })
                        {
                            foreach (var hq in new[] { "Kahramanmaraş", "Afyonkarahisar" })
                            {
                                text.text = AppTutorial.Body(AppTutorial.Steps[i].BodyKey, copy, hq);
                                Assert.LessOrEqual(text.preferredHeight, rect.sizeDelta.y + 0.5f,
                                    Screens[s] + " step " + i + ": " + text.text);
                            }
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [UnityTest]
        public IEnumerator Guide_NextSkipAndShowOnce()
        {
            MapSceneSetup.EnsureLocalization();
            Assert.IsFalse(AppTutorial.HasSeen());
            var tutorial = AppTutorial.Attach(Root());
            Assert.IsFalse(tutorial.gameObject.activeSelf, "nothing until opened");
            tutorial.Open();
            tutorial.Apply(Screens[2].x, Screens[2].y, Safes[2]);
            Assert.IsTrue(tutorial.IsOpen);
            Assert.AreEqual(AppTab.WorldMap, tutorial.Highlighted);
            yield return WaitForCopy(tutorial);
            Assert.AreEqual("1 / 5", tutorial.StepText);
            Assert.IsNotEmpty(tutorial.TitleText);
            Assert.IsNotEmpty(tutorial.BodyText);
            Assert.IsNotEmpty(tutorial.SkipText);

            for (var i = 1; i < AppTutorial.Steps.Length; i++)
            {
                tutorial.NextButton.onClick.Invoke();
                Assert.AreEqual(i, tutorial.StepIndex);
                Assert.AreEqual(AppTutorial.Steps[i].Tab, tutorial.Highlighted);
                Assert.IsFalse(AppTutorial.HasSeen(), "not seen until finished");
            }

            tutorial.RefreshCopy();
            Assert.AreEqual(Expected(OpsContent.TutorialDone), tutorial.NextText, "the last step says Let's go");
            Assert.IsFalse(tutorial.SkipButton.gameObject.activeSelf, "nothing left to skip");
            tutorial.NextButton.onClick.Invoke();
            Assert.IsFalse(tutorial.IsOpen);
            Assert.IsTrue(AppTutorial.HasSeen(), "finished: shown once");

            AppTutorial.ResetSeen();
            tutorial.Open();
            tutorial.SkipButton.onClick.Invoke();
            Assert.IsFalse(tutorial.IsOpen);
            Assert.IsTrue(AppTutorial.HasSeen(), "skipped counts as seen");

            // Only Skip and Next: no ad button.
            Assert.IsFalse(UiFeatures.RewardedAds);
            Assert.AreEqual(2, tutorial.GetComponentsInChildren<Button>(true).Length);
        }

        [Test]
        public void Settings_GameGuideRowOpensTheGuideAgain()
        {
            AppTutorial.MarkSeen();
            var root = Root();
            var panel = AppSettingsPanel.FindOrCreate(root);
            panel.SetOpen(true);
            Assert.IsNotNull(panel.GuideButton);
            Assert.AreEqual(AppSettingsPanel.GuideName, panel.GuideButton.name);
            Assert.IsTrue(panel.GuideButton.interactable);
            panel.GuideButton.onClick.Invoke();
            Assert.IsFalse(panel.IsOpen, "settings closes");
            var tutorial = root.Find(AppTutorial.ObjectName).GetComponent<AppTutorial>();
            Assert.IsTrue(tutorial.IsOpen, "the guide opens even when it was seen");
            Assert.AreEqual(0, tutorial.StepIndex);
            Assert.AreEqual(root.childCount - 1, tutorial.transform.GetSiblingIndex(), "drawn on top");
        }

        [Test]
        public void FirstRun_TheMapTabBarOpensTheGuideOnceOnly()
        {
            var bar = AppTabBar.Attach(Root());
            Assert.IsNotNull(bar.GetComponent<AppMoments>(), "every tab bar carries the moments");
            Assert.IsTrue(AppTutorial.AutoOpenEnabled);
            Assert.IsFalse(AppTutorial.HasSeen());
            // Edit Mode does not run LateUpdate: the check is play-only, so nothing opened here.
            Assert.IsNull(Root().Find(AppTutorial.ObjectName));
        }

        /// <summary>
        /// Device bug (22 Dec): the welcome came over an open guide. Every screen asks AnyOpen, so no screen
        /// opens the welcome over a guide that another screen's reference does not know about.
        /// </summary>
        [Test]
        public void AnyOpen_FollowsTheGuideOnEveryScreen()
        {
            Assert.IsFalse(AppTutorial.AnyOpen);
            var tutorial = AppTutorial.Attach(Root());
            Assert.IsFalse(AppTutorial.AnyOpen, "attached but closed");
            tutorial.Open();
            Assert.IsTrue(AppTutorial.AnyOpen);
            tutorial.Skip();
            Assert.IsFalse(AppTutorial.AnyOpen, "skipped");
            tutorial.Open();
            Assert.IsTrue(AppTutorial.AnyOpen);
            Object.DestroyImmediate(_root);
            _root = null;
            Assert.IsFalse(AppTutorial.AnyOpen, "its screen is gone");
        }

        RectTransform Root()
        {
            if (_root == null)
            {
                _root = new GameObject("TutorialTestRoot", typeof(RectTransform), typeof(Canvas));
                _root.hideFlags = HideFlags.DontSave;
                _root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            }

            return (RectTransform)_root.transform;
        }

        static string Expected(string key)
        {
            var line = Day8Keys.OpsLine(key);
            var code = LocaleService.CurrentCode;
            return code == LocaleCodes.Turkish ? line.Turkish : code == LocaleCodes.German ? line.German : line.English;
        }

        static IEnumerator WaitForCopy(AppTutorial tutorial)
        {
            for (var frame = 0; frame < 300 && (tutorial.TitleText.Length == 0 || tutorial.CopyPending); frame++)
            {
                tutorial.RefreshCopy();
                if (tutorial.TitleText.Length == 0 || tutorial.CopyPending)
                    yield return null;
            }
        }
    }
}
