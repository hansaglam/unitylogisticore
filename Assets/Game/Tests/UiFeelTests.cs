using System.Globalization;
using LogistiCore.Facility;
using LogistiCore.Map;
using LogistiCore.UI;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using UnityEngine;

namespace LogistiCore.Tests
{
    /// <summary>An Effects quality setting that lives in memory, for the 13 Dec feel tests.</summary>
    static class FeelQuality
    {
        sealed class MemoryPreferences : IFacilityEffectsPreferences
        {
            int _value;
            bool _has;

            public bool TryRead(out int value)
            {
                value = _value;
                return _has;
            }

            public void Write(int value)
            {
                _value = value;
                _has = true;
            }

            public void Clear()
            {
                _has = false;
            }
        }

        public static FacilityEffectsSettings Of(FacilityEffectsQuality quality)
        {
            var settings = new FacilityEffectsSettings(new MemoryPreferences(), new FacilityDeviceCapability(4096, 6, 50));
            settings.Set(quality);
            return settings;
        }
    }

    /// <summary>
    /// 13 Dec "reward moments and UI feel": the quality rules, the display-only count and the fly curve maths.
    /// </summary>
    public sealed class UiFeelTests
    {
        static readonly long[][] Counts =
        {
            new long[] { 0, 1 },
            new long[] { 100, 15010 },
            new long[] { 999, 1000 },
            new long[] { 15010, 15011 },
            new long[] { 0, 9000000000000000L },
            new long[] { 450, 3 }
        };

        [Test]
        public void QualityLow_TurnsEveryNewEffectOffOrInstant()
        {
            const FacilityEffectsQuality low = FacilityEffectsQuality.Low;
            Assert.AreEqual(0, UiFeel.Coins(low), "no flying coins");
            Assert.AreEqual(0, UiFeel.XpPieces(low));
            Assert.AreEqual(0, UiFeel.Confetti(low), "no confetti");
            Assert.IsFalse(UiFeel.CountUp(low), "numbers change at once");
            Assert.IsFalse(UiFeel.Celebration(low));
            Assert.AreEqual(0f, UiFeel.Transition(low), "instant transitions");
            Assert.IsFalse(UiFeel.PressScale(low));
            Assert.IsFalse(UiFeel.RouteDraw(low));
            Assert.IsFalse(UiFeel.RouteVehicleMotion(low));
        }

        [Test]
        public void QualityMediumAndHigh_ScaleTheEffects()
        {
            foreach (var quality in new[] { FacilityEffectsQuality.Medium, FacilityEffectsQuality.High })
            {
                Assert.IsTrue(UiFeel.CountUp(quality));
                Assert.IsTrue(UiFeel.Celebration(quality));
                Assert.IsTrue(UiFeel.PressScale(quality));
                Assert.IsTrue(UiFeel.RouteDraw(quality));
                Assert.IsTrue(UiFeel.RouteVehicleMotion(quality));
                Assert.That(UiFeel.Transition(quality), Is.InRange(0.15f, 0.2f), "150–200 ms");
            }

            Assert.AreEqual(UiFeel.HighCoins, UiFeel.Coins(FacilityEffectsQuality.High));
            Assert.AreEqual(UiFeel.HighConfetti, UiFeel.Confetti(FacilityEffectsQuality.High));
            Assert.Less(UiFeel.Coins(FacilityEffectsQuality.Medium), UiFeel.Coins(FacilityEffectsQuality.High));
            Assert.Less(UiFeel.Confetti(FacilityEffectsQuality.Medium), UiFeel.Confetti(FacilityEffectsQuality.High));
            Assert.Greater(UiFeel.Coins(FacilityEffectsQuality.Medium), 0);
            Assert.LessOrEqual(UiFeel.Coins(FacilityEffectsQuality.High) + UiFeel.XpPieces(FacilityEffectsQuality.High), RewardFly.MaxPieces);
            Assert.That(UiFeel.CountUpSeconds, Is.InRange(0.7f, 0.9f), "about 0.8 s");
        }

        [Test]
        public void Read_UsesTheSettingStoreFromDay12()
        {
            FacilityEffectsSettings settings = FeelQuality.Of(FacilityEffectsQuality.Low);
            Assert.AreEqual(FacilityEffectsQuality.Low, UiFeel.Read(ref settings));
            settings.Set(FacilityEffectsQuality.High);
            Assert.AreEqual(FacilityEffectsQuality.High, UiFeel.Read(ref settings), "a change in Settings reaches the next read");
        }

        [Test]
        public void CountValue_NeverPassesTheTargetAndOnlyMovesTowardsIt()
        {
            for (var c = 0; c < Counts.Length; c++)
            {
                var from = Counts[c][0];
                var to = Counts[c][1];
                var low = System.Math.Min(from, to);
                var high = System.Math.Max(from, to);
                var previous = from;
                Assert.AreEqual(from, UiFeel.CountValue(from, to, 0f));
                Assert.AreEqual(from, UiFeel.CountValue(from, to, -1f));
                Assert.AreEqual(from, UiFeel.CountValue(from, to, float.NaN));
                for (var i = 0; i <= 1000; i++)
                {
                    var value = UiFeel.CountValue(from, to, i / 1000f);
                    Assert.That(value, Is.InRange(low, high), from + "→" + to + " at " + i);
                    if (to >= from)
                        Assert.GreaterOrEqual(value, previous, "never moves back");
                    else
                        Assert.LessOrEqual(value, previous, "never moves back");
                    if (i < 1000 && to > from)
                        Assert.Less(value, to + 1, "never beyond the target");
                    previous = value;
                }

                Assert.AreEqual(to, UiFeel.CountValue(from, to, 1f), "ends exactly on the backend's value");
                Assert.AreEqual(to, UiFeel.CountValue(from, to, 2f));
            }
        }

        [Test]
        public void CountUp_TextNeverShowsAValueBeyondTheTarget()
        {
            var count = new MapHudCountUp(v => v.ToString(CultureInfo.InvariantCulture) + " LGC");
            Assert.AreEqual("100 LGC", count.Present("co", true, 100, "100 LGC", true), "the first value is a baseline");
            Assert.IsFalse(count.Busy);

            var shown = count.Present("co", true, 15010, "15,010 LGC", true);
            Assert.AreEqual("100 LGC", shown, "starts from the old value");
            Assert.IsTrue(count.Running);
            var previous = count.ShownValue;
            var frames = 0;
            while (count.Busy && frames < 600)
            {
                count.Tick(1f / 60f);
                frames++;
                Assert.LessOrEqual(count.ShownValue, 15010, "frame " + frames);
                Assert.GreaterOrEqual(count.ShownValue, previous, "frame " + frames);
                if (count.Busy)
                {
                    var number = long.Parse(count.ShownText.Replace(" LGC", string.Empty), CultureInfo.InvariantCulture);
                    Assert.LessOrEqual(number, 15010, "text at frame " + frames);
                    Assert.AreEqual(count.ShownValue, number);
                }

                previous = count.ShownValue;
            }

            Assert.AreEqual("15,010 LGC", count.ShownText, "ends on the backend's own text");
            Assert.AreEqual(15010, count.ShownValue);
            Assert.That(frames * (1f / 60f), Is.EqualTo(UiFeel.CountUpSeconds).Within(0.05f));
        }

        [Test]
        public void CountUp_ShowsAtOnceForTheFirstValueAnotherCompanyALowerValueOrNoAnimation()
        {
            var count = new MapHudCountUp(v => v.ToString(CultureInfo.InvariantCulture));
            Assert.AreEqual("500", count.Present("a", true, 500, "500", true));
            Assert.AreEqual("300", count.Present("a", true, 300, "300", true), "spending is not counted down");
            Assert.IsFalse(count.Busy);
            Assert.AreEqual("900", count.Present("b", true, 900, "900", true), "another company starts a new baseline");
            Assert.IsFalse(count.Busy);
            Assert.AreEqual("1000", count.Present("b", true, 1000, "1000", false), "Low quality or edit mode: at once");
            Assert.IsFalse(count.Busy);
            Assert.AreEqual("—", count.Present("b", false, 0, "—", true), "an unreadable balance shows as sent");
            Assert.AreEqual("1200", count.Present("b", true, 1200, "1200", true), "and the next one is a baseline again");
            Assert.IsFalse(count.Busy);
        }

        [Test]
        public void CountUp_HoldKeepsTheOldNumberUntilTheCoinsLand()
        {
            var count = new MapHudCountUp(v => v.ToString(CultureInfo.InvariantCulture));
            count.Present("co", true, 100, "100", true);
            count.Hold(1f);
            Assert.AreEqual("100", count.Present("co", true, 400, "400", true));
            for (var i = 0; i < 20; i++)
                count.Tick(0.02f);
            Assert.AreEqual("100", count.ShownText, "held while the coins fly");
            count.Release();
            for (var i = 0; i < 120 && count.Busy; i++)
                count.Tick(1f / 60f);
            Assert.AreEqual("400", count.ShownText);

            count.Hold(10f);
            for (var i = 0; i < 200; i++)
                count.Tick(0.02f);
            Assert.IsFalse(count.Holding, "a hold never outlasts " + MapHudCountUp.MaxHoldSeconds + " s");
        }

        [Test]
        public void CountUp_TickDoesNotAllocate()
        {
            var count = new MapHudCountUp(v => v.ToString(CultureInfo.InvariantCulture));
            count.Present("co", true, 1, "1", true);
            count.Present("co", true, 1000000, "1000000", true);
            count.Tick(0.001f);
            Assert.That(() => { count.Tick(0.001f); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { UiFeel.CountValue(5, 900000, 0.3f); }, Is.Not.AllocatingGCMemory());
            Assert.That(() => { UiFeel.Bezier(Vector2.zero, Vector2.one, Vector2.right, 0.4f); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Bezier_StartsAndEndsExactlyOnItsPoints()
        {
            var start = new Vector2(-300f, -120f);
            var end = new Vector2(410f, 260f);
            for (var i = 0; i < 6; i++)
            {
                var control = UiFeel.FlyControl(start, end, i, 6);
                Assert.AreEqual(start, UiFeel.Bezier(start, control, end, 0f));
                Assert.AreEqual(end, UiFeel.Bezier(start, control, end, 1f));
                Assert.AreEqual(control, UiFeel.FlyControl(start, end, i, 6), "deterministic");
            }

            Assert.AreNotEqual(UiFeel.FlyControl(start, end, 0, 6), UiFeel.FlyControl(start, end, 5, 6), "the pieces fan out");
            Assert.AreEqual(1f, UiFeel.EaseOutBack(1f), 1e-5f);
            Assert.AreEqual(1f, UiFeel.EaseOutCubic(1f), 1e-5f);
            Assert.AreEqual(1f, UiFeel.EaseInOutCubic(1f), 1e-5f);
            Assert.AreEqual(0f, UiFeel.EaseInOutCubic(0f), 1e-5f);
        }
    }
}
