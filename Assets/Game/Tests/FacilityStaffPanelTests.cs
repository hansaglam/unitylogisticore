using System;
using System.Collections;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The facility's staff screen: opens from its button beside Build, shows the hired staff and the
    /// hire options with price, salary and effect, lets the demo be played without sending, sends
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
            FacilityDemoStaffSource.Reset();
            _scene = TestScenes.NewAdditive();
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid() && _scene.isLoaded)
                EditorSceneManager.CloseScene(_scene, true);
        }

        [UnityTest]
        public IEnumerator Demo_ShowsRosterAndOptions_AndOnlyOpenLevelsCanBeHired()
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
                Assert.AreEqual(!panel.OptionLocked(i), panel.OptionInteractable(i), "option " + i + ": the demo's open levels only");
                Assert.IsFalse(string.IsNullOrEmpty(panel.OptionText(i)), "option " + i);
            }

            for (var i = 0; i < panel.EmployeeRows; i++)
                Assert.IsTrue(panel.EmployeeInteractable(i), "owner, 23 Dec: the demo can be played to the end, employee " + i);
            // Owner, 18 December: the developer note ("Hiring and dismissal open with live play") is not shown; with
            // commands off the panel's foot is quiet, like the map's status strip. Disabled actions stay disabled.
            Assert.AreEqual(string.Empty, panel.NoteText, "no developer note in the demo");
            AssertNoRawKeys(panel);

            panel.CloseButton.onClick.Invoke();
            Assert.IsFalse(panel.IsOpen);
            Assert.IsTrue(panel.EntryVisible);
        }

        [UnityTest]
        public IEnumerator Hire_SendsOneIntentAndDismissAsksFirst()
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

            // Dismissal cannot be undone (visual identity step 7): the button asks first, "Keep" sends nothing,
            // the confirm sends exactly one intent.
            panel.EmployeeButton(0).onClick.Invoke();
            Assert.AreEqual(0, source.FireCalls, "the dismiss button only asks");
            Assert.IsTrue(panel.FireConfirmOpen);
            StringAssert.Contains(Copy(OpsContent.StaffRoleWorker), panel.FireConfirmTitle);
            panel.FireConfirmKeepButton.onClick.Invoke();
            Assert.IsFalse(panel.FireConfirmOpen);
            Assert.AreEqual(0, source.FireCalls, "Keep sends nothing");

            panel.EmployeeButton(0).onClick.Invoke();
            Assert.IsTrue(panel.FireConfirmOpen);
            panel.FireConfirmButton.onClick.Invoke();
            Assert.IsFalse(panel.FireConfirmOpen);
            Assert.AreEqual(1, source.FireCalls);
            Assert.AreEqual(FacilityDemoStaffSource.DemoWorkerId, source.LastStaffId);
            Assert.IsFalse(panel.ConfirmFire(), "nothing open: nothing more is sent");
            Assert.AreEqual(1, source.FireCalls, "one intent");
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

        /// <summary>
        /// Visual identity step 7 (owner, 18 December): each role has its own Material Symbols icon, and a locked
        /// level is no button: a lock and the condition under which it opens.
        /// </summary>
        [UnityTest]
        public IEnumerator Cards_ShowEachRolesIcon_AndLockedLevelsAreNoButtons()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(1920f, 1080f, Safes[1]);
            var panel = shell.StaffPanel;
            Assert.IsTrue(panel.Open());
            yield return WaitForCopy(panel);

            var worker = UiIcons.Get(UiIcons.StaffWorker);
            var operatorIcon = UiIcons.Get(UiIcons.StaffOperator);
            Assert.IsNotNull(worker, "pallet icon file");
            Assert.IsNotNull(operatorIcon, "forklift icon file");
            Assert.IsNotNull(UiIcons.Get(UiIcons.StaffManager), "manage_accounts icon file");
            Assert.AreSame(worker, panel.EmployeeIcon(0), "the warehouse worker's card");
            Assert.AreSame(operatorIcon, panel.EmployeeIcon(1), "the forklift operator's card");
            Assert.AreEqual(UiIcons.StaffManager, FacilityStaffPanel.RoleIcon(FacilityStaffRoles.Manager));
            Assert.AreEqual(UiIcons.Staff, FacilityStaffPanel.RoleIcon("unknown_role"), "a role the client does not know keeps the staff badge");

            panel.SelectTab(true);
            var locked = 0;
            for (var i = 0; i < panel.OptionRows; i++)
            {
                if (!panel.OptionLocked(i))
                    continue;
                locked++;
                Assert.IsFalse(panel.OptionButton(i).gameObject.activeSelf, "option " + i + ": a locked level has no button");
                var parts = Copy(OpsContent.StaffUnlocks).Split(new[] { "{0}" }, StringSplitOptions.None);
                foreach (var part in parts)
                    StringAssert.Contains(part.Trim(), panel.OptionText(i), "option " + i + " says when it opens");
            }

            Assert.Greater(locked, 0, "the demo has locked levels");
        }

        /// <summary>
        /// Owner, 18 December: the panel's foot says something only for a command's result or a read problem, in its
        /// own band a whole gap under the list; with commands off (the demo) it is quiet and the list takes the room.
        /// </summary>
        [UnityTest]
        public IEnumerator Note_SpeaksOnlyForResultsAndReadProblems_InItsOwnBand()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(932f, 430f, Safes[2]);
            var panel = shell.StaffPanel;
            Assert.IsTrue(panel.Open());
            yield return WaitForCopy(panel);
            Assert.AreEqual(string.Empty, panel.NoteText, "demo: quiet");
            Assert.AreEqual(0f, panel.Metrics.Note.height, "demo: no band");

            var source = new HoldSource();
            panel.Bind(source);
            panel.Refresh();
            Assert.IsTrue(panel.Hire(0));
            source.Reply(FacilityStaffResult.Failure("STAFF_LIMIT_REACHED"));
            panel.Refresh();
            Assert.AreEqual(OpsContent.ErrorStaffLimitReached, panel.MessageKey);
            Assert.IsFalse(string.IsNullOrEmpty(panel.NoteText), "a refusal is said");
            var m = panel.Metrics;
            Assert.Greater(m.Note.height, 0f);
            Assert.IsFalse(m.Note.Overlaps(m.List), "the note never lies on the list");
            Assert.GreaterOrEqual(m.List.yMin - m.Note.yMax, FacilityStaffLayout.GapPoints * m.Point - 0.5f);

            panel.Bind(new NoRosterSource());
            panel.Refresh();
            Assert.AreEqual(Copy(OpsContent.StaffUnavailable), panel.NoteText, "no roster: a plain warning");
            Assert.AreNotEqual(Copy(OpsContent.StaffHold), panel.NoteText, "never the developer note");
            AssertNoRawKeys(panel);
        }

        /// <summary>
        /// One half of the pair earns nothing while the player is away (played on the local server, 27 Dec): the foot says
        /// who is missing, whole in every language on the smallest phone.
        /// </summary>
        [UnityTest]
        public IEnumerator Foot_SaysWhoIsMissingToEarn_WholeInEveryLanguage()
        {
            var worker = new FacilityStaffEmployee("st_1", FacilityStaffRoles.Worker, 1, "30000", new FacilityStaffEffects(4, 0, false));
            var driver = new FacilityStaffEmployee("st_2", FacilityStaffRoles.Operator, 1, "40000", new FacilityStaffEffects(0, 6, false));
            Assert.AreEqual(OpsContent.StaffNeedsBoth, FacilityStaffPanel.FootKey(new FacilityStaffEmployee[0]));
            Assert.AreEqual(OpsContent.StaffNeedsOperator, FacilityStaffPanel.FootKey(new[] { worker }));
            Assert.AreEqual(OpsContent.StaffNeedsWorker, FacilityStaffPanel.FootKey(new[] { driver }));
            Assert.AreEqual(OpsContent.StaffLimitHint, FacilityStaffPanel.FootKey(new[] { worker, driver }));

            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(844f, 390f, new Rect(47f, 0f, 750f, 369f));
            var panel = shell.StaffPanel;
            Assert.IsTrue(panel.Open());
            yield return WaitForCopy(panel);
            panel.Bind(new HoldSource());
            panel.Refresh();
            var note = Array.Find(panel.Texts, t => t.name == "Note");
            Assert.IsNotNull(note);
            var width = note.rectTransform.rect.width;
            Assert.Greater(width, 100f);
            foreach (var line in OpsContent.Lines)
            {
                if (line.Key != OpsContent.StaffNeedsBoth && line.Key != OpsContent.StaffNeedsOperator && line.Key != OpsContent.StaffNeedsWorker)
                    continue;
                foreach (var copy in new[] { line.English, line.Turkish, line.German })
                    Assert.AreEqual(copy, MapManagementLayout.ClipLine(note, copy, width), "whole on one line");
            }
        }

        /// <summary>
        /// Owner, 18 December: the panel is as full as the city panel, so the yard's white trailers and road arrows do
        /// not show through the cards.
        /// </summary>
        [Test]
        public void Glass_IsFullerThanTheMapGlassOverTheBrightYard()
        {
            var glass = FacilityStaffPanel.PanelGlass;
            Assert.Greater(glass.a, MapHudPalette.Glass.a);
            Assert.GreaterOrEqual(glass.a, 0.98f);
            Assert.LessOrEqual(glass.a, 1f);
            Assert.AreEqual(MapHudPalette.Glass.r, glass.r, 1e-5f, "the same glass colour");

            var shell = Shell();
            shell.Apply(1920f, 1080f, Safes[1]);
            var panel = shell.StaffPanel;
            Assert.IsTrue(panel.Open());
            var fill = panel.PanelRect.Find("Fill").GetComponent<Image>();
            Assert.AreEqual(glass, fill.color);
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

        /// <summary>A source that has no roster to give (a read problem).</summary>
        sealed class NoRosterSource : IFacilityStaffSource
        {
            public bool IsDemo => false;
            public bool CommandsAvailable => true;

            public bool TryGetRoster(out FacilityStaffRoster roster)
            {
                roster = null;
                return false;
            }

            public void Hire(string role, int level, Action<FacilityStaffResult> done)
            {
            }

            public void Fire(string staffId, Action<FacilityStaffResult> done)
            {
            }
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
