using System;
using LogistiCore.Backend;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using static LogistiCore.Tests.Fb12JobScreenChecks;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner, 21 Dec (Jobs panel, Görev 8 decisions and the visual refresh): on a 844×390 phone the job list shows each
    /// contract's reward in amber and marks the selected row in cyan; the head's steps are a numbered strip (current
    /// cyan, passed ticked, next muted); the route options are glass cards that lead with the kind's icon, the duration
    /// and the net, keep km, toll and speed premium small after their icons and carry the road events as badges (place
    /// and time, no event name); "Accept" is the one amber primary button beside two glass buttons with icons. The
    /// card's demo line is gone on a short screen, a reroute opens with its note whole in view, and no text is cut.
    /// Opened as the player does it: the real scene, the route demo, Ankara's city panel, "Go to job".
    /// </summary>
    public sealed class MapJobsPanelLookTests
    {
        static readonly string[] Locales = { LocaleCodes.Turkish, LocaleCodes.English, LocaleCodes.German };
        static readonly string[] TrEn = { LocaleCodes.Turkish, LocaleCodes.English };
        static readonly DateTime Start = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
        DateTime _now;

        [SetUp]
        public void SetUp()
        {
            MapRouteColumnsTests.Reset();
            _now = Start;
        }

        [TearDown]
        public void TearDown()
        {
            MapDispatchDemo.UseClockForTests(null);
            ClientServerClock.ResetForTests();
            MapRouteColumnsTests.Reset();
            ClientJobsRuntime.ReleaseNoSessionForTests();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            LocaleService.TrySelect(LocaleCodes.English);
        }

        /// <summary>The empty part of a line's box under its letters, in pixels: about a sixth of the font size.</summary>
        static float LineAir(Text label)
        {
            return 0.5f + label.fontSize * label.canvas.scaleFactor * 0.16f;
        }

        [Test]
        [JobsListScreen]
        public void RouteCards_LeadWithKindIconDurationAndNet_SmallFactsAfterIcons_AllInView_844x390_TrEn()
        {
            foreach (var locale in TrEn)
            MapRouteColumnsTests.WithDemoJob(locale, MapDispatchDemo.JobYalova, (shell, jobs, label) =>
            {
                var card = jobs.RouteCard;
                Assert.AreEqual(3, card.OptionCount, label);
                Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobYalova, out var item), label);
                var culture = LocaleService.CurrentCulture;
                var kinds = new[] { UiIcons.RouteShortest, UiIcons.RouteFastest, UiIcons.RouteNoMotorway };
                var viewport = World(jobs.DetailViewport);
                Assert.AreEqual(0f, jobs.DetailScrollY, 0.01f, label + " opens unscrolled");
                Assert.IsFalse(card.DemoMarkVisible, label + " a short screen drops the card's demo line");
                Assert.IsTrue(jobs.DemoToggleVisible, label + " \"End demo\" stays");
                for (var i = 0; i < 3; i++)
                {
                    var what = label + " card " + i;
                    var option = item.RouteOptions[i];
                    var column = World(card.OptionRect(i));
                    Assert.IsTrue(Contains(viewport, column), what + " is whole in view without a scroll: " + column + " in " + viewport);
                    Assert.AreSame(UiIcons.Get(kinds[i]), card.OptionKindIconSprite(i), what + " the kind's icon");
                    Assert.AreEqual(Copy(MapDispatchCopy.KindKey(option.Kind)), card.OptionTitle(i), what + " the title is the kind");

                    var duration = card.OptionDurationLabel(i);
                    var net = card.OptionNetLabel(i);
                    var facts = card.OptionFactsLabel(i);
                    var settlement = option.Settlement;
                    Assert.AreEqual(MapDispatchCopy.Duration(option.DurationMs, culture), duration.text, what + " duration");
                    Assert.AreEqual(
                        string.Format(culture, Copy(OpsContent.RouteNet), MapDispatchCopy.Money(settlement.NetReward, settlement.Currency, settlement.Scale, culture)),
                        net.text,
                        what + " net");
                    foreach (var big in new[] { duration, net })
                    {
                        Assert.AreSame(UiFonts.SemiBold, big.font, what + " \"" + big.text + "\" is heavy");
                        Assert.Greater(big.fontSize, facts.fontSize, what + " \"" + big.text + "\" is bigger than the small facts");
                        Assert.AreEqual(MapHudPalette.Ink, big.color, what + " \"" + big.text + "\"");
                    }

                    Assert.AreSame(UiFonts.Regular, facts.font, what + " the small facts are light");
                    Assert.AreEqual(MapHudPalette.InkMuted, facts.color, what + " and muted");
                    // Top to bottom. On a tight card a line may start in the air under the letters of the line above
                    // it (LineAir), never in the letters.
                    var title = World(card.OptionTitleLabel(i).rectTransform);
                    Assert.GreaterOrEqual(title.yMin, World(duration.rectTransform).yMax - LineAir(card.OptionTitleLabel(i)), what + " title, then duration");
                    Assert.GreaterOrEqual(World(duration.rectTransform).yMin, World(net.rectTransform).yMax - LineAir(duration), what + " then net");
                    Assert.GreaterOrEqual(World(net.rectTransform).yMin, World(facts.rectTransform).yMax - LineAir(net), what + " then the small facts");

                    // The small facts: a line each, every line after its icon. Km first; the toll is the option's own.
                    var lines = facts.text.Split('\n');
                    Assert.AreEqual(lines.Length, card.OptionFactIconCount(i), what + " every small line has its icon: \"" + facts.text + "\"");
                    Assert.AreSame(UiIcons.Get(UiIcons.Distance), card.OptionFactIconSprite(i, 0), what + " km icon");
                    StringAssert.Contains(MapDispatchCopy.Km(option.DistanceKm, culture), lines[0], what);
                    StringAssert.Contains(
                        string.Format(culture, Copy(OpsContent.RouteTollShort), MapDispatchCopy.Money(settlement.TollCost, settlement.Currency, settlement.Scale, culture)),
                        facts.text,
                        what + " toll");
                    if (option.MountainPass)
                        StringAssert.Contains(Copy(OpsContent.RouteMountain), facts.text, what + " the mountain pass is not lost");

                    Assert.AreEqual(i == 0, card.OptionPickedMarkVisible(i), what + " only the picked card has the tick");
                    Assert.AreEqual(i == 0 ? MapDispatchCopy.SelectedOptionColor : MapDispatchCopy.OtherRouteColor, card.OptionColor(i), what + " edge");
                    AssertNoAmber(card.OptionRect(i), what);
                }

                // Bolu's snow on the shortest route: one badge, icon, place and the option's own real time; no event name.
                Assert.AreEqual(1, card.OptionBadgeCount(0), label + " one event on the shortest route");
                Assert.AreEqual(0, card.OptionBadgeCount(2), label + " none on the toll-free route");
                var shortest = item.RouteOptions[0];
                Assert.IsTrue(shortest.TryExtraMs(shortest.ActiveEventIds[0], out var extraMs), label);
                var badge = card.OptionBadgeLabel(0, 0);
                StringAssert.Contains(MapDispatchCard.MapLine(MapContent.PlaceBoluDagi), badge.text, label + " the place");
                StringAssert.Contains("+" + MapDispatchCopy.Duration(extraMs, culture), badge.text, label + " the option's real time");
                StringAssert.DoesNotContain(Copy(MapDispatchCopy.EventKey(MapRoadEventType.Snow)), badge.text, label + " the icon names the event");
                Assert.IsFalse(badge.text.Contains("\n"), label + " one line");
                Assert.IsFalse(card.OptionBadgeGood(0, 0), label);
                Assert.AreEqual(MapDispatchCopy.EventColor, badge.color, label + " a bad event is pink");
                Assert.AreSame(MapDispatchCopy.EventPicture(MapRoadEventType.Snow), card.OptionBadgeIconSprite(0, 0), label);
                var badgeRect = World(card.OptionBadgeRect(0, 0));
                Assert.IsTrue(Contains(World(card.OptionRect(0)), badgeRect), label + " the badge is on its card");
                Assert.LessOrEqual(badgeRect.yMax, World(card.OptionFactsLabel(0).rectTransform).yMin + 0.5f, label + " under the facts");

                // Picking another card moves the tick and the cyan edge.
                Assert.IsTrue(card.TapOption(1), label);
                Canvas.ForceUpdateCanvases();
                Assert.IsTrue(card.OptionPickedMarkVisible(1), label + " the tick moved");
                Assert.IsFalse(card.OptionPickedMarkVisible(0), label);
                Assert.AreEqual(MapDispatchCopy.SelectedOptionColor, card.OptionColor(1), label);
            });
        }

        [Test]
        [JobsListScreen]
        public void TwoCards_KmAndTollShareALine_EventsAreBadges_AndTitlesStayWhenScrolled_844x390_TrEnDe()
        {
            foreach (var locale in Locales)
            MapRouteColumnsTests.WithDemoJob(locale, MapDispatchDemo.JobKayseri, (shell, jobs, label) =>
            {
                var card = jobs.RouteCard;
                Assert.AreEqual(2, card.OptionCount, label);
                Assert.IsTrue(MapDispatch.Jobs.TryGet(MapDispatchDemo.JobKayseri, out var item), label);
                var culture = LocaleService.CurrentCulture;
                var fast = item.RouteOptions[1];
                var settlement = fast.Settlement;
                var lines = card.OptionFactsLabel(1).text.Split('\n');
                var toll = string.Format(culture, Copy(OpsContent.RouteTollShort), MapDispatchCopy.Money(settlement.TollCost, settlement.Currency, settlement.Scale, culture));
                Assert.AreEqual(MapDispatchCopy.Join(MapDispatchCopy.Km(fast.DistanceKm, culture), toll), lines[0], label + " km and toll on one line");
                Assert.AreEqual(
                    string.Format(culture, Copy(OpsContent.RouteSpeedPremium), settlement.SpeedPremiumText(culture)),
                    lines[lines.Length - 1],
                    label + " the speed premium on its own line");
                Assert.AreSame(UiIcons.Get(UiIcons.SpeedPremium), card.OptionFactIconSprite(1, lines.Length - 1), label + " after its icon");

                Assert.AreEqual(2, card.OptionBadgeCount(1), label + " road works and a clear road");
                var works = card.OptionBadgeLabel(1, 0);
                var clear = card.OptionBadgeLabel(1, 1);
                Assert.IsFalse(card.OptionBadgeGood(1, 0), label);
                Assert.IsTrue(card.OptionBadgeGood(1, 1), label);
                Assert.AreEqual(MapDispatchCopy.EventColor, works.color, label + " road works are pink");
                Assert.AreEqual(MapHudPalette.Cyan, clear.color, label + " a clear road is cyan");
                StringAssert.Contains("+", works.text, label);
                StringAssert.Contains("−", clear.text, label);
                StringAssert.DoesNotContain(Copy(MapDispatchCopy.EventKey(MapRoadEventType.RoadWorks)), works.text, label);
                StringAssert.DoesNotContain(Copy(MapDispatchCopy.EventKey(MapRoadEventType.ClearRoad)), clear.text, label);
                Assert.IsNotEmpty(card.OptionEvents(1), label);
                Assert.IsNotEmpty(card.OptionSurprise(1), label);
                for (var b = 0; b < 2; b++)
                {
                    Assert.IsTrue(Contains(World(card.OptionRect(1)), World(card.OptionBadgeRect(1, b))), label + " badge " + b + " is on its card");
                    Assert.IsFalse(card.OptionBadgeLabel(1, b).text.Contains("\n"), label + " badge " + b + " is one line");
                }

                Assert.LessOrEqual(World(card.OptionBadgeRect(1, 1)).yMax, World(card.OptionBadgeRect(1, 0)).yMin + 0.5f, label + " one badge under the other");

                // Scrolled past the cards' titles, the titles stay at the viewport's top.
                Assert.IsFalse(card.PinnedTitlesVisible, label + " not pinned while the titles are in view");
                var viewport = World(jobs.DetailViewport);
                var title = World(card.OptionTitleLabel(0).rectTransform);
                var units = jobs.DetailContent.lossyScale.y;
                var scroll = (viewport.yMax - title.yMin) / units + 2f;
                var room = jobs.DetailContent.rect.height - jobs.DetailViewport.rect.height;
                Assert.IsTrue(jobs.DetailScrollEnabled, label + " the detail scrolls");
                Assert.Greater(room, scroll, label + " room to scroll past the titles");
                jobs.DetailContent.anchoredPosition = new Vector2(0f, scroll);
                jobs.DetailScrollRect.onValueChanged.Invoke(Vector2.zero);
                Canvas.ForceUpdateCanvases();
                Assert.IsTrue(card.PinnedTitlesVisible, label + " the titles stay");
                var pinned = World(card.PinnedTitlesRect);
                viewport = World(jobs.DetailViewport);
                Assert.AreEqual(viewport.yMax, pinned.yMax, 0.5f, label + " at the viewport's top");
                Assert.IsTrue(Contains(viewport, pinned), label + " inside the viewport");
                for (var i = 0; i < 2; i++)
                    Assert.AreEqual(card.OptionTitle(i), card.PinnedTitleText(i), label + " title " + i);

                jobs.DetailContent.anchoredPosition = Vector2.zero;
                jobs.DetailScrollRect.onValueChanged.Invoke(Vector2.zero);
                Assert.IsFalse(card.PinnedTitlesVisible, label + " back at the top the cards' own titles show");
            });
        }

        [Test]
        [JobsListScreen]
        public void JobList_ShowsEachRewardInAmber_AndMarksTheSelectedRowInCyan_844x390_TrEnDe()
        {
            foreach (var locale in Locales)
            MapRouteColumnsTests.WithDemoJob(locale, MapDispatchDemo.JobYalova, (shell, jobs, label) =>
            {
                var rows = 0;
                var marked = -1;
                for (var i = 0; jobs.RowButton(i) != null && jobs.RowButton(i).gameObject.activeSelf; i++)
                {
                    rows++;
                    var what = label + " row " + i;
                    var row = World(jobs.RowRect(i));
                    var reward = jobs.RowRewardLabel(i);
                    Assert.IsNotEmpty(jobs.RowRewardText(i), what + " shows the contract's reward");
                    Assert.AreEqual(MapHudPalette.Amber, reward.color, what + " in amber");
                    Assert.AreSame(UiFonts.SemiBold, reward.font, what);
                    Assert.IsFalse(reward.text.Contains("…"), what + " \"" + reward.text + "\" is whole");
                    var rewardRect = World(reward.rectTransform);
                    Assert.IsTrue(Contains(row, rewardRect), what + " the reward is on its row");
                    Assert.GreaterOrEqual(rewardRect.xMin, row.center.x, what + " at the right");
                    Assert.IsFalse(Overlaps(rewardRect, World(jobs.RowMetaLabel(i).rectTransform)), what + " clear of the cargo line");
                    Assert.IsFalse(Overlaps(rewardRect, World(jobs.RowTitleLabel(i).rectTransform)), what + " clear of the route");
                    Assert.AreSame(UiFonts.SemiBold, jobs.RowTitleLabel(i).font, what + " the route is heavy");
                    Assert.AreEqual(MapHudPalette.InkMuted, jobs.RowMetaLabel(i).color, what + " the cargo line is muted");
                    if (!jobs.RowSelectedMarkVisible(i))
                        continue;
                    Assert.AreEqual(-1, marked, what + " one selected row");
                    marked = i;
                    Assert.AreEqual(MapHudPalette.Cyan, jobs.RowSelectedMark(i).color, what + " the mark is cyan");
                    var mark = World(jobs.RowSelectedMark(i).rectTransform);
                    Assert.AreEqual(row.xMin, mark.xMin, 1f, what + " the mark is the row's left edge");
                    Assert.Less(mark.width, row.width * 0.05f, what + " a line, not a fill");
                    Assert.AreEqual(jobs.HeadRewardText, jobs.RowRewardText(i), what + " the same server value as the head");
                    StringAssert.StartsWith(jobs.RowTitleText(i), jobs.DetailName, what + " is the open job");
                }

                Assert.GreaterOrEqual(rows, 2, label);
                Assert.GreaterOrEqual(marked, 0, label + " the selected row is marked");
                Assert.IsTrue(jobs.HeadShowsReward, label + " the head carries the reward");
                Assert.AreEqual(MapHudPalette.Amber, jobs.DetailHeadTailLabel.color, label + " in amber");
            });
        }

        [Test]
        [JobsListScreen]
        public void StepStrip_NumbersTheSteps_CurrentCyan_PassedTicked_NextMuted_844x390()
        {
            foreach (var locale in Locales)
            MapRouteColumnsTests.WithDemoJob(locale, MapDispatchDemo.JobYalova, (shell, jobs, label) =>
            {
                var card = jobs.RouteCard;
                var scale = shell.GetComponentInParent<Canvas>().scaleFactor;
                var culture = LocaleService.CurrentCulture;
                AssertSteps(card, label + " an offer", MapStepMark.Current, MapStepMark.Next, MapStepMark.Next);
                Assert.AreEqual(2, card.StepChevronCount, label + " a \"›\" between the steps");
                var previous = default(Rect);
                for (var i = 0; i < 3; i++)
                {
                    var what = label + " step " + i;
                    Assert.AreEqual((i + 1).ToString(culture), card.StepNumberText(i), what + " its number");
                    var hit = MapManagementLayout.HitRect(card.StepHitRect(i), scale);
                    Assert.GreaterOrEqual(hit.height, MapCommandLayout.MinTouchPixels - 0.5f, what + " touch height");
                    Assert.GreaterOrEqual(hit.width, MapCommandLayout.MinTouchPixels - 0.5f, what + " touch width");
                    var text = card.StepLabel(i);
                    Assert.IsFalse(text.text.Contains("…"), what + " \"" + text.text + "\" is whole");
                    Assert.IsTrue(MapTextFit.WordsFit(text), what + " \"" + text.text + "\" fits");
                    var rect = World((RectTransform)card.StepButton(i).transform);
                    if (i > 0)
                        Assert.GreaterOrEqual(rect.xMin, previous.xMax - 0.5f, what + " left to right");
                    previous = rect;
                }

                // Accepted with the truck and driver found: route and truck & driver are passed, depart is current.
                Assert.IsTrue(jobs.TryAccept(), label + " accept");
                Canvas.ForceUpdateCanvases();
                AssertSteps(card, label + " accepted", MapStepMark.Done, MapStepMark.Done, MapStepMark.Current);

                // "Change" goes back to truck & driver: depart is ahead again.
                Assert.IsTrue(card.TapChangeCrew(), label + " change");
                Canvas.ForceUpdateCanvases();
                AssertSteps(card, label + " changing", MapStepMark.Done, MapStepMark.Current, MapStepMark.Next);

                // A tap is still navigation: the depart tab makes depart current again and sends nothing.
                var calls = MapDispatchDemo.Calls;
                card.StepButton(2).onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                AssertSteps(card, label + " depart tapped", MapStepMark.Done, MapStepMark.Done, MapStepMark.Current);
                Assert.AreEqual(calls, MapDispatchDemo.Calls, label + " a step tap sends nothing");
            });
        }

        static void AssertSteps(MapDispatchCard card, string label, params MapStepMark[] marks)
        {
            for (var i = 0; i < 3; i++)
            {
                var what = label + " step " + i;
                Assert.AreEqual(marks[i], card.StepMarkOf(i), what);
                Assert.AreEqual(marks[i] == MapStepMark.Current, card.StepCurrent(i), what + " current");
                Assert.AreEqual(marks[i] == MapStepMark.Done, card.StepTickVisible(i), what + " tick");
                Assert.AreEqual(marks[i] == MapStepMark.Done, card.StepNumberText(i).Length == 0, what + " a tick replaces the number");
                var ink = marks[i] == MapStepMark.Current
                    ? MapHudPalette.Cyan
                    : marks[i] == MapStepMark.Done ? MapHudPalette.InkSecondary : MapHudPalette.InkMuted;
                Assert.AreEqual(ink, card.StepLabel(i).color, what + " colour");
            }
        }

        [Test]
        [JobsListScreen]
        public void Actions_AcceptIsTheWideAmberPrimary_OriginAndDestinationAreGlassWithIcons_844x390_TrEnDe()
        {
            foreach (var locale in Locales)
            MapRouteColumnsTests.WithDemoJob(locale, MapDispatchDemo.JobYalova, (shell, jobs, label) =>
            {
                var scale = shell.GetComponentInParent<Canvas>().scaleFactor;
                var accept = jobs.AcceptButton.GetComponent<UiButtonDress>();
                var origin = jobs.OriginButton.GetComponent<UiButtonDress>();
                var destination = jobs.DestinationButton.GetComponent<UiButtonDress>();
                Assert.IsNotNull(accept, label + " accept is dressed");
                Assert.IsNotNull(origin, label);
                Assert.IsNotNull(destination, label);
                Assert.AreEqual(UiButtonKind.Primary, accept.Kind, label + " accept is the primary button");
                Assert.AreEqual(MapHudPalette.AmberTop, accept.Gradient.Top, label + " amber");
                Assert.AreEqual(MapHudPalette.AmberBottom, accept.Gradient.Bottom, label + " amber");
                Assert.AreEqual(MapHudPalette.AmberInk, jobs.AcceptLabel.color, label + " dark text on amber");
                Assert.AreSame(UiFonts.SemiBold, jobs.AcceptLabel.font, label);
                Assert.AreEqual(UiButtonKind.Secondary, origin.Kind, label + " show origin is a glass button");
                Assert.AreEqual(UiButtonKind.Secondary, destination.Kind, label + " show destination is a glass button");
                Assert.IsNull(origin.Gradient, label + " no amber on a secondary button");
                Assert.AreSame(UiIcons.Get(UiIcons.Origin), origin.Icon.sprite, label + " origin icon");
                Assert.AreSame(UiIcons.Get(UiIcons.Destination), destination.Icon.sprite, label + " destination icon");
                Assert.AreEqual(MapHudPalette.Ink, jobs.OriginLabel.color, label);
                AssertNoAmber((RectTransform)jobs.OriginButton.transform, label + " origin");
                AssertNoAmber((RectTransform)jobs.DestinationButton.transform, label + " destination");

                var originRect = World((RectTransform)jobs.OriginButton.transform);
                var destinationRect = World((RectTransform)jobs.DestinationButton.transform);
                var acceptRect = World((RectTransform)jobs.AcceptButton.transform);
                Assert.IsTrue(jobs.ActionsOneRow, label + " one row");
                Assert.Less(originRect.xMax, destinationRect.xMin + 0.5f, label + " origin, then destination");
                Assert.Less(destinationRect.xMax, acceptRect.xMin + 0.5f, label + " then accept");
                Assert.Greater(acceptRect.width, originRect.width + 1f, label + " accept is the wide one");
                Assert.Greater(acceptRect.width, destinationRect.width + 1f, label + " accept is the wide one");
                foreach (var button in new[] { jobs.OriginButton, jobs.DestinationButton, jobs.AcceptButton })
                {
                    var hit = MapManagementLayout.HitRect((RectTransform)button.transform, scale);
                    Assert.GreaterOrEqual(hit.height, MapCommandLayout.MinTouchPixels - 0.5f, label + " " + button.name + " touch height");
                    Assert.GreaterOrEqual(hit.width, MapCommandLayout.MinTouchPixels - 0.5f, label + " " + button.name + " touch width");
                }

                foreach (var text in new[] { jobs.OriginLabel, jobs.DestinationLabel, jobs.AcceptLabel })
                {
                    Assert.IsFalse(text.text.Contains("…"), label + " \"" + text.text + "\" is whole");
                    Assert.IsTrue(MapTextFit.WordsFit(text), label + " \"" + text.text + "\" fits its button");
                }

                // The icon stays clear of the label.
                Assert.LessOrEqual(World(origin.Icon.rectTransform).xMax, TextLeft(jobs.OriginLabel) + 0.5f, label + " origin icon is left of its label");
                Assert.LessOrEqual(World(destination.Icon.rectTransform).xMax, TextLeft(jobs.DestinationLabel) + 0.5f, label + " destination icon is left of its label");
            });
        }

        [Test]
        public void Reroute_OpensWithItsNoteWholeInView_844x390_TrEnDe()
        {
            foreach (var locale in Locales)
            {
                _now = Start;
                MapDispatchDemo.UseClockForTests(() => _now);
                ClientServerClock.DeviceUtc = () => _now;
                MapRouteColumnsTests.WithDemoJob(locale, MapDispatchDemo.JobYalova, (shell, jobs, label) =>
                {
                    var card = jobs.RouteCard;
                    Assert.IsTrue(jobs.TryAccept(), label + " accept");
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(card.TapDepart(), label + " depart");
                    _now = Start.AddSeconds(MapDispatchDemo.DelayAfterSeconds + 1d);
                    MapDispatchDemo.Advance();
                    jobs.Refresh();
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(card.ChangeRouteVisible, label + " the delivery offers a route change");
                    Assert.IsTrue(card.TapChangeRoute(), label + " change route");
                    Canvas.ForceUpdateCanvases();
                    Assert.Greater(card.RerouteOptionCount, 0, label);

                    var viewport = World(jobs.DetailViewport);
                    var note = card.RerouteNoteLabel;
                    Assert.IsTrue(note.gameObject.activeInHierarchy && note.text.Length > 0, label + " the note shows");
                    Assert.IsTrue(Contains(viewport, World(note.rectTransform)), label + " the note is whole in view: " + World(note.rectTransform) + " in " + viewport);
                    Assert.LessOrEqual(note.preferredHeight, note.rectTransform.rect.height + 1f, label + " every line of the note shows");
                    Assert.IsFalse(note.text.Contains("…"), label + " the note is not cut");
                    Assert.IsTrue(Contains(viewport, World(card.RerouteHeaderLabel.rectTransform)), label + " with its header");
                    for (var i = 0; i < card.RerouteOptionCount; i++)
                        Assert.IsTrue(Contains(viewport, World(card.RerouteRect(i))), label + " and option " + i);
                });
            }
        }

        /// <summary>
        /// The route change is open when the delivery's rows above it grow (a delay arrives): the options and the note
        /// stay in view; they do not slide under the viewport's bottom.
        /// </summary>
        [Test]
        public void Reroute_StaysInViewWhenTheRowsAboveItGrow_844x390_TrEnDe()
        {
            foreach (var locale in Locales)
            {
                _now = Start;
                MapDispatchDemo.UseClockForTests(() => _now);
                ClientServerClock.DeviceUtc = () => _now;
                MapRouteColumnsTests.WithDemoJob(locale, MapDispatchDemo.JobYalova, (shell, jobs, label) =>
                {
                    var card = jobs.RouteCard;
                    Assert.IsTrue(jobs.TryAccept(), label + " accept");
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(card.TapDepart(), label + " depart");
                    jobs.Refresh();
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(card.ChangeRouteVisible, label + " the delivery offers a route change");
                    Assert.IsTrue(card.TapChangeRoute(), label + " change route");
                    Canvas.ForceUpdateCanvases();
                    var before = card.RerouteSectionTop;
                    Assert.GreaterOrEqual(before, 0f, label);

                    _now = Start.AddSeconds(MapDispatchDemo.DelayAfterSeconds + 1d);
                    MapDispatchDemo.Advance();
                    jobs.Refresh();
                    Canvas.ForceUpdateCanvases();
                    Assert.IsTrue(card.RerouteOpen, label + " the route change is still open");
                    Assert.Greater(card.RerouteSectionTop, before + 1f, label + " the delay's rows pushed the section down");

                    var viewport = World(jobs.DetailViewport);
                    var note = card.RerouteNoteLabel;
                    Assert.IsTrue(Contains(viewport, World(note.rectTransform)), label + " the note is still whole in view: " + World(note.rectTransform) + " in " + viewport);
                    Assert.IsTrue(Contains(viewport, World(card.RerouteHeaderLabel.rectTransform)), label + " with its header");
                    for (var i = 0; i < card.RerouteOptionCount; i++)
                        Assert.IsTrue(Contains(viewport, World(card.RerouteRect(i))), label + " and option " + i);
                });
            }
        }

        [Test]
        public void NoTextIsCut_ListHeadStepsCardsAndActions_844x390_TrEnDe()
        {
            foreach (var locale in Locales)
            foreach (var contract in new[] { MapDispatchDemo.JobYalova, MapDispatchDemo.JobKayseri, MapDispatchDemo.JobCankiri })
            MapRouteColumnsTests.WithDemoJob(locale, contract, (shell, jobs, label) =>
            {
                // 844×390 is the design size: a point is a pixel, so a canvas unit is 1 / scale points.
                var scale = shell.GetComponentInParent<Canvas>().scaleFactor;
                var texts = jobs.GetComponentsInChildren<Text>(false);
                var seen = 0;
                for (var i = 0; i < texts.Length; i++)
                {
                    var text = texts[i];
                    if (string.IsNullOrEmpty(text.text))
                        continue;
                    seen++;
                    var what = label + " " + text.name + " \"" + text.text + "\"";
                    Assert.IsFalse(text.text.Contains("…"), what + " is not cut");
                    Assert.IsTrue(MapTextFit.WordsFit(text), what + " fits its width (" + text.rectTransform.rect.width + ")");
                    Assert.GreaterOrEqual(text.fontSize, Mathf.FloorToInt(MapJobsLayout.MinReadablePoints / scale) - 1, what + " is at least 12 pt");
                    if (text.horizontalOverflow == HorizontalWrapMode.Wrap)
                        Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1f, what + " shows every line");
                }

                Assert.Greater(seen, 10, label);
            });
        }

        static readonly Rect[] Safes = { MapRouteColumnsTests.NoNotch, MapRouteColumnsTests.Notch };

        /// <summary>
        /// Owner, 21 Dec (before Görev 9): after the accept "Depart" is where "Accept" was, the wide amber primary button
        /// of the action row right of the two glass "show" buttons; whole on the screen with and without a notch, at the
        /// truck &amp; driver step (②) and at the depart step (③). Its tap still starts the delivery.
        /// </summary>
        [Test]
        [JobsListScreen]
        public void CrewAndDepartSteps_DepartIsTheWideAmberPrimaryOfTheActionRow_WholeOnScreen_844x390AndNotch_TrEnDe()
        {
            foreach (var safe in Safes)
            foreach (var locale in Locales)
            MapRouteColumnsTests.WithDemoJob(locale, MapDispatchDemo.JobYalova, safe, (shell, jobs, label) =>
            {
                var card = jobs.RouteCard;
                Assert.IsTrue(jobs.TryAccept(), label + " accept");
                jobs.Refresh();
                Canvas.ForceUpdateCanvases();
                Assert.IsFalse(jobs.AcceptButton.gameObject.activeInHierarchy, label + " accept is done");
                AssertDepartInTheActionRow(shell, jobs, label + " step 3");
                Assert.AreEqual(MapStepMark.Current, card.StepMarkOf(2), label + " the depart step");

                Assert.IsTrue(card.TapChangeCrew(), label + " back to truck & driver");
                jobs.Refresh();
                Canvas.ForceUpdateCanvases();
                Assert.AreEqual(MapStepMark.Current, card.StepMarkOf(1), label + " the truck & driver step");
                AssertDepartInTheActionRow(shell, jobs, label + " step 2");

                // The same tap as before: it starts the delivery.
                Assert.IsTrue(card.StepButton(2).interactable, label);
                card.StepButton(2).onClick.Invoke();
                jobs.Refresh();
                Canvas.ForceUpdateCanvases();
                Assert.IsTrue(card.DepartInteractable, label + " depart takes taps");
                var calls = MapDispatchDemo.Calls;
                card.DepartButton.onClick.Invoke();
                Assert.Greater(MapDispatchDemo.Calls, calls, label + " the tap sends the depart intent");
            });
        }

        static void AssertDepartInTheActionRow(MapCommandShell shell, MapJobsView jobs, string label)
        {
            var card = jobs.RouteCard;
            var depart = card.DepartButton;
            Assert.IsTrue(card.DepartVisible && depart.gameObject.activeInHierarchy, label + " depart shows");
            Assert.IsFalse(depart.transform.IsChildOf(card.transform), label + " depart left the card");
            Assert.IsFalse(depart.transform.IsChildOf(jobs.DetailViewport), label + " depart does not scroll");
            var dress = depart.GetComponent<UiButtonDress>();
            Assert.IsNotNull(dress, label + " depart is dressed");
            Assert.AreEqual(UiButtonKind.Primary, dress.Kind, label + " depart is the primary button");
            Assert.IsNotNull(dress.Gradient, label);
            Assert.AreEqual(MapHudPalette.AmberTop, dress.Gradient.Top, label + " amber");
            Assert.AreEqual(MapHudPalette.AmberInk, card.DepartLabel.color, label);
            Assert.AreSame(UiFonts.SemiBold, card.DepartLabel.font, label);
            Assert.AreEqual(Copy(OpsContent.RouteDepart), card.DepartLabel.text, label + " the whole label");
            Assert.IsTrue(MapTextFit.WordsFit(card.DepartLabel), label + " the label fits its button");

            var scale = shell.GetComponentInParent<Canvas>().scaleFactor;
            var rect = World((RectTransform)depart.transform);
            var origin = World((RectTransform)jobs.OriginButton.transform);
            var destination = World((RectTransform)jobs.DestinationButton.transform);
            Assert.IsTrue(jobs.ActionsOneRow, label + " one row");
            Assert.AreEqual(origin.yMin, rect.yMin, 0.5f, label + " on the show buttons' row");
            Assert.Less(origin.xMax, destination.xMin + 0.5f, label + " origin, then destination");
            Assert.Less(destination.xMax, rect.xMin + 0.5f, label + " then depart");
            Assert.Greater(rect.width, origin.width + 1f, label + " depart is the wide one");
            Assert.Greater(rect.width, destination.width + 1f, label + " depart is the wide one");
            var hit = MapManagementLayout.HitRect((RectTransform)depart.transform, scale);
            Assert.GreaterOrEqual(hit.height, MapCommandLayout.MinTouchPixels - 0.5f, label + " touch height");

            // Whole: inside the detail and the panel, its face inside its touch area, and clear of the tab bar.
            var detail = World((RectTransform)jobs.DetailViewport.parent.parent);
            Assert.IsTrue(Contains(detail, rect), label + " depart is whole in the detail: " + rect + " in " + detail);
            Assert.IsTrue(Contains(World(shell.Management.PanelRect), rect), label + " and in the panel");
            Assert.IsTrue(Contains(rect, World(dress.Face)), label + " its face is whole");
            Assert.IsFalse(Overlaps(rect, World(jobs.DetailViewport)), label + " the scrolled detail ends above it");
            // Clear of the tab bar. The shell lays the panel out on the safe rect above the bar; in the Editor a notched
            // safe rect moves the shell's root but not the bar's (both hang off the test canvas), so the bar is compared
            // in one frame only on the screen without a notch.
            var tabBar = shell.TabBar;
            Assert.IsNotNull(tabBar, label + " the tab bar is placed");
            if (!label.Contains(" notch ") || label.Contains(" no notch "))
                Assert.IsFalse(Overlaps(rect, World((RectTransform)tabBar.transform)), label + " " + rect + " is clear of the tab bar");
        }

        /// <summary>
        /// Owner, 21 Dec: the truck and driver rows are glass cards: the kind's icon (a person, a truck), the name heavy
        /// and its state muted; the chosen one has the picked route card's look, a cyan edge and a tick on its
        /// "Selected" button. Nothing amber; the button keeps its tap and its touch size.
        /// </summary>
        [Test]
        [JobsListScreen]
        public void CrewStep_TruckAndDriverRowsAreGlassCardsWithIcons_TheChosenOneHasACyanEdgeAndATick_844x390AndNotch_TrEnDe()
        {
            foreach (var safe in Safes)
            foreach (var locale in Locales)
            MapRouteColumnsTests.WithDemoJob(locale, MapDispatchDemo.JobYalova, safe, (shell, jobs, label) =>
            {
                var card = jobs.RouteCard;
                Assert.IsTrue(jobs.TryAccept(), label + " accept");
                Assert.IsTrue(card.TapChangeCrew(), label + " the truck & driver step");
                jobs.Refresh();
                Canvas.ForceUpdateCanvases();
                Assert.GreaterOrEqual(jobs.EquipmentRowCount, 2, label);
                // Owner, 23 Dec: the list reaches down to the action buttons; no row is cut over an empty strip.
                var list = World(jobs.DetailViewport);
                for (var i = 0; i < jobs.EquipmentRowCount; i++)
                    Assert.IsTrue(Contains(list, World(jobs.EquipmentMetaLabel(i).rectTransform)), label + " row " + i + " is whole in view");
                var scale = shell.GetComponentInParent<Canvas>().scaleFactor;
                var chosen = 0;
                var previous = default(Rect);
                for (var i = 0; i < jobs.EquipmentRowCount; i++)
                {
                    var what = label + " row " + i + " (" + jobs.EquipmentNameLine(i) + ")";
                    var name = jobs.EquipmentNameLine(i);
                    // Every free truck and driver of the company is a row (owner, 23 Dec), not only the suggested pair.
                    var icon = name == MapDispatchDemo.DriverNameA || name == MapDispatchDemo.DriverNameB ? UiIcons.Driver
                        : name == MapDispatchDemo.PlateA || name == MapDispatchDemo.PlateB ? UiIcons.Truck : "";
                    Assert.IsNotEmpty(icon, what + " is the demo's driver or truck");
                    Assert.IsTrue(jobs.EquipmentIcon(i).gameObject.activeInHierarchy, what + " shows its icon");
                    Assert.AreSame(UiIcons.Get(icon), jobs.EquipmentIcon(i).sprite, what + " icon");

                    var nameLabel = jobs.EquipmentNameLabel(i);
                    var meta = jobs.EquipmentMetaLabel(i);
                    Assert.AreSame(UiFonts.SemiBold, nameLabel.font, what + " the name is heavy");
                    Assert.AreEqual(MapHudPalette.Ink, nameLabel.color, what);
                    Assert.AreSame(UiFonts.Regular, meta.font, what + " the state is light");
                    Assert.AreEqual(MapHudPalette.InkMuted, meta.color, what + " and muted");
                    Assert.IsNotEmpty(meta.text, what + " its state shows");
                    Assert.Greater(nameLabel.fontSize, meta.fontSize, what);

                    var row = World(jobs.EquipmentRowRect(i));
                    var glass = jobs.EquipmentGlass(i);
                    Assert.IsTrue(glass.gameObject.activeInHierarchy, what + " is a glass card");
                    Assert.Less(glass.color.a, 0.95f, what + " see-through glass");
                    Assert.AreEqual(row.width, World(glass.rectTransform).width, 0.5f, what + " the glass is the row");
                    Assert.IsTrue(Contains(row, World(jobs.EquipmentIcon(i).rectTransform)), what + " icon in the card");
                    Assert.IsTrue(Contains(row, World(nameLabel.rectTransform)), what + " name in the card");
                    Assert.IsTrue(Contains(row, World(meta.rectTransform)), what + " state in the card");
                    Assert.GreaterOrEqual(World(nameLabel.rectTransform).xMin, World(jobs.EquipmentIcon(i).rectTransform).xMax, what + " the icon leads");
                    // Owner, 23 Dec: trucks on the left, drivers on the right; in its column a row is under the one before it.
                    if (i > 0 && jobs.EquipmentIcon(i).sprite == jobs.EquipmentIcon(i - 1).sprite)
                        Assert.LessOrEqual(row.yMax, previous.yMin + 0.5f, what + " under the row before it");
                    else if (i > 0)
                        Assert.GreaterOrEqual(row.xMin, previous.xMax, what + " the drivers are right of the trucks");
                    previous = row;

                    var button = jobs.EquipmentSelectButton(i);
                    var select = World((RectTransform)button.transform);
                    Assert.IsTrue(Contains(row, select), what + " its button is in the card");
                    Assert.IsFalse(Overlaps(select, World(nameLabel.rectTransform)), what + " the button leaves the name alone");
                    var hit = MapManagementLayout.HitRect((RectTransform)button.transform, scale);
                    Assert.GreaterOrEqual(hit.height, MapCommandLayout.MinTouchPixels - 0.5f, what + " touch height");
                    Assert.GreaterOrEqual(hit.width, MapCommandLayout.MinTouchPixels - 0.5f, what + " touch width");
                    var dress = jobs.EquipmentSelectDress(i);
                    Assert.AreEqual(UiButtonKind.Secondary, dress.Kind, what + " a glass button");
                    Assert.IsTrue(MapTextFit.WordsFit(dress.Label), what + " its label fits");
                    Assert.IsFalse(dress.Label.text.Contains("…"), what + " its label is whole");
                    if (jobs.EquipmentChosen(i))
                    {
                        chosen++;
                        Assert.AreEqual(Copy(OpsContent.JobsEquipmentSelected), dress.Label.text, what);
                        Assert.AreEqual(MapDispatchCopy.SelectedOptionColor, jobs.EquipmentEdgeColor(i), what + " the chosen card's edge is cyan");
                        Assert.IsNotNull(dress.Icon, what + " the chosen card's button has the tick");
                        Assert.IsTrue(dress.Icon.gameObject.activeInHierarchy, what);
                        Assert.AreSame(UiIcons.Get(UiIcons.Picked), dress.Icon.sprite, what + " the route card's tick");
                        Assert.AreEqual(MapDispatchCopy.SelectedOptionColor, dress.Icon.color, what + " in cyan");
                        Assert.AreEqual(MapDispatchCopy.SelectedOptionColor, dress.Label.color, what);
                        Assert.LessOrEqual(World(dress.Icon.rectTransform).xMax, TextLeft(dress.Label) + 0.5f, what + " the tick is left of its label");
                    }
                    else
                    {
                        Assert.AreEqual(MapHudPalette.LineQuiet, jobs.EquipmentEdgeColor(i), what + " a quiet edge");
                        Assert.IsTrue(dress.Icon == null || !dress.Icon.gameObject.activeInHierarchy, what + " no tick");
                    }

                    AssertNoAmber(jobs.EquipmentRowRect(i), what);
                }

                Assert.Greater(chosen, 0, label + " the picker's choice shows");
            });
        }

        /// <summary>
        /// Owner, 21 Dec: a step's 44 pt touch area reaches past its 24 pt pill, but never onto a button of the head
        /// (the panel's ×, collapse and Jobs title, the detail's own ×) nor onto a route card, nor onto another step;
        /// at the route step and the truck &amp; driver step, with and without a notch.
        /// </summary>
        [Test]
        [JobsListScreen]
        public void StepStrip_TouchAreas_StayClearOfTheHeadButtonsTheRouteCardsAndEachOther_844x390AndNotch_TrEnDe()
        {
            foreach (var safe in Safes)
            foreach (var locale in Locales)
            MapRouteColumnsTests.WithDemoJob(locale, MapDispatchDemo.JobYalova, safe, (shell, jobs, label) =>
            {
                AssertStepHitsClear(shell, jobs, label + " route step");
                var card = jobs.RouteCard;
                Assert.IsTrue(jobs.TryAccept(), label + " accept");
                Assert.IsTrue(card.TapChangeCrew(), label);
                jobs.Refresh();
                Canvas.ForceUpdateCanvases();
                AssertStepHitsClear(shell, jobs, label + " truck & driver step");
            });
        }

        static void AssertStepHitsClear(MapCommandShell shell, MapJobsView jobs, string label)
        {
            var card = jobs.RouteCard;
            var management = shell.Management;
            var scale = shell.GetComponentInParent<Canvas>().scaleFactor;
            var others = new System.Collections.Generic.List<RectTransform>
            {
                (RectTransform)management.CloseButton.transform,
                (RectTransform)management.ExpandButton.transform,
                (RectTransform)management.SwitchButton.transform
            };
            if (jobs.DetailCloseRect != null && jobs.DetailCloseRect.gameObject.activeInHierarchy)
                others.Add(jobs.DetailCloseRect);
            // The route cards as far as they show: inside the detail's viewport and under the step strip (the strip
            // is drawn over what scrolls under it, and takes those touches itself).
            var viewport = World(jobs.DetailViewport);
            var strip = World(card.StepsRow);
            var cards = new System.Collections.Generic.List<Rect>();
            for (var k = 0; k < card.OptionCount; k++)
            {
                var option = World(card.OptionRect(k));
                var top = Mathf.Min(option.yMax, viewport.yMax, strip.yMin);
                var bottom = Mathf.Max(option.yMin, viewport.yMin);
                if (top - bottom > 0.5f)
                    cards.Add(Rect.MinMaxRect(option.xMin, bottom, option.xMax, top));
            }

            Assert.IsTrue(cards.Count > 0 || card.StepMarkOf(0) != MapStepMark.Current, label + " at the route step the cards show");
            for (var i = 0; i < 3; i++)
            {
                var hitRect = card.StepHitRect(i);
                Assert.IsTrue(hitRect.gameObject.activeInHierarchy, label + " step " + i);
                var size = MapManagementLayout.HitRect(hitRect, scale);
                Assert.GreaterOrEqual(size.height, MapCommandLayout.MinTouchPixels - 0.5f, label + " step " + i + " touch height");
                Assert.GreaterOrEqual(size.width, MapCommandLayout.MinTouchPixels - 0.5f, label + " step " + i + " touch width");
                var hit = World(hitRect);
                foreach (var other in others)
                {
                    if (other == null || !other.gameObject.activeInHierarchy)
                        continue;
                    Assert.IsFalse(Overlaps(hit, World(other)), label + " step " + i + " " + hit + " is clear of " + other.name + " " + World(other));
                }

                foreach (var shown in cards)
                    Assert.IsFalse(Overlaps(hit, shown), label + " step " + i + " " + hit + " is clear of a route card " + shown);
                for (var j = i + 1; j < 3; j++)
                    Assert.IsFalse(Overlaps(hit, World(card.StepHitRect(j))), label + " step " + i + " is clear of step " + j);
            }
        }

        /// <summary>
        /// Owner, 21 Dec: "Jobs" is the header row's title: on the job name's line, in its size and weight, with no box
        /// of its own; it still opens the module menu with a full touch area.
        /// </summary>
        [Test]
        [JobsListScreen]
        public void JobsTitle_SitsOnTheJobNamesLine_InItsSizeAndWeight_WithoutABox_844x390AndNotch_TrEnDe()
        {
            foreach (var safe in Safes)
            foreach (var locale in Locales)
            MapRouteColumnsTests.WithDemoJob(locale, MapDispatchDemo.JobYalova, safe, (shell, jobs, label) =>
            {
                var management = shell.Management;
                // In the Editor tests the panel's OnEnable does not run, so its titles are bound here, as in the game.
                var subscribe = typeof(MapManagementPanel).GetMethod("Subscribe", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var unsubscribe = typeof(MapManagementPanel).GetMethod("Unsubscribe", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(subscribe, label);
                subscribe.Invoke(management, null);
                try
                {
                shell.Apply(844f, 390f, safe);
                Canvas.ForceUpdateCanvases();
                var title = management.SwitchLabel;
                var name = jobs.DetailNameLabel;
                Assert.IsTrue(title.gameObject.activeInHierarchy && name.gameObject.activeInHierarchy, label);
                Assert.AreEqual(Copy(OpsContent.TitleJobs), title.text, label + " the module's title");
                Assert.AreSame(UiFonts.SemiBold, title.font, label + " heavy, as the job's name");
                Assert.AreSame(name.font, title.font, label);
                Assert.AreEqual(name.fontSize, title.fontSize, label + " the job name's size");
                Assert.AreEqual(MapHudPalette.Ink, title.color, label);
                Assert.IsTrue(MapTextFit.WordsFit(title), label + " the title fits");

                // On the same line: the two texts' middles level.
                var titleMiddle = TextMiddle(title);
                var nameMiddle = TextMiddle(name);
                Assert.AreEqual(nameMiddle, titleMiddle, 1.5f, label + " on the job name's line");

                // No box: the button's own image is clear and nothing else is drawn behind the title.
                var chip = management.SwitchButton;
                foreach (var graphic in chip.GetComponentsInChildren<Graphic>(false))
                {
                    if (graphic == title)
                        continue;
                    Assert.Less(graphic.color.a, 0.01f, label + " " + graphic.name + " draws no box");
                }

                var scale = shell.GetComponentInParent<Canvas>().scaleFactor;
                var hit = MapManagementLayout.HitRect((RectTransform)chip.transform, scale);
                Assert.GreaterOrEqual(hit.height, MapCommandLayout.MinTouchPixels - 0.5f, label + " touch height");
                Assert.GreaterOrEqual(hit.width, MapCommandLayout.MinTouchPixels - 0.5f, label + " touch width");
                Assert.IsTrue(chip.interactable, label + " it still opens the menu");
                }
                finally
                {
                    unsubscribe.Invoke(management, null);
                }
            });
        }

        /// <summary>World y of the middle of a one-line label's drawn text (its first line's box).</summary>
        static float TextMiddle(Text text)
        {
            Canvas.ForceUpdateCanvases();
            var generator = text.cachedTextGenerator;
            var lines = new System.Collections.Generic.List<UILineInfo>();
            generator.GetLines(lines);
            Assert.Greater(lines.Count, 0, text.name + " has a line");
            var perUnit = Mathf.Max(0.0001f, text.pixelsPerUnit);
            var top = lines[0].topY / perUnit;
            var middle = top - lines[0].height / perUnit * 0.5f;
            return text.rectTransform.TransformPoint(new Vector3(0f, middle, 0f)).y;
        }

        /// <summary>The amber of rewards and the primary button is on nothing under <paramref name="root"/>.</summary>
        static void AssertNoAmber(RectTransform root, string label)
        {
            var graphics = root.GetComponentsInChildren<Graphic>(false);
            for (var i = 0; i < graphics.Length; i++)
            {
                var color = graphics[i].color;
                var amber = color.a > 0.05f && color.r > 0.85f && color.g > 0.45f && color.g < 0.85f && color.b < 0.5f;
                Assert.IsFalse(amber, label + " " + graphics[i].name + " is amber " + color);
                Assert.IsNull(graphics[i].GetComponent<UiVerticalGradient>(), label + " " + graphics[i].name + " has the primary button's face");
            }
        }

        /// <summary>World x where a centred or left-aligned label's text starts.</summary>
        static float TextLeft(Text text)
        {
            var rect = World(text.rectTransform);
            var width = MapTextFit.Width(text, text.text) * text.rectTransform.lossyScale.x;
            switch (text.alignment)
            {
                case TextAnchor.UpperLeft:
                case TextAnchor.MiddleLeft:
                case TextAnchor.LowerLeft:
                    return rect.xMin;
                default:
                    return rect.center.x - width * 0.5f;
            }
        }
    }
}
