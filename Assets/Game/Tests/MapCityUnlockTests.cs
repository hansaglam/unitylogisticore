using System;
using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.EditorTools;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>Ş10 city unlock without the engine: which city is locked, and how the backend's refusals read.</summary>
    public sealed class MapCityUnlockPureTests
    {
        internal static ClientCityState State()
        {
            var cities = new[]
            {
                new ClientCityTerms("tr-06-ankara", true, 0, "", 0, false, "", false),
                new ClientCityTerms("tr-50-nevsehir", true, 1, "620000", 2, false, "", false),
                new ClientCityTerms("tr-35-izmir", false, 2, "1240000", 4, false, "310000", false)
            };
            return new ClientCityState("tr-50-nevsehir", "city_unlock_v1", "LGC", 2, cities);
        }

        [Test]
        public void IsLocked_OnlyWhenTheReadSaysTheCityIsNotOpen()
        {
            var ready = MapCitySnapshot.Fixture(State());
            Assert.IsTrue(MapCityUnlockCopy.IsLocked(ready, "tr-35-izmir", out var terms));
            Assert.AreEqual("1240000", terms.PriceMinor);
            Assert.AreEqual(4, terms.RequiredLevel);
            Assert.IsTrue(MapCityUnlockCopy.IsLocked(ready, "izmir", out _), "the old ids too");
            Assert.IsFalse(MapCityUnlockCopy.IsLocked(ready, "tr-50-nevsehir", out _), "open");
            Assert.IsFalse(MapCityUnlockCopy.IsLocked(ready, "tr-34-istanbul", out _), "not in the read: never guessed");
            Assert.IsFalse(MapCityUnlockCopy.IsLocked(ready, "", out _));
            Assert.IsFalse(MapCityUnlockCopy.IsLocked(MapCitySnapshot.Unconfigured(), "tr-35-izmir", out _), "no read: nothing is locked");
            Assert.IsFalse(MapCityUnlockCopy.IsLocked(new MapCitySnapshot(MapCityStateStatus.Loading, null, false), "tr-35-izmir", out _));
        }

        [Test]
        public void Refusal_NamesTheBackendsReason()
        {
            Assert.AreEqual(MapCityUnlockRefusal.Level, MapCityUnlockCopy.Refusal(Refused("LEVEL_TOO_LOW")));
            Assert.AreEqual(MapCityUnlockRefusal.Funds, MapCityUnlockCopy.Refusal(Refused("INSUFFICIENT_FUNDS")));
            Assert.AreEqual(MapCityUnlockRefusal.AlreadyOpen, MapCityUnlockCopy.Refusal(Refused("CITY_ALREADY_OPEN")));
            Assert.AreEqual(MapCityUnlockRefusal.Failed, MapCityUnlockCopy.Refusal(Refused("CITY_NOT_FOUND")));
            Assert.AreEqual(MapCityUnlockRefusal.Offline, MapCityUnlockCopy.Refusal(new MapCityCommandOutcome(ClientCallableFault.ConnectionHold, "LIVE_HOLD", 0, null, null)));
            Assert.AreEqual(MapCityUnlockRefusal.Offline, MapCityUnlockCopy.Refusal(new MapCityCommandOutcome(ClientCallableFault.NetworkUnavailable, "", 1, null, null)));
            Assert.AreEqual(MapCityUnlockRefusal.Offline, MapCityUnlockCopy.Refusal(new MapCityCommandOutcome(ClientCallableFault.Timeout, "", 1, null, null)));
            Assert.AreEqual(MapCityUnlockRefusal.Failed, MapCityUnlockCopy.Refusal(new MapCityCommandOutcome(ClientCallableFault.MalformedResponse, "", 1, null, null)));
        }

        [Test]
        /// <summary>
        /// Owner decision (21 Dec, backend fix/bonus-varis, contract §9): the bonus is the destination's only. This
        /// test used to expect the origin's amount when the destination had none; that expectation is outdated.
        /// </summary>
        public void FirstDeliveryBonus_OnlyTheDestinationsUnpaidAmount()
        {
            var cities = new[]
            {
                new ClientCityTerms("tr-06-ankara", true, 0, "", 0, false, "", false),
                new ClientCityTerms("tr-40-kirsehir", true, 1, "1240000", 2, true, "310000", false),
                new ClientCityTerms("tr-38-kayseri", true, 2, "2480000", 4, false, "620000", false),
                new ClientCityTerms("tr-42-konya", true, 2, "2480000", 4, false, "620000", true),
                new ClientCityTerms("tr-35-izmir", false, 2, "2480000", 4, false, "620000", false)
            };
            var read = MapCitySnapshot.Fixture(new ClientCityState("tr-50-nevsehir", "city_unlock_v1", "LGC", 2, cities));
            Assert.IsTrue(MapCityUnlockCopy.FirstDeliveryBonus(read, "tr-38-kayseri", out var city, out var bonus));
            Assert.AreEqual("tr-38-kayseri", city, "the destination's");
            Assert.AreEqual("620000", bonus);
            Assert.IsTrue(MapCityUnlockCopy.FirstDeliveryBonus(read, "tr-40-kirsehir", out city, out bonus), "a free neighbour as the destination");
            Assert.AreEqual("310000", bonus);
            Assert.IsFalse(MapCityUnlockCopy.FirstDeliveryBonus(read, "ankara", out _, out _), "Kırşehir → Ankara (an old id) only leaves a bonus city: no line, no mark");
            Assert.IsFalse(MapCityUnlockCopy.FirstDeliveryBonus(read, "tr-42-konya", out _, out _), "paid already");
            Assert.IsFalse(MapCityUnlockCopy.FirstDeliveryBonus(read, "tr-06-ankara", out _, out _), "a start city has none");
            Assert.IsFalse(MapCityUnlockCopy.FirstDeliveryBonus(read, "tr-35-izmir", out _, out _), "a locked city earns nothing yet");
            Assert.IsFalse(MapCityUnlockCopy.FirstDeliveryBonus(MapCitySnapshot.Unconfigured(), "tr-38-kayseri", out _, out _), "no read: no line");
        }

        [Test]
        public void BelowLevel_OnlyWithTheBackendsLevelUnderTheCitys()
        {
            Assert.IsTrue(MapCityUnlockCopy.BelowLevel(true, 3, 4), "owner's Play: level 3, Denizli needs 4");
            Assert.IsFalse(MapCityUnlockCopy.BelowLevel(true, 4, 4), "at the level: Unlock");
            Assert.IsFalse(MapCityUnlockCopy.BelowLevel(true, 9, 4));
            Assert.IsFalse(MapCityUnlockCopy.BelowLevel(false, 3, 4), "no trusted read: never guessed; the backend refuses");
            Assert.IsFalse(MapCityUnlockCopy.BelowLevel(true, 0, 4), "a level of 0 is no level");
            Assert.IsFalse(MapCityUnlockCopy.BelowLevel(true, 3, 0), "a city without a level (free neighbour)");
        }

        static MapCityCommandOutcome Refused(string code)
        {
            return new MapCityCommandOutcome(ClientCallableFault.NonRetryableCommand, code, 1, null, null);
        }
    }

    /// <summary>Ş10 in the engine: the city panel of a locked city, the unlock dialog, one command, the celebration and the refusals.</summary>
    public sealed class MapCityUnlockTests
    {
        GameObject _root;
        readonly List<string> _sent = new List<string>();
        Action<MapCityCommandOutcome> _reply;

        [SetUp]
        public void SetUp()
        {
            FoundationSetup.EnsureLocalization();
            MapSceneSetup.EnsureLocalization();
            LocalizationSettings.InitializationOperation.WaitForCompletion();
            LocaleService.TrySelect(LocaleCodes.English);
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
            MapDispatch.ResetForTests();
            MapCityBanners.DisableForTests();
            MapCityStore.Override(MapCitySnapshot.Fixture(MapCityUnlockPureTests.State()));
            _root = new GameObject("UnlockRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(844f, 390f);
            _sent.Clear();
            _reply = null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            MapCityStore.ClearOverride();
            MapJobsStore.ClearOverride();
            MapCityBanners.ResetForTests();
            MapDispatch.ResetForTests();
            if (LocaleService.IsReady)
                LocaleService.TrySelect(LocaleCodes.English);
        }

        MapCityPanel Panel(string cityId)
        {
            var panel = MapCityPanel.Create((RectTransform)_root.transform, ShellWidgets.Builtin(), null);
            panel.Present(cityId);
            panel.Layout(0f, 16f, 16f, 16, 20, 44f);
            return panel;
        }

        MapCityUnlockDialog Dialog()
        {
            var dialog = MapCityUnlockDialog.Open(_root.transform, "tr-35-izmir");
            Assert.IsNotNull(dialog);
            dialog.Send = (city, done) =>
            {
                _sent.Add(city);
                _reply = done;
            };
            return dialog;
        }

        [Test]
        public void LockedCity_ShowsItsLevelAndAnUnlockButtonWithTheBackendsPrice()
        {
            var panel = Panel("tr-35-izmir");
            Assert.IsTrue(panel.Locked);
            Assert.AreEqual("Locked · level 4", panel.WarehouseText);
            Assert.IsTrue(panel.GoVisible, "the unlock button, even without jobs");
            StringAssert.StartsWith("Unlock · ", panel.GoText);
            StringAssert.Contains("12,400", panel.GoText, "the backend's price, formatted");

            var open = Panel("tr-50-nevsehir");
            Assert.IsFalse(open.Locked);
            StringAssert.DoesNotStartWith("Unlock", open.GoText);
        }

        /// <summary>
        /// Owner's Play at 75076f6 (3, 4): Denizli "Locked · level 4", the player at level 3, yet "Unlock · 15,500"
        /// and a dialog offering "Unlock". Below the level: the disabled "Opens at level 4", no dialog; at the
        /// level (the next economy read) "Unlock" comes back.
        /// </summary>
        [TestCase(LocaleCodes.English, "Opens at level 4")]
        [TestCase(LocaleCodes.Turkish, "4. seviyede açılır")]
        [TestCase(LocaleCodes.German, "Ab Stufe 4 freischaltbar")]
        public void LockedCity_BelowItsLevel_ShowsTheDisabledLevelButton_AndOpensNoDialog(string code, string label)
        {
            Assert.IsTrue(LocaleService.TrySelect(code));
            try
            {
                MapCompanyStore.TryApplyTrusted(Economy(3));
                var panel = Panel("tr-35-izmir");
                Assert.IsTrue(panel.Locked);
                Assert.IsTrue(panel.LevelGated);
                Assert.IsTrue(panel.GoVisible, "the button stays, saying why");
                Assert.AreEqual(label, panel.GoText);
                AssertDisabledLook(panel, code + " unit 1");

                // Akış-2 (1), owner's Play at dac6e41: at the phone's unit the layout makes the button again, and the
                // new one came up bright orange and interactable. Laid out at the map's unit for 844x390 and 1920x1080.
                foreach (var screen in new[] { new Vector2(844f, 390f), new Vector2(1920f, 1080f) })
                {
                    var touch = UiMetrics.MinTouch * UiScale.Factor(screen.y) / MapHudLayout.CanvasScale(screen.x, screen.y);
                    panel.Layout(0f, 16f, 16f, 16, 20, touch);
                    Assert.IsTrue(panel.GoVisible, code + " " + screen);
                    Assert.AreEqual(label, panel.GoText, code + " " + screen);
                    AssertDisabledLook(panel, code + " " + screen);
                    Assert.IsTrue(panel.WarehouseTag.Shown, code + " " + screen + " the level tag");
                    StringAssert.DoesNotContain("\u2026", panel.WarehouseText, code + " " + screen);
                }

                Assert.IsFalse(panel.TapGo(), "no dialog below the level");
                var shown = _root.transform.Find(MapCityUnlockDialog.ObjectName);
                Assert.IsTrue(shown == null || !shown.gameObject.activeSelf, "no dialog shows");
                Assert.IsNull(MapCityUnlockDialog.Open(_root.transform, "tr-35-izmir"), "nor from anywhere else");

                // Level 4 arrives: Unlock, on.
                MapCompanyStore.TryApplyTrusted(Economy(4));
                panel.Present("tr-35-izmir");
                Assert.IsFalse(panel.LevelGated);
                Assert.AreNotEqual(label, panel.GoText);
                Assert.AreEqual(UiButtonState.Normal, panel.GoButton.GetComponent<UiButtonFace>().State);
                Assert.IsTrue(panel.GoButton.interactable);
                panel.Layout(0f, 16f, 16f, 16, 20, UiMetrics.MinTouch * UiScale.Factor(1080f) / MapHudLayout.CanvasScale(1920f, 1080f));
                Assert.IsFalse(panel.WarehouseTag.Shown, "the level is reached: a quiet line again");
            }
            finally
            {
                MapCompanyStore.ClearTrusted();
            }
        }

        /// <summary>
        /// The kit's disabled primary (as Fleet and the shell draw it): not interactable, muted, flat, no press, and
        /// drawn exactly as a primary the kit builds and disables at the same unit. A primary has no CanvasGroup
        /// (UiButtons.Primary; only secondary and icon buttons fade), so its disabled look is the muted plate.
        /// </summary>
        static void AssertDisabledLook(MapCityPanel panel, string label)
        {
            var face = panel.GoButton.GetComponent<UiButtonFace>();
            Assert.AreEqual(UiButtonKind.Primary, face.Kind, label);
            Assert.AreEqual(UiButtonState.Disabled, face.State, label);
            Assert.IsFalse(panel.GoButton.interactable, label + " CityGo.interactable");
            Assert.AreEqual(MapHudPalette.CardGlass, face.Plate.color, label + " muted fill, not the amber");
            Assert.IsFalse(face.Gradient.enabled, label + " no amber gradient");
            Assert.IsFalse(face.Edge.enabled, label + " no raised edge");
            Assert.IsFalse(face.Shadow.enabled, label + " no shadow");
            Assert.IsFalse(face.Shine.enabled, label + " no shine");
            Assert.IsTrue(face.DisabledLine.enabled, label + " the quiet outline");
            // 28 Dec: a level is said in the level's cyan everywhere; the button under the words stays off.
            Assert.AreEqual(UiLevelTag.Style.Color, face.Label.color, label + " the level's colour");

            var reference = UiButtons.Primary(panel.transform, "DisabledReference", face.Unit);
            try
            {
                var kit = reference.GetComponent<UiButtonFace>();
                kit.Disable(string.Empty);
                Assert.AreEqual(kit.Plate.color, face.Plate.color, label + " as the kit's disabled primary");
                Assert.AreEqual(kit.Gradient.enabled, face.Gradient.enabled, label);
                Assert.AreEqual(kit.Edge.enabled, face.Edge.enabled, label);
                Assert.AreEqual(kit.Shadow.enabled, face.Shadow.enabled, label);
                Assert.AreEqual(kit.Shine.enabled, face.Shine.enabled, label);
                Assert.AreEqual(kit.DisabledLine.enabled, face.DisabledLine.enabled, label);
                Assert.AreEqual(kit.DisabledLine.color, face.DisabledLine.color, label);
                Assert.AreEqual(kit.Group == null, face.Group == null, label);
                Assert.AreEqual(kit.Face.anchoredPosition.y, face.Face.anchoredPosition.y, 0.001f, label + " held down like the kit's");
            }
            finally
            {
                Object.DestroyImmediate(reference.gameObject);
            }

            face.Feel.Press(true);
            Assert.IsFalse(face.Feel.IsDown, label + " no press feel");
            face.Feel.Press(false);
        }

        /// <summary>
        /// Owner addition 10: a locked city's panel said "İşler yüklenmedi" where its jobs would be. It now says how to
        /// get them, whether the jobs read has arrived or not; an open city keeps its own lines.
        /// </summary>
        [TestCase(LocaleCodes.English, "Unlock this city to take jobs from here")]
        [TestCase(LocaleCodes.Turkish, "Bu şehri açınca buradan iş alabilirsin")]
        [TestCase(LocaleCodes.German, "Schalte diese Stadt frei, um hier Aufträge anzunehmen")]
        public void LockedCity_SaysUnlockingBringsItsJobs_NotThatJobsAreNotLoaded(string code, string line)
        {
            Assert.IsTrue(LocaleService.TrySelect(code));
            MapJobsStore.ClearOverride();
            var panel = Panel("tr-35-izmir");
            Assert.IsTrue(panel.Locked);
            Assert.AreEqual(line, panel.EmptyText, "no jobs read");

            MapJobsStore.Override(MapJobsFixtures.Empty());
            panel.Present("tr-35-izmir");
            Assert.AreEqual(line, panel.EmptyText, "an empty jobs read");

            MapJobsStore.ClearOverride();
            var open = Panel("tr-50-nevsehir");
            Assert.IsFalse(open.Locked);
            Assert.AreNotEqual(line, open.EmptyText, "an open city keeps its own line");
        }

        static ClientEconomyState Economy(int level)
        {
            return new ClientEconomyState(true, true, "co_test", "2500000", "LGC", 2, 278, level, "cfg", "rules");
        }

        [Test]
        public void NoCityRead_NothingIsLocked()
        {
            MapCityStore.ClearOverride();
            var panel = Panel("tr-35-izmir");
            Assert.IsFalse(panel.Locked);
            Assert.IsNull(MapCityUnlockDialog.Open(_root.transform, "tr-35-izmir"), "no dialog without the backend's terms");
        }

        [Test]
        public void Unlock_AsksFirstSendsOnce_AndCelebrates()
        {
            var dialog = Dialog();
            Assert.AreEqual("Unlock İzmir?", dialog.TitleText);
            StringAssert.Contains("12,400", dialog.BodyText);
            StringAssert.Contains("3,100", dialog.BodyText, "the first-delivery bonus from the read");
            Assert.AreEqual(0, _sent.Count, "the first tap only asks");

            dialog.Back();
            Assert.IsFalse(dialog.IsOpen, "Back: nothing sent");
            Assert.AreEqual(0, _sent.Count);

            dialog = Dialog();
            dialog.Yes.onClick.Invoke();
            dialog.Yes.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "tr-35-izmir" }, _sent, "one command, however often Confirm is tapped");
            Assert.AreEqual(MapCityUnlockDialog.Phase.Sending, dialog.Current);

            _reply(new MapCityCommandOutcome(ClientCallableFault.None, "", 1,
                null, new ClientCityUnlockResult("tr-35-izmir", "1240000", "260000", "LGC", 2)));
            Assert.AreEqual(MapCityUnlockDialog.Phase.Done, dialog.Current);
            Assert.AreEqual("İzmir is open!", dialog.TitleText);
            Assert.AreEqual("Great", dialog.YesText);
            Assert.IsFalse(dialog.No.gameObject.activeSelf);
            dialog.Yes.onClick.Invoke();
            Assert.IsFalse(dialog.IsOpen);
        }

        /// <summary>
        /// Owner's Play at 75076f6 (6): the done card was text only. It now celebrates as a level-up does: the city
        /// badge scales in and RewardOverlay's confetti bursts from it, behind the card; Effects quality Low shows the
        /// badge at once with no confetti. The badge sits above the title, inside the card; the confirm card has none.
        /// </summary>
        [TestCase(FacilityEffectsQuality.High)]
        [TestCase(FacilityEffectsQuality.Medium)]
        [TestCase(FacilityEffectsQuality.Low)]
        public void Unlocked_TheDoneCardCelebrates_ByEffectsQuality(FacilityEffectsQuality quality)
        {
            MapCityBanners.ResetForTests();
            var dialog = Dialog();
            dialog.Quality = () => quality;
            Assert.IsFalse(dialog.Badge.gameObject.activeSelf, "no badge while asking");
            Assert.IsFalse(dialog.Celebration.Running);
            var asking = dialog.CardRect.rect.height;

            dialog.Confirm();
            _reply(new MapCityCommandOutcome(ClientCallableFault.None, "", 1,
                null, new ClientCityUnlockResult("tr-35-izmir", "1240000", "260000", "LGC", 2)));
            Assert.AreEqual(MapCityUnlockDialog.Phase.Done, dialog.Current);
            Assert.IsTrue(dialog.Badge.gameObject.activeSelf, "the city badge leads the done card");
            Assert.IsNotNull(dialog.Badge.sprite);
            Assert.Greater(dialog.CardRect.rect.height, asking, "the card grows for the badge");
            var card = World(dialog.CardRect);
            var badge = World(dialog.Badge.rectTransform);
            var title = World(((Component)dialog.Badge).transform.parent.Find("Title") as RectTransform);
            Assert.GreaterOrEqual(badge.yMin, title.yMax - 0.5f, "the badge above the title");
            Assert.IsTrue(card.Contains(badge.min) && card.Contains(badge.max), "the badge inside the card");
            Assert.IsNotNull(dialog.Picture, "the opened city's own picture");
            var picture = World(dialog.Picture);
            Assert.IsTrue(card.Contains(picture.min) && card.Contains(picture.max), "the picture inside the card");
            Assert.AreEqual(card.yMax, picture.yMax, 3f, "along its top");
            Assert.Less(dialog.Picture.GetSiblingIndex(), dialog.Badge.transform.GetSiblingIndex(), "the badge over the picture");

            var celebration = dialog.Celebration;
            if (quality == FacilityEffectsQuality.Low)
            {
                Assert.IsFalse(celebration.Running, "Low: no motion");
                Assert.AreEqual(0, celebration.ConfettiCount);
                Assert.AreEqual(1f, celebration.BadgeScale, 0.0001f, "the badge at once");
            }
            else
            {
                Assert.IsTrue(celebration.Running);
                Assert.AreEqual(UiFeel.Confetti(quality), celebration.ConfettiCount, "the level-up's confetti for this quality");
                Assert.Less(celebration.BadgeScale, 0.5f, "the badge starts small");
                for (var i = 0; i < celebration.ConfettiCount; i++)
                {
                    Assert.IsTrue(celebration.ConfettiVisible(i), "piece " + i);
                    var piece = dialog.transform.Find("Confetti" + i);
                    Assert.Less(piece.GetSiblingIndex(), dialog.CardRect.GetSiblingIndex(), "behind the card");
                }

                celebration.Step(RewardOverlay.BadgeDelaySeconds + RewardOverlay.BadgeSeconds);
                Assert.AreEqual(1f, celebration.BadgeScale, 0.02f, "the badge settles at full size");
                celebration.Step(RewardOverlay.CelebrationSeconds);
                Assert.IsFalse(celebration.Running, "over after the level-up's time");
                Assert.AreEqual(1f, celebration.BadgeScale, 0.0001f);
                for (var i = 0; i < UiCelebration.MaxConfetti; i++)
                    Assert.IsFalse(celebration.ConfettiVisible(i), "piece " + i + " gone");
            }

            dialog.Confirm();
            Assert.IsFalse(dialog.IsOpen);
            dialog = Dialog();
            Assert.IsFalse(dialog.Badge.gameObject.activeSelf, "a new ask has no badge");
            Assert.IsFalse(dialog.Celebration.Running);
        }

        static Rect World(RectTransform rect)
        {
            Assert.IsNotNull(rect);
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [Test]
        public void Refusals_KeepTheDialogOpenWithOneLine()
        {
            var dialog = Dialog();
            dialog.Confirm();
            _reply(new MapCityCommandOutcome(ClientCallableFault.NonRetryableCommand, "LEVEL_TOO_LOW", 1, null, null));
            Assert.AreEqual(MapCityUnlockDialog.Phase.Confirming, dialog.Current);
            Assert.AreEqual("Reach level 4 to unlock this city.", dialog.StatusText);

            dialog.Confirm();
            _reply(new MapCityCommandOutcome(ClientCallableFault.NonRetryableCommand, "INSUFFICIENT_FUNDS", 1, null, null));
            Assert.AreEqual("Not enough LGC for this city yet.", dialog.StatusText);

            dialog.Confirm();
            _reply(new MapCityCommandOutcome(ClientCallableFault.ConnectionHold, "LIVE_HOLD", 0, null, null));
            Assert.AreEqual("No connection to the game server. Try again later.", dialog.StatusText);
            Assert.AreEqual(3, _sent.Count, "each try is the player's own tap; nothing retries");

            dialog.Confirm();
            _reply(new MapCityCommandOutcome(ClientCallableFault.NonRetryableCommand, "CITY_ALREADY_OPEN", 1, null, null));
            Assert.IsFalse(dialog.IsOpen, "open already: nothing to buy");
        }

        [TestCase(LocaleCodes.Turkish, "İzmir açılsın mı?", "Aç", "Vazgeç")]
        [TestCase(LocaleCodes.German, "İzmir freischalten?", "Freischalten", "Zurück")]
        public void Copy_InTurkishAndGerman(string code, string title, string yes, string no)
        {
            Assert.IsTrue(LocaleService.TrySelect(code));
            LocalizationSettings.StringDatabase.GetTableAsync(OpsContent.Table).WaitForCompletion();
            var dialog = Dialog();
            Assert.AreEqual(title, dialog.TitleText);
            Assert.AreEqual(yes, dialog.YesText);
            Assert.AreEqual(no, dialog.NoText);
        }

        [TestCase(844f, 390f)]
        [TestCase(1920f, 1080f)]
        public void Dialog_FitsTheScreenAndItsButtonsAreTouchTargets(float width, float height)
        {
            var dialog = Dialog();
            dialog.Fit(width, height);
            var card = dialog.CardRect.rect;
            var scale = dialog.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
            Assert.LessOrEqual(card.width * scale, width);
            Assert.LessOrEqual(card.height * scale, height);
            Assert.GreaterOrEqual(((RectTransform)dialog.Yes.transform).rect.height * scale, UiMetrics.MinTouch - 1f);
        }
    }
}
