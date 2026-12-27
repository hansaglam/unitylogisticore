using LogistiCore.Localization;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Staff screen geometry and demo data without a scene: everything between the bars inside the
    /// safe area, full touch targets, nothing overlapping, at the three reference screens; the demo
    /// roster follows STAFF_CONTRACT's synthetic catalog and sends nothing; the rewarded-ad switch
    /// defaults to hidden.
    /// </summary>
    public sealed class FacilityStaffLayoutTests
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

        [Test]
        public void Layout_StaysInTheFrameWithFullTouchTargetsAndTheNoteNeverTouchesTheList()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                var m = FacilityStaffLayout.Evaluate(w, h, Safes[s]);
                var build = FacilityBuildLayout.Evaluate(w, h, Safes[s], false);
                Rect[] parts = { m.Entry, m.Panel, m.Header, m.Close, m.Summary, m.Tabs, m.List, m.Note };
                for (var p = 0; p < parts.Length; p++)
                {
                    Assert.Greater(parts[p].width, 1f, label + " part " + p);
                    Assert.Greater(parts[p].height, 1f, label + " part " + p);
                    Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, parts[p]), label + " part " + p + " " + parts[p] + " in " + m.Frame);
                    Assert.GreaterOrEqual(parts[p].xMin, Safes[s].xMin - 0.5f, label + " left safe " + p);
                    Assert.LessOrEqual(parts[p].xMax, Safes[s].xMax + 0.5f, label + " right safe " + p);
                }

                var touch = FacilityStaffLayout.TouchPoints * m.Point - 0.5f;
                Assert.GreaterOrEqual(m.Entry.width, touch, label);
                Assert.GreaterOrEqual(m.Entry.height, touch, label);
                Assert.GreaterOrEqual(m.Close.width, touch, label);
                Assert.GreaterOrEqual(m.Close.height, touch, label);
                Assert.GreaterOrEqual(FacilityStaffLayout.RowPoints * m.Point, touch, label + " rows hold a touch-size button");

                Assert.IsFalse(m.Entry.Overlaps(build.Entry), label + " Staff and Build buttons");
                Assert.IsFalse(m.Entry.Overlaps(build.Chip), label + " Staff button and construction chip");
                // Visual identity step 7: one list under two tabs ("Your staff" / "Hire"), not two columns.
                Assert.AreEqual(m.Hired, m.Hire, label + " one list, the tab picks what it shows");
                Assert.IsFalse(m.TabHired.Overlaps(m.TabHire), label + " tabs");
                Assert.GreaterOrEqual(m.TabHired.height, touch, label + " tab height");
                Assert.GreaterOrEqual(m.TabHire.width, touch, label + " tab width");
                Assert.IsFalse(m.Tabs.Overlaps(m.List), label + " tabs over the list");
                Assert.IsFalse(m.Summary.Overlaps(m.Tabs) || m.Summary.Overlaps(m.List), label + " summary over the tabs and list");
                // The note has its own band, a whole gap under the list: no line at the panel's foot touches the list.
                Assert.IsFalse(m.Note.Overlaps(m.List), label + " note under the list");
                Assert.GreaterOrEqual(m.List.yMin - m.Note.yMax, FacilityStaffLayout.GapPoints * m.Point - 0.5f, label + " gap between list and note");
                // With nothing to say the band goes and the list takes its room.
                var quiet = FacilityStaffLayout.Evaluate(w, h, Safes[s], true, false);
                Assert.Less(quiet.List.yMin, m.List.yMin, label + " no note: the list reaches lower");
                Assert.AreEqual(0f, quiet.Note.height, label + " no note: no band");
                Assert.IsTrue(ShellFrameLayout.Contains(quiet.Frame, quiet.List), label + " no note: list in the frame");
                Assert.GreaterOrEqual(quiet.List.yMin, quiet.Panel.yMin, label + " no note: list in the panel");
                Assert.IsFalse(m.Close.Overlaps(m.Summary), label + " close and summary");
                Assert.Greater(m.Hired.height, FacilityStaffLayout.RowPoints * m.Point, label + " at least one row shows");

                // A three-line row: the hire button and the lines fit the column.
                var hireRow = m.Hire.width / m.Point;
                Assert.Greater(hireRow - FacilityStaffLayout.ButtonWidthPoints - FacilityStaffLayout.PadPoints * 2f, 150f, label + " room for the lines beside Hire");
            }
        }

        [Test]
        public void Layout_TypeStaysReadable()
        {
            Assert.GreaterOrEqual(FacilityStaffLayout.CaptionPoints, FacilityStaffLayout.MinReadablePoints);
            Assert.GreaterOrEqual(FacilityStaffLayout.BodyPoints, FacilityStaffLayout.MinReadablePoints);
            Assert.GreaterOrEqual(FacilityStaffLayout.ButtonPoints, FacilityStaffLayout.MinReadablePoints);
            // Three lines of at most body type fit a row.
            Assert.GreaterOrEqual(FacilityStaffLayout.RowPoints - FacilityStaffLayout.PadPoints * 0.5f, 3f * FacilityStaffLayout.BodyPoints * 1.15f);
        }

        [Test]
        public void Demo_FollowsTheSyntheticCatalogAndSendsNothing()
        {
            FacilityDemoStaffSource.Reset();
            var demo = new FacilityDemoStaffSource();
            Assert.IsTrue(demo.IsDemo);
            Assert.IsTrue(demo.CommandsAvailable, "owner, 23 Dec: the demo can be played to the end");
            Assert.IsTrue(demo.TryGetRoster(out var roster));
            Assert.AreEqual(2, roster.Employees.Length);
            Assert.AreEqual(2, roster.TotalHired);
            Assert.AreEqual(16, roster.MaxStaffTotal);
            Assert.AreEqual("LGC", roster.Currency);
            Assert.AreEqual(2, roster.Scale);
            Assert.AreEqual(3, roster.Roles.Length);
            Assert.AreEqual(FacilityStaffRoles.Worker, roster.Roles[0].Role);
            Assert.AreEqual(FacilityStaffRoles.Operator, roster.Roles[1].Role);
            Assert.AreEqual(FacilityStaffRoles.Manager, roster.Roles[2].Role);

            // STAFF_CONTRACT §14: 2 ramps and no cold room give worker 2, operator 2, manager 1.
            Assert.AreEqual(2, roster.Roles[0].Limit);
            Assert.AreEqual(2, roster.Roles[1].Limit);
            Assert.AreEqual(1, roster.Roles[2].Limit);
            Assert.AreEqual("300000", roster.Roles[0].Options[0].HirePrice);
            Assert.AreEqual("30000", roster.Roles[0].Options[0].SalaryPerHour);
            Assert.AreEqual("400000", roster.Roles[1].Options[0].HirePrice);
            Assert.AreEqual("1500000", roster.Roles[2].Options[0].HirePrice);
            Assert.IsTrue(roster.Roles[2].Options[0].Effects.OfflineCapBonus);
            Assert.AreEqual(FacilityStaffRoles.BlockedLocked, roster.Roles[2].Options[0].BlockedReason);

            FacilityStaffResult hire = default;
            demo.Hire(FacilityStaffRoles.Worker, 1, r => hire = r);
            Assert.IsTrue(hire.Ok);
            Assert.AreEqual(300000, FacilityDemoStaffSource.Spent, "the demo company pays the option's price");
            demo.TryGetRoster(out roster);
            Assert.AreEqual(3, roster.TotalHired);
            Assert.AreEqual(FacilityStaffRoles.BlockedLimit, roster.Roles[0].Options[0].BlockedReason);
            demo.Hire(FacilityStaffRoles.Worker, 1, r => hire = r);
            Assert.IsFalse(hire.Ok, "the role is full");
            FacilityStaffResult fire = default;
            demo.Fire(FacilityDemoStaffSource.DemoWorkerId, r => fire = r);
            Assert.IsTrue(fire.Ok);
            Assert.AreEqual(300000, FacilityDemoStaffSource.Spent, "no refund");
            FacilityDemoStaffSource.Reset();
        }

        [Test]
        public void Roles_AndBlockedReasons_HaveCopy()
        {
            Assert.AreEqual(OpsContent.StaffRoleWorker, FacilityStaffRoles.NameKey(FacilityStaffRoles.Worker));
            Assert.AreEqual(OpsContent.StaffRoleOperator, FacilityStaffRoles.NameKey(FacilityStaffRoles.Operator));
            Assert.AreEqual(OpsContent.StaffRoleManager, FacilityStaffRoles.NameKey(FacilityStaffRoles.Manager));
            Assert.AreEqual(string.Empty, FacilityStaffRoles.NameKey("driver"), "drivers are not facility staff");
            Assert.AreEqual(OpsContent.StaffBlockedLocked, FacilityStaffRoles.BlockedKey("locked"));
            Assert.AreEqual(OpsContent.StaffBlockedLimit, FacilityStaffRoles.BlockedKey("limit_reached"));
            Assert.AreEqual(OpsContent.StaffBlockedFunds, FacilityStaffRoles.BlockedKey("insufficient_funds"));
            Assert.AreEqual(string.Empty, FacilityStaffRoles.BlockedKey(null));
            Assert.AreEqual("errors.staff_limit_reached", FacilityStaffResult.Failure("STAFF_LIMIT_REACHED").MessageKey);
            Assert.AreEqual(OpsContent.ErrorStaffLimitReached, FacilityStaffResult.Failure("STAFF_LIMIT_REACHED").MessageKey);
        }

        [Test]
        public void RewardedAds_AreHiddenByDefault()
        {
            Assert.IsFalse(UiFeatures.RewardedAds, "v2.0 hides every rewarded-ad option");
            var withAds = FacilityBuildLayout.Evaluate(932f, 430f, Safes[2]);
            var withoutAds = FacilityBuildLayout.Evaluate(932f, 430f, Safes[2], false);
            Assert.Less(withoutAds.Confirm.height, withAds.Confirm.height, "the confirm is shorter without the ad row");
            Assert.AreEqual(0f, withoutAds.ConfirmAd.width);
            Assert.IsFalse(withoutAds.ConfirmKeep.Overlaps(withoutAds.ConfirmBody));
            Assert.IsTrue(ShellFrameLayout.Contains(withoutAds.Confirm, withoutAds.ConfirmKeep));
            Assert.IsTrue(ShellFrameLayout.Contains(withoutAds.Confirm, withoutAds.ConfirmCancel));
        }

        [Test]
        public void NewOpsKeys_HaveEnglishTurkishAndGermanCopy()
        {
            string[] keys =
            {
                OpsContent.FacilityRampsTitle, OpsContent.FacilityRampsLoading, OpsContent.FacilityRampsDocking, OpsContent.FacilityRampsFree,
                OpsContent.FleetDutyActive, OpsContent.FleetDutyOnDelivery, OpsContent.FleetDutyMaintenance, OpsContent.FleetDutyIdle,
                OpsContent.FleetDriver, OpsContent.FleetDriverNone, OpsContent.FleetOperation, OpsContent.FleetOperationRoute,
                OpsContent.FleetOperationFacility, OpsContent.FleetOperationWorkshop, OpsContent.FleetOperationNone, OpsContent.FleetLocation,
                OpsContent.FleetFollow, OpsContent.FleetAssignDriver, OpsContent.FleetMaintenance, OpsContent.FleetActionsHold, OpsContent.FleetDemo,
                OpsContent.StaffOpen, OpsContent.StaffTitle, OpsContent.StaffHeadcount, OpsContent.StaffSalaries, OpsContent.StaffHired,
                OpsContent.StaffNone, OpsContent.StaffHireTitle, OpsContent.StaffRoleWorker, OpsContent.StaffRoleOperator, OpsContent.StaffRoleManager,
                OpsContent.StaffRoleCount, OpsContent.StaffLevel, OpsContent.StaffRequires, OpsContent.StaffHirePrice, OpsContent.StaffSalary,
                OpsContent.StaffEffectPrep, OpsContent.StaffEffectRamp, OpsContent.StaffEffectManager, OpsContent.StaffHire, OpsContent.StaffFire,
                OpsContent.StaffBlockedLocked, OpsContent.StaffBlockedLimit, OpsContent.StaffBlockedFunds, OpsContent.StaffLimitHint,
                OpsContent.StaffNeedsOperator, OpsContent.StaffNeedsWorker, OpsContent.StaffNeedsBoth,
                OpsContent.StaffHold, OpsContent.StaffBusy, OpsContent.StaffDone, OpsContent.CompanyLeaderboardNotice
            };
            for (var i = 0; i < keys.Length; i++)
            {
                var found = false;
                for (var l = 0; l < OpsContent.Lines.Length; l++)
                {
                    var line = OpsContent.Lines[l];
                    if (line.Key != keys[i])
                        continue;
                    found = true;
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line.English), keys[i]);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line.Turkish), keys[i]);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(line.German), keys[i]);
                }

                Assert.IsTrue(found, keys[i] + " has a line");
                Assert.Contains(keys[i], OpsContent.Keys, keys[i] + " is listed");
            }

            Assert.AreEqual("Haftalık sıralama yeni sezonla Ocak'ta dönüyor.", Turkish(OpsContent.CompanyLeaderboardNotice));
            Assert.AreEqual("The weekly leaderboard returns with a new season in January.", English(OpsContent.CompanyLeaderboardNotice));
            Assert.AreEqual("Takip Et", Turkish(OpsContent.FleetFollow));
            Assert.AreEqual("Boşta", Turkish(OpsContent.FleetDutyIdle));
            Assert.AreEqual("Sevkiyatta", Turkish(OpsContent.FleetDutyOnDelivery));
            Assert.AreEqual("Bakımda", Turkish(OpsContent.FleetDutyMaintenance));
            Assert.AreEqual("Aktif", Turkish(OpsContent.FleetDutyActive));
        }

        static string English(string key)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                if (OpsContent.Lines[i].Key == key)
                    return OpsContent.Lines[i].English;
            }

            return null;
        }

        static string Turkish(string key)
        {
            for (var i = 0; i < OpsContent.Lines.Length; i++)
            {
                if (OpsContent.Lines[i].Key == key)
                    return OpsContent.Lines[i].Turkish;
            }

            return null;
        }
    }
}
