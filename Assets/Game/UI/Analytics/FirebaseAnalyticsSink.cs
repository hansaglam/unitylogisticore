using System;
using Firebase.Analytics;
using UnityEngine;

namespace LogistiCore.UI
{
    /// <summary>
    /// Whether analytics events may leave the device. Default off: Firebase Analytics sends to the project in
    /// the native config (GoogleService-Info.plist / google-services.json), which is not in the repo, and the
    /// client opens no production connection until the live switch is made with the owner (CLAUDE.md). The
    /// live build turns this on in one place; tests may turn it on and must turn it off again.
    /// </summary>
    internal static class AnalyticsUpload
    {
        internal static bool Enabled { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Enabled = false;
        }
    }

    /// <summary>
    /// Forwards the v2.0 event set to Firebase Analytics (10 Dec decision: only the session and return events).
    /// Every other event stays local. Numbers go as long, text as string; there is no float parameter. The
    /// send function is injected so tests run without Firebase; it never throws into the UI.
    /// </summary>
    internal sealed class FirebaseAnalyticsSink : IAnalyticsSink
    {
        /// <summary>The event names v2.0 sends. Everything else is dropped by this sink.</summary>
        internal static readonly string[] SentNames = { AnalyticsNames.SessionStart, AnalyticsNames.SessionReturn };

        readonly Action<string, AnalyticsParam[]> _send;
        bool _failureLogged;

        public FirebaseAnalyticsSink(Action<string, AnalyticsParam[]> send = null)
        {
            _send = send ?? FirebaseAnalyticsSend.Send;
        }

        public void Record(in AnalyticsEvent analyticsEvent)
        {
            if (Array.IndexOf(SentNames, analyticsEvent.Name) < 0)
                return;

            var parameters = new AnalyticsParam[analyticsEvent.ParamCount];
            for (var i = 0; i < parameters.Length; i++)
                parameters[i] = analyticsEvent.Param(i);

            try
            {
                _send(analyticsEvent.Name, parameters);
            }
            catch (Exception exception)
            {
                if (_failureLogged)
                    return;
                _failureLogged = true;
                GameLog.Error("Analytics", "Firebase Analytics send failed.", exception);
            }
        }
    }

    /// <summary>The one place that calls the Firebase Analytics SDK.</summary>
    internal static class FirebaseAnalyticsSend
    {
        public static void Send(string name, AnalyticsParam[] parameters)
        {
            var firebase = new Parameter[parameters.Length];
            for (var i = 0; i < parameters.Length; i++)
            {
                var p = parameters[i];
                firebase[i] = p.IsText ? new Parameter(p.Key, p.Text) : new Parameter(p.Key, p.Number);
            }

            FirebaseAnalytics.LogEvent(name, firebase);
        }
    }

    /// <summary>Records each event into several sinks in order (the debug log and the Firebase sink).</summary>
    internal sealed class CompositeAnalyticsSink : IAnalyticsSink
    {
        readonly IAnalyticsSink[] _sinks;

        public CompositeAnalyticsSink(params IAnalyticsSink[] sinks)
        {
            _sinks = sinks ?? new IAnalyticsSink[0];
        }

        public void Record(in AnalyticsEvent analyticsEvent)
        {
            for (var i = 0; i < _sinks.Length; i++)
                _sinks[i].Record(analyticsEvent);
        }

        public T Find<T>() where T : class, IAnalyticsSink
        {
            for (var i = 0; i < _sinks.Length; i++)
            {
                if (_sinks[i] is T found)
                    return found;
            }

            return null;
        }
    }
}
