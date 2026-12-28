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
    /// The staff half of the Facility panel: opens from its button beside Build, shows one card per role with its
    /// picture, how many work there, what one does and earns, its levels and one button with the price; lists a role's
    /// employees beside its card; lets the demo be played without sending, sends one intent per tap when a source can
    /// send (LIVE_HOLD shows the hold note), stays inside the frame with readable type and full touch targets, and never
    /// shows a raw key.
    /// </summary>
    public sealed class FacilityStaffPanelTests
    {
        static readonly Vector2[] Screens =
        {
            new Vector2(2868f, 1320f),
            new Vector2(1920f, 1080f),
            new Vector2(932f, 430f),
            new Vector2(844f, 390f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(186f, 60f, 2496f, 1200f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(59f, 21f, 814f, 409f),
            new Rect(47f, 21f, 750f, 369f)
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
            Assert.AreEqual(3, panel.RoleCards);
            Assert.AreEqual(0, panel.EmployeeRows, "the employees are behind their role's count");
            StringAssert.Contains("2", panel.SummaryText);
            StringAssert.Contains("16", panel.SummaryText);
            int[] levels = { 3, 3, 1 };
            for (var r = 0; r < panel.RoleCards; r++)
            {
                Assert.AreEqual(levels[r], panel.RoleLevels(r), "role " + r + " levels");
                Assert.IsTrue(panel.RoleHasPicture(r), "role " + r + " picture");
                for (var l = 0; l < panel.RoleLevels(r); l++)
                {
                    Assert.IsTrue(panel.SelectLevel(r, l));
                    var label = "role " + r + " level " + l;
                    Assert.AreEqual(!panel.LevelLocked(r, l), panel.HireInteractable(r), label + ": the demo's open levels only");
                    Assert.IsNotEmpty(panel.RoleEffect(r), label);
                    Assert.IsNotEmpty(panel.RoleSalary(r), label);
                    StringAssert.Contains("LGC", panel.HireText(r), label + ": the price stays, locked or not");
                }
            }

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

            Assert.IsTrue(panel.HireInteractable(0), "worker level 1 can be hired");
            Assert.IsTrue(panel.SelectLevel(0, 1));
            Assert.IsFalse(panel.HireInteractable(0), "locked levels stay disabled");
            Assert.IsFalse(panel.Hire(0), "and send nothing");
            Assert.AreEqual(0, source.HireCalls);
            Assert.IsTrue(panel.SelectLevel(0, 0));
            panel.HireButton(0).onClick.Invoke();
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
            Assert.IsTrue(panel.OpenTeam(0));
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
                Check(panel, label);
                Assert.IsTrue(panel.OpenTeam(0), label);
                Check(panel, label + " team");
                Assert.IsTrue(panel.CloseTeam(), label);

                Assert.IsFalse(m.Entry.Overlaps(shell.BuildPanel.Metrics.Entry), label);
                Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, m.Panel), label);

                // Shipment card and build entry give way while the staff screen is open.
                shell.SyncHud();
                Assert.IsTrue(shell.Hud.ShipmentHidden, label + " the card hides under the staff screen");
                Assert.AreEqual(m.Panel.Overlaps(shell.Hud.RampScreenRect), shell.Hud.RampHidden, label + " the ramp summary is whole or away, never cut");
                panel.Close();
                shell.SyncHud();
                Assert.IsFalse(shell.Hud.RampHidden, label + " and back when the panel closes");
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
            Assert.AreSame(worker, panel.RoleSprite(0), "the warehouse worker's card");
            Assert.AreSame(operatorIcon, panel.RoleSprite(1), "the forklift operator's card");
            Assert.AreEqual(UiIcons.StaffManager, FacilityStaffPanel.RoleIcon(FacilityStaffRoles.Manager));
            Assert.AreEqual(UiIcons.Staff, FacilityStaffPanel.RoleIcon("unknown_role"), "a role the client does not know keeps the staff badge");

            var locked = 0;
            for (var r = 0; r < panel.RoleCards; r++)
            {
                for (var l = 0; l < panel.RoleLevels(r); l++)
                {
                    Assert.IsTrue(panel.SelectLevel(r, l));
                    var label = "role " + r + " level " + l;
                    if (!panel.LevelLocked(r, l))
                    {
                        Assert.AreEqual(string.Empty, panel.RoleLockText(r), label + " is open: no lock line");
                        continue;
                    }

                    locked++;
                    Assert.IsFalse(panel.HireInteractable(r), label + ": a locked level cannot be hired");
                    var parts = Copy(OpsContent.BuildLocked).Split(new[] { "{0}" }, StringSplitOptions.None);
                    foreach (var part in parts)
                        StringAssert.Contains(part.Trim(), panel.RoleLockText(r), label + " says when it opens");
                }
            }

            Assert.Greater(locked, 0, "the demo has locked levels");
        }

        /// <summary>
        /// The count on a role's card opens its employees beside it and closes them again; a role nobody works in has nothing
        /// to open, and the list goes by itself with its last employee.
        /// </summary>
        [UnityTest]
        public IEnumerator Team_OpensFromTheCount_AndClosesWithItsLastEmployee()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(844f, 390f, new Rect(47f, 21f, 750f, 369f));
            var panel = shell.StaffPanel;
            Assert.IsTrue(panel.Open());
            yield return WaitForCopy(panel);

            Assert.AreEqual("1 / 2", panel.RoleCount(0));
            Assert.IsFalse(panel.OpenTeam(2), "no manager yet: nothing to list");
            Assert.IsFalse(panel.CountButton(2).interactable);
            panel.CountButton(0).onClick.Invoke();
            Assert.IsTrue(panel.TeamOpen);
            Assert.AreEqual(1, panel.RoleCards, "only the role whose employees are listed");
            Assert.AreEqual(1, panel.EmployeeRows);
            Assert.AreEqual(Copy(OpsContent.StaffHired), panel.TeamTitle);
            Assert.IsTrue(panel.EmployeeInteractable(0), "owner, 23 Dec: the demo can be played to the end");

            Assert.IsTrue(panel.Hire(0));
            Assert.AreEqual(2, panel.EmployeeRows, "the new employee joins the list");
            Assert.AreEqual("2 / 2", panel.RoleCount(0));
            Assert.AreEqual(Copy(OpsContent.StaffBlockedLimit), panel.HireText(0), "a full role says so on its button");
            Assert.IsFalse(panel.HireInteractable(0));

            for (var left = 2; left > 0; left--)
            {
                Assert.AreEqual(left, panel.EmployeeRows);
                var first = 0;
                while (!panel.EmployeeInteractable(first))
                    first++;
                panel.EmployeeButton(first).onClick.Invoke();
                Assert.IsTrue(panel.ConfirmFire());
            }

            Assert.IsFalse(panel.TeamOpen, "nobody left: back to the roles");
            Assert.AreEqual(3, panel.RoleCards);
            Assert.AreEqual("0 / 2", panel.RoleCount(0));
        }

        /// <summary>One amber button in the panel at most: on the role that is missing to earn while the player is away.</summary>
        [UnityTest]
        public IEnumerator MissingRole_IsTheOnlyAmberCard()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(1920f, 1080f, Safes[1]);
            var panel = shell.StaffPanel;
            Assert.IsTrue(panel.Open());
            yield return WaitForCopy(panel);
            for (var r = 0; r < 3; r++)
                Assert.IsFalse(panel.RoleWanted(r), "demo: quiet, role " + r);

            var source = new HoldSource();
            panel.Bind(source);
            panel.Refresh();
            for (var r = 0; r < 3; r++)
                Assert.IsFalse(panel.RoleWanted(r), "both work: nobody is missing, role " + r);

            source.RemoveOperator();
            panel.Refresh();
            Assert.IsFalse(panel.RoleWanted(0));
            Assert.IsTrue(panel.RoleWanted(1), "the forklift operator is missing");
            Assert.IsFalse(panel.RoleWanted(2));
            Assert.AreEqual(Copy(OpsContent.StaffNeedsOperator), panel.NoteText);
        }

        /// <summary>The two tabs are one panel: a tab opens its half and closes the other, and never both or none.</summary>
        [UnityTest]
        public IEnumerator Tabs_ChangeBetweenBuildAndStaff()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(844f, 390f, new Rect(47f, 21f, 750f, 369f));
            var staff = shell.StaffPanel;
            var build = shell.BuildPanel;
            Assert.IsTrue(staff.Open());
            yield return WaitForCopy(staff);

            staff.BuildTabButton.onClick.Invoke();
            Assert.IsFalse(staff.IsOpen);
            Assert.IsTrue(build.TrayVisible);
            build.StaffTabButton.onClick.Invoke();
            Assert.IsTrue(staff.IsOpen);
            Assert.IsFalse(build.TrayVisible);
            Assert.IsFalse(build.EntryVisible, "the entry buttons stay hidden under the open panel");
            Assert.IsFalse(staff.EntryVisible);
            staff.CloseButton.onClick.Invoke();
            shell.SyncHud();
            Assert.IsTrue(staff.EntryVisible);
            Assert.IsTrue(build.EntryVisible);
        }

        /// <summary>Everything a card says is whole on the smallest phone in every language; only the long names may be drawn smaller.</summary>
        [UnityTest]
        public IEnumerator Cards_ReadWhole_InEveryLanguage_OnTheSmallestPhone()
        {
            MapSceneSetup.EnsureLocalization();
            var safe = new Rect(47f, 21f, 750f, 369f);
            var shell = Shell();
            shell.Apply(844f, 390f, safe);
            var panel = shell.StaffPanel;
            Assert.IsTrue(panel.Open());
            yield return WaitForCopy(panel);
            var before = LocaleService.CurrentCode;
            foreach (var code in new[] { LocaleCodes.English, LocaleCodes.Turkish, LocaleCodes.German })
            {
                LocaleService.TrySelect(code);
                for (var frame = 0; frame < 300 && panel.TitleText != Copy(OpsContent.StaffTitle); frame++)
                {
                    shell.Apply(844f, 390f, safe);
                    yield return null;
                }

                Assert.AreEqual(Copy(OpsContent.StaffTitle), panel.TitleText, code);
                for (var level = 0; level < 3; level++)
                {
                    panel.SelectLevel(0, level);
                    panel.SelectLevel(1, level);
                    AssertWhole(panel, code + " level " + level);
                }

                Assert.IsTrue(panel.OpenTeam(0), code);
                AssertWhole(panel, code + " team");
                Assert.IsTrue(panel.CloseTeam(), code);
            }

            LocaleService.TrySelect(before);
        }

        /// <summary>
        /// Owner, 18 December: the panel says something only for a command's result, a read problem or who is missing to
        /// earn, on its own line under the totals; with commands off (the demo) it is quiet.
        /// </summary>
        [UnityTest]
        public IEnumerator Note_SpeaksOnlyForResultsAndReadProblems()
        {
            MapSceneSetup.EnsureLocalization();
            var shell = Shell();
            shell.Apply(932f, 430f, Safes[2]);
            var panel = shell.StaffPanel;
            Assert.IsTrue(panel.Open());
            yield return WaitForCopy(panel);
            Assert.AreEqual(string.Empty, panel.NoteText, "demo: quiet");

            var source = new HoldSource();
            panel.Bind(source);
            panel.Refresh();
            Assert.IsTrue(panel.Hire(0));
            source.Reply(FacilityStaffResult.Failure("STAFF_LIMIT_REACHED"));
            panel.Refresh();
            Assert.AreEqual(OpsContent.ErrorStaffLimitReached, panel.MessageKey);
            Assert.IsFalse(string.IsNullOrEmpty(panel.NoteText), "a refusal is said");

            panel.Bind(new NoRosterSource());
            panel.Refresh();
            Assert.AreEqual(Copy(OpsContent.StaffUnavailable), panel.EmptyText, "no roster: a plain warning");
            Assert.IsTrue(panel.EmptyAction.gameObject.activeSelf, "and a way to read again");
            Assert.AreEqual(0, panel.RoleCards);
            Assert.AreEqual(string.Empty, panel.NoteText);
            Assert.AreNotEqual(Copy(OpsContent.StaffHold), panel.EmptyText, "never the developer note");
            AssertNoRawKeys(panel);
        }

        /// <summary>
        /// One half of the pair earns nothing while the player is away (played on the local server, 27 Dec): the header says
        /// who is missing, whole in every language on the smallest phone, on at most two lines under the totals.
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
            var size = note.rectTransform.rect;
            Assert.Greater(size.width, 100f);
            foreach (var line in OpsContent.Lines)
            {
                if (line.Key != OpsContent.StaffNeedsBoth && line.Key != OpsContent.StaffNeedsOperator && line.Key != OpsContent.StaffNeedsWorker)
                    continue;
                foreach (var copy in new[] { line.English, line.Turkish, line.German })
                {
                    var settings = note.GetGenerationSettings(new Vector2(size.width, 0f));
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    settings.horizontalOverflow = HorizontalWrapMode.Wrap;
                    var high = note.cachedTextGeneratorForLayout.GetPreferredHeight(copy, settings) / note.pixelsPerUnit;
                    Assert.LessOrEqual(high, size.height + 1f, "whole: " + copy);
                }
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

        /// <summary>Readable type, and every control inside the panel with a full touch area that no other control's covers.</summary>
        static void Check(FacilityStaffPanel panel, string label)
        {
            var m = panel.Metrics;
            var font = m.CanvasFont(FacilityStaffLayout.MinReadablePoints);
            var texts = panel.Texts;
            for (var i = 0; i < texts.Length; i++)
            {
                if (texts[i].gameObject.activeInHierarchy && texts[i].text.Length > 0)
                    Assert.GreaterOrEqual(texts[i].fontSize, font - 1, label + " " + texts[i].name + " readable");
            }

            var touch = FacilityStaffLayout.TouchPoints * m.Point - 0.6f;
            var buttons = panel.PanelRect.GetComponentsInChildren<Button>(false);
            Assert.Greater(buttons.Length, 3, label);
            var areas = new Rect[buttons.Length];
            for (var i = 0; i < buttons.Length; i++)
            {
                areas[i] = Area(buttons[i], m.CanvasScale);
                Assert.GreaterOrEqual(areas[i].width, touch, label + " " + buttons[i].name + " width");
                Assert.GreaterOrEqual(areas[i].height, touch, label + " " + buttons[i].name + " height");
                Assert.IsTrue(ShellFrameLayout.Contains(m.Panel, areas[i]), label + " " + buttons[i].name + " " + areas[i] + " in " + m.Panel);
            }

            for (var a = 0; a < buttons.Length; a++)
            {
                for (var b = a + 1; b < buttons.Length; b++)
                {
                    // The way back reaches up over the Staff tab's foot; both do the same there.
                    if (buttons[a] == panel.TeamBackButton || buttons[b] == panel.TeamBackButton)
                        continue;
                    var w = Mathf.Min(areas[a].xMax, areas[b].xMax) - Mathf.Max(areas[a].xMin, areas[b].xMin);
                    var h = Mathf.Min(areas[a].yMax, areas[b].yMax) - Mathf.Max(areas[a].yMin, areas[b].yMin);
                    Assert.IsFalse(w > m.Point && h > m.Point, label + " " + buttons[a].name + " " + areas[a] + " over " + buttons[b].name + " " + areas[b]);
                }
            }
        }

        /// <summary>The union of what takes a button's touches, in screen pixels.</summary>
        static Rect Area(Button button, float scale)
        {
            var root = button.GetComponentInParent<Canvas>().rootCanvas.transform;
            var has = false;
            var area = default(Rect);
            var corners = new Vector3[4];
            foreach (var graphic in button.GetComponentsInChildren<Graphic>(false))
            {
                if (!graphic.raycastTarget)
                    continue;
                graphic.rectTransform.GetWorldCorners(corners);
                var canvas = (RectTransform)root;
                Vector2 min = canvas.InverseTransformPoint(corners[0]);
                Vector2 max = canvas.InverseTransformPoint(corners[2]);
                min = (min - canvas.rect.min) * scale;
                max = (max - canvas.rect.min) * scale;
                area = has
                    ? Rect.MinMaxRect(Mathf.Min(area.xMin, min.x), Mathf.Min(area.yMin, min.y), Mathf.Max(area.xMax, max.x), Mathf.Max(area.yMax, max.y))
                    : Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                has = true;
            }

            Assert.IsTrue(has, button.name + " takes touches");
            return area;
        }

        static void AssertWhole(FacilityStaffPanel panel, string label)
        {
            foreach (var text in panel.PanelRect.GetComponentsInChildren<Text>(false))
                StringAssert.DoesNotContain("\u2026", text.text, label + " " + text.transform.parent.name + "/" + text.name);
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

            public void RemoveOperator()
            {
                _demo.Fire(FacilityDemoStaffSource.DemoOperatorId, null);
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
