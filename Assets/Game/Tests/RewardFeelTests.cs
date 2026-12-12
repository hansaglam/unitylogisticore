using System.Collections.Generic;
using LogistiCore.Backend;
using LogistiCore.Facility;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LogistiCore.Tests
{
    /// <summary>
    /// 13 Dec reward moments and UI feel on a real top bar: coins fly to the LGC slot at the three test
    /// resolutions, the balance counts up only to the backend's value, the level-up celebrates and can be
    /// skipped, buttons and panels respect the Effects quality, and none of it allocates per frame.
    /// </summary>
    public sealed class RewardFeelTests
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
            new Rect(32f, 16f, 868f, 398f)
        };

        GameObject _root;
        ShellTopBar _bar;

        [SetUp]
        public void SetUp()
        {
            MapCompanyEconomyRead.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_bar != null)
                _bar.Dispose();
            _bar = null;
            if (_root != null)
                Object.DestroyImmediate(_root);
            _root = null;
            MapCompanyEconomyRead.ResetForTests();
        }

        [Test]
        public void Fly_EndsOnTheLgcSlotAtAllThreeResolutions()
        {
            var bar = Build();
            for (var s = 0; s < Screens.Length; s++)
            {
                var label = Screens[s].x + "x" + Screens[s].y;
                bar.Apply(Screens[s].x, Screens[s].y, Safes[s]);
                Canvas.ForceUpdateCanvases();
                var source = Source(new Vector2(0f, -120f));
                var fly = RewardFly.Attach((RectTransform)_root.transform);
                fly.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
                var slot = bar.Hud.BalanceSlot;
                Assert.IsTrue(slot.gameObject.activeInHierarchy, label);

                var sent = fly.Launch(source, true, true);
                Assert.Greater(sent, 0, label);
                var coins = 0;
                for (var i = 0; i < fly.PieceCount; i++)
                {
                    if (!fly.PieceIsMoney(i))
                        continue;
                    coins++;
                    Assert.AreEqual(fly.LandingPoint(slot), fly.PieceEnd(i), label + " piece " + i);
                    Assert.IsTrue(Inside(slot, fly, fly.PieceEnd(i)), label + " lands inside the LGC slot");
                }

                Assert.AreEqual(UiFeel.HighCoins, coins, label);
                var level = bar.Hud.LevelSlot;
                var badge = level.Find("LevelBadge") as RectTransform;
                if (badge == null || !badge.gameObject.activeInHierarchy)
                    badge = level;
                for (var i = 0; i < fly.PieceCount; i++)
                {
                    if (!fly.PieceIsMoney(i))
                        Assert.IsTrue(Inside(badge, fly, fly.PieceEnd(i)), label + " XP lands on the level badge");
                }

                // Fly it out: every piece ends exactly on its target and hides.
                var ends = new Vector2[fly.PieceCount];
                for (var i = 0; i < ends.Length; i++)
                    ends[i] = fly.PieceEnd(i);
                var pieces = fly.PieceCount;
                for (var frame = 0; frame < 300 && fly.Flying; frame++)
                    fly.Step(1f / 60f);
                Assert.IsFalse(fly.Flying, label);
                for (var i = 0; i < pieces; i++)
                {
                    Assert.IsFalse(fly.PieceVisible(i), label);
                    // Owner decision FB6 2: within 0.001 canvas units. The position read back from the RectTransform
                    // differs from the set value below print precision (both sides printed "(315.00, 225.21)").
                    var at = fly.PiecePosition(i);
                    Assert.AreEqual(ends[i].x, at.x, 0.001f, label + " piece " + i + " stopped on its slot (x)");
                    Assert.AreEqual(ends[i].y, at.y, 0.001f, label + " piece " + i + " stopped on its slot (y)");
                }

                Object.DestroyImmediate(source.gameObject);
            }
        }

        [Test]
        public void Fly_LowSendsNothingAndMediumSendsFewer()
        {
            var bar = Build();
            bar.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Canvas.ForceUpdateCanvases();
            var source = Source(Vector2.zero);
            var fly = RewardFly.Attach((RectTransform)_root.transform);
            fly.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Low);
            Assert.AreEqual(0, fly.Launch(source, true, true), "Low: no flying coins");
            Assert.IsFalse(fly.Flying);

            fly.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Medium);
            var medium = fly.Launch(source, true, false);
            Assert.AreEqual(UiFeel.MediumCoins, medium);
            fly.Stop();
            Assert.IsFalse(fly.Flying);
            Assert.AreSame(fly, RewardFly.Attach((RectTransform)_root.transform), "one layer per canvas");
            Assert.AreSame(fly, RewardFly.For(source), "found from anything on the canvas");
        }

        [Test]
        public void Balance_HoldsWhileTheCoinsFlyThenCountsOnlyToTheBackendValue()
        {
            var bar = Build();
            var hud = bar.Hud;
            hud.CountUpForTests = true;
            hud.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            MapCompanyStore.TryApplyTrusted(Economy("1000000", 120));
            bar.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(Whole("1000000"), hud.BalanceText.text, "the first read is a baseline");

            var fly = RewardFly.Attach((RectTransform)_root.transform);
            fly.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            var source = Source(new Vector2(0f, -100f));
            Assert.Greater(fly.Launch(source, true, true), 0);

            // The backend's new value arrives while the coins fly.
            MapCompanyStore.TryApplyTrusted(Economy("1500000", 160));
            hud.Present();
            Assert.AreEqual(Whole("1000000"), hud.BalanceText.text, "held until the coins land");
            Assert.IsTrue(hud.BalanceMotion.enabled, "the slot wakes to count");

            var landed = false;
            var previous = 10000L;
            for (var frame = 0; frame < 600; frame++)
            {
                fly.Step(1f / 60f);
                var busy = hud.BalanceMotion.Step(1f / 60f);
                busy |= hud.LevelMotion.Step(1f / 60f);
                landed |= hud.BalanceMotion.Pulsing;
                var shown = hud.BalanceCount.ShownValue;
                Assert.LessOrEqual(shown, 15000L, "never beyond the backend's value at frame " + frame);
                Assert.GreaterOrEqual(shown, previous, "frame " + frame);
                previous = shown;
                if (!busy && !fly.Flying && landed)
                    break;
            }

            Assert.IsTrue(landed, "the slot pulsed when the coins landed");
            Assert.AreEqual(Whole("1500000"), hud.BalanceText.text, "ends on the backend's value");
            Assert.AreEqual(Vector3.one, hud.BalanceSlot.localScale, "the pulse leaves the slot at its size");
            StringAssert.Contains("160", hud.ProgressText.text, "XP counted to the backend's value");
        }

        [Test]
        public void Balance_LowQualityShowsTheNewValueAtOnce()
        {
            var bar = Build();
            var hud = bar.Hud;
            hud.CountUpForTests = true;
            hud.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Low);
            MapCompanyStore.TryApplyTrusted(Economy("1000000", 1));
            bar.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            MapCompanyStore.TryApplyTrusted(Economy("1500000", 1));
            hud.Present();
            Assert.AreEqual(Whole("1500000"), hud.BalanceText.text);
            Assert.IsFalse(hud.BalanceCount.Busy);
        }

        [Test]
        public void LevelUp_CelebratesWithConfettiBadgeAndUnlockReveal()
        {
            Build();
            var overlay = RewardOverlay.Attach((RectTransform)_root.transform);
            overlay.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            Assert.IsTrue(overlay.Show(RewardMoments.DemoLevelUp()));
            overlay.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.IsTrue(overlay.Celebrating);
            Assert.AreEqual(UiFeel.HighConfetti, overlay.ConfettiCount);
            Assert.Less(overlay.BadgeScale, 0.5f, "the badge scales in");
            Assert.Less(overlay.RowAlpha(0), 0.01f, "the unlock appears after the badge");

            overlay.Step(RewardOverlay.RowDelaySeconds + RewardOverlay.RowSeconds * 0.5f);
            Assert.That(overlay.RowAlpha(0), Is.InRange(0.05f, 0.99f), "the unlock is revealing");
            var overshoot = false;
            for (var i = 0; i < 200 && overlay.Celebrating; i++)
            {
                overlay.Step(1f / 60f);
                overshoot |= overlay.BadgeScale > 1.01f;
            }

            Assert.IsTrue(overshoot, "the badge pops past full size before settling");
            Assert.IsFalse(overlay.Celebrating, "the celebration is short");
            Assert.AreEqual(1f, overlay.BadgeScale, 1e-4f);
            Assert.AreEqual(1f, overlay.RowAlpha(0), 1e-4f);
            for (var i = 0; i < RewardOverlay.MaxConfetti; i++)
                Assert.IsFalse(overlay.ConfettiVisible(i), "confetti gone " + i);
            Assert.AreEqual(0, overlay.GetComponentsInChildren<Button>(true).Length, "still no buttons");
        }

        [Test]
        public void LevelUp_ATapSkipsTheCelebration()
        {
            Build();
            var overlay = RewardOverlay.Attach((RectTransform)_root.transform);
            overlay.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Medium);
            overlay.Show(RewardMoments.DemoLevelUp());
            overlay.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Assert.AreEqual(UiFeel.MediumConfetti, overlay.ConfettiCount, "Medium: half the confetti");
            overlay.Step(0.1f);
            Assert.IsTrue(overlay.ConfettiVisible(0));
            overlay.Skip();
            Assert.IsFalse(overlay.Celebrating, "the tap ends it");
            Assert.IsTrue(overlay.IsOpen, "and the level stays on screen");
            Assert.AreEqual(1f, overlay.BadgeScale, 1e-4f);
            Assert.AreEqual(1f, overlay.RowAlpha(0), 1e-4f);
            Assert.IsFalse(overlay.ConfettiVisible(0));
            overlay.Skip();
            Assert.IsFalse(overlay.IsOpen);
        }

        [Test]
        public void LevelUp_LowShowsEverythingAtOnceWithoutConfetti()
        {
            Build();
            var overlay = RewardOverlay.Attach((RectTransform)_root.transform);
            overlay.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Low);
            overlay.Show(RewardMoments.DemoLevelUp());
            Assert.IsFalse(overlay.Celebrating);
            Assert.AreEqual(0, overlay.ConfettiCount);
            Assert.AreEqual(1f, overlay.BadgeScale, 1e-4f);
            Assert.AreEqual(1f, overlay.RowAlpha(0), 1e-4f);
        }

        [Test]
        public void Reward_CollectingItSendsCoinsAndXpToTheTopBar()
        {
            var bar = Build();
            bar.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Canvas.ForceUpdateCanvases();
            var fly = RewardFly.Attach((RectTransform)_root.transform);
            fly.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            var overlay = RewardOverlay.Attach((RectTransform)_root.transform);
            overlay.Show(RewardMoments.DemoReward());
            overlay.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            overlay.Step(RewardOverlay.AnimationSeconds);
            Assert.IsFalse(fly.Flying, "nothing flies while the card is read");
            overlay.Skip();
            Assert.IsFalse(overlay.IsOpen);
            Assert.IsTrue(fly.Flying, "collecting sends the coins");
            var money = 0;
            var xp = 0;
            for (var i = 0; i < fly.PieceCount; i++)
            {
                if (fly.PieceIsMoney(i))
                    money++;
                else
                    xp++;
            }

            Assert.AreEqual(UiFeel.HighCoins, money);
            Assert.AreEqual(bar.Hud.LevelSlot.gameObject.activeInHierarchy ? UiFeel.HighXpPieces : 0, xp);
        }

        [Test]
        public void Fly_StepDoesNotAllocate()
        {
            var bar = Build();
            bar.Apply(1920f, 1080f, new Rect(0f, 0f, 1920f, 1080f));
            Canvas.ForceUpdateCanvases();
            var fly = RewardFly.Attach((RectTransform)_root.transform);
            fly.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            fly.Launch(Source(Vector2.zero), true, true);
            fly.Step(0.01f);
            Assert.That(() => fly.Step(0.004f), Is.Not.AllocatingGCMemory());
            Assert.IsTrue(fly.Flying);

            var overlay = RewardOverlay.Attach((RectTransform)_root.transform);
            overlay.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            overlay.Show(RewardMoments.DemoLevelUp());
            overlay.Step(0.01f);
            Assert.That(() => overlay.Step(0.004f), Is.Not.AllocatingGCMemory());
            Assert.IsTrue(overlay.Celebrating);
        }

        [Test]
        public void PressFeel_ShrinksWhileHeldAndReturnsToExactlyItsSize()
        {
            var button = MakeButton("Pressable");
            var feel = UiPressFeel.Add(button);
            Assert.AreSame(feel, UiPressFeel.Add(button), "one per button");
            Assert.IsFalse(feel.enabled, "idle costs nothing");
            feel.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            var size = ((RectTransform)button.transform).sizeDelta;

            feel.Press(true);
            Assert.IsTrue(feel.enabled);
            for (var i = 0; i < 20; i++)
                feel.Step(1f / 60f);
            Assert.AreEqual(UiPressFeel.PressedScale, button.transform.localScale.x, 1e-4f);
            Assert.AreEqual(size, ((RectTransform)button.transform).sizeDelta, "the laid-out size never changes");

            feel.Press(false);
            var running = true;
            for (var i = 0; i < 60 && running; i++)
                running = feel.Step(1f / 60f);
            Assert.IsFalse(running, "settles");
            Assert.AreEqual(Vector3.one, button.transform.localScale);

            feel.Press(true);
            feel.Step(0.01f);
            Assert.That(() => { feel.Step(0.004f); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void PressFeel_LowKeepsOnlyTheColourAndSkippedButtonsNeverMove()
        {
            var button = MakeButton("LowPress");
            var feel = UiPressFeel.Add(button);
            feel.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.Low);
            feel.Press(true);
            feel.Step(0.2f);
            Assert.AreEqual(Vector3.one, button.transform.localScale, "Low: no scale");
            Assert.IsTrue(feel.IsDown);
            feel.Press(false);

            var backdrop = MakeButton("Backdrop");
            UiPressFeel.Skip(backdrop);
            var skipped = backdrop.GetComponent<UiPressFeel>();
            Assert.IsTrue(skipped.Skipped);
            skipped.EffectsSettings = FeelQuality.Of(FacilityEffectsQuality.High);
            skipped.Press(true);
            skipped.Step(0.2f);
            Assert.IsFalse(skipped.IsDown);
            Assert.AreEqual(Vector3.one, backdrop.transform.localScale);

            var disabled = MakeButton("Disabled");
            disabled.interactable = false;
            var off = UiPressFeel.Add(disabled);
            off.Press(true);
            Assert.IsFalse(off.IsDown, "a disabled button does not react");
        }

        [Test]
        public void PressFeel_AttachAllCoversEveryShellButtonOnce()
        {
            var bar = Build();
            var buffer = new List<Button>();
            var added = UiPressFeel.AttachAll(_root.transform, buffer);
            var buttons = _root.GetComponentsInChildren<Button>(true);
            Assert.Greater(buttons.Length, 3, "region chip, gold +, notifications, settings");
            Assert.AreEqual(buttons.Length, added);
            for (var i = 0; i < buttons.Length; i++)
                Assert.IsNotNull(buttons[i].GetComponent<UiPressFeel>(), buttons[i].name);
            Assert.AreEqual(0, UiPressFeel.AttachAll(_root.transform, buffer), "a second sweep adds nothing");
            Assert.IsNotNull(bar.RegionChip.GetComponent<UiPressFeel>());
        }

        [Test]
        public void Transitions_FadeInHighAndAreInstantOnLow()
        {
            Build();
            var panel = new GameObject("Panel", typeof(RectTransform));
            panel.transform.SetParent(_root.transform, false);
            var fade = UiPanelFade.Attach(panel);
            Assert.IsNotNull(fade);
            Assert.AreSame(fade, UiPanelFade.Attach(panel));

            fade.Begin(FacilityEffectsQuality.High);
            Assert.AreEqual(0f, fade.Alpha, "starts clear");
            Assert.IsTrue(fade.Running);
            var frames = 0;
            while (fade.Running && frames < 100)
            {
                fade.Step(1f / 60f);
                frames++;
            }

            Assert.AreEqual(1f, fade.Alpha);
            Assert.That(frames / 60f, Is.InRange(0.15f, 0.21f), "150–200 ms");

            fade.Begin(FacilityEffectsQuality.Low);
            Assert.IsFalse(fade.Running, "Low: instant");
            Assert.AreEqual(1f, fade.Alpha);

            fade.Begin(FacilityEffectsQuality.Medium);
            fade.Step(0.01f);
            Assert.That(() => fade.Step(0.004f), Is.Not.AllocatingGCMemory());

            var owned = new GameObject("Owned", typeof(RectTransform), typeof(CanvasGroup));
            owned.transform.SetParent(_root.transform, false);
            Assert.IsNull(UiPanelFade.Attach(owned), "never takes over another CanvasGroup");

            var root = (RectTransform)_root.transform;
            Assert.IsNull(UiScreenCurtain.Open(root, FacilityEffectsQuality.Low), "Low: no screen curtain");
            var curtain = UiScreenCurtain.Open(root, FacilityEffectsQuality.High);
            Assert.IsNotNull(curtain);
            Assert.AreEqual(1f, curtain.Alpha, "covers the screen first");
            Assert.IsFalse(curtain.GetComponent<Image>().raycastTarget, "never takes a tap");
            var open = true;
            frames = 0;
            while (open && frames < 100)
            {
                open = curtain.Step(1f / 60f);
                frames++;
            }

            Assert.AreEqual(0f, curtain.Alpha, 1e-4f);
            Assert.That(frames / 60f, Is.InRange(0.15f, 0.21f));
        }

        // ---- Helpers ----

        ShellTopBar Build()
        {
            if (_bar != null)
                return _bar;
            _root = new GameObject("RewardFeelRoot", typeof(RectTransform), typeof(Canvas));
            _root.hideFlags = HideFlags.DontSave;
            _root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            _bar = ShellTopBar.Build((RectTransform)_root.transform, ShellWidgets.Builtin());
            Assert.IsTrue(_bar.Hud.Intact);
            return _bar;
        }

        RectTransform Source(Vector2 offset)
        {
            var item = new GameObject("RewardSource", typeof(RectTransform));
            var rect = (RectTransform)item.transform;
            rect.SetParent(_root.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(220f, 60f);
            rect.anchoredPosition = offset;
            return rect;
        }

        Button MakeButton(string name)
        {
            Build();
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            item.transform.SetParent(_root.transform, false);
            ((RectTransform)item.transform).sizeDelta = new Vector2(120f, 48f);
            var button = item.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            return button;
        }

        /// <summary>True when the fly layer point <paramref name="local"/> lies inside <paramref name="target"/>'s rect.</summary>
        static bool Inside(RectTransform target, RewardFly fly, Vector2 local)
        {
            var layer = (RectTransform)fly.transform;
            var world = layer.TransformPoint(local + layer.rect.center);
            var inTarget = (Vector2)target.InverseTransformPoint(world);
            var rect = target.rect;
            rect.xMin -= 0.5f;
            rect.yMin -= 0.5f;
            rect.xMax += 0.5f;
            rect.yMax += 0.5f;
            return rect.Contains(inTarget);
        }

        /// <summary>The bar's own text for a balance (whole LGC, the current language's grouping).</summary>
        static string Whole(string minor)
        {
            var separator = LogistiCore.Localization.LocaleService.CurrentCode == LogistiCore.Localization.LocaleCodes.English ? "." : ",";
            Assert.IsTrue(MapJobsMoney.TryFormatWhole(minor, "LGC", 2, separator, out var display));
            return display;
        }

        static ClientEconomyState Economy(string balance, int xp)
        {
            return new ClientEconomyState(true, true, "co_feel", balance, "LGC", 2, xp, 3, "cfg", "rules");
        }
    }
}
