using System.Collections.Generic;
using LogistiCore.UI;
using NUnit.Framework;

namespace LogistiCore.Tests
{
    /// <summary>
    /// 10 Dec decision: Firebase Analytics 13.17.0 is installed and v2.0 sends only the session events
    /// (session_start, session_return). The sink is tested through its send function, so no Firebase call
    /// runs here. The upload switch stays off until the live switch is made with the owner.
    /// </summary>
    public sealed class FirebaseAnalyticsUploadTests
    {
        sealed class Sent
        {
            public string Name;
            public AnalyticsParam[] Params;
        }

        [TearDown]
        public void TearDown()
        {
            AnalyticsUpload.Enabled = false;
            AppAnalytics.Restore();
        }

        [Test]
        public void Sink_ForwardsOnlyTheSessionEventsWithTheirWholeNumberParameters()
        {
            var sent = new List<Sent>();
            var sink = new FirebaseAnalyticsSink((name, parameters) => sent.Add(new Sent { Name = name, Params = parameters }));
            var events = new AnalyticsEvents(sink, new MemoryAnalyticsSessionMemory(AnalyticsEvents.DayNumber(System.DateTimeOffset.UtcNow) - 3));

            events.SessionStart();
            events.ScreenView(AppTab.Company);
            events.RewardView(RewardSource.Delivery, "150000", "LGC", 40, false);
            events.TutorialSkip(1, 5, false);

            Assert.AreEqual(2, sent.Count, "v2.0 sends the session events only");
            Assert.AreEqual(AnalyticsNames.SessionStart, sent[0].Name);
            Assert.AreEqual(1, sent[0].Params.Length);
            Assert.AreEqual(AnalyticsKeys.FirstSession, sent[0].Params[0].Key);
            Assert.AreEqual(0, sent[0].Params[0].Number, "a returning device is not a first session");
            Assert.AreEqual(AnalyticsNames.SessionReturn, sent[1].Name);
            Assert.AreEqual(AnalyticsKeys.DaysSinceLast, sent[1].Params[0].Key);
            Assert.AreEqual(3, sent[1].Params[0].Number);
        }

        [Test]
        public void Sink_SendsOnlyTheV20Names()
        {
            CollectionAssert.AreEquivalent(
                new[] { AnalyticsNames.SessionStart, AnalyticsNames.SessionReturn },
                FirebaseAnalyticsSink.SentNames);
        }

        [Test]
        public void Sink_KeepsTheUiSafeWhenTheSendFails()
        {
            var sink = new FirebaseAnalyticsSink((name, parameters) => throw new System.InvalidOperationException("no app"));
            var events = new AnalyticsEvents(sink);
            LogAssertIgnoringFailures();
            Assert.DoesNotThrow(() => events.SessionStart());
        }

        [Test]
        public void Default_UploadIsOffSoNoFirebaseSinkIsInstalled()
        {
            Assert.IsFalse(AnalyticsUpload.Enabled, "the upload stays off until the live switch");
            var sink = AppAnalytics.CreateSink(debug: true, upload: false, send: null);
            Assert.IsInstanceOf<DebugAnalyticsSink>(sink);
            Assert.IsInstanceOf<NoOpAnalyticsSink>(AppAnalytics.CreateSink(debug: false, upload: false, send: null));
        }

        [Test]
        public void Upload_AddsTheFirebaseSinkNextToTheDebugLog()
        {
            var sent = new List<string>();
            var sink = AppAnalytics.CreateSink(debug: true, upload: true, send: (name, parameters) => sent.Add(name));
            var events = new AnalyticsEvents(sink, new MemoryAnalyticsSessionMemory());
            events.SessionStart();
            events.ScreenView(AppTab.Fleet);

            CollectionAssert.AreEqual(new[] { AnalyticsNames.SessionStart }, sent);
            var composite = sink as CompositeAnalyticsSink;
            Assert.IsNotNull(composite);
            var debug = composite.Find<DebugAnalyticsSink>();
            Assert.IsNotNull(debug, "the editor and development builds keep the debug log");
            Assert.AreEqual(2, debug.Count, "the debug log still sees every event");
        }

        static void LogAssertIgnoringFailures()
        {
            // AnalyticsEvents logs the failing sink with GameLog.Error; that log is expected here.
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        }
    }
}
