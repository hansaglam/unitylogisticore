using System;
using System.Collections;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The facility's staff screen: opens from its button beside Build, shows the hired staff and the
    /// hire options with price, salary and effect, keeps hire and dismiss disabled in the demo, sends
    /// one intent per tap when a source can send (LIVE_HOLD shows the hold note), stays inside the
    /// frame with readable type and full touch targets, and never shows a raw key.
    /// </summary>
    public sealed class FacilityStaffPanelTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(2868f, 1320f),
            new Vector2(1920f, 1080f),
            new Vector2(932f, 430f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(186f, 60f, 2496f, 1200f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(59f, 21f, 814f, 409f)
        };

        Scene _scene;

        [SetUp]
        public void SetUp()
        {
            _scene = TestScenes.NewAdditive();
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        [UnityTest]
        public IEnumerator Demo_ShowsRosterAndOptionsWithActionsDisabled()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(2868f, 1320f, Safes[0]);
            var panel = shell.StaffPanel;
            Assert.IsNotNull(panel);
            Assert.IsTrue(panel.Source != null && panel.Source.IsDemo, "no session: the demo roster");
            Assert.IsTrue(panel.EntryVisible);
            Assert.IsFalse(panel.IsOpen);

            panel.EntryButton.onClick.Invoke();
            Assert.IsTrue(panel.IsOpen);
            yield return WaitForCopy(panel);

            Assert.AreEqual(Copy(OpsContent.StaffTitle), panel.TitleText);
            Assert.IsFalse(string.IsNullOrEmpty(panel.DemoText), "demo data is marked");
            Assert.AreEqual(2, panel.EmployeeRows);
            Assert.AreEqual(3, panel.RoleRows);
            Assert.AreEqual(7, panel.OptionRows);
            StringAssert.Contains("2", panel.SummaryText);
            StringAssert.Contains("16", panel.SummaryText);
            for (var i = 0; i < panel.OptionRows; i++)
            {
                Assert.IsFalse(panel.OptionInteractable(i), "option " + i + " disabled in the demo");
                Assert.IsFalse(string.IsNullOrEmpty(panel.OptionText(i)), "option " + i);
            }

            for (var i = 0; i < panel.EmployeeRows; i++)
                Assert.IsFalse(panel.EmployeeInteractable(i), "employee " + i + " cannot be dismissed in the demo");
            Assert.IsFalse(panel.Hire(0), "nothing is sent without a session");
            Assert.IsFalse(panel.Fire(0));
            Assert.IsFalse(string.IsNullOrEmpty(panel.NoteText), "the reason is shown");
            AssertNoRawKeys(panel);

            panel.CloseButton.onClick.Invoke();
            Assert.IsFalse(panel.IsOpen);
            Assert.IsTrue(panel.EntryVisible);
        }

        [UnityTest]
        public IEnumerator Hire_SendsOneIntentAndShowsTheHoldNote()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(1920f, 1080f, Safes[1]);
            var panel = shell.StaffPanel;
            var source = new HoldSource();
            panel.Bind(source);
            Assert.IsTrue(panel.Open());
            yield return WaitForCopy(panel);

            Assert.IsTrue(panel.OptionInteractable(0), "worker level 1 can be hired");
            Assert.IsFalse(panel.OptionInteractable(1), "locked levels stay disabled");
            panel.OptionButton(0).onClick.Invoke();
            Assert.AreEqual(1, source.HireCalls);
            Assert.AreEqual(FacilityStaffRoles.Worker, source.LastRole);
            Assert.AreEqual(1, source.LastLevel);
            Assert.IsTrue(panel.Pending);
            Assert.IsFalse(panel.Hire(0), "one intent at a time");
            Assert.AreEqual(1, source.HireCalls);

            source.Reply(FacilityStaffResult.Failure("LIVE_HOLD"));
            Assert.IsFalse(panel.Pending);
            Assert.AreEqual(OpsContent.ErrorLiveHold, panel.MessageKey);
            Assert.AreEqual(1, source.HireCalls, "never retried");

            panel.EmployeeButton(0).onClick.Invoke();
            Assert.AreEqual(1, source.FireCalls);
            Assert.AreEqual(FacilityDemoStaffSource.DemoWorkerId, source.LastStaffId);
            source.Reply(FacilityStaffResult.Failure("STAFF_LIMIT_REACHED"));
            Assert.AreEqual(OpsContent.ErrorStaffLimitReached, panel.MessageKey);
            AssertNoRawKeys(panel);
        }

        [UnityTest]
        public IEnumerator Panel_FitsTheFrameAtEveryScreen()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            var panel = shell.StaffPanel;
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                shell.Apply(w, h, Safes[s]);
                Assert.IsTrue(panel.Open(), label);
                yield return WaitForCopy(panel);

                var m = panel.Metrics;
                var font = m.CanvasFont(FacilityStaffLayout.MinReadablePoints);
                var texts = panel.Texts;
                for (var i = 0; i < texts.Length; i++)
                {
                    if (texts[i].gameObject.activeInHierarchy && texts[i].text.Length > 0)
                        Assert.GreaterOrEqual(texts[i].fontSize, font - 1, label + " " + texts[i].name + " readable");
                }

                Assert.IsFalse(m.Entry.Overlaps(shell.BuildPanel.Metrics.Entry), label);
                Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, m.Panel), label);

                // Shipment card and build entry give way while the staff screen is open.
                shell.SyncHud();
                Assert.IsTrue(shell.Hud.ShipmentHidden, label + " the card hides under the staff screen");
                panel.Close();
                shell.SyncHud();
            }
        }

        FacilityShell Shell()
        {
            var shell = FacilityShell.Ensure(_scene);
            Assert.IsNotNull(shell);
            shell.BuildIfNeeded();
            // OnEnable binds the sources only in play mode; edit mode binds them here.
            shell.BindSourceIfUnbound();
            return shell;
        }

        static IEnumerator WaitForCopy(FacilityStaffPanel panel)
        {
            for (var frame = 0; frame < 300 && panel.TitleText.Length == 0; frame++)
            {
                panel.Refresh();
                if (panel.TitleText.Length == 0)
                    yield return null;
            }

            Assert.IsTrue(LocaleService.IsReady || panel.TitleText.Length > 0);
        }

        static void AssertNoRawKeys(FacilityStaffPanel panel)
        {
            var texts = panel.Texts;
            for (var i = 0; i < texts.Length; i++)
            {
                StringAssert.DoesNotContain("ops.", texts[i].text, texts[i].name);
                StringAssert.DoesNotContain("errors.", texts[i].text, texts[i].name);
            }
        }

        static string Copy(string key)
        {
            var code = LocaleService.CurrentCode;
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                var line = OpsContent.Lines[i];
                if (line.Key != key)
                    continue;
                if (code == LocaleCodes.Turkish)
                    return line.Turkish;
                if (code == LocaleCodes.German)
                    return line.German;
                return line.English;
            }

            Assert.Fail("Missing " + key);
            return null;
        }

        /// <summary>The demo roster with commands on; replies are held until the test answers.</summary>
        sealed class HoldSource : IFacilityStaffSource
        {
            readonly FacilityDemoStaffSource _demo = new FacilityDemoStaffSource();
            Action<FacilityStaffResult> _pending;

            public int HireCalls;
            public int FireCalls;
            public string LastRole;
            public int LastLevel;
            public string LastStaffId;

            public bool IsDemo => false;
            public bool CommandsAvailable => true;

            public bool TryGetRoster(out FacilityStaffRoster roster)
            {
                return _demo.TryGetRoster(out roster);
            }

            public void Hire(string role, int level, Action<FacilityStaffResult> done)
            {
                HireCalls++;
                LastRole = role;
                LastLevel = level;
                _pending = done;
            }

            public void Fire(string staffId, Action<FacilityStaffResult> done)
            {
                FireCalls++;
                LastStaffId = staffId;
                _pending = done;
            }

            public void Reply(FacilityStaffResult result)
            {
                var done = _pending;
                _pending = null;
                done?.Invoke(result);
            }
        }
    }
}
