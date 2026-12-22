using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using static LogistiCore.Tests.Fb12JobScreenChecks;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner test fb12 (integration 5e48160, emulator, 1920×1080, tr): the big job screen opened by one tap on
    /// Ankara → Manisa (a single-route offer) showed "…" on its three step tabs, no route row under "Rota seç" and a big
    /// gap under the title; a little scroll fixed it all. The views measured text before the rows had their real
    /// width. These tests open the screen exactly as the player does (one tap in the city panel of the real
    /// WorldMapVerticalSlice scene, freshly loaded, with the emulator's offer DTO parsed by the client) and check the
    /// state of that one call: no scroll, no second layout, no waiting.
    ///
    /// Item 2: every accept result (accepted, a backend error, the LIVE_HOLD refusal) is a notice right above the
    /// accept button, not a small line under the Contracts header.
    /// </summary>
    public sealed class JobScreenFirstFrameTests
    {
        const string ScenePath = "Assets/Game/Scenes/WorldMapVerticalSlice.unity";
        const string Ankara = "tr-06-ankara";
        const string Uid = "uid-fb12";

        // fb13: 932×430 joins the phones (the owner's second short viewport).
        static readonly Vector2[] Screens =
        {
            new Vector2(844f, 390f),
            new Vector2(1920f, 1080f),
            new Vector2(932f, 430f)
        };

        static readonly Rect[] Safes =
        {
            new Rect(47f, 21f, 750f, 369f),
            new Rect(0f, 0f, 1920f, 1080f),
            new Rect(59f, 21f, 814f, 409f)
        };

        static readonly string[] Locales = { LocaleCodes.Turkish, LocaleCodes.English, LocaleCodes.German };

        ClientEnvironmentSettings _settings;

        [SetUp]
        public void SetUp()
        {
            Reset();
        }

        [TearDown]
        public void TearDown()
        {
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            _settings = null;
            Reset();
            ClientJobsRuntime.ReleaseNoSessionForTests();
            AppNavigation.BlockSceneLoad = false;
            AppNavigation.SceneAvailableOverride = null;
            AppNavigation.ClearMapRequest();
            LocaleService.TrySelect(LocaleCodes.English);
        }

        static void Reset()
        {
            FirebaseClient.ResetForTests();
            ClientConnectionAuthorization.ResetForTests();
            ClientEmulatorLiveAuthorization.ResetForTests();
            ClientJobsRuntime.ResetForTests();
            MapJobsStore.ClearOverride();
            MapJobsStore.ClearTrusted();
            MapJobsContractsRead.ResetForTests();
            MapJobsAccept.ResetForTests();
            MapDispatchDemo.End();
            MapDispatch.ResetForTests();
            MapJobsEquipmentSelection.Clear();
            MapRoutePreview.Clear();
        }

        // --- 1: the first frame of the big job screen ----------------------------------------------------------------

        [Test]
        public void OneTapOnARealOffer_FirstFrameHasWholeTabsTheRouteRowAndNoGap_TrEnDe_844And1920()
        {
            foreach (var locale in Locales)
            {
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = locale + " " + Screens[s].x + "x" + Screens[s].y;
                    // A fresh scene each time: the views are built anew, as at the player's first open.
                    WithFreshMapScene(locale, s, false, (shell, jobs) =>
                    {
                        OpenManisaWithOneTap(shell, label);
                        Canvas.ForceUpdateCanvases();
                        AssertFirstFrame(jobs, label, Screens[s].x >= 1900f);
                    });
                }
            }
        }

        /// <summary>
        /// fb12 follow-up (owner rule fb8-4): every cargo the backend sends (lc_dev_contract_v8 ids, 14.5 t), in the
        /// frame the screen opens: every detail row as tall as its text and none ends in "…" (de "Frisches Obst und
        /// Gemüse · 14,5 t" wraps on 844×390), plus all the first-frame checks above.
        /// </summary>
        [Test]
        public void OneTapOnARealOffer_EveryCargoRowIsWhole_TrEnDe_844And1920()
        {
            foreach (var cargo in Fb12EmulatorOffers.CargoIds)
            {
                foreach (var locale in Locales)
                {
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        var label = locale + " " + Screens[s].x + "x" + Screens[s].y + " " + cargo;
                        WithFreshMapScene(locale, s, false, Fb12EmulatorOffers.Page(cargo, "14500"), (shell, jobs) =>
                        {
                            OpenManisaWithOneTap(shell, label);
                            Canvas.ForceUpdateCanvases();
                            var value = jobs.DetailCargoValueLabel;
                            Assert.IsTrue(value.gameObject.activeInHierarchy, label + " the cargo line shows");
                            Assert.AreEqual(Copy("ops.jobs.cargo." + cargo), value.text.Split(new[] { " · " }, System.StringSplitOptions.None)[0],
                                label + " the cargo reads by its name");
                            StringAssert.Contains("14", value.text, label + " with its weight");
                            AssertFirstFrame(jobs, label, Screens[s].x >= 1900f);
                        });
                    }
                }
            }
        }

        // --- fb13: the phone's compact, pinned head -------------------------------------------------------------------

        /// <summary>
        /// Owner decision on fb12 open point 1: on a short viewport (844×390, 932×430) the big job screen opens
        /// unscrolled with the job's name, reward and offer countdown on one line ("Ankara → Manisa · 602 km · 5.196 LGC ·
        /// 14 dk"), pinned at the top with the step tabs (whole labels), and the first route row in view under them;
        /// a scroll moves only the rows under the head. 1920×1080 keeps the full detail.
        /// </summary>
        /// <summary>
        /// Owner, 21 Dec (Görev 8, A.4): the offer countdown on its own line, the right end of the step row: whole, in
        /// the pinned head, right of the step tabs.
        /// </summary>
        static void AssertOfferOnItsOwnLine(MapJobsView jobs, string offer, string label)
        {
            var text = jobs.OfferCountdownLabel;
            Assert.IsTrue(jobs.OfferOnStepsRow && text != null && text.gameObject.activeInHierarchy, label + " the offer countdown has its own line");
            Assert.AreEqual(offer, text.text, label + " the countdown is whole");
            Assert.LessOrEqual(MapTextFit.Width(text, text.text), text.rectTransform.rect.width + 0.5f, label + " the countdown fits its line");
            var rect = World(text.rectTransform);
            Assert.IsTrue(Contains(World(jobs.DetailHeadRect), rect), label + " the countdown is in the pinned head");
            Assert.GreaterOrEqual(rect.xMin, World((RectTransform)jobs.RouteCard.StepButton(2).transform).xMax - 0.5f, label + " right of the step tabs");
        }

        /// <summary>
        /// fb14 in the layout of 21 Dec (Görev 8, layout a): the job's name is on the panel's title row, so the one
        /// close control of the detail's top right, the panel's own ×, stands at the end of that row: the name and its
        /// tail end left of it and the step tabs run under it. It is at least 44 × 44 pt and takes taps; the detail's
        /// second × is gone.
        /// </summary>
        static void AssertOneCloseOnTheJobsRow(MapJobsView jobs, float screenWidth, float screenHeight, string label)
        {
            Assert.IsTrue(jobs.DetailCompact, label + " the compact head");
            var management = jobs.GetComponentInParent<MapManagementPanel>();
            Assert.IsNotNull(management, label + " the jobs view sits in the management panel");
            var detail = World((RectTransform)jobs.DetailViewport.parent.parent);
            var head = World(jobs.DetailHeadRect);
            var closeSprite = MapPanelIcons.Get(MapPanelIcons.Close);
            Assert.IsNotNull(closeSprite, label + " the close icon loads");
            var count = 0;
            Button corner = null;
            foreach (var image in management.GetComponentsInChildren<Image>(false))
            {
                if (!image.gameObject.activeInHierarchy || image.sprite == null || image.sprite.name != closeSprite.name)
                    continue;
                var button = image.GetComponentInParent<Button>();
                var rect = World(button != null ? (RectTransform)button.transform : image.rectTransform);
                if (rect.center.x < detail.center.x || rect.center.y < head.yMin)
                    continue;
                count++;
                corner = button;
            }

            Assert.AreEqual(1, count, label + " one close control in the detail's top right");
            Assert.IsFalse(jobs.DetailCloseVisible, label + " the detail's own × gives way to the panel's");
            Assert.AreSame(management.CloseButton, corner, label + " the corner's × is the panel's");
            Assert.IsTrue(corner.interactable && corner.enabled, label + " the × takes taps");
            Assert.IsNotNull(corner.targetGraphic, label);
            Assert.IsTrue(corner.targetGraphic.raycastTarget, label + " the × is hit-tested");
            var need = MapCommandLayout.TouchPixels(screenWidth, screenHeight) - 0.5f;
            var hit = management.CloseHitPixels();
            Assert.GreaterOrEqual(hit.width, need, label + " the × is at least 44 pt wide " + hit);
            Assert.GreaterOrEqual(hit.height, need, label + " the × is at least 44 pt high " + hit);

            var close = World((RectTransform)corner.transform);
            Assert.LessOrEqual(Mathf.Abs(close.xMax - detail.xMax), close.width * 0.5f, label + " the × is at the detail's right edge");
            foreach (var text in new[] { jobs.DetailNameLabel, jobs.DetailHeadTailLabel })
            {
                if (!text.gameObject.activeInHierarchy || string.IsNullOrEmpty(text.text))
                    continue;
                var line = World(text.rectTransform);
                Assert.GreaterOrEqual(line.center.y, close.yMin - 0.5f, label + " \"" + text.text + "\" is on the ×'s row");
                Assert.LessOrEqual(line.center.y, close.yMax + 0.5f, label + " \"" + text.text + "\" is on the ×'s row");
                Assert.LessOrEqual(line.xMax, close.xMin + 0.5f, label + " \"" + text.text + "\" ends left of the ×");
            }

            Assert.LessOrEqual(World(jobs.RouteCard.StepsRow).yMax, close.yMin + 0.5f, label + " the step tabs run under the ×");
        }

        [Test]
        public void Fb13_OneTapOnAPhone_OpensThePinnedOneLineHeadTabsAndRouteRow_TrEnDe_844And932And1920()
        {
            foreach (var locale in Locales)
            {
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = locale + " " + Screens[s].x + "x" + Screens[s].y;
                    var large = Screens[s].x >= 1900f;
                    WithFreshMapScene(locale, s, false, (shell, jobs) =>
                    {
                        OpenManisaWithOneTap(shell, label);
                        Canvas.ForceUpdateCanvases();
                        AssertFirstFrame(jobs, label, large);
                        if (large)
                        {
                            Assert.IsFalse(jobs.DetailHeadRect.gameObject.activeInHierarchy, label + " no compact head on 1920×1080");
                            Assert.IsTrue(jobs.DetailNameLabel.transform.IsChildOf(jobs.DetailContent), label + " the name leads the scrolled detail");
                            Assert.IsTrue(jobs.DetailRewardLabel.gameObject.activeInHierarchy, label + " the reward keeps its row");
                            return;
                        }

                        // The owner's line, each part from the copy and formatters the rest of the detail uses.
                        Assert.IsTrue(MapJobsStore.Current.TryGet(Fb12EmulatorOffers.Manisa, out var item), label);
                        Assert.IsTrue(MapJobsMoney.TryFormatWhole(item.Reward, item.Currency, item.Scale, LocaleService.CurrentCulture, out var reward), label);
                        Assert.IsTrue(MapCountdownCopy.TryUtc(item.ExpiresAt, out var expires), label);
                        var countdown = LocalizedFormatting.Countdown(ClientServerClock.Until(expires), LocaleService.CurrentCulture);
                        var route = MapCommandShell.LoadedLine(MapContent.Table, MapContent.CityKey("tr-06-ankara")) + " → "
                            + MapCommandShell.LoadedLine(MapContent.Table, MapContent.CityKey("tr-45-manisa"));
                        var title = MapRouteDistance.WithDistance(route, Fb12EmulatorOffers.ManisaKm, LocaleService.CurrentCulture);
                        Assert.IsTrue(jobs.HeadShowsReward, label + " Manisa's line carries the reward");
                        // fb14 (owner test): the countdown is named as the offer's ("Teklif 14 dk").
                        var offer = string.Format(LocaleService.CurrentCulture, Copy(OpsContent.CountdownOfferShort), countdown);
                        StringAssert.StartsWith(OfferLabel(), offer, label);
                        if (jobs.HeadShowsCountdown)
                        {
                            Assert.AreEqual(
                                title + MapJobsView.HeadSeparator + reward + MapJobsView.HeadSeparator + offer,
                                jobs.DetailNameLabel.text + jobs.DetailHeadTailLabel.text,
                                label + " one line: name · km · reward · offer countdown");
                        }
                        else
                        {
                            // Owner, 21 Dec (Görev 8, A.4): a line too narrow for it hands the countdown to its own
                            // line, whole.
                            Assert.AreEqual(
                                title + MapJobsView.HeadSeparator + reward,
                                jobs.DetailNameLabel.text + jobs.DetailHeadTailLabel.text,
                                label + " one line: name · km · reward");
                            AssertOfferOnItsOwnLine(jobs, offer, label);
                        }

                        AssertHeadStaysPinned(jobs, label);
                    });
                }
            }
        }

        /// <summary>
        /// fb13: the longest names in reach (Ankara → Kahramanmaraş, Kahramanmaraş → Afyonkarahisar) on every screen and
        /// language: the name is whole and never ends in "…"; the reward and countdown take a compact form or go back to
        /// their own rows; the tabs and the first route row are still in view on the first frame.
        /// </summary>
        [Test]
        public void Fb13_LongCityNames_KeepTheWholeNameAndTheRouteRowInView_TrEnDe_844And932And1920()
        {
            var jobsToOpen = new[]
            {
                new[] { Ankara, Fb12EmulatorOffers.Kahramanmaras },
                new[] { "tr-46-kahramanmaras", Fb12EmulatorOffers.KahramanmarasAfyon }
            };
            foreach (var job in jobsToOpen)
            {
                foreach (var locale in Locales)
                {
                    for (var s = 0; s < Screens.Length; s++)
                    {
                        var label = locale + " " + Screens[s].x + "x" + Screens[s].y + " " + job[0] + "/" + job[1].Substring(0, 6);
                        var large = Screens[s].x >= 1900f;
                        WithFreshMapScene(locale, s, false, Fb12EmulatorOffers.LongNamesPage(), (shell, jobs) =>
                        {
                            OpenWithOneTap(shell, job[0], job[1], label);
                            Canvas.ForceUpdateCanvases();
                            AssertFirstFrame(jobs, label, large);
                            StringAssert.Contains("→", jobs.DetailNameLabel.text, label);
                            Assert.IsFalse(jobs.DetailNameLabel.text.Contains("…"), label + " the name is whole");
                            if (!large)
                                AssertHeadStaysPinned(jobs, label);
                        });
                    }
                }
            }
        }

        // --- fb14: the phone head's offer label and its one close button ----------------------------------------------

        /// <summary>
        /// Owner test fb14 (integration 89a0863, 844×390, tr): on a phone the head's "14 dk" read as the travel time, and
        /// two × stood stacked in the detail's top right (the panel's and the detail's). Now, on 844×390 and 932×430 in
        /// tr/en/de, on the first frame of the real scene: the head's countdown reads "Teklif 14 dk" / "Offer 14 min" /
        /// "Angebot 14 Min." (Manisa keeps it on its one line) and only the panel's × stays in that corner, at least
        /// 44 × 44 pt, and it still returns a one-tap job to the city panel. 1920×1080 is unchanged: no compact head,
        /// the facts line "Teklif bitişine 14 dk", the detail's own × at the detail's top right beside the panel's,
        /// and it too returns to the city panel.
        /// </summary>
        [Test]
        public void Fb14_OnAPhone_TheHeadNamesTheOfferCountdownAndOneCloseStays_TrEnDe_844And932_1920Unchanged()
        {
            foreach (var locale in Locales)
            {
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = locale + " " + Screens[s].x + "x" + Screens[s].y;
                    var large = Screens[s].x >= 1900f;
                    var w = Screens[s].x;
                    var h = Screens[s].y;
                    WithFreshMapScene(locale, s, false, (shell, jobs) =>
                    {
                        OpenManisaWithOneTap(shell, label);
                        Canvas.ForceUpdateCanvases();
                        AssertFirstFrame(jobs, label, large);
                        Assert.IsTrue(MapJobsStore.Current.TryGet(Fb12EmulatorOffers.Manisa, out var item), label);
                        Assert.IsTrue(MapCountdownCopy.TryUtc(item.ExpiresAt, out var expires), label);
                        var countdown = LocalizedFormatting.Countdown(ClientServerClock.Until(expires), LocaleService.CurrentCulture);
                        var management = shell.Management;
                        if (large)
                        {
                            // 1920×1080 as before: the facts line names the offer, nothing in a head, two × as before.
                            Assert.IsFalse(jobs.DetailCompact, label);
                            Assert.IsFalse(jobs.DetailHeadTailLabel.gameObject.activeInHierarchy, label + " no head line");
                            StringAssert.Contains(string.Format(LocaleService.CurrentCulture, Copy(OpsContent.CountdownOfferEnds), countdown), jobs.DetailBodyLabel.text, label + " the facts line keeps its offer countdown");
                            Assert.IsTrue(jobs.DetailCloseVisible, label + " the detail keeps its own ×");
                            Assert.IsTrue(management.CloseButton.gameObject.activeInHierarchy, label + " and the panel its ×");
                            var detail = World((RectTransform)jobs.DetailViewport.parent.parent);
                            var own = World(jobs.DetailCloseRect);
                            Assert.AreEqual(detail.xMax, own.xMax, 0.5f, label + " the detail's × at its right edge");
                            Assert.AreEqual(detail.yMax, own.yMax, 0.5f, label + " the detail's × at its top");
                            var need = MapCommandLayout.TouchPixels(w, h) - 0.5f;
                            Assert.GreaterOrEqual(jobs.DetailCloseHitPixels().width, need, label);
                            Assert.GreaterOrEqual(jobs.DetailCloseHitPixels().height, need, label);
                            jobs.DetailCloseButton.onClick.Invoke();
                            Assert.AreEqual(MapCommandShell.PanelState.City, shell.State, label + " the detail's × returns to the city panel");
                            return;
                        }

                        Assert.AreEqual(OfferLabel() + countdown, jobs.HeadCountdownText, label + " \"" + OfferLabel() + countdown + "\"");
                        // Owner, 21 Dec (Görev 8, A.4): on the name's line when it fits there, else on its own line.
                        if (jobs.HeadShowsCountdown)
                            StringAssert.EndsWith(MapJobsView.HeadSeparator + OfferLabel() + countdown, jobs.DetailHeadTailLabel.text, label);
                        else
                            AssertOfferOnItsOwnLine(jobs, OfferLabel() + countdown, label);
                        AssertOneCloseOnTheJobsRow(jobs, w, h, label);

                        // The one × keeps the corner's behaviour: a one-tap job goes back to the city panel it came from.
                        management.CloseButton.onClick.Invoke();
                        Assert.AreEqual(MapCommandShell.PanelState.City, shell.State, label + " the × returns to the city panel");
                        Assert.AreEqual(Ankara, shell.ShownCity, label);
                    });
                }
            }
        }

        // --- 2: the accept result next to the accept button ----------------------------------------------------------

        [Test]
        public void Accept_LiveHoldRefusal_IsANoticeAtTheButton_TrEnDe_844And1920()
        {
            foreach (var locale in Locales)
            {
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = locale + " " + Screens[s].x + "x" + Screens[s].y + " LIVE_HOLD";
                    WithFreshMapScene(locale, s, true, (shell, jobs) =>
                    {
                        // The emulator read, no command invoker: live commands are held (the owner's run).
                        BindRead(null);
                        OpenManisaWithOneTap(shell, label);
                        Assert.IsFalse(jobs.TryAccept(), label + " nothing is sent");
                        Assert.AreEqual(OpsContent.ErrorLiveHold, MapJobsAccept.MessageKey, label);
                        AssertNotice(jobs, MapJobsView.AcceptNotice.Error, OpsContent.ErrorLiveHold, true, label);
                        AssertGoesAway(jobs, label);
                    });
                }
            }
        }

        [Test]
        public void Accept_BackendError_IsANoticeAtTheButton_TrEnDe_844And1920()
        {
            foreach (var locale in Locales)
            {
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = locale + " " + Screens[s].x + "x" + Screens[s].y + " error";
                    WithFreshMapScene(locale, s, true, (shell, jobs) =>
                    {
                        ClientConnectionAuthorization.ApproveForTests();
                        BindRead((_, __) => throw new ClientCommandException("CONTRACT_QUOTA_REACHED"));
                        OpenManisaWithOneTap(shell, label);
                        Assert.IsTrue(jobs.TryAccept(), label + " the accept went out");
                        Assert.AreEqual(MapJobsAcceptPhase.Failed, MapJobsAccept.Phase, label);
                        AssertNotice(jobs, MapJobsView.AcceptNotice.Error, OpsContent.JobsAcceptQuota, true, label);
                        AssertGoesAway(jobs, label);
                    });
                }
            }
        }

        [Test]
        public void Accept_Success_IsANoticeAtTheButton_TrEnDe_844And1920()
        {
            foreach (var locale in Locales)
            {
                for (var s = 0; s < Screens.Length; s++)
                {
                    var label = locale + " " + Screens[s].x + "x" + Screens[s].y + " accepted";
                    WithFreshMapScene(locale, s, true, (shell, jobs) =>
                    {
                        ClientConnectionAuthorization.ApproveForTests();
                        BindRead((name, payload) =>
                        {
                            Assert.AreEqual(ClientCallableCatalog.AcceptContract, name, label);
                            return Envelope(Map(
                                "contractId", Fb12EmulatorOffers.Manisa,
                                "status", "accepted",
                                "acceptedAt", "2026-12-14T10:00:00.000Z",
                                "reward", "689000",
                                "currency", "LGC",
                                "scale", 2L,
                                "routeId", Fb12EmulatorOffers.ManisaRoute,
                                "equipmentReserved", false));
                        });
                        OpenManisaWithOneTap(shell, label);
                        Assert.IsTrue(jobs.TryAccept(), label + " the accept went out");
                        Assert.IsTrue(MapJobsStore.Current.TryGet(Fb12EmulatorOffers.Manisa, out var item), label);
                        Assert.AreEqual(MapJobContractStatus.Accepted, item.ContractStatus, label + " the trusted read says accepted");
                        // The accepted job may leave the Available tab; the notice then sits at the panel's bottom.
                        AssertNotice(jobs, MapJobsView.AcceptNotice.Success, OpsContent.JobsAcceptDone, jobs.AcceptButton.gameObject.activeInHierarchy, label);
                        AssertGoesAway(jobs, label);
                    });
                }
            }
        }

        [Test]
        public void Accept_InTheRouteDemo_IsANoticeAtTheButtonToo_Tr1920()
        {
            WithFreshMapScene(LocaleCodes.Turkish, 1, true, (shell, jobs) =>
            {
                ClientJobsRuntime.HoldNoSessionForTests();
                MapDispatchDemo.Begin();
                shell.ShowCity(Ankara);
                MapOneTapJobTests.SelectThenGo(shell, 0, "the demo's first job");
                Assert.IsTrue(jobs.TryAccept(), "the demo answers the accept");
                AssertNotice(jobs, MapJobsView.AcceptNotice.Success, OpsContent.JobsAcceptDone, false, "demo");
                AssertGoesAway(jobs, "demo");
                MapDispatchDemo.End();
            });
        }

        static void AssertNotice(MapJobsView jobs, MapJobsView.AcceptNotice kind, string key, bool atButton, string label)
        {
            Assert.AreEqual(kind, jobs.NoticeKind, label);
            Assert.IsTrue(jobs.NoticeVisible, label + " the notice shows");
            Assert.AreEqual(Copy(key), jobs.NoticeText, label + " the notice reads the localized copy");
            Assert.IsFalse(jobs.StatusText.Contains(Copy(key)), label + " not in the small line under the header any more");
            var notice = World(jobs.NoticeRect);
            var font = jobs.NoticeRect.GetComponentInChildren<Text>();
            Assert.GreaterOrEqual(font.fontSize, jobs.AcceptLabel.fontSize, label + " as large as the accept button's text");
            Assert.IsTrue(MapTextFit.WordsFit(font), label + " no word is cut");
            Assert.LessOrEqual(font.preferredHeight, font.rectTransform.rect.height + 0.5f, label + " every line of the notice shows");
            var panel = World((RectTransform)jobs.transform);
            Assert.IsTrue(Contains(panel, notice), label + " inside the panel");
            foreach (var button in new[] { jobs.AcceptButton, jobs.OriginButton, jobs.DestinationButton })
            {
                if (button == null || !button.gameObject.activeInHierarchy)
                    continue;
                Assert.IsFalse(Overlaps(notice, World((RectTransform)button.transform)), label + " the notice does not cover " + button.name);
            }

            if (atButton)
            {
                var accept = World((RectTransform)jobs.AcceptButton.transform);
                Assert.IsTrue(jobs.AcceptButton.gameObject.activeInHierarchy, label);
                var gap = notice.yMin - accept.yMax;
                Assert.GreaterOrEqual(gap, -0.5f, label + " above the accept button");
                Assert.LessOrEqual(gap, accept.height * 0.5f, label + " right above the accept button (gap " + gap + ")");
                Assert.IsTrue(notice.xMin <= accept.xMax && notice.xMax >= accept.xMin, label + " over the accept button's column");
            }
        }

        /// <summary>The notice goes after <see cref="MapJobsView.NoticeSeconds"/>, and at once at the next action.</summary>
        static void AssertGoesAway(MapJobsView jobs, string label)
        {
            var until = jobs.NoticeUntil;
            Assert.Greater(until, 0f, label + " the notice has an end");
            jobs.TickNotice(until - 0.1f);
            Assert.IsTrue(jobs.NoticeVisible, label + " still readable just before its time");
            jobs.TickNotice(until + 0.01f);
            Assert.IsFalse(jobs.NoticeVisible, label + " gone after " + MapJobsView.NoticeSeconds + " s");
            Assert.AreEqual(MapJobsView.AcceptNotice.None, jobs.NoticeKind, label);
            jobs.Refresh();
            Assert.IsFalse(jobs.NoticeVisible, label + " a refresh does not bring it back");
            Assert.IsFalse(jobs.StatusText.Contains(Copy(MapJobsAccept.MessageKey ?? "")) && !string.IsNullOrEmpty(MapJobsAccept.MessageKey),
                label + " nor moves it to the header line");

            // The next action ends a shown notice at once (here a step tab; a route pick, back or a row tap do the same).
            if (!jobs.DetailVisible || !jobs.RouteCard.StepsShown)
                return;
            if (jobs.AcceptButton.gameObject.activeInHierarchy && jobs.TryAccept() || jobs.NoticeVisible)
            {
                Assert.IsTrue(jobs.NoticeVisible, label + " again");
                jobs.RouteCard.StepButton(0).onClick.Invoke();
                Assert.IsFalse(jobs.NoticeVisible, label + " the next tap ends it");
            }
        }

        // --- scene, data and helpers ---------------------------------------------------------------------------------

        void WithFreshMapScene(string locale, int screen, bool bound, System.Action<MapCommandShell, MapJobsView> body)
        {
            WithFreshMapScene(locale, screen, bound, null, body);
        }

        void WithFreshMapScene(string locale, int screen, bool bound, Dictionary<string, object> page, System.Action<MapCommandShell, MapJobsView> body)
        {
            Reset();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            Assert.IsTrue(LocaleService.TrySelect(locale), locale);
            if (!bound)
            {
                ClientJobsRuntime.HoldNoSessionForTests();
                Assert.IsTrue(MapJobsStore.TryApplyTrusted(Fb12EmulatorOffers.Snapshot(page ?? Fb12EmulatorOffers.Page())), "the emulator offers apply");
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                EditorSceneManager.SetActiveScene(scene);
                var shell = MapCommandShell.Attach(scene);
                var canvas = shell.GetComponentInParent<Canvas>();
                var bar = shell.AttachTabBar(canvas.transform as RectTransform);
                AppNavigation.BlockSceneLoad = true;
                AppNavigation.SceneAvailableOverride = _ => false;
                canvas.scaleFactor = MapHudLayout.CanvasScale(Screens[screen].x, Screens[screen].y);
                shell.Apply(Screens[screen].x, Screens[screen].y, Safes[screen]);
                bar.Apply(Screens[screen].x, Screens[screen].y, Safes[screen]);
                body(shell, shell.Management != null ? shell.Management.Jobs : null);
            }
            finally
            {
                if (!bound)
                    ClientJobsRuntime.ReleaseNoSessionForTests();
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
                Reset();
            }
        }

        /// <summary>The emulator read session with the fb12 offers (then the accepted row) and an optional command invoker.</summary>
        void BindRead(ClientCommandInvoker commands)
        {
            if (_settings != null)
                Object.DestroyImmediate(_settings);
            _settings = ScriptableObject.CreateInstance<ClientEnvironmentSettings>();
            _settings.Configure(
                ClientBackendEnvironment.LocalEmulator,
                ClientProtocol.DemoProjectId,
                "local-app",
                "fake-api-key",
                "127.0.0.1",
                ClientLocalEmulatorSecurity.FirestorePort,
                ClientLocalEmulatorSecurity.AuthPort,
                ClientLocalEmulatorSecurity.FunctionsOrigin,
                ClientProtocol.FunctionsRegion);
            var accepted = false;
            var read = new ClientReadSession();
            read.SetInvoker((name, payload) =>
            {
                if (name != ClientCallableCatalog.GetMyContracts)
                    return Envelope(Map("items", new List<object>(), "nextCursor", null));
                return Envelope(accepted ? Fb12EmulatorOffers.AcceptedPage() : Fb12EmulatorOffers.Page());
            });
            ClientJobsRuntime.BindForTests(
                new ClientBackendStatus(ClientBackendEnvironment.LocalEmulator, ClientConnectionDecision.ConnectToEmulator, ClientBackendPhase.Ready, ""),
                read,
                _settings);
            if (commands != null)
            {
                ClientJobsRuntime.SetCommandInvokerForTests((name, payload) =>
                {
                    var result = commands(name, payload);
                    accepted = true;
                    return result;
                });
            }

            ClientJobsRuntime.NotifyAuth(Uid);
            Assert.IsTrue(MapJobsStore.Current.TryGet(Fb12EmulatorOffers.Manisa, out _), "the emulator read applied the offers");
        }

        /// <summary>The player's path: Ankara's city panel, a tap on the Manisa job, then "Go to job" (step 5).</summary>
        static void OpenManisaWithOneTap(MapCommandShell shell, string label)
        {
            OpenWithOneTap(shell, Ankara, Fb12EmulatorOffers.Manisa, label);
        }

        /// <summary>The player's path: the origin city's panel, a tap on the job (it is selected), then "Go to job".</summary>
        static void OpenWithOneTap(MapCommandShell shell, string cityId, string contractId, string label)
        {
            shell.ShowCity(cityId);
            var panel = shell.CityPanel;
            var index = -1;
            for (var i = 0; i < panel.OfferRowCount; i++)
            {
                if (panel.OfferId(i) == contractId)
                    index = i;
            }

            Assert.GreaterOrEqual(index, 0, label + " the city's panel lists the job");
            MapOneTapJobTests.SelectThenGo(shell, index, label);
            var jobs = shell.Management.Jobs;
            Assert.IsTrue(shell.Management.Expanded, label + " Go to job: the big screen");
            Assert.AreEqual(contractId, jobs.SelectedId, label);
        }

        static Dictionary<string, object> Envelope(Dictionary<string, object> result)
        {
            return Map("protocolVersion", 1L, "serverTime", System.DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"), "result", result);
        }

        static Dictionary<string, object> Map(params object[] pairs)
        {
            var map = new Dictionary<string, object>();
            for (var i = 0; i < pairs.Length; i += 2)
                map[(string)pairs[i]] = pairs[i + 1];
            return map;
        }
    }
}

namespace LogistiCore.Tests
{
    /// <summary>The engine-free half: the fb12 offer fixture reads as the emulator read does (single route, 602 km).</summary>
    public sealed class Fb12EmulatorOffersTests
    {
        [Test]
        public void Fixture_ParsesAsTheEmulatorContractsRead()
        {
            var jobs = Fb12EmulatorOffers.Snapshot(Fb12EmulatorOffers.Page());
            Assert.AreEqual(MapJobsStatus.Ready, jobs.Status);
            Assert.IsFalse(jobs.Synthetic, "a trusted read, not a fixture snapshot");
            Assert.AreEqual(3, jobs.Items.Length);
            Assert.IsTrue(jobs.TryGet(Fb12EmulatorOffers.Manisa, out var manisa));
            Assert.AreEqual(MapJobContractStatus.Offered, manisa.ContractStatus);
            Assert.AreEqual("tr-06-ankara", manisa.OriginCityId);
            Assert.AreEqual("tr-45-manisa", manisa.DestinationCityId);
            Assert.IsTrue(manisa.HasSingleRoute, "the owner's job had one route");
            Assert.AreEqual(Fb12EmulatorOffers.ManisaRoute, manisa.RouteOptions[0].RouteId);
            Assert.AreEqual(Fb12EmulatorOffers.ManisaKm, manisa.RouteOptions[0].DistanceKm);
            Assert.AreEqual(2, manisa.Candidates.Length);
            Assert.IsTrue(jobs.TryGet(Fb12EmulatorOffers.Kahramanmaras, out var cold));
            Assert.IsTrue(cold.ColdChain);
            Assert.IsTrue(cold.HasSingleRoute);
            Assert.IsTrue(jobs.TryGet(Fb12EmulatorOffers.Izmir, out var izmir));
            Assert.AreEqual(2, izmir.RouteOptions.Length);

            var accepted = Fb12EmulatorOffers.Snapshot(Fb12EmulatorOffers.AcceptedPage());
            Assert.IsTrue(accepted.TryGet(Fb12EmulatorOffers.Manisa, out var done));
            Assert.AreEqual(MapJobContractStatus.Accepted, done.ContractStatus);
        }
    }
}

namespace LogistiCore.Tests
{
    /// <summary>
    /// Owner test fb14, engine-free: the phone head's countdown is named as the offer's, by the existing countdown
    /// formatter, in each language ("Teklif 14 dk", "Offer 14 min", "Angebot 14 Min."), and the key is in all three.
    /// </summary>
    public sealed class Fb14OfferLabelTests
    {
        static readonly System.Globalization.CultureInfo Turkish = LocalizedFormatting.CultureForLocale(LocaleCodes.Turkish);
        static readonly System.Globalization.CultureInfo English = LocalizedFormatting.CultureForLocale(LocaleCodes.English);
        static readonly System.Globalization.CultureInfo German = LocalizedFormatting.CultureForLocale(LocaleCodes.German);

        [Test]
        public void OfferShort_NamesTheOfferCountdownInEachLanguage()
        {
            var minutes = System.TimeSpan.FromMinutes(14);
            Assert.AreEqual("Teklif 14 dk", MapCountdownCopy.OfferShort(minutes, Turkish, Copy("tr")));
            Assert.AreEqual("Offer 14 min", MapCountdownCopy.OfferShort(minutes, English, Copy("en")));
            Assert.AreEqual("Angebot 14 Min.", MapCountdownCopy.OfferShort(minutes, German, Copy("de")));
            Assert.AreEqual("Teklif 1 sa 5 dk", MapCountdownCopy.OfferShort(System.TimeSpan.FromMinutes(65), Turkish, Copy("tr")));
            Assert.AreEqual("Teklif 1 dk'dan az", MapCountdownCopy.OfferShort(System.TimeSpan.FromSeconds(20), Turkish, Copy("tr")));
            Assert.AreEqual("Offer less than 1 min", MapCountdownCopy.OfferShort(System.TimeSpan.FromSeconds(20), English, Copy("en")));
            // Once expired the head carries nothing; the facts line reads "Süresi doldu".
            Assert.AreEqual("", MapCountdownCopy.OfferShort(System.TimeSpan.Zero, Turkish, Copy("tr")));
            Assert.AreEqual("", MapCountdownCopy.OfferShort(minutes, Turkish, null));
            // The value is the one the bare short form shows, so the facts line and the head agree.
            Assert.AreEqual("Teklif " + MapCountdownCopy.Short(minutes, Turkish, Copy("tr")), MapCountdownCopy.OfferShort(minutes, Turkish, Copy("tr")));
        }

        [Test]
        public void OfferShortKey_IsInTheKeysAndHasThreeLanguages()
        {
            Assert.Contains(OpsContent.CountdownOfferShort, OpsContent.Keys);
            var found = 0;
            foreach (var line in OpsContent.Lines)
            {
                if (line.Key != OpsContent.CountdownOfferShort)
                    continue;
                found++;
                Assert.AreEqual("Offer {0}", line.English);
                Assert.AreEqual("Teklif {0}", line.Turkish);
                Assert.AreEqual("Angebot {0}", line.German);
            }

            Assert.AreEqual(1, found);
        }

        static System.Func<string, string> Copy(string code)
        {
            return key =>
            {
                foreach (var line in OpsContent.Lines)
                {
                    if (line.Key == key)
                        return code == "tr" ? line.Turkish : code == "de" ? line.German : line.English;
                }

                return "";
            };
        }
    }
}
