using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The first run played by hand (owner, 25 Dec): the step follows what the player has done, only the lit part takes
    /// taps, every line fits its strip in three languages, and without a job the tour of the tabs opens instead.
    /// </summary>
    public sealed class MapFirstJobGuideTests
    {
        const float W = 844f;
        const float H = 390f;
        static readonly string[] Locales = { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German };
        Scene _scene;
        MapCommandShell _shell;
        AppTabBar _bar;
        RectTransform _root;
        bool _hadKey;
        int _savedValue;

        [SetUp]
        public void SetUp()
        {
            ClientJobsRuntime.ResetForTests();
            _hadKey = PlayerPrefs.HasKey(AppTutorial.SeenKey);
            _savedValue = PlayerPrefs.GetInt(AppTutorial.SeenKey, 0);
            AppTutorial.ResetSeen();
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatchDemo.End();
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            LocaleService.TrySelect(LocaleCodes.English);
            if (_hadKey)
                PlayerPrefs.SetInt(AppTutorial.SeenKey, _savedValue);
            else
                PlayerPrefs.DeleteKey(AppTutorial.SeenKey);
            PlayerPrefs.Save();
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
            ClientJobsRuntime.ResetForTests();
        }

        void OpenMap()
        {
            MapSceneSetup.EnsureLocalization();
            _scene = EditorSceneManager.OpenScene(AppNavigation.MapScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(_scene);
            _shell = MapCommandShell.Attach(_scene);
            _root = (RectTransform)_shell.GetComponentInParent<Canvas>().transform;
            _bar = _shell.AttachTabBar(_root);
            AppNavigation.BlockSceneLoad = true;
            AppNavigation.SceneAvailableOverride = _ => false;
            var safe = new Rect(0f, 0f, W, H);
            _shell.Apply(W, H, safe);
            _bar.Apply(W, H, safe);
        }

        static FirstJobStep Step(bool jobs, bool chosen, bool accepted, bool road, bool watched)
        {
            return MapFirstJobGuide.Next(new FirstJobFacts { JobsOpen = jobs, Chosen = chosen, Accepted = accepted, OnRoad = road, Watched = watched });
        }

        [Test]
        public void Step_IsTheNextThingToDo_WhereverThePlayerWent()
        {
            Assert.AreEqual(FirstJobStep.OpenJobs, Step(false, false, false, false, false));
            Assert.AreEqual(FirstJobStep.Pick, Step(true, false, false, false, false));
            Assert.AreEqual(FirstJobStep.Accept, Step(true, true, false, false, false));
            Assert.AreEqual(FirstJobStep.Depart, Step(true, true, true, false, false));
            Assert.AreEqual(FirstJobStep.Watch, Step(true, true, true, true, false));
            Assert.AreEqual(FirstJobStep.Watch, Step(false, false, false, true, false));
            Assert.AreEqual(FirstJobStep.Reward, Step(false, false, false, true, true));
            Assert.AreEqual(FirstJobStep.OpenJobs, Step(false, true, true, false, false), "closed again: back to the Jobs tab");
            Assert.AreEqual(MapFirstJobGuide.StepCount, System.Enum.GetValues(typeof(FirstJobStep)).Length);
        }

        /// <summary>Owner, 26 Dec: on the trucks' screen the job is taken and sent off with one tap, one step fewer.</summary>
        [Test]
        public void ThePlayerDoesTheFirstJob_OnTheTrucksScreen()
        {
            OpenMap();
            MapDispatchDemo.Begin();
            var guide = MapFirstJobGuide.Open(_root, _bar);
            Assert.AreEqual(FirstJobStep.OpenJobs, guide.Step);

            _bar.TabButton(AppTab.Contracts).onClick.Invoke();
            guide.Refresh();
            var jobs = _shell.Management.Jobs;
            Assert.IsTrue(jobs.BoardOpen);
            Assert.AreEqual(FirstJobStep.Pick, guide.Step, "a job lies on the desk, but the player has not picked yet");
            Assert.Greater(guide.Target.width, 0f, "the ring stands round the first postcard");
            AssertOnlyTheLitPartTakesTaps(guide);

            Assert.IsTrue(jobs.Board.PickJob(jobs.Board.JobsShown[0].ContractId));
            guide.Refresh();
            Assert.AreEqual(FirstJobStep.Accept, guide.Step);
            StringAssert.Contains(jobs.Board.DepartText, guide.BodyText);
            AssertOnlyTheLitPartTakesTaps(guide);

            jobs.Board.DepartButton.onClick.Invoke();
            guide.Refresh();
            Assert.AreEqual(FirstJobStep.Watch, guide.Step);

            // 31 Dec: the first truck is seen on the map without another tap; once, so the screen can be opened again.
            guide.LeaveJobs(MapFirstJobGuide.LeaveSeconds * 0.5f);
            Assert.IsTrue(_shell.ManagementOpen, "a moment to see that it left");
            guide.LeaveJobs(MapFirstJobGuide.LeaveSeconds);
            Assert.IsFalse(_shell.ManagementOpen, "the map takes over");
            guide.Refresh();
            Assert.IsTrue(guide.GoButton.gameObject.activeSelf);
            _bar.TabButton(AppTab.Contracts).onClick.Invoke();
            guide.Refresh();
            guide.LeaveJobs(MapFirstJobGuide.LeaveSeconds * 2f);
            Assert.IsTrue(_shell.ManagementOpen, "opened again by the player: it stays");
        }

        [Test]
        [JobsListScreen]
        public void ThePlayerDoesTheFirstJob_AndTheGuideFollows()
        {
            OpenMap();
            MapDispatchDemo.Begin();
            var guide = MapFirstJobGuide.Open(_root, _bar);
            Assert.IsNotNull(guide);
            Assert.IsTrue(MapFirstJobGuide.AnyOpen);
            Assert.IsTrue(AppTutorial.AnyOpen, "the strips and cards that wait for the guide wait for this one too");
            Assert.AreEqual(FirstJobStep.OpenJobs, guide.Step);
            AssertOnlyTheLitPartTakesTaps(guide);

            _bar.TabButton(AppTab.Contracts).onClick.Invoke();
            guide.Refresh();
            Assert.AreEqual(FirstJobStep.Pick, guide.Step);
            AssertOnlyTheLitPartTakesTaps(guide);

            var jobs = _shell.Management.Jobs;
            jobs.Select(MapDispatchDemo.JobYalova);
            guide.Refresh();
            Assert.AreEqual(FirstJobStep.Accept, guide.Step);
            Assert.Greater(guide.Target.width, 0f, "the ring stands round the button");

            jobs.CloseDetail();
            guide.Refresh();
            Assert.AreEqual(FirstJobStep.Pick, guide.Step, "closed the job: pick again");
            jobs.Select(MapDispatchDemo.JobYalova);
            Assert.IsTrue(jobs.TryAccept(), "the player's own command, not the guide's");
            guide.Refresh();
            Assert.AreEqual(FirstJobStep.Depart, guide.Step);

            Assert.IsTrue(MapDispatch.TryStart(MapDispatchDemo.JobYalova));
            guide.Refresh();
            Assert.AreEqual(FirstJobStep.Watch, guide.Step);
            Assert.IsTrue(guide.Holed, "the map tab is lit");
            Assert.IsFalse(guide.GoButton.gameObject.activeSelf);

            _bar.TabButton(AppTab.WorldMap).onClick.Invoke();
            guide.Refresh();
            Assert.AreEqual(FirstJobStep.Watch, guide.Step);
            Assert.IsFalse(guide.Holed, "the whole map is free to look at");
            Assert.IsTrue(guide.GoButton.gameObject.activeSelf);
            Assert.IsFalse(guide.IsRaycastLocationValid(new Vector2(W * 0.5f, H * 0.6f), null), "the map takes its taps");
            Assert.IsTrue(guide.IsRaycastLocationValid(Center(guide.GoButton), null), "the strip takes its own");

            guide.GoButton.onClick.Invoke();
            Assert.AreEqual(FirstJobStep.Reward, guide.Step);
            AssertOnlyTheLitPartTakesTaps(guide);
            Assert.IsFalse(AppTutorial.HasSeen(), "not seen until finished");
            guide.SkipButton.onClick.Invoke();
            Assert.IsFalse(MapFirstJobGuide.AnyOpen);
            Assert.IsTrue(AppTutorial.HasSeen());
        }

        static Vector2 Center(Component item)
        {
            var corners = new Vector3[4];
            ((RectTransform)item.transform).GetWorldCorners(corners);
            return (corners[0] + corners[2]) * 0.5f;
        }

        static void AssertOnlyTheLitPartTakesTaps(MapFirstJobGuide guide)
        {
            Assert.IsTrue(guide.Holed);
            Assert.Greater(guide.Hole.width, 20f);
            Assert.IsFalse(guide.IsRaycastLocationValid(guide.Hole.center, null), "the lit part takes its taps");
            Assert.IsTrue(guide.IsRaycastLocationValid(new Vector2(guide.Hole.center.x, guide.Hole.yMax + 3f), null), "nothing above it does");
            Assert.IsTrue(guide.IsRaycastLocationValid(Center(guide.SkipButton), null), "Skip always works");
        }

        [Test]
        public void EveryLine_FitsItsStrip_InThreeLanguages()
        {
            OpenMap();
            MapDispatchDemo.Begin();
            var guide = MapFirstJobGuide.Open(_root, _bar);
            var jobs = _shell.Management.Jobs;
            var reached = new HashSet<FirstJobStep>();
            for (var step = 0; step < 7; step++)
            {
                switch (step)
                {
                    case 1:
                        _bar.TabButton(AppTab.Contracts).onClick.Invoke();
                        break;
                    case 2:
                        jobs.Select(MapDispatchDemo.JobYalova);
                        break;
                    case 3:
                        Assert.IsTrue(jobs.TryAccept());
                        break;
                    case 4:
                        Assert.IsTrue(MapDispatch.TryStart(MapDispatchDemo.JobYalova));
                        break;
                    case 5:
                        _bar.TabButton(AppTab.WorldMap).onClick.Invoke();
                        break;
                    case 6:
                        guide.GoButton.onClick.Invoke();
                        break;
                }

                foreach (var locale in Locales)
                {
                    Assert.IsTrue(LocaleService.TrySelect(locale));
                    guide.Refresh();
                    reached.Add(guide.Step);
                    var label = locale + " " + guide.Step + ": ";
                    var body = guide.StripRect.Find("Body").GetComponent<Text>();
                    var title = guide.StripRect.Find("Title").GetComponent<Text>();
                    Assert.IsNotEmpty(title.text, label);
                    Assert.IsNotEmpty(body.text, label);
                    StringAssert.DoesNotContain("{", body.text, label);
                    StringAssert.DoesNotContain("…", title.text + body.text, label + "nothing cut");
                    Assert.LessOrEqual(MapTextFit.Width(title, title.text), title.rectTransform.rect.width + 1f, label + title.text);
                    if (body.horizontalOverflow == HorizontalWrapMode.Overflow)
                        Assert.LessOrEqual(MapTextFit.Width(body, body.text), body.rectTransform.rect.width + 1f, label + body.text);
                    else
                        Assert.LessOrEqual(body.preferredHeight, body.rectTransform.rect.height + 1f, label + body.text);
                }
            }

            Assert.AreEqual(MapFirstJobGuide.StepCount, reached.Count, "every step was seen");
        }

        [Test]
        public void WithoutAJob_TheTourOfTheTabsOpens()
        {
            OpenMap();
            Assert.IsNull(MapFirstJobGuide.Open(_root, _bar), "no session: nothing to learn with");

            MapJobsStore.Override(MapJobsFixtures.Loading());
            var guide = MapFirstJobGuide.Open(_root, _bar);
            Assert.IsNotNull(guide, "the jobs are on their way");
            MapJobsStore.Override(MapJobsFixtures.Empty());
            guide.Refresh();
            guide.WatchForJobs(MapFirstJobGuide.NoJobSeconds + 1f);
            Assert.IsTrue(MapFirstJobGuide.AnyOpen, "not before the player looks for a job");
            _bar.TabButton(AppTab.Contracts).onClick.Invoke();
            guide.Refresh();
            Assert.AreEqual(FirstJobStep.Pick, guide.Step);
            guide.WatchForJobs(MapFirstJobGuide.NoJobSeconds + 1f);
            Assert.IsFalse(MapFirstJobGuide.AnyOpen, "nobody waits in front of an empty list");
            Assert.IsTrue(_root.Find(AppTutorial.ObjectName).GetComponent<AppTutorial>().IsOpen);
            Assert.IsFalse(_shell.ManagementOpen, "the tour starts on the map");
        }
    }
}
