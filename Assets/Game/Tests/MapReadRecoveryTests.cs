using LogistiCore.Map;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>A read that failed goes again by itself, with longer and longer waits, and starts over once one got through.</summary>
    public sealed class MapReadRecoveryTests
    {
        double _now;
        MapReadRecovery.Answer _last;
        bool _limited;
        int _reads;

        [SetUp]
        public void SetUp()
        {
            _now = 100d;
            _last = MapReadRecovery.Answer.None;
            _limited = false;
            _reads = 0;
            MapReadRecovery.Clock = () => _now;
            MapReadRecovery.Entries = new[]
            {
                new MapReadRecovery.Entry { Last = () => _last, Limited = () => _limited, Again = () => _reads++ }
            };
        }

        [TearDown]
        public void TearDown()
        {
            MapReadRecovery.ResetForTests();
        }

        void After(double seconds)
        {
            _now += seconds;
            MapReadRecovery.Tick();
        }

        [Test]
        public void Tick_ReadsAgain_AfterTen_ThenTwenty_AndStartsOverOnceAnswered()
        {
            _last = MapReadRecovery.Answer.Failed;
            MapReadRecovery.Tick();
            After(9.9d);
            Assert.AreEqual(0, _reads, "not before its wait is over");
            After(0.1d);
            Assert.AreEqual(1, _reads);
            MapReadRecovery.Tick();
            After(19.9d);
            Assert.AreEqual(1, _reads, "the second wait is twice as long");
            After(0.1d);
            Assert.AreEqual(2, _reads);

            _last = MapReadRecovery.Answer.Fine;
            After(500d);
            Assert.AreEqual(2, _reads, "a read that got through is not asked again");
            _last = MapReadRecovery.Answer.Failed;
            MapReadRecovery.Tick();
            After(10d);
            Assert.AreEqual(3, _reads, "the waits start over");
        }

        [Test]
        public void Wait_NeverOverAMinute_AndARefusedRateWaitsTheWholeMinute()
        {
            Assert.AreEqual(10d, MapReadRecovery.Wait(0, false));
            Assert.AreEqual(40d, MapReadRecovery.Wait(2, false));
            Assert.AreEqual(60d, MapReadRecovery.Wait(3, false));
            Assert.AreEqual(60d, MapReadRecovery.Wait(400, false));
            Assert.AreEqual(60d, MapReadRecovery.Wait(0, true));
        }

        [Test]
        public void Tick_LeavesAloneWhatWasNeverAsked_AndATryOnItsWay()
        {
            After(500d);
            Assert.AreEqual(0, _reads);
            MapReadRecovery.Now();
            Assert.AreEqual(0, _reads);
        }

        [Test]
        public void Now_ReadsAtOnce_ButNotWhatTheBackendRefusedForItsRate()
        {
            _last = MapReadRecovery.Answer.Failed;
            MapReadRecovery.Now();
            Assert.AreEqual(1, _reads, "back in the game: no waiting");
            _limited = true;
            MapReadRecovery.Now();
            Assert.AreEqual(1, _reads);
        }
    }
}
