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

        /// <summary>Owner, 28 Dec: one panel for building and staff; three role cards side by side, a role's employees beside its card.</summary>
        [Test]
        public void Layout_StaysInTheFrameWithFullTouchTargets_AndSharesTheBuildPanelsHeader()
        {
            for (var s = 0; s < Screens.Length; s++)
            {
                var w = Screens[s].x;
                var h = Screens[s].y;
                var label = w + "x" + h;
                var m = FacilityStaffLayout.Evaluate(w, h, Safes[s]);
                var build = FacilityBuildLayout.Evaluate(w, h, Safes[s], false);
                Rect[] parts =
                {
                    m.Entry, m.Panel, m.Close, m.Shared.Header, m.Shared.BuildTab, m.Shared.StaffTab, m.Shared.Info, m.Shared.Body,
                    m.Card(0), m.Card(1), m.Card(2), m.Team, m.TeamTitle, m.List, m.Confirm, m.ConfirmKeep, m.ConfirmFire
                };
                for (var p = 0; p < parts.Length; p++)
                {
                    Assert.Greater(parts[p].width, 1f, label + " part " + p);
                    Assert.Greater(parts[p].height, 1f, label + " part " + p);
                    Assert.IsTrue(ShellFrameLayout.Contains(m.Frame, parts[p]), label + " part " + p + " " + parts[p] + " in " + m.Frame);
                    Assert.GreaterOrEqual(parts[p].xMin, Safes[s].xMin - 0.5f, label + " left safe " + p);
                    Assert.LessOrEqual(parts[p].xMax, Safes[s].xMax + 0.5f, label + " right safe " + p);
                    if (p > 0)
                        Assert.IsTrue(ShellFrameLayout.Contains(m.Panel, parts[p]), label + " part " + p + " in the panel");
                }

                var touch = FacilityStaffLayout.TouchPoints * m.Point - 0.5f;
                Rect[] targets = { m.Entry, m.Close, m.Shared.BuildTab, m.Shared.StaffTab, m.ConfirmKeep, m.ConfirmFire };
                for (var t = 0; t < targets.Length; t++)
                {
                    Assert.GreaterOrEqual(targets[t].width, touch, label + " target " + t + " width");
                    Assert.GreaterOrEqual(targets[t].height, touch, label + " target " + t + " height");
                }

                Assert.GreaterOrEqual(FacilityStaffLayout.RowPoints * m.Point, touch, label + " rows hold a touch-size button");
                Assert.IsFalse(m.Entry.Overlaps(build.Entry), label + " Staff and Build buttons");
                Assert.IsFalse(m.Entry.Overlaps(build.Chip), label + " Staff button and construction chip");

                // Changing the tab changes only the cards: header, tabs and close button stay where they are.
                Assert.AreEqual(build.Tray.x, m.Panel.x, 0.5f, label + " same left edge");
                Assert.AreEqual(build.Tray.width, m.Panel.width, 0.5f, label + " same width");
                Assert.AreEqual(build.Tray.yMin, m.Panel.yMin, 0.5f, label + " same foot");
                Assert.AreEqual(build.TrayClose.x, m.Close.x, 0.5f, label + " close button in the same column");
                Assert.IsFalse(m.Shared.BuildTab.Overlaps(m.Shared.StaffTab), label + " tabs");
                Assert.IsFalse(m.Shared.Info.Overlaps(m.Shared.StaffTab), label + " tabs and totals");
                Assert.IsFalse(m.Shared.Info.Overlaps(m.Close), label + " totals and close");
                Assert.IsFalse(m.Shared.Body.Overlaps(m.Shared.Header), label + " cards under the header");

                var gap = FacilityStaffLayout.GapPoints * m.Point - 0.5f;
                Assert.GreaterOrEqual(m.Card(1).xMin - m.Card(0).xMax, gap, label + " cards 0 and 1");
                Assert.GreaterOrEqual(m.Card(2).xMin - m.Card(1).xMax, gap, label + " cards 1 and 2");
                Assert.GreaterOrEqual(m.Team.xMin - m.Card(0).xMax, gap, label + " a role's card and its employees");
                Assert.IsFalse(m.TeamTitle.Overlaps(m.List), label + " the title over the list");
                Assert.IsFalse(m.ConfirmKeep.Overlaps(m.ConfirmFire), label + " confirm buttons");
                // A full role (two workers on two ramps) shows whole, without scrolling.
                Assert.GreaterOrEqual(m.List.height, (FacilityStaffLayout.RowPoints * 2f + FacilityStaffLayout.RowGapPoints) * m.Point, label + " two rows show");
                Assert.AreEqual(FacilityStaffLayout.BodyPoints * m.Point, m.Shared.Body.height, 0.5f, label + " the cards have their whole height");
            }
        }

        /// <summary>From its top a card has the picture with the name, two lines, the levels and the button; none lies on another.</summary>
        [Test]
        public void Card_PartsFollowEachOther()
        {
            Assert.GreaterOrEqual(FacilityStaffLayout.NameTopPoints, FacilityStaffLayout.CountTopPoints + FacilityStaffLayout.CountPoints);
            Assert.GreaterOrEqual(FacilityStaffLayout.LinesTopPoints, FacilityStaffLayout.NameTopPoints + FacilityStaffLayout.NamePoints);
            Assert.GreaterOrEqual(FacilityStaffLayout.LevelsTopPoints, FacilityStaffLayout.LinesTopPoints + FacilityStaffLayout.LinePoints * 2f);
            var button = FacilityStaffLayout.BodyPoints - FacilityStaffLayout.ButtonBottomPoints - UiMetrics.PrimaryHeight;
            Assert.GreaterOrEqual(button, FacilityStaffLayout.LevelsTopPoints + FacilityStaffLayout.LevelsPoints);
            Assert.GreaterOrEqual(FacilityStaffLayout.MinReadablePoints, 12f);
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
                OpsContent.StaffLevelShort, OpsContent.StaffCardPrep, OpsContent.StaffCardRamp, OpsContent.StaffCardSalary,
                OpsContent.StaffLoadsPerHour, OpsContent.StaffPayPerHour,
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

            Assert.AreEqual("Haftalık sıralama yeni sezonla yakında dönüyor.", Turkish(OpsContent.CompanyLeaderboardNotice));
            Assert.AreEqual("The weekly leaderboard returns soon with a new season.", English(OpsContent.CompanyLeaderboardNotice));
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
